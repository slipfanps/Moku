using System;
using System.Collections.Generic;
using System.Linq;

namespace Moku.Core.Agents;

public static class CustomAgents
{
	public const int MaxNameLength = 24;

	public const int MaxAgents = 8;

	public static bool IsValidName(string name)
	{
		string text = name.Trim();
		int length = text.Length;
		if (length > 0 && length <= 24)
		{
			return text.All(delegate(char c)
			{
				bool flag = char.IsLetterOrDigit(c);
				if (!flag)
				{
					bool flag2;
					switch (c)
					{
					case ' ':
					case '-':
					case '.':
					case '_':
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag = flag2;
				}
				return flag;
			});
		}
		return false;
	}

	public static string? Find(IReadOnlyList<string> names, string asked)
	{
		return names.FirstOrDefault((string n) => string.Equals(n, asked.Trim(), StringComparison.OrdinalIgnoreCase));
	}

	public static IReadOnlyList<string> Sanitize(IEnumerable<string?>? names)
	{
		if (names == null)
		{
			return Array.Empty<string>();
		}
		List<string> list = new List<string>(8);
		foreach (string name in names)
		{
			if (name == null || !IsValidName(name))
			{
				continue;
			}
			string text = name.Trim();
			if (Find(list, text) == null)
			{
				list.Add(text);
				if (list.Count == 8)
				{
					break;
				}
			}
		}
		return list;
	}

	public static string ReportUrl(string name, int port)
	{
		return $"http://127.0.0.1:{port}/agent?source=custom&name={Uri.EscapeDataString(name.Trim())}";
	}

	public static string Setup(string name, int port)
	{
		if (!IsValidName(name))
		{
			throw new ArgumentException("Not a valid agent name.", "name");
		}
		string value = ReportUrl(name, port);
		return $"# Moku: show \"{name.Trim()}\" on the island. Send one of these at each moment.\n# Events: start, thinking, working, waiting (it needs you), done, error, end.\n# Optional: detail (what it is doing), session (one id per run), cwd (its project folder).\n\n# cmd, PowerShell or bash (in a .bat file, write each % as %%):\ncurl.exe -s -m 2 \"{value}&event=working&detail=Running%20tests&session=run-1\"\ncurl.exe -s -m 2 \"{value}&event=waiting&detail=Approve%20the%20deploy%3F&session=run-1\"\ncurl.exe -s -m 2 \"{value}&event=done&session=run-1\"\n\n# PowerShell, as JSON:\nInvoke-RestMethod -Method Post -TimeoutSec 2 -Uri \"{value}\" -ContentType \"application/json; charset=utf-8\" -Body (@{"{"} event = \"working\"; detail = \"Running tests\"; session = \"run-1\"; cwd = (Get-Location).Path {"}"} | ConvertTo-Json)\n\n# A harness with Claude Code-style hooks: make this the hook's command; it forwards the hook JSON as is.\ncurl.exe -s -m 2 --data-binary \"@-\" \"{value}\"";
	}
}
