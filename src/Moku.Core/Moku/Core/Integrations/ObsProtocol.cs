using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Moku.Core.Integrations;

public static class ObsProtocol
{
	public readonly record struct Hello(string? Challenge, string? Salt);

	public const int OutputsAndScenes = 68;

	public static string Authentication(string password, string salt, string challenge)
	{
		string text = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + salt)));
		return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text + challenge)));
	}

	public static string Identify(string? authentication)
	{
		string value = ((authentication == null) ? "" : (",\"authentication\":\"" + authentication + "\""));
		return $"{{\"op\":1,\"d\":{{\"rpcVersion\":1,\"eventSubscriptions\":{68}{value}}}}}";
	}

	public static string Request(string type, string id)
	{
		return $"{{\"op\":6,\"d\":{{\"requestType\":\"{type}\",\"requestId\":\"{id}\"}}}}";
	}

	public static Hello? ParseHello(string json)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.GetProperty("op").GetInt32() != 0)
			{
				return null;
			}
			if (!rootElement.GetProperty("d").TryGetProperty("authentication", out var value))
			{
				return new Hello(null, null);
			}
			return new Hello(value.GetProperty("challenge").GetString(), value.GetProperty("salt").GetString());
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static bool IsIdentified(string json)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			return jsonDocument.RootElement.GetProperty("op").GetInt32() == 2;
		}
		catch (JsonException)
		{
			return false;
		}
	}

	public static ObsState Apply(ObsState state, string json, double now)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json);
			JsonElement rootElement = jsonDocument.RootElement;
			int @int = rootElement.GetProperty("op").GetInt32();
			JsonElement property = rootElement.GetProperty("d");
			return @int switch
			{
				5 => ApplyEvent(state, property, now), 
				7 => ApplyResponse(state, property, now), 
				_ => state, 
			};
		}
		catch (Exception ex) when (((ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException) ? 1 : 0) != 0)
		{
			return state;
		}
	}

	private static ObsState ApplyEvent(ObsState state, JsonElement d, double now)
	{
		string @string = d.GetProperty("eventType").GetString();
		JsonElement property = d.GetProperty("eventData");
		switch (@string)
		{
		case "RecordStateChanged":
		{
			bool boolean = property.GetProperty("outputActive").GetBoolean();
			return state with
			{
				Recording = boolean,
				RecordingSince = ((boolean && !state.Recording) ? now : state.RecordingSince)
			};
		}
		case "StreamStateChanged":
		{
			bool boolean2 = property.GetProperty("outputActive").GetBoolean();
			return state with
			{
				Streaming = boolean2,
				StreamingSince = ((boolean2 && !state.Streaming) ? now : state.StreamingSince)
			};
		}
		case "CurrentProgramSceneChanged":
			return state with
			{
				Scene = (property.GetProperty("sceneName").GetString() ?? "")
			};
		default:
			return state;
		}
	}

	private static ObsState ApplyResponse(ObsState state, JsonElement d, double now)
	{
		if (!d.TryGetProperty("responseData", out var value))
		{
			return state;
		}
		switch (d.GetProperty("requestType").GetString())
		{
		case "GetRecordStatus":
		{
			bool boolean = value.GetProperty("outputActive").GetBoolean();
			double num = now - value.GetProperty("outputDuration").GetDouble() / 1000.0;
			return state with
			{
				Recording = boolean,
				RecordingSince = (boolean ? num : state.RecordingSince)
			};
		}
		case "GetStreamStatus":
		{
			bool boolean2 = value.GetProperty("outputActive").GetBoolean();
			double num2 = now - value.GetProperty("outputDuration").GetDouble() / 1000.0;
			return state with
			{
				Streaming = boolean2,
				StreamingSince = (boolean2 ? num2 : state.StreamingSince)
			};
		}
		case "GetCurrentProgramScene":
			return state with
			{
				Scene = (value.GetProperty("currentProgramSceneName").GetString() ?? "")
			};
		default:
			return state;
		}
	}
}
