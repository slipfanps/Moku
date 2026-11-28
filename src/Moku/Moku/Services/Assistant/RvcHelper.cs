using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;

namespace Moku.Services.Assistant;

/// <summary>
/// Converts Moku's TTS sentences into the user's own RVC voice (<see cref="RvcVoices"/>), for personal use. It runs
/// <see cref="Script"/> in the Applio install the user chose, with its Python (Moku installs nothing there): started on the first converted sentence,
/// kept warm (contentvec + RMVPE + the voice stay loaded) and stopped after ten idle minutes. Models load with
/// <c>torch.load(weights_only=True)</c>; only a file whose SHA-256 the user approved loads in full. One JSON request
/// per line; Applio's own prints go to stderr. GPU when PyTorch sees one (on this PC an AMD card through ROCm),
/// else the CPU, which is several times slower than real time.
/// </summary>
internal sealed class RvcHelper : IDisposable
{
	// RVC (MIT) through Applio (MIT); the user's models are theirs to have the rights to.
	public const string Script = """
import hashlib, json, os, sys, time

applio, out_dir = os.path.abspath(sys.argv[1]), sys.argv[2]
# Applio prints progress to stdout; the protocol keeps stdout to itself and Applio talks to stderr.
_proto = sys.stdout
sys.stdout = sys.stderr
os.chdir(applio)
sys.path.insert(0, applio)
os.makedirs(out_dir, exist_ok=True)

import numpy as np
import soundfile as sf
import torch
import faiss

if os.environ.get("MOKU_RVC_DEVICE") == "cpu":
    # Applio picks cuda:0 whenever torch sees a GPU (ROCm counts); this makes it choose the CPU.
    torch.cuda.is_available = lambda: False
if getattr(torch.version, "hip", None):
    # MIOpen fails BatchNorm/GRU on consumer AMD cards (gfx1031), which RMVPE needs; without it they run as plain kernels.
    torch.backends.cudnn.enabled = False
from rvc.infer.infer import VoiceConverter
from rvc.lib.utils import load_audio_infer

_torch_load = torch.load
_unsafe = {"path": None}


def _load(f, *args, **kwargs):
    # Applio loads voices with weights_only=True. Only a file whose SHA-256 the user approved loads in full.
    if _unsafe["path"] and isinstance(f, (str, os.PathLike)) and os.path.normcase(os.path.abspath(str(f))) == _unsafe["path"]:
        kwargs["weights_only"] = False
    return _torch_load(f, *args, **kwargs)


torch.load = _load

_read_index = faiss.read_index
_indexes = {}


def _cached_index(path, *args):
    key = (path, os.path.getmtime(path))
    if key not in _indexes:
        _indexes.clear()
        _indexes[key] = _read_index(path, *args)
    return _indexes[key]


faiss.read_index = _cached_index

vc = VoiceConverter()
device = str(vc.config.device)


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def check(req):
    path = req["model"]
    try:
        cpt = _torch_load(path, map_location="cpu", weights_only=True)
    except Exception as e:
        return {"ok": True, "safe": False, "error": str(e).splitlines()[0][:300]}
    if not isinstance(cpt, dict) or "weight" not in cpt or "config" not in cpt:
        return {"ok": True, "safe": True, "usable": False, "error": "not an RVC voice (no weight/config)"}
    return {"ok": True, "safe": True, "usable": True, "sr": cpt["config"][-1], "version": cpt.get("version", "v1"),
            "f0": int(cpt.get("f0", 1)), "embedder": cpt.get("embedder_model") or "contentvec"}


def convert(req):
    path = os.path.abspath(req["model"])
    approved = req.get("unsafe_sha") or ""
    _unsafe["path"] = os.path.normcase(path) if approved and sha256(path) == approved else None
    try:
        t0 = time.time()
        vc.get_vc(path, 0)
    finally:
        _unsafe["path"] = None
    t_model = time.time() - t0
    embedder = (vc.cpt.get("embedder_model") if isinstance(vc.cpt, dict) else None) or "contentvec"
    if not os.path.isdir(os.path.join(applio, "rvc", "models", "embedders", embedder)):
        embedder = "contentvec"
    if not vc.hubert_model or vc.last_embedder_model != embedder:
        vc.load_hubert(embedder)
        vc.last_embedder_model = embedder
    audio = load_audio_infer(req["input"], 16000)
    peak = np.abs(audio).max() / 0.95
    if peak > 1:
        audio /= peak
    index = (req.get("index") or "").strip()
    t1 = time.time()
    out = vc.vc.pipeline(model=vc.hubert_model, net_g=vc.net_g, sid=0, audio=audio, pitch=int(req.get("pitch", 0)),
                         f0_method=req.get("f0_method", "rmvpe"), file_index=index, index_rate=float(req.get("index_rate", 0.5)),
                         pitch_guidance=vc.use_f0, volume_envelope=1.0, version=vc.version, protect=float(req.get("protect", 0.33)),
                         f0_autotune=False, f0_autotune_strength=1.0, proposed_pitch=False, proposed_pitch_threshold=155.0)
    target = os.path.join(out_dir, "r%d.wav" % (int(time.time() * 1000) % 8))
    sf.write(target, out, vc.tgt_sr, subtype="PCM_16")
    return {"ok": True, "path": target, "ms": int((time.time() - t1) * 1000), "load_ms": int(t_model * 1000), "device": device}


print(json.dumps({"ready": True, "device": device, "torch": torch.__version__}), file=_proto, flush=True)
for line in sys.stdin:
    line = line.strip()
    if not line:
        continue
    if line == "QUIT":
        break
    try:
        req = json.loads(line)
        print(json.dumps(check(req) if req.get("cmd") == "check" else convert(req)), file=_proto, flush=True)
    except Exception as e:
        print(json.dumps({"ok": False, "error": repr(e)[:400]}), file=_proto, flush=True)
""";

	public static readonly RvcHelper Shared = new RvcHelper();

	private Process? _process;

	private string _started = "";

	private readonly object _gate = new object();

	private DateTime _lastUse;

	private Timer? _idle;

	/// <summary>"cuda:0" or "cpu" once the helper runs.</summary>
	public string Device { get; private set; } = "";

	private static string Folder => Path.Combine(VoiceStore.Root, "rvc");

	private static string ScriptPath => Path.Combine(Folder, "rvc_helper.py");

	/// <summary>Runs the safe load on a model: can it load as plain tensors, and is it an RVC voice?</summary>
	public RvcCheck Check(RvcModel model, AssistantSettings settings, CancellationToken cancel)
	{
		JsonObject request = new JsonObject
		{
			["cmd"] = "check",
			["model"] = model.PthPath
		};
		JsonNode jsonNode = Ask(request, settings, TimeSpan.FromSeconds(60.0), cancel);
		bool flag = jsonNode["safe"]?.GetValue<bool>() ?? false;
		bool flag2 = flag && (jsonNode["usable"]?.GetValue<bool>() ?? false);
		string detail = (flag2 ? $"RVC {jsonNode["version"]}, {jsonNode["sr"]} Hz" : (jsonNode["error"]?.ToString() ?? ""));
		RvcCheck rvcCheck = new RvcCheck(flag, flag2, detail);
		RvcVoices.Remember(model, rvcCheck);
		return rvcCheck;
	}

	/// <summary>The clip in the model's voice. Throws when the model may not or cannot load.</summary>
	public VoiceClip Convert(VoiceClip clip, RvcModel model, AssistantSettings settings, CancellationToken cancel)
	{
		RvcCheck? rvcCheck = RvcVoices.CheckOf(model) ?? Check(model, settings, cancel);
		bool flag = RvcVoices.Allowed(settings, model);
		if (!rvcCheck.Safe && !flag)
		{
			throw new InvalidOperationException(model.Name + " does not load in safe mode and was not allowed to load without the check");
		}
		if (rvcCheck.Safe && !rvcCheck.Usable)
		{
			throw new InvalidOperationException(model.Name + " is not an RVC voice: " + rvcCheck.Detail);
		}
		Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "moku-rvc"));
		string text = Path.Combine(Path.GetTempPath(), "moku-rvc", "in.wav");
		File.WriteAllBytes(text, clip.ToWav());
		JsonObject request = new JsonObject
		{
			["model"] = model.PthPath,
			["index"] = model.IndexPath,
			["input"] = text,
			["pitch"] = settings.RvcPitch,
			["index_rate"] = 0.5,
			["protect"] = 0.33,
			["unsafe_sha"] = ((flag && !rvcCheck.Safe) ? RvcVoices.Sha256(model.PthPath) : "")
		};
		JsonNode jsonNode = Ask(request, settings, TimeSpan.FromSeconds(90.0), cancel);
		Log.Write($"Assistant: RVC {model.Name} on {Device}: {jsonNode["ms"]} ms for {clip.Seconds:0.0} s");
		return VoiceClip.FromWav(File.ReadAllBytes(jsonNode["path"]?.GetValue<string>() ?? throw new IOException("RVC helper gave no file")));
	}

	private JsonNode Ask(JsonObject request, AssistantSettings settings, TimeSpan timeout, CancellationToken cancel)
	{
		lock (_gate)
		{
			EnsureStarted(settings, cancel);
			Process process = _process ?? throw new IOException("RVC helper is not running");
			process.StandardInput.WriteLine(request.ToJsonString());
			process.StandardInput.Flush();
			JsonNode? jsonNode;
			do
			{
				string text = ReadLine(process, timeout, cancel) ?? throw new IOException("RVC helper stopped answering");
				jsonNode = (text.StartsWith("{", StringComparison.Ordinal) ? JsonNode.Parse(text) : null);
			}
			while (jsonNode == null);
			_lastUse = DateTime.UtcNow;
			if (jsonNode["ok"]?.GetValue<bool>() != true)
			{
				throw new IOException("RVC: " + jsonNode["error"]);
			}
			return jsonNode;
		}
	}

	private void EnsureStarted(AssistantSettings settings, CancellationToken cancel)
	{
		(string Folder, string Python)? tuple = RvcVoices.FindApplio(settings.RvcApplio);
		if (!tuple.HasValue)
		{
			throw new FileNotFoundException("no Applio folder is set");
		}
		string text = tuple.Value.Folder + "|" + settings.RvcDevice;
		if (_process != null && !_process.HasExited && _started == text)
		{
			return;
		}
		StopLocked();
		Directory.CreateDirectory(Folder);
		string text2 = (File.Exists(ScriptPath) ? File.ReadAllText(ScriptPath) : "");
		if (text2.Replace("\r\n", "\n") != Script.Replace("\r\n", "\n"))
		{
			File.WriteAllText(ScriptPath, Script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		ProcessStartInfo processStartInfo = new ProcessStartInfo(tuple.Value.Python)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
			WorkingDirectory = tuple.Value.Folder
		};
		processStartInfo.ArgumentList.Add("-u");
		processStartInfo.ArgumentList.Add(ScriptPath);
		processStartInfo.ArgumentList.Add(tuple.Value.Folder);
		processStartInfo.ArgumentList.Add(Path.Combine(Path.GetTempPath(), "moku-rvc"));
		processStartInfo.Environment["PYTHONNOUSERSITE"] = "1";
		processStartInfo.Environment["PYTHONIOENCODING"] = "utf-8";
		processStartInfo.Environment["MOKU_RVC_DEVICE"] = settings.RvcDevice;
		Process process = Process.Start(processStartInfo) ?? throw new IOException("RVC helper did not start");
		process.ErrorDataReceived += delegate(object _, DataReceivedEventArgs e)
		{
			if (!string.IsNullOrWhiteSpace(e.Data) && (e.Data.Contains("Error", StringComparison.Ordinal) || e.Data.Contains("[!]", StringComparison.Ordinal) || e.Data.Contains("Traceback", StringComparison.Ordinal)))
			{
				Log.Write("RVC helper: " + e.Data);
			}
		};
		process.BeginErrorReadLine();
		try
		{
			process.PriorityClass = ProcessPriorityClass.BelowNormal;
		}
		catch (Exception)
		{
		}
		_process = process;
		_started = text;
		string? text3 = ReadLine(process, TimeSpan.FromSeconds(120.0), cancel);
		JsonNode? jsonNode = ((text3 != null && text3.StartsWith("{", StringComparison.Ordinal)) ? JsonNode.Parse(text3) : null);
		if (jsonNode?["ready"]?.GetValue<bool>() != true)
		{
			StopLocked();
			throw new IOException("RVC helper did not get ready (" + (text3 ?? "no answer") + ")");
		}
		Device = jsonNode["device"]?.ToString() ?? "";
		Log.Write($"Assistant: RVC helper ready in {stopwatch.ElapsedMilliseconds} ms on {Device} (Applio {tuple.Value.Folder}, torch {jsonNode["torch"]})");
		_lastUse = DateTime.UtcNow;
		_idle?.Dispose();
		_idle = new Timer(delegate
		{
			if (DateTime.UtcNow - _lastUse > TimeSpan.FromMinutes(10.0))
			{
				Log.Write("Assistant: RVC helper idle, stopping it.");
				Stop();
			}
		}, null, 60000, 60000);
	}

	private static string? ReadLine(Process process, TimeSpan timeout, CancellationToken cancel)
	{
		System.Threading.Tasks.Task<string?> task = process.StandardOutput.ReadLineAsync(cancel).AsTask();
		try
		{
			if (!task.Wait(timeout, cancel))
			{
				return null;
			}
		}
		catch (AggregateException)
		{
			return null;
		}
		return task.Result?.Trim();
	}

	public void Stop()
	{
		lock (_gate)
		{
			StopLocked();
		}
	}

	private void StopLocked()
	{
		_idle?.Dispose();
		_idle = null;
		Process? process = _process;
		_process = null;
		_started = "";
		Device = "";
		if (process == null)
		{
			return;
		}
		try
		{
			if (!process.HasExited)
			{
				process.StandardInput.WriteLine("QUIT");
				process.StandardInput.Flush();
				if (!process.WaitForExit(2000))
				{
					process.Kill(entireProcessTree: true);
				}
			}
		}
		catch (Exception)
		{
		}
		process.Dispose();
	}

	public void Dispose()
	{
		Stop();
	}
}
