using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Moku.Configuration;
using Moku.Core.Integrations;
using Moku.Platform;
using SkiaSharp;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Moku.Services;

internal sealed class ClipboardService : IDisposable
{
	private sealed record Picture(string Key, string Path, int Width, int Height);

	private sealed record Stored(string Text, DateTimeOffset At, bool Pinned, string? ImagePath = null, int Width = 0, int Height = 0, List<string>? Files = null, List<string>? Folders = null);

	private const int MaxTextLength = 20000;

	private const int PreviewLength = 80;

	private const int MaxPinned = 50;

	private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1L);

	private static readonly string[] ExcludeFormats = new string[2] { "ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore" };

	private readonly uint _canIncludeId = Win32.RegisterClipboardFormatW("CanIncludeInClipboardHistory");

	private const int MaxImageBytes = 60000000;

	private const string ImageKeyPrefix = "\u0001image:";

	private readonly uint _pngFormat = Win32.RegisterClipboardFormatW("PNG");

	private readonly uint _mimePngFormat = Win32.RegisterClipboardFormatW("image/png");

	private readonly List<ClipboardEntry> _entries = new List<ClipboardEntry>();

	private readonly uint[] _excludeIds;

	private readonly Timer _saveTimer;

	private readonly object _saveGate = new object();

	private IReadOnlyList<Stored>? _pendingSave;

	private OverlayWindow? _overlayWindow;
	private nint _window;

	private bool _ignoreNext;

	private volatile bool _enabled = true;

	private Action<Action>? _onLoop;

	private int _reading;

	private volatile bool _readAgain;

	private const int OpenAttempts = 10;

	private const int OpenRetryMs = 15;

	private const string FilesKeyPrefix = "\u0001files:";

	private const int BmpFileHeaderBytes = 14;

	private bool _seeded;

	private static string StoreFile => Path.Combine(AppPaths.DataDirectory, "clipboard.dat");

	private static string ImageFolder => Path.Combine(AppPaths.DataDirectory, "clipboard-images");

	public int Capacity { get; set; } = 12;

	public TimeSpan KeepFor { get; set; } = TimeSpan.FromHours(10);

	public bool Enabled
	{
		get
		{
			return _enabled;
		}
		set
		{
			if (_enabled == value)
			{
				return;
			}
			_enabled = value;
			if (!value)
			{
				_entries.Clear();
				this.Changed?.Invoke();
				ScheduleSave();
				if (!_seeded)
				{
					Task.Run((Action)DeleteImages);
				}
			}
		}
	}

	public IReadOnlyList<ClipboardEntry> Entries => _entries;

	public string? Current { get; private set; }

	private static ReadOnlySpan<byte> PngSignature => new byte[8] { 137, 80, 78, 71, 13, 10, 26, 10 };

	private static ReadOnlySpan<byte> PngEnd => "IEND"u8;

	private int PinnedCount => _entries.Count((ClipboardEntry e) => e.Pinned);

	public event Action? Changed;

	public event Action? Added;

	private void DeleteImages()
	{
		try
		{
			if (!Directory.Exists(ImageFolder))
			{
				return;
			}
			foreach (string item in Directory.EnumerateFiles(ImageFolder, "*.png"))
			{
				if (_enabled)
				{
					break;
				}
				try
				{
					File.Delete(item);
				}
				catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
				{
					Log.Write("Clipboard picture not deleted: " + ex.Message);
				}
			}
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Clipboard pictures not deleted: " + ex2.Message);
		}
	}

	public ClipboardService()
	{
		_excludeIds = ExcludeFormats.Select(Win32.RegisterClipboardFormatW).ToArray();
		_saveTimer = new Timer(delegate
		{
			Save();
		}, null, -1, -1);
	}

	public void Attach(OverlayWindow window, Action<Action> onLoop)
	{
		_overlayWindow = window;
		_onLoop = onLoop;
		_window = window.Handle;
		window.ClipboardChanged += OnClipboardChanged;
		if (!Win32.AddClipboardFormatListener(_window))
		{
			Log.Write("AddClipboardFormatListener failed");
		}
	}

	private void OnClipboardChanged()
	{
		if (_ignoreNext)
		{
			_ignoreNext = false;
			return;
		}
		if (Current != null)
		{
			Current = null;
			this.Changed?.Invoke();
		}
		if (_enabled && (Win32.IsClipboardFormatAvailable(13u) || HasImage() || Win32.IsClipboardFormatAvailable(15u)) && !_excludeIds.Any((uint id) => id != 0 && Win32.IsClipboardFormatAvailable(id)))
		{
			_readAgain = true;
			StartRead();
		}
	}

	private void StartRead()
	{
		if (Interlocked.CompareExchange(ref _reading, 1, 0) != 0)
		{
			return;
		}
		Task.Run(delegate
		{
			try
			{
				while (_readAgain)
				{
					_readAgain = false;
					List<string> files = ReadFiles();
					if (files != null)
					{
						List<string> folders = files.Where(Directory.Exists).ToList();
						Log.Write($"Clipboard: {files.Count} file(s) copied");
						_onLoop?.Invoke(delegate
						{
							RememberFiles(files, folders);
						});
					}
					else
					{
						string text = ReadText(_excludeIds, _canIncludeId);
						if (text != null && HasImage() && ClipFilters.TextOnlyNamesPicture(text))
						{
							Picture named = ReadImage();
							if ((object)named != null)
							{
								Action<Action> onLoop = _onLoop;
								if (onLoop != null)
								{
									Log.Write("Clipboard: a picture copied with its address");
									onLoop(delegate
									{
										RememberImage(named);
									});
									continue;
								}
							}
						}
						if (text != null)
						{
							_onLoop?.Invoke(delegate
							{
								Remember(text);
							});
						}
						else
						{
							Picture picture = ReadImage();
							if ((object)picture != null)
							{
								Log.Write("Clipboard: a picture copied");
								_onLoop?.Invoke(delegate
								{
									RememberImage(picture);
								});
							}
							else if (HasImage())
							{
								Log.Write("Clipboard: a picture was copied but could not be read");
							}
						}
					}
				}
			}
			catch (Exception ex)
			{
				Log.Write("Clipboard read failed: " + ex.Message);
			}
			finally
			{
				Interlocked.Exchange(ref _reading, 0);
				if (_readAgain)
				{
					StartRead();
				}
			}
		});
	}

	private static string? ReadText(uint[] excludeIds, uint canIncludeId)
	{
		bool flag = false;
		for (int i = 0; i < 10; i++)
		{
			if (flag = Win32.OpenClipboard(0))
			{
				break;
			}
			Thread.Sleep(15);
		}
		if (!flag)
		{
			return null;
		}
		try
		{
			if (Excluded(excludeIds, canIncludeId))
			{
				return null;
			}
			nint clipboardData = Win32.GetClipboardData(13u);
			if (clipboardData == 0)
			{
				return null;
			}
			nint num = Win32.GlobalLock(clipboardData);
			if (num == 0)
			{
				return null;
			}
			try
			{
				int len = (int)Math.Min((long)(Win32.GlobalSize(clipboardData) / 2), 20001L);
				string text = Marshal.PtrToStringUni(num, len);
				int num2 = text.IndexOf('\0');
				return (num2 >= 0) ? text.Substring(0, num2) : text;
			}
			finally
			{
				Win32.GlobalUnlock(clipboardData);
			}
		}
		finally
		{
			Win32.CloseClipboard();
		}
	}

	private static bool Excluded(uint[] excludeIds, uint canIncludeId)
	{
		if (excludeIds.Any((uint id) => id != 0 && Win32.IsClipboardFormatAvailable(id)))
		{
			return true;
		}
		if (canIncludeId == 0 || !Win32.IsClipboardFormatAvailable(canIncludeId))
		{
			return false;
		}
		nint clipboardData = Win32.GetClipboardData(canIncludeId);
		if (clipboardData == 0 || (long)Win32.GlobalSize(clipboardData) < 4L)
		{
			return false;
		}
		nint num = Win32.GlobalLock(clipboardData);
		if (num == 0)
		{
			return false;
		}
		try
		{
			return Marshal.ReadInt32(num) == 0;
		}
		finally
		{
			Win32.GlobalUnlock(clipboardData);
		}
	}

	private List<string>? ReadFiles()
	{
		if (!Win32.IsClipboardFormatAvailable(15u))
		{
			return null;
		}
		bool flag = false;
		for (int i = 0; i < 10; i++)
		{
			if (flag = Win32.OpenClipboard(0))
			{
				break;
			}
			Thread.Sleep(15);
		}
		if (!flag)
		{
			return null;
		}
		try
		{
			if (Excluded(_excludeIds, _canIncludeId))
			{
				return null;
			}
			nint clipboardData = Win32.GetClipboardData(15u);
			if (clipboardData == 0)
			{
				return null;
			}
			uint num = Math.Min(Win32.DragQueryFileW(clipboardData, uint.MaxValue, null, 0u), 50u);
			List<string> list = new List<string>();
			for (uint num2 = 0u; num2 < num; num2++)
			{
				uint num3 = Win32.DragQueryFileW(clipboardData, num2, null, 0u);
				if (num3 != 0)
				{
					char[] array = new char[num3 + 1];
					if (Win32.DragQueryFileW(clipboardData, num2, array, num3 + 1) != 0)
					{
						list.Add(new string(array, 0, (int)num3));
					}
				}
			}
			return (list.Count > 0) ? list : null;
		}
		finally
		{
			Win32.CloseClipboard();
		}
	}

	private void RememberFiles(List<string> paths, List<string> folders)
	{
		string key = "\u0001files:" + string.Join("|", paths);
		Current = key;
		if (_entries.Any((ClipboardEntry e) => e.Pinned && e.Text == key))
		{
			this.Changed?.Invoke();
			return;
		}
		_entries.RemoveAll((ClipboardEntry e) => e.Text == key);
		_entries.Insert(PinnedCount, new ClipboardEntry(key, FilesPreview(paths), DateTimeOffset.Now, Pinned: false, null, 0, 0, paths, folders));
		Trim();
		this.Changed?.Invoke();
		this.Added?.Invoke();
		ScheduleSave();
	}

	private static string FilesPreview(IReadOnlyList<string> paths)
	{
		if (paths.Count != 1)
		{
			return $"{paths.Count} files";
		}
		return Path.GetFileName(paths[0].TrimEnd('\\'));
	}

	private static void PutFiles(IReadOnlyList<string> paths)
	{
		StringCollection stringCollection = new StringCollection();
		foreach (string path in paths)
		{
			stringCollection.Add(path);
		}
		DataObject dataObject = new DataObject();
		dataObject.SetFileDropList(stringCollection);
		dataObject.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(1)));
		Clipboard.SetDataObject(dataObject, copy: true);
	}

	private bool HasImage()
	{
		if (!Win32.IsClipboardFormatAvailable(17u) && !Win32.IsClipboardFormatAvailable(8u))
		{
			return PngFormat() != 0;
		}
		return true;
	}

	private uint PngFormat()
	{
		if (_pngFormat == 0 || !Win32.IsClipboardFormatAvailable(_pngFormat))
		{
			if (_mimePngFormat == 0 || !Win32.IsClipboardFormatAvailable(_mimePngFormat))
			{
				return 0u;
			}
			return _mimePngFormat;
		}
		return _pngFormat;
	}

	private Picture? ReadImage()
	{
		byte[] array = null;
		byte[] array2 = null;
		bool flag = false;
		for (int i = 0; i < 10; i++)
		{
			if (flag = Win32.OpenClipboard(0))
			{
				break;
			}
			Thread.Sleep(15);
		}
		if (!flag)
		{
			return null;
		}
		try
		{
			if (Excluded(_excludeIds, _canIncludeId))
			{
				return null;
			}
			uint num = PngFormat();
			if (num != 0)
			{
				byte[] array3 = CopyGlobal(num);
				if (array3 != null && PngSize(array3).HasValue)
				{
					array = array3;
				}
			}
			if (array == null)
			{
				array2 = CopyGlobal(Win32.IsClipboardFormatAvailable(17u) ? 17u : 8u, 14);
			}
		}
		finally
		{
			Win32.CloseClipboard();
		}
		try
		{
			int width;
			int height;
			if (array != null)
			{
				(width, height) = PngSize(array).Value;
			}
			else
			{
				using SKBitmap sKBitmap = ((array2 != null) ? DecodeDib(array2) : null);
				array2 = null;
				if (sKBitmap == null || sKBitmap.Width <= 0 || sKBitmap.Height <= 0)
				{
					return null;
				}
				int width2 = sKBitmap.Width;
				height = sKBitmap.Height;
				width = width2;
				array = EncodePng(sKBitmap);
				if (array == null)
				{
					return null;
				}
			}
			string text = Convert.ToHexString(SHA256.HashData(array)).Substring(0, 20).ToLowerInvariant();
			Directory.CreateDirectory(ImageFolder);
			string path = Path.Combine(ImageFolder, text + ".png");
			if (!File.Exists(path))
			{
				File.WriteAllBytes(path, array);
			}
			return new Picture("\u0001image:" + text, path, width, height);
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException) ? 1 : 0) != 0)
		{
			Log.Write("Clipboard picture not kept: " + ex.Message);
			return null;
		}
	}

	private static byte[]? CopyGlobal(uint format, int room = 0)
	{
		nint clipboardData = Win32.GetClipboardData(format);
		if (clipboardData == 0)
		{
			return null;
		}
		long num = (long)Win32.GlobalSize(clipboardData);
		if (num <= 0 || num > 60000000)
		{
			return null;
		}
		nint num2 = Win32.GlobalLock(clipboardData);
		if (num2 == 0)
		{
			return null;
		}
		try
		{
			byte[] array = new byte[room + num];
			Marshal.Copy(num2, array, room, (int)num);
			return array;
		}
		finally
		{
			Win32.GlobalUnlock(clipboardData);
		}
	}

	private static (int Width, int Height)? PngSize(byte[] png)
	{
		if (png.Length < 45 || !((ReadOnlySpan<byte>)png.AsSpan(0, 8)).SequenceEqual(PngSignature) || !((ReadOnlySpan<byte>)png.AsSpan(12, 4)).SequenceEqual("IHDR"u8))
		{
			return null;
		}
		int num = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4));
		int num2 = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4));
		if (num <= 0 || num2 <= 0)
		{
			return null;
		}
		if (((ReadOnlySpan<byte>)png.AsSpan(Math.Max(0, png.Length - 64))).IndexOf(PngEnd) < 0)
		{
			return null;
		}
		return (num, num2);
	}

	private static SKBitmap? DecodeDib(byte[] file)
	{
		Span<byte> span = file.AsSpan(14);
		if (span.Length < 40)
		{
			return null;
		}
		int num = BitConverter.ToInt32(span.Slice(0));
		short num2 = BitConverter.ToInt16(span.Slice(14));
		int num3 = BitConverter.ToInt32(span.Slice(16));
		int num4 = BitConverter.ToInt32(span.Slice(32));
		int num5 = ((num3 == 3 && num == 40) ? 12 : 0);
		int num6 = ((num2 <= 8) ? (((num4 == 0) ? (1 << (int)num2) : num4) * 4) : (num4 * 4));
		int value = 14 + num + num5 + num6;
		file[0] = 66;
		file[1] = 77;
		BitConverter.TryWriteBytes(file.AsSpan(2), file.Length);
		BitConverter.TryWriteBytes(file.AsSpan(10), value);
		return SKBitmap.Decode(file);
	}

	private static byte[]? EncodePng(SKBitmap bitmap)
	{
		using SKData sKData = bitmap.Encode(SKEncodedImageFormat.Png, 100);
		return sKData?.ToArray();
	}

	private void RememberImage(Picture picture)
	{
		if (!_enabled)
		{
			Forget(new ClipboardEntry(picture.Key, "", DateTimeOffset.Now, Pinned: false, picture.Path));
			return;
		}
		Current = picture.Key;
		if (_entries.Any((ClipboardEntry e) => e.Pinned && e.Text == picture.Key))
		{
			this.Changed?.Invoke();
			return;
		}
		_entries.RemoveAll((ClipboardEntry e) => e.Text == picture.Key);
		_entries.Insert(PinnedCount, new ClipboardEntry(picture.Key, $"Image {picture.Width} × {picture.Height}", DateTimeOffset.Now, Pinned: false, picture.Path, picture.Width, picture.Height));
		Trim();
		this.Changed?.Invoke();
		this.Added?.Invoke();
		ScheduleSave();
	}

	private void Forget(ClipboardEntry entry)
	{
		string path = entry.ImagePath;
		if (path == null || _entries.Any((ClipboardEntry e) => e.ImagePath == path))
		{
			return;
		}
		try
		{
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			Log.Write("Clipboard picture not deleted: " + ex.Message);
		}
	}

	private bool Remember(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		if (text.Length > 20000)
		{
			text = text.Substring(0, 20000);
		}
		Current = text;
		if (_entries.Any((ClipboardEntry e) => e.Pinned && e.Text == text))
		{
			this.Changed?.Invoke();
			return true;
		}
		_entries.RemoveAll((ClipboardEntry e) => e.Text == text);
		_entries.Insert(PinnedCount, new ClipboardEntry(text, MakePreview(text), DateTimeOffset.Now));
		Trim();
		this.Changed?.Invoke();
		this.Added?.Invoke();
		ScheduleSave();
		return true;
	}

	private void Trim()
	{
		DateTimeOffset dateTimeOffset = DateTimeOffset.Now - KeepFor;
		int num = 0;
		for (int i = 0; i < _entries.Count; i++)
		{
			if (!_entries[i].Pinned && (_entries[i].At < dateTimeOffset || ++num > Capacity))
			{
				ClipboardEntry entry = _entries[i];
				_entries.RemoveAt(i);
				i--;
				Forget(entry);
			}
		}
	}

	public void Expire()
	{
		int count = _entries.Count;
		Trim();
		if (_entries.Count != count)
		{
			this.Changed?.Invoke();
			ScheduleSave();
		}
	}

	public bool Put(string text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		if (text.Length > 20000)
		{
			text = text.Substring(0, 20000);
		}
		try
		{
			_ignoreNext = true;
			Clipboard.SetText(text);
		}
		catch (Exception ex)
		{
			_ignoreNext = false;
			Log.Write("Clipboard write failed: " + ex.Message);
			return false;
		}
		return Remember(text);
	}

	public void Seed(params string[] texts)
	{
		_seeded = true;
		DateTimeOffset at = DateTimeOffset.Now;
		foreach (string text in texts)
		{
			if (!string.IsNullOrWhiteSpace(text))
			{
				_entries.Insert(0, new ClipboardEntry(text, MakePreview(text), at));
				at = at.AddSeconds(-40.0);
			}
		}
		while (_entries.Count > Capacity)
		{
			_entries.RemoveAt(_entries.Count - 1);
		}
		this.Changed?.Invoke();
	}

	public void SeedImage(string path, int width, int height)
	{
		_seeded = true;
		_entries.Insert(0, new ClipboardEntry("\u0001image:demo", $"Image {width} × {height}", DateTimeOffset.Now.AddSeconds(-20.0), Pinned: false, path, width, height));
		this.Changed?.Invoke();
	}

	public void SeedFiles(params string[] paths)
	{
		_seeded = true;
		_entries.Insert(0, new ClipboardEntry("\u0001files:" + string.Join("|", paths), FilesPreview(paths), DateTimeOffset.Now.AddSeconds(-10.0), Pinned: false, null, 0, 0, paths));
		this.Changed?.Invoke();
	}

	public bool Copy(int index)
	{
		if (index < 0 || index >= _entries.Count)
		{
			return false;
		}
		ClipboardEntry entry = _entries[index];
		IReadOnlyList<string> files = entry.Files;
		if (files != null && files.Count > 0)
		{
			Action<Action> onLoop = _onLoop;
			if (onLoop != null)
			{
				Task.Run(delegate
				{
					List<string> there = files.Where((string f) => File.Exists(f) || Directory.Exists(f)).ToList();
					onLoop(delegate
					{
						CopyFiles(entry, there);
					});
				});
				Current = entry.Text;
				this.Changed?.Invoke();
				return true;
			}
		}
		try
		{
			_ignoreNext = true;
			string imagePath = entry.ImagePath;
			if (imagePath != null)
			{
				PutPicture(imagePath);
			}
			else
			{
				IReadOnlyList<string> files2 = entry.Files;
				if (files2 != null && files2.Count > 0)
				{
					List<string> list = new List<string>();
					list.AddRange(files2.Where((string f) => File.Exists(f) || Directory.Exists(f)));
					PutFiles(new global::_003C_003Ez__ReadOnlyList<string>(list));
				}
				else
				{
					Clipboard.SetText(entry.Text);
				}
			}
		}
		catch (Exception ex)
		{
			_ignoreNext = false;
			Log.Write("Clipboard write failed: " + ex.Message);
			return false;
		}
		Current = entry.Text;
		this.Changed?.Invoke();
		return true;
	}

	private void CopyFiles(ClipboardEntry entry, List<string> there)
	{
		int num = _entries.IndexOf(entry);
		if (num < 0)
		{
			return;
		}
		if (there.Count == 0)
		{
			RemoveAt(num);
			if (Current == entry.Text)
			{
				Current = null;
				this.Changed?.Invoke();
			}
			return;
		}
		try
		{
			_ignoreNext = true;
			PutFiles(there);
		}
		catch (Exception ex)
		{
			_ignoreNext = false;
			Log.Write("Clipboard write failed: " + ex.Message);
			if (Current == entry.Text)
			{
				Current = null;
				this.Changed?.Invoke();
			}
		}
	}

	private static void PutPicture(string path)
	{
		byte[] buffer = File.ReadAllBytes(path);
		BitmapImage bitmapImage = new BitmapImage();
		bitmapImage.BeginInit();
		bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
		bitmapImage.StreamSource = new MemoryStream(buffer);
		bitmapImage.EndInit();
		bitmapImage.Freeze();
		DataObject dataObject = new DataObject();
		dataObject.SetImage(bitmapImage);
		dataObject.SetData("PNG", new MemoryStream(buffer));
		Clipboard.SetDataObject(dataObject, copy: true);
	}

	public static async Task<string?> TextInImage(string path)
	{
		_ = 4;
		try
		{
			OcrEngine engine = OcrEngine.TryCreateFromUserProfileLanguages();
			if ((object)engine == null)
			{
				return null;
			}
			using IRandomAccessStream stream = await (await StorageFile.GetFileFromPathAsync(path)).OpenAsync(FileAccessMode.Read);
			using SoftwareBitmap bitmap = await (await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream)).GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
			OcrResult ocrResult = await engine.RecognizeAsync(bitmap);
			string text = string.Join(Environment.NewLine, ocrResult.Lines.Select((OcrLine l) => l.Text)).Trim();
			return (text.Length > 0) ? text : null;
		}
		catch (Exception ex)
		{
			Log.Write("Text from picture failed: " + ex.Message);
			return null;
		}
	}

	public void TogglePin(int index)
	{
		if (index < 0 || index >= _entries.Count)
		{
			return;
		}
		ClipboardEntry clipboardEntry = _entries[index];
		_entries.RemoveAt(index);
		if (clipboardEntry.Pinned)
		{
			_entries.Insert(PinnedCount, clipboardEntry with
			{
				Pinned = false,
				At = DateTimeOffset.Now
			});
		}
		else
		{
			if (PinnedCount >= 50)
			{
				_entries.Insert(index, clipboardEntry);
				return;
			}
			_entries.Insert(0, clipboardEntry with
			{
				Pinned = true
			});
		}
		Trim();
		this.Changed?.Invoke();
		ScheduleSave();
	}

	public void RemoveAt(int index)
	{
		if (index >= 0 && index < _entries.Count)
		{
			ClipboardEntry entry = _entries[index];
			_entries.RemoveAt(index);
			Forget(entry);
			this.Changed?.Invoke();
			ScheduleSave();
		}
	}

	public void Clear()
	{
		List<ClipboardEntry> list = _entries.Where((ClipboardEntry e) => !e.Pinned).ToList();
		_entries.RemoveAll((ClipboardEntry e) => !e.Pinned);
		foreach (ClipboardEntry item in list)
		{
			Forget(item);
		}
		this.Changed?.Invoke();
		ScheduleSave();
	}

	public void Load()
	{
		try
		{
			if (!File.Exists(StoreFile))
			{
				return;
			}
			string text = Secret.Unprotect(File.ReadAllText(StoreFile));
			if (text.Length == 0)
			{
				return;
			}
			List<Stored>? source = JsonSerializer.Deserialize<List<Stored>>(text) ?? new List<Stored>();
			_entries.Clear();
			foreach (Stored item in source.Where((Stored s) => !string.IsNullOrWhiteSpace(s.Text)))
			{
				List<string> files = item.Files;
				if (files != null && files.Count > 0)
				{
					_entries.Add(new ClipboardEntry(item.Text, FilesPreview(files), item.At, item.Pinned, null, 0, 0, files, item.Folders));
					continue;
				}
				string imagePath = item.ImagePath;
				if (imagePath != null)
				{
					if (File.Exists(imagePath))
					{
						_entries.Add(new ClipboardEntry(item.Text, $"Image {item.Width} × {item.Height}", item.At, item.Pinned, imagePath, item.Width, item.Height));
					}
				}
				else
				{
					_entries.Add(new ClipboardEntry(item.Text, MakePreview(item.Text), item.At, item.Pinned));
				}
			}
			List<ClipboardEntry> collection = _entries.OrderByDescending((ClipboardEntry e) => e.Pinned).ToList();
			_entries.Clear();
			_entries.AddRange(collection);
			Trim();
			this.Changed?.Invoke();
		}
		catch (Exception ex)
		{
			Log.Write("Saved clipboard not read: " + ex.Message);
		}
	}

	private void ScheduleSave()
	{
		if (!_seeded)
		{
			Interlocked.Exchange(ref _pendingSave, _entries.Select((ClipboardEntry e) => new Stored(e.Text, e.At, e.Pinned, e.ImagePath, e.Width, e.Height, e.Files?.ToList(), e.Folders?.ToList())).ToList());
			_saveTimer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
		}
	}

	private void Save()
	{
		IReadOnlyList<Stored> readOnlyList = Interlocked.Exchange(ref _pendingSave, null);
		if (readOnlyList == null)
		{
			return;
		}
		lock (_saveGate)
		{
			try
			{
				if (readOnlyList.Count == 0)
				{
					if (File.Exists(StoreFile))
					{
						File.Delete(StoreFile);
					}
				}
				else
				{
					string text = StoreFile + ".tmp";
					File.WriteAllText(text, Secret.Protect(JsonSerializer.Serialize(readOnlyList)));
					File.Move(text, StoreFile, overwrite: true);
				}
			}
			catch (Exception ex)
			{
				Log.Write("Clipboard not saved: " + ex.Message);
			}
		}
	}

	private static string MakePreview(string text)
	{
		string text2 = text.Replace("\r", " ").Replace("\n", " ").Replace('\t', ' ')
			.Trim();
		while (text2.Contains("  "))
		{
			text2 = text2.Replace("  ", " ");
		}
		if (text2.Length <= 80)
		{
			return text2;
		}
		return text2.Substring(0, 80);
	}

	public void Dispose()
	{
		if (_overlayWindow != null)
		{
			_overlayWindow.ClipboardChanged -= OnClipboardChanged;
			_overlayWindow = null;
		}
		if (_window != 0)
		{
			Win32.RemoveClipboardFormatListener(_window);
			_window = 0;
		}
		_saveTimer.Dispose();
		Save();
	}
}
