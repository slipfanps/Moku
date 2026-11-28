using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Moku.Services.Assistant;

/// <summary>
/// The same actions as the offline commands, described as functions so a model can call them
/// ("сделай потише и поставь фокус на час"). Level 3's MCP server will expose this very list.
/// </summary>
public static class AssistantTools
{
	private static JsonObject Fn(string name, string description, JsonObject? properties = null, params string[] required)
	{
		JsonObject jsonObject = new JsonObject
		{
			["type"] = "object",
			["properties"] = properties ?? new JsonObject()
		};
		if (required.Length != 0)
		{
			JsonArray jsonArray = new JsonArray();
			foreach (string value in required)
			{
				jsonArray.Add(value);
			}
			jsonObject["required"] = jsonArray;
		}
		return new JsonObject
		{
			["name"] = name,
			["description"] = description,
			["parameters"] = jsonObject
		};
	}

	private static JsonObject P(string type, string description, params string[] choices)
	{
		JsonObject jsonObject = new JsonObject
		{
			["type"] = type,
			["description"] = description
		};
		if (choices.Length != 0)
		{
			JsonArray jsonArray = new JsonArray();
			foreach (string value in choices)
			{
				jsonArray.Add(value);
			}
			jsonObject["enum"] = jsonArray;
		}
		return jsonObject;
	}

	/// <summary>Function definitions (name, description, JSON-schema parameters).</summary>
	public static List<JsonObject> Functions(bool withSearch)
	{
		List<JsonObject> list = new List<JsonObject>
		{
			Fn("set_volume", "Set the system volume to a percentage.", new JsonObject { ["percent"] = P("integer", "0-100") }, "percent"),
			Fn("change_volume", "Make the system volume louder or quieter.", new JsonObject
			{
				["direction"] = P("string", "up or down", "up", "down"),
				["step"] = P("integer", "Percentage points, default 10")
			}, "direction"),
			Fn("mute", "Mute or unmute the system sound.", new JsonObject { ["on"] = P("boolean", "true mutes") }, "on"),
			Fn("set_brightness", "Set the screen brightness to a percentage.", new JsonObject { ["percent"] = P("integer", "0-100") }, "percent"),
			Fn("change_brightness", "Make the screen brighter or darker.", new JsonObject
			{
				["direction"] = P("string", "up or down", "up", "down"),
				["step"] = P("integer", "Percentage points, default 10")
			}, "direction"),
			Fn("media", "Control music or video. 'stop' pauses everything that plays in any app or browser tab; play/pause/next/previous act on the current player.", new JsonObject { ["action"] = P("string", "What to do", "play", "pause", "stop", "next", "previous") }, "action"),
			Fn("now_playing", "What song or video is playing now."),
			Fn("start_focus_timer", "Start the focus (Pomodoro) timer.", new JsonObject { ["minutes"] = P("integer", "Length in minutes, default 25") }),
			Fn("start_break", "Start a break timer.", new JsonObject { ["minutes"] = P("integer", "Length in minutes, default 5") }),
			Fn("stop_timer", "Stop and reset the focus or break timer."),
			Fn("timer_status", "How much time is left on the focus or break timer."),
			Fn("lock_pc", "Lock the computer (Windows lock screen)."),
			Fn("screen_off", "Turn the displays off until the mouse moves."),
			Fn("add_reminder", "Remind the user of something later.", new JsonObject
			{
				["text"] = P("string", "What to remind about, in the user's language"),
				["minutes_from_now"] = P("integer", "Relative time"),
				["at"] = P("string", "Clock time HH:MM (24 h), instead of minutes_from_now"),
				["tomorrow"] = P("boolean", "With 'at': tomorrow instead of today")
			}, "text"),
			Fn("set_alarm", "Set an alarm.", new JsonObject
			{
				["at"] = P("string", "Clock time HH:MM (24 h)"),
				["tomorrow"] = P("boolean", "Tomorrow instead of the next occurrence")
			}, "at"),
			Fn("night_light", "Turn the Windows night light on or off.", new JsonObject { ["on"] = P("boolean", "") }, "on"),
			Fn("do_not_disturb", "Turn Windows do not disturb (focus assist) on or off.", new JsonObject { ["on"] = P("boolean", "") }, "on"),
			Fn("wifi", "Turn Wi-Fi on or off.", new JsonObject { ["on"] = P("boolean", "") }, "on"),
			Fn("bluetooth", "Turn Bluetooth on or off.", new JsonObject { ["on"] = P("boolean", "") }, "on"),
			Fn("power_mode", "Switch the Windows power mode.", new JsonObject { ["mode"] = P("string", "", "efficiency", "balanced", "performance") }, "mode"),
			Fn("screenshot", "Take a screenshot of every monitor (saved to Pictures\\Screenshots). Optionally put it on the clipboard, or copy it and open a messenger so the user can paste it into a chat.", new JsonObject
			{
				["copy"] = P("boolean", "Also put the picture on the clipboard"),
				["send_to"] = P("string", "App to open with the picture on the clipboard, e.g. telegram, whatsapp, discord"),
				["area"] = P("boolean", "Let the user select a screen area instead (Snipping Tool)")
			}),
			Fn("open_app", "Open an app, website or folder by name, or bring it to the front if it is already open. Knows ~120 apps by Russian and English names and slang (telegram/телега, discord/дс, steam, chrome/хром, яндекс музыка, spotify, youtube, word, vs code, загрузки…). When it returns, the app's window is being shown.", new JsonObject { ["name"] = P("string", "App name as the user said it") }, "name"),
			Fn("close_app", "Close an app politely (like its ✕ button; it may ask to save). Use force only when the user said «убей» / «принудительно» / kill. Never closes Windows' own processes.", new JsonObject
			{
				["name"] = P("string", "App name"),
				["force"] = P("boolean", "End its processes instead (only on an explicit request)")
			}, "name"),
			Fn("focus_app", "Bring an open app's window to the front (starts it when it isn't running). Use before keys that must go to that app.", new JsonObject { ["name"] = P("string", "App name") }, "name"),
			Fn("play_in_app", "Start a music or video app or site and play. With a query, opens its search for that track/video (the user picks the exact item; you cannot choose a track yourself).", new JsonObject
			{
				["app"] = P("string", "spotify, yandex music, vk music, youtube, aimp…"),
				["query"] = P("string", "Track, artist or video to find (optional)")
			}, "app"),
			Fn("press_keys", "Press one keyboard shortcut in the window in front. Only these combinations exist; there is no way to type text.", new JsonObject { ["keys"] = P("string", "The combination", DesktopControl.KeyNames.ToArray()) }, "keys"),
			Fn("clipboard", "Copy, cut or paste in the window in front, or select all there (Ctrl+C / Ctrl+X / Ctrl+V / Ctrl+A).", new JsonObject { ["action"] = P("string", "", "copy", "cut", "paste", "select_all") }, "action"),
			Fn("window", "Act on a window: the one in front, or the named app's. minimize_all / restore_all / show_desktop / switch (Alt+Tab) / task_view ignore the app.", new JsonObject
			{
				["action"] = P("string", "", "minimize", "maximize", "restore", "close", "minimize_all", "restore_all", "show_desktop", "switch", "task_view"),
				["app"] = P("string", "App whose window to act on (optional)")
			}, "action"),
			Fn("list_open_apps", "Which apps have windows open right now."),
			Fn("wait", "Pause between steps, e.g. while a page or app loads.", new JsonObject { ["seconds"] = P("number", "0.2-5") }, "seconds"),
			Fn("get_weather", "Current weather where the user is."),
			Fn("get_currency_rate", "Exchange rate of a currency.", new JsonObject
			{
				["currency"] = P("string", "ISO code, e.g. USD"),
				["against"] = P("string", "ISO code to price it in, default RUB")
			}, "currency"),
			Fn("open_in_browser", "Open a web search or a URL in the user's browser.", new JsonObject
			{
				["query"] = P("string", "Search text"),
				["url"] = P("string", "A full URL instead of a search")
			})
		};
		if (withSearch)
		{
			list.Add(Fn("web_search", "Search the web and get short snippets to answer from.", new JsonObject { ["query"] = P("string", "") }, "query"));
		}
		return list;
	}

	/// <summary>Turns a function call into the same intent the offline parser produces, so one executor runs both.</summary>
	public static AssistantIntent? ToIntent(string name, JsonObject args, DateTimeOffset now)
	{
		int? I(string key)
		{
			JsonNode? jsonNode = args[key];
			if (jsonNode == null)
			{
				return null;
			}
			if (jsonNode is JsonValue jsonValue)
			{
				if (jsonValue.TryGetValue<int>(out var value))
				{
					return value;
				}
				if (jsonValue.TryGetValue<long>(out var value2))
				{
					return (int)Math.Clamp(value2, -100000L, 100000L);
				}
				if (jsonValue.TryGetValue<double>(out var value3))
				{
					return (int)Math.Round(value3);
				}
				if (jsonValue.TryGetValue<string>(out var value4) && double.TryParse(value4, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
				{
					return (int)Math.Round(result);
				}
				if (jsonValue.TryGetValue<JsonElement>(out var value5) && value5.ValueKind == JsonValueKind.Number)
				{
					return (int)Math.Round(value5.GetDouble());
				}
			}
			return null;
		}
		double? D(string key)
		{
			JsonNode? jsonNode = args[key];
			if (jsonNode is JsonValue jsonValue)
			{
				if (jsonValue.TryGetValue<double>(out var value))
				{
					return value;
				}
				if (jsonValue.TryGetValue<int>(out var value2))
				{
					return value2;
				}
				if (jsonValue.TryGetValue<string>(out var value3) && double.TryParse(value3, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
				{
					return result;
				}
				if (jsonValue.TryGetValue<JsonElement>(out var value4) && value4.ValueKind == JsonValueKind.Number)
				{
					return value4.GetDouble();
				}
			}
			return null;
		}
		bool B(string key)
		{
			JsonNode? jsonNode = args[key];
			if (jsonNode == null)
			{
				return false;
			}
			try
			{
				return jsonNode.GetValueKind() switch
				{
					JsonValueKind.String => string.Equals(jsonNode.GetValue<string>(), "true", StringComparison.OrdinalIgnoreCase),
					JsonValueKind.True => true,
					_ => false,
				};
			}
			catch (Exception)
			{
				return false;
			}
		}
		string S(string key)
		{
			JsonNode? jsonNode = args[key];
			if (jsonNode == null)
			{
				return "";
			}
			try
			{
				return (jsonNode.GetValueKind() == JsonValueKind.String) ? jsonNode.GetValue<string>() : jsonNode.ToJsonString();
			}
			catch (Exception)
			{
				return "";
			}
		}
		switch (name)
		{
		case "set_volume":
			return new AssistantIntent(IntentKind.VolumeSet, Math.Clamp(I("percent").GetValueOrDefault(), 0, 100));
		case "change_volume":
			return new AssistantIntent((S("direction") == "down") ? IntentKind.VolumeDown : IntentKind.VolumeUp, I("step"));
		case "mute":
			return new AssistantIntent(B("on") ? IntentKind.Mute : IntentKind.Unmute);
		case "set_brightness":
			return new AssistantIntent(IntentKind.BrightnessSet, Math.Clamp(I("percent").GetValueOrDefault(), 0, 100));
		case "change_brightness":
			return new AssistantIntent((S("direction") == "down") ? IntentKind.BrightnessDown : IntentKind.BrightnessUp, I("step"));
		case "media":
			return S("action") switch
			{
				"pause" => new AssistantIntent(IntentKind.Pause),
				// −1: a tool's stop never closes Moku's card, whatever plays.
				"stop" => new AssistantIntent(IntentKind.Stop, -1),
				"next" => new AssistantIntent(IntentKind.Next),
				"previous" => new AssistantIntent(IntentKind.Previous),
				_ => new AssistantIntent(IntentKind.Play),
			};
		case "close_app":
			return (S("name").Trim().Length == 0) ? null : new AssistantIntent(IntentKind.CloseApp, B("force") ? 1 : null, null, null, S("name").Trim());
		case "focus_app":
			return (S("name").Trim().Length == 0) ? null : new AssistantIntent(IntentKind.FocusApp, null, null, null, S("name").Trim());
		case "play_in_app":
			return (S("app").Trim().Length == 0) ? null : new AssistantIntent(IntentKind.PlayInApp, null, null, null, S("app").Trim())
			{
				Query = S("query").Trim()
			};
		case "press_keys":
		{
			string text = DesktopControl.Canonical(S("keys"));
			return DesktopControl.IsAllowed(text) ? new AssistantIntent(IntentKind.Hotkey, null, null, null, text) : null;
		}
		case "clipboard":
		{
			string? text2 = S("action") switch
			{
				"copy" => "ctrl+c",
				"cut" => "ctrl+x",
				"paste" => "ctrl+v",
				"select_all" => "ctrl+a",
				_ => null,
			};
			return (text2 == null) ? null : new AssistantIntent(IntentKind.Hotkey, null, null, null, text2);
		}
		case "window":
		{
			string text3 = S("action");
			string? text4 = text3 switch
			{
				"minimize_all" => "win+m",
				"restore_all" => "win+shift+m",
				"show_desktop" => "win+d",
				"switch" => "alt+tab",
				"task_view" => "win+tab",
				_ => null,
			};
			if (text4 != null)
			{
				return new AssistantIntent(IntentKind.Hotkey, null, null, null, text4);
			}
			if (text3 != "minimize" && text3 != "maximize" && text3 != "restore" && text3 != "close")
			{
				return null;
			}
			return new AssistantIntent(IntentKind.Window, null, null, null, text3)
			{
				Query = S("app").Trim()
			};
		}
		case "list_open_apps":
			return new AssistantIntent(IntentKind.ListApps);
		case "wait":
		{
			double num3 = D("seconds") ?? 1.0;
			return new AssistantIntent(IntentKind.Wait, (int)Math.Round(Math.Clamp(num3, 0.2, 5.0) * 1000.0));
		}
		case "now_playing":
			return new AssistantIntent(IntentKind.NowPlaying);
		case "start_focus_timer":
		{
			int? num = I("minutes");
			return new AssistantIntent(IntentKind.FocusStart, null, num.HasValue ? new TimeSpan?(TimeSpan.FromMinutes(Math.Clamp(num.Value, 1, 180))) : null);
		}
		case "start_break":
		{
			int? num2 = I("minutes");
			return new AssistantIntent(IntentKind.BreakStart, null, num2.HasValue ? new TimeSpan?(TimeSpan.FromMinutes(Math.Clamp(num2.Value, 1, 180))) : null);
		}
		case "stop_timer":
			return new AssistantIntent(IntentKind.TimerStop);
		case "timer_status":
			return new AssistantIntent(IntentKind.TimerStatus);
		case "lock_pc":
			return new AssistantIntent(IntentKind.Lock);
		case "screen_off":
			return new AssistantIntent(IntentKind.ScreenOff);
		case "add_reminder":
		{
			DateTimeOffset? dateTimeOffset = When(I("minutes_from_now"), S("at"), B("tomorrow"), now);
			if (!dateTimeOffset.HasValue)
			{
				return null;
			}
			return new AssistantIntent(IntentKind.Reminder, null, null, dateTimeOffset, S("text"));
		}
		case "set_alarm":
		{
			DateTimeOffset? dateTimeOffset2 = When(null, S("at"), B("tomorrow"), now);
			if (!dateTimeOffset2.HasValue)
			{
				return null;
			}
			return new AssistantIntent(IntentKind.Alarm, null, null, dateTimeOffset2, "Будильник");
		}
		case "night_light":
			return new AssistantIntent(B("on") ? IntentKind.NightLightOn : IntentKind.NightLightOff);
		case "do_not_disturb":
			return new AssistantIntent(B("on") ? IntentKind.FocusAssistOn : IntentKind.FocusAssistOff);
		case "wifi":
			return new AssistantIntent(B("on") ? IntentKind.WifiOn : IntentKind.WifiOff);
		case "bluetooth":
			return new AssistantIntent(B("on") ? IntentKind.BluetoothOn : IntentKind.BluetoothOff);
		case "power_mode":
			return new AssistantIntent(IntentKind.PowerMode, null, null, null, S("mode"));
		case "screenshot":
			if (B("area"))
			{
				return new AssistantIntent(IntentKind.Screenshot, null, null, null, "area");
			}
			if (S("send_to").Trim().Length > 0)
			{
				return new AssistantIntent(IntentKind.Screenshot, null, null, null, "send-new")
				{
					Query = S("send_to").Trim()
				};
			}
			return new AssistantIntent(IntentKind.Screenshot, null, null, null, B("copy") ? "copy" : "");
		case "open_app":
			return new AssistantIntent(IntentKind.OpenApp, null, null, null, S("name"));
		case "get_weather":
			return new AssistantIntent(IntentKind.Weather);
		case "get_currency_rate":
			return new AssistantIntent(IntentKind.Rates, null, null, null, (S("currency").ToUpperInvariant() + " " + S("against").ToUpperInvariant()).Trim());
		case "open_in_browser":
			return new AssistantIntent(IntentKind.Search, -1, null, null, (S("url").Length > 0) ? S("url") : S("query"));
		default:
			return null;
		}
	}

	/// <summary>
	/// A system-prompt paragraph on using the tools for multi-step requests: one tool after another, each result
	/// read before the next step, no typing, force only on request, short spoken answers.
	/// </summary>
	public static string Guide(bool russian)
	{
		if (russian)
		{
			return "Компьютером ты управляешь только через инструменты. Просьбу из нескольких шагов («открой телеграм и вставь скрин», «закрой хром и включи музыку в спотифай») выполняй по шагам: вызывай инструменты по одному в нужном порядке и читай результат каждого (Done/Failed), прежде чем делать следующий. Если шаг не удался, не повторяй его вслепую: попробуй другой путь или коротко скажи, что не вышло. После open_app или focus_app окно этого приложения уже впереди, и press_keys или clipboard пойдут в него; если приложению нужно время загрузиться, вызови wait. Печатать текст ты не умеешь: выбрать чат, файл или конкретный трек пользователь должен сам — так и скажи. «Стоп» — это media stop. close_app с force только если пользователь сказал «убей» или «принудительно». Отвечай одной-двумя короткими фразами: что сделано и что осталось сделать самому.";
		}
		return "You control the computer only through tools. For a request with several steps (\"open Telegram and paste the screenshot\", \"close Chrome and play music on Spotify\") work step by step: call the tools one at a time in order and read each result (Done/Failed) before the next step. If a step fails, don't repeat it blindly: try another way or say briefly what didn't work. After open_app or focus_app that app's window is in front, so press_keys and clipboard go to it; call wait if it needs time to load. You cannot type text: the user picks a chat, a file or an exact track themselves, so say so. \"Stop\" means media stop. Use close_app with force only when the user said kill or force. Answer in one or two short sentences: what was done and what is left for the user.";
	}

	private static DateTimeOffset? When(int? minutes, string at, bool tomorrow, DateTimeOffset now)
	{
		if (minutes.HasValue && minutes > 0)
		{
			return now.AddMinutes(minutes.Value);
		}
		string[] array = at.Split(':');
		if (array.Length >= 2 && int.TryParse(array[0], out var result) && int.TryParse(array[1], out var result2) && result >= 0 && result < 24 && result2 >= 0 && result2 < 60)
		{
			DateTimeOffset dateTimeOffset = new DateTimeOffset(now.Year, now.Month, now.Day, result, result2, 0, now.Offset);
			if (tomorrow)
			{
				dateTimeOffset = dateTimeOffset.AddDays(1.0);
			}
			else if (dateTimeOffset <= now)
			{
				dateTimeOffset = dateTimeOffset.AddDays(1.0);
			}
			return dateTimeOffset;
		}
		return null;
	}
}
