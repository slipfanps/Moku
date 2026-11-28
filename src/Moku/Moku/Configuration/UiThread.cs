using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Moku.Configuration;

internal static class UiThread
{
	private static readonly object Gate = new object();

	private static Dispatcher? _dispatcher;

	private static Thread? _thread;

	private static bool _shuttingDown;

	public static bool IsRunning
	{
		get
		{
			lock (Gate)
			{
				return _dispatcher != null && !_shuttingDown && !_dispatcher.HasShutdownStarted && !_dispatcher.HasShutdownFinished;
			}
		}
	}

	private static Dispatcher Dispatcher
	{
		get
		{
			lock (Gate)
			{
				if (_dispatcher != null)
				{
					return _dispatcher;
				}
				ManualResetEventSlim ready = new ManualResetEventSlim();
				Thread thread = new Thread((ThreadStart)delegate
				{
					_dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
					_dispatcher.UnhandledException += delegate(object _, DispatcherUnhandledExceptionEventArgs e)
					{
						Log.Write("UI thread: " + e.Exception);
						e.Handled = true;
					};
					ready.Set();
					System.Windows.Threading.Dispatcher.Run();
				});
				thread.IsBackground = true;
				thread.Name = "Moku UI";
				thread.SetApartmentState(ApartmentState.STA);
				thread.Start();
				ready.Wait();
				ready.Dispose();
				_thread = thread;
				return _dispatcher!;
			}
		}
	}

	public static void Post(Action action)
	{
		Dispatcher? dispatcher;
		lock (Gate)
		{
			if (_shuttingDown)
			{
				return;
			}
			dispatcher = _dispatcher ?? Dispatcher;
		}
		if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
		{
			return;
		}
		try
		{
			dispatcher.BeginInvoke(action);
		}
		catch (InvalidOperationException)
		{
		}
		catch (TaskCanceledException)
		{
		}
	}

	internal static bool InvokeIfRunning(Action action, int timeoutMs = 1000)
	{
		Dispatcher? dispatcher;
		lock (Gate)
		{
			if (_shuttingDown || _dispatcher == null)
			{
				return false;
			}
			dispatcher = _dispatcher;
		}
		if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
		{
			return false;
		}
		if (dispatcher.CheckAccess())
		{
			action();
			return true;
		}
		try
		{
			dispatcher.Invoke(action, DispatcherPriority.Normal, CancellationToken.None, TimeSpan.FromMilliseconds(timeoutMs));
			return true;
		}
		catch (InvalidOperationException)
		{
			return false;
		}
		catch (TaskCanceledException)
		{
			return false;
		}
		catch (TimeoutException)
		{
			return false;
		}
	}

	public static void Shutdown(int timeoutMs = 1500)
	{
		Dispatcher? dispatcher;
		Thread? thread;
		lock (Gate)
		{
			_shuttingDown = true;
			dispatcher = _dispatcher;
			thread = _thread;
			_dispatcher = null;
			_thread = null;
		}
		if (dispatcher == null)
		{
			return;
		}
		if (!dispatcher.HasShutdownStarted && !dispatcher.HasShutdownFinished)
		{
			dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
		}
		if (thread != null && thread.ManagedThreadId != Environment.CurrentManagedThreadId)
		{
			thread.Join(timeoutMs);
		}
	}
}
