using System.Text.Json.Serialization;
using Moku.Core.Widgets;

namespace Moku;

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(AppRule))]
[JsonSerializable(typeof(HotkeyBinding))]
[JsonSerializable(typeof(WebPin))]
[JsonSerializable(typeof(Reminder))]
[JsonSerializable(typeof(TodoItem))]
[JsonSerializable(typeof(DesktopWidget))]
[JsonSerializable(typeof(RatingMemory))]
internal partial class SettingsJsonContext : JsonSerializerContext
{
}
