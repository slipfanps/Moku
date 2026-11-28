using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Moku.Core.Agents;
using Moku.Core.Integrations;
using Moku.Platform;

namespace Moku.Services;

internal sealed class NotifyServer : IDisposable
{
	public const int DefaultPort = 47823;

	private const long MaxBodyBytes = 4096L;

	private const long MaxAgentBodyBytes = 4194304L;

	private readonly ConcurrentDictionary<int, int?> _agentOf = new ConcurrentDictionary<int, int?>();

	private const int MaxInFlight = 4;

	private readonly SemaphoreSlim _inFlight = new SemaphoreSlim(4, 4);

	private HttpListener? _listener;

	private int _port;

	private const int PooledBodyBytes = 65536;

	private const int MaxKeptStringBytes = 8192;

	public Func<string, bool>? IsKnownCustomAgent { get; set; }

	public bool NotifyRoutes { get; set; } = true;

	public bool AgentRoutes { get; set; }

	public bool IsListening => _listener?.IsListening ?? false;

	private static ReadOnlySpan<byte> Utf8Bom => "\ufeff"u8;

	public event Action<NotifyRequest>? Received;

	public event Action<TileRequest>? TileReceived;

	public event Action<string>? ShelfReceived;

	public event Action<string>? WebReceived;

	public event Action<AgentKind, string, int?>? AgentReceived;

	public event Action<string, string, IReadOnlyDictionary<string, string>, int?>? CustomAgentReceived;

	public void Start(int port = 47823)
	{
		if (_listener != null && _port == port)
		{
			return;
		}
		Stop();
		_port = port;
		HttpListener listener = new HttpListener();
		try
		{
			listener.Prefixes.Add($"http://127.0.0.1:{port}/");
			listener.Start();
			_listener = listener;
			Task.Run(() => LoopAsync(listener));
			Log.Write($"Notify endpoint on http://127.0.0.1:{port}/notify");
		}
		catch (Exception ex) when (((ex is HttpListenerException || ex is ArgumentException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			Log.Write($"Notify endpoint unavailable on port {port}: {ex.Message}");
			try
			{
				listener.Close();
			}
			catch (ObjectDisposedException)
			{
			}
		}
	}

	public void Stop()
	{
		HttpListener httpListener = Interlocked.Exchange(ref _listener, null);
		if (httpListener == null)
		{
			return;
		}
		try
		{
			httpListener.Stop();
			httpListener.Close();
		}
		catch (ObjectDisposedException)
		{
		}
	}

	private async Task LoopAsync(HttpListener listener)
	{
		while (listener.IsListening)
		{
			HttpListenerContext context;
			try
			{
				context = await listener.GetContextAsync();
			}
			catch (HttpListenerException)
			{
				break;
			}
			catch (ObjectDisposedException)
			{
				break;
			}
			if (!_inFlight.Wait(0))
			{
				try
				{
					Reply(context.Response, 429, "busy");
				}
				catch (Exception)
				{
				}
				continue;
			}
			Task.Run(delegate
			{
				try
				{
					Handle(context);
				}
				finally
				{
					_inFlight.Release();
				}
			});
		}
	}

	private void Handle(HttpListenerContext context)
	{
		HttpListenerRequest request = context.Request;
		HttpListenerResponse response = context.Response;
		try
		{
			if (request.Headers["Origin"] != null || request.Headers["Sec-Fetch-Mode"] != null)
			{
				Reply(response, 403, "browsers are not allowed to notify");
				return;
			}
			string text = request.Url?.AbsolutePath;
			if (text == "/agent")
			{
				HandleAgent(request, response);
				return;
			}
			bool flag = !NotifyRoutes;
			if (!flag)
			{
				bool flag2;
				switch (text)
				{
				case "/notify":
				case "/tile":
				case "/shelf":
				case "/web":
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = !flag2;
			}
			if (flag)
			{
				Reply(response, 404, "use /notify?title=..&body=.., /tile?id=..&title=..&value=.., /shelf?path=.. or /web?site=ytmusic");
				return;
			}
			string text2 = null;
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			if (request.HasEntityBody)
			{
				string? contentType = request.ContentType;
				if (contentType != null && contentType.Contains("json", StringComparison.OrdinalIgnoreCase))
				{
					if (request.ContentLength64 > 4096)
					{
						Reply(response, 413, "body too large");
						return;
					}
					using (StreamReader streamReader = new StreamReader(request.InputStream, request.ContentEncoding))
					{
						char[] array = new char[4097];
						int length = streamReader.ReadBlock(array, 0, array.Length);
						if (length > 4096)
						{
							Reply(response, 413, "body too large");
							return;
						}
						text2 = new string(array, 0, length);
					}
					goto IL_01d3;
				}
			}
			string[] allKeys = request.QueryString.AllKeys;
			foreach (string text3 in allKeys)
			{
				if (text3 != null)
				{
					dictionary[text3] = request.QueryString[text3] ?? "";
				}
			}
			goto IL_01d3;
			IL_01d3:
			switch (text)
			{
			case "/web":
			{
				string valueOrDefault = dictionary.GetValueOrDefault("site", "");
				if (valueOrDefault.Length == 0)
				{
					Reply(response, 400, "site=ytmusic|youtube|spotify or a URL");
					return;
				}
				this.WebReceived?.Invoke(valueOrDefault);
				break;
			}
			case "/shelf":
			{
				string text4 = ((text2 == null) ? dictionary.GetValueOrDefault("path", "") : ShelfPath(text2));
				if (text4.Length == 0 || !Path.IsPathFullyQualified(text4) || (!File.Exists(text4) && !Directory.Exists(text4)))
				{
					Reply(response, 400, "path must be a full path to an existing file");
					return;
				}
				this.ShelfReceived?.Invoke(Path.GetFullPath(text4));
				break;
			}
			case "/tile":
			{
				TileRequest tileRequest = ((text2 == null) ? TileRequest.Parse(dictionary) : TileRequest.ParseJson(text2));
				if ((object)tileRequest == null)
				{
					Reply(response, 400, "id plus title or value required");
					return;
				}
				this.TileReceived?.Invoke(tileRequest);
				break;
			}
			default:
			{
				NotifyRequest notifyRequest = ((text2 == null) ? NotifyRequest.Parse(dictionary) : NotifyRequest.ParseJson(text2));
				if ((object)notifyRequest == null)
				{
					Reply(response, 400, "title or body required");
					return;
				}
				this.Received?.Invoke(notifyRequest);
				break;
			}
			}
			Reply(response, 200, "ok");
		}
		catch (Exception ex)
		{
			Log.Write("Notify request failed: " + ex.Message);
			try
			{
				Reply(response, 500, "error");
			}
			catch (Exception)
			{
			}
		}
	}

	private void HandleAgent(HttpListenerRequest request, HttpListenerResponse response)
	{
		if (!AgentRoutes)
		{
			Empty(response);
			return;
		}
		AgentKind? agentKind = request.QueryString["source"]?.ToLowerInvariant() switch
		{
			"claude" => AgentKind.Claude, 
			"codex" => AgentKind.Codex, 
			"hermes" => AgentKind.Hermes, 
			"antigravity" => AgentKind.Antigravity, 
			"custom" => AgentKind.Custom, 
			_ => null, 
		};
		if (!agentKind.HasValue)
		{
			Reply(response, 400, "source=claude|codex|hermes|antigravity|custom");
			return;
		}
		string text = request.QueryString["name"] ?? "";
		if (agentKind == AgentKind.Custom && !CustomAgents.IsValidName(text))
		{
			Reply(response, 400, "source=custom needs name=<the name added in Moku>");
			return;
		}
		if (request.ContentLength64 > 4194304)
		{
			Empty(response);
			return;
		}
		string text2 = AgentBody(request);
		if (text2 == null)
		{
			Empty(response);
			return;
		}
		if (text2.Length == 0)
		{
			text2 = request.QueryString["json"] ?? "";
		}
		int? value = null;
		int? num = ClientProcess.Owner(request.RemoteEndPoint, _port);
		if (num.HasValue)
		{
			int valueOrDefault = num.GetValueOrDefault();
			if (!_agentOf.TryGetValue(valueOrDefault, out value))
			{
				value = ClientProcess.AgentFrom(valueOrDefault);
				if (_agentOf.Count > 64)
				{
					_agentOf.Clear();
				}
				_agentOf[valueOrDefault] = value;
			}
		}
		if (Environment.GetEnvironmentVariable("MOKU_AGENT_DEBUG") == "1")
		{
			Log.Write($"Agent connection from {request.RemoteEndPoint}: owner {ClientProcess.Owner(request.RemoteEndPoint, _port)?.ToString() ?? "none"}, agent {value?.ToString() ?? "none"}");
		}
		if (agentKind == AgentKind.Custom)
		{
			Func<string, bool>? isKnownCustomAgent = IsKnownCustomAgent;
			Empty(response, (isKnownCustomAgent != null && isKnownCustomAgent(text.Trim())) ? 202 : 204);
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			string[] allKeys = request.QueryString.AllKeys;
			foreach (string text3 in allKeys)
			{
				if (text3 != null)
				{
					dictionary[text3] = request.QueryString[text3] ?? "";
				}
			}
			this.CustomAgentReceived?.Invoke(text.Trim(), text2, dictionary, value);
		}
		else
		{
			Empty(response);
			this.AgentReceived?.Invoke(agentKind.Value, text2, value);
		}
	}

	private static string ShelfPath(string json)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(json);
		JsonElement value;
		return (jsonDocument.RootElement.ValueKind == JsonValueKind.Object && jsonDocument.RootElement.TryGetProperty("path", out value) && value.ValueKind == JsonValueKind.String) ? (value.GetString() ?? "") : "";
	}

	private static string? AgentBody(HttpListenerRequest request)
	{
		byte[] array = ArrayPool<byte>.Shared.Rent(65536);
		try
		{
			byte[] array2 = array;
			int num = 0;
			Stream inputStream = request.InputStream;
			while (true)
			{
				if (num == array2.Length)
				{
					byte[] array3 = new byte[(int)Math.Min(4194305L, (long)num * 4L)];
					array2.AsSpan(0, num).CopyTo(array3);
					array2 = array3;
				}
				int num2 = inputStream.Read(array2, num, array2.Length - num);
				if (num2 <= 0)
				{
					break;
				}
				num += num2;
				if ((long)num > 4194304L)
				{
					return null;
				}
			}
			int num3 = (((ReadOnlySpan<byte>)array2.AsSpan(0, num)).StartsWith(Utf8Bom) ? Utf8Bom.Length : 0);
			Memory<byte> memory = array2.AsMemory(num3, num - num3);
			if (memory.Length <= 65536)
			{
				return Encoding.UTF8.GetString(memory.Span);
			}
			return Compact(memory) ?? Encoding.UTF8.GetString(memory.Span);
		}
		finally
		{
			ArrayPool<byte>.Shared.Return(array);
		}
	}

	private static string? Compact(ReadOnlyMemory<byte> json)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			ArrayBufferWriter<byte> arrayBufferWriter = new ArrayBufferWriter<byte>(65536);
			using (Utf8JsonWriter writer = new Utf8JsonWriter(arrayBufferWriter))
			{
				CopyShort(jsonDocument.RootElement, writer);
			}
			return Encoding.UTF8.GetString(arrayBufferWriter.WrittenSpan);
		}
		catch (Exception ex) when (((ex is JsonException || ex is InvalidOperationException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			return null;
		}
	}

	private static void CopyShort(JsonElement element, Utf8JsonWriter writer)
	{
		switch (element.ValueKind)
		{
		case JsonValueKind.Object:
			writer.WriteStartObject();
			foreach (JsonProperty item in element.EnumerateObject())
			{
				writer.WritePropertyName(item.Name);
				CopyShort(item.Value, writer);
			}
			writer.WriteEndObject();
			break;
		case JsonValueKind.Array:
			writer.WriteStartArray();
			foreach (JsonElement item2 in element.EnumerateArray())
			{
				CopyShort(item2, writer);
			}
			writer.WriteEndArray();
			break;
		case JsonValueKind.String:
		{
			ReadOnlySpan<byte> rawUtf8Value = JsonMarshal.GetRawUtf8Value(element);
			if (rawUtf8Value.Length <= 8194)
			{
				writer.WriteRawValue(rawUtf8Value, skipInputValidation: true);
				break;
			}
			ReadOnlySpan<byte> escaped = rawUtf8Value.Slice(1, rawUtf8Value.Length - 1 - 1);
			int num = SafeCut(escaped, 8192);
			byte[] array = new byte[num + 2];
			array[0] = (array[^1] = 34);
			escaped.Slice(0, num).CopyTo(array.AsSpan(1));
			writer.WriteRawValue(array);
			break;
		}
		default:
			element.WriteTo(writer);
			break;
		}
	}

	private static int SafeCut(ReadOnlySpan<byte> escaped, int max)
	{
		int num = Math.Min(escaped.Length, max);
		while (num > 0 && num < escaped.Length && (escaped[num] & 0xC0) == 128)
		{
			num--;
		}
		for (int i = 1; i <= 6 && num - i >= 0; i++)
		{
			int num2 = num - i;
			if (escaped[num2] != 92)
			{
				continue;
			}
			int j;
			for (j = 1; num2 - j >= 0 && escaped[num2 - j] == 92; j++)
			{
			}
			if (j % 2 == 1)
			{
				bool flag = num2 + 1 < num && escaped[num2 + 1] == 117;
				if (num2 + (flag ? 6 : 2) > num)
				{
					num = num2;
				}
				else if (flag && i == 6 && IsHighSurrogate(escaped.Slice(num2 + 2, 2)))
				{
					num = num2;
				}
			}
			break;
		}
		return num;
	}

	private static bool IsHighSurrogate(ReadOnlySpan<byte> hex)
	{
		byte b = hex[0];
		bool flag = ((b == 68 || b == 100) ? true : false);
		bool flag2 = flag;
		if (flag2)
		{
			byte b2 = hex[1];
			bool flag3 = (((uint)(b2 - 56) <= 1u || (uint)(b2 - 65) <= 1u || (uint)(b2 - 97) <= 1u) ? true : false);
			flag2 = flag3;
		}
		return flag2;
	}

	private static string? ReadAtMost(Stream input, long limit)
	{
		using StreamReader streamReader = new StreamReader(input, Encoding.UTF8);
		StringBuilder stringBuilder = new StringBuilder();
		char[] array = new char[16384];
		int num;
		while ((num = streamReader.Read(array, 0, array.Length)) > 0)
		{
			if (stringBuilder.Length + num > limit)
			{
				return null;
			}
			stringBuilder.Append(array, 0, num);
		}
		return stringBuilder.ToString();
	}

	private static void Empty(HttpListenerResponse response, int status = 204)
	{
		response.StatusCode = status;
		response.ContentLength64 = 0L;
		response.Close();
	}

	private static void Reply(HttpListenerResponse response, int status, string text)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(text + "\n");
		response.StatusCode = status;
		response.ContentType = "text/plain";
		response.ContentLength64 = bytes.Length;
		response.OutputStream.Write(bytes);
		response.Close();
	}

	public void Dispose()
	{
		Stop();
	}
}
