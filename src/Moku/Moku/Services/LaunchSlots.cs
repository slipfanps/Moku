using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Moku.Platform;
using SkiaSharp;

namespace Moku.Services;

internal sealed class LaunchSlots : IDisposable
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct SHFILEINFO
	{
		public nint hIcon;

		public int iIcon;

		public uint dwAttributes;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
		public string szDisplayName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
		public string szTypeName;
	}

	public const int Count = 6;

	private static readonly string[] Brands = new string[5] { "Microsoft ", "Windows ", "Google ", "Adobe ", "Mozilla " };

	private readonly Dictionary<string, LaunchSlot> _cache = new Dictionary<string, LaunchSlot>(StringComparer.OrdinalIgnoreCase);

	private const uint SHGFI_ICON = 256u;

	private const uint SHGFI_LARGEICON = 0u;

	public IReadOnlyList<LaunchSlot> Slots { get; private set; } = Enumerable.Repeat(LaunchSlot.Empty, 6).ToArray();

	public void Configure(IReadOnlyList<string> paths)
	{
		LaunchSlot[] slots = new LaunchSlot[6];
		for (int i = 0; i < 6; i++)
		{
			string text = ((i < paths.Count) ? paths[i].Trim() : "");
			slots[i] = ((text.Length == 0) ? LaunchSlot.Empty : Resolve(text));
		}
		Slots = slots;
		string[] array = _cache.Keys.Where((string k) => !slots.Any((LaunchSlot s) => string.Equals(s.Path, k, StringComparison.OrdinalIgnoreCase))).ToArray();
		foreach (string key in array)
		{
			_cache[key].Icon?.Dispose();
			_cache.Remove(key);
		}
	}

	public static bool Open(LaunchSlot slot)
	{
		if (slot.IsEmpty)
		{
			return false;
		}
		try
		{
			string workingDirectory = (InstalledApps.IsShellPath(slot.Path) ? "" : (Path.GetDirectoryName(slot.Path) ?? ""));
			Process.Start(new ProcessStartInfo(slot.Path)
			{
				UseShellExecute = true,
				WorkingDirectory = workingDirectory
			});
			return true;
		}
		catch (Exception ex)
		{
			Log.Write("Launch failed for " + slot.Path + ": " + ex.Message);
			return false;
		}
	}

	private LaunchSlot Resolve(string path)
	{
		if (_cache.TryGetValue(path, out LaunchSlot value))
		{
			return value;
		}
		LaunchSlot launchSlot = new LaunchSlot(path, LabelFor(path), IconFor(path));
		_cache[path] = launchSlot;
		return launchSlot;
	}

	public static string LabelFor(string path)
	{
		if (InstalledApps.IsShellPath(path))
		{
			return Shorten(InstalledApps.DisplayName(path) ?? "App");
		}
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path.TrimEnd('\\', '/'));
		if (path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				string text = (FileVersionInfo.GetVersionInfo(path).FileDescription ?? "").Trim();
				string[] brands = Brands;
				foreach (string text2 in brands)
				{
					if (text.StartsWith(text2, StringComparison.OrdinalIgnoreCase) && text.Length > text2.Length + 1)
					{
						text = text.Substring(text2.Length).Trim();
					}
				}
				int i = text.Length;
				if (i > 0 && i <= 24)
				{
					return text;
				}
			}
			catch (Exception)
			{
			}
		}
		if (fileNameWithoutExtension.Length <= 0)
		{
			return path;
		}
		return fileNameWithoutExtension;
	}

	private static string Shorten(string name)
	{
		string[] brands = Brands;
		foreach (string text in brands)
		{
			if (name.StartsWith(text, StringComparison.OrdinalIgnoreCase) && name.Length > text.Length + 1)
			{
				return name.Substring(text.Length).Trim();
			}
		}
		return name;
	}

	internal static SKImage? IconFor(string path)
	{
		SHFILEINFO info = default(SHFILEINFO);
		if (InstalledApps.IsShellPath(path))
		{
			info.hIcon = InstalledApps.IconHandle(path);
		}
		else if (SHGetFileInfo(path, 0u, ref info, (uint)Marshal.SizeOf<SHFILEINFO>(), 256u) == 0)
		{
			return null;
		}
		if (info.hIcon == 0)
		{
			return null;
		}
		try
		{
			using Icon icon = Icon.FromHandle(info.hIcon);
			using Bitmap bitmap = icon.ToBitmap();
			using MemoryStream memoryStream = new MemoryStream();
			bitmap.Save(memoryStream, ImageFormat.Png);
			memoryStream.Position = 0L;
			return SKImage.FromEncodedData(memoryStream);
		}
		catch (Exception ex)
		{
			Log.Write("No icon for " + path + ": " + ex.Message);
			return null;
		}
		finally
		{
			DestroyIcon(info.hIcon);
		}
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern nint SHGetFileInfo(string path, uint attributes, ref SHFILEINFO info, uint size, uint flags);

	[DllImport("user32.dll")]
	private static extern bool DestroyIcon(nint icon);

	public void Dispose()
	{
		foreach (LaunchSlot value in _cache.Values)
		{
			value.Icon?.Dispose();
		}
		_cache.Clear();
	}
}
