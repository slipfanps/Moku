using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Moku.Core.Media;

public sealed record LyricsQuery(LyricsQueryKind Kind, string Artist, string Title, string Album, string Form, string Match = "")
{
	public bool IsAskable
	{
		get
		{
			bool flag = Title.Length > 0;
			if (flag)
			{
				flag = Kind switch
				{
					LyricsQueryKind.Get => Artist.Length > 0, 
					LyricsQueryKind.Anywhere => Match.Length > 0, 
					_ => true, 
				};
			}
			return flag;
		}
	}

	internal string Identity => $"{Kind}|{Artist}|{Title}|{Album}".ToUpperInvariant();

	public string PathFor(TimeSpan duration)
	{
		switch (Kind)
		{
		case LyricsQueryKind.Get:
		{
			string text2 = "get?artist_name=" + E(Artist) + "&track_name=" + E(Title);
			if (Album.Length > 0)
			{
				text2 = text2 + "&album_name=" + E(Album);
			}
			if (duration > TimeSpan.Zero)
			{
				text2 = text2 + "&duration=" + ((int)Math.Round(duration.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
			}
			return text2;
		}
		case LyricsQueryKind.Search:
		{
			string text = "search?track_name=" + E(Title);
			if (Artist.Length > 0)
			{
				text = text + "&artist_name=" + E(Artist);
			}
			return text;
		}
		default:
			return "search?q=" + E(Title);
		}
		static string E(string s)
		{
			return Uri.EscapeDataString(s);
		}
	}

	[CompilerGenerated]
	private bool PrintMembers(StringBuilder builder)
	{
		RuntimeHelpers.EnsureSufficientExecutionStack();
		builder.Append("Kind = ");
		builder.Append(Kind.ToString());
		builder.Append(", Artist = ");
		builder.Append((object?)Artist);
		builder.Append(", Title = ");
		builder.Append((object?)Title);
		builder.Append(", Album = ");
		builder.Append((object?)Album);
		builder.Append(", Form = ");
		builder.Append((object?)Form);
		builder.Append(", Match = ");
		builder.Append((object?)Match);
		builder.Append(", IsAskable = ");
		builder.Append(IsAskable.ToString());
		return true;
	}
}
