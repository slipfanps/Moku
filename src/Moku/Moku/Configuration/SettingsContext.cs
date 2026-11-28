using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Moku.Core.Store;
using Moku.Core.Widgets;
using Moku.Scene;

namespace Moku.Configuration;

internal sealed record SettingsContext(bool IsPackaged, bool NotificationsAllowed, Func<bool> IsStartupEnabled, Func<bool, bool> SetStartup, int MonitorCount, Func<bool> HasFpsPermission, Func<bool> IsFpsGroupMember, Func<bool> GrantFpsPermission, Func<LicenseState> License, Func<string> StorePrice, Action BuyClicked, Action RateClicked, Func<WidgetTiles, Task<TilePicture?>>? WidgetPreview = null, Action? ClearDesktopWidgets = null, Func<IReadOnlyList<string>>? MediaApps = null, Func<IReadOnlyList<string>>? PrivacyApps = null, Func<bool>? IsVolumeFlyoutHidden = null);
