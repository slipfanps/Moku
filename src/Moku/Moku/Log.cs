using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using Moku.Configuration;

namespace Moku;

internal static class Log
{
	private static readonly object Gate;

	private static readonly string Path;

	private const long MaxBytes = 2097152L;

	private const int SizeCheckEvery = 50;

	private const int QueueCapacity = 2048;

	private static readonly Channel<string> Lines;

	private static int _draining;

	private static int _dropped;

	private static StreamWriter? _writer;

	private static int _writesSinceCheck;

	static Log()
	{
		Gate = new object();
		Path = AppPaths.LogFile;
		Lines = Channel.CreateBounded<string>(new BoundedChannelOptions(2048)
		{
			FullMode = BoundedChannelFullMode.DropWrite,
			SingleReader = true
		});
		_writesSinceCheck = 50;
		AppDomain.CurrentDomain.ProcessExit += delegate
		{
			Flush();
		};
	}

	public static void Write(string message)
	{
		string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + message;
		if (message.StartsWith("Fatal", StringComparison.Ordinal))
		{
			WriteNow(text);
		}
		else if (!Lines.Writer.TryWrite(text))
		{
			Interlocked.Increment(ref _dropped);
		}
		else if (Interlocked.CompareExchange(ref _draining, 1, 0) == 0)
		{
			ThreadPool.UnsafeQueueUserWorkItem(delegate
			{
				Drain();
			}, null);
		}
	}

	private static void WriteNow(string line)
	{
		try
		{
			lock (Gate)
			{
				WriteQueued();
				Writer()?.WriteLine(line);
				_writer?.Flush();
				if (_writer?.BaseStream is FileStream fileStream)
				{
					fileStream.Flush(flushToDisk: true);
				}
			}
		}
		catch
		{
		}
	}

	public static void Flush()
	{
		try
		{
			lock (Gate)
			{
				WriteQueued();
				if (_writer?.BaseStream is FileStream fileStream)
				{
					fileStream.Flush(flushToDisk: true);
				}
			}
		}
		catch
		{
		}
	}

	private static void Drain()
	{
		string item;
		do
		{
			try
			{
				lock (Gate)
				{
					WriteQueued();
				}
			}
			catch
			{
			}
			Volatile.Write(ref _draining, 0);
		}
		while (Lines.Reader.TryPeek(out item) && Interlocked.CompareExchange(ref _draining, 1, 0) == 0);
	}

	private static void WriteQueued()
	{
		bool flag = false;
		string item;
		while (Lines.Reader.TryRead(out item))
		{
			StreamWriter streamWriter = Writer();
			if (streamWriter != null)
			{
				int num = Interlocked.Exchange(ref _dropped, 0);
				if (num > 0)
				{
					streamWriter.WriteLine($"({num} log lines dropped: too many at once)");
				}
				streamWriter.WriteLine(item);
				flag = true;
				if (++_writesSinceCheck >= 50)
				{
					_writesSinceCheck = 0;
					RotateIfFull();
				}
			}
		}
		if (flag)
		{
			_writer?.Flush();
		}
	}

	private static StreamWriter? Writer()
	{
		if (_writer != null)
		{
			return _writer;
		}
		try
		{
			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
			_writer = new StreamWriter(new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
			{
				AutoFlush = false
			};
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			_writer = null;
		}
		return _writer;
	}

	private static void RotateIfFull()
	{
		if (_writer == null)
		{
			return;
		}
		_writer.Flush();
		if (_writer.BaseStream.Length <= 2097152)
		{
			return;
		}
		_writer.Dispose();
		_writer = null;
		try
		{
			File.Move(Path, Path + ".old", overwrite: true);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			try
			{
				using (FileStream fileStream = new FileStream(Path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
				{
					fileStream.SetLength(0L);
				}
				Writer()?.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture) + " Log was full and could not be renamed (" + ex.Message + "): started again.");
			}
			catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
			{
			}
		}
	}
}
