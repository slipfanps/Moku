using System.Collections.Generic;
using System.Text.Json.Nodes;
using Moku.Services.Assistant;
using Xunit;

namespace Moku.Tests;

/// <summary>Gemini through Google Cloud: the address, and the OpenAI-shaped history as a generateContent body.</summary>
public class AssistantVertexTests
{
	private static LlmTarget Target(string model = "", string project = "") => new LlmTarget(LlmProviders.Find("vertex")!, model, "key", project);

	[Fact]
	public void Provider_IsListed_WithTheFastestModel()
	{
		LlmProvider p = LlmProviders.Find("vertex")!;
		Assert.Equal("vertex", p.Dialect);
		Assert.True(p.NeedsKey);
		Assert.Equal("gemini-3.5-flash-lite", p.DefaultModel);
		Assert.Equal("gemini-3.5-flash-lite", LlmProviders.Find("gemini")!.DefaultModel);
	}

	[Fact]
	public void Path_IsProjectless_UnlessAProjectIsGiven()
	{
		Assert.Equal("/publishers/google/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse", LlmClient.VertexPath(Target()));
		Assert.Equal("/publishers/google/models/gemini-4-hydrogen:streamGenerateContent?alt=sse", LlmClient.VertexPath(Target("google/gemini-4-hydrogen")));
		Assert.Equal("/projects/my-proj/locations/global/publishers/google/models/gemini-3.5-flash-lite:streamGenerateContent?alt=sse", LlmClient.VertexPath(Target(project: " my-proj ")));
	}

	[Fact]
	public void Body_MovesSystemOut_AndMapsRoles()
	{
		List<JsonObject> messages = new List<JsonObject>
		{
			new JsonObject { ["role"] = "system", ["content"] = "Ты Моку." },
			new JsonObject { ["role"] = "user", ["content"] = "Привет" },
			new JsonObject { ["role"] = "assistant", ["content"] = "Привет!" },
			new JsonObject { ["role"] = "user", ["content"] = "Как дела?" }
		};
		JsonObject body = LlmClient.VertexBody(messages, new List<JsonObject>(), "gemini-3.5-flash-lite");
		Assert.Equal("Ты Моку.", body["systemInstruction"]!["parts"]![0]!["text"]!.GetValue<string>());
		JsonArray contents = (JsonArray)body["contents"]!;
		Assert.Equal(3, contents.Count);
		Assert.Equal("user", contents[0]!["role"]!.GetValue<string>());
		Assert.Equal("model", contents[1]!["role"]!.GetValue<string>());
		Assert.Equal("Как дела?", contents[2]!["parts"]![0]!["text"]!.GetValue<string>());
		// Flash-Lite keeps its own minimal thinking; no tools offered, none sent.
		Assert.Null(body["generationConfig"]!["thinkingConfig"]);
		Assert.Null(body["tools"]);
	}

	[Fact]
	public void Body_AsksGemini3And4ToThinkLittle()
	{
		List<JsonObject> one = new List<JsonObject> { new JsonObject { ["role"] = "user", ["content"] = "Hi" } };
		Assert.Equal("low", LlmClient.VertexBody(one, new List<JsonObject>(), "gemini-4-hydrogen")["generationConfig"]!["thinkingConfig"]!["thinkingLevel"]!.GetValue<string>());
		Assert.Equal("low", LlmClient.VertexBody(one, new List<JsonObject>(), "gemini-3.8-flash")["generationConfig"]!["thinkingConfig"]!["thinkingLevel"]!.GetValue<string>());
		Assert.Null(LlmClient.VertexBody(one, new List<JsonObject>(), "gemini-2.5-flash-lite")["generationConfig"]!["thinkingConfig"]);
	}

	[Fact]
	public void Body_ReplaysToolCalls_WithTheirRawParts_AndGroupsResults()
	{
		JsonArray raw = new JsonArray(
			new JsonObject { ["functionCall"] = new JsonObject { ["name"] = "open_app", ["args"] = new JsonObject { ["name"] = "telegram" } }, ["thoughtSignature"] = "sig1" },
			new JsonObject { ["functionCall"] = new JsonObject { ["name"] = "set_volume", ["args"] = new JsonObject { ["level"] = 30 } } });
		List<JsonObject> messages = new List<JsonObject>
		{
			new JsonObject { ["role"] = "user", ["content"] = "Открой телеграм и сделай потише" },
			new JsonObject
			{
				["role"] = "assistant",
				["content"] = null,
				["tool_calls"] = new JsonArray(
					new JsonObject { ["id"] = "call_0", ["type"] = "function", ["function"] = new JsonObject { ["name"] = "open_app", ["arguments"] = "{\"name\":\"telegram\"}" } },
					new JsonObject { ["id"] = "call_1", ["type"] = "function", ["function"] = new JsonObject { ["name"] = "set_volume", ["arguments"] = "{\"level\":30}" } }),
				[LlmClient.GeminiParts] = raw
			},
			new JsonObject { ["role"] = "tool", ["tool_call_id"] = "call_0", ["content"] = "Done: Telegram" },
			new JsonObject { ["role"] = "tool", ["tool_call_id"] = "call_1", ["content"] = "Done: 30%" }
		};
		JsonArray contents = (JsonArray)LlmClient.VertexBody(messages, new List<JsonObject>(), "gemini-3.5-flash-lite")["contents"]!;
		Assert.Equal(3, contents.Count);
		Assert.Equal("sig1", contents[1]!["parts"]![0]!["thoughtSignature"]!.GetValue<string>());
		JsonArray results = (JsonArray)contents[2]!["parts"]!;
		Assert.Equal(2, results.Count);
		Assert.Equal("open_app", results[0]!["functionResponse"]!["name"]!.GetValue<string>());
		Assert.Equal("set_volume", results[1]!["functionResponse"]!["name"]!.GetValue<string>());
		Assert.Equal("Done: 30%", results[1]!["functionResponse"]!["response"]!["result"]!.GetValue<string>());
	}

	[Fact]
	public void Body_WithoutRawParts_BuildsFunctionCalls()
	{
		List<JsonObject> messages = new List<JsonObject>
		{
			new JsonObject { ["role"] = "user", ["content"] = "Пауза" },
			new JsonObject
			{
				["role"] = "assistant",
				["content"] = "Ставлю на паузу.",
				["tool_calls"] = new JsonArray(new JsonObject { ["id"] = "x", ["type"] = "function", ["function"] = new JsonObject { ["name"] = "media", ["arguments"] = "not json" } })
			},
			new JsonObject { ["role"] = "tool", ["tool_call_id"] = "x", ["content"] = "ok" }
		};
		JsonArray contents = (JsonArray)LlmClient.VertexBody(messages, new List<JsonObject>(), "gemini-3.5-flash-lite")["contents"]!;
		JsonArray parts = (JsonArray)contents[1]!["parts"]!;
		Assert.Equal("Ставлю на паузу.", parts[0]!["text"]!.GetValue<string>());
		Assert.Equal("media", parts[1]!["functionCall"]!["name"]!.GetValue<string>());
		Assert.Empty((JsonObject)parts[1]!["functionCall"]!["args"]!);
	}

	[Fact]
	public void Tools_BecomeFunctionDeclarations_WithACleanSchema()
	{
		JsonObject function = new JsonObject
		{
			["name"] = "set_volume",
			["description"] = "Sets the volume",
			["parameters"] = new JsonObject
			{
				["type"] = "object",
				["additionalProperties"] = false,
				["$schema"] = "x",
				["properties"] = new JsonObject
				{
					["level"] = new JsonObject { ["type"] = new JsonArray("integer", "null"), ["minimum"] = 0, ["maximum"] = 100, ["default"] = 50 }
				},
				["required"] = new JsonArray("level")
			}
		};
		JsonObject empty = new JsonObject { ["name"] = "what_is_playing", ["description"] = "d", ["parameters"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() } };
		List<JsonObject> one = new List<JsonObject> { new JsonObject { ["role"] = "user", ["content"] = "Hi" } };
		JsonArray declarations = (JsonArray)LlmClient.VertexBody(one, new List<JsonObject> { function, empty }, "gemini-3.5-flash-lite")["tools"]![0]!["functionDeclarations"]!;
		JsonObject schema = (JsonObject)declarations[0]!["parameters"]!;
		Assert.False(schema.ContainsKey("additionalProperties"));
		Assert.False(schema.ContainsKey("$schema"));
		JsonObject level = (JsonObject)schema["properties"]!["level"]!;
		Assert.Equal("integer", level["type"]!.GetValue<string>());
		Assert.True(level["nullable"]!.GetValue<bool>());
		Assert.False(level.ContainsKey("default"));
		// A tool without parameters sends none (Gemini rejects an empty object schema).
		Assert.Null(declarations[1]!["parameters"]);
	}

	[Fact]
	public void Settings_StoreTheVertexKeySeparately()
	{
		AssistantSettings s = new AssistantSettings().WithStoredKey("vertex", "protected");
		Assert.Equal("protected", s.StoredKey("vertex"));
		Assert.Equal("", s.StoredKey("gemini"));
	}
}
