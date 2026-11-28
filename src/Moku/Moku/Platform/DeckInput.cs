using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Moku.Core.Deck;

namespace Moku.Platform;

internal static class DeckInput
{
	private struct INPUT
	{
		public uint type;

		public InputUnion u;
	}

	[StructLayout(LayoutKind.Explicit)]
	private struct InputUnion
	{
		[FieldOffset(0)]
		public MOUSEINPUT mi;

		[FieldOffset(0)]
		public KEYBDINPUT ki;
	}

	private struct MOUSEINPUT
	{
		public int dx;

		public int dy;

		public uint mouseData;

		public uint dwFlags;

		public uint time;

		public nuint dwExtraInfo;
	}

	private struct KEYBDINPUT
	{
		public ushort wVk;

		public ushort wScan;

		public uint dwFlags;

		public uint time;

		public nuint dwExtraInfo;
	}

	private const uint INPUT_MOUSE = 0u;

	private const uint INPUT_KEYBOARD = 1u;

	private const uint KEYEVENTF_KEYUP = 2u;

	private const uint KEYEVENTF_UNICODE = 4u;

	private const uint MOUSEEVENTF_MOVE = 1u;

	private const uint MOUSEEVENTF_WHEEL = 2048u;

	private const int WheelDelta = 120;

	private const string PowerDelaySeconds = "30";

	private const uint PROCESS_QUERY_LIMITED_INFORMATION = 4096u;

	private const uint TOKEN_QUERY = 8u;

	private const int TokenElevation = 20;

	private static readonly Lazy<bool> SelfElevated = new Lazy<bool>(() => IsElevated(Environment.ProcessId));

	private static nint _cachedHwnd;

	private static long _cachedUntilTick;

	private static bool _cachedElevated;

	private static (uint Down, uint Up) ButtonFlags(string button)
	{
		if (!(button == "right"))
		{
			if (button == "middle")
			{
				return (Down: 32u, Up: 64u);
			}
			return (Down: 2u, Up: 4u);
		}
		return (Down: 8u, Up: 16u);
	}

	public static bool ForegroundIsElevated()
	{
		if (SelfElevated.Value)
		{
			return false;
		}
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == 0)
		{
			return false;
		}
		long now = Environment.TickCount64;
		if (foregroundWindow == _cachedHwnd && now < _cachedUntilTick)
		{
			return _cachedElevated;
		}
		GetWindowThreadProcessId(foregroundWindow, out var pid);
		bool elevated = pid != 0 && IsElevated((int)pid);
		_cachedHwnd = foregroundWindow;
		_cachedElevated = elevated;
		_cachedUntilTick = now + 250;
		return elevated;
	}

	private static bool IsElevated(int pid)
	{
		nint num = OpenProcess(4096u, inherit: false, (uint)pid);
		if (num == 0)
		{
			return true;
		}
		try
		{
			if (!OpenProcessToken(num, 8u, out var token))
			{
				return true;
			}
			try
			{
				uint value;
				int returned;
				return !GetTokenInformation(token, 20, out value, 4, out returned) || value != 0;
			}
			finally
			{
				CloseHandle(token);
			}
		}
		finally
		{
			CloseHandle(num);
		}
	}

	public static void ThrowIfBlocked()
	{
		if (ForegroundIsElevated())
		{
			throw new DeckInputBlockedException();
		}
	}

	public static void Move(int dx, int dy)
	{
		Send(Mouse(1u, dx, dy));
	}

	public static void Click(string button)
	{
		var (flags, flags2) = ButtonFlags(button);
		Send(Mouse(flags), Mouse(flags2));
	}

	public static void Press(string button)
	{
		Send(Mouse(ButtonFlags(button).Down));
	}

	public static void Release(string button)
	{
		SendUnchecked(Mouse(ButtonFlags(button).Up));
	}

	public static void Scroll(int amount)
	{
		Send(Mouse(2048u, 0, 0, (uint)(amount * 120)));
	}

	public static void Type(string text)
	{
		INPUT[] array = new INPUT[text.Length * 2];
		for (int i = 0; i < text.Length; i++)
		{
			array[i * 2] = Key(text[i], 4u);
			array[i * 2 + 1] = Key(text[i], 6u);
		}
		Send(array);
	}

	public static void ShowDesktop()
	{
		if (!ForegroundIsElevated())
		{
			ShellKeys.Press(91, 68);
		}
		else
		{
			Hidden("powershell.exe", "-NoProfile", "-Command", "(New-Object -ComObject Shell.Application).MinimizeAll()");
		}
	}

	public static void Lock()
	{
		if (!LockWorkStation())
		{
			throw new IOException("Windows did not lock");
		}
	}

	public static void Sleep()
	{
		if (!SetSuspendState(hibernate: false, force: false, wakeupEventsDisabled: false))
		{
			throw new IOException("Windows did not sleep");
		}
	}

	public static void Restart()
	{
		Hidden("shutdown.exe", "/r", "/t", "30");
	}

	public static void Shutdown()
	{
		Hidden("shutdown.exe", "/s", "/t", "30");
	}

	private static void Hidden(string file, params string[] arguments)
	{
		ProcessStartInfo processStartInfo = new ProcessStartInfo(file)
		{
			CreateNoWindow = true,
			UseShellExecute = false
		};
		foreach (string item in arguments)
		{
			processStartInfo.ArgumentList.Add(item);
		}
		using (Process.Start(processStartInfo))
		{
		}
	}

	private static INPUT Mouse(uint flags, int dx = 0, int dy = 0, uint data = 0u)
	{
		INPUT result = default(INPUT);
		result.type = 0u;
		result.u = new InputUnion
		{
			mi = new MOUSEINPUT
			{
				dx = dx,
				dy = dy,
				mouseData = data,
				dwFlags = flags
			}
		};
		return result;
	}

	private static INPUT Key(char unit, uint flags)
	{
		INPUT result = default(INPUT);
		result.type = 1u;
		result.u = new InputUnion
		{
			ki = new KEYBDINPUT
			{
				wScan = unit,
				dwFlags = flags
			}
		};
		return result;
	}

	private static void Send(params INPUT[] inputs)
	{
		ThrowIfBlocked();
		SendUnchecked(inputs);
	}

	private static void SendUnchecked(params INPUT[] inputs)
	{
		if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) != inputs.Length)
		{
			throw new IOException("SendInput was refused");
		}
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint SendInput(uint count, [In] INPUT[] inputs, int size);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint window, out uint pid);

	[DllImport("user32.dll")]
	private static extern bool LockWorkStation();

	[DllImport("powrprof.dll")]
	private static extern bool SetSuspendState(bool hibernate, bool force, bool wakeupEventsDisabled);

	[DllImport("kernel32.dll")]
	private static extern nint OpenProcess(uint access, bool inherit, uint pid);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);

	[DllImport("advapi32.dll")]
	private static extern bool OpenProcessToken(nint process, uint access, out nint token);

	[DllImport("advapi32.dll")]
	private static extern bool GetTokenInformation(nint token, int kind, out uint value, int size, out int returned);
}
