using System.Runtime.InteropServices;

namespace Moku.Platform;

internal static class ShellKeys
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
		public KEYBDINPUT ki;

		[FieldOffset(0)]
		public MOUSEINPUT mi;
	}

	private struct KEYBDINPUT
	{
		public ushort wVk;

		public ushort wScan;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	private struct MOUSEINPUT
	{
		public int dx;

		public int dy;

		public uint mouseData;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	public const ushort Win = 91;

	public const ushort Shift = 16;

	public const ushort A = 65;

	public const ushort N = 78;

	public const ushort S = 83;

	private const uint INPUT_KEYBOARD = 1u;

	private const uint KEYEVENTF_KEYUP = 2u;

	public static bool Press(params ushort[] keys)
	{
		INPUT[] array = new INPUT[keys.Length * 2];
		for (int i = 0; i < keys.Length; i++)
		{
			array[i] = Key(keys[i], up: false);
			array[keys.Length * 2 - 1 - i] = Key(keys[i], up: true);
		}
		if (SendInput((uint)array.Length, array, Marshal.SizeOf<INPUT>()) == array.Length)
		{
			return true;
		}
		Log.Write("Keys: SendInput refused the key sequence (" + Marshal.GetLastWin32Error() + ").");
		return false;
	}

	private static INPUT Key(ushort vk, bool up)
	{
		INPUT result = default(INPUT);
		result.type = 1u;
		result.u = new InputUnion
		{
			ki = new KEYBDINPUT
			{
				wVk = vk,
				dwFlags = (up ? 2u : 0u)
			}
		};
		return result;
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint SendInput(uint count, INPUT[] inputs, int size);
}
