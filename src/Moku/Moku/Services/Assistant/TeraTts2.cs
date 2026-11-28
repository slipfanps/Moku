using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Moku.Services.Assistant;

/// <summary>Reads a little-endian float32 .npy array (the voice style vectors).</summary>
internal static class Npy
{
	public static float[] ReadFloat32(string path, out int[] shape)
	{
		byte[] array = File.ReadAllBytes(path);
		if (array.Length < 10 || array[0] != 147 || array[1] != 78 || array[2] != 85 || array[3] != 77 || array[4] != 80 || array[5] != 89)
		{
			throw new InvalidDataException(Path.GetFileName(path) + " is not a .npy file");
		}
		int num = array[6];
		int num2;
		int num3;
		if (num == 1)
		{
			num2 = BitConverter.ToUInt16(array, 8);
			num3 = 10;
		}
		else
		{
			num2 = (int)BitConverter.ToUInt32(array, 8);
			num3 = 12;
		}
		string text = Encoding.ASCII.GetString(array, num3, num2);
		if (!text.Contains("'<f4'") || text.Contains("'fortran_order': True"))
		{
			throw new InvalidDataException(Path.GetFileName(path) + ": only C-order float32 is supported (" + text.Trim() + ")");
		}
		Match match = Regex.Match(text, "'shape':\\s*\\(([^)]*)\\)");
		shape = match.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(int.Parse).ToArray();
		int num4 = num3 + num2;
		float[] array2 = new float[(array.Length - num4) / 4];
		Buffer.BlockCopy(array, num4, array2, 0, array2.Length * 4);
		return array2;
	}
}

/// <summary>
/// Russian stress for TeraTTSv2, the dictionary mode of its bundled RUAccent (MIT): ё restored from
/// yo_words, then the stress from the accents dictionary, its '+' marks moved onto the original casing.
/// Unknown words stay unmarked, as in the original dictionary mode. The accents dictionary (≈2 M words) is
/// converted once at install time into a sorted text file and searched in place (<see cref="TeraDictionary"/>).
/// </summary>
internal sealed class TeraStress : IDisposable
{
	private static readonly Regex Clean = new Regex("[^a-zA-Z0-9\\sа-яА-ЯёЁ—.,!?:;'(){}\\[\\]«»„“”\\-]", RegexOptions.CultureInvariant);

	private static readonly Regex Word = new Regex("[A-Za-zА-Яа-яЁё]+", RegexOptions.CultureInvariant);

	private readonly TeraDictionary _accents;

	private readonly Dictionary<string, string> _yo;

	public TeraStress(string accentsTxt, string yoWordsGz)
	{
		_accents = new TeraDictionary(accentsTxt);
		_yo = ReadMap(yoWordsGz);
	}

	internal static Dictionary<string, string> ReadMap(string gzJson)
	{
		using FileStream stream = File.OpenRead(gzJson);
		using GZipStream utf8Json = new GZipStream(stream, CompressionMode.Decompress);
		return JsonSerializer.Deserialize<Dictionary<string, string>>(utf8Json) ?? new Dictionary<string, string>();
	}

	public string Process(string text)
	{
		return Word.Replace(Clean.Replace(text, ""), Mark);
	}

	private string Mark(Match match)
	{
		string value = match.Value;
		string text = value.ToLowerInvariant();
		string text2 = (_yo.TryGetValue(text, out string value2) ? FixCapital(value, value2) : value);
		string text3 = text2.ToLowerInvariant();
		string text4 = ((text3 == "о") ? "+о" : (_accents.Lookup(text3) ?? text3));
		if (text4 == text3)
		{
			return text2;
		}
		StringBuilder stringBuilder = new StringBuilder(text2);
		int num = 0;
		for (int i = 0; i < text4.Length; i++)
		{
			if (text4[i] == '+')
			{
				int num2 = Math.Min(i, stringBuilder.Length);
				stringBuilder.Insert(num2, '+');
				num++;
			}
		}
		return stringBuilder.ToString();
	}

	internal static string FixCapital(string source, string target)
	{
		if (source.Length != target.Length)
		{
			return target;
		}
		char[] array = new char[target.Length];
		for (int i = 0; i < target.Length; i++)
		{
			array[i] = (char.IsUpper(source[i]) ? char.ToUpperInvariant(target[i]) : char.ToLowerInvariant(target[i]));
		}
		return new string(array);
	}

	/// <summary>accents.json.gz ({"word": "w+ord", …}) → "word w+ord" lines sorted by code point, for in-place search.</summary>
	internal static void BuildSorted(string gzJson, string outTxt)
	{
		Dictionary<string, string> dictionary = ReadMap(gzJson);
		string[] array = dictionary.Keys.Where((string k) => k.Length > 0 && !k.Contains(' ') && !k.Contains('\n')).ToArray();
		Array.Sort(array, StringComparer.Ordinal);
		string text = outTxt + ".part";
		using (StreamWriter streamWriter = new StreamWriter(text, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
		{
			streamWriter.NewLine = "\n";
			string[] array2 = array;
			foreach (string text2 in array2)
			{
				streamWriter.Write(text2);
				streamWriter.Write(' ');
				streamWriter.Write(dictionary[text2].Replace(' ', '_'));
				streamWriter.Write('\n');
			}
		}
		File.Move(text, outTxt, overwrite: true);
	}

	public void Dispose()
	{
		_accents.Dispose();
	}
}

/// <summary>
/// TeraTTSv2 (TeraSpace, 11.2026; OpenRAIL-M with a commercial attribution clause): a Russian fine-tune of the
/// Supertonic flow-matching TTS, run directly through ONNX Runtime as its own Python runtime does: text encoder,
/// duration predictor, the distilled 8-step sampler (CFG 3 baked in) and the vocoder, 44.1 kHz. Four Russian
/// voice styles; ru_f1 and ru_m5 are the authors' recommendation. About 400 MB in memory while it is the voice.
/// </summary>
internal sealed class Tera2Voice : IVoiceEngine
{
	private const int SampleRate = 44100;

	private const int SamplesPerFrame = 3072;

	private const float Speed = 1.05f;

	private static readonly Regex PunctuationNeedsSpace = new Regex("[,.!?;:…](?=[^\\s<])", RegexOptions.CultureInvariant);

	private static readonly Regex NumberNeedsSpace = new Regex("(?<=\\d)(?=[A-Za-zА-Яа-яЁё])", RegexOptions.CultureInvariant);

	private InferenceSession? _encoder;

	private InferenceSession? _duration;

	private InferenceSession? _sampler;

	private InferenceSession? _vocoder;

	private int[]? _indexer;

	private TeraStress? _stress;

	private readonly Dictionary<string, (float[] Ttl, float[] Dp)> _styles = new Dictionary<string, (float[], float[])>(StringComparer.Ordinal);

	public VoiceClip Synthesize(string text, VoiceOption voice, SpeakOptions options, CancellationToken cancel)
	{
		if (!VoiceStore.IsReady(voice))
		{
			throw new FileNotFoundException(voice.Name + " is not downloaded");
		}
		Load();
		string text2 = PrepareText(text, _indexer!, _stress!.Process);
		if (text2.Length <= "<ru></ru>".Length)
		{
			return new VoiceClip(Array.Empty<float>(), SampleRate);
		}
		(float[] Ttl, float[] Dp) style = Style(voice.Id);
		long[] array = Ids(text2, _indexer!);
		long[] array2 = Ids(text2.Replace("+", ""), _indexer!);
		DenseTensor<float> value = new DenseTensor<float>(style.Ttl, new int[3] { 1, 50, 256 });
		float[] array3;
		int[] dimensions;
		using (IDisposableReadOnlyCollection<DisposableNamedOnnxValue> disposableReadOnlyCollection = _encoder!.Run(new NamedOnnxValue[3]
		{
			NamedOnnxValue.CreateFromTensor("text_ids", new DenseTensor<long>(array, new int[2] { 1, array.Length })),
			NamedOnnxValue.CreateFromTensor("style_ttl", value),
			NamedOnnxValue.CreateFromTensor("text_mask", Ones(array.Length))
		}))
		{
			Tensor<float> tensor = disposableReadOnlyCollection.First().AsTensor<float>();
			array3 = tensor.ToArray();
			dimensions = tensor.Dimensions.ToArray();
		}
		cancel.ThrowIfCancellationRequested();
		float num;
		using (IDisposableReadOnlyCollection<DisposableNamedOnnxValue> disposableReadOnlyCollection2 = _duration!.Run(new NamedOnnxValue[3]
		{
			NamedOnnxValue.CreateFromTensor("text_ids", new DenseTensor<long>(array2, new int[2] { 1, array2.Length })),
			NamedOnnxValue.CreateFromTensor("style_dp", new DenseTensor<float>(style.Dp, new int[3] { 1, 8, 16 })),
			NamedOnnxValue.CreateFromTensor("text_mask", Ones(array2.Length))
		}))
		{
			num = disposableReadOnlyCollection2.First().AsEnumerable<float>().First();
		}
		float num2 = 100f / (float)Math.Clamp(options.Rate, 50, 200);
		double num3 = (double)(num * num2 / Speed);
		if (!(num3 > 0.0) || double.IsInfinity(num3))
		{
			throw new InvalidDataException("TeraTTSv2: the duration predictor returned " + num3);
		}
		int num4 = Math.Max(1, (int)Math.Ceiling(num3 * 44100.0 / 3072.0));
		float[] array4 = Noise(144 * num4, 1234);
		cancel.ThrowIfCancellationRequested();
		float[] array5;
		using (IDisposableReadOnlyCollection<DisposableNamedOnnxValue> disposableReadOnlyCollection3 = _sampler!.Run(new NamedOnnxValue[6]
		{
			NamedOnnxValue.CreateFromTensor("initial_latent", new DenseTensor<float>(array4, new int[3] { 1, 144, num4 })),
			NamedOnnxValue.CreateFromTensor("text_emb", new DenseTensor<float>(array3, dimensions)),
			NamedOnnxValue.CreateFromTensor("style_ttl", value),
			NamedOnnxValue.CreateFromTensor("latent_mask", Ones(num4)),
			NamedOnnxValue.CreateFromTensor("text_mask", Ones(array.Length)),
			NamedOnnxValue.CreateFromTensor("guidance", new DenseTensor<float>(new float[1] { 3f }, new int[1] { 1 }))
		}))
		{
			array5 = disposableReadOnlyCollection3.First().AsEnumerable<float>().ToArray();
		}
		cancel.ThrowIfCancellationRequested();
		float[] array6;
		using (IDisposableReadOnlyCollection<DisposableNamedOnnxValue> disposableReadOnlyCollection4 = _vocoder!.Run(new NamedOnnxValue[1] { NamedOnnxValue.CreateFromTensor("latent", new DenseTensor<float>(array5, new int[3] { 1, 144, num4 })) }))
		{
			array6 = disposableReadOnlyCollection4.First().AsEnumerable<float>().ToArray();
		}
		int num5 = Math.Min(array6.Length, (int)Math.Round(num3 * 44100.0));
		if (num5 < array6.Length)
		{
			Array.Resize(ref array6, num5);
		}
		return new VoiceClip(array6, SampleRate);
	}

	/// <summary>
	/// The text the encoder gets, as the original builds it: NFC, a space after punctuation (not inside
	/// decimals), characters outside the vocabulary dropped, the stress marks put in, wrapped in &lt;ru&gt;
	/// tags, and NFKD (the vocabulary was trained on it).
	/// </summary>
	internal static string PrepareText(string text, int[] indexer, Func<string, string> stress)
	{
		string input = text.Normalize(NormalizationForm.FormC);
		input = PunctuationNeedsSpace.Replace(input, delegate(Match m)
		{
			int index = m.Index;
			char c = ((index > 0) ? input[index - 1] : ' ');
			char c2 = ((index + 1 < input.Length) ? input[index + 1] : ' ');
			return (".,".IndexOf(m.Value[0]) >= 0 && char.IsDigit(c) && char.IsDigit(c2)) ? m.Value : (m.Value + " ");
		});
		input = NumberNeedsSpace.Replace(input, " ");
		StringBuilder stringBuilder = new StringBuilder(input.Length);
		foreach (char c3 in input)
		{
			string text2 = c3.ToString().Normalize(NormalizationForm.FormKD);
			if (text2.Length > 0 && text2.All((char ch) => ch < indexer.Length && indexer[ch] >= 0))
			{
				stringBuilder.Append(c3);
			}
		}
		string text3 = stress(stringBuilder.ToString().Trim());
		return ("<ru>" + text3 + "</ru>").Normalize(NormalizationForm.FormKD);
	}

	internal static long[] Ids(string text, int[] indexer)
	{
		List<long> list = new List<long>(text.Length);
		foreach (char c in text)
		{
			int num = ((c < indexer.Length) ? indexer[c] : (-1));
			if (num >= 0)
			{
				list.Add(num);
			}
		}
		return list.ToArray();
	}

	private static DenseTensor<float> Ones(int length)
	{
		float[] array = new float[length];
		Array.Fill(array, 1f);
		return new DenseTensor<float>(array, new int[3] { 1, 1, length });
	}

	/// <summary>Standard normal noise (Box–Muller) from a fixed seed, so a sentence sounds the same every time.</summary>
	internal static float[] Noise(int count, int seed)
	{
		Random random = new Random(seed);
		float[] array = new float[count];
		for (int i = 0; i < count; i += 2)
		{
			double num = 1.0 - random.NextDouble();
			double num2 = random.NextDouble();
			double num3 = Math.Sqrt(-2.0 * Math.Log(num));
			array[i] = (float)(num3 * Math.Cos(Math.PI * 2.0 * num2));
			if (i + 1 < count)
			{
				array[i + 1] = (float)(num3 * Math.Sin(Math.PI * 2.0 * num2));
			}
		}
		return array;
	}

	private (float[] Ttl, float[] Dp) Style(string id)
	{
		if (_styles.TryGetValue(id, out (float[], float[]) value))
		{
			return value;
		}
		string path = Path.Combine(VoiceStore.Tera2Root, "styles", id);
		int[] shape;
		float[] array = Npy.ReadFloat32(Path.Combine(path, "style_ttl.npy"), out shape);
		int[] shape2;
		float[] array2 = Npy.ReadFloat32(Path.Combine(path, "style_dp.npy"), out shape2);
		if (array.Length != 12800 || array2.Length != 128)
		{
			throw new InvalidDataException("TeraTTSv2 style " + id + " has unexpected shapes");
		}
		(float[], float[]) tuple = (array, array2);
		_styles[id] = tuple;
		return tuple;
	}

	/// <summary>Loads the four graphs, the vocabulary and the stress dictionary (once; ~2 s).</summary>
	public void Prepare()
	{
		Load();
	}

	private void Load()
	{
		if (_vocoder != null)
		{
			return;
		}
		System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
		string tera2Root = VoiceStore.Tera2Root;
		SessionOptions sessionOptions = new SessionOptions
		{
			IntraOpNumThreads = Math.Max(1, Environment.ProcessorCount / 2),
			ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
			GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
		};
		_indexer = JsonSerializer.Deserialize<int[]>(File.ReadAllText(Path.Combine(tera2Root, "unicode_indexer.json"))) ?? throw new InvalidDataException("unicode_indexer.json is empty");
		_stress = new TeraStress(Path.Combine(tera2Root, "accents.txt"), Path.Combine(tera2Root, "yo_words.json.gz"));
		_encoder = new InferenceSession(Path.Combine(tera2Root, "text_encoder.onnx"), sessionOptions);
		_duration = new InferenceSession(Path.Combine(tera2Root, "duration_predictor.onnx"), sessionOptions);
		_sampler = new InferenceSession(Path.Combine(tera2Root, "sampler_distilled_cfg3_8step.onnx"), sessionOptions);
		_vocoder = new InferenceSession(Path.Combine(tera2Root, "vocoder.onnx"), sessionOptions);
		Log.Write($"Assistant: TeraTTSv2 loaded in {stopwatch.ElapsedMilliseconds} ms");
	}

	public void Stop()
	{
	}

	public void Dispose()
	{
		_encoder?.Dispose();
		_duration?.Dispose();
		_sampler?.Dispose();
		_vocoder?.Dispose();
		_stress?.Dispose();
		_encoder = (_duration = (_sampler = (_vocoder = null)));
		_stress = null;
		_styles.Clear();
	}
}
