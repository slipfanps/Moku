using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moku.Localization;
using SkiaSharp;

namespace Moku.Services;

internal sealed class PhotoFrame : IDisposable
{
	private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30L);

	private const int MostFiles = 400;

	private const int LongSide = 520;

	private static readonly HashSet<string> Kinds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".jfif", ".jpe", ".png", ".webp", ".bmp", ".gif" };

	private readonly Action<Action> _onLoop;

	private readonly Random _random = new Random();

	private string? _setting;

	private string _folder = "";

	private string[] _files = Array.Empty<string>();

	private int _next;

	private DateTime _shownAt = DateTime.MinValue;

	private int _loading;

	private const FileAttributes RecallOnOpen = (FileAttributes)262144;

	private const FileAttributes RecallOnDataAccess = (FileAttributes)4194304;

	public SKImage? Image { get; private set; }

	public string? ImagePath { get; private set; }

	public string Status { get; private set; } = "";

	public PhotoFrame(Action<Action> onLoop)
	{
		_onLoop = onLoop;
	}

	public void Sync(bool shown, string folder)
	{
		if (!shown)
		{
			return;
		}
		if (!string.Equals(folder, _setting, StringComparison.Ordinal))
		{
			_setting = folder;
			_folder = ((folder.Length > 0) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
			_files = Array.Empty<string>();
			_shownAt = DateTime.MinValue;
		}
		if (!(DateTime.UtcNow - _shownAt < Interval) && Interlocked.Exchange(ref _loading, 1) != 1)
		{
			_shownAt = DateTime.UtcNow;
			string[] files = _files;
			string folderNow = _folder;
			Task.Run(delegate
			{
				Load(folderNow, files);
			});
		}
	}

	private void Load(string folder, string[] files)
	{
		try
		{
			if (files.Length == 0 || _next >= files.Length)
			{
				files = List(folder);
			}
			if (files.Length == 0)
			{
				string none = (Directory.Exists(folder) ? Loc.T("No pictures in this folder") : Loc.T("Folder not found"));
				_onLoop(delegate
				{
					if (SameFolder(folder))
					{
						_files = Array.Empty<string>();
						Status = none;
					}
				});
				return;
			}
			SKImage image = null;
			string path = "";
			for (int i = 0; i < 3; i++)
			{
				if (image != null)
				{
					break;
				}
				if (_next >= files.Length)
				{
					break;
				}
				path = files[_next++];
				image = Decode(path);
			}
			_onLoop(delegate
			{
				if (!SameFolder(folder))
				{
					image?.Dispose();
				}
				else
				{
					_files = files;
					if (image == null)
					{
						if (Image == null)
						{
							Status = Loc.T("Could not open the picture");
						}
					}
					else
					{
						SKImage? image2 = Image;
						Image = image;
						ImagePath = path;
						image2?.Dispose();
						Status = "";
					}
				}
			});
		}
		catch (Exception ex)
		{
			Log.Write("Photos: " + ex.Message);
		}
		finally
		{
			Interlocked.Exchange(ref _loading, 0);
		}
	}

	private bool SameFolder(string folder)
	{
		return string.Equals(folder, _folder, StringComparison.OrdinalIgnoreCase);
	}

	private string[] List(string folder)
	{
		if (!Directory.Exists(folder))
		{
			return Array.Empty<string>();
		}
		EnumerationOptions enumerationOptions = new EnumerationOptions
		{
			RecurseSubdirectories = true,
			IgnoreInaccessible = true,
			AttributesToSkip = (FileAttributes)4460550
		};
		string[] array = (from f in Directory.EnumerateFiles(folder, "*", enumerationOptions)
			where Kinds.Contains(Path.GetExtension(f))
			select f).Take(400).ToArray();
		_random.Shuffle(array);
		_next = 0;
		return array;
	}

	private static SKImage? Decode(string path)
	{
		try
		{
			using SKCodec sKCodec = SKCodec.Create(path);
			if (sKCodec == null)
			{
				return null;
			}
			using SKBitmap sKBitmap = ImageScale.Decode(sKCodec, 520);
			return (sKBitmap == null) ? null : Upright(sKBitmap, sKCodec.EncodedOrigin);
		}
		catch (Exception ex)
		{
			Log.Write("Photos: " + Path.GetFileName(path) + ": " + ex.Message);
			return null;
		}
	}

	private static SKImage Upright(SKBitmap bitmap, SKEncodedOrigin origin)
	{
		int num = origin switch
		{
			SKEncodedOrigin.RightTop => 90, 
			SKEncodedOrigin.BottomRight => 180, 
			SKEncodedOrigin.LeftBottom => 270, 
			_ => 0, 
		};
		if (num == 0)
		{
			return SKImage.FromBitmap(bitmap);
		}
		bool flag = num != 180;
		SKImageInfo info = new SKImageInfo(flag ? bitmap.Height : bitmap.Width, flag ? bitmap.Width : bitmap.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
		using SKBitmap bitmap2 = new SKBitmap(info);
		using (SKCanvas sKCanvas = new SKCanvas(bitmap2))
		{
			sKCanvas.Translate((float)info.Width / 2f, (float)info.Height / 2f);
			sKCanvas.RotateDegrees(num);
			sKCanvas.Translate((float)(-bitmap.Width) / 2f, (float)(-bitmap.Height) / 2f);
			sKCanvas.DrawBitmap(bitmap, 0f, 0f);
		}
		return SKImage.FromBitmap(bitmap2);
	}

	public void Dispose()
	{
		Image?.Dispose();
		Image = null;
	}
}
