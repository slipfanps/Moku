using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Moku.Services.Assistant;

/// <summary>
/// The microphone as 16 kHz mono float blocks (-1…1), for VAD and the recognisers. WASAPI shared mode,
/// so other apps keep the microphone too. With <c>MOKU_ASSISTANT_FEED</c> set to a .wav file the
/// file is played in real time instead of the microphone, for tests and demos without speaking.
/// </summary>
internal sealed class AudioInput : IDisposable
{
	public const int Rate = 16000;

	private readonly object _gate = new object();

	private WasapiCapture? _capture;

	private MMDevice? _device;

	private Thread? _feedThread;

	private volatile bool _feeding;

	private double _step;

	private double _phase;

	private double _sum;

	private int _count;

	public BlockingCollection<float[]> Blocks { get; private set; } = new BlockingCollection<float[]>(256);

	/// <summary>Smoothed input level 0…1, for the listening animation.</summary>
	public float Level { get; private set; }

	public bool Running
	{
		get
		{
			lock (_gate)
			{
				return _capture != null || _feeding;
			}
		}
	}

	public string DeviceName { get; private set; } = "";

	public static string? FeedFile
	{
		get
		{
			string environmentVariable = Environment.GetEnvironmentVariable("MOKU_ASSISTANT_FEED");
			if (string.IsNullOrWhiteSpace(environmentVariable) || !File.Exists(environmentVariable))
			{
				return null;
			}
			return environmentVariable;
		}
	}

	public bool Start(string deviceId)
	{
		lock (_gate)
		{
			if (_capture != null || _feeding)
			{
				return true;
			}
			string feedFile = FeedFile;
			if (feedFile != null)
			{
				_feeding = true;
				_feedThread = new Thread((ThreadStart)delegate
				{
					Feed(feedFile);
				})
				{
					IsBackground = true,
					Name = "Moku feed"
				};
				_feedThread.Start();
				DeviceName = Path.GetFileName(feedFile);
				return true;
			}
			try
			{
				using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
				_device = null;
				if (deviceId.Length > 0)
				{
					try
					{
						_device = mMDeviceEnumerator.GetDevice(deviceId);
					}
					catch (Exception ex)
					{
						Log.Write("Assistant: microphone " + deviceId + " is gone (" + ex.Message + "); using the default.");
					}
				}
				MMDevice device = _device;
				if (device == null)
				{
					MMDevice mMDevice = (_device = mMDeviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications));
					device = mMDevice;
				}
				DeviceName = device.FriendlyName;
				_capture = new WasapiCapture(device, useEventSync: true, 40)
				{
					ShareMode = AudioClientShareMode.Shared
				};
				WaveFormat waveFormat = _capture.WaveFormat;
				_step = (double)Rate / (double)waveFormat.SampleRate;
				_phase = 0.0;
				_sum = 0.0;
				_count = 0;
				_capture.DataAvailable += OnData;
				_capture.RecordingStopped += delegate(object? _, StoppedEventArgs e)
				{
					if (e.Exception != null)
					{
						Log.Write("Assistant: microphone stopped: " + e.Exception.Message);
					}
				};
				_capture.StartRecording();
				Log.Write($"Assistant: listening on {DeviceName} ({waveFormat.SampleRate} Hz, {waveFormat.Channels} ch, {waveFormat.Encoding})");
				return true;
			}
			catch (Exception ex2)
			{
				Log.Write("Assistant: microphone could not start: " + ex2.Message);
				StopLocked();
				return false;
			}
		}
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
		_feeding = false;
		try
		{
			_capture?.StopRecording();
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: microphone stop: " + ex.Message);
		}
		_capture?.Dispose();
		_capture = null;
		_device?.Dispose();
		_device = null;
		Level = 0f;
	}

	private void OnData(object? sender, WaveInEventArgs e)
	{
		WasapiCapture capture = _capture;
		if (capture == null || e.BytesRecorded <= 0)
		{
			return;
		}
		WaveFormat waveFormat = capture.WaveFormat;
		int channels = Math.Max(1, waveFormat.Channels);
		int num = waveFormat.BitsPerSample / 8;
		int num2 = e.BytesRecorded / (num * channels);
		float[] array = new float[(int)Math.Ceiling((double)num2 * _step) + 2];
		int n = 0;
		byte[] buffer = e.Buffer;
		bool flag = waveFormat.Encoding == WaveFormatEncoding.IeeeFloat || (waveFormat.Encoding == WaveFormatEncoding.Extensible && waveFormat.BitsPerSample == 32 && IsFloatExtensible(waveFormat));
		for (int i = 0; i < num2; i++)
		{
			double num3 = 0.0;
			for (int j = 0; j < channels; j++)
			{
				int num4 = (i * channels + j) * num;
				num3 += (double)Sample(buffer, num4, num, flag);
			}
			Push(num3 / (double)channels, array, ref n);
		}
		Emit(array, n);
	}

	private static bool IsFloatExtensible(WaveFormat format)
	{
		if (format is WaveFormatExtensible waveFormatExtensible)
		{
			return waveFormatExtensible.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71");
		}
		return true;
	}

	private static float Sample(byte[] b, int at, int bytes, bool isFloat)
	{
		if (isFloat && bytes == 4)
		{
			return BitConverter.ToSingle(b, at);
		}
		return bytes switch
		{
			2 => (float)BitConverter.ToInt16(b, at) / 32768f,
			3 => (float)((b[at] << 8) | (b[at + 1] << 16) | (b[at + 2] << 24)) / 2.1474836E+09f,
			4 => (float)BitConverter.ToInt32(b, at) / 2.1474836E+09f,
			_ => 0f,
		};
	}

	/// <summary>Box-filter decimation: averages the input samples that fall into each output sample.</summary>
	private void Push(double sample, float[] output, ref int n)
	{
		if (_step >= 1.0)
		{
			if (n < output.Length)
			{
				output[n++] = (float)sample;
			}
			return;
		}
		_sum += sample;
		_count++;
		_phase += _step;
		if (_phase >= 1.0)
		{
			_phase -= 1.0;
			if (n < output.Length)
			{
				output[n++] = (float)(_sum / (double)_count);
			}
			_sum = 0.0;
			_count = 0;
		}
	}

	private void Emit(float[] samples, int count)
	{
		if (count <= 0)
		{
			return;
		}
		float[] array = ((count == samples.Length) ? samples : samples.AsSpan(0, count).ToArray());
		double num = 0.0;
		for (int i = 0; i < array.Length; i++)
		{
			num += (double)(array[i] * array[i]);
		}
		float num2 = (float)Math.Sqrt(num / (double)array.Length);
		float num3 = Math.Clamp((float)((20.0 * Math.Log10(Math.Max(1E-05, num2)) + 55.0) / 40.0), 0f, 1f);
		Level = ((num3 > Level) ? (Level * 0.4f + num3 * 0.6f) : (Level * 0.85f + num3 * 0.15f));
		if (!Blocks.TryAdd(array))
		{
			Blocks.TryTake(out float[] _);
			Blocks.TryAdd(array);
		}
	}

	private void Feed(string path)
	{
		try
		{
			using WaveFileReader waveFile = new WaveFileReader(path);
			ISampleProvider audioFileReader = waveFile.ToSampleProvider();
			WaveFormat waveFormat = audioFileReader.WaveFormat;
			_step = (double)Rate / (double)waveFormat.SampleRate;
			_phase = 0.0;
			_sum = 0.0;
			_count = 0;
			int channels = waveFormat.Channels;
			int num = waveFormat.SampleRate / 25 * channels;
			float[] array = new float[num];
			Log.Write("Assistant: feeding " + path + " instead of the microphone");
			Thread.Sleep(400);
			long timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
			long num2 = 0L;
			while (_feeding)
			{
				int num3 = audioFileReader.Read(array, 0, array.Length);
				if (num3 <= 0)
				{
					break;
				}
				float[] array2 = new float[(int)Math.Ceiling((double)(num3 / channels) * _step) + 2];
				int n = 0;
				for (int i = 0; i + channels <= num3; i += channels)
				{
					double num4 = 0.0;
					for (int j = 0; j < channels; j++)
					{
						num4 += (double)array[i + j];
					}
					Push(num4 / (double)channels, array2, ref n);
				}
				Emit(array2, n);
				num2 += num3 / channels;
				double num5 = (double)num2 / (double)waveFormat.SampleRate - System.Diagnostics.Stopwatch.GetElapsedTime(timestamp).TotalSeconds;
				if (num5 > 0.0)
				{
					Thread.Sleep((int)(num5 * 1000.0));
				}
			}
			float[] array3 = new float[Rate / 25];
			while (_feeding)
			{
				Emit(array3, array3.Length);
				Thread.Sleep(40);
			}
		}
		catch (Exception ex)
		{
			Log.Write("Assistant: feed failed: " + ex.Message);
		}
	}

	public void Dispose()
	{
		Stop();
		Blocks.Dispose();
	}
}
