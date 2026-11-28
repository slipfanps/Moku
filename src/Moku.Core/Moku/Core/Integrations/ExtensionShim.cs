using System;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Moku.Core.Integrations;

public static partial class ExtensionShim
{
	public const string ScriptFile = "moku-shim.js";

	public const string WorkerFile = "moku-background.js";

	public const string Script = "// Moku: chrome.windows and chrome.tabs as an extension expects them in Chrome.\n(() => {\n  try {\n    const api = globalThis.chrome;\n    if (!api || !api.tabs || (api.tabs.create && api.tabs.create.moku)) return;\n\n    // Called with a callback underneath, which Manifest V2 and V3 both take; the caller\n    // gets a promise or its own callback, as it asked. fix adjusts the arguments, map the answer.\n    const wrap = (target, name, fix, map) => {\n      const original = target && target[name];\n      if (typeof original !== 'function') return;\n      const shim = (...args) => {\n        const callback = typeof args[args.length - 1] === 'function' ? args.pop() : null;\n        const fixed = fix(args);\n        if (callback) { original.apply(target, [...fixed, result => callback(map(result))]); return undefined; }\n        return new Promise((resolve, reject) => original.apply(target, [...fixed, result => {\n          const error = api.runtime && api.runtime.lastError;\n          if (error) reject(new Error(error.message)); else resolve(map(result));\n        }]));\n      };\n      shim.moku = true;\n      target[name] = shim;\n    };\n\n    // WebView2's windows are \"popup\" windows; to an extension they are the browser's normal ones.\n    const normal = w => (w && w.type === 'popup' ? { ...w, type: 'normal' } : w);\n    const widen = f => (f && Array.isArray(f.windowTypes) && f.windowTypes.includes('normal') && !f.windowTypes.includes('popup')\n      ? { ...f, windowTypes: [...f.windowTypes, 'popup'] } : f);\n    const first = args => (args.length ? [widen(args[0]), ...args.slice(1)] : args);\n    wrap(api.windows, 'getAll', first, ws => (Array.isArray(ws) ? ws.map(normal) : ws));\n    wrap(api.windows, 'getCurrent', first, normal);\n    wrap(api.windows, 'getLastFocused', first, normal);\n    wrap(api.windows, 'get', args => (args.length > 1 ? [args[0], widen(args[1]), ...args.slice(2)] : args), normal);\n    wrap(api.tabs, 'query', args => {\n      const q = args[0];\n      if (!q || q.windowType !== 'normal') return args;\n      const { windowType, ...rest } = q;\n      return [rest, ...args.slice(1)];\n    }, tabs => tabs);\n\n    // chrome.tabs.create answers with the tab it opened, which WebView2 leaves out: the\n    // tab WebView2 reports as created next is the one.\n    const tabs = api.tabs;\n    const create = tabs.create;\n    if (typeof create !== 'function' || !tabs.onCreated) return;\n    const waiting = [];\n    const unwait = finish => { const i = waiting.indexOf(finish); if (i >= 0) waiting.splice(i, 1); };\n    tabs.onCreated.addListener(tab => { const next = waiting.shift(); if (next) next(tab); });\n    const opened = (...args) => {\n      const callback = typeof args[args.length - 1] === 'function' ? args.pop() : null;\n      const answer = new Promise((resolve, reject) => {\n        let done = false;\n        const finish = tab => { if (!done) { done = true; unwait(finish); resolve(tab); } };\n        waiting.push(finish);\n        setTimeout(() => finish(undefined), 5000);\n        create.apply(tabs, [...args, tab => {\n          const error = api.runtime && api.runtime.lastError;\n          if (error) { if (!done) { done = true; unwait(finish); reject(new Error(error.message)); } }\n          else if (tab && typeof tab.id === 'number') finish(tab);\n        }]);\n      });\n      if (callback) { answer.then(callback, () => callback()); return undefined; }\n      return answer;\n    };\n    opened.moku = true;\n    tabs.create = opened;\n  } catch (error) {\n    // never in the way of the extension's own code\n  }\n})();\n";

	private static readonly JsonSerializerOptions Indented = new JsonSerializerOptions
	{
		WriteIndented = true,
		Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
	};

	public static string? Manifest(string manifestJson, out string? worker, out string? wrapper, out bool module)
	{
		worker = null;
		wrapper = null;
		module = false;
		JsonNode jsonNode;
		try
		{
			JsonDocumentOptions documentOptions = new JsonDocumentOptions
			{
				CommentHandling = JsonCommentHandling.Skip,
				AllowTrailingCommas = true
			};
			jsonNode = JsonNode.Parse(manifestJson, null, documentOptions);
		}
		catch (JsonException)
		{
			return null;
		}
		if (!(jsonNode is JsonObject jsonObject) || !(jsonObject["background"] is JsonObject jsonObject2))
		{
			return null;
		}
		if (jsonObject2["service_worker"] is JsonValue jsonValue && jsonValue.TryGetValue<string>(out string value) && value.Length > 0)
		{
			value = value.TrimStart('/');
			if (value == "moku-background.js" || value.EndsWith("/moku-background.js", StringComparison.Ordinal))
			{
				return null;
			}
			int num = value.LastIndexOf('/');
			worker = value;
			wrapper = ((num < 0) ? "moku-background.js" : (value.Substring(0, num + 1) + "moku-background.js"));
			module = jsonObject2["type"] is JsonValue jsonValue2 && jsonValue2.TryGetValue<string>(out string value2) && value2 == "module";
			jsonObject2["service_worker"] = wrapper;
			return jsonObject.ToJsonString(Indented);
		}
		if (jsonObject2["scripts"] is JsonArray jsonArray)
		{
			if (jsonArray.Any((JsonNode s) => s is JsonValue jsonValue3 && jsonValue3.TryGetValue<string>(out string value3) && value3.TrimStart('/') == "moku-shim.js"))
			{
				return null;
			}
			jsonArray.Insert(0, "moku-shim.js");
			return jsonObject.ToJsonString(Indented);
		}
		return null;
	}

	public static string Worker(string originalWorker, bool module)
	{
		if (module)
		{
			return $"import \"/{"moku-shim.js"}\";\nimport \"/{originalWorker}\";\n";
		}
		return $"try {{ importScripts(\"/{"moku-shim.js"}\"); }} catch (error) {{ }}\nimportScripts(\"/{originalWorker}\");\n";
	}

	public static string? Html(string html)
	{
		if (html.Contains("moku-shim.js", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		string text = "<script src=\"/moku-shim.js\"></script>";
		Regex[] array = new Regex[3]
		{
			HeadTag(),
			HtmlTag(),
			DoctypeTag()
		};
		for (int i = 0; i < array.Length; i++)
		{
			Match match = array[i].Match(html);
			if (match != null && match.Success)
			{
				return html.Insert(match.Index + match.Length, text);
			}
		}
		return text + html;
	}

	[GeneratedRegex("<head(\\s[^>]*)?>", RegexOptions.IgnoreCase)]
	private static partial Regex HeadTag();

	[GeneratedRegex("<html(\\s[^>]*)?>", RegexOptions.IgnoreCase)]
	private static partial Regex HtmlTag();

	[GeneratedRegex("<!doctype[^>]*>", RegexOptions.IgnoreCase)]
	private static partial Regex DoctypeTag();
}
