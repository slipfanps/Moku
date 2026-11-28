using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MokuSetup.Core;

/// <summary>
/// The published app, as a zip written by installer/build.ps1. It sits either at the end of MokuSetup.exe or in
/// Moku.payload next to it. Both end with the same 48-byte trailer: SHA-256 of the zip (32 bytes), the zip's
/// length (int64, little endian), and the magic "MOKUPAY1". The zip holds app/** (the files to install),
/// payload.json (version, sizes) and items.tsv (what Moku.exe --install-models --list printed at build time).
/// </summary>
internal sealed class Payload : IDisposable
{
	public const string SidecarName = "Moku.payload";

	private static readonly byte[] Magic = Encoding.ASCII.GetBytes("MOKUPAY1");

	private const int TrailerBytes = 48;

	private readonly FileStream _file;

	private readonly long _offset;

	private readonly byte[] _sha256;

	public string SourcePath { get; }

	public long Length { get; }

	public PayloadInfo Info { get; }

	public IReadOnlyList<DownloadItem> Items { get; }

	private Payload(FileStream file, long offset, long length, byte[] sha256)
	{
		_file = file;
		_offset = offset;
		_sha256 = sha256;
		SourcePath = file.Name;
		Length = length;
		using ZipArchive zip = OpenZip();
		Info = ReadInfo(zip);
		Items = ReadItems(zip);
	}

	/// <summary>
	/// Finds the payload: <paramref name="explicitPath"/> when given, else the end of this exe, else Moku.payload
	/// next to it. Null when there is none.
	/// </summary>
	public static Payload? Find(string? explicitPath)
	{
		List<string> candidates = new List<string>();
		if (!string.IsNullOrEmpty(explicitPath))
		{
			candidates.Add(explicitPath);
		}
		else
		{
			string? self = Environment.ProcessPath;
			if (self != null)
			{
				candidates.Add(self);
				candidates.Add(Path.Combine(Path.GetDirectoryName(self)!, SidecarName));
			}
		}
		foreach (string path in candidates)
		{
			Payload? payload = TryOpen(path);
			if (payload != null)
			{
				return payload;
			}
		}
		return null;
	}

	private static Payload? TryOpen(string path)
	{
		if (!File.Exists(path))
		{
			return null;
		}
		FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1 << 16);
		try
		{
			if (file.Length < TrailerBytes + 22)
			{
				file.Dispose();
				return null;
			}
			byte[] trailer = new byte[TrailerBytes];
			file.Seek(-TrailerBytes, SeekOrigin.End);
			file.ReadExactly(trailer);
			if (!trailer.AsSpan(40, 8).SequenceEqual(Magic))
			{
				file.Dispose();
				return null;
			}
			long length = BitConverter.ToInt64(trailer, 32);
			long offset = file.Length - TrailerBytes - length;
			if (length <= 0 || offset < 0)
			{
				file.Dispose();
				return null;
			}
			return new Payload(file, offset, length, trailer[..32]);
		}
		catch (Exception)
		{
			file.Dispose();
			throw;
		}
	}

	/// <summary>The bytes of the exe before the payload: the bare installer, copied as the uninstaller.</summary>
	public long BareExeLength => Paths.SameFile(SourcePath, Environment.ProcessPath ?? "") ? _offset : -1;

	public ZipArchive OpenZip()
	{
		return new ZipArchive(new SubStream(_file, _offset, Length), ZipArchiveMode.Read, leaveOpen: false);
	}

	/// <summary>Checks the SHA-256 written by build.ps1 (a truncated or damaged download fails here).</summary>
	public bool Verify(Action<double>? progress, CancellationToken cancel)
	{
		using SubStream stream = new SubStream(_file, _offset, Length);
		using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		byte[] buffer = new byte[1 << 20];
		long done = 0;
		int read;
		while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
		{
			cancel.ThrowIfCancellationRequested();
			hash.AppendData(buffer, 0, read);
			done += read;
			progress?.Invoke((double)done / Length);
		}
		return hash.GetHashAndReset().AsSpan().SequenceEqual(_sha256);
	}

	private static PayloadInfo ReadInfo(ZipArchive zip)
	{
		ZipArchiveEntry entry = zip.GetEntry("payload.json") ?? throw new InvalidDataException("payload.json is missing");
		using Stream stream = entry.Open();
		return JsonSerializer.Deserialize<PayloadInfo>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("payload.json is empty");
	}

	private static IReadOnlyList<DownloadItem> ReadItems(ZipArchive zip)
	{
		ZipArchiveEntry? entry = zip.GetEntry("items.tsv");
		if (entry == null)
		{
			return Array.Empty<DownloadItem>();
		}
		using StreamReader reader = new StreamReader(entry.Open(), Encoding.UTF8);
		return DownloadItem.ParseList(reader.ReadToEnd());
	}

	public void Dispose()
	{
		_file.Dispose();
	}
}

/// <summary>payload.json, written by build.ps1.</summary>
internal sealed class PayloadInfo
{
	public string Version { get; set; } = "";

	public string FileVersion { get; set; } = "";

	public string Publisher { get; set; } = "";

	/// <summary>Bytes of app/** once unpacked.</summary>
	public long InstalledBytes { get; set; }

	public int Files { get; set; }

	public string Built { get; set; } = "";
}

/// <summary>One line of Moku.exe --install-models --list.</summary>
internal sealed record DownloadItem(string Id, long Bytes, bool Ready, string Name, string NameRu, string License)
{
	public string Engine => Id.Split(':')[0];

	public string Label => Loc.Russian && NameRu.Length > 0 ? NameRu : Name;

	public static IReadOnlyList<DownloadItem> ParseList(string text)
	{
		List<DownloadItem> items = new List<DownloadItem>();
		foreach (string line in text.Split('\n'))
		{
			string[] f = line.TrimEnd('\r').Split('\t');
			if (f.Length >= 3 && f[0].Contains(':') && long.TryParse(f[1], out long bytes))
			{
				items.Add(new DownloadItem(f[0], bytes, f[2] == "1", f.Length > 3 ? f[3] : f[0], f.Length > 4 ? f[4] : "", f.Length > 5 ? f[5] : ""));
			}
		}
		return items;
	}
}

/// <summary>A read-only window onto part of another stream (the payload inside the exe).</summary>
internal sealed class SubStream : Stream
{
	private readonly Stream _inner;

	private readonly long _start;

	private readonly long _length;

	private long _position;

	public SubStream(Stream inner, long start, long length)
	{
		_inner = inner;
		_start = start;
		_length = length;
	}

	public override bool CanRead => true;

	public override bool CanSeek => true;

	public override bool CanWrite => false;

	public override long Length => _length;

	public override long Position
	{
		get => _position;
		set => _position = Math.Clamp(value, 0, _length);
	}

	public override int Read(byte[] buffer, int offset, int count)
	{
		return Read(buffer.AsSpan(offset, count));
	}

	public override int Read(Span<byte> buffer)
	{
		long left = _length - _position;
		if (left <= 0)
		{
			return 0;
		}
		if (buffer.Length > left)
		{
			buffer = buffer[..(int)left];
		}
		lock (_inner)
		{
			_inner.Position = _start + _position;
			int read = _inner.Read(buffer);
			_position += read;
			return read;
		}
	}

	public override long Seek(long offset, SeekOrigin origin)
	{
		Position = origin switch
		{
			SeekOrigin.Begin => offset,
			SeekOrigin.Current => _position + offset,
			_ => _length + offset
		};
		return _position;
	}

	public override void Flush()
	{
	}

	public override void SetLength(long value) => throw new NotSupportedException();

	public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

	protected override void Dispose(bool disposing)
	{
		// The underlying file belongs to Payload.
		base.Dispose(disposing);
	}
}
