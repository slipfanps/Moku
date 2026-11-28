using System.Runtime.CompilerServices;

namespace Moku.Platform;

internal sealed record TrayMenuItem(int Id, string Text, bool Checked = false, bool Enabled = true)
{
	public bool IsSeparator => Text.Length == 0;

	public static readonly TrayMenuItem Separator = new TrayMenuItem(0, "");

	[CompilerGenerated]
	private TrayMenuItem(TrayMenuItem original)
	{
		Id = original.Id;
		Text = original.Text;
		Checked = original.Checked;
		Enabled = original.Enabled;
	}
}
