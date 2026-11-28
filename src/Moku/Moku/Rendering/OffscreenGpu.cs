using System;
using SkiaSharp;
using Vortice.DXGI;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Moku.Rendering;

// A small GPU canvas with no window: Skia draws into a Direct3D 12 texture and the finished frame is
// read back into memory (here, the settings preview's WriteableBitmap). Shaders such as the liquid
// glass cost a fraction of what they cost on the CPU. Use from one thread only.
internal sealed class OffscreenGpu : IDisposable
{
	private IDXGIFactory4? _factory;

	private IDXGIAdapter1? _adapter;

	private ID3D12Device2? _device;

	private ID3D12CommandQueue? _queue;

	private GRVorticeD3DBackendContext? _backend;

	private GRContext? _context;

	private SKSurface? _surface;

	private SKImageInfo _info;

	public static OffscreenGpu? TryCreate()
	{
		OffscreenGpu offscreenGpu = new OffscreenGpu();
		try
		{
			offscreenGpu.Build();
			return offscreenGpu;
		}
		catch (Exception ex)
		{
			Log.Write("Offscreen GPU unavailable, drawing on the CPU: " + ex.Message);
			offscreenGpu.Dispose();
			return null;
		}
	}

	private void Build()
	{
		_factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(debug: false);
		_adapter = GpuCompositionHost.PickAdapter(_factory);
		_device = D3D12.D3D12CreateDevice<ID3D12Device2>(_adapter, FeatureLevel.Level_11_0);
		_queue = _device.CreateCommandQueue(CommandListType.Direct, CommandQueuePriority.Normal);
		_backend = new GRVorticeD3DBackendContext
		{
			Adapter = _adapter,
			Device = _device,
			Queue = _queue
		};
		_context = GRContext.CreateDirect3D(_backend) ?? throw new InvalidOperationException("GRContext.CreateDirect3D returned null.");
		_context.SetResourceCacheLimit(33554432L);
	}

	// The canvas for a frame of this size (the texture is kept while the size stays the same).
	public SKCanvas? Begin(int width, int height)
	{
		if (_context == null)
		{
			return null;
		}
		if (_surface == null || _info.Width != width || _info.Height != height)
		{
			_surface?.Dispose();
			_info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
			_surface = SKSurface.Create(_context, budgeted: true, _info);
		}
		return _surface?.Canvas;
	}

	// Finishes the frame and copies it into `pixels` (BGRA, premultiplied).
	public bool End(nint pixels, int rowBytes)
	{
		if (_surface == null || _context == null)
		{
			return false;
		}
		_context.Flush();
		return _surface.ReadPixels(_info, pixels, rowBytes, 0, 0);
	}

	public bool DeviceLost
	{
		get
		{
			try
			{
				return (object)_device == null || _device.DeviceRemovedReason.Failure;
			}
			catch
			{
				return true;
			}
		}
	}

	public void Dispose()
	{
		_surface?.Dispose();
		_surface = null;
		_context?.Dispose();
		_context = null;
		_backend?.Dispose();
		_backend = null;
		_queue?.Dispose();
		_queue = null;
		_device?.Dispose();
		_device = null;
		_adapter?.Dispose();
		_adapter = null;
		_factory?.Dispose();
		_factory = null;
	}
}
