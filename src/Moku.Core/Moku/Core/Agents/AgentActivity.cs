using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Moku.Core.Agents;

public sealed record AgentActivity(IReadOnlyList<string> EditedFiles, int Commands, int Reads, int Searches, int WebLookups, int Other)
{
	public bool IsEmpty
	{
		get
		{
			if (EditedFiles.Count == 0 && Commands == 0 && Reads == 0 && Searches == 0 && WebLookups == 0)
			{
				return Other == 0;
			}
			return false;
		}
	}

	public static readonly AgentActivity None = new AgentActivity(Array.Empty<string>(), 0, 0, 0, 0, 0);

	[CompilerGenerated]
	private AgentActivity(AgentActivity original)
	{
		EditedFiles = original.EditedFiles;
		Commands = original.Commands;
		Reads = original.Reads;
		Searches = original.Searches;
		WebLookups = original.WebLookups;
		Other = original.Other;
	}
}
