using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Moku.Services.Assistant;

/// <summary>One downloadable speech model. Nothing here ships in the build; it arrives on first enable.</summary>
public sealed record SpeechModel(string Key, string Title, string Url, long Bytes, string Folder, string CheckFile, string License);

/// <summary>
/// The speech models on disk in <c>%LOCALAPPDATA%\Moku\Assistant\Models</c> (or <c>MOKU_MODELS_DIR</c>),
/// and their download with progress. Archives are .tar.bz2 (unpacked by Windows' own tar.exe) or .zip.
/// </summary>
public static class ModelStore
{
	private const string SherpaReleases = "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/";

	public static readonly SpeechModel Vad = new SpeechModel("vad", "Silero VAD", SherpaReleases + "silero_vad.onnx", 643854L, "silero-vad", "silero_vad.onnx", "MIT");

	public static readonly SpeechModel VoskSmallRu = new SpeechModel("vosk-ru", "Vosk small ru 0.22", "https://alphacephei.com/vosk/models/vosk-model-small-ru-0.22.zip", 46_000_000L, "vosk-model-small-ru-0.22", "am/final.mdl", "Apache-2.0");

	public static readonly SpeechModel StreamingRu = new SpeechModel("zipformer-ru", "Zipformer small ru streaming (int8)", SherpaReleases + "sherpa-onnx-streaming-zipformer-small-ru-vosk-int8-2025-08-16.tar.bz2", 24110855L, "sherpa-onnx-streaming-zipformer-small-ru-vosk-int8-2025-08-16", "tokens.txt", "Apache-2.0");

	public static readonly SpeechModel GigaAmV2 = new SpeechModel("gigaam-v2", "GigaAM v2 CTC (2025)", SherpaReleases + "sherpa-onnx-nemo-ctc-giga-am-v2-russian-2025-04-19.tar.bz2", 166917722L, "sherpa-onnx-nemo-ctc-giga-am-v2-russian-2025-04-19", "tokens.txt", "MIT");

	/// <summary>
	/// GigaAM v3 RNNT (Sber, MIT, 12.2025): the whole-phrase recogniser. Replaces v2 CTC, which glued words
	/// together on fast or casual speech. v2 keeps working until v3 is downloaded.
	/// </summary>
	public static readonly SpeechModel GigaAmV3 = new SpeechModel("gigaam-v3", "GigaAM v3 RNNT (2025)", SherpaReleases + "sherpa-onnx-nemo-transducer-giga-am-v3-russian-2025-12-16.tar.bz2", 167388020L, "sherpa-onnx-nemo-transducer-giga-am-v3-russian-2025-12-16", "joiner.onnx", "MIT");

	/// <summary>The whole-phrase model on disk, newest first; null when neither is downloaded.</summary>
	public static SpeechModel? Offline
	{
		get
		{
			if (IsReady(GigaAmV3))
			{
				return GigaAmV3;
			}
			if (!IsReady(GigaAmV2))
			{
				return null;
			}
			return GigaAmV2;
		}
	}

	public static readonly SpeechModel VoskSmallEn = new SpeechModel("vosk-en", "Vosk small en-us 0.15", "https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip", 41_000_000L, "vosk-model-small-en-us-0.15", "am/final.mdl", "Apache-2.0");

	public static IReadOnlyList<SpeechModel> Needed(string language)
	{
		if (language == "en")
		{
			return new SpeechModel[2] { Vad, VoskSmallEn };
		}
		return new SpeechModel[4] { Vad, VoskSmallRu, StreamingRu, GigaAmV3 };
	}

	public static string Root
	{
		get
		{
			string environmentVariable = Environment.GetEnvironmentVariable("MOKU_MODELS_DIR");
			if (!string.IsNullOrWhiteSpace(environmentVariable))
			{
				return Path.GetFullPath(environmentVariable.Trim());
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moku", "Assistant", "Models");
		}
	}

	public static string PathOf(SpeechModel model)
	{
		return Path.Combine(Root, model.Folder);
	}

	public static bool IsReady(SpeechModel model)
	{
		return File.Exists(Path.Combine(PathOf(model), model.CheckFile));
	}

	/// <summary>True when Moku can listen: every needed model is there, and GigaAM v2 still stands in for v3.</summary>
	public static bool AllReady(string language)
	{
		return Needed(language).All((SpeechModel m) => IsReady(m) || (m == GigaAmV3 && IsReady(GigaAmV2)));
	}

	/// <summary>True when a newer model can be downloaded although Moku already works (GigaAM v2 → v3).</summary>
	public static bool UpgradeAvailable(string language)
	{
		if (AllReady(language))
		{
			return MissingBytes(language) > 0;
		}
		return false;
	}

	public static long MissingBytes(string language)
	{
		return Needed(language).Where((SpeechModel m) => !IsReady(m)).Sum((SpeechModel m) => m.Bytes);
	}

	/// <summary>Files in a model folder matching a pattern, int8 first ("encoder*.onnx").</summary>
	public static string? Find(SpeechModel model, string pattern)
	{
		string path = PathOf(model);
		if (!Directory.Exists(path))
		{
			return null;
		}
		string[] files = Directory.GetFiles(path, pattern, SearchOption.AllDirectories);
		return files.OrderByDescending((string f) => f.Contains("int8", StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
	}

	private static readonly HttpClient Http = CreateHttp();

	private static HttpClient CreateHttp()
	{
		HttpClient httpClient = new HttpClient(new SocketsHttpHandler
		{
			AutomaticDecompression = System.Net.DecompressionMethods.None,
			ConnectTimeout = TimeSpan.FromSeconds(20.0)
		});
		httpClient.Timeout = Timeout.InfiniteTimeSpan;
		httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Moku-Assistant/1.0");
		return httpClient;
	}

	/// <summary>
	/// Downloads every missing model for <paramref name="language"/>. <paramref name="progress"/> gets
	/// (bytes done, bytes total, title). Runs entirely off the UI and island threads.
	/// </summary>
	public static async Task DownloadMissing(string language, Action<long, long, string> progress, CancellationToken cancel)
	{
		List<SpeechModel> list = Needed(language).Where((SpeechModel m) => !IsReady(m)).ToList();
		long total = list.Sum((SpeechModel m) => m.Bytes);
		long done = 0L;
		foreach (SpeechModel model in list)
		{
			long before = done;
			await Download(model, delegate(long got)
			{
				progress(before + Math.Min(got, model.Bytes), total, model.Title);
			}, cancel).ConfigureAwait(continueOnCapturedContext: false);
			done = before + model.Bytes;
			progress(done, total, model.Title);
		}
	}

	private static Task Download(SpeechModel model, Action<long> progress, CancellationToken cancel)
	{
		return Download(model, Root, progress, cancel);
	}

	/// <summary>Downloads one file to <paramref name="path"/> (via a .part file), reporting bytes received.</summary>
	internal static async Task DownloadFile(string url, string path, Action<long> progress, CancellationToken cancel)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
		string part = path + ".part";
		using (HttpResponseMessage response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(continueOnCapturedContext: false))
		{
			response.EnsureSuccessStatusCode();
			await using Stream source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
			await using FileStream target = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
			byte[] buffer = new byte[1 << 16];
			long got = 0L;
			long lastReport = 0L;
			while (true)
			{
				int num = await source.ReadAsync(buffer, cancel).ConfigureAwait(continueOnCapturedContext: false);
				if (num <= 0)
				{
					break;
				}
				await target.WriteAsync(buffer.AsMemory(0, num), cancel).ConfigureAwait(continueOnCapturedContext: false);
				got += num;
				if (got - lastReport > 262144)
				{
					lastReport = got;
					progress(got);
				}
			}
		}
		File.Move(part, path, overwrite: true);
	}

	/// <summary>Downloads and unpacks one model archive into <paramref name="root"/> (speech models, voices).</summary>
	internal static async Task Download(SpeechModel model, string root, Action<long> progress, CancellationToken cancel)
	{
		Directory.CreateDirectory(root);
		string fileName = Path.GetFileName(new Uri(model.Url).AbsolutePath);
		string part = Path.Combine(root, fileName + ".part");
		Log.Write("Assistant: downloading " + model.Title + " from " + model.Url);
		using (HttpResponseMessage response = await Http.GetAsync(model.Url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(continueOnCapturedContext: false))
		{
			response.EnsureSuccessStatusCode();
			await using Stream source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
			await using FileStream target = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
			byte[] buffer = new byte[1 << 16];
			long got = 0L;
			long lastReport = 0L;
			while (true)
			{
				int num = await source.ReadAsync(buffer, cancel).ConfigureAwait(continueOnCapturedContext: false);
				if (num <= 0)
				{
					break;
				}
				await target.WriteAsync(buffer.AsMemory(0, num), cancel).ConfigureAwait(continueOnCapturedContext: false);
				got += num;
				if (got - lastReport > 262144)
				{
					lastReport = got;
					progress(got);
				}
			}
		}
		string folder = Path.Combine(root, model.Folder);
		if (fileName.EndsWith(".onnx", StringComparison.OrdinalIgnoreCase))
		{
			Directory.CreateDirectory(folder);
			File.Move(part, Path.Combine(folder, fileName), overwrite: true);
			return;
		}
		if (fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
		{
			ZipFile.ExtractToDirectory(part, root, overwriteFiles: true);
		}
		else
		{
			await Untar(part, root, cancel).ConfigureAwait(continueOnCapturedContext: false);
		}
		File.Delete(part);
		if (!File.Exists(Path.Combine(folder, model.CheckFile)))
		{
			throw new IOException(model.Title + " unpacked without " + model.CheckFile);
		}
		Log.Write("Assistant: " + model.Title + " ready in " + folder);
	}

	internal static async Task Untar(string archive, string into, CancellationToken cancel)
	{
		string fileName = Path.Combine(Environment.SystemDirectory, "tar.exe");
		ProcessStartInfo startInfo = new ProcessStartInfo(fileName)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardError = true,
			WorkingDirectory = into
		};
		startInfo.ArgumentList.Add("-xjf");
		startInfo.ArgumentList.Add(archive);
		startInfo.ArgumentList.Add("-C");
		startInfo.ArgumentList.Add(into);
		using Process process = Process.Start(startInfo) ?? throw new IOException("tar.exe did not start");
		string error = await process.StandardError.ReadToEndAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
		await process.WaitForExitAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
		if (process.ExitCode != 0)
		{
			throw new IOException("tar.exe failed (" + process.ExitCode + "): " + error.Trim());
		}
	}
}
