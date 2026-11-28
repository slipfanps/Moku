using System.Collections.Generic;

namespace Moku.Core.Deck;

public interface IDeckHost
{
	string PcName { get; }

	string AccentHex { get; }

	IReadOnlyList<DeckAction> Apps { get; }

	DeckStatus Status();

	void RunAction(string id);

	void MouseMove(int dx, int dy);

	void MouseClick(string button);

	void MousePress(string button);

	void MouseRelease(string button);

	void Scroll(int amount);

	void Type(string text);

	void SetVolume(double level);

	void Seek(double position);

	byte[]? Artwork();

	byte[]? AppIcon(string id);

	IReadOnlyList<DeckAppChoice> AppChoices();

	byte[]? ChoiceIcon(string id);

	void AddApp(string id);

	void RemoveApp(string id);
}
