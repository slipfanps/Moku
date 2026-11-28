using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Moku.Configuration;
using Moku.Core.Integrations;
using Moku.Platform;
using SharpGen.Runtime;
using SkiaSharp;
using Vortice;
using Vortice.DXGI;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Mathematics;

namespace Moku.Rendering;

internal sealed class DesktopBackdrop : IDisposable
{
	private sealed class SharedOutput
	{
		public readonly ID3D11Device Device;

		public readonly ID3D11DeviceContext Context;

		public readonly RawRect Desktop;

		private IDXGIOutputDuplication? _dup;

		private ID3D11Texture2D? _frame;

		private int _readers;

		private int _brokenBy;

		private const int DXGI_ERROR_ACCESS_LOST = -2005270490;

		public long FrameNumber { get; private set; }

		public ID3D11Texture2D Frame => _frame ?? throw new InvalidOperationException("no frame yet");

		public bool HasFrame => (object)_frame != null;

		public SharedOutput(ID3D11Device device, IDXGIOutputDuplication dup, RawRect desktop)
		{
			Device = device;
			Context = device.ImmediateContext;
			_dup = dup;
			Desktop = desktop;
		}

		public void ThrowIfBroken()
		{
			if (_brokenBy != 0 || (object)_dup == null)
			{
				throw Marshal.GetExceptionForHR((_brokenBy != 0) ? _brokenBy : (-2005270490)) ?? new InvalidOperationException("duplication lost");
			}
		}

		public bool TryJoin()
		{
			lock (this)
			{
				if (_brokenBy != 0 || (object)_dup == null)
				{
					return false;
				}
				_readers++;
				return true;
			}
		}

		public void Leave()
		{
			bool dispose = false;
			lock (this)
			{
				if (--_readers <= 0)
				{
					_brokenBy = -2005270490;
					dispose = true;
				}
			}
			if (dispose)
			{
				Release();
				Context.Dispose();
				Device.Dispose();
			}
		}

		public bool NextFrame(uint timeoutMs)
		{
			ThrowIfBroken();
			try
			{
				OutduplFrameInfo frameInfo;
				IDXGIResource desktopResource;
				Result result = _dup.AcquireNextFrame(timeoutMs, out frameInfo, out desktopResource);
				if (result.Code == Vortice.DXGI.ResultCode.WaitTimeout.Code)
				{
					return false;
				}
				result.CheckError();
				try
				{
					if (frameInfo.LastPresentTime == 0L)
					{
						return false;
					}
					using ID3D11Texture2D iD3D11Texture2D = desktopResource.QueryInterface<ID3D11Texture2D>();
					if ((object)_frame == null)
					{
						Texture2DDescription description = iD3D11Texture2D.Description;
						_frame = Device.CreateTexture2D(new Texture2DDescription(description.Format, description.Width, description.Height, 1u, 1u));
					}
					Context.CopyResource(_frame, iD3D11Texture2D);
					FrameNumber++;
					return true;
				}
				finally
				{
					desktopResource?.Dispose();
					_dup.ReleaseFrame();
				}
			}
			catch (Exception why)
			{
				Break(why);
				throw;
			}
		}

		public void Break(Exception why)
		{
			if (_brokenBy == 0)
			{
				_brokenBy = ((why.HResult != 0) ? why.HResult : (-2005270490));
			}
			Release();
		}

		private void Release()
		{
			_frame?.Dispose();
			_frame = null;
			_dup?.Dispose();
			_dup = null;
		}
	}

	internal sealed class Duplication : IDisposable
	{
		private readonly SharedOutput _output;

		private ID3D11Texture2D? _staging;

		private (int W, int H) _stagingSize;

		private ID3D11Texture2D? _wholeStaging;

		private (int W, int H) _wholeSize;

		private ulong _lastHash;

		private (int, int) _lastOrigin;

		private long _seen = -1L;

		private (int X, int Y, int W, int H) _cutFrom;

		private float _brightness;

		private bool _brightnessStale = true;

		private long _brightnessAt;

		private bool _disposed;

		private static readonly Dictionary<string, SharedOutput> Outputs = new Dictionary<string, SharedOutput>(StringComparer.OrdinalIgnoreCase);

		private static readonly object AskGate = new object();

		private static readonly HashSet<string> RefusedScreens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private static bool _crashedBefore;

		private static readonly string Marker = Path.Combine(AppPaths.DataDirectory, "duplication-crashed");

		public const int FailuresToRefuse = 3;

		private const int E_ACCESSDENIED = -2147024891;

		private const int DXGI_ERROR_ACCESS_LOST = -2005270490;

		private const int E_INVALIDARG = -2147024809;

		private const int E_NOINTERFACE = -2147467262;

		private const int DXGI_ERROR_UNSUPPORTED = -2005270524;

		private static bool _reportedRotated;

		private const uint FrameWaitMs = 120u;

		private const double BrightnessEverySeconds = 0.25;

		private const float BrightnessStep = 0.004f;

		public double LastWorkSeconds { get; private set; }

		private Duplication(SharedOutput output)
		{
			_output = output;
		}

		public static bool IsRefused(string device)
		{
			lock (AskGate)
			{
				if (!_crashedBefore && File.Exists(Marker))
				{
					_crashedBefore = true;
					Log.Write("Glass backdrop: an earlier run died asking for desktop duplication; copying the screen instead");
				}
				return _crashedBefore || RefusedScreens.Contains(device);
			}
		}

		public static bool IsPassing(int hresult)
		{
			return hresult switch
			{
				-2147024891 => true, // E_ACCESSDENIED (UAC / lock screen)
				-2005270490 => true, // DXGI_ERROR_ACCESS_LOST
				-2005270494 => true, // DXGI_ERROR_NOT_CURRENTLY_AVAILABLE (fullscreen transition / duplicator cap)
				-2005270491 => true, // DXGI_ERROR_MODE_CHANGE_IN_PROGRESS
				-2005270488 => true, // DXGI_ERROR_SESSION_DISCONNECTED
				-2005270523 => true, // DXGI_ERROR_DEVICE_REMOVED (driver reset)
				-2005270521 => true, // DXGI_ERROR_DEVICE_RESET
				_ => false,
			};
		}

		public static void Refuse(string device, int hresult)
		{
			lock (AskGate)
			{
				if (RefusedScreens.Add(device))
				{
					Log.Write($"Glass backdrop: duplicating {device} kept failing (0x{hresult:X8}); copying that screen instead");
				}
			}
		}

		public static Duplication? For(int x, int y, string device)
		{
			lock (AskGate)
			{
				if (_crashedBefore || RefusedScreens.Contains(device))
				{
					throw new InvalidOperationException("desktop duplication of " + device + " refused earlier in this run");
				}
				if (Outputs.TryGetValue(device, out SharedOutput value) && value.TryJoin())
				{
					return new Duplication(value);
				}
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(Marker));
					File.WriteAllText(Marker, "asking");
				}
				catch (Exception ex)
				{
					Log.Write("Glass backdrop: marker not written: " + ex.Message);
				}
				try
				{
					SharedOutput sharedOutput = Ask(x, y);
					if (sharedOutput == null)
					{
						return null;
					}
					Outputs[device] = sharedOutput;
					sharedOutput.TryJoin();
					return new Duplication(sharedOutput);
				}
				catch (Exception ex2)
				{
					if (RefusedForGood(ex2.HResult))
					{
						RefusedScreens.Add(device);
					}
					throw;
				}
				finally
				{
					try
					{
						File.Delete(Marker);
					}
					catch (Exception ex3)
					{
						Log.Write("Glass backdrop: marker not removed: " + ex3.Message);
					}
				}
			}
		}

		private static bool FirstReport(string what)
		{
			return Reported.Add(what);
		}

		internal static bool RefusedForGood(int hresult)
		{
			if (hresult == -2147467262 || hresult == -2147024809 || hresult == -2005270524)
			{
				return true;
			}
			return false;
		}

		private static SharedOutput? Ask(int x, int y)
		{
			using IDXGIFactory6 iDXGIFactory = DXGI.CreateDXGIFactory1<IDXGIFactory6>();
			Exception ex = null;
			IDXGIAdapter1 adapter;
			for (uint num = 0u; iDXGIFactory.EnumAdapterByGpuPreference<IDXGIAdapter1>(num, GpuPreference.MinimumPower, out adapter).Success; num++)
			{
				using (adapter)
				{
					IDXGIOutput outputOut;
					for (uint num2 = 0u; adapter.EnumOutputs(num2, out outputOut).Success; num2++)
					{
						using (outputOut)
						{
							RawRect desktopCoordinates = outputOut.Description.DesktopCoordinates;
							if (x < desktopCoordinates.Left || x >= desktopCoordinates.Right || y < desktopCoordinates.Top || y >= desktopCoordinates.Bottom)
							{
								continue;
							}
							ModeRotation rotation = outputOut.Description.Rotation;
							if ((uint)rotation > 1u)
							{
								if (!_reportedRotated)
								{
									_reportedRotated = true;
									Log.Write("Glass backdrop: " + outputOut.Description.DeviceName + " is rotated; copying the screen instead");
								}
								return null;
							}
							ID3D11Device device = null;
							try
							{
								D3D11.D3D11CreateDevice(adapter, DriverType.Unknown, DeviceCreationFlags.BgraSupport, new FeatureLevel[2]
								{
									FeatureLevel.Level_11_1,
									FeatureLevel.Level_11_0
								}, out device).CheckError();
								using IDXGIOutput5 output = outputOut.QueryInterface<IDXGIOutput5>();
								IDXGIOutputDuplication dup = DuplicateOutput1(output, device);
								if (FirstReport("duplicating " + outputOut.Description.DeviceName))
								{
									Log.Write("Glass backdrop: duplicating " + outputOut.Description.DeviceName + " on " + adapter.Description1.Description);
								}
								return new SharedOutput(device, dup, desktopCoordinates);
							}
							catch (Exception ex2)
							{
								device?.Dispose();
								ex = ex2;
								if (FirstReport("failed " + outputOut.Description.DeviceName + " " + adapter.Description1.Description))
								{
									Log.Write($"Glass backdrop: {outputOut.Description.DeviceName} on {adapter.Description1.Description} at ({desktopCoordinates.Left},{desktopCoordinates.Top})-({desktopCoordinates.Right},{desktopCoordinates.Bottom}): {ex2.GetType().Name} 0x{ex2.HResult:X8}");
								}
							}
						}
					}
				}
			}
			if (ex != null)
			{
				throw ex;
			}
			return null;
		}

		private unsafe static IDXGIOutputDuplication DuplicateOutput1(IDXGIOutput5 output, ID3D11Device device)
		{
			delegate* unmanaged[Stdcall]<nint, nint, uint, uint, Format*, nint*, int> delegate_002A = (delegate* unmanaged[Stdcall]<nint, nint, uint, uint, Format*, nint*, int>)(*(IntPtr*)((nint)(*(IntPtr*)output.NativePointer) + (nint)26 * (nint)sizeof(nint)));
			Format format = Format.B8G8R8A8_UNorm;
			nint nativePtr = 0;
			Marshal.ThrowExceptionForHR(delegate_002A(output.NativePointer, device.NativePointer, 0u, 1u, &format, &nativePtr));
			return new IDXGIOutputDuplication(nativePtr);
		}

		public void Forget()
		{
			_lastHash = 0uL;
		}

		public bool Shows(int x, int y)
		{
			RawRect desktop = _output.Desktop;
			if (x >= desktop.Left && x < desktop.Right && y >= desktop.Top)
			{
				return y < desktop.Bottom;
			}
			return false;
		}

		public GlassBackdrop? Take((int X, int Y, int W, int H) region, (int X, int Y, int W, int H) whole, float sigma, float scale)
		{
			LastWorkSeconds = 0.0;
			lock (_output)
			{
				ObjectDisposedException.ThrowIf(_disposed, this);
				_output.ThrowIfBroken();
				int num;
				if (_output.HasFrame)
				{
					(int, int, int, int) tuple = region;
					(int, int, int, int) cutFrom = _cutFrom;
					if (tuple.Item1 == cutFrom.Item1 && tuple.Item2 == cutFrom.Item2 && tuple.Item3 == cutFrom.Item3 && tuple.Item4 == cutFrom.Item4)
					{
						cutFrom = region;
						tuple = whole;
						num = (((cutFrom.Item1 != tuple.Item1 || cutFrom.Item2 != tuple.Item2 || cutFrom.Item3 != tuple.Item3 || cutFrom.Item4 != tuple.Item4) && _brightnessStale && Now >= _brightnessAt) ? 1 : 0);
					}
					else
					{
						num = 1;
					}
				}
				else
				{
					num = 0;
				}
				bool flag = _output.HasFrame && _seen != _output.FrameNumber;
				if (num == 0 && !flag)
				{
					flag = _output.NextFrame(120u);
				}
				if (num == 0 && !flag)
				{
					return null;
				}
				if (flag)
				{
					_brightnessStale = true;
				}
				_seen = _output.FrameNumber;
				_cutFrom = region;
				long now = Now;
				try
				{
					return Cut(region, whole, sigma, scale);
				}
				catch (Exception why)
				{
					_output.Break(why);
					throw;
				}
				finally
				{
					LastWorkSeconds = (double)(Now - now) / (double)Stopwatch.Frequency;
				}
			}
		}

		private ID3D11Texture2D? CopyOut((int X, int Y, int W, int H) region, ref ID3D11Texture2D? staging, ref (int W, int H) size, out int left, out int top)
		{
			RawRect desktop = _output.Desktop;
			left = Math.Max(region.X, desktop.Left);
			top = Math.Max(region.Y, desktop.Top);
			int num = Math.Min(region.X + region.W, desktop.Right);
			int num2 = Math.Min(region.Y + region.H, desktop.Bottom);
			if (num - left < 2 || num2 - top < 2)
			{
				return null;
			}
			int num3 = num - left;
			int num4 = num2 - top;
			int num5 = num3;
			if ((object)staging != null)
			{
				(int, int) tuple = size;
				int num6 = num5;
				int num7 = num4;
				if (tuple.Item1 == num6 && tuple.Item2 == num7)
				{
					goto IL_00f5;
				}
			}
			staging?.Dispose();
			staging = _output.Device.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)num5, (uint)num4, 1u, 1u, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
			size = (W: num5, H: num4);
			goto IL_00f5;
			IL_00f5:
			_output.Context.CopySubresourceRegion(staging, 0u, 0u, 0u, 0u, _output.Frame, 0u, new Box(left - desktop.Left, top - desktop.Top, 0, num - desktop.Left, num2 - desktop.Top, 1));
			return staging;
		}

		private void ReadBrightness((int X, int Y, int W, int H) whole)
		{
			_brightnessStale = false;
			_brightnessAt = Now + Ticks(0.25);
			int left;
			int top;
			ID3D11Texture2D iD3D11Texture2D = CopyOut(whole, ref _wholeStaging, ref _wholeSize, out left, out top);
			if ((object)iD3D11Texture2D == null)
			{
				return;
			}
			MappedSubresource mappedSubresource = _output.Context.Map(iD3D11Texture2D, 0u);
			try
			{
				_brightness = Luminance(mappedSubresource.DataPointer, (int)mappedSubresource.RowPitch, _wholeSize.W, _wholeSize.H);
			}
			finally
			{
				_output.Context.Unmap(iD3D11Texture2D, 0u);
			}
		}

		private GlassBackdrop? Cut((int X, int Y, int W, int H) region, (int X, int Y, int W, int H) whole, float sigma, float scale)
		{
			if ((object)CopyOut(region, ref _staging, ref _stagingSize, out var left, out var top) == null)
			{
				return null;
			}
			(int W, int H) stagingSize = _stagingSize;
			int item = stagingSize.W;
			int item2 = stagingSize.H;
			(int, int, int, int) tuple = region;
			(int, int, int, int) tuple2 = whole;
			bool flag = tuple.Item1 != tuple2.Item1 || tuple.Item2 != tuple2.Item2 || tuple.Item3 != tuple2.Item3 || tuple.Item4 != tuple2.Item4;
			float brightness = _brightness;
			if (flag && _brightnessStale && Now >= _brightnessAt)
			{
				ReadBrightness(whole);
				if (MathF.Abs(_brightness - brightness) < 0.004f)
				{
					_brightness = brightness;
				}
			}
			ID3D11DeviceContext context = _output.Context;
			MappedSubresource mappedSubresource = context.Map(_staging, 0u);
			try
			{
				ulong num = Fingerprint(mappedSubresource.DataPointer, (int)mappedSubresource.RowPitch, item, item2);
				if (num == _lastHash)
				{
					int num2 = left;
					int num3 = top;
					(int, int) lastOrigin = _lastOrigin;
					if (num2 == lastOrigin.Item1 && num3 == lastOrigin.Item2 && _brightness == brightness)
					{
						return null;
					}
				}
				ulong lastHash = num;
				(int, int) lastOrigin2 = (left, top);
				_lastHash = lastHash;
				_lastOrigin = lastOrigin2;
				using SKImage source = SKImage.FromPixels(new SKImageInfo(item, item2, SKColorType.Bgra8888, SKAlphaType.Opaque), mappedSubresource.DataPointer, (int)mappedSubresource.RowPitch);
				if (!flag)
				{
					_brightness = Luminance(mappedSubresource.DataPointer, (int)mappedSubresource.RowPitch, item, item2);
				}
				return new GlassBackdrop(Blur(source, sigma, scale), new SKPointI(left, top), _brightness, ScaleOf(source, scale));
			}
			finally
			{
				context.Unmap(_staging, 0u);
			}
		}

		internal unsafe static ulong Fingerprint(nint data, int pitch, int w, int h)
		{
			ulong num = 1469598103934665603uL;
			num = (num ^ (ulong)w) * 1099511628211L;
			num = (num ^ (ulong)h) * 1099511628211L;
			for (int i = 0; i < h; i += Math.Max(1, h / 32))
			{
				uint* ptr = (uint*)(data + (nint)((long)i * (long)pitch));
				for (int j = 0; j < w; j += Math.Max(1, w / 64))
				{
					num = (num ^ ptr[j]) * 1099511628211L;
				}
			}
			return num;
		}

		internal unsafe static float Luminance(nint data, int pitch, int w, int h)
		{
			double num = 0.0;
			int num2 = 0;
			int num3 = Math.Max(1, w / 24);
			int num4 = Math.Max(1, h / 12);
			for (int i = 0; i < h; i += num4)
			{
				byte* ptr = (byte*)(data + (nint)((long)i * (long)pitch));
				for (int j = 0; j < w; j += num3)
				{
					byte* ptr2 = ptr + j * 4;
					num += (0.0722 * (double)(int)(*ptr2) + 0.7152 * (double)(int)ptr2[1] + 0.2126 * (double)(int)ptr2[2]) / 255.0;
					num2++;
				}
			}
			if (num2 != 0)
			{
				return (float)(num / (double)num2);
			}
			return 0f;
		}

		internal static SKImage Blur(SKImage source, float sigma, float scale = 1f)
		{
			if (scale >= 0.999f)
			{
				using (SKSurface sKSurface = SKSurface.Create(new SKImageInfo(source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Premul)))
				{
					using SKImageFilter filter = SKImageFilter.CreateBlur(sigma, sigma, SKShaderTileMode.Clamp);
					using SKPaint paint = new SKPaint
					{
						ImageFilter = filter
					};
					sKSurface.Canvas.DrawImage(source, 0f, 0f, paint);
					return sKSurface.Snapshot();
				}
			}
			(int W, int H) tuple = Shrunk(source, scale);
			int item = tuple.W;
			int item2 = tuple.H;
			SKImage sKImage = source;
			try
			{
				while (sKImage.Width > item * 2 || sKImage.Height > item2 * 2)
				{
					SKImage sKImage2 = Halve(sKImage, Math.Max(item, (sKImage.Width + 1) / 2), Math.Max(item2, (sKImage.Height + 1) / 2));
					if (sKImage != source)
					{
						sKImage.Dispose();
					}
					sKImage = sKImage2;
				}
				if (sKImage.Width != item || sKImage.Height != item2)
				{
					SKImage sKImage3 = Halve(sKImage, item, item2);
					if (sKImage != source)
					{
						sKImage.Dispose();
					}
					sKImage = sKImage3;
				}
			}
			catch
			{
				if (sKImage != source)
				{
					sKImage.Dispose();
				}
				throw;
			}
			using ((sKImage == source) ? null : sKImage)
			{
				using SKSurface sKSurface2 = SKSurface.Create(new SKImageInfo(item, item2, SKColorType.Bgra8888, SKAlphaType.Premul));
				using SKImageFilter filter2 = SKImageFilter.CreateBlur(sigma * (float)item / (float)source.Width, sigma * (float)item2 / (float)source.Height, SKShaderTileMode.Clamp);
				using SKPaint paint2 = new SKPaint
				{
					ImageFilter = filter2
				};
				sKSurface2.Canvas.DrawImage(sKImage, 0f, 0f, paint2);
				return sKSurface2.Snapshot();
			}
		}

		private static SKImage Halve(SKImage image, int w, int h)
		{
			using SKSurface sKSurface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
			sKSurface.Canvas.DrawImage(image, new SKRect(0f, 0f, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
			return sKSurface.Snapshot();
		}

		private static (int W, int H) Shrunk(SKImage source, float scale)
		{
			return (W: Math.Max(1, (int)Math.Round((float)source.Width * scale)), H: Math.Max(1, (int)Math.Round((float)source.Height * scale)));
		}

		internal static float ScaleOf(SKImage source, float scale)
		{
			if (!(scale >= 0.999f))
			{
				return (float)Shrunk(source, scale).W / (float)source.Width;
			}
			return 1f;
		}

		public void Dispose()
		{
			lock (_output)
			{
				if (!_disposed)
				{
					_disposed = true;
					_staging?.Dispose();
					_staging = null;
					_wholeStaging?.Dispose();
					_wholeStaging = null;
					_output.Leave();
				}
			}
		}
	}

	private sealed class ScreenCopy : IDisposable
	{
		private struct BITMAPINFOHEADER
		{
			public uint biSize;

			public int biWidth;

			public int biHeight;

			public ushort biPlanes;

			public ushort biBitCount;

			public uint biCompression;

			public uint biSizeImage;

			public int biXPelsPerMeter;

			public int biYPelsPerMeter;

			public uint biClrUsed;

			public uint biClrImportant;
		}

		private nint _memory;

		private nint _bitmap;

		private nint _bits;

		private (int W, int H) _size;

		private ulong _lastHash;

		private const uint SRCCOPY = 13369376u;

		public double LastWorkSeconds { get; private set; }

		public GlassBackdrop? Take((int X, int Y, int W, int H) region, float sigma, float scale)
		{
			long now = Now;
			try
			{
				return Read(region, sigma, scale);
			}
			finally
			{
				LastWorkSeconds = (double)(Now - now) / (double)Stopwatch.Frequency;
			}
		}

		private GlassBackdrop? Read((int X, int Y, int W, int H) region, float sigma, float scale)
		{
			int item = region.W;
			int item2 = region.H;
			int num = item;
			if (num < 2 || item2 < 2)
			{
				return null;
			}
			nint dC = GetDC(0);
			try
			{
				(int, int) size = _size;
				int num2 = num;
				int num3 = item2;
				if (size.Item1 != num2 || size.Item2 != num3)
				{
					Allocate(dC, num, item2);
				}
				if (_bits == 0)
				{
					return null;
				}
				nint obj = SelectObject(_memory, _bitmap);
				bool num4 = BitBlt(_memory, 0, 0, num, item2, dC, region.X, region.Y, 13369376u);
				SelectObject(_memory, obj);
				if (!num4)
				{
					return null;
				}
			}
			finally
			{
				ReleaseDC(0, dC);
			}
			int num5 = num * 4;
			ulong num6 = Duplication.Fingerprint(_bits, num5, num, item2) ^ (uint)region.X ^ ((ulong)(uint)region.Y << 32);
			if (num6 == _lastHash)
			{
				return null;
			}
			_lastHash = num6;
			using SKImage source = SKImage.FromPixels(new SKImageInfo(num, item2, SKColorType.Bgra8888, SKAlphaType.Opaque), _bits, num5);
			return new GlassBackdrop(Duplication.Blur(source, sigma, scale), new SKPointI(region.X, region.Y), Duplication.Luminance(_bits, num5, num, item2), Duplication.ScaleOf(source, scale));
		}

		private void Allocate(nint screen, int w, int h)
		{
			Free();
			_memory = CreateCompatibleDC(screen);
			BITMAPINFOHEADER bITMAPINFOHEADER = default(BITMAPINFOHEADER);
			bITMAPINFOHEADER.biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>();
			bITMAPINFOHEADER.biWidth = w;
			bITMAPINFOHEADER.biHeight = -h;
			bITMAPINFOHEADER.biPlanes = 1;
			bITMAPINFOHEADER.biBitCount = 32;
			BITMAPINFOHEADER info = bITMAPINFOHEADER;
			_bitmap = CreateDIBSection(_memory, ref info, 0u, out _bits, 0, 0u);
			_size = (W: w, H: h);
			_lastHash = 0uL;
		}

		private void Free()
		{
			if (_bitmap != 0)
			{
				DeleteObject(_bitmap);
			}
			if (_memory != 0)
			{
				DeleteDC(_memory);
			}
			_bitmap = (_memory = (_bits = 0));
			_size = default((int, int));
		}

		public void Forget()
		{
			_lastHash = 0uL;
		}

		public void Release()
		{
			Free();
		}

		public void Dispose()
		{
			Free();
		}

		[DllImport("user32.dll")]
		private static extern nint GetDC(nint hwnd);

		[DllImport("user32.dll")]
		private static extern int ReleaseDC(nint hwnd, nint dc);

		[DllImport("gdi32.dll")]
		private static extern nint CreateCompatibleDC(nint dc);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteDC(nint dc);

		[DllImport("gdi32.dll")]
		private static extern nint SelectObject(nint dc, nint obj);

		[DllImport("gdi32.dll")]
		private static extern bool DeleteObject(nint obj);

		[DllImport("gdi32.dll")]
		private static extern bool BitBlt(nint dest, int x, int y, int w, int h, nint src, int sx, int sy, uint rop);

		[DllImport("gdi32.dll")]
		private static extern nint CreateDIBSection(nint dc, ref BITMAPINFOHEADER info, uint usage, out nint bits, nint section, uint offset);
	}

	public const float BlurSigma = 2.2f;

	private readonly Thread _thread;

	private volatile bool _running = true;

	private volatile GlassBackdrop? _latest;

	private readonly Dictionary<GlassBackdrop, int> _leases = new Dictionary<GlassBackdrop, int>(ReferenceEqualityComparer.Instance);

	private readonly AutoResetEvent _wake = new AutoResetEvent(initialState: false);

	private (int X, int Y, int W, int H) _region;

	private (int X, int Y, int W, int H)? _shown;

	private volatile bool _shownChanged;

	private const double RetryDuplicationSeconds = 30.0;

	private const double KeepPausedDuplicationSeconds = 10.0;

	private const double BusyBudget = 0.12;

	private const double IdleBudget = 0.04;

	private const double StillFramesPerSecond = 4.0;

	private const double FewestFramesPerSecond = 2.0;

	private const double StillSeconds = 3.0;

	private readonly object _gate = new object();

	private volatile bool _paused;

	private readonly Func<(int X, int Y, int W, int H)>? _regionSource;

	private static int _passingRefusals;

	public double IdleFramesPerSecond { get; set; } = 12.0;

	public static double BudgetScale { get; set; } = 1.0;

	public float Blur { get; set; } = 2.2f;

	public float Scale { get; set; } = 1f;

	public bool FollowsLook { get; set; }

	public GlassBackdrop? Latest => _latest;

	public double FramesPerSecond { get; set; } = 30.0;

	public bool Paused
	{
		get
		{
			return _paused;
		}
		set
		{
			bool paused = _paused;
			_paused = value;
			if (paused && !value && _running)
			{
				_wake.Set();
			}
		}
	}

	public int Margin { get; set; }

	private static long Now => Stopwatch.GetTimestamp();

	private static int VirtualLeft => GetSystemMetrics(76);

	private static int VirtualTop => GetSystemMetrics(77);

	private static int VirtualWidth => GetSystemMetrics(78);

	private static int VirtualHeight => GetSystemMetrics(79);

	public event Action? FrameReady;

	public GlassLease Lease()
	{
		lock (_gate)
		{
			GlassBackdrop latest = _latest;
			if ((object)latest == null)
			{
				return default(GlassLease);
			}
			_leases[latest] = _leases.GetValueOrDefault(latest) + 1;
			return new GlassLease(this, latest);
		}
	}

	internal void Release(GlassBackdrop? picture)
	{
		if ((object)picture == null)
		{
			return;
		}
		lock (_gate)
		{
			if (!_leases.TryGetValue(picture, out var value))
			{
				return;
			}
			if (value > 1)
			{
				_leases[picture] = value - 1;
				return;
			}
			_leases.Remove(picture);
			if ((object)picture != _latest)
			{
				picture.Image.Dispose();
			}
		}
	}

	public DesktopBackdrop(Func<(int X, int Y, int W, int H)> regionSource)
		: this(0, 0, 0, 0)
	{
		_regionSource = regionSource;
	}

	public DesktopBackdrop(int x, int y, int width, int height)
	{
		_region = (X: x, Y: y, W: width, H: height);
		_thread = new Thread(Run)
		{
			IsBackground = true,
			Name = "Moku glass backdrop",
			Priority = ThreadPriority.BelowNormal
		};
		_thread.Start();
	}

	public void SetRegion(int x, int y, int width, int height)
	{
		lock (_gate)
		{
			_region = (X: x, Y: y, W: width, H: height);
		}
	}

	public void SetShown((int X, int Y, int W, int H)? shown)
	{
		lock (_gate)
		{
			(int, int, int, int)? tuple = shown;
			(int, int, int, int)? shown2 = _shown;
			bool hasValue = tuple.HasValue;
			if (hasValue == shown2.HasValue)
			{
				if (!hasValue)
				{
					return;
				}
				(int, int, int, int) valueOrDefault = tuple.GetValueOrDefault();
				(int, int, int, int) valueOrDefault2 = shown2.GetValueOrDefault();
				if (valueOrDefault.Item1 == valueOrDefault2.Item1 && valueOrDefault.Item2 == valueOrDefault2.Item2 && valueOrDefault.Item3 == valueOrDefault2.Item3 && valueOrDefault.Item4 == valueOrDefault2.Item4)
				{
					return;
				}
			}
			_shown = shown;
		}
		_shownChanged = true;
		_wake.Set();
	}

	private static long Ticks(double seconds)
	{
		return (long)(seconds * (double)Stopwatch.Frequency);
	}

	private void Nap(int milliseconds)
	{
		_wake.WaitOne(milliseconds);
	}

	private void Run()
	{
		Duplication duplication = null;
		ScreenCopy screenCopy = null;
		long retryAt = 0L;
		string text = "";
		int num = 0;
		long? num2 = null;
		long num3 = 0L;
		int num4 = 0;
		int num5 = 0;
		bool flag = Environment.GetEnvironmentVariable("MOKU_LOOP_DEBUG") == "1";
		double num6 = 0.0;
		long num7 = Now;
		(float, float) tuple = (Blur, Scale);
		long num8 = 0L;
		long num9 = 0L;
		long num10 = 0L;
		long num11 = Now + Ticks(3.0);
		while (_running)
		{
			try
			{
				if (Paused)
				{
					if (!num2.HasValue)
					{
						num2 = Now;
						screenCopy?.Release();
					}
					else if (duplication != null && Now - num2 > Ticks(10.0))
					{
						duplication.Dispose();
						duplication = null;
					}
					Nap(250);
					continue;
				}
				num2 = null;
				(int, int, int, int)? tuple2 = null;
				(int, int, int, int) tuple3;
				if (_regionSource != null)
				{
					tuple3 = _regionSource();
				}
				else
				{
					lock (_gate)
					{
						(int X, int Y, int W, int H) region = _region;
						tuple2 = _shown;
						tuple3 = region;
					}
				}
				if (tuple3.Item3 < 2 || tuple3.Item4 < 2)
				{
					Nap(100);
					continue;
				}
				tuple3 = Grow(tuple3, Margin);
				int num12 = tuple3.Item1 + tuple3.Item3 / 2;
				int y = tuple3.Item2 + tuple3.Item4 / 2;
				int x = num12;
				if (duplication != null && !duplication.Shows(x, y))
				{
					duplication.Dispose();
					duplication = null;
				}
				if (duplication == null)
				{
					string text2 = Win32.ScreenAt(x, y)?.Device ?? "";
					if (text2 != text)
					{
						text = text2;
						retryAt = 0L;
					}
					if (screenCopy == null || (Now >= retryAt && !Duplication.IsRefused(text2)))
					{
						Duplication duplication2 = TryDuplicate(x, y, text2, ref retryAt);
						if (duplication2 != null)
						{
							screenCopy?.Dispose();
							screenCopy = null;
							duplication = duplication2;
							num6 = 0.0;
						}
						else if (screenCopy == null)
						{
							screenCopy = new ScreenCopy();
						}
					}
				}
				bool flag2 = (double)num5 > FramesPerSecond;
				double num13 = (flag2 ? Math.Min(IdleFramesPerSecond, FramesPerSecond) : FramesPerSecond);
				if ((double)(Now - num7) / (double)Stopwatch.Frequency > 3.0)
				{
					num13 = Math.Min(num13, 4.0);
				}
				if (num6 > 0.0)
				{
					num13 = Math.Min(num13, Math.Max(2.0, (flag2 ? 0.04 : 0.12) * BudgetScale / num6));
				}
				long num14 = (long)((double)Stopwatch.Frequency / Math.Max(1.0, num13));
				long num15 = num3 + num14 - Now;
				while (num15 > 0 && _running && !_shownChanged)
				{
					Nap((int)Math.Ceiling((double)num15 * 1000.0 / (double)Stopwatch.Frequency));
					num15 = num3 + num14 - Now;
				}
				if (!_running)
				{
					break;
				}
				if (_shownChanged)
				{
					_shownChanged = false;
					lock (_gate)
					{
						tuple2 = _shown;
					}
				}
				GlassBlurLook screen = GlassLook.Screen;
				(float, float) tuple4 = (FollowsLook ? (screen.Sigma, screen.Scale) : (Blur, Scale));
				(float, float) tuple5 = tuple4;
				(float, float) tuple6 = tuple;
				if (tuple5.Item1 != tuple6.Item1 || tuple5.Item2 != tuple6.Item2)
				{
					tuple = tuple4;
					screenCopy?.Forget();
					duplication?.Forget();
				}
				long now = Now;
				GlassBackdrop glassBackdrop = ((screenCopy != null) ? screenCopy.Take(tuple3, tuple.Item1, tuple.Item2) : duplication.Take(tuple2 ?? tuple3, tuple3, tuple.Item1, tuple.Item2));
				if (screenCopy == null)
				{
					num = 0;
				}
				num3 = Now;
				double num16 = screenCopy?.LastWorkSeconds ?? duplication.LastWorkSeconds;
				if (num16 > 0.0)
				{
					num6 = ((num6 == 0.0) ? num16 : (num6 * 0.85 + Math.Min(num16, 0.25) * 0.15));
				}
				if (flag)
				{
					num8++;
					num10 += num3 - now;
					if ((object)glassBackdrop != null)
					{
						num9++;
					}
					if (num3 >= num11)
					{
						Log.Write($"glass: {(double)num8 / 3.0:0.0} looks/s, {(double)num9 / 3.0:0.0} new/s, {((num8 == 0L) ? 0.0 : ((double)num10 * 1000.0 / (double)Stopwatch.Frequency / (double)num8)):0.00} ms a look, region {(tuple2 ?? tuple3).Item3}x{(tuple2 ?? tuple3).Item4}, {((screenCopy != null) ? "screen copy" : "duplication")}");
						num8 = (num9 = (num10 = 0L));
						num11 = num3 + Stopwatch.Frequency * 3;
					}
				}
				if ((object)glassBackdrop == null)
				{
					num5++;
					continue;
				}
				num5 = 0;
				num7 = num3;
				Publish(glassBackdrop);
				num4 = 0;
				continue;
			}
			catch (Exception ex)
			{
				if (++num4 <= 3)
				{
					Log.Write("Glass backdrop: " + ex.Message);
				}
				if (duplication != null && !Duplication.IsPassing(ex.HResult) && ++num >= 3)
				{
					Duplication.Refuse(text, ex.HResult);
					num = 0;
				}
				duplication?.Dispose();
				duplication = null;
				Nap(Math.Min(5000, 500 * num4));
				continue;
			}
		}
		duplication?.Dispose();
		screenCopy?.Dispose();
		RetireAll();
	}

	private static Duplication? TryDuplicate(int x, int y, string device, ref long retryAt)
	{
		if (Duplication.IsRefused(device))
		{
			return null;
		}
		try
		{
			Duplication? duplication = Duplication.For(x, y, device);
			if (duplication == null)
			{
				retryAt = Now + Ticks(30.0);
			}
			return duplication;
		}
		catch (Exception ex)
		{
			retryAt = Now + Ticks(30.0);
			if (Duplication.IsRefused(device))
			{
				Log.Write($"Glass backdrop: no desktop duplication for {device} (0x{ex.HResult:X8}); copying that screen instead");
			}
			else if (++_passingRefusals <= 3)
			{
				Log.Write($"Glass backdrop: desktop duplication not available now (0x{ex.HResult:X8}); copying the screen, asking again in {30.0:0} s");
			}
			return null;
		}
	}

	private static (int X, int Y, int W, int H) Grow((int X, int Y, int W, int H) r, int margin)
	{
		int num = Math.Max(r.X - margin, VirtualLeft);
		int num2 = Math.Max(r.Y - margin, VirtualTop);
		int num3 = Math.Min(r.X + r.W + margin, VirtualLeft + VirtualWidth);
		int num4 = Math.Min(r.Y + r.H + margin, VirtualTop + VirtualHeight);
		return (X: num, Y: num2, W: Math.Max(0, num3 - num), H: Math.Max(0, num4 - num2));
	}

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int index);

	private void Publish(GlassBackdrop next)
	{
		lock (_gate)
		{
			if (!_running)
			{
				next.Image.Dispose();
				return;
			}
			GlassBackdrop latest = _latest;
			_latest = next;
			if ((object)latest != null && !_leases.ContainsKey(latest))
			{
				latest.Image.Dispose();
			}
		}
		this.FrameReady?.Invoke();
	}

	private void RetireAll()
	{
		lock (_gate)
		{
			GlassBackdrop latest = _latest;
			_latest = null;
			if ((object)latest != null && !_leases.ContainsKey(latest))
			{
				latest.Image.Dispose();
			}
		}
	}

	public void Dispose()
	{
		_running = false;
		_wake.Set();
		if (_thread.Join(1500))
		{
			_wake.Dispose();
		}
	}
}
