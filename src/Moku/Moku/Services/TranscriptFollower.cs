using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Moku.Core.Agents;

namespace Moku.Services;

internal sealed class TranscriptFollower
{
	private const int Chunk = 262144;

	private const long MaxScan = 33554432L;

	private const int HeadBytes = 65536;

	private const int NameTailBytes = 262144;

	private const int MaxTypedLineBytes = 786432;

	private AgentTranscriptReader _reader = new AgentTranscriptReader();

	private long _offset;

	private AgentSummary _head = AgentSummary.Empty;

	public string Path { get; }

	public TranscriptFollower(string path)
	{
		Path = path;
	}

	public AgentSummary Read()
	{
		using FileStream fileStream = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		long length = fileStream.Length;
		if (_offset == 0L || length < _offset || length - _offset > MaxScan)
		{
			Restart(fileStream, length);
		}
		else if (length > _offset)
		{
			Forward(fileStream, length);
		}
		AgentSummary summary = _reader.Summary;
		return summary with
		{
			Title = ((summary.Title.Length > 0) ? summary.Title : _head.Title),
			FirstPrompt = _head.FirstPrompt
		};
	}

	public static string ReadName(string path)
	{
		using FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
		long length = fileStream.Length;
		if (length == 0L)
		{
			return "";
		}
		AgentSummary agentSummary = AgentTranscript.Summarize(Lines(ReadBytes(fileStream, 0L, (int)Math.Min(HeadBytes, length)), dropLast: true));
		if (length <= HeadBytes)
		{
			return agentSummary.Name;
		}
		long num = Math.Max(HeadBytes, length - NameTailBytes);
		AgentSummary agentSummary2 = AgentTranscript.Summarize(Lines(ReadBytes(fileStream, num, (int)(length - num)), dropLast: false));
		return (agentSummary2.Title.Length > 0) ? agentSummary2.Title : agentSummary.Name;
	}

	private void Restart(FileStream stream, long length)
	{
		_reader = new AgentTranscriptReader();
		_offset = 0L;
		if (length != 0L)
		{
			_head = AgentTranscript.Summarize(Lines(ReadBytes(stream, 0L, (int)Math.Min(HeadBytes, length)), dropLast: true));
			long num = CompleteEnd(stream, length, 0L);
			if (num != 0L)
			{
				_reader.Feed(LinesBetween(stream, TurnStart(stream, num), num));
				_offset = num;
			}
		}
	}

	private void Forward(FileStream stream, long length)
	{
		long num = CompleteEnd(stream, length, _offset);
		if (num > _offset)
		{
			_reader.Feed(LinesBetween(stream, _offset, num));
			_offset = num;
		}
	}

	private static long TurnStart(FileStream stream, long end)
	{
		int rentSize = (int)Math.Min(Chunk, Math.Max(1L, end));
		byte[] array = ArrayPool<byte>.Shared.Rent(rentSize);
		try
		{
			using MemoryStream carry = new MemoryStream();
			bool tooLong = false;
			long cursor = end;
			while (cursor > 0 && end - cursor < MaxScan)
			{
				long chunkStart = Math.Max(0L, cursor - Chunk);
				int chunkLen = (int)(cursor - chunkStart);
				chunkLen = ReadInto(stream, chunkStart, array, chunkLen);
				ReadOnlySpan<byte> span = array.AsSpan(0, chunkLen);
				int firstNl = span.IndexOf((byte)10);
				if (firstNl < 0)
				{
					Prepend(carry, span, ref tooLong);
					if (chunkStart == 0L)
					{
						return 0L;
					}
					cursor = chunkStart;
					continue;
				}
				int lastNl = span.LastIndexOf((byte)10);
				Prepend(carry, span.Slice(lastNl + 1), ref tooLong);
				if (StartsTurn(carry, tooLong))
				{
					return chunkStart + lastNl + 1;
				}
				carry.SetLength(0L);
				tooLong = false;

				int lineEnd = lastNl;
				while (lineEnd > firstNl)
				{
					ReadOnlySpan<byte> prefix = span.Slice(0, lineEnd);
					int prevNl = prefix.LastIndexOf((byte)10);
					int lineStart = prevNl + 1;
					if (StartsTurn(span.Slice(lineStart, lineEnd - lineStart)))
					{
						return chunkStart + lineStart;
					}
					lineEnd = prevNl;
				}

				if (chunkStart == 0L)
				{
					return 0L;
				}
				Prepend(carry, span.Slice(0, firstNl), ref tooLong);
				cursor = chunkStart;
			}
			return FirstLineAt(stream, cursor, end);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}

	private static long FirstLineAt(FileStream stream, long from, long end)
	{
		if (from == 0L || from >= end)
		{
			return from == 0L ? 0L : end;
		}
		int rentSize = (int)Math.Min(Chunk, end - from);
		byte[] array = ArrayPool<byte>.Shared.Rent(rentSize);
		try
		{
			int step = Math.Min(rentSize, array.Length);
			for (long num = from; num < end; num += step)
			{
				int num2 = (int)Math.Min(step, end - num);
				num2 = ReadInto(stream, num, array, num2);
				if (num2 <= 0)
				{
					break;
				}
				int num3 = array.AsSpan(0, num2).IndexOf((byte)10);
				if (num3 >= 0)
				{
					return num + num3 + 1;
				}
			}
			return end;
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}

	private static void Prepend(MemoryStream line, ReadOnlySpan<byte> bytes, ref bool tooLong)
	{
		if (!tooLong && bytes.Length != 0)
		{
			if (line.Length + bytes.Length > MaxTypedLineBytes)
			{
				tooLong = true;
				line.SetLength(0L);
				return;
			}
			if (line.Length == 0L)
			{
				line.Write(bytes);
				return;
			}
			int existingLen = (int)line.Length;
			byte[] temp = ArrayPool<byte>.Shared.Rent(existingLen);
			try
			{
				Buffer.BlockCopy(line.GetBuffer(), 0, temp, 0, existingLen);
				line.SetLength(0L);
				line.Write(bytes);
				line.Write(temp, 0, existingLen);
			}
			finally
			{
				ArrayPool<byte>.Shared.Return(temp);
			}
		}
	}

	private static bool StartsTurn(MemoryStream line, bool tooLong)
	{
		if (!tooLong && line.Length > 0)
		{
			return StartsTurn(line.GetBuffer().AsSpan(0, (int)line.Length));
		}
		return false;
	}

	private static bool StartsTurn(ReadOnlySpan<byte> line)
	{
		if (line.Length == 0 || line.Length > MaxTypedLineBytes)
		{
			return false;
		}
		if (line[line.Length - 1] == (byte)13)
		{
			line = line.Slice(0, line.Length - 1);
		}
		return AgentTranscript.StartsTurn(line);
	}

	private static IEnumerable<string> LinesBetween(FileStream stream, long from, long to)
	{
		if (to <= from)
		{
			yield break;
		}
		int rentSize = (int)Math.Min(Chunk, to - from);
		byte[] buffer = ArrayPool<byte>.Shared.Rent(rentSize);
		try
		{
			using MemoryStream carry = new MemoryStream();
			long position = from;
			int maxChunk = Math.Min(Chunk, buffer.Length);
			while (position < to)
			{
				int count = (int)Math.Min(maxChunk, to - position);
				count = ReadInto(stream, position, buffer, count);
				if (count <= 0)
				{
					break;
				}
				position += count;
				int start = 0;
				while (start < count)
				{
					int nl = Array.IndexOf(buffer, (byte)10, start, count - start);
					if (nl < 0)
					{
						carry.Write(buffer, start, count - start);
						break;
					}
					string line;
					if (carry.Length > 0)
					{
						carry.Write(buffer, start, nl - start);
						line = Encoding.UTF8.GetString(carry.GetBuffer(), 0, (int)carry.Length);
						carry.SetLength(0L);
					}
					else
					{
						line = Encoding.UTF8.GetString(buffer, start, nl - start);
					}
					start = nl + 1;
					if (line.Length > 0)
					{
						yield return line;
					}
				}
			}
			if (carry.Length > 0)
			{
				yield return Encoding.UTF8.GetString(carry.GetBuffer(), 0, (int)carry.Length);
			}
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(buffer);
		}
	}

	private static long CompleteEnd(FileStream stream, long length, long floor)
	{
		if (length <= floor)
		{
			return floor;
		}
		int rentSize = (int)Math.Min(Chunk, Math.Max(1L, length - floor));
		byte[] array = ArrayPool<byte>.Shared.Rent(rentSize);
		try
		{
			int step = Math.Min(Chunk, array.Length);
			long num = length;
			while (num > floor && length - num < MaxScan)
			{
				long num2 = Math.Max(floor, num - step);
				int num3 = (int)(num - num2);
				num3 = ReadInto(stream, num2, array, num3);
				int num4 = array.AsSpan(0, num3).LastIndexOf((byte)10);
				if (num4 >= 0)
				{
					return num2 + num4 + 1;
				}
				num = num2;
			}
			return floor;
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}

	private static string[] Lines(byte[] bytes, bool dropLast)
	{
		string[] array = Encoding.UTF8.GetString(bytes).Split('\n');
		if (!dropLast || array.Length <= 1)
		{
			return array;
		}
		return array[..^1];
	}

	private static byte[] ReadBytes(FileStream stream, long from, int count)
	{
		byte[] array = new byte[count];
		int num = ReadInto(stream, from, array, count);
		if (num != count)
		{
			return array[..num];
		}
		return array;
	}

	private static int ReadInto(FileStream stream, long from, byte[] buffer, int count)
	{
		stream.Seek(from, SeekOrigin.Begin);
		int i;
		int num;
		for (i = 0; i < count; i += num)
		{
			num = stream.Read(buffer, i, count - i);
			if (num <= 0)
			{
				break;
			}
		}
		if (i < count)
		{
			Array.Clear(buffer, i, count - i);
		}
		return i;
	}
}
