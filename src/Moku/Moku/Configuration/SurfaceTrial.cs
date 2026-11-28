using System;
using System.IO;
using System.Text.Json;
using Moku.Core.Diagnostics;
using Moku.Scene;

namespace Moku.Configuration;

internal static class SurfaceTrial
{
	private static readonly object Gate = new object();

	private static SurfaceSafetyState _state = new SurfaceSafetyState();

	private static volatile bool _trialOpen;

	private static long _nextStampTick;

	private static string FilePath => Path.Combine(AppPaths.DataDirectory, "surface-safety.json");

	public static Settings Recover(Settings settings)
	{
		lock (Gate)
		{
			_state = Read();
			SurfaceSafety.StartResult startResult = SurfaceSafety.Start(_state, settings.Surface, DateTimeOffset.Now);
			_state = startResult.State;
			_trialOpen = false;
			_nextStampTick = 0L;
			Write(_state);
			if (!startResult.Reverted)
			{
				return settings;
			}
			Log.Write($"Surface: the app died on '{settings.Surface}'; back to '{startResult.Surface}'.");
			string text = Theme.MatchingAccent(settings.Surface);
			bool flag = text != null && text == settings.Accent;
			Settings settings2 = settings with
			{
				Surface = startResult.Surface,
				Accent = (flag ? "white" : settings.Accent)
			};
			settings2.Save();
			return settings2;
		}
	}

	public static void Begin(string surface)
	{
		lock (Gate)
		{
			_state = SurfaceSafety.BeginTrial(_state, surface, DateTimeOffset.Now);
			_trialOpen = _state.TrialSurface.Length > 0;
			Write(_state);
		}
	}

	public static void Tick()
	{
		long tickCount = Environment.TickCount64;
		if (tickCount < System.Threading.Interlocked.Read(ref _nextStampTick) && (!_trialOpen || tickCount < System.Threading.Interlocked.Read(ref _nextTrialTick)))
		{
			return;
		}
		SurfaceSafetyState? toWrite = null;
		lock (Gate)
		{
			DateTimeOffset now = DateTimeOffset.Now;
			SurfaceSafetyState state = (_trialOpen ? SurfaceSafety.Tick(_state, now) : _state);
			state = SurfaceSafety.Alive(state, now);
			System.Threading.Interlocked.Exchange(ref _nextStampTick, tickCount + (long)SurfaceSafety.StampEvery.TotalMilliseconds);
			System.Threading.Interlocked.Exchange(ref _nextTrialTick, tickCount + 500);
			if ((object)state != _state)
			{
				_state = state;
				_trialOpen = _state.TrialSurface.Length > 0;
				toWrite = state;
			}
		}
		if ((object)toWrite != null)
		{
			SurfaceSafetyState snapshot = toWrite;
			System.Threading.ThreadPool.QueueUserWorkItem(static s =>
			{
				lock (Gate)
				{
					if (object.ReferenceEquals(_state, s))
					{
						Write((SurfaceSafetyState)s!);
					}
				}
			}, snapshot);
		}
	}

	private static long _nextTrialTick;

	public static void CleanExit()
	{
		lock (Gate)
		{
			_state = SurfaceSafety.CleanExit(_state);
			_trialOpen = false;
			_nextStampTick = long.MaxValue;
			Write(_state);
		}
	}

	public static string? TakeRevertNotice()
	{
		lock (Gate)
		{
			if (_state.RevertedFrom.Length == 0)
			{
				return null;
			}
			string revertedFrom = _state.RevertedFrom;
			_state = SurfaceSafety.NoticeShown(_state);
			Write(_state);
			return revertedFrom;
		}
	}

	private static SurfaceSafetyState Read()
	{
		try
		{
			if (File.Exists(FilePath))
			{
				return JsonSerializer.Deserialize(File.ReadAllText(FilePath), SurfaceSafetyJsonContext.Default.SurfaceSafetyState) ?? new SurfaceSafetyState();
			}
		}
		catch (Exception ex)
		{
			Log.Write("Surface safety file unreadable, starting clean: " + ex.Message);
		}
		return new SurfaceSafetyState();
	}

	private static void Write(SurfaceSafetyState state)
	{
		try
		{
			Directory.CreateDirectory(AppPaths.DataDirectory);
			string text = FilePath + ".tmp";
			File.WriteAllText(text, JsonSerializer.Serialize(state, SurfaceSafetyJsonContext.Default.SurfaceSafetyState));
			File.Move(text, FilePath, overwrite: true);
		}
		catch (Exception ex)
		{
			Log.Write("Surface safety file not saved: " + ex.Message);
		}
	}
}
