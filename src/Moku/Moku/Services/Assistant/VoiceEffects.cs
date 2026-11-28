using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Services.Assistant;

/// <summary>
/// One fantasy voice: pitch (semitones, formants move with it), tempo, and a chain of cheap effects. Every value
/// scales with the strength slider, so 0 is the plain voice and 100 the full character.
/// </summary>
public sealed record VoiceEffect(string Key, string Name, string NameRu, double Pitch = 0.0, double Tempo = 1.0, double Drive = 0.0, double Growl = 0.0, double Chorus = 0.0, double Air = 0.0, double Flanger = 0.0, double Whisper = 0.0, double RingHz = 0.0, double Ring = 0.0, double Reverb = 0.0, double Room = 0.5, double Damp = 0.4, double ReverseTail = 0.0, double Echo = 0.0, double EchoMs = 350.0);

/// <summary>
/// Fantasy effects for any voice (Windows, Piper, Supertonic, Silero, cloud), offline and in-process, applied per
/// sentence after synthesis. Pitch is a resample (formants follow, which is what a goblin or a giant needs) plus
/// WSOLA time-stretch so the tempo stays where the preset wants it; then grit, growl, chorus, flanger, whisper,
/// ring modulation, a Freeverb-style reverb with an optional reversed swell, and echo.
/// </summary>
public static class VoiceEffects
{
	public static readonly IReadOnlyList<VoiceEffect> All = new VoiceEffect[8]
	{
		new VoiceEffect("goblin", "Goblin", "Гоблин", 5.0, 1.08, 2.2, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.1, 0.35),
		new VoiceEffect("giant", "Giant", "Великан", -6.0, 0.86, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.35, 0.88, 0.3),
		new VoiceEffect("elf", "Elf", "Эльф", 2.5, 1.0, 0.0, 0.0, 0.45, 0.3, 0.0, 0.0, 0.0, 0.0, 0.18, 0.7, 0.2),
		new VoiceEffect("dragon", "Dragon", "Дракон", -7.0, 0.92, 3.0, 0.55, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.4, 0.92, 0.55),
		new VoiceEffect("ghost", "Ghost", "Призрак", 0.0, 0.95, 0.0, 0.0, 0.0, 0.2, 0.5, 0.6, 0.0, 0.0, 0.3, 0.8, 0.3, 0.35),
		new VoiceEffect("robot", "Robot", "Робот", 0.0, 1.0, 0.0, 0.0, 0.0, 0.0, 0.2, 0.0, 85.0, 0.75, 0.08, 0.3),
		new VoiceEffect("chipmunk", "Chipmunk", "Бурундук", 9.0, 1.22),
		new VoiceEffect("mage", "Ancient mage", "Древний маг", -3.0, 0.9, 0.0, 0.0, 0.15, 0.0, 0.0, 0.0, 0.0, 0.0, 0.4, 0.94, 0.25, 0.0, 0.25, 380.0)
	};

	public static VoiceEffect? Find(string key)
	{
		return All.FirstOrDefault((VoiceEffect e) => e.Key == key);
	}

	/// <summary>Applies <paramref name="effect"/> at <paramref name="strength"/> (0…1). Returns the input when there is nothing to do.</summary>
	internal static VoiceClip Apply(VoiceClip clip, VoiceEffect effect, double strength)
	{
		double s = Math.Clamp(strength, 0.0, 1.0);
		if (s <= 0.001 || clip.Samples.Length == 0)
		{
			return clip;
		}
		float[] x = clip.Samples;
		int rate = clip.SampleRate;
		double pitch = effect.Pitch * s;
		double tempo = 1.0 + (effect.Tempo - 1.0) * s;
		if (Math.Abs(pitch) > 0.05 || Math.Abs(tempo - 1.0) > 0.01)
		{
			double ratio = Math.Pow(2.0, pitch / 12.0);
			float[] array = Resample(x, ratio);
			x = Stretch(array, (int)((double)x.Length / tempo), rate);
		}
		if (effect.Whisper > 0.0)
		{
			x = Whisper(x, rate, effect.Whisper * s);
		}
		if (effect.Drive > 0.0)
		{
			x = Drive(x, 1.0 + effect.Drive * s);
		}
		if (effect.Growl > 0.0)
		{
			x = Growl(x, rate, effect.Growl * s);
		}
		if (effect.Ring > 0.0)
		{
			x = Ring(x, rate, effect.RingHz, effect.Ring * s);
		}
		if (effect.Air > 0.0)
		{
			x = Air(x, rate, effect.Air * s);
		}
		if (effect.Chorus > 0.0)
		{
			x = Chorus(x, rate, effect.Chorus * s);
		}
		if (effect.Flanger > 0.0)
		{
			x = Flanger(x, rate, effect.Flanger * s);
		}
		int num = x.Length;
		if (effect.Echo > 0.0)
		{
			x = Echo(x, rate, effect.EchoMs, effect.Echo * s);
		}
		if (effect.Reverb > 0.0 || effect.ReverseTail > 0.0)
		{
			int length = x.Length;
			x = Reverb(x, rate, effect.Reverb * s, effect.Room, effect.Damp, effect.ReverseTail * s);
			num += x.Length - length - (int)((double)rate * (0.4 + effect.Room * 2.2));
		}
		Normalize(x, 0.89f);
		return new VoiceClip(TrimTail(x, rate, num), rate);
	}

	/// <summary>
	/// The longest tail a sentence keeps after its dry end. Answers play sentence by sentence, so a long reverb
	/// or echo tail would become a pause before the next sentence.
	/// </summary>
	internal const double MaxTailSeconds = 0.6;

	/// <summary>Cuts the quiet end of a tail and caps it at <see cref="MaxTailSeconds"/> past <paramref name="dryEnd"/>, fading the last 60 ms.</summary>
	private static float[] TrimTail(float[] x, int rate, int dryEnd)
	{
		int val = Math.Min(x.Length, Math.Max(0, dryEnd) + (int)((double)rate * MaxTailSeconds));
		int num = val;
		while (num > dryEnd && num > 0 && Math.Abs(x[num - 1]) < 0.004f)
		{
			num--;
		}
		if (num >= x.Length)
		{
			return x;
		}
		float[] array = new float[num];
		Array.Copy(x, array, num);
		int num2 = Math.Min(num, rate * 60 / 1000);
		for (int i = 0; i < num2; i++)
		{
			array[num - 1 - i] *= (float)i / (float)num2;
		}
		return array;
	}

	/// <summary>Plays the samples <paramref name="ratio"/> times faster (cubic interpolation): pitch and formants up, length down.</summary>
	internal static float[] Resample(float[] x, double ratio)
	{
		if (Math.Abs(ratio - 1.0) < 1E-06)
		{
			return x;
		}
		int num = Math.Max(1, (int)((double)x.Length / ratio));
		float[] array = new float[num];
		for (int i = 0; i < num; i++)
		{
			double num2 = (double)i * ratio;
			int num3 = (int)num2;
			double num4 = num2 - (double)num3;
			float num5 = At(x, num3 - 1);
			float num6 = At(x, num3);
			float num7 = At(x, num3 + 1);
			float num8 = At(x, num3 + 2);
			double num9 = (double)(num7 - num5) * 0.5;
			double num10 = (double)num5 - 2.5 * (double)num6 + 2.0 * (double)num7 - 0.5 * (double)num8;
			double num11 = 0.5 * (double)(num8 - num5) + 1.5 * (double)(num6 - num7);
			array[i] = (float)(((num11 * num4 + num10) * num4 + num9) * num4 + (double)num6);
		}
		return array;
	}

	private static float At(float[] x, int i)
	{
		if (i >= 0)
		{
			if (i >= x.Length)
			{
				return 0f;
			}
			return x[i];
		}
		return 0f;
	}

	/// <summary>WSOLA time-stretch to <paramref name="length"/> samples without changing pitch.</summary>
	internal static float[] Stretch(float[] x, int length, int rate)
	{
		if (length <= 0 || x.Length == 0)
		{
			return x;
		}
		if (Math.Abs(length - x.Length) < x.Length / 200)
		{
			return x;
		}
		int num = Math.Max(256, rate * 25 / 1000);
		int num2 = num / 2;
		int num3 = rate * 8 / 1000;
		double num4 = (double)x.Length / (double)length;
		float[] array = new float[length + num];
		float[] array2 = new float[length + num];
		float[] array3 = new float[num];
		for (int i = 0; i < num; i++)
		{
			array3[i] = (float)(0.5 - 0.5 * Math.Cos(Math.PI * 2.0 * (double)i / (double)num));
		}
		int num5 = 0;
		int num6 = 0;
		while (num6 < length)
		{
			int num7 = (int)((double)num6 * num4);
			int num8 = num7;
			if (num6 > 0)
			{
				int num9 = num5 + num2;
				double num10 = double.NegativeInfinity;
				for (int j = -num3; j <= num3; j += 2)
				{
					int num11 = num7 + j;
					if (num11 < 0 || num11 + num2 >= x.Length)
					{
						continue;
					}
					double num12 = 0.0;
					for (int k = 0; k < num2; k += 3)
					{
						num12 += (double)(At(x, num9 + k) * x[num11 + k]);
					}
					if (num12 > num10)
					{
						num10 = num12;
						num8 = num11;
					}
				}
			}
			for (int l = 0; l < num && num6 + l < array.Length; l++)
			{
				array[num6 + l] += At(x, num8 + l) * array3[l];
				array2[num6 + l] += array3[l];
			}
			num5 = num8;
			num6 += num2;
		}
		float[] array4 = new float[length];
		for (int m = 0; m < length; m++)
		{
			array4[m] = ((array2[m] > 0.001f) ? (array[m] / array2[m]) : 0f);
		}
		return array4;
	}

	private static float[] Drive(float[] x, double drive)
	{
		float[] array = new float[x.Length];
		double num = Math.Tanh(drive);
		for (int i = 0; i < x.Length; i++)
		{
			array[i] = (float)(Math.Tanh(drive * (double)x[i]) / num);
		}
		return array;
	}

	/// <summary>A dragon's rumble: a slow amplitude wobble plus a sub-octave made by rectification, under the voice.</summary>
	private static float[] Growl(float[] x, int rate, double amount)
	{
		float[] array = new float[x.Length];
		double num = 0.0;
		double num2 = Math.Exp(-2.0 * Math.PI * 180.0 / (double)rate);
		for (int i = 0; i < x.Length; i++)
		{
			double num3 = 1.0 + 0.6 * amount * Math.Sin(Math.PI * 2.0 * 32.0 * (double)i / (double)rate);
			num = num * num2 + (1.0 - num2) * (double)Math.Abs(x[i]);
			array[i] = (float)((double)x[i] * num3 + amount * 0.8 * num * Math.Sign(Math.Sin(Math.PI * 2.0 * 55.0 * (double)i / (double)rate)) * 0.5);
		}
		return array;
	}

	private static float[] Ring(float[] x, int rate, double hz, double mix)
	{
		float[] array = new float[x.Length];
		for (int i = 0; i < x.Length; i++)
		{
			double num = Math.Sin(Math.PI * 2.0 * hz * (double)i / (double)rate);
			array[i] = (float)((1.0 - mix) * (double)x[i] + mix * (double)x[i] * num * 1.6);
		}
		return array;
	}

	/// <summary>Airy: the voice's high end lifted (first-order high-pass mixed back in).</summary>
	private static float[] Air(float[] x, int rate, double amount)
	{
		float[] array = new float[x.Length];
		double num = Math.Exp(-2.0 * Math.PI * 3500.0 / (double)rate);
		double num2 = 0.0;
		for (int i = 0; i < x.Length; i++)
		{
			num2 = num * num2 + (1.0 - num) * (double)x[i];
			double num3 = (double)x[i] - num2;
			array[i] = (float)((double)x[i] + amount * 1.5 * num3);
		}
		return array;
	}

	private static float[] Chorus(float[] x, int rate, double mix)
	{
		float[] array = new float[x.Length];
		double num = (double)rate * 0.02;
		double num2 = (double)rate * 0.004;
		for (int i = 0; i < x.Length; i++)
		{
			double num3 = num + num2 * Math.Sin(Math.PI * 2.0 * 0.8 * (double)i / (double)rate);
			double num4 = num * 1.3 + num2 * Math.Sin(Math.PI * 2.0 * 0.53 * (double)i / (double)rate + 1.7);
			float num5 = Frac(x, (double)i - num3);
			float num6 = Frac(x, (double)i - num4);
			array[i] = (float)((1.0 - mix * 0.5) * (double)x[i] + mix * 0.5 * (double)(num5 + num6));
		}
		return array;
	}

	private static float[] Flanger(float[] x, int rate, double mix)
	{
		float[] array = new float[x.Length];
		double num = (double)rate * 0.0025;
		double num2 = (double)rate * 0.002;
		for (int i = 0; i < x.Length; i++)
		{
			double num3 = num + num2 * (0.5 + 0.5 * Math.Sin(Math.PI * 2.0 * 0.25 * (double)i / (double)rate));
			float num4 = FracOut(array, (double)i - num3);
			array[i] = (float)((double)x[i] + mix * 0.7 * (double)num4);
		}
		for (int j = 0; j < x.Length; j++)
		{
			array[j] = (float)((1.0 - mix * 0.4) * (double)x[j] + mix * 0.4 * (double)array[j]);
		}
		return array;
	}

	private static float Frac(float[] x, double pos)
	{
		if (pos < 0.0)
		{
			return 0f;
		}
		int num = (int)pos;
		double num2 = pos - (double)num;
		return (float)((double)At(x, num) * (1.0 - num2) + (double)At(x, num + 1) * num2);
	}

	private static float FracOut(float[] y, double pos)
	{
		return Frac(y, pos);
	}

	/// <summary>A whisper: noise shaped by the voice's envelope and brightness, with a little of the voice left.</summary>
	private static float[] Whisper(float[] x, int rate, double amount)
	{
		Random random = new Random(7);
		float[] array = new float[x.Length];
		double num = 0.0;
		double num2 = Math.Exp(-2.0 * Math.PI * 60.0 / (double)rate);
		double num3 = Math.Exp(-2.0 * Math.PI * 1200.0 / (double)rate);
		double num4 = 0.0;
		double num5 = 0.0;
		for (int i = 0; i < x.Length; i++)
		{
			num = num * num2 + (1.0 - num2) * (double)Math.Abs(x[i]);
			double num6 = random.NextDouble() * 2.0 - 1.0;
			num4 = num3 * num4 + (1.0 - num3) * num6;
			double num7 = num6 - num4;
			num5 = num3 * num5 + (1.0 - num3) * (double)x[i];
			double num8 = (double)x[i] - num5;
			array[i] = (float)((1.0 - amount) * (double)x[i] + amount * (num7 * num * 2.2 + num8 * 0.8));
		}
		return array;
	}

	private static float[] Echo(float[] x, int rate, double ms, double mix)
	{
		int num = Math.Max(1, (int)((double)rate * ms / 1000.0));
		int num2 = x.Length + num * 3;
		float[] array = new float[num2];
		Array.Copy(x, array, x.Length);
		for (int i = num; i < num2; i++)
		{
			array[i] += (float)(mix * 0.6 * (double)array[i - num]);
		}
		return array;
	}

	private static readonly int[] CombTuning = new int[8] { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };

	private static readonly int[] AllpassTuning = new int[4] { 556, 441, 341, 225 };

	/// <summary>
	/// Freeverb-style reverb (8 damped combs, 4 allpasses, tunings scaled from 44.1 kHz). <paramref name="room"/>
	/// sets the tail; <paramref name="reverseTail"/> adds the reversed swell a ghost needs.
	/// </summary>
	private static float[] Reverb(float[] x, int rate, double wet, double room, double damp, double reverseTail)
	{
		double num = (double)rate / 44100.0;
		int num2 = (int)((double)rate * (0.4 + room * 2.2));
		float[] array = new float[x.Length + num2];
		Array.Copy(x, array, x.Length);
		float[] array2 = Tail(array, num, room, damp);
		float[] array3 = new float[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array3[i] = (float)((double)array[i] * (1.0 - wet * 0.5) + (double)array2[i] * wet * 3.0);
		}
		if (reverseTail <= 0.0)
		{
			return array3;
		}
		int num3 = (int)((double)rate * 0.35);
		float[] array4 = new float[x.Length + num3];
		for (int j = 0; j < x.Length; j++)
		{
			array4[j] = x[x.Length - 1 - j];
		}
		float[] array5 = Tail(array4, num, room, damp);
		float[] array6 = new float[num3 + array3.Length];
		for (int k = 0; k < array5.Length; k++)
		{
			int num4 = array5.Length - 1 - k;
			array6[num4] += (float)((double)array5[k] * reverseTail);
		}
		for (int l = 0; l < array3.Length; l++)
		{
			array6[num3 + l] += array3[l];
		}
		return array6;
	}

	private static float[] Tail(float[] x, double scale, double room, double damp)
	{
		double num = 0.7 + 0.28 * room;
		float[] array = new float[x.Length];
		int[] combTuning = CombTuning;
		foreach (int num2 in combTuning)
		{
			int num3 = Math.Max(1, (int)((double)num2 * scale));
			float[] array2 = new float[num3];
			int num4 = 0;
			double num5 = 0.0;
			for (int j = 0; j < x.Length; j++)
			{
				float num6 = array2[num4];
				num5 = (double)num6 * (1.0 - damp) + num5 * damp;
				array2[num4] = (float)((double)x[j] * 0.015 + num5 * num);
				num4 = (num4 + 1) % num3;
				array[j] += num6;
			}
		}
		int[] allpassTuning = AllpassTuning;
		foreach (int num7 in allpassTuning)
		{
			int num8 = Math.Max(1, (int)((double)num7 * scale));
			float[] array3 = new float[num8];
			int num9 = 0;
			for (int l = 0; l < array.Length; l++)
			{
				float num10 = array3[num9];
				float num11 = array[l];
				array3[num9] = num11 + num10 * 0.5f;
				array[l] = num10 - num11;
				num9 = (num9 + 1) % num8;
			}
		}
		return array;
	}

	private static void Normalize(float[] x, float peak)
	{
		float num = 0f;
		for (int i = 0; i < x.Length; i++)
		{
			num = Math.Max(num, Math.Abs(x[i]));
		}
		if (num > 1E-05f)
		{
			float num2 = Math.Min(4f, peak / num);
			for (int j = 0; j < x.Length; j++)
			{
				x[j] *= num2;
			}
		}
	}
}
