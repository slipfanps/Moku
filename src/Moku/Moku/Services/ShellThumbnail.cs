using System;
using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace Moku.Services;

internal static class ShellThumbnail
{
	[ComImport]
	[Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IShellItemImageFactory
	{
		[PreserveSig]
		int GetImage(Size size, int flags, out nint bitmap);
	}

	private struct Size
	{
		public int Width;

		public int Height;
	}

	private struct BitmapInfo
	{
		public int Type;

		public int Width;

		public int Height;

		public int WidthBytes;

		public ushort Planes;

		public ushort BitsPixel;

		public nint Bits;
	}

	private struct BitmapInfoHeader
	{
		public int Size;

		public int Width;

		public int Height;

		public ushort Planes;

		public ushort BitCount;

		public int Compression;

		public int SizeImage;

		public int XPelsPerMeter;

		public int YPelsPerMeter;

		public int ClrUsed;

		public int ClrImportant;
	}

	private const int SIIGBF_BIGGERSIZEOK = 1;

	private const int SIIGBF_ICONONLY = 4;

	private const int SIIGBF_THUMBNAILONLY = 8;

	private static readonly Guid ImageFactoryId = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");

	private const int IconOversample = 4;

	private const int MaxIconAsk = 256;

	[DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
	private static extern void SHCreateItemFromParsingName(string path, nint bindContext, [MarshalAs(UnmanagedType.LPStruct)] Guid id, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);

	[DllImport("gdi32.dll")]
	private static extern int GetObject(nint handle, int size, out BitmapInfo info);

	[DllImport("gdi32.dll")]
	private static extern int GetDIBits(nint dc, nint bitmap, uint start, uint lines, byte[] bits, ref BitmapInfoHeader info, uint usage);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint handle);

	[DllImport("user32.dll")]
	private static extern nint GetDC(nint window);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint window, nint dc);

	public static SKImage? Load(string path, int size, bool previewOnly = false)
	{
		return Load(path, size, size, previewOnly);
	}

	public static SKImage? Load(string path, int width, int height, bool previewOnly = false)
	{
		return Load(path, width, height, 1 | (previewOnly ? 8 : 0));
	}

	public static SKImage? LoadIcon(string path, int size)
	{
		return Load(path, size, size, 4, Math.Min(256, size * 4), sharp: true);
	}

	private static SKImage? Load(string path, int width, int height, int flags)
	{
		return Load(path, width, height, flags, Math.Max(width, height), sharp: false);
	}

	private static SKImage? Load(string path, int width, int height, int flags, int ask, bool sharp)
	{
		nint bitmap = 0;
		try
		{
			SHCreateItemFromParsingName(path, 0, ImageFactoryId, out IShellItemImageFactory factory);
			try
			{
				if (factory.GetImage(new Size
				{
					Width = ask,
					Height = ask
				}, flags, out bitmap) != 0 || bitmap == 0)
				{
					return null;
				}
			}
			finally
			{
				Marshal.ReleaseComObject(factory);
			}
			return ToImage(bitmap, width, height, sharp);
		}
		catch (Exception ex) when (((ex is COMException || ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is InvalidCastException) ? 1 : 0) != 0)
		{
			Log.Write("Thumbnail: " + ex.Message);
			return null;
		}
		finally
		{
			if (bitmap != 0)
			{
				DeleteObject(bitmap);
			}
		}
	}

	private static SKImage? ToImage(nint bitmap, int coverWidth, int coverHeight, bool sharp)
	{
		if (GetObject(bitmap, Marshal.SizeOf<BitmapInfo>(), out var info) == 0 || info.Width <= 0 || info.Height == 0)
		{
			return null;
		}
		int width = info.Width;
		int num = Math.Abs(info.Height);
		BitmapInfoHeader bitmapInfoHeader = default(BitmapInfoHeader);
		bitmapInfoHeader.Size = Marshal.SizeOf<BitmapInfoHeader>();
		bitmapInfoHeader.Width = width;
		bitmapInfoHeader.Height = -num;
		bitmapInfoHeader.Planes = 1;
		bitmapInfoHeader.BitCount = 32;
		BitmapInfoHeader info2 = bitmapInfoHeader;
		byte[] array = new byte[width * num * 4];
		nint dC = GetDC(0);
		try
		{
			if (GetDIBits(dC, bitmap, 0u, (uint)num, array, ref info2, 0u) == 0)
			{
				return null;
			}
		}
		finally
		{
			ReleaseDC(0, dC);
		}
		if (info.BitsPixel < 32 || AllTransparent(array))
		{
			for (int i = 3; i < array.Length; i += 4)
			{
				array[i] = byte.MaxValue;
			}
		}
		SKAlphaType alphaType = (StraightAlpha(array) ? SKAlphaType.Unpremul : SKAlphaType.Premul);
		SKImageInfo info3 = new SKImageInfo(width, num, SKColorType.Bgra8888, alphaType);
		SKSizeI sKSizeI = ImageScale.Cover(width, num, coverWidth, coverHeight);
		if (sKSizeI.Width >= width && sKSizeI.Height >= num)
		{
			sKSizeI = new SKSizeI(width, num);
		}
		SKSamplingOptions sampling = (sharp ? new SKSamplingOptions(SKCubicResampler.Mitchell) : new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
		GCHandle gCHandle = GCHandle.Alloc(array, GCHandleType.Pinned);
		try
		{
			using SKPixmap sKPixmap = new SKPixmap(info3, gCHandle.AddrOfPinnedObject(), width * 4);
			using SKBitmap sKBitmap = new SKBitmap(new SKImageInfo(sKSizeI.Width, sKSizeI.Height, SKColorType.Bgra8888, SKAlphaType.Premul));
			using SKPixmap dstPixmap = sKBitmap.PeekPixels();
			if (!sKPixmap.ScalePixels(dstPixmap, sampling))
			{
				return null;
			}
			return SKImage.FromBitmap(sKBitmap);
		}
		finally
		{
			gCHandle.Free();
		}
	}

	private static bool AllTransparent(byte[] pixels)
	{
		for (int i = 3; i < pixels.Length; i += 4)
		{
			if (pixels[i] != 0)
			{
				return false;
			}
		}
		return true;
	}

	private static bool StraightAlpha(byte[] pixels)
	{
		for (int i = 0; i < pixels.Length; i += 4)
		{
			if (Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2])) > pixels[i + 3])
			{
				return true;
			}
		}
		return false;
	}
}
