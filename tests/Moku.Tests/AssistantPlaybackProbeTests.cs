using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Moku.Services.Assistant;
using Xunit;
using Xunit.Abstractions;

namespace Moku.Tests;

public class AssistantPlaybackTests
{
	private readonly ITestOutputHelper _out;

	public AssistantPlaybackTests(ITestOutputHelper output)
	{
		_out = output;
	}

	[Theory]
	[InlineData(24000, 44100, 2)]
	[InlineData(44100, 48000, 2)]
	[InlineData(22050, 48000, 1)]
	[InlineData(48000, 48000, 6)]
	public void ClipsAreConvertedToTheDeviceFormat(int from, int rate, int channels)
	{
		float[] array = new float[from];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (float)(0.5 * Math.Sin(Math.PI * 2.0 * 300.0 * i / from));
		}
		float[] array2 = Speaker.Output.Convert(new VoiceClip(array, from), rate, channels);
		Assert.InRange(array2.Length / channels, rate * 0.98, rate * 1.02);
		Assert.Equal(0, array2.Length % channels);
		Assert.Equal(array2[channels * 1000], array2[channels * 1000 + channels - 1]);
		Assert.InRange(array2.Max(Math.Abs), 0.4f, 0.6f);
	}

	/// <summary>Real device, inaudible: one second of silence through the kept-open output (MOKU_AUDIO_PROBE=1).</summary>
	[Fact]
	public void TheOpenOutputPlaysInRealTime()
	{
		if (Environment.GetEnvironmentVariable("MOKU_AUDIO_PROBE") != "1")
		{
			return;
		}
		using Speaker.Output output = new Speaker.Output();
		for (int round = 0; round < 2; round++)
		{
			output.Enqueue(output.Convert(new VoiceClip(new float[24000], 24000)));
			Stopwatch stopwatch = Stopwatch.StartNew();
			while (output.Left > 0 && stopwatch.ElapsedMilliseconds < 4000 && !output.Stopped)
			{
				Thread.Sleep(10);
			}
			_out.WriteLine($"{output.Name} {output.WaveFormat.SampleRate} Hz {output.WaveFormat.Channels} ch: 1 s taken in {stopwatch.ElapsedMilliseconds} ms, stopped {output.Stopped} {output.Failure?.Message}");
			Assert.False(output.Stopped);
			Assert.InRange(stopwatch.ElapsedMilliseconds, 800L, 1300L);
			Thread.Sleep(500);
		}
	}
}
