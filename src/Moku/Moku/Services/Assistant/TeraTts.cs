using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Moku.Services.Assistant;

/// <summary>
/// The TeraTTS pronunciation dictionary (2 024 200 words → phonemes, 95 MB, the same file for every voice).
/// It is sorted by code point, so a word is found by binary search straight in a memory-mapped view: no
/// 300 MB in-memory table. When a word has several entries (homographs: «замок» → z a0 m o1 k / z a1 m o0 k)
/// the last one wins, as in the original Python tokenizer.
/// </summary>
internal sealed class TeraDictionary : IDisposable
{
	private readonly MemoryMappedFile _file;

	private readonly MemoryMappedViewAccessor _view;

	private readonly long _length;

	private readonly byte[] _buffer = new byte[1024];

	private readonly object _gate = new object();

	public TeraDictionary(string path)
	{
		_length = new FileInfo(path).Length;
		_file = MemoryMappedFile.CreateFromFile(path, FileMode.Open, null, 0L, MemoryMappedFileAccess.Read);
		_view = _file.CreateViewAccessor(0L, 0L, MemoryMappedFileAccess.Read);
	}

	/// <summary>The phonemes of <paramref name="word"/> (lower case), or null when the word is not there.</summary>
	public string? Lookup(string word)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(word);
		lock (_gate)
		{
			long num = 0L;
			long num2 = _length;
			while (num < num2)
			{
				long start = LineStart((num + num2) / 2);
				int num3 = CompareKey(start, bytes, out long next);
				if (num3 < 0)
				{
					num = next;
				}
				else
				{
					num2 = start;
				}
			}
			string? result = null;
			long num4 = num;
			while (num4 < _length && CompareKey(num4, bytes, out long next2) == 0)
			{
				result = Value(num4);
				num4 = next2;
			}
			return result;
		}
	}

	private long LineStart(long position)
	{
		long num = Math.Max(0L, position - 512);
		int num2 = (int)(position - num);
		_view.ReadArray(num, _buffer, 0, num2);
		for (int num3 = num2 - 1; num3 >= 0; num3--)
		{
			if (_buffer[num3] == 10)
			{
				return num + num3 + 1;
			}
		}
		return num;
	}

	/// <summary>Compares the line's key (up to the first space) with the word; returns where the next line starts.</summary>
	private int CompareKey(long start, byte[] word, out long next)
	{
		int num = (int)Math.Min(_buffer.Length, _length - start);
		_view.ReadArray(start, _buffer, 0, num);
		int num2 = 0;
		while (num2 < num && _buffer[num2] != 32 && _buffer[num2] != 10 && _buffer[num2] != 13)
		{
			num2++;
		}
		int num3 = num2;
		while (num3 < num && _buffer[num3] != 10)
		{
			num3++;
		}
		next = start + Math.Min(num, num3 + 1);
		if (next <= start)
		{
			next = _length;
		}
		int num4 = Math.Min(num2, word.Length);
		for (int i = 0; i < num4; i++)
		{
			int num5 = _buffer[i].CompareTo(word[i]);
			if (num5 != 0)
			{
				return num5;
			}
		}
		return num2.CompareTo(word.Length);
	}

	private string Value(long start)
	{
		int num = (int)Math.Min(_buffer.Length, _length - start);
		_view.ReadArray(start, _buffer, 0, num);
		int num2 = Array.IndexOf(_buffer, (byte)32, 0, num);
		int num3 = Array.IndexOf(_buffer, (byte)10, 0, num);
		if (num3 < 0)
		{
			num3 = num;
		}
		if (num2 < 0 || num2 > num3)
		{
			return "";
		}
		return Encoding.UTF8.GetString(_buffer, num2 + 1, num3 - num2 - 1).Trim();
	}

	public void Dispose()
	{
		_view.Dispose();
		_file.Dispose();
	}
}

/// <summary>
/// TeraTTS's Russian text-to-phonemes, ported from its tokenizer: punctuation becomes its own token, words
/// come from the dictionary, unknown words from the rule-based G2P (soft consonants before я ё ю и ь е,
/// «j» before a vowel letter after a vowel or at the start). The phoneme ids follow the original exactly:
/// ^ _ (p _)* $, then a 0 between every id.
/// </summary>
internal static class TeraG2P
{
	private const string SoftLetters = "яёюиье";

	private const string StartSyllable = "#ъьаяоёуюэеиы-";

	private const string VowelLetters = "аяоёуюэеиы";

	private static readonly Dictionary<char, string> SoftHard = new Dictionary<char, string>
	{
		['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['з'] = "z", ['к'] = "k", ['л'] = "l", ['м'] = "m",
		['н'] = "n", ['п'] = "p", ['р'] = "r", ['с'] = "s", ['т'] = "t", ['ф'] = "f", ['х'] = "h"
	};

	private static readonly Dictionary<char, string> OtherConsonants = new Dictionary<char, string>
	{
		['ж'] = "zh", ['ц'] = "c", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "sch", ['й'] = "j"
	};

	private static readonly Dictionary<char, string> Vowels = new Dictionary<char, string>
	{
		['а'] = "a", ['я'] = "a", ['у'] = "u", ['ю'] = "u", ['о'] = "o", ['ё'] = "o", ['э'] = "e", ['е'] = "e",
		['и'] = "i", ['ы'] = "y"
	};

	private static readonly Regex Punctuation = new Regex("([!'(),\\-.:;?])", RegexOptions.CultureInvariant);

	/// <summary>
	/// Rules for a word the dictionary lacks; '+' before a vowel marks the stress. Without a mark, ё and the
	/// only vowel of a one-vowel word get the stress (the original left such words entirely unstressed).
	/// </summary>
	internal static string Convert(string word)
	{
		string text = word;
		if (!text.Contains('+'))
		{
			int num = text.IndexOf('ё');
			if (num < 0 && text.Count((char c) => VowelLetters.IndexOf(c) >= 0) == 1)
			{
				num = text.IndexOfAny(VowelLetters.ToCharArray());
			}
			if (num >= 0)
			{
				text = text.Insert(num, "+");
			}
		}
		string text2 = "#" + text + "#";
		List<(string Phone, int Stress)> list = new List<(string, int)>();
		int item = 0;
		foreach (char c2 in text2)
		{
			if (c2 == '+')
			{
				item = 1;
				continue;
			}
			list.Add((c2.ToString(), item));
			item = 0;
		}
		for (int j = 0; j < list.Count - 1; j++)
		{
			char key = list[j].Phone[0];
			if (list[j].Phone.Length == 1 && SoftHard.TryGetValue(key, out string value))
			{
				list[j] = ((SoftLetters.IndexOf(list[j + 1].Phone[0]) >= 0 && list[j + 1].Phone.Length == 1) ? (value + "j") : value, 0);
			}
			else if (list[j].Phone.Length == 1 && OtherConsonants.TryGetValue(key, out string value2))
			{
				list[j] = (value2, 0);
			}
		}
		List<string> list2 = new List<string>();
		string text3 = "";
		foreach (var (text4, num2) in list)
		{
			if (text3.Length == 1 && StartSyllable.IndexOf(text3[0]) >= 0 && text4.Length == 1 && "яюеё".IndexOf(text4[0]) >= 0)
			{
				list2.Add("j");
			}
			if (text4.Length == 1 && Vowels.TryGetValue(text4[0], out string value3))
			{
				list2.Add(value3 + num2);
			}
			else
			{
				list2.Add(text4);
			}
			text3 = text4;
		}
		return string.Join(" ", list2.Where((string p) => p != "#" && p != "+" && p != "-" && p != "ь" && p != "ъ"));
	}

	/// <summary>Text → phonemes (dictionary first, rules second), punctuation kept as tokens.</summary>
	internal static List<string> Phonemes(string text, Func<string, string?> lookup)
	{
		string input = text.Replace('—', '-').Replace('–', '-').Replace('«', ' ').Replace('»', ' ').Replace('"', ' ');
		input = Punctuation.Replace(input, " $1 ");
		List<string> list = new List<string>();
		foreach (string text2 in input.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
		{
			if (Punctuation.IsMatch(text2[0].ToString()))
			{
				list.Add(text2);
				continue;
			}
			string text3 = text2.ToLowerInvariant();
			if (list.Count > 0)
			{
				list.Add(" ");
			}
			string? text4 = lookup(text3);
			list.AddRange((text4 ?? Convert(text3)).Split(' ', StringSplitOptions.RemoveEmptyEntries));
		}
		return list;
	}

	/// <summary>The model's input ids, exactly as the original builds them (^ _ (p _)* $, then 0 interspersed).</summary>
	internal static long[] Ids(IReadOnlyList<string> phonemes, IReadOnlyDictionary<string, long> map)
	{
		List<long> list = new List<long>();
		long value = map.TryGetValue("_", out long value2) ? value2 : 0;
		list.Add(map.TryGetValue("^", out long value3) ? value3 : 1);
		list.Add(value);
		foreach (string phoneme in phonemes)
		{
			if (map.TryGetValue(phoneme, out long value4))
			{
				list.Add(value4);
				list.Add(value);
			}
		}
		list.Add(map.TryGetValue("$", out long value5) ? value5 : 2);
		long[] array = new long[list.Count * 2 + 1];
		for (int i = 0; i < list.Count; i++)
		{
			array[2 * i + 1] = list[i];
		}
		return array;
	}

	/// <summary>The phoneme → id map and the sample rate from a voice's config.json (Piper format).</summary>
	internal static (Dictionary<string, long> Map, int Rate) ReadConfig(string path)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(path));
		Dictionary<string, long> dictionary = new Dictionary<string, long>(StringComparer.Ordinal);
		foreach (JsonProperty item in jsonDocument.RootElement.GetProperty("phoneme_id_map").EnumerateObject())
		{
			if (item.Value.ValueKind == JsonValueKind.Array && item.Value.GetArrayLength() > 0)
			{
				dictionary[item.Name] = item.Value[0].GetInt64();
			}
		}
		int item2 = 22050;
		if (jsonDocument.RootElement.TryGetProperty("model_config", out JsonElement value) && value.TryGetProperty("samplerate", out JsonElement value2))
		{
			item2 = value2.GetInt32();
		}
		else if (jsonDocument.RootElement.TryGetProperty("audio", out JsonElement value3) && value3.TryGetProperty("sample_rate", out JsonElement value4))
		{
			item2 = value4.GetInt32();
		}
		return (Map: dictionary, Rate: item2);
	}
}

/// <summary>
/// TeraTTS voices (GLaDOS, Наташа, Милая девушка): Piper-style VITS models in ONNX, run directly through ONNX
/// Runtime (the native library sherpa-onnx ships). One voice is kept loaded (≈ 120 MB model); the shared
/// dictionary stays memory-mapped. Speed maps to the length scale; the noise scales are the original's.
/// </summary>
internal sealed class TeraVoice : IVoiceEngine
{
	private InferenceSession? _session;

	private string _loaded = "";

	private Dictionary<string, long> _map = new Dictionary<string, long>();

	private int _rate = 22050;

	private TeraDictionary? _dictionary;

	private HashSet<string> _inputs = new HashSet<string>();

	public VoiceClip Synthesize(string text, VoiceOption voice, SpeakOptions options, CancellationToken cancel)
	{
		if (!VoiceStore.IsReady(voice))
		{
			throw new FileNotFoundException(voice.Name + " is not downloaded");
		}
		Load(voice);
		cancel.ThrowIfCancellationRequested();
		TeraDictionary dictionary = _dictionary!;
		List<string> phonemes = TeraG2P.Phonemes(text, dictionary.Lookup);
		long[] array = TeraG2P.Ids(phonemes, _map);
		float num = 100f / (float)Math.Clamp(options.Rate, 50, 200);
		List<NamedOnnxValue> list = new List<NamedOnnxValue>
		{
			NamedOnnxValue.CreateFromTensor("input", new DenseTensor<long>(array, new int[2] { 1, array.Length })),
			NamedOnnxValue.CreateFromTensor("input_lengths", new DenseTensor<long>(new long[1] { array.Length }, new int[1] { 1 })),
			NamedOnnxValue.CreateFromTensor("scales", new DenseTensor<float>(new float[3] { 0.667f, num, 0.8f }, new int[1] { 3 }))
		};
		if (_inputs.Contains("sid"))
		{
			list.Add(NamedOnnxValue.CreateFromTensor("sid", new DenseTensor<long>(new long[1], new int[1] { 1 })));
		}
		using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> disposableReadOnlyCollection = _session!.Run(list);
		float[] samples = disposableReadOnlyCollection.First().AsEnumerable<float>().ToArray();
		return new VoiceClip(samples, _rate);
	}

	/// <summary>Loads the voice ahead of the answer (Moku started listening): the cold load is ~3 s.</summary>
	public void Prepare(VoiceOption voice)
	{
		if (VoiceStore.IsReady(voice))
		{
			Load(voice);
		}
	}

	private void Load(VoiceOption voice)
	{
		if (_dictionary == null)
		{
			_dictionary = new TeraDictionary(VoiceStore.TeraDictionaryPath);
		}
		if (_session != null && _loaded == voice.Id)
		{
			return;
		}
		_session?.Dispose();
		_session = null;
		string text = VoiceStore.TeraFolder(voice.Id);
		(Dictionary<string, long>, int) tuple = TeraG2P.ReadConfig(Path.Combine(text, "config.json"));
		_map = tuple.Item1;
		_rate = tuple.Item2;
		System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
		SessionOptions sessionOptions = new SessionOptions
		{
			IntraOpNumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4),
			GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL
		};
		_session = new InferenceSession(Path.Combine(text, "model.onnx"), sessionOptions);
		_inputs = _session.InputMetadata.Keys.ToHashSet(StringComparer.Ordinal);
		_loaded = voice.Id;
		Log.Write($"Assistant: {voice.Name} loaded in {stopwatch.ElapsedMilliseconds} ms");
	}

	public void Stop()
	{
	}

	public void Dispose()
	{
		_session?.Dispose();
		_session = null;
		_dictionary?.Dispose();
		_dictionary = null;
		_loaded = "";
	}
}
