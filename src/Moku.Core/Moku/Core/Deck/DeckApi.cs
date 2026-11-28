using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Moku.Core.Deck;

public sealed class DeckApi
{
	private sealed class BadBody : Exception
	{
		public BadBody(string message)
			: base(message)
		{
		}
	}

	private sealed record Reply<T>(bool Success, T Data, string? Error);

	public const int MaxBodyBytes = 4096;

	public const int MaxMove = 2000;

	public const int MaxScroll = 50;

	public const int MaxTextLength = 500;

	public const int MaxPairAttemptsPerMinute = 10;

	public const string SecurityHeaders = "Content-Security-Policy: default-src 'self'; img-src 'self' blob:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\n";

	private static readonly HashSet<string> Buttons = new HashSet<string>(StringComparer.Ordinal) { "left", "right", "middle" };

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase
	};

	private static readonly JsonDocumentOptions Parse = new JsonDocumentOptions
	{
		MaxDepth = 8
	};

	private static readonly byte[] EmptyOkBytes = "{\"success\":true,\"data\":null,\"error\":null}"u8.ToArray();

	private static readonly DeckResponse EmptyOkResponse = new DeckResponse(200, "application/json", EmptyOkBytes, "no-store");

	private readonly IDeckHost _host;

	private readonly DeckPairing _pairing;

	private readonly Func<IReadOnlySet<string>> _allowedHosts;

	private readonly Func<string, DeckFile?> _files;

	private readonly Func<DateTimeOffset> _clock;

	private readonly DeckDragGuard _guard;

	private readonly Dictionary<string, (DateTimeOffset Window, int Count)> _attempts = new Dictionary<string, (DateTimeOffset, int)>(StringComparer.Ordinal);

	public Action<string, Exception>? Failed { get; set; }

	public event Action? PhoneSeen;

	public DeckApi(IDeckHost host, DeckPairing pairing, Func<IReadOnlySet<string>> allowedHosts, Func<string, DeckFile?> files, Func<DateTimeOffset> clock, Func<TimeSpan, Action, IDisposable> schedule)
	{
		_host = host;
		_pairing = pairing;
		_allowedHosts = allowedHosts;
		_files = files;
		_clock = clock;
		_guard = new DeckDragGuard(host.MouseRelease, schedule);
	}

	public void ReleaseHeld()
	{
		_guard.ReleaseAll();
	}

	public DeckResponse Handle(DeckRequest request)
	{
		if (!_allowedHosts().Contains(request.Host))
		{
			return Error(403, "Forbidden");
		}
		string method = request.Method;
		if (!(method == "GET"))
		{
			if (method == "POST")
			{
				return Post(request);
			}
			return Error(405, "Not allowed");
		}
		return Get(request);
	}

	private DeckResponse Get(DeckRequest request)
	{
		if (!request.Path.StartsWith("/api/", StringComparison.Ordinal))
		{
			return StaticFile(request.Path);
		}
		if (!Authorized(request))
		{
			return Error(401, "Unauthorized");
		}
		switch (request.Path)
		{
		case "/api/deck":
		{
			string pcName = _host.PcName;
			string accentHex = _host.AccentHex;
			IReadOnlyList<DeckAction> apps = _host.Apps;
			IReadOnlyList<DeckAction> @fixed = DeckCatalog.Fixed;
			int num = 0;
			DeckAction[] array = new DeckAction[apps.Count + @fixed.Count];
			foreach (DeckAction item in apps)
			{
				array[num] = item;
				num++;
			}
			foreach (DeckAction item2 in @fixed)
			{
				array[num] = item2;
				num++;
			}
			return Ok(new
			{
				pc = pcName,
				accent = accentHex,
				actions = (IEnumerable<DeckAction>)new _003C_003Ez__ReadOnlyArray<DeckAction>(array)
			});
		}
		case "/api/status":
			return Ok(_host.Status());
		case "/api/art":
			return Bytes(_host.Artwork(), "image/jpeg");
		case "/api/apps/choices":
			return Ok(new
			{
				choices = _host.AppChoices()
			});
		default:
			if (request.Path.StartsWith("/api/icon/", StringComparison.Ordinal))
			{
				return Bytes(_host.AppIcon("app:" + request.Path.Substring("/api/icon/".Length)), "image/png");
			}
			if (request.Path.StartsWith("/api/choice-icon/", StringComparison.Ordinal))
			{
				return Bytes(_host.ChoiceIcon("choice:" + request.Path.Substring("/api/choice-icon/".Length)), "image/png");
			}
			return Error(404, "Not found");
		}
	}

	private DeckResponse Post(DeckRequest request)
	{
		if (request.Body.Length > 4096)
		{
			return Error(413, "Too large");
		}
		if (!request.Path.StartsWith("/api/pair", StringComparison.Ordinal) && !Authorized(request))
		{
			return Error(401, "Unauthorized");
		}
		if (!IsJson(request.ContentType))
		{
			return Error(415, "Expected JSON");
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(request.Body, Parse);
			if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
			{
				return Error(400, "Expected a JSON object");
			}
			JsonElement rootElement = jsonDocument.RootElement;
			return request.Path switch
			{
				"/api/pair" => Pair(rootElement, request), 
				"/api/pair/poll" => PollPair(rootElement), 
				"/api/action" => RunAction(rootElement), 
				"/api/mouse" => Mouse(rootElement), 
				"/api/type" => TypeText(rootElement), 
				"/api/volume" => Level(rootElement, "level", _host.SetVolume), 
				"/api/seek" => Level(rootElement, "position", _host.Seek), 
				"/api/apps/add" => AddApp(rootElement), 
				"/api/apps/remove" => RemoveApp(rootElement), 
				_ => Error(404, "Not found"), 
			};
		}
		catch (JsonException)
		{
			return Error(400, "Invalid JSON");
		}
		catch (DeckInputBlockedException ex2)
		{
			return Error(409, ex2.Message);
		}
		catch (BadBody badBody)
		{
			return Error(400, badBody.Message);
		}
		catch (Exception ex3) when (!(ex3 is OutOfMemoryException))
		{
			Failed?.Invoke(request.Path, ex3);
			return Error(500, "That didn't work on the PC");
		}
	}

	private DeckResponse Pair(JsonElement body, DeckRequest request)
	{
		if (!AttemptAllowed(request.Address))
		{
			return Error(429, "Too many tries. Wait a minute.");
		}
		string text = TextOf(body, "code");
		if (text == null)
		{
			return Error(400, "code must be a string");
		}
		string text2 = _pairing.Claim(text, PhoneName(request.UserAgent), request.Address);
		if (text2 != null)
		{
			return Ok(new
			{
				ticket = text2,
				pc = _host.PcName
			});
		}
		return Error(403, "That code did not work. Check it, or show a new one on your PC.");
	}

	private DeckResponse PollPair(JsonElement body)
	{
		string text = TextOf(body, "ticket");
		if (text == null)
		{
			return Error(400, "ticket must be a string");
		}
		DeckPoll deckPoll = _pairing.Poll(text);
		return Ok(new
		{
			state = deckPoll.State.ToString().ToLowerInvariant(),
			token = deckPoll.Token
		});
	}

	private DeckResponse RunAction(JsonElement body)
	{
		string id = TextOf(body, "id");
		if (id == null)
		{
			return Error(400, "id must be a string");
		}
		if (!DeckCatalog.Fixed.Concat(_host.Apps).Any((DeckAction a) => a.Id == id))
		{
			return Error(404, "Unknown action");
		}
		_host.RunAction(id);
		return Ok<object>(null);
	}

	private DeckResponse AddApp(JsonElement body)
	{
		string id = TextOf(body, "id");
		if (id == null)
		{
			return Error(400, "id must be a string");
		}
		if (!_host.AppChoices().Any((DeckAppChoice c) => c.Id == id))
		{
			return Error(404, "Unknown app");
		}
		if (_host.Apps.Count >= 48)
		{
			return Error(400, "The deck is full. Remove an app first.");
		}
		_host.AddApp(id);
		return Ok<object>(null);
	}

	private DeckResponse RemoveApp(JsonElement body)
	{
		string id = TextOf(body, "id");
		if (id == null)
		{
			return Error(400, "id must be a string");
		}
		if (!_host.Apps.Any((DeckAction a) => a.Id == id))
		{
			return Error(404, "Unknown app");
		}
		_host.RemoveApp(id);
		return Ok<object>(null);
	}

	private DeckResponse Mouse(JsonElement body)
	{
		switch (TextOf(body, "op"))
		{
		case "move":
			_host.MouseMove(Clamp(Whole(body, "dx"), 2000), Clamp(Whole(body, "dy"), 2000));
			_guard.Moved();
			break;
		case "click":
			_host.MouseClick(Button(body));
			break;
		case "press":
		{
			string button2 = Button(body);
			_host.MousePress(button2);
			_guard.Pressed(button2);
			break;
		}
		case "release":
		{
			string button = Button(body);
			_host.MouseRelease(button);
			_guard.Released(button);
			break;
		}
		case "scroll":
			_host.Scroll(Clamp(Whole(body, "amount"), 50));
			break;
		default:
			return Error(400, "Unknown mouse operation");
		}
		return Ok<object>(null);
	}

	private DeckResponse TypeText(JsonElement body)
	{
		string text = TextOf(body, "text");
		bool flag = text == null;
		if (!flag)
		{
			int length = text.Length;
			bool flag2 = ((length < 1 || length > 500) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return Error(400, $"text must be 1 to {500} characters");
		}
		_host.Type(text);
		return Ok<object>(null);
	}

	private DeckResponse Level(JsonElement body, string name, Action<double> apply)
	{
		if (!body.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number)
		{
			return Error(400, name + " must be a number");
		}
		double @double = value.GetDouble();
		bool flag = double.IsNaN(@double);
		if (!flag)
		{
			bool flag2 = ((@double < 0.0 || @double > 1.0) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return Error(400, name + " must be from 0 to 1");
		}
		apply(@double);
		return Ok<object>(null);
	}

	private static string? TextOf(JsonElement body, string name)
	{
		if (!body.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
		{
			return null;
		}
		try
		{
			return value.GetString();
		}
		catch (InvalidOperationException)
		{
			return "";
		}
	}

	private static int Whole(JsonElement body, string name)
	{
		if (!body.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var value2))
		{
			throw new BadBody(name + " must be a whole number");
		}
		return value2;
	}

	private static string Button(JsonElement body)
	{
		string text = TextOf(body, "button");
		if (text == null || !Buttons.Contains(text))
		{
			throw new BadBody("Unknown mouse button");
		}
		return text;
	}

	private static int Clamp(int value, int limit)
	{
		return Math.Clamp(value, -limit, limit);
	}

	private static bool IsJson(string contentType)
	{
		ReadOnlySpan<char> span = contentType.AsSpan();
		int semi = span.IndexOf(';');
		if (semi >= 0)
		{
			span = span.Slice(0, semi);
		}
		return span.Trim().Equals("application/json", StringComparison.OrdinalIgnoreCase);
	}

	private bool Authorized(DeckRequest request)
	{
		if (!request.Authorization.StartsWith("Bearer ", StringComparison.Ordinal))
		{
			return false;
		}
		if ((object)_pairing.Authorize(request.Authorization.Substring("Bearer ".Length)) == null)
		{
			return false;
		}
		this.PhoneSeen?.Invoke();
		return true;
	}

	private bool AttemptAllowed(string address)
	{
		DateTimeOffset dateTimeOffset = _clock();
		lock (_attempts)
		{
			if (_attempts.Count > 256)
			{
				_attempts.Clear();
			}
			var (dateTimeOffset2, num) = _attempts.GetValueOrDefault(address);
			if (dateTimeOffset - dateTimeOffset2 >= TimeSpan.FromMinutes(1L))
			{
				num = 0;
				dateTimeOffset2 = dateTimeOffset;
			}
			_attempts[address] = (dateTimeOffset2, num + 1);
			return num < 10;
		}
	}

	public static string PhoneName(string userAgent)
	{
		if (!userAgent.Contains("iPhone", StringComparison.Ordinal))
		{
			if (!userAgent.Contains("iPad", StringComparison.Ordinal))
			{
				if (!userAgent.Contains("Android", StringComparison.Ordinal))
				{
					return "Phone";
				}
				return "Android phone";
			}
			return "iPad";
		}
		if (!userAgent.Contains("Safari", StringComparison.Ordinal))
		{
			return "iPhone app";
		}
		return "iPhone";
	}

	private DeckResponse StaticFile(string path)
	{
		string arg = ((path == "/") ? "index.html" : path.Substring(1));
		DeckFile deckFile = _files(arg);
		if ((object)deckFile == null)
		{
			return Error(404, "Not found");
		}
		return new DeckResponse(200, deckFile.ContentType, deckFile.Bytes, "no-cache");
	}

	private static DeckResponse Bytes(byte[]? bytes, string contentType)
	{
		if (bytes != null)
		{
			return new DeckResponse(200, contentType, bytes, "no-store");
		}
		return Error(404, "Not found");
	}

	private static DeckResponse Ok<T>(T data)
	{
		if (data is null)
		{
			return EmptyOkResponse;
		}
		return Envelope(200, new Reply<T>(Success: true, data, null));
	}

	private static DeckResponse Error(int status, string message)
	{
		return Envelope(status, new Reply<object>(Success: false, null, message));
	}

	private static DeckResponse Envelope<T>(int status, Reply<T> reply)
	{
		return new DeckResponse(status, "application/json", JsonSerializer.SerializeToUtf8Bytes(reply, Json), "no-store");
	}
}
