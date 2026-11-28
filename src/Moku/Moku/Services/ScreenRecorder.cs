using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Moku.Platform;
using Vortice.DXGI;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using WinRT;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Moku.Services;

internal sealed class ScreenRecorder : IDisposable
{
	[ComImport]
	[Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IGraphicsCaptureItemInterop
	{
		nint CreateForWindow(nint window, ref Guid iid);

		nint CreateForMonitor(nint monitor, ref Guid iid);
	}

	private const uint MinBitrate = 4000000u;

	private const uint MaxBitrate = 40000000u;

	private const uint FrameRate = 30u;

	private readonly Func<double> _clock;

	private readonly object _gate = new object();

	private readonly ManualResetEventSlim _frameReady = new ManualResetEventSlim(initialState: false);

	private readonly ManualResetEventSlim _stopRequested = new ManualResetEventSlim(initialState: false);

	private ID3D11Device? _d3d;

	private IDirect3DDevice? _device;

	private Direct3D11CaptureFramePool? _framePool;

	private GraphicsCaptureSession? _session;

	private Direct3D11CaptureFrame? _currentFrame;

	private MediaStreamSource? _source;

	private Task? _encoding;

	private volatile bool _recording;

	private RecordingSound? _sound;

	private long _startAtTicks;

	private long _stopAtTicks;

	private static bool? _supported;

	private static long _retryCheckAt;

	public bool IsRecording => _recording;

	public double Since { get; private set; }

	public string Path { get; private set; } = "";

	public bool RecordMicrophone { get; set; } = true;

	public bool RecordPcSound { get; set; } = true;

	public static bool IsSupported
	{
		get
		{
			bool? supported = _supported;
			if (supported.HasValue)
			{
				return supported == true;
			}
			if (Environment.TickCount64 < _retryCheckAt)
			{
				return false;
			}
			try
			{
				supported = (_supported = GraphicsCaptureSession.IsSupported());
				return supported.Value;
			}
			catch (Exception ex)
			{
				Log.Write("Screen capture check: " + ex.Message);
				_retryCheckAt = Environment.TickCount64 + 30000;
				return false;
			}
		}
	}

	public event Action<string, string?>? Finished;

	public event Action? Changed;

	public event Action<string>? Notice;

	public ScreenRecorder(Func<double> clock)
	{
		_clock = clock;
	}

	public bool Start(string folder, out string error)
	{
		error = "";
		lock (_gate)
		{
			if (_recording)
			{
				error = "Already recording.";
				return false;
			}
			if (!IsSupported)
			{
				error = "Screen capture needs Windows 10 version 1903 or later.";
				return false;
			}
			try
			{
				Directory.CreateDirectory(folder);
			}
			catch (Exception ex)
			{
				error = ex.Message;
				return false;
			}
			Path = System.IO.Path.Combine(folder, $"Screen {DateTime.Now:yyyy-MM-dd HH-mm-ss}.mp4");
			_stopRequested.Reset();
			_frameReady.Reset();
			_recording = true;
			Since = _clock();
		}
		_encoding = Task.Run((Func<Task?>)EncodeAsync);
		this.Changed?.Invoke();
		return true;
	}

	public void Stop()
	{
		if (_recording)
		{
			RequestStop();
		}
	}

	private void RequestStop()
	{
		Volatile.Write(ref _stopAtTicks, RecordingSound.Now().Ticks);
		_stopRequested.Set();
	}

	private async Task EncodeAsync()
	{
		string error = null;
		try
		{
			GraphicsCaptureItem graphicsCaptureItem = CreateItemForPrimaryMonitor();
			SizeInt32 size = graphicsCaptureItem.Size;
			CreateDevice();
			_framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(_device, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, size);
			_framePool.FrameArrived += OnFrameArrived;
			_session = _framePool.CreateCaptureSession(graphicsCaptureItem);
			_session.StartCapture();
			uint width = (uint)size.Width;
			uint height = (uint)size.Height;
			uint num = width & 0xFFFFFFFEu;
			uint num2 = height & 0xFFFFFFFEu;
			MediaEncodingProfile profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
			profile.Video.Width = num;
			profile.Video.Height = num2;
			profile.Video.Bitrate = Math.Clamp(num * num2 * 4, 4000000u, 40000000u);
			profile.Video.FrameRate.Numerator = 30u;
			profile.Video.FrameRate.Denominator = 1u;
			VideoStreamDescriptor descriptor = new VideoStreamDescriptor(VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, width, height));
			if (StartSound())
			{
				AudioEncodingProperties encodingProperties = AudioEncodingProperties.CreatePcm(48000u, 2u, 16u);
				profile.Audio = AudioEncodingProperties.CreateAac(48000u, 2u, 192000u);
				_source = new MediaStreamSource(descriptor, new AudioStreamDescriptor(encodingProperties))
				{
					BufferTime = TimeSpan.Zero
				};
			}
			else
			{
				profile.Audio = null;
				_source = new MediaStreamSource(descriptor)
				{
					BufferTime = TimeSpan.Zero
				};
			}
			_source.Starting += OnStarting;
			_source.SampleRequested += OnSampleRequested;
			StorageFile storageFile = await (await StorageFolder.GetFolderFromPathAsync(System.IO.Path.GetDirectoryName(Path))).CreateFileAsync(System.IO.Path.GetFileName(Path), CreationCollisionOption.GenerateUniqueName);
			Path = storageFile.Path;
			using IRandomAccessStream stream = await storageFile.OpenAsync(FileAccessMode.ReadWrite);
			PrepareTranscodeResult prepareTranscodeResult = await new MediaTranscoder
			{
				HardwareAccelerationEnabled = true
			}.PrepareMediaStreamSourceTranscodeAsync(_source, stream, profile);
			if (!prepareTranscodeResult.CanTranscode)
			{
				throw new InvalidOperationException("The encoder refused this format: " + prepareTranscodeResult.FailureReason);
			}
			Log.Write($"Screen recording: {width}x{height} to {Path}");
			await prepareTranscodeResult.TranscodeAsync();
			Log.Write("Screen recording: closed " + Path);
		}
		catch (Exception ex)
		{
			Log.Write("Screen recording failed: " + ex.Message);
			error = ex.Message;
		}
		finally
		{
			RequestStop();
			lock (_gate)
			{
				Teardown();
				_recording = false;
			}
			this.Changed?.Invoke();
			this.Finished?.Invoke(Path, error);
		}
	}

	private void OnStarting(MediaStreamSource sender, MediaStreamSourceStartingEventArgs args)
	{
		TimeSpan timeSpan = WaitForFrame()?.SystemRelativeTime ?? RecordingSound.Now();
		Volatile.Write(ref _startAtTicks, timeSpan.Ticks);
		args.Request.SetActualStartPosition(TimeSpan.Zero);
	}

	private void OnSampleRequested(MediaStreamSource sender, MediaStreamSourceSampleRequestedEventArgs args)
	{
		MediaStreamSourceSampleRequest request = args.Request;
		MediaStreamSourceSampleRequestDeferral deferral = request.GetDeferral();
		bool audio = request.StreamDescriptor is AudioStreamDescriptor;
		Task.Run(delegate
		{
			try
			{
				request.Sample = (audio ? NextAudioSample() : NextVideoSample());
			}
			catch (Exception ex)
			{
				Log.Write("Screen recording: sample failed: " + ex.Message);
				request.Sample = null;
			}
			finally
			{
				deferral.Complete();
			}
		});
	}

	private MediaStreamSample? NextVideoSample()
	{
		Direct3D11CaptureFrame direct3D11CaptureFrame = (_stopRequested.IsSet ? null : WaitForFrame());
		if ((object)direct3D11CaptureFrame == null)
		{
			return null;
		}
		TimeSpan timeSpan = direct3D11CaptureFrame.SystemRelativeTime - TimeSpan.FromTicks(Volatile.Read(in _startAtTicks));
		return MediaStreamSample.CreateFromDirect3D11Surface(direct3D11CaptureFrame.Surface, (timeSpan > TimeSpan.Zero) ? timeSpan : TimeSpan.Zero);
	}

	private Direct3D11CaptureFrame? WaitForFrame()
	{
		Direct3D11CaptureFrame direct3D11CaptureFrame;
		while (true)
		{
			Direct3D11CaptureFramePool framePool = _framePool;
			if ((object)framePool == null || _stopRequested.IsSet)
			{
				return null;
			}
			_currentFrame?.Dispose();
			_currentFrame = null;
			_frameReady.Reset();
			direct3D11CaptureFrame = framePool.TryGetNextFrame();
			if ((object)direct3D11CaptureFrame != null)
			{
				break;
			}
			WaitHandle.WaitAny(new WaitHandle[2] { _frameReady.WaitHandle, _stopRequested.WaitHandle });
		}
		_currentFrame = direct3D11CaptureFrame;
		return direct3D11CaptureFrame;
	}

	private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
	{
		_frameReady.Set();
	}

	private bool StartSound()
	{
		if (!RecordMicrophone && !RecordPcSound)
		{
			return false;
		}
		RecordingSound recordingSound = (_sound = new RecordingSound());
		foreach (string item in recordingSound.Start(RecordPcSound, RecordMicrophone))
		{
			this.Notice?.Invoke(item);
		}
		return recordingSound.HasSound;
	}

	private MediaStreamSample? NextAudioSample()
	{
		RecordingSound sound = _sound;
		if (sound == null)
		{
			return null;
		}
		TimeSpan timeSpan = TimeSpan.FromTicks(Volatile.Read(in _startAtTicks));
		(TimeSpan, byte[])? tuple = sound.Next(timeSpan, StopAt);
		if (tuple.HasValue)
		{
			(TimeSpan, byte[]) valueOrDefault = tuple.GetValueOrDefault();
			MediaStreamSample mediaStreamSample = MediaStreamSample.CreateFromBuffer(valueOrDefault.Item2.AsBuffer(), valueOrDefault.Item1 - timeSpan);
			mediaStreamSample.Duration = RecordingSound.BlockDuration;
			return mediaStreamSample;
		}
		return null;
	}

	private TimeSpan? StopAt()
	{
		if (!_stopRequested.IsSet)
		{
			return null;
		}
		return TimeSpan.FromTicks(Volatile.Read(in _stopAtTicks));
	}

	private void CreateDevice()
	{
		D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, new FeatureLevel[2]
		{
			FeatureLevel.Level_11_1,
			FeatureLevel.Level_11_0
		}, out ID3D11Device device).CheckError();
		_d3d = device ?? throw new InvalidOperationException("No Direct3D 11 device.");
		using IDXGIDevice iDXGIDevice = _d3d.QueryInterface<IDXGIDevice>();
		Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(iDXGIDevice.NativePointer, out var graphicsDevice));
		try
		{
			_device = MarshalInterface<IDirect3DDevice>.FromAbi(graphicsDevice);
		}
		finally
		{
			Marshal.Release(graphicsDevice);
		}
	}

	private static GraphicsCaptureItem CreateItemForPrimaryMonitor()
	{
		POINT point = default(POINT);
		point.X = 0;
		point.Y = 0;
		nint monitor = MonitorFromPoint(point, 1u);
		IGraphicsCaptureItemInterop graphicsCaptureItemInterop = GraphicsCaptureItem.As<IGraphicsCaptureItemInterop>();
		Guid iid = new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
		nint num = graphicsCaptureItemInterop.CreateForMonitor(monitor, ref iid);
		try
		{
			return MarshalInterface<GraphicsCaptureItem>.FromAbi(num);
		}
		finally
		{
			Marshal.Release(num);
		}
	}

	private void Teardown()
	{
		_sound?.Dispose();
		_sound = null;
		try
		{
			_session?.Dispose();
		}
		catch (Exception)
		{
		}
		_session = null;
		Direct3D11CaptureFramePool framePool = _framePool;
		if ((object)framePool != null)
		{
			try
			{
				framePool.FrameArrived -= OnFrameArrived;
				framePool.Dispose();
			}
			catch (Exception)
			{
			}
		}
		_framePool = null;
		_currentFrame?.Dispose();
		_currentFrame = null;
		MediaStreamSource source = _source;
		if ((object)source != null)
		{
			source.Starting -= OnStarting;
			source.SampleRequested -= OnSampleRequested;
		}
		_source = null;
		_device = null;
		_d3d?.Dispose();
		_d3d = null;
	}

	public void Dispose()
	{
		RequestStop();
		try
		{
			_encoding?.Wait(TimeSpan.FromSeconds(5L));
		}
		catch (AggregateException)
		{
		}
		_frameReady.Dispose();
		_stopRequested.Dispose();
	}

	[DllImport("d3d11.dll", ExactSpelling = true)]
	private static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint graphicsDevice);

	[DllImport("user32.dll")]
	private static extern nint MonitorFromPoint(POINT point, uint flags);
}
