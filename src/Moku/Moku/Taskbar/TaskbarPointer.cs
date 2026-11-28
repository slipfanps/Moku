using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SkiaSharp;

namespace Moku.Taskbar;

public readonly record struct TaskbarPointer
{
	public int Hover { get; init; }

	public int Pressed { get; init; }

	public string? Label { get; init; }

	public float LabelX { get; init; }

	// The slot being dragged: drawn lifted at its Moved place, or not at all while it has no Moved place (it is
	// leaving the bar).
	public int Dragged { get; init; }

	// Where slots are drawn instead of their arranged place, from the left of the content: the dragged one under the
	// pointer, the rest sliding aside or back.
	public IReadOnlyDictionary<int, float>? Moved { get; init; }

	// How far the dragged icon is lifted above its place, in dip, and how much larger it is drawn (1 at rest).
	public float DragLift { get; init; }

	public float DragScale { get; init; }

	// Letting go removes the dragged icon from the bar: it is drawn faded, with DragHint beside it.
	public bool DragRemoves { get; init; }

	public string? DragHint { get; init; }

	// A slot the dragged icon would drop onto (the "•••" taking a tray icon), lit while it is over it.
	public int DropOn { get; init; }

	// A removed icon's puff of smoke: where (in stage dip) and how far it has gone, 0 to 1; below 0 for none.
	public SKPoint PoofAt { get; init; }

	public float Poof { get; init; }

	public static readonly TaskbarPointer None = new TaskbarPointer(-1, -1, null, 0f);

	public TaskbarPointer(int Hover, int Pressed, string? Label, float LabelX)
	{
		Moved = null;
		this.Hover = Hover;
		this.Pressed = Pressed;
		this.Label = Label;
		this.LabelX = LabelX;
		Dragged = -1;
		DragLift = 0f;
		DragScale = 1f;
		DragRemoves = false;
		DragHint = null;
		DropOn = -1;
		PoofAt = default(SKPoint);
		Poof = -1f;
	}

	[CompilerGenerated]
	public void Deconstruct(out int Hover, out int Pressed, out string? Label, out float LabelX)
	{
		Hover = this.Hover;
		Pressed = this.Pressed;
		Label = this.Label;
		LabelX = this.LabelX;
	}
}
