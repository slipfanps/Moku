using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Threading;
using Moku.Configuration;
using Moku.Platform;
using SkiaSharp;

namespace Moku.Rendering;

internal static class LiquidMorph
{
	private sealed class Player : IDisposable
	{
		private const double OpenSeconds = 0.52;

		private const double CloseSeconds = 0.4;

		private const double HoldSeconds = 0.08;

		private const double RevealSeconds = 0.14;

		private const uint FrameTimeoutMs = 250u;

		private const int Margin = 24;

		private const float UnderInset = 12f;

		private const double MinFrameSeconds = 0.002;

		private DrawerWindow? _window;

		private GpuCompositionHost? _gpu;

		private readonly Stopwatch _clock = new Stopwatch();

		private readonly SKPaint _paint = new SKPaint
		{
			IsAntialias = true
		};

		private RECT _bounds;

		private RECT _island;

		private RECT _drawer;

		private float _radius;

		private bool _opening;

		private bool _playing;

		private Action? _arrived;

		private double _revealAt = -1.0;

		private double _lastRenderSeconds = -1.0;

		private int _generation;

		private bool _excluded;

		private bool _under;

		private int _loop;

		private bool _paced;

		private bool _warm;

		private double _setupMs;

		private double _startedAtMs;

		private double _worstGapMs;

		private int _frames;

		private bool _freshDevice;

		private const string Sksl = "uniform float4 islandBox;   // centre x, centre y, half width, half height\nuniform float islandRadius;\nuniform float4 dropBox;\nuniform float dropRadius;\nuniform float goo;          // how far apart the two still join\nuniform float4 fill;        // straight colour, alpha = opacity\nuniform float fade;\nuniform float underIsland;  // 1: the island's window covers this one, so its shape is filled too\n\nfloat box(float2 p, float4 b, float r) {\n    float2 q = abs(p - b.xy) - b.zw + r;\n    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;\n}\n\nfloat join(float a, float b, float k) {\n    if (k < 0.001) return min(a, b);\n    float h = max(k - abs(a - b), 0.0) / k;\n    return min(a, b) - h * h * k * 0.25;\n}\n\nhalf4 main(float2 p) {\n    float di = box(p, islandBox, islandRadius);\n    float dd = box(p, dropBox, dropRadius);\n    float d = join(di, dd, goo);\n    float a = clamp(0.5 - d, 0.0, 1.0);\n    // Over the island (no window to sit under): only what lies outside it is drawn here,\n    // starting just off its edge, so its outline is never traced over.\n    a *= mix(smoothstep(0.75, 2.0, di), 1.0, underIsland);\n    // a little light along the liquid's edge\n    float rim = clamp(1.0 - abs(d + 1.5) / 1.5, 0.0, 1.0) * 0.16;\n    half alpha = half(a * fill.a * fade);\n    return half4(half3(fill.rgb + rim) * alpha, alpha);\n}";

		private static readonly object EffectGate = new object();

		private static SKRuntimeEffect? _effect;

		public bool IsPlaying => _playing;

		public void Play(RECT island, RECT drawer, float radiusPx, bool opening, Action? arrived)
		{
			Action? arrived2 = _arrived;
			_arrived = null;
			arrived2?.Invoke();
			_generation++;
			_island = island;
			_drawer = drawer;
			_radius = radiusPx;
			_opening = opening;
			_arrived = arrived;
			_revealAt = -1.0;
			_bounds = Union(island, drawer, 24);
			long setupStarted = Stopwatch.GetTimestamp();
			_freshDevice = _window == null;
			Ensure();
			WarmPipeline();
			bool flag = Fill.Alpha < byte.MaxValue && !WindowGlass.Frozen;
			if (flag != _excluded)
			{
				_excluded = flag;
				CapturePrivacy.SetGlass(_window.Handle, flag);
			}
			else
			{
				CapturePrivacy.Apply(_window.Handle);
			}
			_window.SetBounds(_bounds.Left, _bounds.Top, _bounds.Right - _bounds.Left, _bounds.Bottom - _bounds.Top);
			_gpu.Resize(_bounds.Right - _bounds.Left, _bounds.Bottom - _bounds.Top);
			_clock.Restart();
			nint islandWindow = IslandWindow;
			_under = islandWindow != 0;
			Render();
			_window.Show(visible: true, activate: false);
			if (_under && !Win32.SetWindowPos(_window.Handle, islandWindow, 0, 0, 0, 0, 531u))
			{
				_under = false;
				Render();
			}
			_startedAtMs = _clock.Elapsed.TotalMilliseconds;
			// The curve starts once its first frame is on screen, so a slow first frame (a new
			// device, a cold shader) delays the morph instead of making it jump ahead.
			_clock.Restart();
			_lastRenderSeconds = 0.0;
			_setupMs = Stopwatch.GetElapsedTime(setupStarted).TotalMilliseconds;
			_worstGapMs = 0.0;
			_frames = 1;
			_showing = true;
			_playing = true;
			StartTicking();
		}

		// Builds the shader's GPU pipeline off screen, so the first visible frame does not pay for it.
		private void WarmPipeline()
		{
			if (_warm || _gpu == null)
			{
				return;
			}
			_warm = true;
			try
			{
				_gpu.WarmUp(delegate(SKCanvas canvas)
				{
					using SKShader sKShader = Shader(new SKRect(8f, 8f, 40f, 24f), 8f, new SKPoint(32f, 40f), new SKSize(12f, 10f), 6f, 12f, 1f, underIsland: false);
					if (sKShader != null)
					{
						_paint.Shader = sKShader;
						try
						{
							canvas.DrawRect(SKRect.Create(0f, 0f, 64f, 64f), _paint);
						}
						finally
						{
							_paint.Shader = null;
						}
					}
				});
			}
			catch (Exception ex)
			{
				Log.Write("Liquid morph warm-up: " + ex.Message);
			}
		}

		// Frames are paced by the swap chain (it waits for the display's next refresh before each
		// frame), not by WPF's render timer, which ticks at roughly 30 to 60 Hz whatever the display does.
		private void StartTicking()
		{
			int loop = ++_loop;
			Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
			{
				Tick(loop);
			});
		}

		private void StopTicking()
		{
			_loop++;
		}

		private void Tick(int loop)
		{
			if (loop != _loop)
			{
				return;
			}
			OnRendering(null, EventArgs.Empty);
			if (loop == _loop && _playing && _window != null)
			{
				if (!_paced)
				{
					DwmFlush();
				}
				Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
				{
					Tick(loop);
				});
			}
		}

		[DllImport("dwmapi.dll")]
		private static extern int DwmFlush();

		private void Ensure()
		{
			if (_window == null)
			{
				DrawerWindow drawerWindow = new DrawerWindow
				{
					NoActivate = true
				};
				drawerWindow.Create(0, 0, 64, 64);
				drawerWindow.SetClickThrough(value: true);
				_window = drawerWindow;
				_gpu = new GpuCompositionHost
				{
					FrameTimeoutMs = 250u,
					PaceToDisplay = true
				};
				_gpu.Initialize(drawerWindow.Handle, 64, 64);
				_paced = _gpu.FrameLatencyWaitable != 0;
				_warm = false;
			}
		}

		private void OnRendering(object? sender, EventArgs e)
		{
			if (!_playing || _window == null)
			{
				StopTicking();
				return;
			}
			double now = _clock.Elapsed.TotalSeconds;
			if (now - _lastRenderSeconds < MinFrameSeconds)
			{
				return;
			}
			_worstGapMs = Math.Max(_worstGapMs, (now - _lastRenderSeconds) * 1000.0);
			_frames++;
			_lastRenderSeconds = now;
			try
			{
				Render();
			}
			catch (Exception ex)
			{
				Log.Write("Liquid morph frame: " + ex.Message);
				Finish();
				Fail(ex);
			}
		}

		private void Render()
		{
			double totalSeconds = _clock.Elapsed.TotalSeconds;
			double num = (_opening ? 0.52 : 0.4);
			float p = (float)Math.Clamp(totalSeconds / num, 0.0, 1.0);
			float fade = 1f;
			if (p >= 1f)
			{
				if (!_opening)
				{
					Finish();
					return;
				}
				if (_revealAt < 0.0)
				{
					_revealAt = totalSeconds;
					Action? arrived = _arrived;
					_arrived = null;
					arrived?.Invoke();
				}
				fade = 1f - (float)Math.Clamp((totalSeconds - _revealAt - 0.08) / 0.14, 0.0, 1.0);
				if (fade <= 0f)
				{
					Finish();
					return;
				}
			}
			_gpu.RenderFrame(delegate(SKCanvas canvas)
			{
				Draw(canvas, p, fade);
			});
		}

		private void Finish()
		{
			if (_playing && _opening)
			{
				double seconds = _clock.Elapsed.TotalSeconds;
				Log.Write($"Liquid morph: setup {_setupMs:0} ms (new device: {_freshDevice}), first frame {_startedAtMs:0} ms, {_frames} frames in {seconds * 1000.0:0} ms (avg {seconds * 1000.0 / Math.Max(1, _frames):0.0} ms), worst gap {_worstGapMs:0} ms");
			}
			_playing = false;
			_generation++;
			StopTicking();
			Action arrived = _arrived;
			_arrived = null;
			try
			{
				arrived?.Invoke();
			}
			finally
			{
				try
				{
					_window?.Show(visible: false);
				}
				catch (Exception ex)
				{
					Log.Write("Liquid morph hide: " + ex.Message);
				}
				_showing = false;
			}
		}

		public void Cancel()
		{
			if (_playing && _opening)
			{
				_arrived = null;
				Finish();
			}
		}

		private void Draw(SKCanvas canvas, float p, float fade)
		{
			SKPoint origin = new SKPoint(_bounds.Left, _bounds.Top);
			RECT island = Island;
			SKRect sKRect = ToRect(Empty(island) ? _island : island, origin);
			SKRect sKRect2 = ToRect(_drawer, origin);
			float t;
			float t2;
			if (_opening)
			{
				t = Spring(p);
				t2 = Spring(Math.Clamp((p - 0.08f) / 0.92f, 0f, 1f));
			}
			else
			{
				t2 = Math.Clamp((t = 1f - p * p * (3f - 2f * p)) * 1.1f, 0f, 1f);
			}
			float num = MathF.Min(sKRect.Height, 44f);
			SKSize sKSize = new SKSize(MathF.Min(MathF.Min(sKRect.Width, sKRect2.Width) * 0.32f, num * 1.6f), num * 0.38f);
			SKPoint sKPoint = new SKPoint(sKRect.MidX, sKRect.Bottom - sKSize.Height * 0.6f);
			float a = MathF.Min(sKSize.Width, sKSize.Height);
			SKPoint centre = new SKPoint(Lerp(sKPoint.X, sKRect2.MidX, t), Lerp(sKPoint.Y, sKRect2.MidY, t));
			SKSize sKSize2 = new SKSize(Lerp(sKSize.Width, sKRect2.Width / 2f, t2), Lerp(sKSize.Height, sKRect2.Height / 2f, t2));
			float num2 = 1f + 0.16f * MathF.Sin((float)Math.PI * Math.Clamp(_opening ? (p * 1.3f) : (1f - p), 0f, 1f));
			sKSize2 = new SKSize(sKSize2.Width / MathF.Sqrt(num2), sKSize2.Height * num2);
			float x = Lerp(a, _radius, t2);
			x = MathF.Min(x, MathF.Min(sKSize2.Width, sKSize2.Height));
			float num3 = Math.Clamp(sKRect.Height * 1.6f, 36f, 96f);
			float num4 = (_opening ? (1f - Smooth(0.3f, 0.72f, p)) : Smooth(0.25f, 0.7f, p));
			float goo = num3 * num4;
			SKRect island2 = sKRect;
			float num5 = IslandRadius(sKRect);
			if (_under)
			{
				float num6 = MathF.Min(12f, sKRect.Height / 4f);
				island2 = SKRect.Inflate(sKRect, 0f - num6, 0f - num6);
				num5 = MathF.Max(0f, num5 - num6);
			}
			using SKShader sKShader = Shader(island2, num5, centre, sKSize2, x, goo, fade, _under);
			if (sKShader == null)
			{
				return;
			}
			_paint.Shader = sKShader;
			try
			{
				canvas.DrawRect(SKRect.Create(0f, 0f, _bounds.Right - _bounds.Left, _bounds.Bottom - _bounds.Top), _paint);
			}
			finally
			{
				_paint.Shader = null;
			}
		}

		private static float IslandRadius(SKRect island)
		{
			return MathF.Min(island.Height / 2f, MathF.Max(18f, island.Height * 0.2f));
		}

		private static SKRect ToRect(RECT r, SKPoint origin)
		{
			return new SKRect((float)r.Left - origin.X, (float)r.Top - origin.Y, (float)r.Right - origin.X, (float)r.Bottom - origin.Y);
		}

		private static RECT Union(RECT a, RECT b, int margin)
		{
			RECT result = default(RECT);
			result.Left = Math.Min(a.Left, b.Left) - margin;
			result.Top = Math.Min(a.Top, b.Top) - margin;
			result.Right = Math.Max(a.Right, b.Right) + margin;
			result.Bottom = Math.Max(a.Bottom, b.Bottom) + margin;
			return result;
		}

		private static float Spring(float p)
		{
			if (!(p >= 1f))
			{
				return 1f - MathF.Exp(-6.2f * p) * MathF.Cos(5.2f * p);
			}
			return 1f;
		}

		private static float Smooth(float a, float b, float x)
		{
			float num = Math.Clamp((x - a) / (b - a), 0f, 1f);
			return num * num * (3f - 2f * num);
		}

		private static float Lerp(float a, float b, float t)
		{
			return a + (b - a) * t;
		}

		[ThreadStatic]
		private static float[]? _uIsland;

		[ThreadStatic]
		private static float[]? _uDrop;

		[ThreadStatic]
		private static float[]? _uFill;

		private static SKShader? Shader(SKRect island, float islandRadius, SKPoint centre, SKSize half, float radius, float goo, float fade, bool underIsland)
		{
			SKRuntimeEffect effect;
			lock (EffectGate)
			{
				if (_effect == null)
				{
					_effect = SKRuntimeEffect.CreateShader("uniform float4 islandBox;   // centre x, centre y, half width, half height\nuniform float islandRadius;\nuniform float4 dropBox;\nuniform float dropRadius;\nuniform float goo;          // how far apart the two still join\nuniform float4 fill;        // straight colour, alpha = opacity\nuniform float fade;\nuniform float underIsland;  // 1: the island's window covers this one, so its shape is filled too\n\nfloat box(float2 p, float4 b, float r) {\n    float2 q = abs(p - b.xy) - b.zw + r;\n    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;\n}\n\nfloat join(float a, float b, float k) {\n    if (k < 0.001) return min(a, b);\n    float h = max(k - abs(a - b), 0.0) / k;\n    return min(a, b) - h * h * k * 0.25;\n}\n\nhalf4 main(float2 p) {\n    float di = box(p, islandBox, islandRadius);\n    float dd = box(p, dropBox, dropRadius);\n    float d = join(di, dd, goo);\n    float a = clamp(0.5 - d, 0.0, 1.0);\n    // Over the island (no window to sit under): only what lies outside it is drawn here,\n    // starting just off its edge, so its outline is never traced over.\n    a *= mix(smoothstep(0.75, 2.0, di), 1.0, underIsland);\n    // a little light along the liquid's edge\n    float rim = clamp(1.0 - abs(d + 1.5) / 1.5, 0.0, 1.0) * 0.16;\n    half alpha = half(a * fill.a * fade);\n    return half4(half3(fill.rgb + rim) * alpha, alpha);\n}", out var errors) ?? throw new InvalidOperationException("Liquid morph shader: " + errors);
				}
				effect = _effect;
			}
			SKColor fill = Fill;
			SKRuntimeShaderBuilder sKRuntimeShaderBuilder = new SKRuntimeShaderBuilder(effect);
			using SKRuntimeEffectUniforms uniforms = sKRuntimeShaderBuilder.Uniforms;
			float[] uIsland = _uIsland ?? (_uIsland = new float[4]);
			uIsland[0] = island.MidX;
			uIsland[1] = island.MidY;
			uIsland[2] = island.Width / 2f;
			uIsland[3] = island.Height / 2f;
			uniforms["islandBox"] = uIsland;
			uniforms["islandRadius"] = islandRadius;
			float[] uDrop = _uDrop ?? (_uDrop = new float[4]);
			uDrop[0] = centre.X;
			uDrop[1] = centre.Y;
			uDrop[2] = half.Width;
			uDrop[3] = half.Height;
			uniforms["dropBox"] = uDrop;
			uniforms["dropRadius"] = radius;
			uniforms["goo"] = goo;
			float[] uFill = _uFill ?? (_uFill = new float[4]);
			uFill[0] = (float)(int)fill.Red / 255f;
			uFill[1] = (float)(int)fill.Green / 255f;
			uFill[2] = (float)(int)fill.Blue / 255f;
			uFill[3] = (float)(int)fill.Alpha / 255f;
			uniforms["fill"] = uFill;
			uniforms["fade"] = fade;
			uniforms["underIsland"] = (underIsland ? 1f : 0f);
			return sKRuntimeShaderBuilder.Build();
		}

		public static void DisposeEffect()
		{
			lock (EffectGate)
			{
				_effect?.Dispose();
				_effect = null;
			}
		}

		public void Dispose()
		{
			_playing = false;
			_generation++;
			StopTicking();
			_arrived = null;
			_showing = false;
			_gpu?.Dispose();
			_gpu = null;
			_window?.Dispose();
			_window = null;
			_paint.Dispose();
		}
	}

	public static volatile bool Enabled = true;

	public static volatile bool Suppressed;

	private static volatile bool _showing;

	private static readonly TimeSpan KeepFor = TimeSpan.FromSeconds(20L);

	private static DispatcherTimer? _release;

	private static SKColor _fill = new SKColor(11, 11, 12);

	private static readonly object IslandGate = new object();

	private static RECT _island;

	private static nint _islandWindow;

	private static Player? _player;

	public static bool Showing => _showing;

	public static SKColor Fill
	{
		get
		{
			lock (IslandGate)
			{
				return _fill;
			}
		}
		set
		{
			lock (IslandGate)
			{
				_fill = value;
			}
		}
	}

	public static RECT Island
	{
		get
		{
			lock (IslandGate)
			{
				return _island;
			}
		}
		set
		{
			lock (IslandGate)
			{
				_island = value;
			}
		}
	}

	public static nint IslandWindow
	{
		get
		{
			lock (IslandGate)
			{
				return _islandWindow;
			}
		}
		set
		{
			lock (IslandGate)
			{
				_islandWindow = value;
			}
		}
	}

	public static void Open(RECT to, float radiusPx, Action arrived)
	{
		UiThread.Post(delegate
		{
			RECT island = Island;
			if (!Enabled || Suppressed || Empty(island) || Empty(to))
			{
				arrived();
			}
			else
			{
				try
				{
					(_player ?? (_player = new Player())).Play(island, to, radiusPx, opening: true, arrived);
				}
				catch (Exception ex)
				{
					Fail(ex);
					arrived();
				}
				KeepAWhile();
			}
		});
	}

	public static void Cancel()
	{
		UiThread.Post(delegate
		{
			_player?.Cancel();
		});
	}

	public static void Close(RECT from, float radiusPx)
	{
		UiThread.Post(delegate
		{
			RECT island = Island;
			if (Enabled && !Suppressed && !Empty(island) && !Empty(from))
			{
				try
				{
					(_player ?? (_player = new Player())).Play(island, from, radiusPx, opening: false, null);
				}
				catch (Exception ex)
				{
					Fail(ex);
				}
				KeepAWhile();
			}
		});
	}

	private static void KeepAWhile()
	{
		if (_release == null)
		{
			_release = new DispatcherTimer
			{
				Interval = KeepFor
			};
			_release.Tick += delegate
			{
				_release.Stop();
				Player player = _player;
				if (player != null && !player.IsPlaying)
				{
					_player.Dispose();
					_player = null;
				}
			};
		}
		_release.Stop();
		_release.Start();
	}

	private static bool Empty(RECT r)
	{
		if (r.Right - r.Left >= 4)
		{
			return r.Bottom - r.Top < 4;
		}
		return true;
	}

	private static void Fail(Exception ex)
	{
		Log.Write("Liquid morph: " + ex.Message);
		_player?.Dispose();
		_player = null;
		_showing = false;
	}

	public static void Shutdown()
	{
		if (UiThread.InvokeIfRunning(delegate
		{
			_release?.Stop();
			_release = null;
			_player?.Dispose();
			_player = null;
			_showing = false;
			Player.DisposeEffect();
		}))
		{
			return;
		}
		_release = null;
		_player = null;
		_showing = false;
		Player.DisposeEffect();
	}
}
