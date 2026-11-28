using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Moku.Core.Integrations;

public static class CaptureFiles
{
	public const string SnipPrefix = "Snip ";

	private static readonly string[] ImageExtensions = new string[6] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" };

	private static readonly string[] VideoExtensions = new string[4] { ".mp4", ".mkv", ".mov", ".webm" };

	public static CaptureKind? KindOf(string fileName, bool inRecordings)
	{
		string extension = Path.GetExtension(fileName);
		if (inRecordings)
		{
			if (!((ReadOnlySpan<string>)VideoExtensions).Contains(extension, (IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase))
			{
				return null;
			}
			return CaptureKind.Recording;
		}
		if (!((ReadOnlySpan<string>)ImageExtensions).Contains(extension, (IEqualityComparer<string>?)StringComparer.OrdinalIgnoreCase))
		{
			return null;
		}
		return fileName.StartsWith("Snip ", StringComparison.OrdinalIgnoreCase) ? CaptureKind.Snip : CaptureKind.Screenshot;
	}

	public static string SnipName(DateTime at)
	{
		return "Snip " + at.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture) + ".png";
	}

	public static IReadOnlyList<CaptureItem> Of(CaptureKind kind, IEnumerable<(string Path, DateTime Written)> files, int max)
	{
		List<CaptureItem> list = new List<CaptureItem>();
		list.AddRange(from f in (from f in files
				where KindOf(Path.GetFileName(f.Path), kind == CaptureKind.Recording) == kind
				orderby f.Written descending
				select f).Take(max)
			select new CaptureItem(f.Path, kind, f.Written));
		return new _003C_003Ez__ReadOnlyList<CaptureItem>(list);
	}
}
