using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Agents;

namespace Moku.Platform;

internal static class ConsoleInput
{
	[StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)]
	private struct InputRecord
	{
		[FieldOffset(0)]
		public ushort EventType;

		[FieldOffset(4)]
		public KeyEventRecord Key;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct KeyEventRecord
	{
		public int KeyDown;

		public ushort RepeatCount;

		public ushort VirtualKeyCode;

		public ushort VirtualScanCode;

		public char UnicodeChar;

		public uint ControlKeyState;
	}

	public const string HelperSwitch = "--console-input";

	private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

	private static readonly TimeSpan HelperTimeout = TimeSpan.FromSeconds(5L);

	private const uint GenericReadWrite = 3221225472u;

	private const uint ShareReadWrite = 3u;

	private const uint OpenExisting = 3u;

	private const uint EnableLineInput = 2u;

	private const ushort KeyEvent = 1;

	private const ushort VkReturn = 13;

	private const ushort VkEscape = 27;

	public static async Task<bool> CanTypeAsync(int pid)
	{
		await Gate.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			return await RunHelperAsync(pid, "check", "").ConfigureAwait(continueOnCapturedContext: false);
		}
		finally
		{
			Gate.Release();
		}
	}

	public static async Task<bool> SendAsync(int pid, IReadOnlyList<KeyStep> steps, Func<bool> mayGoOn)
	{
		if (steps.Count == 0)
		{
			return false;
		}
		await Gate.WaitAsync().ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			foreach (KeyStep step in steps)
			{
				if (step.Kind == KeyStepKind.Pause)
				{
					await Task.Delay(step.Milliseconds).ConfigureAwait(continueOnCapturedContext: false);
					continue;
				}
				if (!mayGoOn())
				{
					return false;
				}
				var (kind, text) = step.Kind switch
				{
					KeyStepKind.Enter => ("enter", ""), 
					KeyStepKind.Escape => ("escape", ""), 
					_ => ("type", step.Text), 
				};
				if (await RunHelperAsync(pid, kind, text).ConfigureAwait(continueOnCapturedContext: false))
				{
					continue;
				}
				return false;
			}
			return true;
		}
		finally
		{
			Gate.Release();
		}
	}

	private static async Task<bool> RunHelperAsync(int pid, string kind, string text)
	{
		string processPath = Environment.ProcessPath;
		if (processPath == null)
		{
			return false;
		}
		try
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(processPath)
			{
				UseShellExecute = false,
				CreateNoWindow = true
			};
			processStartInfo.ArgumentList.Add("--console-input");
			processStartInfo.ArgumentList.Add(pid.ToString(CultureInfo.InvariantCulture));
			processStartInfo.ArgumentList.Add(kind);
			processStartInfo.ArgumentList.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(text)));
			using Process helper = Process.Start(processStartInfo);
			if (helper == null)
			{
				return false;
			}
			using CancellationTokenSource timeout = new CancellationTokenSource(HelperTimeout);
			try
			{
				await helper.WaitForExitAsync(timeout.Token).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException)
			{
				helper.Kill();
				Log.Write("Agent typing: the helper did not finish");
				return false;
			}
			return helper.ExitCode == 0;
		}
		catch (Exception ex2) when (((ex2 is Win32Exception || ex2 is InvalidOperationException) ? 1 : 0) != 0)
		{
			Log.Write("Agent typing: " + ex2.Message);
			return false;
		}
	}

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool AttachConsole(uint pid);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool FreeConsole();

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint CreateFileW(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(nint handle);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool GetConsoleMode(nint handle, out uint mode);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool WriteConsoleInputW(nint handle, InputRecord[] records, uint count, out uint written);

	public static int RunHelper(string[] args)
	{
		if (args.Length < 4 || !int.TryParse(args[1], out var result) || result <= 4)
		{
			return 1;
		}
		string @string;
		try
		{
			@string = Encoding.UTF8.GetString(Convert.FromBase64String(args[3]));
		}
		catch (FormatException)
		{
			return 1;
		}
		InputRecord[] array = args[2] switch
		{
			"check" => Array.Empty<InputRecord>(), 
			"enter" => Press(13, '\r'), 
			"escape" => Press(27, '\u001b'), 
			"type" => @string.Where((char c) => !char.IsControl(c)).SelectMany((char c) => Press(0, c)).ToArray(), 
			_ => null, 
		};
		if (array == null || !AttachConsole((uint)result))
		{
			return 1;
		}
		nint num = CreateFileW("CONIN$", 3221225472u, 3u, 0, 3u, 0u, 0);
		try
		{
			if (num == -1 || num == 0)
			{
				return 1;
			}
			if (!GetConsoleMode(num, out var mode) || (mode & 2) != 0)
			{
				return 1;
			}
			if (array.Length == 0)
			{
				return 0;
			}
			uint written;
			return (!WriteConsoleInputW(num, array, (uint)array.Length, out written) || written != array.Length) ? 1 : 0;
		}
		finally
		{
			if (num != -1 && num != 0)
			{
				CloseHandle(num);
			}
			FreeConsole();
		}
	}

	private static InputRecord[] Press(ushort virtualKey, char c)
	{
		return new InputRecord[2]
		{
			new InputRecord
			{
				EventType = 1,
				Key = new KeyEventRecord
				{
					KeyDown = 1,
					RepeatCount = 1,
					VirtualKeyCode = virtualKey,
					UnicodeChar = c
				}
			},
			new InputRecord
			{
				EventType = 1,
				Key = new KeyEventRecord
				{
					KeyDown = 0,
					RepeatCount = 1,
					VirtualKeyCode = virtualKey,
					UnicodeChar = c
				}
			}
		};
	}
}
