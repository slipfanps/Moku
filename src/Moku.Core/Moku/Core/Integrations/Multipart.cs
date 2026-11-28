using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Moku.Core.Integrations;

public static class Multipart
{
	private sealed class Buffer(Stream source)
	{
		private byte[] _bytes = new byte[131072];

		private int _start;

		private int _end;

		public int Available => _end - _start;

		public bool Fill()
		{
			if (_start > 0)
			{
				System.Buffer.BlockCopy(_bytes, _start, _bytes, 0, Available);
				_end -= _start;
				_start = 0;
			}
			if (_end == _bytes.Length)
			{
				Array.Resize(ref _bytes, _bytes.Length * 2);
			}
			int num = source.Read(_bytes, _end, Math.Min(65536, _bytes.Length - _end));
			if (num <= 0)
			{
				return false;
			}
			_end += num;
			return true;
		}

		public int? Find(byte[] pattern, int limit, bool fill = true)
		{
			do
			{
				int num = ((ReadOnlySpan<byte>)_bytes.AsSpan(_start, Available)).IndexOf((ReadOnlySpan<byte>)pattern);
				if (num >= 0)
				{
					return num;
				}
			}
			while (Available <= limit && fill && Fill());
			return null;
		}

		public ReadOnlySpan<byte> Peek(int count)
		{
			while (Available < count)
			{
				if (!Fill())
				{
					return default(ReadOnlySpan<byte>);
				}
			}
			return _bytes.AsSpan(_start, count);
		}

		public ReadOnlySpan<byte> Take(int count)
		{
			Span<byte> span = _bytes.AsSpan(_start, count);
			_start += count;
			return span;
		}

		public void Skip(int count)
		{
			_start += count;
		}
	}

	private const int ReadChunk = 65536;

	private const int MaxPartHeadBytes = 16384;

	public static IReadOnlyList<string> SaveFiles(Stream body, string boundary, Func<string, Stream?> open, long maxBytes)
	{
		long written = 0L;
		Buffer buffer = new Buffer(body);
		byte[] bytes = Encoding.ASCII.GetBytes("\r\n--" + boundary);
		List<string> list = new List<string>();
		byte[] bytes2 = Encoding.ASCII.GetBytes("--" + boundary);
		int num = buffer.Find(bytes2, 16384) ?? throw new InvalidDataException("no opening boundary");
		buffer.Skip(num + bytes2.Length);
		while (true)
		{
			ReadOnlySpan<byte> readOnlySpan = buffer.Peek(2);
			if (readOnlySpan.Length < 2)
			{
				throw new InvalidDataException("truncated after boundary");
			}
			if (readOnlySpan[0] == 45 && readOnlySpan[1] == 45)
			{
				return list;
			}
			if (readOnlySpan[0] != 13 || readOnlySpan[1] != 10)
			{
				throw new InvalidDataException("bad boundary tail");
			}
			buffer.Skip(2);
			int? num2 = buffer.Find(MiniHttp.HeadTerminator, 16384);
			if (!num2.HasValue)
			{
				break;
			}
			int valueOrDefault = num2.GetValueOrDefault();
			string @string = Encoding.UTF8.GetString(buffer.Take(valueOrDefault));
			buffer.Skip(MiniHttp.HeadTerminator.Length);
			string text = FileNameOf(@string);
			Stream stream;
			try
			{
				stream = ((text == null) ? null : open(text));
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException) ? 1 : 0) != 0)
			{
				throw new InvalidDataException("cannot save " + text, ex);
			}
			using (stream)
			{
				int? num3;
				while (true)
				{
					num3 = buffer.Find(bytes, int.MaxValue, fill: false);
					if (num3.HasValue)
					{
						break;
					}
					int num4 = buffer.Available - (bytes.Length - 1);
					if (num4 > 0)
					{
						Write(stream, buffer.Take(num4), ref written, maxBytes);
					}
					if (!buffer.Fill())
					{
						throw new InvalidDataException("body ended inside a part");
					}
				}
				int valueOrDefault2 = num3.GetValueOrDefault();
				Write(stream, buffer.Take(valueOrDefault2), ref written, maxBytes);
				buffer.Skip(bytes.Length);
				if (stream != null)
				{
					list.Add(text);
				}
			}
		}
		throw new InvalidDataException("part head too long");
	}

	private static void Write(Stream? target, ReadOnlySpan<byte> bytes, ref long written, long max)
	{
		if (target != null)
		{
			written += bytes.Length;
			if (written > max)
			{
				throw new InvalidDataException("file too large");
			}
			target.Write(bytes);
		}
	}

	public static string? FileNameOf(string partHead)
	{
		int num = partHead.IndexOf("filename=", StringComparison.OrdinalIgnoreCase);
		if (num < 0)
		{
			return null;
		}
		string text = partHead.Substring(num + 9);
		string raw;
		if (text.StartsWith('"'))
		{
			int num2 = text.IndexOf('"', 1);
			raw = ((num2 < 0) ? text.Substring(1) : text.Substring(1, num2 - 1));
		}
		else
		{
			int num3 = text.IndexOfAny(new char[3] { ';', '\r', '\n' });
			raw = ((num3 < 0) ? text : text.Substring(0, num3));
		}
		string text2 = SafeFileName(raw);
		if (text2.Length != 0)
		{
			return text2;
		}
		return null;
	}

	public static string SafeFileName(string raw)
	{
		string text = raw.Replace('\\', '/');
		text = text.Substring(text.LastIndexOf('/') + 1).Trim();
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		string text2 = text;
		foreach (char c in text2)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			bool flag = c < ' ';
			if (!flag)
			{
				bool flag2;
				switch (c)
				{
				case '"':
				case '*':
				case ':':
				case '<':
				case '>':
				case '?':
				case '|':
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = flag2;
			}
			stringBuilder2.Append(flag ? '_' : c);
		}
		string text3 = stringBuilder.ToString().Trim('.', ' ');
		if (text3.Length > 120)
		{
			string text4 = text3;
			text3 = text4.Substring(text4.Length - 120);
		}
		if (!IsReservedDeviceName(text3))
		{
			return text3;
		}
		return "";
	}

	private static bool IsReservedDeviceName(string name)
	{
		string text = name.Split('.')[0].ToUpperInvariant();
		bool flag;
		switch (text)
		{
		case "CON":
		case "PRN":
		case "AUX":
		case "NUL":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return true;
		}
		if (text.Length == 4 && (text.StartsWith("COM", StringComparison.Ordinal) || text.StartsWith("LPT", StringComparison.Ordinal)))
		{
			return char.IsAsciiDigit(text[3]);
		}
		return false;
	}
}
