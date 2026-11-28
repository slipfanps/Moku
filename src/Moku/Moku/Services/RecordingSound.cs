using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Moku.Core.Recording;
using Moku.Localization;

namespace Moku.Services;

internal sealed class RecordingSound : IDisposable
{
	private sealed record Source(string Name, WasapiCapture Capture, WaveFormat Format, StereoResampler Resampler, SourceClock Clock)
	{
		public void Release()
		{
			try
			{
				Capture.StopRecording();
			}
			catch (Exception ex)
			{
				Log.Write("Screen recording: " + Name + " stop: " + ex.Message);
			}
			try
			{
				Capture.Dispose();
			}
			catch (Exception ex2)
			{
				Log.Write("Screen recording: " + Name + " release: " + ex2.Message);
			}
		}
	}

	public const int Rate = 48000;

	public const int Channels = 2;

	private const int BlockFrames = 960;

	public static readonly TimeSpan BlockDuration = TimeSpan.FromMilliseconds(20L);

	private static readonly TimeSpan Behind = TimeSpan.FromMilliseconds(200L);

	private const long ResyncFrames = 3840L;

	private readonly object _gate = new object();

	private readonly SoundTimeline _timeline = new SoundTimeline(2, 480000);

	private readonly List<Source> _sources = new List<Source>();

	private TimeSpan _origin;

	private long _next = -1L;

	private static bool _noMicSaid;

	private static bool _noPcSoundSaid;

	public bool HasSound => _sources.Count > 0;

	public static TimeSpan Now()
	{
		return TimeSpan.FromTicks((long)((double)Stopwatch.GetTimestamp() * (10000000.0 / (double)Stopwatch.Frequency)));
	}

	public List<string> Start(bool pcSound, bool microphone)
	{
		List<string> list = new List<string>();
		_origin = Now();
		bool flag = pcSound && TryStart("PC sound", () => new WasapiLoopbackCapture());
		if (pcSound && !flag && !_noPcSoundSaid)
		{
			list.Add(Loc.T("Moku could not record the PC's sound, so this recording leaves it out."));
		}
		_noPcSoundSaid = pcSound && !flag;
		if (microphone)
		{
			StartMicrophone(flag, list);
		}
		return list;
	}

	private void StartMicrophone(bool hasPcSound, List<string> notices)
	{
		if (!HasMicrophone())
		{
			if (!_noMicSaid)
			{
				notices.Add(hasPcSound ? Loc.T("No microphone found, so this recording has only the PC's sound.") : Loc.T("No microphone found, so this recording has no sound."));
			}
			_noMicSaid = true;
		}
		else
		{
			_noMicSaid = false;
			if (!TryStart("microphone", () => new WasapiCapture
			{
				ShareMode = AudioClientShareMode.Shared
			}))
			{
				notices.Add(hasPcSound ? Loc.T("Windows did not let Moku use the microphone, so this recording has only the PC's sound. Allow it in Settings > Privacy > Microphone.") : Loc.T("Windows did not let Moku use the microphone, so this recording has no sound. Allow it in Settings > Privacy > Microphone."));
			}
		}
	}

	private static bool HasMicrophone()
	{
		using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
		return mMDeviceEnumerator.HasDefaultAudioEndpoint(DataFlow.Capture, Role.Console);
	}

	private bool TryStart(string name, Func<WasapiCapture> make)
	{
		Source source = null;
		try
		{
			WasapiCapture wasapiCapture = make();
			WaveFormat waveFormat = wasapiCapture.WaveFormat;
			source = new Source(name, wasapiCapture, waveFormat, new StereoResampler(waveFormat.SampleRate, waveFormat.Channels, 48000), new SourceClock(3840L));
			_sources.Add(source);
			wasapiCapture.DataAvailable += delegate(object? _, WaveInEventArgs e)
			{
				OnData(source, e);
			};
			wasapiCapture.RecordingStopped += delegate(object? _, StoppedEventArgs e)
			{
				Exception exception = e.Exception;
				if (exception != null)
				{
					Log.Write("Screen recording: " + name + " stopped: " + exception.Message);
				}
			};
			wasapiCapture.StartRecording();
			Log.Write($"Screen recording: {name} {waveFormat.SampleRate} Hz, {waveFormat.Channels} ch, {waveFormat.Encoding}");
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("Screen recording: " + name + " unavailable: " + ex.Message);
			if ((object)source != null)
			{
				_sources.Remove(source);
				source.Release();
			}
			return false;
		}
	}

	private void OnData(Source source, WaveInEventArgs e)
	{
		try
		{
			float[] array = ToFloats(source.Format, e.Buffer, e.BytesRecorded);
			int num = array.Length / source.Format.Channels;
			if (num <= 0)
			{
				return;
			}
			float[] array2 = source.Resampler.Process(array);
			int num2 = array2.Length / 2;
			if (num2 <= 0)
			{
				return;
			}
			TimeSpan timeSpan = Now() - TimeSpan.FromTicks((long)num * 10000000L / source.Format.SampleRate) - _origin;
			long startFrame = source.Clock.Place((long)Math.Round(timeSpan.TotalSeconds * 48000.0), num2);
			lock (_gate)
			{
				_timeline.Add(startFrame, array2);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Screen recording: " + source.Name + " block: " + ex.Message);
		}
	}

	private static float[] ToFloats(WaveFormat format, byte[] buffer, int bytes)
	{
		int num = format.BitsPerSample / 8;
		if (num <= 0)
		{
			return Array.Empty<float>();
		}
		bool flag = format.Encoding == WaveFormatEncoding.IeeeFloat || (format is WaveFormatExtensible waveFormatExtensible && waveFormatExtensible.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71"));
		int num2 = bytes / num;
		float[] array = new float[num2];
		for (int i = 0; i < num2; i++)
		{
			int num3 = i * num;
			array[i] = (flag ? BitConverter.ToSingle(buffer, num3) : (num switch
			{
				3 => (float)(((buffer[num3] << 8) | (buffer[num3 + 1] << 16) | (buffer[num3 + 2] << 24)) >> 8) / 8388608f, 
				2 => (float)BitConverter.ToInt16(buffer, num3) / 32768f, 
				_ => (float)BitConverter.ToInt32(buffer, num3) / 2.1474836E+09f, 
			}));
		}
		return array;
	}

	public (TimeSpan At, byte[] Pcm)? Next(TimeSpan startAt, Func<TimeSpan?> stopAt)
	{
		if (_next < 0)
		{
			_next = Math.Max(0L, FrameAt(startAt));
		}
		TimeSpan timeSpan = TimeAt(_next);
		while (true)
		{
			TimeSpan? timeSpan2 = stopAt();
			if (timeSpan2.HasValue)
			{
				TimeSpan valueOrDefault = timeSpan2.GetValueOrDefault();
				if (timeSpan >= valueOrDefault)
				{
					return null;
				}
			}
			TimeSpan timeSpan3 = timeSpan + BlockDuration + Behind - Now();
			if (timeSpan3 <= TimeSpan.Zero)
			{
				break;
			}
			Thread.Sleep((timeSpan3 < TimeSpan.FromMilliseconds(50L)) ? timeSpan3 : TimeSpan.FromMilliseconds(50L));
		}
		float[] samples;
		lock (_gate)
		{
			samples = _timeline.Take(_next, 960);
		}
		_next += 960L;
		return (timeSpan, ToPcm16(samples));
	}

	private long FrameAt(TimeSpan time)
	{
		return (long)Math.Round((time - _origin).TotalSeconds * 48000.0);
	}

	private TimeSpan TimeAt(long frame)
	{
		return _origin + TimeSpan.FromTicks(frame * 10000000 / 48000);
	}

	private static byte[] ToPcm16(float[] samples)
	{
		byte[] array = new byte[samples.Length * 2];
		for (int i = 0; i < samples.Length; i++)
		{
			short num = (short)Math.Clamp((int)Math.Round(samples[i] * 32767f), -32768, 32767);
			array[i * 2] = (byte)num;
			array[i * 2 + 1] = (byte)(num >> 8);
		}
		return array;
	}

	public void Dispose()
	{
		foreach (Source source in _sources)
		{
			source.Release();
		}
		_sources.Clear();
	}
}
