using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Moku.Core.Integrations;

public static class ExtensionManifest
{
	public static string? Name(string manifestJson, Func<string, string?> message)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(manifestJson, new JsonDocumentOptions
			{
				CommentHandling = JsonCommentHandling.Skip,
				AllowTrailingCommas = true
			});
			JsonElement value = jsonDocument.RootElement;
			if (value.ValueKind != JsonValueKind.Object)
			{
				return null;
			}
			if (!jsonDocument.RootElement.TryGetProperty("manifest_version", out value))
			{
				return null;
			}
			if (jsonDocument.RootElement.TryGetProperty("name", out var value2))
			{
				string @string = value2.GetString();
				if (@string != null && @string.Length > 0)
				{
					if (@string.StartsWith("__MSG_", StringComparison.Ordinal) && @string.EndsWith("__", StringComparison.Ordinal))
					{
						string text = @string;
						string text2 = message(text.Substring(6, text.Length - 2 - 6));
						if (text2 == null)
						{
							text = @string;
							text2 = text.Substring(6, text.Length - 2 - 6);
						}
						return text2;
					}
					return @string;
				}
			}
			return null;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static string? Popup(string manifestJson)
	{
		return Read(manifestJson, delegate(JsonElement root)
		{
			string[] array = new string[3] { "action", "browser_action", "page_action" };
			foreach (string propertyName in array)
			{
				if (root.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.Object && value.TryGetProperty("default_popup", out var value2))
				{
					string @string = value2.GetString();
					if (@string != null && @string.Length > 0)
					{
						return @string;
					}
				}
			}
			return (string?)null;
		});
	}

	public static string? OptionsPage(string manifestJson)
	{
		return Read(manifestJson, delegate(JsonElement root)
		{
			if (root.TryGetProperty("options_ui", out var value) && value.ValueKind == JsonValueKind.Object && value.TryGetProperty("page", out var value2))
			{
				string @string = value2.GetString();
				if (@string != null && @string.Length > 0)
				{
					return @string;
				}
			}
			if (root.TryGetProperty("options_page", out var value3))
			{
				string string2 = value3.GetString();
				if (string2 != null && string2.Length > 0)
				{
					return string2;
				}
			}
			return (string?)null;
		});
	}

	public static string? Icon(string manifestJson, int size = 32)
	{
		return Read(manifestJson, delegate(JsonElement root)
		{
			List<(int Size, string File)> sizes = new List<(int, string)>();
			if (root.TryGetProperty("icons", out var value))
			{
				Collect(value);
			}
			if (sizes.Count == 0)
			{
				string[] array = new string[3] { "action", "browser_action", "page_action" };
				foreach (string propertyName in array)
				{
					if (root.TryGetProperty(propertyName, out var value2) && value2.ValueKind == JsonValueKind.Object && value2.TryGetProperty("default_icon", out var value3))
					{
						Collect(value3);
					}
				}
			}
			if (sizes.Count == 0)
			{
				return (string?)null;
			}
			List<(int, string)> list = (from s in sizes
				where s.Size >= size
				orderby s.Size
				select s).ToList();
			(int, string) obj = ((list.Count > 0) ? list[0] : sizes.OrderByDescending<(int, string), int>(((int Size, string File) s) => s.Size).First());
			return obj.Item2.TrimStart('/');
			void Collect(JsonElement e)
			{
				if (e.ValueKind == JsonValueKind.String)
				{
					string? @string = e.GetString();
					if (@string != null && @string.Length > 0)
					{
						sizes.Add((size, @string));
						return;
					}
				}
				if (e.ValueKind == JsonValueKind.Object)
				{
					foreach (JsonProperty item in e.EnumerateObject())
					{
						if (int.TryParse(item.Name, out var result))
						{
							string? string2 = item.Value.GetString();
							if (string2 != null && string2.Length > 0)
							{
								sizes.Add((result, string2));
							}
						}
					}
				}
			}
		});
	}

	private static string? Read(string manifestJson, Func<JsonElement, string?> pick)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(manifestJson, new JsonDocumentOptions
			{
				CommentHandling = JsonCommentHandling.Skip,
				AllowTrailingCommas = true
			});
			return (jsonDocument.RootElement.ValueKind != JsonValueKind.Object) ? null : pick(jsonDocument.RootElement)?.TrimStart('/');
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static string DefaultLocale(string manifestJson)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(manifestJson, new JsonDocumentOptions
			{
				CommentHandling = JsonCommentHandling.Skip,
				AllowTrailingCommas = true
			});
			object result;
			if (jsonDocument.RootElement.TryGetProperty("default_locale", out var value))
			{
				string @string = value.GetString();
				if (@string != null && @string.Length > 0)
				{
					result = @string;
					goto IL_0054;
				}
			}
			result = "en";
			goto IL_0054;
			IL_0054:
			return (string)result;
		}
		catch (JsonException)
		{
			return "en";
		}
	}

	public static string? Message(string messagesJson, string key)
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(messagesJson, new JsonDocumentOptions
			{
				CommentHandling = JsonCommentHandling.Skip,
				AllowTrailingCommas = true
			});
			foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
			{
				if (string.Equals(item.Name, key, StringComparison.OrdinalIgnoreCase) && item.Value.TryGetProperty("message", out var value))
				{
					return value.GetString();
				}
			}
		}
		catch (JsonException)
		{
		}
		return null;
	}
}
