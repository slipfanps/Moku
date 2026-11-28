using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace MokuSetup.Core;

/// <summary>Bytes per second over the last few seconds.</summary>
internal sealed class SpeedMeter
{
	private readonly Queue<(double Time, long Bytes)> _samples = new Queue<(double, long)>();

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	public double BytesPerSecond { get; private set; }

	public void Reset()
	{
		_samples.Clear();
		BytesPerSecond = 0;
	}

	public void Add(long bytesSoFar)
	{
		double now = _clock.Elapsed.TotalSeconds;
		if (_samples.Count > 0 && bytesSoFar < _samples.Last().Bytes)
		{
			_samples.Clear();
		}
		_samples.Enqueue((now, bytesSoFar));
		while (_samples.Count > 2 && now - _samples.Peek().Time > 5.0)
		{
			_samples.Dequeue();
		}
		(double t0, long b0) = _samples.Peek();
		BytesPerSecond = now - t0 > 0.5 ? (bytesSoFar - b0) / (now - t0) : BytesPerSecond;
	}
}

/// <summary>
/// One file over HTTPS, into a .part file that a retry continues with a Range request. Retries on network
/// errors, checks SHA-256 when one is known, and stops on cancel.
/// </summary>
internal static class Downloader
{
	private static readonly HttpClient Http = CreateHttp();

	private static HttpClient CreateHttp()
	{
		HttpClient http = new HttpClient(new SocketsHttpHandler
		{
			AutomaticDecompression = DecompressionMethods.None,
			ConnectTimeout = TimeSpan.FromSeconds(20),
			AllowAutoRedirect = true
		})
		{
			Timeout = Timeout.InfiniteTimeSpan
		};
		http.DefaultRequestHeaders.UserAgent.ParseAdd("MokuSetup/1.0");
		return http;
	}

	/// <param name="progress">(bytes so far, total or -1)</param>
	public static async Task Download(string url, string path, string? sha256, Action<long, long> progress, Action<string>? log, CancellationToken cancel, int attempts = 4)
	{
		string part = path + ".part";
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		for (int attempt = 1; ; attempt++)
		{
			try
			{
				await DownloadOnce(url, part, progress, cancel).ConfigureAwait(false);
				if (!string.IsNullOrEmpty(sha256))
				{
					string actual = await Sha256Of(part, cancel).ConfigureAwait(false);
					if (!actual.Equals(sha256, StringComparison.OrdinalIgnoreCase))
					{
						File.Delete(part);
						throw new InvalidDataException($"SHA-256 mismatch for {Path.GetFileName(path)}: {actual}");
					}
					log?.Invoke("SHA-256 verified: " + actual);
				}
				File.Move(part, path, overwrite: true);
				return;
			}
			catch (Exception ex) when (ex is not OperationCanceledException && attempt < attempts && ex is HttpRequestException or IOException or TimeoutException)
			{
				log?.Invoke($"Download attempt {attempt} failed ({ex.Message}); retrying");
				await Task.Delay(TimeSpan.FromSeconds(Math.Min(15, 2 * attempt)), cancel).ConfigureAwait(false);
			}
		}
	}

	private static async Task DownloadOnce(string url, string part, Action<long, long> progress, CancellationToken cancel)
	{
		long have = File.Exists(part) ? new FileInfo(part).Length : 0;
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
		if (have > 0)
		{
			request.Headers.Range = new RangeHeaderValue(have, null);
		}
		using HttpResponseMessage response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
		if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
		{
			// The .part is already complete (or stale): start over.
			File.Delete(part);
			have = 0;
			throw new IOException("Range not satisfiable");
		}
		response.EnsureSuccessStatusCode();
		bool resumed = have > 0 && response.StatusCode == HttpStatusCode.PartialContent;
		if (!resumed)
		{
			have = 0;
		}
		long? length = response.Content.Headers.ContentLength;
		long total = length.HasValue ? have + length.Value : -1;
		await using Stream source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
		await using FileStream target = new FileStream(part, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
		byte[] buffer = new byte[1 << 16];
		long got = have;
		progress(got, total);
		int read;
		while ((read = await source.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
		{
			await target.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
			got += read;
			progress(got, total);
		}
		if (total > 0 && got < total)
		{
			throw new IOException($"Connection closed at {got} of {total} bytes");
		}
	}

	public static async Task<string> Sha256Of(string path, CancellationToken cancel)
	{
		await using FileStream stream = File.OpenRead(path);
		return Convert.ToHexString(await SHA256.HashDataAsync(stream, cancel).ConfigureAwait(false)).ToLowerInvariant();
	}
}
