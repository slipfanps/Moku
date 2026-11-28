using System;
using System.Collections.Generic;
using Moku.Core.Integrations;

namespace Moku.Services;

public sealed record ClipboardEntry(string Text, string Preview, DateTimeOffset At, bool Pinned = false, string? ImagePath = null, int Width = 0, int Height = 0, IReadOnlyList<string>? Files = null, IReadOnlyList<string>? Folders = null)
{
	public bool IsImage => ImagePath != null;

	public bool IsFiles
	{
		get
		{
			IReadOnlyList<string> files = Files;
			if (files != null)
			{
				return files.Count > 0;
			}
			return false;
		}
	}

	public string? PicturePath
	{
		get
		{
			string text = ImagePath;
			if (text == null)
			{
				IReadOnlyList<string> files = Files;
				if (files != null && files.Count == 1)
				{
					string text2 = files[0];
					if (ClipFilters.IsPicture(text2))
					{
						text = text2;
						goto IL_0030;
					}
				}
				return null;
			}
			goto IL_0030;
			IL_0030:
			return text;
		}
	}
}
