using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Moku.Platform;
using SkiaSharp;
using WinRT;
using Windows.System;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

namespace Moku.Rendering;

internal sealed class AcrylicBackdrop : IDisposable
{
	private struct DispatcherQueueOptions
	{
		public int dwSize;

		public int threadType;

		public int apartmentType;
	}

	[ComImport]
	[Guid("29E691FA-4567-4DCA-B319-D0F207EB6807")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface ICompositorDesktopInterop
	{
		nint CreateDesktopWindowTarget(nint hwndTarget, [MarshalAs(UnmanagedType.Bool)] bool isTopmost);

		void EnsureOnThread(uint threadId);
	}

	private const int DWMWA_USE_HOSTBACKDROPBRUSH = 17;

	private static nint _dispatcherQueueController;

	private readonly Compositor _compositor;

	private readonly DesktopWindowTarget _target;

	private readonly SpriteVisual _sprite;

	private readonly CompositionRoundedRectangleGeometry _shape;

	private (Vector2 Offset, Vector2 Size, float Radius, bool Visible) _last = (Offset: default(Vector2), Size: default(Vector2), Radius: -1f, Visible: false);

	public static bool IsSupported
	{
		get
		{
			if (Environment.OSVersion.Version.Build < 22000)
			{
				return TestMode;
			}
			return true;
		}
	}

	public static bool TestMode => Environment.GetEnvironmentVariable("MOKU_ACRYLIC_TEST") == "1";

	private AcrylicBackdrop(nint hwnd)
	{
		_compositor = new Compositor();
		nint num = CastExtensions.As<ICompositorDesktopInterop>(_compositor).CreateDesktopWindowTarget(hwnd, isTopmost: false);
		try
		{
			_target = MarshalInterface<DesktopWindowTarget>.FromAbi(num);
		}
		finally
		{
			Marshal.Release(num);
		}
		_sprite = _compositor.CreateSpriteVisual();
		_sprite.Brush = (TestMode ? ((CompositionBrush)_compositor.CreateColorBrush(Color.FromArgb(144, byte.MaxValue, 48, 48))) : ((CompositionBrush)_compositor.CreateHostBackdropBrush()));
		_shape = _compositor.CreateRoundedRectangleGeometry();
		_sprite.Clip = _compositor.CreateGeometricClip(_shape);
		_sprite.IsVisible = false;
		_target.Root = _sprite;
	}

	public static AcrylicBackdrop? TryCreate(nint hwnd)
	{
		if (!IsSupported || hwnd == 0)
		{
			return null;
		}
		try
		{
			EnsureDispatcherQueue();
			if (!TestMode)
			{
				int value = 1;
				int num = Win32.DwmSetWindowAttribute(hwnd, 17u, ref value, 4);
				if (num != 0)
				{
					Log.Write($"Acrylic: DWM refused the host backdrop (0x{num:X8}); the island stays a plain tint.");
				}
			}
			return new AcrylicBackdrop(hwnd);
		}
		catch (Exception ex)
		{
			Log.Write("Acrylic: " + ex.Message);
			return null;
		}
	}

	public void Follow(SKRect rectPx, float radiusPx, bool notch, bool visible)
	{
		float num = (notch ? (rectPx.Top - radiusPx) : rectPx.Top);
		Vector2 vector = new Vector2(MathF.Round(rectPx.Left), MathF.Round(num));
		Vector2 vector2 = new Vector2(MathF.Round(rectPx.Width), MathF.Round(rectPx.Bottom - num));
		float num2 = MathF.Round(radiusPx * 2f) / 2f;
		visible &= vector2.X >= 1f && vector2.Y >= 1f;
		Vector2 vector3 = vector2;
		float num3 = num2;
		bool flag = visible;
		(Vector2, Vector2, float, bool) last = _last;
		if (!(vector == last.Item1) || !(vector3 == last.Item2) || num3 != last.Item3 || flag != last.Item4)
		{
			_last = (Offset: vector, Size: vector2, Radius: num2, Visible: visible);
			_sprite.IsVisible = visible;
			if (visible)
			{
				_sprite.Offset = new Vector3(vector, 0f);
				_sprite.Size = vector2;
				_shape.Size = vector2;
				_shape.CornerRadius = new Vector2(num2, num2);
			}
		}
	}

	public void Dispose()
	{
		try
		{
			_target.Root = null;
			_sprite.Dispose();
			_shape.Dispose();
			_target.Dispose();
			_compositor.Dispose();
		}
		catch (Exception ex)
		{
			Log.Write("Acrylic dispose: " + ex.Message);
		}
	}

	private static void EnsureDispatcherQueue()
	{
		if ((object)DispatcherQueue.GetForCurrentThread() == null)
		{
			DispatcherQueueOptions options = default(DispatcherQueueOptions);
			options.dwSize = Marshal.SizeOf<DispatcherQueueOptions>();
			options.threadType = 2;
			options.apartmentType = 0;
			Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(options, out _dispatcherQueueController));
		}
	}

	[DllImport("CoreMessaging.dll")]
	private static extern int CreateDispatcherQueueController(DispatcherQueueOptions options, out nint controller);
}
