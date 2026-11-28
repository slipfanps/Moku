using Moku.Core.Input;
using Moku.Core.Widgets;
using Moku.Services;

namespace Moku.Scene;

public readonly record struct HudContent(HudKind Kind, VolumeSnapshot Volume, PowerSnapshot Power, BrightnessSnapshot Brightness, BluetoothDeviceInfo Device, NotificationItem? Notification, string Message = "", ScreenColor Color = default(ScreenColor), LockChange Lock = default(LockChange), int StackIndex = 0, int StackCount = 0);
