using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Moku.Services.Assistant;

/// <summary>Where and how to reach the chosen model, with the key already unprotected.</summary>
internal sealed record LlmTarget(LlmProvider Provider, string Model, string Key, string Extra);

/// <summary>
/// One client for every provider: OpenAI-style <c>/chat/completions</c> with server-sent-event streaming and
/// tool calls. GigaChat uses its own token exchange and the older <c>functions</c> shape; Yandex needs the
/// folder id in the model URI. A provider that rejects tools is retried once without them.
/// </summary>
internal sealed class LlmClient : IDisposable
{
	private readonly HttpClient _http;

	private string _gigaToken = "";

	private DateTimeOffset _gigaExpires;

	public LlmClient()
	{
		SocketsHttpHandler handler = new SocketsHttpHandler
		{
			ConnectTimeout = TimeSpan.FromSeconds(10.0),
			PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2.0),
			SslOptions = new SslClientAuthenticationOptions
			{
				RemoteCertificateValidationCallback = Validate
			}
		};
		_http = new HttpClient(handler)
		{
			Timeout = TimeSpan.FromSeconds(90.0)
		};
		_http.DefaultRequestHeaders.UserAgent.ParseAdd("Moku-Assistant/1.0");
	}

	/// <summary>
	/// Sber's GigaChat endpoints are signed by the Russian Trusted Root CA, which Windows does not ship.
	/// Only for those two hosts, and only when the sole problem is that root, the chain is accepted.
	/// </summary>
	private static bool Validate(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
	{
		if (errors == SslPolicyErrors.None)
		{
			return true;
		}
		string text = (sender as SslStream)?.TargetHostName ?? "";
		if (errors != SslPolicyErrors.RemoteCertificateChainErrors || chain == null || !(text.EndsWith(".sberbank.ru", StringComparison.OrdinalIgnoreCase) || text.EndsWith(".sber.ru", StringComparison.OrdinalIgnoreCase)))
		{
			return false;
		}
		if (chain.ChainStatus.Any((X509ChainStatus s) => s.Status != X509ChainStatusFlags.UntrustedRoot && s.Status != X509ChainStatusFlags.PartialChain && s.Status != X509ChainStatusFlags.NoError))
		{
			return false;
		}
		X509ChainElement x509ChainElement = chain.ChainElements.LastOrDefault();
		if (x509ChainElement != null)
		{
			return x509ChainElement.Certificate.Subject.Contains("Russian Trusted", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	public static string ModelOf(LlmTarget t)
	{
		string text = ((t.Model.Trim().Length > 0) ? t.Model.Trim() : t.Provider.DefaultModel);
		if (t.Provider.Dialect == "yandex" && !text.StartsWith("gpt://", StringComparison.Ordinal))
		{
			text = "gpt://" + t.Extra.Trim() + "/" + text;
		}
		return text;
	}

	private async Task<HttpRequestMessage> Request(LlmTarget t, string path, JsonObject body, CancellationToken cancel)
	{
		HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, t.Provider.BaseUrl.TrimEnd('/') + path)
		{
			Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
		};
		if (t.Provider.Dialect == "gigachat")
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GigaToken(t.Key, cancel).ConfigureAwait(continueOnCapturedContext: false));
		}
		else if (t.Provider.Dialect == "vertex")
		{
			// Google Cloud API keys go in their own header; Bearer there means an OAuth token.
			request.Headers.TryAddWithoutValidation("x-goog-api-key", t.Key.Trim());
		}
		else if (t.Key.Length > 0)
		{
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", t.Key);
		}
		if (t.Provider.Dialect == "yandex" && t.Extra.Trim().Length > 0)
		{
			request.Headers.TryAddWithoutValidation("OpenAI-Project", t.Extra.Trim());
			request.Headers.TryAddWithoutValidation("x-folder-id", t.Extra.Trim());
		}
		if (t.Provider.Key == "openrouter")
		{
			request.Headers.TryAddWithoutValidation("X-Title", "Moku");
		}
		return request;
	}

	private async Task<string> GigaToken(string key, CancellationToken cancel)
	{
		if (_gigaToken.Length > 0 && DateTimeOffset.UtcNow < _gigaExpires)
		{
			return _gigaToken;
		}
		using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "https://ngw.devices.sberbank.ru:9443/api/v2/oauth")
		{
			Content = new FormUrlEncodedContent(new KeyValuePair<string, string>[1]
			{
				new KeyValuePair<string, string>("scope", "GIGACHAT_API_PERS")
			})
		};
		request.Headers.Authorization = new AuthenticationHeaderValue("Basic", key.Trim());
		request.Headers.TryAddWithoutValidation("RqUID", Guid.NewGuid().ToString());
		using HttpResponseMessage response = await _http.SendAsync(request, cancel).ConfigureAwait(continueOnCapturedContext: false);
		string text = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
		if (!response.IsSuccessStatusCode)
		{
			throw new LlmException(Describe((int)response.StatusCode, text));
		}
		JsonNode jsonNode = JsonNode.Parse(text);
		_gigaToken = jsonNode?["access_token"]?.GetValue<string>() ?? "";
		long num = jsonNode?["expires_at"]?.GetValue<long>() ?? 0;
		_gigaExpires = ((num > 0) ? DateTimeOffset.FromUnixTimeMilliseconds(num).AddMinutes(-1.0) : DateTimeOffset.UtcNow.AddMinutes(25.0));
		return _gigaToken;
	}

	/// <summary>Tool rounds per question: enough for "open X, then do Y, then Z" chains.</summary>
	public const int MaxToolRounds = 8;

	/// <summary>
	/// Runs one turn: streams text to <paramref name="onText"/>, runs tool calls through <paramref name="runTool"/>
	/// and feeds their results back, up to <see cref="MaxToolRounds"/> rounds. Returns the final text.
	/// <paramref name="messages"/> grows.
	/// </summary>
	public async Task<string> Chat(LlmTarget t, List<JsonObject> messages, List<JsonObject> functions, Action<string> onText, Func<string, JsonObject, Task<string>> runTool, CancellationToken cancel)
	{
		bool useTools = functions.Count > 0;
		StringBuilder all = new StringBuilder();
		for (int round = 0; round < MaxToolRounds; round++)
		{
			TurnResult result;
			try
			{
				List<JsonObject> offered = (useTools ? functions : new List<JsonObject>());
				result = await (t.Provider.Dialect switch
				{
					"gigachat" => GigaTurn(t, messages, offered, cancel),
					"vertex" => VertexTurn(t, messages, offered, onText, cancel),
					_ => OpenAiTurn(t, messages, offered, onText, cancel),
				}).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (LlmException ex) when (useTools && ex.ToolsRejected)
			{
				Log.Write("Assistant: " + t.Provider.Name + " refused tools; asking without them.");
				useTools = false;
				round--;
				continue;
			}
			if (t.Provider.Dialect == "gigachat" && result.Text.Length > 0)
			{
				onText(result.Text);
			}
			all.Append(result.Text);
			if (result.Calls.Count == 0)
			{
				messages.Add(new JsonObject
				{
					["role"] = "assistant",
					["content"] = result.Text
				});
				return all.ToString();
			}
			if (t.Provider.Dialect == "gigachat")
			{
				(string, string, JsonObject) tuple = result.Calls[0];
				messages.Add(new JsonObject
				{
					["role"] = "assistant",
					["content"] = result.Text,
					["function_call"] = new JsonObject
					{
						["name"] = tuple.Item2,
						["arguments"] = tuple.Item3.DeepClone()
					}
				});
				string value = await runTool(tuple.Item2, tuple.Item3).ConfigureAwait(continueOnCapturedContext: false);
				messages.Add(new JsonObject
				{
					["role"] = "function",
					["name"] = tuple.Item2,
					["content"] = JsonSerializer.Serialize(new Dictionary<string, string> { ["result"] = value }, AssistantJson.Default.DictionaryStringString)
				});
				continue;
			}
			JsonArray jsonArray = new JsonArray();
			foreach (var (id, name, args) in result.Calls)
			{
				jsonArray.Add(new JsonObject
				{
					["id"] = id,
					["type"] = "function",
					["function"] = new JsonObject
					{
						["name"] = name,
						["arguments"] = args.ToJsonString()
					}
				});
			}
			JsonObject turn = new JsonObject
			{
				["role"] = "assistant",
				["content"] = ((result.Text.Length > 0) ? result.Text : null),
				["tool_calls"] = jsonArray
			};
			if (result.RawParts != null)
			{
				// Gemini wants its own parts back, thought signatures included, or the next round fails.
				turn[GeminiParts] = result.RawParts;
			}
			messages.Add(turn);
			foreach (var (text, name2, arguments) in result.Calls)
			{
				string value2 = await runTool(name2, arguments).ConfigureAwait(continueOnCapturedContext: false);
				messages.Add(new JsonObject
				{
					["role"] = "tool",
					["tool_call_id"] = text,
					["content"] = value2
				});
			}
		}
		return all.ToString();
	}

	private sealed record TurnResult(string Text, List<(string Id, string Name, JsonObject Args)> Calls, JsonArray? RawParts = null);

	/// <summary>Where an assistant turn keeps Gemini's raw parts; stripped before any other provider sees it.</summary>
	internal const string GeminiParts = "gemini_parts";

	private static JsonNode Plain(JsonObject message)
	{
		JsonObject copy = (JsonObject)message.DeepClone();
		copy.Remove(GeminiParts);
		return copy;
	}

	private async Task<TurnResult> OpenAiTurn(LlmTarget t, List<JsonObject> messages, List<JsonObject> functions, Action<string> onText, CancellationToken cancel)
	{
		JsonArray jsonArray = new JsonArray();
		foreach (JsonObject message in messages)
		{
			jsonArray.Add(Plain(message));
		}
		JsonObject jsonObject = new JsonObject
		{
			["model"] = ModelOf(t),
			["messages"] = jsonArray,
			["stream"] = true,
			["max_tokens"] = 600,
			["temperature"] = 0.4
		};
		if (t.Provider.Key == "openai")
		{
			jsonObject.Remove("max_tokens");
			jsonObject.Remove("temperature");
			jsonObject["max_completion_tokens"] = 1200;
		}
		if (functions.Count > 0)
		{
			JsonArray jsonArray2 = new JsonArray();
			foreach (JsonObject function in functions)
			{
				jsonArray2.Add(new JsonObject
				{
					["type"] = "function",
					["function"] = function.DeepClone()
				});
			}
			jsonObject["tools"] = jsonArray2;
		}
		using HttpRequestMessage request = await Request(t, "/chat/completions", jsonObject, cancel).ConfigureAwait(continueOnCapturedContext: false);
		using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(continueOnCapturedContext: false);
		if (!response.IsSuccessStatusCode)
		{
			string body = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
			throw new LlmException(Describe((int)response.StatusCode, body), (int)response.StatusCode == 400 && functions.Count > 0 && (body.Contains("tool", StringComparison.OrdinalIgnoreCase) || body.Contains("function", StringComparison.OrdinalIgnoreCase)));
		}
		StringBuilder text = new StringBuilder();
		SortedDictionary<int, (string Id, string Name, StringBuilder Args)> calls = new SortedDictionary<int, (string, string, StringBuilder)>();
		await using Stream stream = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
		using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
		while (true)
		{
			string line = await reader.ReadLineAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
			if (line == null)
			{
				break;
			}
			if (!line.StartsWith("data:", StringComparison.Ordinal))
			{
				continue;
			}
			string text2 = line.Substring(5).Trim();
			if (text2 == "[DONE]")
			{
				break;
			}
			JsonNode jsonNode;
			try
			{
				jsonNode = JsonNode.Parse(text2);
			}
			catch (JsonException)
			{
				continue;
			}
			JsonNode delta = jsonNode?["choices"]?[0]?["delta"];
			if (delta == null)
			{
				continue;
			}
			string? piece = Str(delta["content"]);
			if (!string.IsNullOrEmpty(piece))
			{
				text.Append(piece);
				onText(piece);
			}
			if (!(delta["tool_calls"] is JsonArray jsonArray3))
			{
				continue;
			}
			foreach (JsonNode item in jsonArray3)
			{
				if (item != null)
				{
					int key = (int)(item["index"]?.GetValue<double>() ?? ((double)calls.Count));
					if (!calls.TryGetValue(key, out var value))
					{
						value = ("", "", new StringBuilder());
					}
					string text3 = Str(item["id"]) ?? "";
					string text4 = Str(item["function"]?["name"]) ?? "";
					string value2 = Str(item["function"]?["arguments"]) ?? "";
					calls[key] = ((text3.Length > 0) ? text3 : value.Id, (text4.Length > 0) ? text4 : value.Name, value.Args.Append(value2));
				}
			}
		}
		List<(string, string, JsonObject)> list = new List<(string, string, JsonObject)>();
		foreach (var (_, (text5, text6, stringBuilder), _) in calls.Select((KeyValuePair<int, (string Id, string Name, StringBuilder Args)> kv) => (kv.Key, kv.Value, 0)))
		{
			JsonObject item2;
			try
			{
				item2 = (JsonNode.Parse((stringBuilder.Length > 0) ? stringBuilder.ToString() : "{}") as JsonObject) ?? new JsonObject();
			}
			catch (JsonException)
			{
				item2 = new JsonObject();
			}
			list.Add(((text5.Length > 0) ? text5 : ("call_" + list.Count), text6, item2));
		}
		return new TurnResult(text.ToString(), list);
	}

	private async Task<TurnResult> GigaTurn(LlmTarget t, List<JsonObject> messages, List<JsonObject> functions, CancellationToken cancel)
	{
		JsonArray jsonArray = new JsonArray();
		foreach (JsonObject message in messages)
		{
			jsonArray.Add(Plain(message));
		}
		JsonObject jsonObject = new JsonObject
		{
			["model"] = ModelOf(t),
			["messages"] = jsonArray,
			["stream"] = false,
			["max_tokens"] = 600,
			["temperature"] = 0.4
		};
		if (functions.Count > 0)
		{
			JsonArray jsonArray2 = new JsonArray();
			foreach (JsonObject function in functions)
			{
				jsonArray2.Add(function.DeepClone());
			}
			jsonObject["functions"] = jsonArray2;
			jsonObject["function_call"] = "auto";
		}
		using HttpRequestMessage request = await Request(t, "/chat/completions", jsonObject, cancel).ConfigureAwait(continueOnCapturedContext: false);
		using HttpResponseMessage response = await _http.SendAsync(request, cancel).ConfigureAwait(continueOnCapturedContext: false);
		string text = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
		if (!response.IsSuccessStatusCode)
		{
			throw new LlmException(Describe((int)response.StatusCode, text), (int)response.StatusCode == 400 && functions.Count > 0);
		}
		JsonNode? jsonNode = JsonNode.Parse(text)?["choices"]?[0]?["message"];
		string text2 = Str(jsonNode?["content"]) ?? "";
		List<(string, string, JsonObject)> list = new List<(string, string, JsonObject)>();
		JsonNode? jsonNode2 = jsonNode?["function_call"];
		if (jsonNode2 != null)
		{
			JsonNode? jsonNode3 = jsonNode2["arguments"];
			JsonObject item = ((jsonNode3 is JsonObject jsonObject2) ? ((JsonObject)jsonObject2.DeepClone()) : ((jsonNode3 != null && jsonNode3.GetValueKind() == JsonValueKind.String) ? ((JsonNode.Parse(jsonNode3.GetValue<string>()) as JsonObject) ?? new JsonObject()) : new JsonObject()));
			list.Add(("giga", Str(jsonNode2["name"]) ?? "", item));
		}
		return new TurnResult(text2, list);
	}

	// ── Gemini through Google Cloud (dialect "vertex") ──────────────────────────────────────────────────

	/// <summary>
	/// The streaming generateContent address: project-less for an express-mode key, or under
	/// projects/{id}/locations/global when the settings name a project.
	/// </summary>
	internal static string VertexPath(LlmTarget t)
	{
		string model = ModelOf(t);
		if (model.StartsWith("google/", StringComparison.Ordinal))
		{
			model = model.Substring(7);
		}
		string project = t.Extra.Trim();
		string models = ((project.Length > 0) ? ("/projects/" + Uri.EscapeDataString(project) + "/locations/global/publishers/google/models/") : "/publishers/google/models/");
		return models + Uri.EscapeDataString(model) + ":streamGenerateContent?alt=sse";
	}

	/// <summary>
	/// The OpenAI-shaped history as a Gemini request: system lines become systemInstruction, assistant turns
	/// become "model" (their saved raw parts when there are any), tool results become functionResponse parts.
	/// </summary>
	internal static JsonObject VertexBody(List<JsonObject> messages, List<JsonObject> functions, string model)
	{
		JsonArray contents = new JsonArray();
		StringBuilder system = new StringBuilder();
		Dictionary<string, string> callNames = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (JsonObject message in messages)
		{
			string role = Str(message["role"]) ?? "user";
			string text = Str(message["content"]) ?? "";
			if (message["tool_calls"] is JsonArray calls)
			{
				foreach (JsonNode? call in calls)
				{
					string id = Str(call?["id"]) ?? "";
					if (id.Length > 0)
					{
						callNames[id] = Str(call?["function"]?["name"]) ?? "";
					}
				}
			}
			switch (role)
			{
			case "system":
				if (text.Length > 0)
				{
					system.Append((system.Length > 0) ? "\n\n" : "").Append(text);
				}
				break;
			case "assistant":
			{
				if (message[GeminiParts] is JsonArray raw && raw.Count > 0)
				{
					contents.Add(new JsonObject
					{
						["role"] = "model",
						["parts"] = raw.DeepClone()
					});
					break;
				}
				JsonArray parts = new JsonArray();
				if (text.Length > 0)
				{
					parts.Add(new JsonObject { ["text"] = text });
				}
				if (message["tool_calls"] is JsonArray toolCalls)
				{
					foreach (JsonNode? call in toolCalls)
					{
						JsonObject args;
						try
						{
							args = (JsonNode.Parse(Str(call?["function"]?["arguments"]) ?? "{}") as JsonObject) ?? new JsonObject();
						}
						catch (JsonException)
						{
							args = new JsonObject();
						}
						parts.Add(new JsonObject
						{
							["functionCall"] = new JsonObject
							{
								["name"] = Str(call?["function"]?["name"]) ?? "",
								["args"] = args
							}
						});
					}
				}
				if (parts.Count > 0)
				{
					contents.Add(new JsonObject
					{
						["role"] = "model",
						["parts"] = parts
					});
				}
				break;
			}
			case "tool":
			case "function":
			{
				string name = ((Str(message["tool_call_id"]) is string id && callNames.TryGetValue(id, out string? known)) ? known : (Str(message["name"]) ?? "tool"));
				JsonObject part = new JsonObject
				{
					["functionResponse"] = new JsonObject
					{
						["name"] = name,
						["response"] = new JsonObject { ["result"] = text }
					}
				};
				// All results of one round go back in one user turn, in the order of the calls.
				if (contents.Count > 0 && contents[contents.Count - 1] is JsonObject last && Str(last["role"]) == "user" && last["parts"] is JsonArray lastParts && lastParts.Count > 0 && lastParts[0]?["functionResponse"] != null)
				{
					lastParts.Add(part);
				}
				else
				{
					contents.Add(new JsonObject
					{
						["role"] = "user",
						["parts"] = new JsonArray(part)
					});
				}
				break;
			}
			default:
				contents.Add(new JsonObject
				{
					["role"] = "user",
					["parts"] = new JsonArray(new JsonObject { ["text"] = text })
				});
				break;
			}
		}
		JsonObject generation = new JsonObject
		{
			["maxOutputTokens"] = 1024,
			["temperature"] = 0.5
		};
		string bare = (model.StartsWith("google/", StringComparison.Ordinal) ? model.Substring(7) : model);
		// Gemini 3 and 4 think before answering; for a voice assistant "low" keeps the first word quick.
		// Flash-Lite already defaults to minimal thinking, and 2.x models use a token budget instead.
		if ((bare.StartsWith("gemini-3", StringComparison.Ordinal) || bare.StartsWith("gemini-4", StringComparison.Ordinal)) && !bare.Contains("flash-lite", StringComparison.Ordinal))
		{
			generation["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = "low" };
		}
		JsonObject body = new JsonObject
		{
			["contents"] = contents,
			["generationConfig"] = generation
		};
		if (system.Length > 0)
		{
			body["systemInstruction"] = new JsonObject
			{
				["parts"] = new JsonArray(new JsonObject { ["text"] = system.ToString() })
			};
		}
		if (functions.Count > 0)
		{
			JsonArray declarations = new JsonArray();
			foreach (JsonObject function in functions)
			{
				JsonObject declaration = new JsonObject
				{
					["name"] = Str(function["name"]) ?? "",
					["description"] = Str(function["description"]) ?? ""
				};
				if (function["parameters"] is JsonObject parameters && parameters["properties"] is JsonObject properties && properties.Count > 0)
				{
					declaration["parameters"] = VertexSchema(parameters);
				}
				declarations.Add(declaration);
			}
			body["tools"] = new JsonArray(new JsonObject { ["functionDeclarations"] = declarations });
		}
		return body;
	}

	private static readonly HashSet<string> SchemaKeys = new HashSet<string>(StringComparer.Ordinal) { "type", "description", "properties", "required", "items", "enum", "format", "nullable", "minimum", "maximum", "minItems", "maxItems" };

	/// <summary>A JSON schema cut down to the OpenAPI subset Gemini's function declarations accept.</summary>
	internal static JsonObject VertexSchema(JsonObject schema)
	{
		JsonObject result = new JsonObject();
		foreach (KeyValuePair<string, JsonNode?> pair in schema)
		{
			if (!SchemaKeys.Contains(pair.Key) || pair.Value == null)
			{
				continue;
			}
			if (pair.Key == "properties" && pair.Value is JsonObject properties)
			{
				JsonObject cleaned = new JsonObject();
				foreach (KeyValuePair<string, JsonNode?> property in properties)
				{
					if (property.Value is JsonObject inner)
					{
						cleaned[property.Key] = VertexSchema(inner);
					}
				}
				result["properties"] = cleaned;
			}
			else if (pair.Key == "items" && pair.Value is JsonObject items)
			{
				result["items"] = VertexSchema(items);
			}
			else if (pair.Key == "type" && pair.Value is JsonArray types)
			{
				// ["string", "null"] → "string" + nullable.
				string? first = types.Select((JsonNode? n) => Str(n)).FirstOrDefault((string? s) => s != null && s != "null");
				result["type"] = first ?? "string";
				if (types.Any((JsonNode? n) => Str(n) == "null"))
				{
					result["nullable"] = true;
				}
			}
			else
			{
				result[pair.Key] = pair.Value.DeepClone();
			}
		}
		return result;
	}

	private async Task<TurnResult> VertexTurn(LlmTarget t, List<JsonObject> messages, List<JsonObject> functions, Action<string> onText, CancellationToken cancel)
	{
		JsonObject body = VertexBody(messages, functions, ModelOf(t));
		using HttpRequestMessage request = await Request(t, VertexPath(t), body, cancel).ConfigureAwait(continueOnCapturedContext: false);
		using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(continueOnCapturedContext: false);
		if (!response.IsSuccessStatusCode)
		{
			string error = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
			throw new LlmException(Describe((int)response.StatusCode, VertexError(error)), (int)response.StatusCode == 400 && functions.Count > 0 && (error.Contains("function", StringComparison.OrdinalIgnoreCase) || error.Contains("tool", StringComparison.OrdinalIgnoreCase)));
		}
		StringBuilder text = new StringBuilder();
		JsonArray raw = new JsonArray();
		List<(string, string, JsonObject)> calls = new List<(string, string, JsonObject)>();
		await using Stream stream = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
		using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
		while (true)
		{
			string? line = await reader.ReadLineAsync(cancel).ConfigureAwait(continueOnCapturedContext: false);
			if (line == null)
			{
				break;
			}
			if (!line.StartsWith("data:", StringComparison.Ordinal))
			{
				continue;
			}
			JsonNode? chunk;
			try
			{
				chunk = JsonNode.Parse(line.Substring(5).Trim());
			}
			catch (JsonException)
			{
				continue;
			}
			if (chunk?["error"] != null)
			{
				throw new LlmException(Describe((int)(chunk["error"]?["code"]?.GetValue<double>() ?? 500.0), chunk.ToJsonString()));
			}
			if (!(chunk?["candidates"]?[0]?["content"]?["parts"] is JsonArray parts))
			{
				continue;
			}
			foreach (JsonNode? part in parts)
			{
				if (!(part is JsonObject obj))
				{
					continue;
				}
				raw.Add(obj.DeepClone());
				if (obj["thought"] is JsonValue thought && thought.GetValueKind() == JsonValueKind.True)
				{
					continue;
				}
				string? piece = Str(obj["text"]);
				if (!string.IsNullOrEmpty(piece))
				{
					text.Append(piece);
					onText(piece);
				}
				if (obj["functionCall"] is JsonObject call)
				{
					JsonObject args = ((call["args"] is JsonObject a) ? ((JsonObject)a.DeepClone()) : new JsonObject());
					string id = Str(call["id"]) ?? ("call_" + calls.Count);
					calls.Add((id, Str(call["name"]) ?? "", args));
				}
			}
		}
		return new TurnResult(text.ToString(), calls, (calls.Count > 0) ? raw : null);
	}

	/// <summary>Google wraps errors as a one-element array; unwrap it so <see cref="Describe"/> finds the message.</summary>
	private static string VertexError(string body)
	{
		try
		{
			if (JsonNode.Parse(body) is JsonArray array && array.Count > 0 && array[0] is JsonObject first)
			{
				return first.ToJsonString();
			}
		}
		catch (JsonException)
		{
		}
		return body;
	}

	private static string? Str(JsonNode? node)
	{
		if (node == null || node.GetValueKind() != JsonValueKind.String)
		{
			return null;
		}
		return node.GetValue<string>();
	}

	/// <summary>A short, sendable "is the key right" request. Returns null when it worked, else what went wrong.</summary>
	public async Task<string?> Check(LlmTarget t, CancellationToken cancel)
	{
		try
		{
			List<JsonObject> messages = new List<JsonObject>
			{
				new JsonObject
				{
					["role"] = "user",
					["content"] = "Ответь одним словом: да"
				}
			};
			string text = await Chat(t, messages, new List<JsonObject>(), delegate
			{
			}, (string _, JsonObject _) => Task.FromResult(""), cancel).ConfigureAwait(continueOnCapturedContext: false);
			return (text.Trim().Length > 0) ? null : "empty answer";
		}
		catch (LlmException ex)
		{
			return ex.Message;
		}
		catch (HttpRequestException ex2)
		{
			return ex2.Message;
		}
		catch (TaskCanceledException)
		{
			return "timed out";
		}
	}

	/// <summary>Models a local Ollama has pulled, for the model picker.</summary>
	public async Task<IReadOnlyList<string>> OllamaModels(CancellationToken cancel)
	{
		try
		{
			using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancel);
			cts.CancelAfter(2500);
			JsonNode? jsonNode = JsonNode.Parse(await _http.GetStringAsync("http://localhost:11434/api/tags", cts.Token).ConfigureAwait(continueOnCapturedContext: false));
			if (jsonNode?["models"] is JsonArray source)
			{
				return (from m in source
					select Str(m?["name"]) into n
					where n != null
					select n).Cast<string>().ToArray();
			}
		}
		catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
		{
		}
		return Array.Empty<string>();
	}

	private static string Describe(int status, string body)
	{
		string text = body;
		try
		{
			JsonNode? jsonNode = JsonNode.Parse(body);
			text = Str(jsonNode?["error"]?["message"]) ?? Str(jsonNode?["error"]) ?? Str(jsonNode?["message"]) ?? body;
		}
		catch (JsonException)
		{
		}
		if (text.Length > 200)
		{
			text = text.Substring(0, 200) + "…";
		}
		return status switch
		{
			401 => "401: the key was not accepted. " + text,
			403 => "403: access denied (region or permissions). " + text,
			404 => "404: model or address not found. " + text,
			429 => "429: rate limit or out of credit. " + text,
			_ => status + ": " + text,
		};
	}

	public void Dispose()
	{
		_http.Dispose();
	}
}

internal sealed class LlmException : Exception
{
	public bool ToolsRejected { get; }

	public LlmException(string message, bool toolsRejected = false)
		: base(message)
	{
		ToolsRejected = toolsRejected;
	}
}
