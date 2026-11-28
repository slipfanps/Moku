using System.Linq;
using Moku.Scene;
using Xunit;

namespace Moku.Tests;

public class IslandTabRowTests
{
	private static readonly CardPanel[] Ten =
	{
		CardPanel.Media, CardPanel.Web, CardPanel.Notifications, CardPanel.Shelf, CardPanel.Clipboard,
		CardPanel.Widgets, CardPanel.Controls, CardPanel.Launcher, CardPanel.Deck, CardPanel.Call
	};

	[Fact]
	public void FoldedRowKeepsTheFirstTabsInOrder()
	{
		var shown = new CardPanel[Ten.Length];
		int count = IslandRenderer.FoldTabs(Ten, Ten.Length, CardPanel.Web, IslandRenderer.FoldedTabs, shown);
		Assert.Equal(new[] { CardPanel.Media, CardPanel.Web, CardPanel.Notifications, CardPanel.Shelf }, shown.Take(count));
	}

	[Fact]
	public void OpenTabBeyondTheFourthTakesTheLastPlace()
	{
		var shown = new CardPanel[Ten.Length];
		int count = IslandRenderer.FoldTabs(Ten, Ten.Length, CardPanel.Controls, IslandRenderer.FoldedTabs, shown);
		Assert.Equal(new[] { CardPanel.Media, CardPanel.Web, CardPanel.Notifications, CardPanel.Controls }, shown.Take(count));
	}

	[Fact]
	public void FewTabsAreAllShown()
	{
		var two = new[] { CardPanel.Shelf, CardPanel.Clipboard };
		var shown = new CardPanel[2];
		Assert.Equal(2, IslandRenderer.FoldTabs(two, 2, CardPanel.Clipboard, IslandRenderer.FoldedTabs, shown));
		Assert.Equal(0, IslandRenderer.FoldTabs(two, 0, CardPanel.Clipboard, IslandRenderer.FoldedTabs, shown));
	}

	[Fact]
	public void ChoosingATabOrClosingFoldsTheRowAgain()
	{
		var model = new IslandModel(IslandMetrics.Default);
		model.SetHovered(true);
		model.SnapToTargets();
		Assert.Equal(IslandMode.Expanded, model.Mode);

		model.ToggleTabs();
		Assert.True(model.TabsExpanded);
		model.SetPanel(CardPanel.Controls);
		Assert.False(model.TabsExpanded);

		model.ToggleTabs();
		model.SetHovered(false);
		Assert.False(model.TabsExpanded);
	}
}
