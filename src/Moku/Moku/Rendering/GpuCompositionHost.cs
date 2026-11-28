using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Moku.Platform;
using SharpGen.Runtime;
using SkiaSharp;
using Vortice.DXGI;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DirectComposition;

namespace Moku.Rendering;

public sealed class GpuCompositionHost : IDisposable
{
	private const int BufferCount = 2;

	private const long SkiaResourceCacheBytes = 16777216L;

	private static readonly Format SurfaceFormat = Format.B8G8R8A8_UNorm;

	private IDXGIFactory4 _factory;

	private IDXGIAdapter1 _adapter;

	private ID3D12Device2 _device;

	private ID3D12CommandQueue _queue;

	private ID3D12Fence _fence;

	private readonly AutoResetEvent _fenceEvent = new AutoResetEvent(initialState: false);

	private ulong _fenceValue;

	private readonly ulong[] _frameFenceValues = new ulong[2];

	private ID3D12CommandAllocator[] _allocators;

	private ID3D12GraphicsCommandList _commandList;

	private IDXGISwapChain1 _swapChain;

	private IDXGISwapChain2 _swapChain2;

	private IDXGISwapChain3 _swapChain3;

	private nint _frameLatencyWaitable;

	private readonly ID3D12Resource?[] _backBuffers = new ID3D12Resource[2];

	private IDCompositionDesktopDevice _dcompDevice;

	private IDCompositionTarget _dcompTarget;

	private IDCompositionVisual2 _dcompVisual;

	private GRVorticeD3DBackendContext _backendContext;

	private GRContext _grContext;

	private readonly GRVorticeD3DTextureResourceInfo?[] _textureInfos = new GRVorticeD3DTextureResourceInfo[2];

	private readonly GRBackendRenderTarget?[] _renderTargets = new GRBackendRenderTarget[2];

	private readonly SKSurface?[] _surfaces = new SKSurface[2];

	private readonly SKSurface?[] _clearTypeSurfaces = new SKSurface[2];

	private readonly SKPixelGeometry[] _clearTypeMadeFor = new SKPixelGeometry[2];

	private ID3D12InfoQueue? _infoQueue;

	private bool _disposed;

	private bool _faulted;

	private nint _hwnd;

	private bool _ready;

	private static readonly List<object> Parked = new List<object>();

	private const uint ReleaseWaitMs = 3000u;

	private const uint PaceTimeoutMs = 100u;

	private const uint ShortPaceTimeoutMs = 34u;

	private const uint FenceRecheckMs = 250u;

	private bool _parked;

	public bool ClearTypeText { get; set; }

	public double LastDrawMs { get; private set; }

	public double LastFlushMs { get; private set; }

	public double LastWorkMs => LastWaitMs + LastDrawMs + LastFlushMs + LastPresentMs;

	public double LastPresentMs { get; private set; }

	public double LastWaitMs { get; private set; }

	public double LastPaceMs { get; private set; }

	public string LastFrameReport => $"pace {LastPaceMs:0.0}, gpu wait {LastWaitMs:0.0}, record {LastDrawMs:0.0}, flush {LastFlushMs:0.0}, present {LastPresentMs:0.0}";

	public int Width { get; private set; }

	public int Height { get; private set; }

	public nint FrameLatencyWaitable => _frameLatencyWaitable;

	public string AdapterName { get; private set; } = "unknown";

	public IDCompositionDesktopDevice CompositionDevice
	{
		get
		{
			EnsureReady();
			return _dcompDevice;
		}
	}

	public IDCompositionVisual2 RootVisual
	{
		get
		{
			EnsureReady();
			return _dcompVisual;
		}
	}

	public bool DeviceLost
	{
		get
		{
			if (!_ready)
			{
				return true;
			}
			try
			{
				return _device.DeviceRemovedReason.Failure;
			}
			catch (Exception)
			{
				return true;
			}
		}
	}

	public int DeviceGeneration { get; private set; }

	public uint FrameTimeoutMs { get; init; } = uint.MaxValue;

	public bool PaceToDisplay { get; init; }

	public int SyncInterval { get; set; } = 1;

	public bool SkipWhenBehind { get; init; }

	public bool LastFrameSkipped { get; private set; }

	private void EnsureReady()
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		if (!_ready)
		{
			throw new InvalidOperationException("The graphics pipeline is not built (the device was lost and is not back yet).");
		}
	}

	public void Initialize(nint hwnd, int width, int height)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		try
		{
			Build(hwnd, width, height);
			_ready = true;
		}
		catch (Exception)
		{
			ReleaseGraphics();
			throw;
		}
	}

	private void Build(nint hwnd, int width, int height)
	{
		_hwnd = hwnd;
		Width = Math.Max(1, width);
		Height = Math.Max(1, height);
		_factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(debug: false);
		_adapter = PickAdapter(_factory);
		AdapterName = _adapter.Description1.Description;
		_device = D3D12.D3D12CreateDevice<ID3D12Device2>(_adapter, FeatureLevel.Level_11_0);
		_queue = _device.CreateCommandQueue(CommandListType.Direct, CommandQueuePriority.Normal);
		_infoQueue = _device.QueryInterfaceOrNull<ID3D12InfoQueue>();
		_fence = _device.CreateFence(0uL);
		_allocators = new ID3D12CommandAllocator[2];
		for (int i = 0; i < 2; i++)
		{
			_allocators[i] = _device.CreateCommandAllocator(CommandListType.Direct);
		}
		_commandList = _device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, _allocators[0]);
		_commandList.Close();
		CreateSwapChain();
		CreateComposition(hwnd);
		CreateSkiaContext();
	}

	internal static IDXGIAdapter1 PickAdapter(IDXGIFactory4 factory)
	{
		IDXGIFactory6 iDXGIFactory = factory.QueryInterfaceOrNull<IDXGIFactory6>();
		if ((object)iDXGIFactory != null)
		{
			using (iDXGIFactory)
			{
				IDXGIAdapter1 adapter;
				for (uint num = 0u; iDXGIFactory.EnumAdapterByGpuPreference<IDXGIAdapter1>(num, GpuPreference.MinimumPower, out adapter).Success; num++)
				{
					if ((object)adapter != null)
					{
						if ((adapter.Description1.Flags & AdapterFlags.Software) == 0)
						{
							return adapter;
						}
						adapter.Dispose();
					}
				}
			}
		}
		IDXGIAdapter1 adapterOut;
		for (uint num2 = 0u; factory.EnumAdapters1(num2, out adapterOut).Success; num2++)
		{
			if ((object)adapterOut != null)
			{
				if ((adapterOut.Description1.Flags & AdapterFlags.Software) == 0)
				{
					return adapterOut;
				}
				adapterOut.Dispose();
			}
		}
		throw new InvalidOperationException("No hardware DXGI adapter found.");
	}

	private void CreateSwapChain()
	{
		SwapChainDescription1 swapChainDescription = default(SwapChainDescription1);
		swapChainDescription.Width = (uint)Width;
		swapChainDescription.Height = (uint)Height;
		swapChainDescription.Format = SurfaceFormat;
		swapChainDescription.Stereo = false;
		swapChainDescription.SampleDescription = new SampleDescription(1u, 0u);
		swapChainDescription.BufferUsage = Usage.RenderTargetOutput;
		swapChainDescription.BufferCount = 2u;
		swapChainDescription.Scaling = Scaling.Stretch;
		swapChainDescription.SwapEffect = SwapEffect.FlipSequential;
		swapChainDescription.AlphaMode = AlphaMode.Premultiplied;
		swapChainDescription.Flags = SwapChainFlags.FrameLatencyWaitableObject;
		SwapChainDescription1 desc = swapChainDescription;
		_swapChain = _factory.CreateSwapChainForComposition(_queue, desc);
		_swapChain2 = _swapChain.QueryInterface<IDXGISwapChain2>();
		_swapChain3 = _swapChain.QueryInterface<IDXGISwapChain3>();
		_swapChain2.MaximumFrameLatency = 1u;
		_frameLatencyWaitable = _swapChain2.FrameLatencyWaitableObject;
		AcquireBackBuffers();
	}

	private void AcquireBackBuffers()
	{
		for (int i = 0; i < 2; i++)
		{
			_backBuffers[i] = _swapChain.GetBuffer<ID3D12Resource>((uint)i);
		}
	}

	private void ReleaseBackBuffers()
	{
		for (int i = 0; i < 2; i++)
		{
			_surfaces[i]?.Dispose();
			_surfaces[i] = null;
			_clearTypeSurfaces[i]?.Dispose();
			_clearTypeSurfaces[i] = null;
			_renderTargets[i]?.Dispose();
			_renderTargets[i] = null;
			_textureInfos[i]?.Dispose();
			_textureInfos[i] = null;
			_backBuffers[i]?.Dispose();
			_backBuffers[i] = null;
		}
	}

	private SKSurface GetOrCreateSurface(int index, ID3D12Resource backBuffer)
	{
		SKPixelGeometry sKPixelGeometry = (ClearTypeText ? TextPixels.Geometry : SKPixelGeometry.Unknown);
		if (sKPixelGeometry == SKPixelGeometry.Unknown)
		{
			SKSurface[] surfaces = _surfaces;
			return surfaces[index] ?? (surfaces[index] = Wrap(TargetFor(index, backBuffer), SKPixelGeometry.Unknown));
		}
		SKSurface sKSurface = _clearTypeSurfaces[index];
		if (sKSurface != null && _clearTypeMadeFor[index] == sKPixelGeometry)
		{
			return sKSurface;
		}
		_clearTypeSurfaces[index]?.Dispose();
		_clearTypeSurfaces[index] = Wrap(TargetFor(index, backBuffer), sKPixelGeometry);
		_clearTypeMadeFor[index] = sKPixelGeometry;
		return _clearTypeSurfaces[index];
	}

	private GRBackendRenderTarget TargetFor(int index, ID3D12Resource backBuffer)
	{
		GRBackendRenderTarget gRBackendRenderTarget = _renderTargets[index];
		if (gRBackendRenderTarget != null)
		{
			return gRBackendRenderTarget;
		}
		GRVorticeD3DTextureResourceInfo gRVorticeD3DTextureResourceInfo = new GRVorticeD3DTextureResourceInfo
		{
			Resource = backBuffer,
			ResourceState = ResourceStates.RenderTarget,
			Format = SurfaceFormat,
			LevelCount = 1u,
			SampleCount = 1u
		};
		_textureInfos[index] = gRVorticeD3DTextureResourceInfo;
		return _renderTargets[index] = new GRBackendRenderTarget(Width, Height, gRVorticeD3DTextureResourceInfo);
	}

	private SKSurface Wrap(GRBackendRenderTarget target, SKPixelGeometry stripes)
	{
		return SKSurface.Create(_grContext, target, GRSurfaceOrigin.TopLeft, SKColorType.Bgra8888, new SKSurfaceProperties(stripes)) ?? throw new InvalidOperationException("SKSurface.Create returned null.");
	}

	private void Barrier(int index, ID3D12Resource resource, ResourceStates from, ResourceStates to)
	{
		_commandList.Reset(_allocators[index]);
		_commandList.ResourceBarrierTransition(resource, from, to);
		_commandList.Close();
		_queue.ExecuteCommandList(_commandList);
	}

	public void CommitComposition()
	{
		EnsureReady();
		_dcompDevice.Commit().CheckError();
	}

	private void CreateComposition(nint hwnd)
	{
		Marshal.ThrowExceptionForHR(Win32.DCompositionCreateDevice2(0, typeof(IDCompositionDesktopDevice).GUID, out var compositionDevice));
		_dcompDevice = new IDCompositionDesktopDevice(compositionDevice);
		_dcompDevice.CreateTargetForHwnd(hwnd, true, out _dcompTarget).CheckError();
		_dcompVisual = _dcompDevice.CreateVisual();
		_dcompVisual.SetContent(_swapChain).CheckError();
		_dcompTarget.SetRoot(_dcompVisual).CheckError();
		_dcompDevice.Commit().CheckError();
	}

	private void CreateSkiaContext()
	{
		_backendContext = new GRVorticeD3DBackendContext
		{
			Adapter = _adapter,
			Device = _device,
			Queue = _queue
		};
		_grContext = GRContext.CreateDirect3D(_backendContext) ?? throw new InvalidOperationException("GRContext.CreateDirect3D returned null.");
		_grContext.SetResourceCacheLimit(16777216L);
	}

	public void SimulateDeviceLoss()
	{
		if (!_ready)
		{
			return;
		}
		using ID3D12Device5 iD3D12Device = _device.QueryInterfaceOrNull<ID3D12Device5>();
		if ((object)iD3D12Device == null)
		{
			Log.Write("Device loss cannot be simulated on this driver.");
			return;
		}
		Log.Write("Dropping the graphics device on purpose.");
		iD3D12Device.RemoveDevice();
	}

	public void Recreate()
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		nint hwnd = _hwnd;
		int width = Width;
		int height = Height;
		ReleaseGraphics();
		_faulted = false;
		Initialize(hwnd, width, height);
		DeviceGeneration++;
		Log.Write("The graphics device was rebuilt after it was lost.");
	}

	/// <summary>
	/// Resource saver: frees Skia's unlocked GPU resources (cached textures, glyph atlases, scratch buffers)
	/// so a game gets the video memory back. Called on the thread that renders; the next frame rebuilds
	/// whatever it needs.
	/// </summary>
	public void PurgeCaches()
	{
		if (_disposed || !_ready || _faulted || (object)_grContext == null)
		{
			return;
		}
		_grContext.PurgeUnlockedResources(scratchResourcesOnly: false);
	}

	/// <summary>Bytes Skia's GPU resource cache holds now (for the resource saver's log).</summary>
	public long CacheBytes
	{
		get
		{
			if (_disposed || !_ready || (object)_grContext == null)
			{
				return 0L;
			}
			_grContext.GetResourceCacheUsage(out int _, out long bytes);
			return bytes;
		}
	}

	public void WarmUp(Action<SKCanvas> draw)
	{
		ObjectDisposedException.ThrowIf(_disposed, this);
		if (_faulted || DeviceLost)
		{
			return;
		}
		ID3D12Resource iD3D12Resource = _backBuffers[0];
		if ((object)iD3D12Resource == null)
		{
			return;
		}
		using ID3D12Resource resource = _device.CreateCommittedResource<ID3D12Resource>(new HeapProperties(HeapType.Default), HeapFlags.None, iD3D12Resource.Description, ResourceStates.RenderTarget, null);
		using GRVorticeD3DTextureResourceInfo d3dTextureInfo = new GRVorticeD3DTextureResourceInfo
		{
			Resource = resource,
			ResourceState = ResourceStates.RenderTarget,
			Format = SurfaceFormat,
			LevelCount = 1u,
			SampleCount = 1u
		};
		using GRBackendRenderTarget renderTarget = new GRBackendRenderTarget(Width, Height, d3dTextureInfo);
		using SKSurface sKSurface = SKSurface.Create(_grContext, renderTarget, GRSurfaceOrigin.TopLeft, SKColorType.Bgra8888, new SKSurfaceProperties(TextPixels.Geometry));
		if (sKSurface != null)
		{
			sKSurface.Canvas.Clear(SKColors.Transparent);
			draw(sKSurface.Canvas);
			_grContext.Flush();
			_grContext.Submit(synchronous: true);
		}
	}

	public void RenderFrame(Action<SKCanvas> draw)
	{
		EnsureReady();
		if (_faulted)
		{
			RestartCommandObjects();
		}
		try
		{
			Frame(draw);
		}
		catch (TimeoutException)
		{
			throw;
		}
		catch (Exception)
		{
			_faulted = true;
			if (DeviceLost)
			{
				Log.Write("Frame failed with the device lost (" + (_ready ? _device.DeviceRemovedReason.ToString() : "pipeline let go") + ").");
			}
			throw;
		}
	}

	private void RestartCommandObjects()
	{
		Result deviceRemovedReason = _device.DeviceRemovedReason;
		if (deviceRemovedReason.Failure)
		{
			throw new InvalidOperationException($"The graphics device was lost ({deviceRemovedReason}).");
		}
		if (!TryWaitForGpuIdle(3000u))
		{
			throw new TimeoutException("The GPU is still busy after a failed frame.");
		}
		try
		{
			_commandList.Dispose();
			_commandList = null;
			for (int i = 0; i < 2; i++)
			{
				_allocators[i].Dispose();
				_allocators[i] = null;
				_allocators[i] = _device.CreateCommandAllocator(CommandListType.Direct);
			}
			_commandList = _device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, _allocators[0]);
			_commandList.Close();
		}
		catch (Exception)
		{
			ReleaseGraphics();
			throw;
		}
		_faulted = false;
		Array.Clear(_frameFenceValues);
		Log.Write("Recovered the frame pipeline after a failed frame.");
	}

	private void Frame(Action<SKCanvas> draw)
	{
		LastFrameSkipped = false;
		if (SkipWhenBehind)
		{
			int currentBackBufferIndex = (int)_swapChain3.CurrentBackBufferIndex;
			if (_frameFenceValues[currentBackBufferIndex] != 0L && _fence.CompletedValue < _frameFenceValues[currentBackBufferIndex])
			{
				LastFrameSkipped = true;
				double num2 = (LastPresentMs = 0.0);
				double num4 = (LastFlushMs = num2);
				double num6 = (LastDrawMs = num4);
				double lastPaceMs = (LastWaitMs = num6);
				LastPaceMs = lastPaceMs;
				return;
			}
		}
		long timestamp = Stopwatch.GetTimestamp();
		if (PaceToDisplay && _frameLatencyWaitable != 0)
		{
			Win32.WaitForSingleObject(_frameLatencyWaitable, SkipWhenBehind ? 34u : 100u);
		}
		int currentBackBufferIndex2 = (int)_swapChain3.CurrentBackBufferIndex;
		long timestamp2 = Stopwatch.GetTimestamp();
		LastPaceMs = (double)(timestamp2 - timestamp) * 1000.0 / (double)Stopwatch.Frequency;
		WaitForFrame(_frameFenceValues[currentBackBufferIndex2]);
		long timestamp3 = Stopwatch.GetTimestamp();
		ID3D12Resource iD3D12Resource = _backBuffers[currentBackBufferIndex2] ?? throw new InvalidOperationException("Back buffer missing.");
		_allocators[currentBackBufferIndex2].Reset();
		Barrier(currentBackBufferIndex2, iD3D12Resource, ResourceStates.Common, ResourceStates.RenderTarget);
		SKCanvas canvas = GetOrCreateSurface(currentBackBufferIndex2, iD3D12Resource).Canvas;
		canvas.Clear(SKColors.Transparent);
		draw(canvas);
		long timestamp4 = Stopwatch.GetTimestamp();
		_grContext.Flush();
		_grContext.Submit();
		long timestamp5 = Stopwatch.GetTimestamp();
		Barrier(currentBackBufferIndex2, iD3D12Resource, ResourceStates.RenderTarget, ResourceStates.Common);
		_swapChain.Present((uint)Math.Clamp(SyncInterval, 1, 4), PresentFlags.None).CheckError();
		_frameFenceValues[currentBackBufferIndex2] = ++_fenceValue;
		_queue.Signal(_fence, _fenceValue).CheckError();
		long timestamp6 = Stopwatch.GetTimestamp();
		double num8 = 1000.0 / (double)Stopwatch.Frequency;
		LastWaitMs = (double)(timestamp3 - timestamp2) * num8;
		LastDrawMs = (double)(timestamp4 - timestamp3) * num8;
		LastFlushMs = (double)(timestamp5 - timestamp4) * num8;
		LastPresentMs = (double)(timestamp6 - timestamp5) * num8;
	}

	private void WaitForFrame(ulong target)
	{
		if (!WaitForFence(target, FrameTimeoutMs))
		{
			throw new TimeoutException("The GPU did not finish a frame in " + FrameTimeoutMs + " ms.");
		}
	}

	private bool WaitForFence(ulong target, uint timeoutMs)
	{
		if (target == 0L || _fence.CompletedValue >= target)
		{
			return true;
		}
		_fence.SetEventOnCompletion(target, _fenceEvent).CheckError();
		nint hHandle = _fenceEvent.SafeWaitHandle.DangerousGetHandle();
		long num = ((timeoutMs == uint.MaxValue) ? long.MaxValue : (Environment.TickCount64 + timeoutMs));
		while (_fence.CompletedValue < target)
		{
			if (num == long.MaxValue)
			{
				Win32.WaitForSingleObject(hHandle, 250u);
				continue;
			}
			long num2 = num - Environment.TickCount64;
			if (num2 <= 0)
			{
				return false;
			}
			Win32.WaitForSingleObject(hHandle, (uint)num2);
		}
		return true;
	}

	private void WaitForGpuIdle()
	{
		ulong num = ++_fenceValue;
		_queue.Signal(_fence, num);
		WaitForFrame(num);
	}

	private bool TryWaitForGpuIdle(uint timeoutMs)
	{
		if ((object)_queue == null || (object)_fence == null)
		{
			return true;
		}
		ulong num = ++_fenceValue;
		_queue.Signal(_fence, num);
		return WaitForFence(num, timeoutMs);
	}

	public void Resize(int width, int height)
	{
		width = Math.Max(1, width);
		height = Math.Max(1, height);
		if (width == Width && height == Height)
		{
			return;
		}
		ObjectDisposedException.ThrowIf(_disposed, this);
		if (!_ready)
		{
			Width = width;
			Height = height;
			return;
		}
		_grContext.Flush();
		_grContext.Submit(synchronous: true);
		WaitForGpuIdle();
		Width = width;
		Height = height;
		try
		{
			ReplaceBuffers(width, height);
		}
		catch (Exception)
		{
			Log.Write("Resizing the swapchain failed; the graphics pipeline is rebuilt");
			ReleaseGraphics();
			throw;
		}
	}

	private void ReplaceBuffers(int width, int height)
	{
		ReleaseBackBuffers();
		Array.Clear(_frameFenceValues);
		_grContext.PurgeResources();
		Result value = _swapChain.ResizeBuffers(2u, (uint)width, (uint)height, SurfaceFormat, SwapChainFlags.FrameLatencyWaitableObject);
		if (value.Failure)
		{
			Log.Write($"ResizeBuffers refused ({value}); recreating the swapchain");
			if (_frameLatencyWaitable != 0)
			{
				Win32.CloseHandle(_frameLatencyWaitable);
			}
			_frameLatencyWaitable = 0;
			_swapChain3.Dispose();
			_swapChain3 = null;
			_swapChain2.Dispose();
			_swapChain2 = null;
			_swapChain.Dispose();
			_swapChain = null;
			CreateSwapChain();
			_dcompVisual.SetContent(_swapChain).CheckError();
			_dcompDevice.Commit().CheckError();
		}
		else
		{
			AcquireBackBuffers();
		}
	}

	public IReadOnlyList<string> DrainValidationMessages()
	{
		if ((object)_infoQueue == null)
		{
			return Array.Empty<string>();
		}
		List<string> list = new List<string>();
		ulong numStoredMessages = _infoQueue.NumStoredMessages;
		for (ulong num = 0uL; num < numStoredMessages; num++)
		{
			Message message = _infoQueue.GetMessage(num);
			list.Add($"[{message.Severity}] {message.Id}: {message.Description}");
		}
		_infoQueue.ClearStoredMessages();
		return list;
	}

	public void Dispose()
	{
		if (!_disposed)
		{
			_disposed = true;
			ReleaseGraphics();
			if (!_parked)
			{
				_fenceEvent.Dispose();
			}
		}
	}

	private void ReleaseGraphics()
	{
		_ready = false;
		bool flag;
		try
		{
			flag = TryWaitForGpuIdle(3000u);
		}
		catch (Exception)
		{
			flag = true;
		}
		bool flag2;
		try
		{
			flag2 = (object)_device == null || _device.DeviceRemovedReason.Failure;
		}
		catch (Exception)
		{
			flag2 = true;
		}
		_dcompVisual?.Dispose();
		_dcompVisual = null;
		_dcompTarget?.Dispose();
		_dcompTarget = null;
		_dcompDevice?.Dispose();
		_dcompDevice = null;
		if (_frameLatencyWaitable != 0)
		{
			Win32.CloseHandle(_frameLatencyWaitable);
		}
		_frameLatencyWaitable = 0;
		if (flag || flag2)
		{
			FreeGpuObjects();
		}
		else
		{
			Log.Write("The GPU did not finish its work in time; its objects are kept rather than freed under it.");
			ParkGpuObjects();
		}
		_backendContext = null;
		_grContext = null;
		_commandList = null;
		_allocators = null;
		_fence = null;
		_infoQueue = null;
		_queue = null;
		_device = null;
		_adapter = null;
		_factory = null;
		_swapChain = null;
		_swapChain2 = null;
		_swapChain3 = null;
		Array.Clear(_frameFenceValues);
		_fenceValue = 0uL;
	}

	private void FreeGpuObjects()
	{
		_grContext?.Dispose();
		_backendContext?.Dispose();
		ReleaseBackBuffers();
		_swapChain3?.Dispose();
		_swapChain2?.Dispose();
		_swapChain?.Dispose();
		_commandList?.Dispose();
		if (_allocators != null)
		{
			ID3D12CommandAllocator[] allocators = _allocators;
			for (int i = 0; i < allocators.Length; i++)
			{
				allocators[i]?.Dispose();
			}
		}
		_fence?.Dispose();
		_infoQueue?.Dispose();
		_queue?.Dispose();
		_device?.Dispose();
		_adapter?.Dispose();
		_factory?.Dispose();
	}

	private void ParkGpuObjects()
	{
		_parked = true;
		List<object> list = new List<object>
		{
			_grContext, _backendContext, _swapChain3, _swapChain2, _swapChain, _commandList, _fence, _infoQueue, _queue, _device,
			_adapter, _factory
		};
		if (_allocators != null)
		{
			list.AddRange(_allocators);
		}
		for (int i = 0; i < 2; i++)
		{
			list.Add(_surfaces[i]);
			list.Add(_clearTypeSurfaces[i]);
			list.Add(_renderTargets[i]);
			list.Add(_textureInfos[i]);
			list.Add(_backBuffers[i]);
			_surfaces[i] = null;
			_clearTypeSurfaces[i] = null;
			_renderTargets[i] = null;
			_textureInfos[i] = null;
			_backBuffers[i] = null;
		}
		lock (Parked)
		{
			Parked.AddRange(list.OfType<object>());
		}
	}
}
