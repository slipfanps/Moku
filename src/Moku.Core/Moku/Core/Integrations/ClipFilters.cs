using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Moku.Core.Integrations;

public static class ClipFilters
{
	public static readonly IReadOnlyList<ClipFilter> Order = new _003C_003Ez__ReadOnlyArray<ClipFilter>(new ClipFilter[7]
	{
		ClipFilter.All,
		ClipFilter.Text,
		ClipFilter.Links,
		ClipFilter.Images,
		ClipFilter.Files,
		ClipFilter.Pinned,
		ClipFilter.Snippets
	});

	private const int NameLength = 24;

	private static readonly string[] Pictures = new string[19]
	{
		".png", ".jpg", ".jpeg", ".jfif", ".jpe", ".pjpeg", ".pjp", ".gif", ".webp", ".heic",
		".heif", ".bmp", ".dib", ".tif", ".tiff", ".svg", ".ico", ".avif", ".jxl"
	};

	public static bool Matches(ClipFilter filter, ClipType type, bool isImage, IReadOnlyList<string>? files, bool pinned)
	{
		bool flag = files != null && files.Count > 0;
		switch (filter)
		{
		case ClipFilter.All:
			return true;
		case ClipFilter.Text:
		{
			bool flag2 = !isImage && !flag;
			if (flag2)
			{
				bool flag3;
				switch (type)
				{
				case ClipType.Text:
				case ClipType.Colour:
				case ClipType.Code:
					flag3 = true;
					break;
				default:
					flag3 = false;
					break;
				}
				flag2 = flag3;
			}
			return flag2;
		}
		case ClipFilter.Links:
			return !isImage && !flag && type == ClipType.Link;
		case ClipFilter.Images:
			return isImage || (flag && files.All(IsPicture));
		case ClipFilter.Files:
			return flag || (!isImage && type == ClipType.Path);
		case ClipFilter.Pinned:
			return pinned;
		default:
			return false;
		}
	}

	public static bool TextOnlyNamesPicture(string text)
	{
		string text2 = text.Trim();
		if (text2.Length == 0)
		{
			return true;
		}
		if (text2.Length > 2048 || text2.Contains('\n') || text2.Contains(' '))
		{
			return false;
		}
		if (!text2.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !text2.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !text2.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) && !text2.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
		{
			return IsPicture(text2.Split('?', '#')[0]);
		}
		return true;
	}

	public static bool IsPicture(string path)
	{
		return Pictures.Any((string e) => path.EndsWith(e, StringComparison.OrdinalIgnoreCase));
	}

	public static string NameFor(string text)
	{
		string text2 = (from l in text.Split('\n')
			select l.Trim()).FirstOrDefault((string l) => l.Length > 0) ?? "";
		text2 = string.Join(' ', text2.Split(' ', StringSplitOptions.RemoveEmptyEntries));
		if (text2.Length > 24)
		{
			return text2.Substring(0, 23).TrimEnd() + "…";
		}
		return text2;
	}
}
