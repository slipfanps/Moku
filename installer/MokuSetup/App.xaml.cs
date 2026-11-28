using System.Windows;
using System.Windows.Threading;
using MokuSetup.Core;

namespace MokuSetup;

public partial class App : Application
{
	protected override async void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		DispatcherUnhandledException += OnUnhandled;
		Options options;
		try
		{
			options = Options.Parse(e.Args);
		}
		catch (ArgumentException ex)
		{
			MessageBox.Show(ex.Message, "Моку", MessageBoxButton.OK, MessageBoxImage.Warning);
			Shutdown(1);
			return;
		}
		// Russian first; English when asked for (--lang en or the switch in the window).
		Loc.Russian = options.Russian ?? true;
		SetupLog.Start(options.Log, options.Uninstall ? "uninstall" : "install");
		if (options.Quiet)
		{
			int code;
			try
			{
				code = options.CheckWebView2Download ? await QuietRunner.CheckWebView2Download()
					: options.Uninstall ? QuietRunner.Uninstall(options) : await QuietRunner.Install(options);
			}
			catch (Exception ex)
			{
				SetupLog.Write("Failed: " + ex);
				code = 1;
			}
			SetupLog.Write("Exit code " + code);
			Shutdown(code);
			return;
		}
		MainWindow window = new MainWindow(options);
		window.Closed += (_, _) => Shutdown(window.ExitCode);
		window.Show();
	}

	protected override void OnExit(ExitEventArgs e)
	{
		UninstallEngine.FinishSelfDelete();
		base.OnExit(e);
	}

	private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
	{
		SetupLog.Write("Unhandled: " + e.Exception);
		MessageBox.Show(e.Exception.Message, "Моку", MessageBoxButton.OK, MessageBoxImage.Error);
		e.Handled = true;
	}
}
