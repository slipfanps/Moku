using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;

namespace Moku.Services.Assistant;

/// <summary>
/// The Silero helper: a Python process started on the first Silero sentence, kept warm while Silero is
/// the chosen voice and stopped after ten idle minutes (it holds about 600 MB with PyTorch). It opens the
/// model a request names (v5_ru or v5_cis_base, one at a time) and, for models without auto-stress, marks
/// the stress with silero-stress first. One JSON request per line on stdin; it answers with one JSON line
/// naming a 16-bit WAV it wrote. <c>--speakers &lt;dir&gt; &lt;model&gt;</c> lists a model's speakers and exits.
/// </summary>
internal sealed class SileroHelper : IDisposable
{
	// Silero TTS v5_ru: CC BY-NC 4.0; v5_cis_base: MIT; silero-stress: MIT (snakers4). Private build only.
	public const string Script = """
import gc, json, os, re, sys, time, wave
import torch
import torch.package

torch.set_num_threads(max(1, min(4, os.cpu_count() or 2)))
MODELS = ("v5_ru", "v5_cis_base", "v5_cis_ext")


def load(models_dir, name):
    if name not in MODELS:
        raise ValueError("unknown model %r" % (name,))
    importer = torch.package.PackageImporter(os.path.join(models_dir, name + ".pt"))
    model = importer.load_pickle("tts_models", "model")
    model.to(torch.device("cpu"))
    return model


_accentor = []


def stress(text):
    if not _accentor:
        try:
            from silero_stress import load_accentor
            _accentor.append(load_accentor())
        except Exception as e:
            print("silero-stress unavailable: %r" % (e,), file=sys.stderr, flush=True)
            _accentor.append(None)
    return _accentor[0](text) if _accentor[0] else text


def speakers(models_dir, name):
    model = load(models_dir, name)
    found = [str(s) for s in (getattr(model, "speakers", None) or [])]
    print(json.dumps({"ok": True, "speakers": found}), flush=True)


def serve(models_dir, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    loaded = {}

    def model_for(name):
        if name not in loaded:
            loaded.clear()
            gc.collect()
            loaded[name] = load(models_dir, name)
        return loaded[name]

    def speak(req):
        model = model_for(req.get("model", "v5_ru"))
        sr = int(req.get("sample_rate", 24000))
        args = dict(speaker=req.get("speaker", "xenia"), sample_rate=sr)
        marks = bool(req.get("stress"))
        if req.get("ssml"):
            ssml = req["ssml"]
            if marks:
                ssml = re.sub(r">([^<]+)<", lambda m: ">" + stress(m.group(1)) + "<", ssml)
            args["ssml_text"] = ssml
        else:
            args["text"] = stress(req["text"]) if marks else req["text"]
        if marks:
            audio = model.apply_tts(**args)
        else:
            try:
                audio = model.apply_tts(put_accent=True, put_yo=True, **args)
            except TypeError:
                audio = model.apply_tts(**args)
        return sr, (audio.clamp(-1, 1) * 32767).to(torch.int16).numpy().tobytes()

    print("READY", flush=True)
    n = 0
    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        if line == "QUIT":
            break
        try:
            t0 = time.time()
            sr, pcm = speak(json.loads(line))
            n += 1
            path = os.path.join(out_dir, "s%d.wav" % (n % 8))
            with wave.open(path, "wb") as w:
                w.setnchannels(1)
                w.setsampwidth(2)
                w.setframerate(sr)
                w.writeframes(pcm)
            print(json.dumps({"ok": True, "path": path, "ms": int((time.time() - t0) * 1000)}), flush=True)
        except Exception as e:
            print(json.dumps({"ok": False, "error": repr(e)}), flush=True)


if __name__ == "__main__":
    if len(sys.argv) > 3 and sys.argv[1] == "--speakers":
        speakers(sys.argv[2], sys.argv[3])
    else:
        serve(sys.argv[1], sys.argv[2])
""";

	private Process? _process;

	private readonly object _gate = new object();

	private DateTime _lastUse;

	private Timer? _idle;

	public bool Running
	{
		get
		{
			lock (_gate)
			{
				return _process != null && !_process.HasExited;
			}
		}
	}

	/// <summary>Speaks one sentence; starts the helper first if needed (PyTorch import + model load, a few seconds).</summary>
	public VoiceClip Synthesize(string text, string speaker, string model, bool stress, int rate, CancellationToken cancel)
	{
		lock (_gate)
		{
			EnsureStarted(cancel);
			Process process = _process ?? throw new IOException("Silero helper is not running");
			JsonObject jsonObject = new JsonObject
			{
				["model"] = model,
				["speaker"] = speaker,
				["stress"] = stress,
				["sample_rate"] = 24000
			};
			if (rate < 92 || rate > 110)
			{
				jsonObject["ssml"] = TtsText.SileroSsml(text, rate);
			}
			else
			{
				jsonObject["text"] = text;
			}
			process.StandardInput.WriteLine(jsonObject.ToJsonString());
			process.StandardInput.Flush();
			string text2 = ReadLine(process, TimeSpan.FromSeconds(120.0), cancel) ?? throw new IOException("Silero helper stopped answering");
			JsonNode? jsonNode = JsonNode.Parse(text2);
			if (jsonNode?["ok"]?.GetValue<bool>() != true)
			{
				throw new IOException("Silero: " + jsonNode?["error"]?.ToString());
			}
			_lastUse = DateTime.UtcNow;
			string path = jsonNode["path"]?.GetValue<string>() ?? "";
			return VoiceClip.FromWav(File.ReadAllBytes(path));
		}
	}

	private void EnsureStarted(CancellationToken cancel)
	{
		if (_process != null && !_process.HasExited)
		{
			return;
		}
		_process?.Dispose();
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text0 = (File.Exists(VoiceStore.SileroScript) ? File.ReadAllText(VoiceStore.SileroScript) : "");
		if (text0.Replace("\r\n", "\n") != Script.Replace("\r\n", "\n"))
		{
			File.WriteAllText(VoiceStore.SileroScript, Script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
		ProcessStartInfo processStartInfo = new ProcessStartInfo(VoiceStore.SileroPython)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
			WorkingDirectory = VoiceStore.SileroDir
		};
		processStartInfo.ArgumentList.Add("-u");
		processStartInfo.ArgumentList.Add(VoiceStore.SileroScript);
		processStartInfo.ArgumentList.Add(VoiceStore.SileroDir);
		processStartInfo.ArgumentList.Add(Path.Combine(Path.GetTempPath(), "moku-silero"));
		processStartInfo.Environment["PYTHONNOUSERSITE"] = "1";
		processStartInfo.Environment["PYTHONIOENCODING"] = "utf-8";
		Process process = Process.Start(processStartInfo) ?? throw new IOException("Silero helper did not start");
		process.ErrorDataReceived += delegate(object _, DataReceivedEventArgs e)
		{
			if (!string.IsNullOrWhiteSpace(e.Data))
			{
				Log.Write("Silero helper: " + e.Data);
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
		string text = ReadLine(process, TimeSpan.FromSeconds(90.0), cancel);
		if (text != "READY")
		{
			Stop();
			throw new IOException("Silero helper did not get ready (" + (text ?? "no answer") + ")");
		}
		Log.Write($"Assistant: Silero helper ready in {stopwatch.ElapsedMilliseconds} ms");
		_lastUse = DateTime.UtcNow;
		_idle?.Dispose();
		_idle = new Timer(delegate
		{
			if (DateTime.UtcNow - _lastUse > TimeSpan.FromMinutes(10.0))
			{
				Log.Write("Assistant: Silero helper idle, stopping it.");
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
			_idle?.Dispose();
			_idle = null;
			Process process = _process;
			_process = null;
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
					if (!process.WaitForExit(1500))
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
	}

	public void Dispose()
	{
		Stop();
	}
}
