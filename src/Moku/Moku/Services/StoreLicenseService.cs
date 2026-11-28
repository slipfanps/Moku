using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Store;
using Moku.Platform;
using WinRT.Interop;
using Windows.Services.Store;

namespace Moku.Services;

internal sealed class StoreLicenseService : IDisposable
{
	private sealed record Known(LicenseState State, string Price);

	private static readonly TimeSpan StoreTimeout = TimeSpan.FromSeconds(10L);

	private static readonly TimeSpan RecheckEvery = TimeSpan.FromHours(1);

	private static readonly TimeSpan[] AfterBuy = new TimeSpan[3]
	{
		TimeSpan.FromMinutes(1L),
		TimeSpan.FromMinutes(3L),
		TimeSpan.FromMinutes(10L)
	};

	private readonly Action<Action> _post;

	private readonly object _gate = new object();

	private volatile Known _known = new Known(LicenseState.Full, "");

	private StoreContext? _context;

	private nint _window;

	private Timer? _recheck;

	private int _checking;

	private int _checkAgain;

	private int _priceAsked;

	private int _watchingBuy;

	private int _failedInRow;

	private const int FailuresBeforeUnlock = 2;

	private readonly Dictionary<string, string> _failuresLogged = new Dictionary<string, string>();

	private string _answerLogged = "";

	private volatile bool _disposed;

	public static bool CanAsk
	{
		get
		{
			if (BuildFlavor.IsBeta)
			{
				return false;
			}
			if (PackageIdentity.IsPackaged)
			{
				return PackageIdentity.IsStoreSigned;
			}
			return false;
		}
	}

	public LicenseState State => _known.State;

	public string Price => _known.Price;

	public event Action? Changed;

	public StoreLicenseService(Action<Action> post)
	{
		_post = post;
	}

	public void Start(nint window)
	{
		_window = window;
		if (BuildFlavor.IsBeta)
		{
			Log.Write("Licence: private beta build, full licence.");
			return;
		}
		if (!BuildFlavor.IsStore)
		{
			string environmentVariable = Environment.GetEnvironmentVariable("MOKU_TEST_LICENSE");
			if (environmentVariable != null && environmentVariable.Length > 0)
			{
				int result;
				LicenseState state = (environmentVariable.StartsWith("trial", StringComparison.OrdinalIgnoreCase) ? LicenseState.Trial(int.TryParse(environmentVariable.Split(':').ElementAtOrDefault(1), out result) ? new int?(result) : ((int?)null)) : (environmentVariable.Equals("notstore", StringComparison.OrdinalIgnoreCase) ? LicenseState.NotFromStore : LicenseState.TrialEnded));
				Log.Write("Licence: test licence \"" + environmentVariable + "\".");
				Publish(state, "$9.99");
				return;
			}
		}
		if (!CanAsk)
		{
			LicenseState state2 = LicensePolicy.OutsideStore(BuildFlavor.IsStore, PackageIdentity.IsPackaged, PackageIdentity.IsSignatureKnown);
			string text = (PackageIdentity.IsPackaged ? "not a Store package" : "unpackaged");
			Log.Write(state2.IsNotFromStore ? ("Licence: the Store build is running outside the Store's package (" + text + "); locked, with the way to the Store.") : ("Licence: " + text + ", full licence."));
			if (state2.IsNotFromStore)
			{
				Publish(state2, "");
			}
			return;
		}
		Task.Run(async delegate
		{
			try
			{
				StoreContext @default = StoreContext.GetDefault();
				InitializeWithWindow.Initialize(@default, window);
				@default.OfflineLicensesChanged += OnOfflineLicensesChanged;
				Volatile.Write(ref _context, @default);
			}
			catch (Exception ex)
			{
				LogFailure("Store unavailable", ex);
				return;
			}
			if (!_disposed)
			{
				_recheck = new Timer(delegate(object? _)
				{
					_ = CheckAsync();
				}, null, RecheckEvery, RecheckEvery);
				await CheckAsync();
			}
		});
	}

	private void OnOfflineLicensesChanged(StoreContext sender, object args)
	{
		CheckAsync();
	}

	private async Task CheckAsync()
	{
		Interlocked.Exchange(ref _checkAgain, 1);
		while (!_disposed && Interlocked.CompareExchange(ref _checking, 1, 0) == 0)
		{
			try
			{
				while (Interlocked.Exchange(ref _checkAgain, 0) == 1 && !_disposed)
				{
					await CheckOnceAsync();
				}
			}
			finally
			{
				Volatile.Write(ref _checking, 0);
			}
			if (Volatile.Read(in _checkAgain) == 0)
			{
				break;
			}
		}
	}

	private async Task CheckOnceAsync()
	{
		StoreContext context = Volatile.Read(in _context);
		if ((object)context == null)
		{
			return;
		}
		try
		{
			StoreAppLicense storeAppLicense = await WithTimeout(context.GetAppLicenseAsync().AsTask(), "licence");
			if ((object)storeAppLicense == null)
			{
				KeepAfterFailure();
				return;
			}
			_failedInRow = 0;
			LogAnswer(storeAppLicense);
			LicenseState state = LicensePolicy.Decide(Snapshot(storeAppLicense), DateTimeOffset.Now);
			Publish(state, _known.Price);
			if (!state.IsFull)
			{
				await FetchPriceAsync(context);
			}
		}
		catch (Exception ex)
		{
			LogFailure("Licence not read", ex);
			KeepAfterFailure();
		}
	}

	private void KeepAfterFailure()
	{
		if (++_failedInRow >= 2)
		{
			Known known = _known;
			LicenseState licenseState = LicensePolicy.AfterFailedCheck(known.State);
			if (!(licenseState == known.State))
			{
				Log.Write("Licence: the Store did not answer while the trial read as ended; unlocked until it does.");
				Publish(licenseState, known.Price);
			}
		}
	}

	public void WatchForPurchase()
	{
		if (!CanAsk || _disposed || _known.State.IsFull || Interlocked.Exchange(ref _watchingBuy, 1) == 1)
		{
			return;
		}
		Task.Run(async delegate
		{
			_ = 1;
			try
			{
				TimeSpan waited = TimeSpan.Zero;
				TimeSpan[] afterBuy = AfterBuy;
				foreach (TimeSpan at in afterBuy)
				{
					await Task.Delay(at - waited);
					waited = at;
					if (_disposed || _known.State.IsFull)
					{
						break;
					}
					await CheckAsync();
				}
			}
			finally
			{
				Volatile.Write(ref _watchingBuy, 0);
			}
		});
	}

	private static LicenseSnapshot Snapshot(StoreAppLicense license)
	{
		return LicenseSnapshot.Answered(license.IsActive, license.IsTrial, license.ExpirationDate, license.SkuStoreId ?? "");
	}

	private async Task FetchPriceAsync(StoreContext context)
	{
		if (_known.Price.Length > 0 || Interlocked.Exchange(ref _priceAsked, 1) == 1)
		{
			return;
		}
		string price = "";
		try
		{
			StoreProductResult storeProductResult = await WithTimeout(context.GetStoreProductForCurrentAppAsync().AsTask(), "price");
			price = storeProductResult?.Product?.Price?.FormattedPrice ?? "";
			if (price.Length == 0)
			{
				Exception ex = storeProductResult?.ExtendedError;
				if (ex != null)
				{
					LogFailure("Store price unknown, the buttons just say Buy", ex);
				}
			}
		}
		finally
		{
			if (price.Length == 0)
			{
				Volatile.Write(ref _priceAsked, 0);
			}
		}
		if (price.Length > 0)
		{
			Publish(_known.State, price);
		}
	}

	private void Publish(LicenseState state, string price)
	{
		Known known = new Known(state, price);
		Known known2;
		lock (_gate)
		{
			known2 = _known;
			if (known2 == known)
			{
				return;
			}
			_known = known;
		}
		if (known2.State != state)
		{
			string obj = $"Licence: {state.Kind}";
			int? daysLeft = state.DaysLeft;
			object obj2;
			if (daysLeft.HasValue)
			{
				int valueOrDefault = daysLeft.GetValueOrDefault();
				obj2 = $", {valueOrDefault} day(s) left";
			}
			else
			{
				obj2 = "";
			}
			Log.Write(obj + (string?)obj2);
		}
		_post(delegate
		{
			this.Changed?.Invoke();
		});
	}

	public async Task<bool> RequestRatingAsync()
	{
		if (!CanAsk || _window == 0)
		{
			return false;
		}
		try
		{
			StoreContext @default = StoreContext.GetDefault();
			InitializeWithWindow.Initialize(@default, _window);
			StoreRateAndReviewResult storeRateAndReviewResult = await @default.RequestRateAndReviewAppAsync();
			if (storeRateAndReviewResult.Status == StoreRateAndReviewStatus.Succeeded)
			{
				Log.Write("Rating: sent" + (storeRateAndReviewResult.WasUpdated ? ", over an earlier one." : "."));
				return true;
			}
			string obj = $"Rating: {storeRateAndReviewResult.Status}";
			Exception extendedError = storeRateAndReviewResult.ExtendedError;
			Log.Write(obj + ((extendedError != null) ? $" (0x{extendedError.HResult:X8})" : ""));
		}
		catch (Exception ex)
		{
			Log.Write("Rating dialog: " + ex.Message);
		}
		return false;
	}

	private async Task<T?> WithTimeout<T>(Task<T> call, string what) where T : class
	{
		_ = 1;
		try
		{
			if (await Task.WhenAny(call, Task.Delay(StoreTimeout)) != call)
			{
				call.ContinueWith((Task<T> t) => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
				LogFailure("Store " + what, new TimeoutException($"no answer in {StoreTimeout.TotalSeconds:0} s"));
				return null;
			}
			T result = await call;
			ClearFailure("Store " + what);
			return result;
		}
		catch (Exception ex)
		{
			LogFailure("Store " + what, ex);
			return null;
		}
	}

	private void LogFailure(string what, Exception ex)
	{
		string text = $"{ex.GetType().Name} 0x{ex.HResult:X8}";
		lock (_gate)
		{
			if (_failuresLogged.TryGetValue(what, out string value) && value == text)
			{
				return;
			}
			_failuresLogged[what] = text;
		}
		Log.Write($"{what}, keeping {_known.State.Kind}: {text} {ex.Message}");
	}

	private void ClearFailure(string what)
	{
		lock (_gate)
		{
			_failuresLogged.Remove(what);
		}
	}

	private void LogAnswer(StoreAppLicense license)
	{
		string text = $"active={license.IsActive} trial={license.IsTrial} sku={(string.IsNullOrEmpty(license.SkuStoreId) ? "none" : "yes")}" + ((license.ExpirationDate.Year < 9999) ? $" expires={license.ExpirationDate:yyyy-MM-dd}" : "");
		lock (_gate)
		{
			if (text == _answerLogged)
			{
				return;
			}
			_answerLogged = text;
		}
		Log.Write("Store licence: " + text);
	}

	public void Dispose()
	{
		_disposed = true;
		_recheck?.Dispose();
		StoreContext storeContext = Volatile.Read(in _context);
		if ((object)storeContext != null)
		{
			try
			{
				storeContext.OfflineLicensesChanged -= OnOfflineLicensesChanged;
			}
			catch (Exception ex)
			{
				Log.Write("Store unsubscribe: " + ex.Message);
			}
		}
	}
}
