using System.Text;

namespace MokuSetup.Core;

/// <summary>A plain-text log of every install and uninstall, in %TEMP%\MokuSetup (or the --log path).</summary>
internal static class SetupLog
{
	private static readonly object Gate = new object();

	public static string Path { get; private set; } = "";

	public static void Start(string? path, string kind)
	{
		try
		{
			Path = string.IsNullOrEmpty(path) ? System.IO.Path.Combine(Paths.TempDir, $"{kind}-{DateTime.Now:yyyyMMdd-HHmmss}.log") : System.IO.Path.GetFullPath(path);
			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
			Write($"Moku {kind} started: {Environment.ProcessPath} {string.Join(' ', Environment.GetCommandLineArgs().Skip(1))}");
			Write($"Windows {Environment.OSVersion.Version}, user data {Paths.DataDir}, models {Paths.ModelsDir}, voices {Paths.VoicesDir}");
		}
		catch (Exception)
		{
			Path = "";
		}
	}

	public static void Write(string line)
	{
		if (Path.Length == 0)
		{
			return;
		}
		lock (Gate)
		{
			try
			{
				File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}", Encoding.UTF8);
			}
			catch (Exception)
			{
			}
		}
	}
}
