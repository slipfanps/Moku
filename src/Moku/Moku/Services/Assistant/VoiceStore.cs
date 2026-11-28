using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Moku.Services.Assistant;

/// <summary>
/// Voice files in <c>%LOCALAPPDATA%\Moku\Assistant\Voices</c> (or <c>MOKU_VOICES_DIR</c>). Nothing is
/// downloaded until the user picks a voice that needs it and presses Download in the Assistant settings.
/// </summary>
public static class VoiceStore
{
	private const string SherpaTts = "https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/";

	public const string SupertonicFolder = "sherpa-onnx-supertonic-3-tts-int8-2026-05-11";

	/// <summary>NuGet's "python" package is a complete CPython (pip and venv included) in a plain zip.</summary>
	private const string PythonPackage = "https://api.nuget.org/v3-flatcontainer/python/3.12.10/python.3.12.10.nupkg";

	/// <summary>Silero models, only from Silero's own server (the URLs in snakers4/silero-models models.yml).</summary>
	private static readonly Dictionary<string, (string Url, long Bytes, string Sha256)> SileroModels = new Dictionary<string, (string, long, string)>(StringComparer.Ordinal)
	{
		[VoiceCatalog.SileroRu] = ("https://models.silero.ai/models/tts/ru/v5_ru.pt", 145382211L, ""),
		[VoiceCatalog.SileroCis] = ("https://models.silero.ai/models/tts/ru/v5_cis_base.pt", 91680514L, "ba41b18f6a707ad93605a162998865e7c087153d2e010a26dd02229dab0e672a")
	};

	/// <summary>Silero's stress model for v5_cis_base (MIT, PyPI), pinned.</summary>
	private const string SileroStressPackage = "silero-stress==1.5";

	private static readonly object SpeakersGate = new object();

	private static readonly Dictionary<string, IReadOnlyList<string>?> SpeakersCache = new Dictionary<string, IReadOnlyList<string>?>(StringComparer.Ordinal);

	/// <summary>Bumped whenever a model's speaker list is (re)discovered, so the settings can refresh the voice list.</summary>
	public static int SpeakersVersion { get; private set; }

	public static string Root
	{
		get
		{
			string environmentVariable = Environment.GetEnvironmentVariable("MOKU_VOICES_DIR");
			if (!string.IsNullOrWhiteSpace(environmentVariable))
			{
				return Path.GetFullPath(environmentVariable.Trim());
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moku", "Assistant", "Voices");
		}
	}

	public static string PiperFolder(string id)
	{
		return Path.Combine(Root, "vits-piper-ru_RU-" + id + "-medium-int8");
	}

	public static string SupertonicPath => Path.Combine(Root, SupertonicFolder);

	public static string SileroDir => Path.Combine(Root, "silero");

	public static string SileroPython => Path.Combine(SileroDir, "python", "python.exe");

	public static string SileroModelPath(string model)
	{
		return Path.Combine(SileroDir, model + ".pt");
	}

	public static string SileroScript => Path.Combine(SileroDir, "silero_helper.py");

	/// <summary>Written by the first installer once Python, PyTorch and v5_ru were all in place.</summary>
	private static string SileroLegacyReady => Path.Combine(SileroDir, "ready.txt");

	private static string SileroRuntimeReady => Path.Combine(SileroDir, "runtime.txt");

	private static string SileroStressReady => Path.Combine(SileroDir, "stress.txt");

	/// <summary>
	/// v5_ru imports scipy when it loads (Silero dropped that only in v5_2_ru), and the PyTorch CPU index does
	/// not carry it, so it comes from PyPI as its own step with its own marker: a runtime installed before this
	/// fix gets it on the next Download instead of failing with «No module named 'scipy'».
	/// </summary>
	private static string SileroScipyReady => Path.Combine(SileroDir, "scipy.txt");

	private const long ScipyBytes = 42000000L;

	/// <summary>Only v5_ru imports scipy (its package's extern list: numpy, scipy.signal); the CIS models need nothing beyond torch.</summary>
	private static bool NeedsScipy(VoiceOption v)
	{
		if (VoiceCatalog.SileroModelOf(v) == "v5_ru")
		{
			return !File.Exists(SileroScipyReady);
		}
		return false;
	}

	private static string SileroModelReady(string model)
	{
		return Path.Combine(SileroDir, "ready-" + model + ".txt");
	}

	private static string SileroSpeakersFile(string model)
	{
		return Path.Combine(SileroDir, "speakers-" + model + ".json");
	}

	private static bool RuntimeReady
	{
		get
		{
			if (File.Exists(SileroPython))
			{
				if (!File.Exists(SileroRuntimeReady))
				{
					return File.Exists(SileroLegacyReady);
				}
				return true;
			}
			return false;
		}
	}

	private static bool ModelReady(string model)
	{
		if (File.Exists(SileroModelPath(model)))
		{
			if (!File.Exists(SileroModelReady(model)))
			{
				if (model == VoiceCatalog.SileroRu)
				{
					return File.Exists(SileroLegacyReady);
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public static bool IsReady(VoiceOption v)
	{
		return v.Engine switch
		{
			VoiceCatalog.Piper => File.Exists(Path.Combine(PiperFolder(v.Id), "ru_RU-" + v.Id + "-medium.onnx")) && Directory.Exists(Path.Combine(PiperFolder(v.Id), "espeak-ng-data")),
			VoiceCatalog.Supertonic => File.Exists(Path.Combine(SupertonicPath, "tts.json")),
			VoiceCatalog.Silero => RuntimeReady && !NeedsScipy(v) && ModelReady(VoiceCatalog.SileroModelOf(v)) && (!VoiceCatalog.NeedsStress(v) || File.Exists(SileroStressReady)),
			VoiceCatalog.Tera => TeraDictionaryReady && File.Exists(Path.Combine(TeraFolder(v.Id), "ready.txt")),
			VoiceCatalog.Tera2 => File.Exists(Path.Combine(Tera2Root, "ready.txt")),
			_ => true,
		};
	}

	// TeraTTS: third-party weights, so each file is pinned to the SHA-256 the Hugging Face repo lists for
	// it and checked after the download (ONNX, nothing executes on load). The dictionary is the same file in
	// every repo and is kept once.
	private const string TeraBase = "https://huggingface.co/TeraTTS/";

	private const string TeraDictionarySha = "0da7b639bf4ff0bf15fd3a31b3d082b1681204cab4b752f00d54a7409290b165";

	private static readonly Dictionary<string, (string Repo, string Sha)> TeraModels = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
	{
		["glados2"] = ("glados2-g2p-vits", "27696246a6dbaa15aa7a02f3972b78b17f2c14e82a754fd59c63ee0639c87086"),
		["glados"] = ("glados-g2p-vits", "51701c57b32aef839ed605c80ba2a48e94e8a17fb037f7ee801b39a8bea67d28"),
		["natasha"] = ("natasha-g2p-vits", "e983400ed88e634f436855fe11ef67116725ad384fd8d52480156b9bf177bc37"),
		["girl_nice"] = ("girl_nice-g2p-vits", "930358a31c43b024e8d4abfd914618318f5cc24aa66215e521769e3967885406")
	};

	public static string TeraRoot => Path.Combine(Root, "teratts");

	public static string TeraDictionaryPath => Path.Combine(TeraRoot, "dictionary.txt");

	private static string TeraDictionaryMarker => Path.Combine(TeraRoot, "dictionary.ok");

	private static bool TeraDictionaryReady
	{
		get
		{
			if (File.Exists(TeraDictionaryPath))
			{
				return File.Exists(TeraDictionaryMarker);
			}
			return false;
		}
	}

	public static string TeraFolder(string id)
	{
		return Path.Combine(TeraRoot, id);
	}

	/// <summary>Config, the shared dictionary (once) and the model; every big file is checked against its pinned hash.</summary>
	private static async Task InstallTera(VoiceOption v, Action<long, long, string> progress, CancellationToken cancel)
	{
		if (!TeraModels.TryGetValue(v.Id, out (string Repo, string Sha) value))
		{
			throw new IOException("Unknown TeraTTS voice " + v.Id);
		}
		string folder = TeraFolder(v.Id);
		Directory.CreateDirectory(folder);
		long total = MissingBytes(v);
		long done = 0L;
		string baseUrl = TeraBase + value.Repo + "/resolve/main/exported/";
		await ModelStore.DownloadFile(baseUrl + "config.json", Path.Combine(folder, "config.json"), delegate
		{
		}, cancel).ConfigureAwait(continueOnCapturedContext: false);
		if (!TeraDictionaryReady)
		{
			await TeraFetch(baseUrl + "dictionary.txt", TeraDictionaryPath, TeraDictionarySha, delegate(long got)
			{
				progress(got, total, "TeraTTS dictionary");
			}, cancel).ConfigureAwait(continueOnCapturedContext: false);
			await File.WriteAllTextAsync(TeraDictionaryMarker, TeraDictionarySha, cancel).ConfigureAwait(continueOnCapturedContext: false);
			done += 95216388L;
		}
		await TeraFetch(baseUrl + "model.onnx", Path.Combine(folder, "model.onnx"), value.Sha, delegate(long got)
		{
			progress(done + got, total, v.Name);
		}, cancel).ConfigureAwait(continueOnCapturedContext: false);
		await File.WriteAllTextAsync(Path.Combine(folder, "ready.txt"), value.Sha, cancel).ConfigureAwait(continueOnCapturedContext: false);
		Log.Write("Assistant: " + v.Name + " installed in " + folder);
	}

	// TeraTTSv2: every file pinned to the SHA-256 its Hugging Face repo lists (the character table, not an LFS
	// file there, to the hash taken when this was written). All ONNX, JSON or .npy: nothing executes on load.
	private const string Tera2Base = "https://huggingface.co/TeraSpace/TeraTTSv2/resolve/main/";

	private static readonly (string Path, string Sha, long Bytes)[] Tera2Files = new(string, string, long)[16]
	{
		("models/text_encoder.onnx", "d59b7911fe9e465988f26bedbf7c34ef9b2c5588d9b0da5f86d41340a3324a12", 27910305L),
		("models/duration_predictor.onnx", "15248b4751493fe48543f01164cd9b74d103b4483c63367a01c344442ebf03d8", 1572411L),
		("models/sampler_distilled_cfg3_8step.onnx", "921a050f19794bf97234ca8ffc0298559eaca466d9f7f3b72ec41dfefb37acc6", 256417643L),
		("models/vocoder.onnx", "d4e4cf9a9b9de8cca28f309c4cb7735327322b5a764ba61dfc3706c3c7942c07", 101416199L),
		("unicode_indexer.json", "c1ed0c0804b836bd0e38170ae7b5b00647d818c5f659fcf21fa0feea950aa04d", 262171L),
		("ruaccent/dictionary/accents.json.gz", "aa460ebba90de00fbbf3d41d121961f605b98667e45efb7920f127473b15515e", 20954156L),
		("ruaccent/dictionary/yo_words.json.gz", "a19fa89a964a0691d9fe4ee384783e3934904891843d8f59a1c480d67947a82a", 548914L),
		("styles/ru_f1/style_ttl.npy", "489cb6d10f3e2528d7ac4b3e4d8b01ca54d44b98d193dd26684b16c3a24bd9a7", 51328L),
		("styles/ru_f1/style_dp.npy", "189e1eabfccf8f0f76a6b10d84ba0fdde18de2ecc2c2e16e3a790f961db95382", 640L),
		("styles/ru_m5/style_ttl.npy", "6eccc64350dcc23a8e790eebd7abbec24b0055e6451d975deffa899885e26e99", 51328L),
		("styles/ru_m5/style_dp.npy", "79741747bb75e0dac2357c089bc923926c4a34fe46b5ce9f85376b14b8e59bf9", 640L),
		("styles/ru_f2/style_ttl.npy", "4947fa632443f8ad8343399ac258f67f1e85e9594cf5d42ef7e18d6f6fa3e763", 51328L),
		("styles/ru_f2/style_dp.npy", "48c10c8c3e6f9016e4ff625425450b99772a9246ffed6b062d236f23863b27d1", 640L),
		("styles/ru_m1/style_ttl.npy", "0a49356abab63262e3183518eacadd9e073681f87b8bfd86f7b5aed0317fbd0c", 51328L),
		("styles/ru_m1/style_dp.npy", "0bbdbe5044f5682152b1fe399f7681424870e03023e857b9706863a6d73bf9e9", 640L),
		("LICENSE", "", 4171L)
	};

	public static string Tera2Root => Path.Combine(Root, "teratts2");

	/// <summary>All four TeraTTSv2 voices in one go: the graphs, the character table, the stress data and the styles; then the stress dictionary is sorted for in-place search.</summary>
	private static async Task InstallTera2(VoiceOption v, Action<long, long, string> progress, CancellationToken cancel)
	{
		string root = Tera2Root;
		Directory.CreateDirectory(root);
		long total = Tera2Files.Sum(f => f.Bytes);
		long done = 0L;
		(string Path, string Sha, long Bytes)[] tera2Files = Tera2Files;
		for (int i = 0; i < tera2Files.Length; i++)
		{
			(string Path, string Sha, long Bytes) file = tera2Files[i];
			string text = Path.Combine(root, file.Path.StartsWith("models/", StringComparison.Ordinal) ? file.Path.Substring("models/".Length) : (file.Path.StartsWith("ruaccent/dictionary/", StringComparison.Ordinal) ? file.Path.Substring("ruaccent/dictionary/".Length) : file.Path));
			Directory.CreateDirectory(Path.GetDirectoryName(text) ?? root);
			long before = done;
			if (!File.Exists(text) || (file.Sha.Length > 0 && !string.Equals(await Sha256Of(text, cancel).ConfigureAwait(continueOnCapturedContext: false), file.Sha, StringComparison.OrdinalIgnoreCase)))
			{
				if (file.Sha.Length > 0)
				{
					await TeraFetch(Tera2Base + file.Path, text, file.Sha, delegate(long got)
					{
						progress(before + got, total, "TeraTTSv2");
					}, cancel).ConfigureAwait(continueOnCapturedContext: false);
				}
				else
				{
					await ModelStore.DownloadFile(Tera2Base + file.Path, text, delegate
					{
					}, cancel).ConfigureAwait(continueOnCapturedContext: false);
				}
			}
			done += file.Bytes;
			progress(done, total, "TeraTTSv2");
		}
		progress(total - 1, total, "TeraTTSv2");
		string accents = Path.Combine(root, "accents.txt");
		await Task.Run(() => TeraStress.BuildSorted(Path.Combine(root, "accents.json.gz"), accents), cancel).ConfigureAwait(continueOnCapturedContext: false);
		await File.WriteAllTextAsync(Path.Combine(root, "ready.txt"), DateTime.Now.ToString("O"), cancel).ConfigureAwait(continueOnCapturedContext: false);
		Log.Write("Assistant: TeraTTSv2 installed in " + root);
	}

	private static async Task TeraFetch(string url, string path, string sha, Action<long> progress, CancellationToken cancel)
	{
		string part = path + ".part";
		await ModelStore.DownloadFile(url, part, progress, cancel).ConfigureAwait(continueOnCapturedContext: false);
		string text = await Sha256Of(part, cancel).ConfigureAwait(continueOnCapturedContext: false);
		if (!string.Equals(text, sha, StringComparison.OrdinalIgnoreCase))
		{
			File.Delete(part);
			throw new IOException(Path.GetFileName(path) + ": SHA-256 " + text + " does not match the pinned " + sha);
		}
		File.Move(part, path, overwrite: true);
	}

	/// <summary>Bytes still to fetch for a voice (0 when it is ready or needs nothing). Silero counts only the parts it lacks.</summary>
	public static long MissingBytes(VoiceOption v)
	{
		if (IsReady(v))
		{
			return 0L;
		}
		if (v.Engine == VoiceCatalog.Tera)
		{
			return 122455264L + (TeraDictionaryReady ? 0 : 95216388L);
		}
		if (v.Engine == VoiceCatalog.Tera2)
		{
			return Tera2Files.Sum(f => f.Bytes);
		}
		if (v.Engine != VoiceCatalog.Silero)
		{
			return v.Bytes;
		}
		string text = VoiceCatalog.SileroModelOf(v);
		long num = ((!RuntimeReady) ? 145000000L : 0L);
		if (NeedsScipy(v))
		{
			num += ScipyBytes;
		}
		if (VoiceCatalog.NeedsStress(v) && !File.Exists(SileroStressReady))
		{
			num += 38701152L;
		}
		if (!File.Exists(SileroModelPath(text)))
		{
			num += SileroModels[text].Bytes;
		}
		return Math.Max(1048576L, num);
	}

	/// <summary>
	/// The speakers a Silero model listed when it was installed (<c>speakers-&lt;model&gt;.json</c>), or null before
	/// that. Read once and kept; <see cref="InstallSilero"/> refreshes it.
	/// </summary>
	public static IReadOnlyList<string>? SileroSpeakers(string model)
	{
		lock (SpeakersGate)
		{
			if (SpeakersCache.TryGetValue(model, out IReadOnlyList<string> value))
			{
				return value;
			}
			IReadOnlyList<string>? readOnlyList = null;
			try
			{
				string path = SileroSpeakersFile(model);
				if (File.Exists(path))
				{
					readOnlyList = JsonSerializer.Deserialize<string[]>(File.ReadAllText(path));
				}
			}
			catch (Exception ex)
			{
				Log.Write("Assistant: Silero speaker list for " + model + " unreadable: " + ex.Message);
			}
			SpeakersCache[model] = readOnlyList;
			return readOnlyList;
		}
	}

	/// <summary>Fetches whatever the voice needs; <paramref name="progress"/> gets (done, total, what).</summary>
	public static async Task Download(VoiceOption v, Action<long, long, string> progress, CancellationToken cancel)
	{
		if (IsReady(v))
		{
			return;
		}
		switch (v.Engine)
		{
		case VoiceCatalog.Piper:
		{
			SpeechModel model = new SpeechModel("piper-" + v.Id, v.Name, SherpaTts + "vits-piper-ru_RU-" + v.Id + "-medium-int8.tar.bz2", v.Bytes, "vits-piper-ru_RU-" + v.Id + "-medium-int8", "ru_RU-" + v.Id + "-medium.onnx", "see MODEL_CARD");
			await ModelStore.Download(model, Root, delegate(long got)
			{
				progress(got, v.Bytes, v.Name);
			}, cancel).ConfigureAwait(continueOnCapturedContext: false);
			break;
		}
		case VoiceCatalog.Supertonic:
		{
			SpeechModel model2 = new SpeechModel("supertonic-3", "Supertonic 3", SherpaTts + SupertonicFolder + ".tar.bz2", v.Bytes, SupertonicFolder, "tts.json", "OpenRAIL-M");
			await ModelStore.Download(model2, Root, delegate(long got)
			{
				progress(got, v.Bytes, "Supertonic 3");
			}, cancel).ConfigureAwait(continueOnCapturedContext: false);
			break;
		}
		case VoiceCatalog.Silero:
			await InstallSilero(v, progress, cancel).ConfigureAwait(continueOnCapturedContext: false);
			break;
		case VoiceCatalog.Tera:
			await InstallTera(v, progress, cancel).ConfigureAwait(continueOnCapturedContext: false);
			break;
		case VoiceCatalog.Tera2:
			await InstallTera2(v, progress, cancel).ConfigureAwait(continueOnCapturedContext: false);
			break;
		}
		progress(1L, 1L, v.Name);
	}

	/// <summary>
	/// Silero has no official ONNX build, so it runs in a small Python helper with CPU PyTorch: a private
	/// CPython from NuGet (14 MB) and torch + numpy from the PyTorch CPU index (about 130 MB), shared by all
	/// Silero voices; silero-stress (39 MB) for the CIS voices; the model the voice needs, only from
	/// models.silero.ai; and <see cref="SileroHelper.Script"/>. The model is then opened once to list its
	/// speakers, which also proves the install works. Nothing touches a system Python.
	/// </summary>
	private static async Task InstallSilero(VoiceOption voice, Action<long, long, string> progress, CancellationToken cancel)
	{
		string model = VoiceCatalog.SileroModelOf(voice);
		long total = MissingBytes(voice);
		long done = 0L;
		Directory.CreateDirectory(SileroDir);
		if (!RuntimeReady)
		{
			if (!File.Exists(SileroPython))
			{
				string nupkg = Path.Combine(SileroDir, "python.nupkg");
				await ModelStore.DownloadFile(PythonPackage, nupkg, delegate(long got)
				{
					progress(got, total, "Python");
				}, cancel).ConfigureAwait(continueOnCapturedContext: false);
				string text = Path.Combine(SileroDir, "python");
				using (ZipArchive zipArchive = ZipFile.OpenRead(nupkg))
				{
					foreach (ZipArchiveEntry entry in zipArchive.Entries)
					{
						if (entry.FullName.StartsWith("tools/", StringComparison.Ordinal) && entry.Name.Length != 0)
						{
							string text2 = Path.GetFullPath(Path.Combine(text, entry.FullName.Substring("tools/".Length)));
							if (!text2.StartsWith(Path.GetFullPath(text), StringComparison.OrdinalIgnoreCase))
							{
								continue;
							}
							Directory.CreateDirectory(Path.GetDirectoryName(text2) ?? text);
							entry.ExtractToFile(text2, overwrite: true);
						}
					}
				}
				File.Delete(nupkg);
			}
			done = 15000000L;
			progress(done, total, "Python");
			await Run(SileroPython, "-m ensurepip --default-pip", null, cancel).ConfigureAwait(continueOnCapturedContext: false);
			done = 20000000L;
			progress(done, total, "PyTorch");
			await Run(SileroPython, "-m pip install --disable-pip-version-check --no-warn-script-location --index-url https://download.pytorch.org/whl/cpu torch numpy", delegate(string line)
			{
				if (line.Contains("Downloading", StringComparison.Ordinal) || line.Contains("Installing", StringComparison.Ordinal))
				{
					progress(Math.Min(140000000L, 20000000L + line.Length * 100000L), total, "PyTorch");
				}
			}, cancel).ConfigureAwait(continueOnCapturedContext: false);
			await Run(SileroPython, "-c \"import torch, numpy; print(torch.__version__)\"", null, cancel).ConfigureAwait(continueOnCapturedContext: false);
			await File.WriteAllTextAsync(SileroRuntimeReady, DateTime.Now.ToString("O"), cancel).ConfigureAwait(continueOnCapturedContext: false);
			done = 145000000L;
		}
		if (NeedsScipy(voice))
		{
			progress(done, total, "SciPy");
			await Run(SileroPython, "-m pip install --disable-pip-version-check --no-warn-script-location scipy", null, cancel).ConfigureAwait(continueOnCapturedContext: false);
			await Run(SileroPython, "-c \"import scipy; print(scipy.__version__)\"", null, cancel).ConfigureAwait(continueOnCapturedContext: false);
			await File.WriteAllTextAsync(SileroScipyReady, DateTime.Now.ToString("O"), cancel).ConfigureAwait(continueOnCapturedContext: false);
			done += ScipyBytes;
			progress(done, total, "SciPy");
		}
		if (VoiceCatalog.NeedsStress(voice) && !File.Exists(SileroStressReady))
		{
			progress(done, total, "silero-stress");
			await Run(SileroPython, "-m pip install --disable-pip-version-check --no-warn-script-location " + SileroStressPackage, null, cancel).ConfigureAwait(continueOnCapturedContext: false);
			await File.WriteAllTextAsync(SileroStressReady, SileroStressPackage, cancel).ConfigureAwait(continueOnCapturedContext: false);
			done += 38701152L;
		}
		(string Url, long Bytes, string Sha256) info = SileroModels[model];
		string path = SileroModelPath(model);
		if (!File.Exists(path))
		{
			long before = done;
			await ModelStore.DownloadFile(info.Url, path, delegate(long got)
			{
				progress(before + got, total, "Silero " + model);
			}, cancel).ConfigureAwait(continueOnCapturedContext: false);
			string sha = await Sha256Of(path, cancel).ConfigureAwait(continueOnCapturedContext: false);
			Log.Write("Assistant: Silero " + model + " downloaded from " + info.Url + ", SHA-256 " + sha + ((info.Sha256.Length == 0) ? "" : ((sha == info.Sha256) ? " (matches the pinned hash)" : (" (pinned " + info.Sha256 + ": the model was updated upstream)"))));
		}
		progress(Math.Max(0L, total - 1048576), total, "Silero " + model);
		await File.WriteAllTextAsync(SileroScript, SileroHelper.Script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancel).ConfigureAwait(continueOnCapturedContext: false);
		string? json = null;
		await Run(SileroPython, "-u \"" + SileroScript + "\" --speakers \"" + SileroDir + "\" " + model, delegate(string line)
		{
			if (line.StartsWith("{", StringComparison.Ordinal))
			{
				json = line;
			}
		}, cancel).ConfigureAwait(continueOnCapturedContext: false);
		string[] speakers = ParseSpeakers(json) ?? throw new IOException("Silero " + model + " did not list its speakers");
		await File.WriteAllTextAsync(SileroSpeakersFile(model), JsonSerializer.Serialize(speakers), cancel).ConfigureAwait(continueOnCapturedContext: false);
		lock (SpeakersGate)
		{
			SpeakersCache[model] = speakers;
			SpeakersVersion++;
		}
		await File.WriteAllTextAsync(SileroModelReady(model), DateTime.Now.ToString("O"), cancel).ConfigureAwait(continueOnCapturedContext: false);
		Log.Write($"Assistant: Silero {model} installed in {SileroDir}: {speakers.Length} speakers, {speakers.Count((string s) => s.StartsWith("ru_", StringComparison.Ordinal))} with ru_");
	}

	/// <summary>The speaker names in the helper's <c>--speakers</c> answer, or null.</summary>
	internal static string[]? ParseSpeakers(string? json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return null;
		}
		try
		{
			JsonNode? jsonNode = JsonNode.Parse(json);
			if (jsonNode?["ok"]?.GetValue<bool>() != true || !(jsonNode["speakers"] is JsonArray source))
			{
				return null;
			}
			return (from n in source
				select n?.GetValue<string>() into s
				where !string.IsNullOrWhiteSpace(s)
				select s).ToArray();
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static async Task<string> Sha256Of(string path, CancellationToken cancel)
	{
		await using FileStream stream = File.OpenRead(path);
		return Convert.ToHexString(await SHA256.HashDataAsync(stream, cancel).ConfigureAwait(continueOnCapturedContext: false)).ToLowerInvariant();
	}

	private static async Task Run(string exe, string arguments, Action<string>? onLine, CancellationToken cancel)
	{
		ProcessStartInfo startInfo = new ProcessStartInfo(exe, arguments)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			WorkingDirectory = SileroDir
		};
		startInfo.Environment["PYTHONNOUSERSITE"] = "1";
		startInfo.Environment["PIP_NO_INPUT"] = "1";
		using Process process = Process.Start(startInfo) ?? throw new IOException(exe + " did not start");
		StringBuilder errors = new StringBuilder();
		process.ErrorDataReceived += delegate(object _, DataReceivedEventArgs e)
		{
			if (e.Data != null)
			{
				lock (errors)
				{
					errors.AppendLine(e.Data);
				}
			}
		};
		process.OutputDataReceived += delegate(object _, DataReceivedEventArgs e)
		{
			if (e.Data != null)
			{
				onLine?.Invoke(e.Data);
			}
		};
		process.BeginErrorReadLine();
		process.BeginOutputReadLine();
		using (cancel.Register(delegate
		{
			try
			{
				process.Kill(entireProcessTree: true);
			}
			catch (Exception)
			{
			}
		}))
		{
			await process.WaitForExitAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
		}
		if (process.ExitCode != 0)
		{
			string text;
			lock (errors)
			{
				text = errors.ToString().Trim();
			}
			string[] array = text.Split('\n');
			throw new IOException(Path.GetFileName(exe) + " " + arguments.Split(' ').Take(3).Aggregate((string a, string b) => a + " " + b) + " failed: " + ((array.Length != 0) ? array[^1].Trim() : ("exit " + process.ExitCode)));
		}
	}
}
