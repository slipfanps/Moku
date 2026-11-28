using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using WinRT;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;

namespace Moku.Services;

internal sealed class CameraService : IDisposable
{
	private readonly object _gate = new object();

	private MediaCapture? _capture;

	private MediaFrameReader? _reader;

	private CameraFrame? _frame;

	private long _version;

	private bool _starting;

	private bool _disposed;

	private readonly byte[]?[] _ring = new byte[4][];

	private int _ringIndex;

	private int _generation;

	public CameraState State { get; private set; }

	public CameraFrame? Frame => Volatile.Read(in _frame);

	public event Action? Changed;

	public void Start()
	{
		int generation;
		lock (_gate)
		{
			bool flag = _disposed;
			CameraState state;
			if (!flag)
			{
				state = State;
				bool flag2 = (uint)(state - 1) <= 1u;
				flag = flag2;
			}
			if (flag)
			{
				return;
			}
			state = State;
			if ((uint)(state - 3) <= 2u)
			{
				return;
			}
			State = CameraState.Starting;
			if (_starting)
			{
				return;
			}
			_starting = true;
			generation = _generation;
		}
		StartAsync(generation);
	}

	private async Task StartAsync(int generation)
	{
		_ = 5;
		try
		{
			DeviceInformationCollection deviceInformationCollection = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
			if (deviceInformationCollection.Count == 0)
			{
				Fail(generation, CameraState.NoCamera, "no camera on this machine");
				return;
			}
			MediaCapture capture = new MediaCapture();
			await capture.InitializeAsync(new MediaCaptureInitializationSettings
			{
				VideoDeviceId = deviceInformationCollection[0].Id,
				StreamingCaptureMode = StreamingCaptureMode.Video,
				MemoryPreference = MediaCaptureMemoryPreference.Cpu,
				SharingMode = MediaCaptureSharingMode.ExclusiveControl
			});
			MediaFrameSource mediaFrameSource = capture.FrameSources.Values.FirstOrDefault((MediaFrameSource s) => s.Info.MediaStreamType == MediaStreamType.VideoPreview) ?? capture.FrameSources.Values.FirstOrDefault((MediaFrameSource s) => s.Info.MediaStreamType == MediaStreamType.VideoRecord);
			if ((object)mediaFrameSource == null)
			{
				capture.Dispose();
				Fail(generation, CameraState.Failed, "camera has no preview stream");
				return;
			}
			MediaFrameReader reader = await capture.CreateFrameReaderAsync(mediaFrameSource, MediaEncodingSubtypes.Bgra8);
			reader.FrameArrived += OnFrameArrived;
			MediaFrameReaderStartStatus mediaFrameReaderStartStatus = await reader.StartAsync();
			if (mediaFrameReaderStartStatus != 0)
			{
				reader.FrameArrived -= OnFrameArrived;
				reader.Dispose();
				capture.Dispose();
				Fail(generation, CameraState.Failed, $"frame reader would not start ({mediaFrameReaderStartStatus})");
				return;
			}
			bool flag;
			bool again;
			int next;
			lock (_gate)
			{
				flag = _disposed || generation != _generation;
				if (!flag)
				{
					_capture = capture;
					_reader = reader;
					_starting = false;
					State = CameraState.Running;
				}
				again = (_starting = flag && !_disposed && State == CameraState.Starting);
				next = _generation;
			}
			if (flag)
			{
				reader.FrameArrived -= OnFrameArrived;
				try
				{
					await reader.StopAsync();
				}
				finally
				{
					reader.Dispose();
					capture.Dispose();
				}
				if (again)
				{
					await StartAsync(next);
				}
			}
		}
		catch (UnauthorizedAccessException)
		{
			Fail(generation, CameraState.Denied, "camera access is blocked in Windows privacy settings");
		}
		catch (Exception ex2)
		{
			Fail(generation, CameraState.Failed, ex2.Message);
		}
	}

	private void Fail(int generation, CameraState state, string why)
	{
		bool flag;
		int generation2;
		lock (_gate)
		{
			if (generation != _generation && !_disposed)
			{
				flag = (_starting = !_disposed && State == CameraState.Starting);
			}
			else
			{
				_starting = false;
				State = state;
				flag = false;
			}
			generation2 = _generation;
		}
		Log.Write("Camera mirror unavailable: " + why);
		if (flag)
		{
			StartAsync(generation2);
		}
		else
		{
			this.Changed?.Invoke();
		}
	}

	private void OnFrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
	{
		try
		{
			using MediaFrameReference mediaFrameReference = sender.TryAcquireLatestFrame();
			SoftwareBitmap softwareBitmap = mediaFrameReference?.VideoMediaFrame?.SoftwareBitmap;
			if ((object)softwareBitmap == null)
			{
				return;
			}
			using SoftwareBitmap softwareBitmap2 = ((softwareBitmap.BitmapPixelFormat == BitmapPixelFormat.Bgra8) ? null : SoftwareBitmap.Convert(softwareBitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore));
			SoftwareBitmap bitmap = softwareBitmap2 ?? softwareBitmap;
			Publish(bitmap);
		}
		catch (Exception ex)
		{
			Log.Write("Camera frame dropped: " + ex.Message);
		}
	}

	private unsafe void Publish(SoftwareBitmap bitmap)
	{
		using BitmapBuffer bitmapBuffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
		using IMemoryBufferReference value = bitmapBuffer.CreateReference();
		value.As<IMemoryBufferByteAccess>().GetBuffer(out var buffer, out var capacity);
		BitmapPlaneDescription planeDescription = bitmapBuffer.GetPlaneDescription(0);
		int num = planeDescription.Height * planeDescription.Stride;
		int ringIndex = _ringIndex;
		_ringIndex = (ringIndex + 1) % _ring.Length;
		byte[] array = _ring[ringIndex];
		byte[] array2 = ((array != null && array.Length == num) ? array : (_ring[ringIndex] = new byte[num]));
		Marshal.Copy((nint)(buffer + planeDescription.StartIndex), array2, 0, Math.Min(array2.Length, (int)capacity - planeDescription.StartIndex));
		long num2 = Interlocked.Increment(ref _version);
		Volatile.Write(ref _frame, new CameraFrame(array2, planeDescription.Width, planeDescription.Height, planeDescription.Stride, num2));
		if (num2 == 1)
		{
			Log.Write($"Camera mirror: {planeDescription.Width}x{planeDescription.Height} stride {planeDescription.Stride}, mean luminance {MeanLuminance(array2):0}");
		}
		this.Changed?.Invoke();
	}

	private static double MeanLuminance(byte[] bgra)
	{
		long num = 0L;
		int num2 = 0;
		for (int i = 0; i + 2 < bgra.Length; i += 256)
		{
			num += (bgra[i] + bgra[i + 1] + bgra[i + 2]) / 3;
			num2++;
		}
		if (num2 != 0)
		{
			return (double)num / (double)num2;
		}
		return 0.0;
	}

	public void Stop()
	{
		MediaFrameReader reader;
		MediaCapture capture;
		lock (_gate)
		{
			if (State == CameraState.Off && (object)_reader == null && (object)_capture == null)
			{
				return;
			}
			reader = _reader;
			capture = _capture;
			_reader = null;
			_capture = null;
			_generation++;
			CameraState state = State;
			if ((uint)(state - 1) <= 1u)
			{
				State = CameraState.Off;
			}
		}
		if ((object)reader != null)
		{
			reader.FrameArrived -= OnFrameArrived;
		}
		Volatile.Write(ref _frame, null);
		Array.Clear(_ring);
		Task.Run(async delegate
		{
			try
			{
				if ((object)reader != null)
				{
					await reader.StopAsync();
					reader.Dispose();
				}
				capture?.Dispose();
			}
			catch (Exception ex)
			{
				Log.Write("Camera stop failed: " + ex.Message);
			}
		});
	}

	public void Reset()
	{
		lock (_gate)
		{
			CameraState state = State;
			if ((uint)(state - 3) <= 2u)
			{
				State = CameraState.Off;
			}
		}
	}

	public void Dispose()
	{
		_disposed = true;
		Stop();
	}
}
