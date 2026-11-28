using System;
using System.Collections.Generic;
using System.Globalization;

namespace Moku.Core.Rules;

public readonly record struct HotkeyGesture(uint Modifiers, uint VirtualKey)
{
	public const uint ModAlt = 1u;

	public const uint ModControl = 2u;

	public const uint ModShift = 4u;

	public const uint ModWin = 8u;

	private static readonly Dictionary<string, uint> NamedKeys = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
	{
		["Space"] = 32u,
		["Enter"] = 13u,
		["Return"] = 13u,
		["Tab"] = 9u,
		["Esc"] = 27u,
		["Escape"] = 27u,
		["Backspace"] = 8u,
		["Delete"] = 46u,
		["Insert"] = 45u,
		["Home"] = 36u,
		["End"] = 35u,
		["PageUp"] = 33u,
		["PageDown"] = 34u,
		["Left"] = 37u,
		["Up"] = 38u,
		["Right"] = 39u,
		["Down"] = 40u,
		["Pause"] = 19u,
		["PrintScreen"] = 44u,
		["ScrollLock"] = 145u,
		["Plus"] = 187u,
		["Minus"] = 189u,
		["Comma"] = 188u,
		["Period"] = 190u,
		["Slash"] = 191u,
		["Backtick"] = 192u,
		["Semicolon"] = 186u,
		["Quote"] = 222u,
		["LeftBracket"] = 219u,
		["RightBracket"] = 221u,
		["Backslash"] = 220u,
		["CapsLock"] = 20u,
		["NumLock"] = 144u,
		["Menu"] = 93u,
		["Num0"] = 96u,
		["Num1"] = 97u,
		["Num2"] = 98u,
		["Num3"] = 99u,
		["Num4"] = 100u,
		["Num5"] = 101u,
		["Num6"] = 102u,
		["Num7"] = 103u,
		["Num8"] = 104u,
		["Num9"] = 105u,
		["NumPlus"] = 107u,
		["NumMinus"] = 109u,
		["NumMultiply"] = 106u,
		["NumDivide"] = 111u,
		["NumDot"] = 110u,
		["MediaPlayPause"] = 179u,
		["MediaNext"] = 176u,
		["MediaPrevious"] = 177u,
		["MediaStop"] = 178u,
		["VolumeMute"] = 173u,
		["VolumeDown"] = 174u,
		["VolumeUp"] = 175u
	};

	public static bool TryParse(string? text, out HotkeyGesture gesture)
	{
		gesture = default(HotkeyGesture);
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		uint num = 0u;
		uint key = 0u;
		string[] array = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string text2 in array)
		{
			switch (text2.ToLowerInvariant())
			{
			case "ctrl":
			case "control":
				num |= 2;
				continue;
			case "alt":
				num |= 1;
				continue;
			case "shift":
				num |= 4;
				continue;
			case "meta":
			case "windows":
			case "win":
				num |= 8;
				continue;
			}
			if (key != 0)
			{
				return false;
			}
			if (!TryParseKey(text2, out key))
			{
				return false;
			}
		}
		if (key == 0 || num == 0)
		{
			return false;
		}
		gesture = new HotkeyGesture(num, key);
		return true;
	}

	private static bool TryParseKey(string token, out uint key)
	{
		if (NamedKeys.TryGetValue(token, out key))
		{
			return true;
		}
		bool flag;
		if (token.Length == 1)
		{
			char c = char.ToUpperInvariant(token[0]);
			switch (c)
			{
			case '0':
			case '1':
			case '2':
			case '3':
			case '4':
			case '5':
			case '6':
			case '7':
			case '8':
			case '9':
			case 'A':
			case 'B':
			case 'C':
			case 'D':
			case 'E':
			case 'F':
			case 'G':
			case 'H':
			case 'I':
			case 'J':
			case 'K':
			case 'L':
			case 'M':
			case 'N':
			case 'O':
			case 'P':
			case 'Q':
			case 'R':
			case 'S':
			case 'T':
			case 'U':
			case 'V':
			case 'W':
			case 'X':
			case 'Y':
			case 'Z':
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				key = c;
				return true;
			}
		}
		int length = token.Length;
		flag = (uint)(length - 2) <= 1u;
		if (flag && (token[0] == 'F' || token[0] == 'f') && int.TryParse(token.Substring(1), out var result) && result >= 1 && result <= 24)
		{
			key = (uint)(112 + (result - 1));
			return true;
		}
		if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && uint.TryParse(token.Substring(2), NumberStyles.HexNumber, null, out key))
		{
			uint num = key;
			if (num != 0 && num < 255)
			{
				return true;
			}
		}
		key = 0u;
		return false;
	}

	public override string ToString()
	{
		List<string> list = new List<string>(4);
		if ((Modifiers & 2) != 0)
		{
			list.Add("Ctrl");
		}
		if ((Modifiers & 1) != 0)
		{
			list.Add("Alt");
		}
		if ((Modifiers & 4) != 0)
		{
			list.Add("Shift");
		}
		if ((Modifiers & 8) != 0)
		{
			list.Add("Win");
		}
		list.Add(KeyName(VirtualKey));
		return string.Join("+", list);
	}

	public static string KeyName(uint vk)
	{
		foreach (var (result, num2) in NamedKeys)
		{
			if (num2 == vk)
			{
				return result;
			}
		}
		bool flag;
		switch (vk)
		{
		case 48u:
		case 49u:
		case 50u:
		case 51u:
		case 52u:
		case 53u:
		case 54u:
		case 55u:
		case 56u:
		case 57u:
		case 65u:
		case 66u:
		case 67u:
		case 68u:
		case 69u:
		case 70u:
		case 71u:
		case 72u:
		case 73u:
		case 74u:
		case 75u:
		case 76u:
		case 77u:
		case 78u:
		case 79u:
		case 80u:
		case 81u:
		case 82u:
		case 83u:
		case 84u:
		case 85u:
		case 86u:
		case 87u:
		case 88u:
		case 89u:
		case 90u:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return ((char)vk).ToString();
		}
		if (vk >= 112 && vk <= 135)
		{
			return "F" + (vk - 112 + 1);
		}
		return "0x" + vk.ToString("X2");
	}
}
