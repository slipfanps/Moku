using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moku.Configuration;
using Moku.Core.Deck;

namespace Moku.Services;

internal sealed class DeckService : IDisposable
{
	private sealed record Stored(int Port = 0, IReadOnlyList<DeckDevice>? Devices = null);

	private const int FirstPort = 49152;

	private const int LastPort = 65000;

	private static readonly TimeSpan AddressCheck = TimeSpan.FromSeconds(5L);

	private const long PhoneActiveMs = 5000L;

	private readonly object _gate = new object();

	private DeckPairing? _pairing;

	private DeckServer? _server;

	private X509Certificate2? _certificate;

	private IDeckHost? _host;

	private IPAddress? _address;

	private int _port;

	private volatile DeckState _state;

	private volatile bool[][] _modules = Array.Empty<bool[]>();

	private long _lastPhoneAt = -4611686018427387904L;

	private DateTimeOffset _addressCheckedAt;

	private int _addressChecking;

	private static string StateFile => Path.Combine(AppPaths.DataDirectory, "deck.json");

	private static string CertificateFile => Path.Combine(AppPaths.DataDirectory, "deck-certificate.bin");

	public DeckState State => _state;

	public bool[][] Modules
	{
		get
		{
			DeckPairing pairing = _pairing;
			if (pairing == null || !pairing.CodeActive)
			{
				return Array.Empty<bool[]>();
			}
			return _modules;
		}
	}

	public string? TypedCode
	{
		get
		{
			if (Modules.Length == 0)
			{
				return null;
			}
			return _pairing?.TypedCode;
		}
	}

	public DeckPendingPhone? Pending => _pairing?.Pending;

	public IReadOnlyList<DeckDevice> Devices => _pairing?.Devices ?? Array.Empty<DeckDevice>();

	public bool PhoneActive
	{
		get
		{
			if (_state == DeckState.On)
			{
				return Environment.TickCount64 - Interlocked.Read(in _lastPhoneAt) < 5000;
			}
			return false;
		}
	}

	public event Action? Changed;

	public void TurnOn(IDeckHost host)
	{
		lock (_gate)
		{
			DeckState state = _state;
			if ((uint)(state - 1) <= 1u)
			{
				return;
			}
			_state = DeckState.Starting;
			_host = host;
		}
		this.Changed?.Invoke();
		Task.Run(delegate
		{
			Start(host);
		});
	}

	private void Start(IDeckHost host)
	{
		try
		{
			IPAddress iPAddress = PhoneShareService.LanAddress();
			if (iPAddress == null)
			{
				Finish(DeckState.NoNetwork);
				return;
			}
			if (PhoneShareService.IsPublicNetwork(iPAddress))
			{
				Finish(DeckState.PublicNetwork);
				return;
			}
			Stored stored = LoadStored();
			DeckPairing deckPairing = _pairing;
			if (deckPairing == null)
			{
				deckPairing = new DeckPairing(() => DateTimeOffset.UtcNow, stored.Devices);
				deckPairing.Changed += OnPairingChanged;
				_pairing = deckPairing;
			}
			X509Certificate2 x509Certificate = LoadCertificate(iPAddress);
			DeckApi deckApi = new DeckApi(host, deckPairing, AllowedHosts, DeckWeb.File, () => DateTimeOffset.UtcNow, (TimeSpan delay, Action action) => new Timer(delegate
			{
				action();
			}, null, delay, Timeout.InfiniteTimeSpan));
			deckApi.Failed = delegate(string path, Exception ex)
			{
				Log.Write("PC Deck: " + path + " failed: " + ex.Message);
			};
			deckApi.PhoneSeen += delegate
			{
				Interlocked.Exchange(ref _lastPhoneAt, Environment.TickCount64);
			};
			DeckServer deckServer = new DeckServer(deckApi, x509Certificate, Log.Write);
			int num = StartOnAPort(deckServer, iPAddress, stored.Port);
			lock (_gate)
			{
				if (_state != DeckState.Starting)
				{
					deckServer.Dispose();
					x509Certificate.Dispose();
					return;
				}
				_server = deckServer;
				_certificate = x509Certificate;
				_address = iPAddress;
				_port = num;
				_state = DeckState.On;
			}
			Save();
			Log.Write($"PC Deck on {iPAddress}:{num}");
			if (deckPairing.Devices.Count == 0)
			{
				ShowCode();
			}
			else
			{
				this.Changed?.Invoke();
			}
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is SocketException || ex2 is CryptographicException || ex2 is UnauthorizedAccessException || ex2 is InvalidOperationException) ? 1 : 0) != 0)
		{
			Log.Write("PC Deck could not start: " + ex2.Message);
			Finish(DeckState.Failed);
		}
	}

	private void Finish(DeckState state)
	{
		lock (_gate)
		{
			if (_state != DeckState.Starting)
			{
				return;
			}
			_state = state;
		}
		this.Changed?.Invoke();
	}

	private static int StartOnAPort(DeckServer server, IPAddress address, int wanted)
	{
		if (wanted >= 49152 && wanted <= 65000)
		{
			try
			{
				server.Start(address, wanted);
				return server.Port;
			}
			catch (SocketException ex)
			{
				Log.Write($"PC Deck: port {wanted} is taken ({ex.SocketErrorCode}), choosing another");
			}
		}
		int num = 0;
		while (true)
		{
			try
			{
				server.Start(address, RandomNumberGenerator.GetInt32(49152, 65000));
				return server.Port;
			}
			catch (SocketException) when (num < 8)
			{
			}
			num++;
		}
	}

	public void TurnOff()
	{
		DeckServer server;
		X509Certificate2 certificate;
		lock (_gate)
		{
			if (_state == DeckState.Off)
			{
				return;
			}
			server = _server;
			certificate = _certificate;
			_server = null;
			_certificate = null;
			_address = null;
			_modules = Array.Empty<bool[]>();
			_state = DeckState.Off;
		}
		server?.Dispose();
		certificate?.Dispose();
		_pairing?.EndCode();
		Save();
		Log.Write("PC Deck off");
		this.Changed?.Invoke();
	}

	public void ShowCode()
	{
		IPAddress address;
		int port;
		lock (_gate)
		{
			address = _address;
			port = _port;
		}
		if (address != null)
		{
			DeckPairing pairing = _pairing;
			if (pairing != null)
			{
				_modules = PhoneShareService.QrModules($"https://{address}:{port}/#p={pairing.NewCode()}");
				this.Changed?.Invoke();
			}
		}
	}

	public void HideCode()
	{
		_modules = Array.Empty<bool[]>();
		_pairing?.EndCode();
		this.Changed?.Invoke();
	}

	public void Answer(bool allow)
	{
		_pairing?.Answer(allow);
	}

	public void RemovePhone(string id)
	{
		_pairing?.Remove(id);
	}

	public void Tick()
	{
		DateTimeOffset utcNow = DateTimeOffset.UtcNow;
		if (_state != DeckState.On || utcNow - _addressCheckedAt < AddressCheck)
		{
			return;
		}
		_addressCheckedAt = utcNow;
		if (Interlocked.Exchange(ref _addressChecking, 1) != 0)
		{
			return;
		}
		Task.Run(delegate
		{
			try
			{
				IPAddress iPAddress = PhoneShareService.LanAddress();
				if (iPAddress != null && !iPAddress.Equals(_address))
				{
					IDeckHost host = _host;
					if (host != null)
					{
						Log.Write("PC Deck: the PC moved to another address");
						TurnOff();
						TurnOn(host);
					}
				}
			}
			finally
			{
				Volatile.Write(ref _addressChecking, 0);
			}
		});
	}

	private IReadOnlySet<string> AllowedHosts()
	{
		IPAddress address = _address;
		if (address != null)
		{
			return new HashSet<string> { $"{address}:{_port}" };
		}
		return new HashSet<string>();
	}

	private void OnPairingChanged()
	{
		Save();
		this.Changed?.Invoke();
	}

	private static Stored LoadStored()
	{
		try
		{
			return File.Exists(StateFile) ? (JsonSerializer.Deserialize<Stored>(File.ReadAllText(StateFile)) ?? new Stored()) : new Stored();
		}
		catch (Exception ex) when (((ex is IOException || ex is JsonException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("PC Deck: its saved state could not be read, starting fresh: " + ex.Message);
			return new Stored();
		}
	}

	private void Save()
	{
		try
		{
			Directory.CreateDirectory(AppPaths.DataDirectory);
			lock (_gate)
			{
				int port = ((_port != 0) ? _port : LoadStored().Port);
				File.WriteAllText(StateFile, JsonSerializer.Serialize(new Stored(port, _pairing?.Devices)));
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("PC Deck: its state could not be saved: " + ex.Message);
		}
	}

	private static X509Certificate2 LoadCertificate(IPAddress address)
	{
		DateTimeOffset utcNow = DateTimeOffset.UtcNow;
		try
		{
			if (File.Exists(CertificateFile))
			{
				X509Certificate2 x509Certificate = DeckCertificate.Load(ProtectedData.Unprotect(File.ReadAllBytes(CertificateFile), null, DataProtectionScope.CurrentUser));
				if (DeckCertificate.Serves(x509Certificate, address, utcNow))
				{
					return x509Certificate;
				}
				x509Certificate.Dispose();
			}
		}
		catch (Exception ex) when (((ex is CryptographicException || ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("PC Deck: its certificate could not be read, making a new one: " + ex.Message);
		}
		byte[] array = DeckCertificate.Create(address, Environment.MachineName, utcNow);
		Directory.CreateDirectory(AppPaths.DataDirectory);
		File.WriteAllBytes(CertificateFile, ProtectedData.Protect(array, null, DataProtectionScope.CurrentUser));
		return DeckCertificate.Load(array);
	}

	public void Dispose()
	{
		TurnOff();
	}
}
