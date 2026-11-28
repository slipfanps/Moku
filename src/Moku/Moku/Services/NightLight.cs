using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security;
using System.Threading;
using Microsoft.Win32;
using Moku.Core.Widgets;
using Moku.Platform;

namespace Moku.Services;

internal static class NightLight
{
	private static class Direct
	{
		private const string StoreKey = "Software\\Microsoft\\Windows\\CurrentVersion\\CloudStore\\Store\\DefaultAccount\\Current";

		private const long RescanMs = 30000L;

		private const long SwitchSettleMs = 3000L;

		private static readonly SystemSettingSwitch Switch;

		private static string[] _recordPaths;

		private static long _rescanAt;

		private static long? _seenWrittenAt;

		private static (bool On, long? Before, long Until)? _switched;

		private static bool _errorLogged;

		public static bool IsAvailable => Switch.Read().HasValue;

		static Direct()
		{
			Switch = new SystemSettingSwitch("SystemSettings_Display_BlueLight_ManualToggleQuickAction");
			_recordPaths = Array.Empty<string>();
			_directUsed = true;
		}

		public static bool IsOn()
		{
			NightLightRecord? nightLightRecord = Recorded();
			(bool, long?, long)? switched = _switched;
			if (switched.HasValue)
			{
				(bool, long?, long) valueOrDefault = switched.GetValueOrDefault();
				if (nightLightRecord?.WrittenAt == valueOrDefault.Item2 && Environment.TickCount64 < valueOrDefault.Item3)
				{
					return valueOrDefault.Item1;
				}
			}
			_switched = null;
			return nightLightRecord?.On ?? Switch.Read() ?? false;
		}

		public static bool? Toggle()
		{
			bool? flag = Switch.Read();
			if (flag.HasValue)
			{
				bool valueOrDefault = flag == true;
				bool flag2 = IsOn();
				bool flag3 = !flag2;
				Interlocked.Exchange(ref _switchedAt, Environment.TickCount64);
				if (valueOrDefault == flag3 && !Switch.Write(flag2))
				{
					return null;
				}
				if (!Switch.Write(flag3))
				{
					return null;
				}
				_switched = (flag3, _seenWrittenAt, Environment.TickCount64 + 3000);
				return flag3;
			}
			return null;
		}

		private static NightLightRecord? Recorded()
		{
			NightLightRecord? result = NightLightState.Newest(ReadRecords());
			if (result.HasValue)
			{
				_seenWrittenAt = result.Value.WrittenAt;
			}
			return result;
		}

		private static List<byte[]?> ReadRecords()
		{
			List<byte[]> list = new List<byte[]>();
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\CloudStore\\Store\\DefaultAccount\\Current");
				if (registryKey == null)
				{
					return list;
				}
				long tickCount = Environment.TickCount64;
				if (tickCount >= _rescanAt)
				{
					_recordPaths = NightLightState.RecordPaths(registryKey.GetSubKeyNames());
					_rescanAt = tickCount + 30000;
				}
				string[] recordPaths = _recordPaths;
				foreach (string name in recordPaths)
				{
					using RegistryKey registryKey2 = registryKey.OpenSubKey(name);
					list.Add(registryKey2?.GetValue("Data") as byte[]);
				}
			}
			catch (Exception ex) when (((ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException) ? 1 : 0) != 0)
			{
				if (!_errorLogged)
				{
					Log.Write("Night light: " + ex.Message);
				}
				_errorLogged = true;
			}
			return list;
		}
	}

	private static class Helper
	{
		private const long ReadEveryMs = 900L;

		private const long IdleMs = 30000L;

		private const long RetryStartMs = 60000L;

		private const long RestartAfterDeathMs = 5000L;

		private static readonly object Gate = new object();

		private const int ConnectTimeoutMs = 10000;

		private static NamedPipeServerStream? _pipe;

		private static StreamWriter? _input;

		private static bool _connected;

		private static bool _pendingToggle;

		private static long _lastUsed;

		private static long _lastRead;

		private static long _nextStartAt;

		private static volatile bool _available = true;

		private static volatile bool _failed;

		private static volatile bool _on;

		private static Timer? _idle;

		private static bool _startFailureLogged;

		public static bool Failed => _failed;

		public static bool IsAvailable
		{
			get
			{
				Ask("read", throttle: true);
				return _available;
			}
		}

		public static bool IsOn()
		{
			Ask("read", throttle: true);
			return _on;
		}

		public static bool? Toggle()
		{
			if (!_available || !Ask("toggle", throttle: false))
			{
				return null;
			}
			_on = !_on;
			return _on;
		}

		private static bool Ask(string command, bool throttle)
		{
			lock (Gate)
			{
				long num = (_lastUsed = Environment.TickCount64);
				if (throttle && _pipe != null && num - _lastRead < 900)
				{
					return true;
				}
				if (_pipe == null && !Start(num))
				{
					return false;
				}
				if (!_connected)
				{
					if (command == "toggle")
					{
						_pendingToggle = true;
					}
					return true;
				}
				try
				{
					_input.WriteLine(command);
					_lastRead = num;
					return true;
				}
				catch (IOException)
				{
					Stop();
					return false;
				}
			}
		}

		private static bool Start(long now)
		{
			if (now < _nextStartAt)
			{
				return false;
			}
			try
			{
				NamedPipeServerStream pipe = new NamedPipeServerStream(PipeName(Environment.ProcessId), PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
				try
				{
					BreakawayProcess.Start($"{"--nightlight-helper"} {Environment.ProcessId}");
				}
				catch
				{
					pipe.Dispose();
					throw;
				}
				_pipe = pipe;
				_input = null;
				_connected = false;
				Thread thread = new Thread((ThreadStart)delegate
				{
					Listen(pipe);
				});
				thread.IsBackground = true;
				thread.Name = "Moku night light";
				thread.Start();
				if (_idle == null)
				{
					_idle = new Timer(delegate
					{
						StopWhenIdle();
					}, null, 30000L, 30000L);
				}
				return true;
			}
			catch (Exception ex) when (((ex is Win32Exception || ex is IOException || ex is InvalidOperationException) ? 1 : 0) != 0)
			{
				_nextStartAt = now + 60000;
				_failed = true;
				if (!_startFailureLogged)
				{
					Log.Write("Night light: the helper did not start, switching in-process: " + ex.Message);
				}
				_startFailureLogged = true;
				return false;
			}
		}

		private static void Listen(NamedPipeServerStream pipe)
		{
			try
			{
				using (CancellationTokenSource cancellationTokenSource = new CancellationTokenSource(10000))
				{
					pipe.WaitForConnectionAsync(cancellationTokenSource.Token).GetAwaiter().GetResult();
				}
				lock (Gate)
				{
					if (_pipe != pipe)
					{
						return;
					}
					_input = new StreamWriter(pipe, null, -1, leaveOpen: true)
					{
						AutoFlush = true
					};
					_connected = true;
					_input?.WriteLine(_pendingToggle ? "toggle" : "read");
					_pendingToggle = false;
				}
				using StreamReader streamReader = new StreamReader(pipe, null, detectEncodingFromByteOrderMarks: true, -1, leaveOpen: true);
				string line;
				while ((line = streamReader.ReadLine()) != null)
				{
					(bool, bool)? tuple = NightLightProtocol.ParseState(line);
					if (tuple.HasValue)
					{
						(_available, _on) = tuple.GetValueOrDefault();
					}
				}
			}
			catch (Exception ex) when (((ex is IOException || ex is OperationCanceledException || ex is ObjectDisposedException) ? 1 : 0) != 0)
			{
				if (ex is OperationCanceledException)
				{
					lock (Gate)
					{
						_nextStartAt = Environment.TickCount64 + 60000;
					}
					_failed = true;
					if (!_startFailureLogged)
					{
						Log.Write("Night light: the helper did not connect, switching in-process");
					}
					_startFailureLogged = true;
				}
			}
			lock (Gate)
			{
				if (_pipe == pipe)
				{
					_nextStartAt = Math.Max(_nextStartAt, Environment.TickCount64 + 5000);
					Stop();
				}
			}
		}

		private static void StopWhenIdle()
		{
			lock (Gate)
			{
				if (_pipe != null && Environment.TickCount64 - _lastUsed >= 30000)
				{
					Stop();
				}
			}
		}

		private static void Stop()
		{
			try
			{
				if (_connected)
				{
					_input?.WriteLine("quit");
				}
			}
			catch (Exception ex) when (((ex is IOException || ex is ObjectDisposedException) ? 1 : 0) != 0)
			{
			}
			try
			{
				_pipe?.Dispose();
			}
			catch (IOException)
			{
			}
			_pipe = null;
			_input = null;
			_connected = false;
			_pendingToggle = false;
		}
	}

	public const string HelperSwitch = "--nightlight-helper";

	private const long ExitSettleMs = 5000L;

	private static volatile bool _directUsed;

	private static long _switchedAt;

	private const long HandlerLoadMs = 4000L;

	private const string CloudStoreKey = "Software\\Microsoft\\Windows\\CurrentVersion\\CloudStore\\Store\\DefaultAccount\\Current";

	private static readonly object CloudGate = new object();

	private static string[] _cloudRecordPaths = Array.Empty<string>();

	private static long _cloudRescanAt;

	private static long _cloudLastReadAt;

	private static NightLightRecord? _cloudCached;

	private static volatile bool _helperStarted;

	private static bool UseHelper => !Helper.Failed;

	private static NightLightRecord? ReadCloudStoreThrottled()
	{
		long now = Environment.TickCount64;
		lock (CloudGate)
		{
			if (now - _cloudLastReadAt < 900 && _cloudLastReadAt != 0L)
			{
				return _cloudCached;
			}
			_cloudLastReadAt = now;
			try
			{
				using RegistryKey? registryKey = Registry.CurrentUser.OpenSubKey(CloudStoreKey);
				if (registryKey == null)
				{
					_cloudCached = null;
					return null;
				}
				if (now >= _cloudRescanAt)
				{
					_cloudRecordPaths = NightLightState.RecordPaths(registryKey.GetSubKeyNames());
					_cloudRescanAt = now + 30000;
				}
				if (_cloudRecordPaths.Length == 0)
				{
					_cloudCached = null;
					return null;
				}
				List<byte[]?> list = new List<byte[]?>(_cloudRecordPaths.Length);
				foreach (string name in _cloudRecordPaths)
				{
					using RegistryKey? sub = registryKey.OpenSubKey(name);
					list.Add(sub?.GetValue("Data") as byte[]);
				}
				_cloudCached = NightLightState.Newest(list);
				return _cloudCached;
			}
			catch (Exception ex) when (ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException)
			{
				return _cloudCached;
			}
		}
	}

	public static bool IsAvailable
	{
		get
		{
			if (!_helperStarted && UseHelper && ReadCloudStoreThrottled().HasValue)
			{
				return true;
			}
			if (!UseHelper)
			{
				return Direct.IsAvailable;
			}
			_helperStarted = true;
			return Helper.IsAvailable;
		}
	}

	public static bool IsOn()
	{
		if (!_helperStarted && UseHelper)
		{
			NightLightRecord? rec = ReadCloudStoreThrottled();
			if (rec.HasValue)
			{
				return rec.Value.On;
			}
		}
		if (!UseHelper)
		{
			return Direct.IsOn();
		}
		_helperStarted = true;
		return Helper.IsOn();
	}

	public static bool? Toggle()
	{
		lock (CloudGate)
		{
			_cloudLastReadAt = 0L;
		}
		if (!UseHelper)
		{
			return Direct.Toggle();
		}
		_helperStarted = true;
		return Helper.Toggle();
	}

	public static void EndProcessIfLoaded(int exitCode)
	{
		if (_directUsed)
		{
			long num = Interlocked.Read(in _switchedAt) + 5000 - Environment.TickCount64;
			if (num > 0)
			{
				Thread.Sleep((int)num);
			}
			Log.Flush();
			Win32.TerminateProcess(Win32.GetCurrentProcess(), (uint)exitCode);
		}
	}

	public static int RunHelper(string[] args)
	{
		if (args.Length < 2 || !int.TryParse(args[1], out var result))
		{
			return 1;
		}
		WatchParent(result);
		using NamedPipeClientStream namedPipeClientStream = new NamedPipeClientStream(".", PipeName(result), PipeDirection.InOut);
		try
		{
			namedPipeClientStream.Connect(5000);
		}
		catch (TimeoutException)
		{
			return 1;
		}
		try
		{
			using StreamReader streamReader = new StreamReader(namedPipeClientStream, null, detectEncodingFromByteOrderMarks: true, -1, leaveOpen: true);
			using StreamWriter streamWriter = new StreamWriter(namedPipeClientStream, null, -1, leaveOpen: true)
			{
				AutoFlush = true
			};
			long tickCount = Environment.TickCount64;
			string text;
			while ((text = streamReader.ReadLine()) != null)
			{
				string text2 = text.Trim();
				if (text2 == "quit")
				{
					break;
				}
				if (!(text2 != "toggle") || !(text2 != "read"))
				{
					bool flag = WaitForHandler(tickCount);
					if (flag && text2 == "toggle")
					{
						Direct.Toggle();
					}
					streamWriter.WriteLine(NightLightProtocol.State(flag, flag && Direct.IsOn()));
				}
			}
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is ObjectDisposedException) ? 1 : 0) != 0)
		{
		}
		EndProcessIfLoaded(0);
		return 0;
	}

	private static bool WaitForHandler(long started)
	{
		bool isAvailable = Direct.IsAvailable;
		while (!isAvailable && Environment.TickCount64 - started < 4000)
		{
			Thread.Sleep(100);
			isAvailable = Direct.IsAvailable;
		}
		return isAvailable;
	}

	private static string PipeName(int islandId)
	{
		return $"Moku.NightLight.{islandId}";
	}

	private static void WatchParent(int parentId)
	{
		try
		{
			Process parent = Process.GetProcessById(parentId);
			Thread thread = new Thread((ThreadStart)delegate
			{
				parent.WaitForExit();
				EndProcessIfLoaded(0);
				Environment.Exit(0);
			});
			thread.IsBackground = true;
			thread.Name = "Moku night light parent";
			thread.Start();
		}
		catch (ArgumentException)
		{
			Environment.Exit(0);
		}
	}
}
