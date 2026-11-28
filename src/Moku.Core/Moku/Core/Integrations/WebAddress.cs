using System;
using System.Collections.Generic;

namespace Moku.Core.Integrations;

public static class WebAddress
{
	public static bool IsSaved(string url, IEnumerable<string> pinned, IEnumerable<string> builtIn)
	{
		(string, string, string)? tuple = Parse(url);
		if (tuple.HasValue)
		{
			(string, string, string) valueOrDefault = tuple.GetValueOrDefault();
			foreach (string item in builtIn)
			{
				tuple = Parse(item);
				if (tuple.HasValue && tuple.GetValueOrDefault().Item1 == valueOrDefault.Item1)
				{
					return true;
				}
			}
			foreach (string item2 in pinned)
			{
				tuple = Parse(item2);
				if (tuple.HasValue)
				{
					(string, string, string) valueOrDefault2 = tuple.GetValueOrDefault();
					(string, string, string) tuple2 = valueOrDefault2;
					(string, string, string) tuple3 = valueOrDefault;
					if (tuple2.Item1 == tuple3.Item1 && tuple2.Item2 == tuple3.Item2 && tuple2.Item3 == tuple3.Item3)
					{
						return true;
					}
				}
			}
			return false;
		}
		return false;
	}

	private static (string Host, string Path, string Query)? Parse(string url)
	{
		Uri result;
		bool flag = !Uri.TryCreate(url, UriKind.Absolute, out result);
		if (!flag)
		{
			string scheme = result.Scheme;
			bool flag2 = ((scheme == "http" || scheme == "https") ? true : false);
			flag = !flag2;
		}
		if (flag)
		{
			return null;
		}
		string text = result.Host.ToLowerInvariant();
		if (text.StartsWith("www.", StringComparison.Ordinal))
		{
			text = text.Substring(4);
		}
		string item = result.AbsolutePath.TrimEnd('/');
		return (text, item, result.Query);
	}
}
