using System;
using System.Collections.Generic;

namespace Moku.Core.Integrations;

public sealed record HttpHead(string Method, string Path, IReadOnlyDictionary<string, string> Query, IReadOnlyDictionary<string, string> Headers)
{
	public long ContentLength
	{
		get
		{
			if (!Headers.TryGetValue("content-length", out string value) || !long.TryParse(value, out var result))
			{
				return 0L;
			}
			return result;
		}
	}

	public string ContentType
	{
		get
		{
			if (!Headers.TryGetValue("content-type", out string value))
			{
				return "";
			}
			return value;
		}
	}

	public string? MultipartBoundary()
	{
		string contentType = ContentType;
		if (!contentType.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		int num = contentType.IndexOf("boundary=", StringComparison.OrdinalIgnoreCase);
		if (num < 0)
		{
			return null;
		}
		string text = contentType.Substring(num + 9).Trim();
		if (text.StartsWith('"'))
		{
			text = text.Trim('"');
		}
		int num2 = text.IndexOf(';');
		if (num2 >= 0)
		{
			text = text.Substring(0, num2).Trim();
		}
		if (text.Length <= 0 || text.Length > 70)
		{
			return null;
		}
		return text;
	}
}
