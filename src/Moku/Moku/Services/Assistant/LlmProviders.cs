using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Services.Assistant;

/// <summary>
/// An AI provider reachable through an OpenAI-compatible chat API. <see cref="Tint"/> colours the brow
/// while that provider thinks; the dot on the left of the brow uses it too.
/// </summary>
public sealed record LlmProvider(string Key, string Name, string NameRu, string BaseUrl, string DefaultModel, uint Tint, bool NeedsKey, string KeyHint, bool WorksFromRussia, string Dialect = "openai");

public static class LlmProviders
{
	/// <summary>The brow's colour for answers that never left the PC.</summary>
	public const uint LocalTint = 4294111988u;

	public static readonly IReadOnlyList<LlmProvider> All = new LlmProvider[8]
	{
		new LlmProvider("ollama", "Ollama (on this PC)", "Ollama (на этом ПК)", "http://localhost:11434/v1", "qwen2.5:3b", 4278879487u, NeedsKey: false, "", WorksFromRussia: true),
		new LlmProvider("yandex", "YandexGPT", "YandexGPT", "https://ai.api.cloud.yandex.net/v1", "yandexgpt-lite/latest", 4294922803u, NeedsKey: true, "API key of a Yandex Cloud service account; the folder id goes in the next field.", WorksFromRussia: true, "yandex"),
		new LlmProvider("gigachat", "GigaChat", "GigaChat", "https://gigachat.devices.sberbank.ru/api/v1", "GigaChat-2", 4280393784u, NeedsKey: true, "Authorization key from developers.sber.ru (the Base64 one).", WorksFromRussia: true, "gigachat"),
		new LlmProvider("openai", "OpenAI", "OpenAI", "https://api.openai.com/v1", "gpt-5-mini", 4279280511u, NeedsKey: true, "platform.openai.com → API keys.", WorksFromRussia: false),
		new LlmProvider("anthropic", "Anthropic (Claude)", "Anthropic (Claude)", "https://api.anthropic.com/v1", "claude-haiku-5-5", 4292441943u, NeedsKey: true, "console.anthropic.com → API keys.", WorksFromRussia: false),
		// gemini-2.5-flash is closed to new keys and routes to 3.5 Flash-Lite from 1 Dec 2026; Flash-Lite is the fastest.
		new LlmProvider("gemini", "Google Gemini", "Google Gemini", "https://generativelanguage.googleapis.com/v1beta/openai", "gemini-3.5-flash-lite", 4282549748u, NeedsKey: true, "aistudio.google.com → Get API key.", WorksFromRussia: false),
		// Gemini through Google Cloud (Gemini Enterprise Agent Platform, formerly Vertex AI): billed to the Cloud
		// account (trial credits work). Its OpenAI-compatible endpoint takes only OAuth tokens, so Moku speaks the
		// native generateContent API with the key in x-goog-api-key (LlmClient.VertexTurn).
		new LlmProvider("vertex", "Google Cloud (Gemini)", "Google Cloud (Gemini)", "https://aiplatform.googleapis.com/v1", "gemini-3.5-flash-lite", 4282549748u, NeedsKey: true, "console.cloud.google.com → Gemini Platform → API keys.", WorksFromRussia: false, "vertex"),
		new LlmProvider("openrouter", "OpenRouter", "OpenRouter", "https://openrouter.ai/api/v1", "google/gemini-2.5-flash", 4284770290u, NeedsKey: true, "openrouter.ai → Keys.", WorksFromRussia: true)
	};

	public static LlmProvider? Find(string key)
	{
		return All.FirstOrDefault((LlmProvider p) => string.Equals(p.Key, key, StringComparison.Ordinal));
	}

	public static uint TintOf(string key)
	{
		if (!(key == "local"))
		{
			return Find(key)?.Tint ?? LocalTint;
		}
		return LocalTint;
	}
}
