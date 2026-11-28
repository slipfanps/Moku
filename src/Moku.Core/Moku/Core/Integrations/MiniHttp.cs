using System;
using System.Collections.Generic;
using System.Text;

namespace Moku.Core.Integrations;

public static class MiniHttp
{
	public const int MaxHeadBytes = 16384;

	public static readonly byte[] HeadTerminator = "\r\n\r\n"u8.ToArray();

	public static HttpHead? ParseHead(string head)
	{
		string[] array = head.Split("\r\n");
		if (array.Length == 0)
		{
			return null;
		}
		string[] array2 = array[0].Split(' ');
		if (array2.Length != 3 || !array2[2].StartsWith("HTTP/1.", StringComparison.Ordinal))
		{
			return null;
		}
		string text = array2[0].ToUpperInvariant();
		bool flag;
		switch (text)
		{
		case "GET":
		case "POST":
		case "HEAD":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			return null;
		}
		string text2 = array2[1];
		if (!text2.StartsWith('/'))
		{
			return null;
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		for (int i = 1; i < array.Length; i++)
		{
			int num = array[i].IndexOf(':');
			if (num > 0)
			{
				dictionary[array[i].Substring(0, num).Trim().ToLowerInvariant()] = array[i].Substring(num + 1).Trim();
			}
		}
		int num2 = text2.IndexOf('?');
		string stringToUnescape = ((num2 < 0) ? text2 : text2.Substring(0, num2));
		string encoded = ((num2 < 0) ? "" : text2.Substring(num2 + 1));
		string path;
		try
		{
			path = Uri.UnescapeDataString(stringToUnescape);
		}
		catch (UriFormatException)
		{
			return null;
		}
		return new HttpHead(text, path, ParseForm(encoded), dictionary);
	}

	public static IReadOnlyDictionary<string, string> ParseForm(string encoded)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string[] array = encoded.Split('&', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			int num = text.IndexOf('=');
			string text2 = Decode((num < 0) ? text : text.Substring(0, num));
			string value = ((num < 0) ? "" : Decode(text.Substring(num + 1)));
			if (text2.Length > 0)
			{
				dictionary[text2] = value;
			}
		}
		return dictionary;
	}

	private static string Decode(string s)
	{
		try
		{
			return Uri.UnescapeDataString(s.Replace('+', ' '));
		}
		catch (UriFormatException)
		{
			return "";
		}
	}

	public static byte[] Response(int status, string contentType, ReadOnlySpan<byte> body, string extraHeaders = "")
	{
		string s = $"HTTP/1.1 {status} {Reason(status)}\r\nContent-Type: {contentType}\r\nContent-Length: {body.Length}\r\nConnection: close\r\nCache-Control: no-store\r\n{extraHeaders}\r\n";
		byte[] bytes = Encoding.ASCII.GetBytes(s);
		byte[] array = new byte[bytes.Length + body.Length];
		bytes.CopyTo(array, 0);
		body.CopyTo(array.AsSpan(bytes.Length));
		return array;
	}

	public static string Reason(int status)
	{
		return status switch
		{
			200 => "OK", 
			303 => "See Other", 
			400 => "Bad Request", 
			401 => "Unauthorized", 
			403 => "Forbidden", 
			404 => "Not Found", 
			405 => "Method Not Allowed", 
			409 => "Conflict", 
			415 => "Unsupported Media Type", 
			429 => "Too Many Requests", 
			413 => "Payload Too Large", 
			500 => "Internal Server Error", 
			_ => "Unknown", 
		};
	}
}
