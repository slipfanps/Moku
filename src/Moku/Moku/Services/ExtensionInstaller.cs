using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading.Tasks;
using Moku.Configuration;
using Moku.Core.Integrations;

namespace Moku.Services;

internal static class ExtensionInstaller
{
	private const long MaxPackageBytes = 67108864L;

	private const long MaxUnpackedBytes = 268435456L;

	private static readonly HttpClient Http = CreateClient();

	public static string Folder => Path.Combine(AppPaths.DataDirectory, "extensions");

	private static HttpClient CreateClient()
	{
		HttpClient httpClient = new HttpClient();
		httpClient.Timeout = TimeSpan.FromSeconds(60L);
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0");
		return httpClient;
	}

	public static async Task<(BrowserExtension? Extension, string Message)> FromStoreAsync(string link)
	{
		string id = ChromeStore.ExtensionId(link);
		if (id == null)
		{
			return (Extension: null, Message: "That isn't a Chrome Web Store link. Open the extension's page in the store and copy the address.");
		}
		try
		{
			using HttpResponseMessage response = await Http.GetAsync(ChromeStore.DownloadUrl(id), HttpCompletionOption.ResponseHeadersRead);
			if (!response.IsSuccessStatusCode)
			{
				return (Extension: null, Message: $"The store didn't hand over that extension ({response.StatusCode}).");
			}
			if (response.Content.Headers.ContentLength > 67108864)
			{
				return (Extension: null, Message: "That extension is too large to add.");
			}
			byte[] array = await ReadCappedAsync(response, 67108864L);
			if (array == null)
			{
				return (Extension: null, Message: "That extension is too large to add.");
			}
			int num = CrxPackage.ZipOffset(array);
			if (num < 0)
			{
				return (Extension: null, Message: "The store sent something that isn't an extension package.");
			}
			string text = Path.Combine(Folder, id);
			if (Directory.Exists(text))
			{
				Directory.Delete(text, recursive: true);
			}
			Directory.CreateDirectory(text);
			using (ZipArchive zip = new ZipArchive(new MemoryStream(array, num, array.Length - num), ZipArchiveMode.Read))
			{
				Unzip(zip, text);
			}
			string path = Path.Combine(text, "_metadata");
			if (Directory.Exists(path))
			{
				Directory.Delete(path, recursive: true);
			}
			string text2 = NameOf(text);
			if (text2 == null)
			{
				Directory.Delete(text, recursive: true);
				return (Extension: null, Message: "That package has no extension manifest.");
			}
			Log.Write($"Extension added: {text2} ({id})");
			return (Extension: new BrowserExtension(id, text2, text), Message: "");
		}
		catch (Exception ex) when (((ex is HttpRequestException || ex is TaskCanceledException || ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Extension download: " + ex.Message);
			return (Extension: null, Message: "Couldn't download it: " + ex.Message);
		}
	}

	private static async Task<byte[]?> ReadCappedAsync(HttpResponseMessage response, long max)
	{
		byte[] result;
		await using (Stream stream = await response.Content.ReadAsStreamAsync())
		{
			using MemoryStream body = new MemoryStream();
			byte[] buffer = new byte[81920];
			while (true)
			{
				int num;
				if ((num = await stream.ReadAsync(buffer)) > 0)
				{
					if (body.Length + num > max)
					{
						result = null;
						break;
					}
					body.Write(buffer, 0, num);
					continue;
				}
				result = body.ToArray();
				break;
			}
		}
		return result;
	}

	public static (BrowserExtension? Extension, string Message) FromFolder(string folder)
	{
		if (File.Exists(Path.Combine(folder, "manifest.json")))
		{
			string text = NameOf(folder);
			if (text != null)
			{
				return (Extension: new BrowserExtension("folder-" + Path.GetFileName(folder.TrimEnd('\\', '/')).ToLowerInvariant(), text, folder), Message: "");
			}
		}
		return (Extension: null, Message: "That folder has no extension manifest (manifest.json).");
	}

	public static void Delete(BrowserExtension extension)
	{
		try
		{
			string fullPath = Path.GetFullPath(extension.Folder);
			if (fullPath.StartsWith(Path.GetFullPath(Folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && Directory.Exists(fullPath))
			{
				Directory.Delete(fullPath, recursive: true);
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Extension files: " + ex.Message);
		}
	}

	public static ShimChange Shim(string folder)
	{
		ShimChange shimChange = ShimChange.None;
		try
		{
			if (!Path.GetFullPath(folder).StartsWith(Path.GetFullPath(Folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
			{
				return ShimChange.None;
			}
			string path = Path.Combine(folder, "manifest.json");
			if (!File.Exists(path))
			{
				return ShimChange.None;
			}
			string path2 = Path.Combine(folder, "moku-shim.js");
			if (!File.Exists(path2) || File.ReadAllText(path2) != "// Moku: chrome.windows and chrome.tabs as an extension expects them in Chrome.\n(() => {\n  try {\n    const api = globalThis.chrome;\n    if (!api || !api.tabs || (api.tabs.create && api.tabs.create.moku)) return;\n\n    // Called with a callback underneath, which Manifest V2 and V3 both take; the caller\n    // gets a promise or its own callback, as it asked. fix adjusts the arguments, map the answer.\n    const wrap = (target, name, fix, map) => {\n      const original = target && target[name];\n      if (typeof original !== 'function') return;\n      const shim = (...args) => {\n        const callback = typeof args[args.length - 1] === 'function' ? args.pop() : null;\n        const fixed = fix(args);\n        if (callback) { original.apply(target, [...fixed, result => callback(map(result))]); return undefined; }\n        return new Promise((resolve, reject) => original.apply(target, [...fixed, result => {\n          const error = api.runtime && api.runtime.lastError;\n          if (error) reject(new Error(error.message)); else resolve(map(result));\n        }]));\n      };\n      shim.moku = true;\n      target[name] = shim;\n    };\n\n    // WebView2's windows are \"popup\" windows; to an extension they are the browser's normal ones.\n    const normal = w => (w && w.type === 'popup' ? { ...w, type: 'normal' } : w);\n    const widen = f => (f && Array.isArray(f.windowTypes) && f.windowTypes.includes('normal') && !f.windowTypes.includes('popup')\n      ? { ...f, windowTypes: [...f.windowTypes, 'popup'] } : f);\n    const first = args => (args.length ? [widen(args[0]), ...args.slice(1)] : args);\n    wrap(api.windows, 'getAll', first, ws => (Array.isArray(ws) ? ws.map(normal) : ws));\n    wrap(api.windows, 'getCurrent', first, normal);\n    wrap(api.windows, 'getLastFocused', first, normal);\n    wrap(api.windows, 'get', args => (args.length > 1 ? [args[0], widen(args[1]), ...args.slice(2)] : args), normal);\n    wrap(api.tabs, 'query', args => {\n      const q = args[0];\n      if (!q || q.windowType !== 'normal') return args;\n      const { windowType, ...rest } = q;\n      return [rest, ...args.slice(1)];\n    }, tabs => tabs);\n\n    // chrome.tabs.create answers with the tab it opened, which WebView2 leaves out: the\n    // tab WebView2 reports as created next is the one.\n    const tabs = api.tabs;\n    const create = tabs.create;\n    if (typeof create !== 'function' || !tabs.onCreated) return;\n    const waiting = [];\n    const unwait = finish => { const i = waiting.indexOf(finish); if (i >= 0) waiting.splice(i, 1); };\n    tabs.onCreated.addListener(tab => { const next = waiting.shift(); if (next) next(tab); });\n    const opened = (...args) => {\n      const callback = typeof args[args.length - 1] === 'function' ? args.pop() : null;\n      const answer = new Promise((resolve, reject) => {\n        let done = false;\n        const finish = tab => { if (!done) { done = true; unwait(finish); resolve(tab); } };\n        waiting.push(finish);\n        setTimeout(() => finish(undefined), 5000);\n        create.apply(tabs, [...args, tab => {\n          const error = api.runtime && api.runtime.lastError;\n          if (error) { if (!done) { done = true; unwait(finish); reject(new Error(error.message)); } }\n          else if (tab && typeof tab.id === 'number') finish(tab);\n        }]);\n      });\n      if (callback) { answer.then(callback, () => callback()); return undefined; }\n      return answer;\n    };\n    opened.moku = true;\n    tabs.create = opened;\n  } catch (error) {\n    // never in the way of the extension's own code\n  }\n})();\n")
			{
				File.WriteAllText(path2, "// Moku: chrome.windows and chrome.tabs as an extension expects them in Chrome.\n(() => {\n  try {\n    const api = globalThis.chrome;\n    if (!api || !api.tabs || (api.tabs.create && api.tabs.create.moku)) return;\n\n    // Called with a callback underneath, which Manifest V2 and V3 both take; the caller\n    // gets a promise or its own callback, as it asked. fix adjusts the arguments, map the answer.\n    const wrap = (target, name, fix, map) => {\n      const original = target && target[name];\n      if (typeof original !== 'function') return;\n      const shim = (...args) => {\n        const callback = typeof args[args.length - 1] === 'function' ? args.pop() : null;\n        const fixed = fix(args);\n        if (callback) { original.apply(target, [...fixed, result => callback(map(result))]); return undefined; }\n        return new Promise((resolve, reject) => original.apply(target, [...fixed, result => {\n          const error = api.runtime && api.runtime.lastError;\n          if (error) reject(new Error(error.message)); else resolve(map(result));\n        }]));\n      };\n      shim.moku = true;\n      target[name] = shim;\n    };\n\n    // WebView2's windows are \"popup\" windows; to an extension they are the browser's normal ones.\n    const normal = w => (w && w.type === 'popup' ? { ...w, type: 'normal' } : w);\n    const widen = f => (f && Array.isArray(f.windowTypes) && f.windowTypes.includes('normal') && !f.windowTypes.includes('popup')\n      ? { ...f, windowTypes: [...f.windowTypes, 'popup'] } : f);\n    const first = args => (args.length ? [widen(args[0]), ...args.slice(1)] : args);\n    wrap(api.windows, 'getAll', first, ws => (Array.isArray(ws) ? ws.map(normal) : ws));\n    wrap(api.windows, 'getCurrent', first, normal);\n    wrap(api.windows, 'getLastFocused', first, normal);\n    wrap(api.windows, 'get', args => (args.length > 1 ? [args[0], widen(args[1]), ...args.slice(2)] : args), normal);\n    wrap(api.tabs, 'query', args => {\n      const q = args[0];\n      if (!q || q.windowType !== 'normal') return args;\n      const { windowType, ...rest } = q;\n      return [rest, ...args.slice(1)];\n    }, tabs => tabs);\n\n    // chrome.tabs.create answers with the tab it opened, which WebView2 leaves out: the\n    // tab WebView2 reports as created next is the one.\n    const tabs = api.tabs;\n    const create = tabs.create;\n    if (typeof create !== 'function' || !tabs.onCreated) return;\n    const waiting = [];\n    const unwait = finish => { const i = waiting.indexOf(finish); if (i >= 0) waiting.splice(i, 1); };\n    tabs.onCreated.addListener(tab => { const next = waiting.shift(); if (next) next(tab); });\n    const opened = (...args) => {\n      const callback = typeof args[args.length - 1] === 'function' ? args.pop() : null;\n      const answer = new Promise((resolve, reject) => {\n        let done = false;\n        const finish = tab => { if (!done) { done = true; unwait(finish); resolve(tab); } };\n        waiting.push(finish);\n        setTimeout(() => finish(undefined), 5000);\n        create.apply(tabs, [...args, tab => {\n          const error = api.runtime && api.runtime.lastError;\n          if (error) { if (!done) { done = true; unwait(finish); reject(new Error(error.message)); } }\n          else if (tab && typeof tab.id === 'number') finish(tab);\n        }]);\n      });\n      if (callback) { answer.then(callback, () => callback()); return undefined; }\n      return answer;\n    };\n    opened.moku = true;\n    tabs.create = opened;\n  } catch (error) {\n    // never in the way of the extension's own code\n  }\n})();\n");
				shimChange = ShimChange.Files;
			}
			string worker;
			string wrapper;
			bool module;
			string text = ExtensionShim.Manifest(File.ReadAllText(path), out worker, out wrapper, out module);
			if (text != null)
			{
				if (worker != null && wrapper != null)
				{
					string fullPath = Path.GetFullPath(Path.Combine(folder, wrapper.Replace('/', Path.DirectorySeparatorChar)));
					if (!fullPath.StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
					{
						return shimChange;
					}
					File.WriteAllText(fullPath, ExtensionShim.Worker(worker, module));
				}
				File.WriteAllText(path, text);
				shimChange = ShimChange.Manifest;
			}
			foreach (string item in Directory.EnumerateFiles(folder, "*.html", SearchOption.AllDirectories))
			{
				string text2 = ExtensionShim.Html(File.ReadAllText(item));
				if (text2 != null)
				{
					File.WriteAllText(item, text2);
					if (shimChange == ShimChange.None)
					{
						shimChange = ShimChange.Files;
					}
				}
			}
			if (shimChange != 0)
			{
				Log.Write($"Extension shim put into {Path.GetFileName(folder)} ({shimChange})");
			}
			return shimChange;
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Extension shim: " + ex.Message);
			return shimChange;
		}
	}

	private static void Unzip(ZipArchive zip, string target)
	{
		string value = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
		long num = 0L;
		foreach (ZipArchiveEntry entry in zip.Entries)
		{
			string fullPath = Path.GetFullPath(Path.Combine(target, entry.FullName));
			if (!fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidDataException("A file in the package points outside its folder.");
			}
			if (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
			{
				Directory.CreateDirectory(fullPath);
				continue;
			}
			num += entry.Length;
			if (num > 268435456)
			{
				throw new InvalidDataException("The package unpacks to more than it should.");
			}
			Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
			entry.ExtractToFile(fullPath, overwrite: true);
		}
	}

	private static string? NameOf(string folder)
	{
		string path = Path.Combine(folder, "manifest.json");
		if (!File.Exists(path))
		{
			return null;
		}
		string manifestJson = File.ReadAllText(path);
		string locale = ExtensionManifest.DefaultLocale(manifestJson);
		return ExtensionManifest.Name(manifestJson, delegate(string key)
		{
			string path2 = Path.Combine(folder, "_locales", locale, "messages.json");
			return (!File.Exists(path2)) ? null : ExtensionManifest.Message(File.ReadAllText(path2), key);
		});
	}
}
