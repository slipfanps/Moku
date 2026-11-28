using System;

namespace Moku.Core.Integrations;

public readonly record struct NoticeLaunch(NoticeLaunchKind Kind, string AppUserModelId)
{
	public bool CanOpen => Kind != NoticeLaunchKind.None;

	public string ShellPath
	{
		get
		{
			if (!CanOpen)
			{
				return "";
			}
			return "shell:AppsFolder\\" + AppUserModelId;
		}
	}

	public const int MaxIdLength = 129;

	public const string SystemToastPrefix = "Windows.SystemToast.";

	public static readonly NoticeLaunch None = new NoticeLaunch(NoticeLaunchKind.None, "");

	private static readonly char[] Refused = new char[8] { '/', ':', '"', '<', '>', '|', '*', '?' };

	public static NoticeLaunch For(string? appUserModelId, string? packageFamilyName = null)
	{
		string text = (appUserModelId ?? "").Trim();
		if (!IsOpenable(text))
		{
			return None;
		}
		string text2 = (packageFamilyName ?? "").Trim();
		int num = text.IndexOf('!');
		return new NoticeLaunch((text2.Length > 0 || (num > 0 && num < text.Length - 1 && text.Substring(0, num).Contains('_') && !text.Contains('\\'))) ? NoticeLaunchKind.Packaged : NoticeLaunchKind.Desktop, text);
	}

	private static bool IsOpenable(string id)
	{
		if (id.Length == 0 || id.Length > 129)
		{
			return false;
		}
		if (id.StartsWith("Windows.SystemToast.", StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}
		if (id.IndexOfAny(Refused) >= 0 || id.Contains("..", StringComparison.Ordinal))
		{
			return false;
		}
		if (id[0] != '\\')
		{
			if (id[id.Length - 1] != '\\')
			{
				for (int i = 0; i < id.Length; i++)
				{
					if (char.IsControl(id[i]))
					{
						return false;
					}
				}
				return true;
			}
		}
		return false;
	}
}
