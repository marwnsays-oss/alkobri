using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AlKobri.Host;

public sealed class ScreenTileProvider : IDisposable
{
	private const int TileSize = 128;

	private Bitmap _frameBitmap;

	private ulong[] _prevTileHashes;

	private int _lastW;

	private int _lastH;

	private uint _frameCounter;

	private readonly ImageCodecInfo _jpegEncoder;

	private readonly EncoderParameters _jpegParams;

	public ScreenTileProvider()
	{
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Expected O, but got Unknown
		//IL_0031: Unknown result type (might be due to invalid IL or missing references)
		//IL_0037: Expected O, but got Unknown
		_jpegEncoder = FindJpegCodec();
		_jpegParams = new EncoderParameters(1);
		_jpegParams.Param[0] = new EncoderParameter(Encoder.Quality, 75L);
	}

	public ScreenFrameCaptureResult CaptureNext(bool forceKeyframe)
	{
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Expected O, but got Unknown
		Rectangle bounds = Screen.PrimaryScreen.Bounds;
		int width = bounds.Width;
		int height = bounds.Height;
		bool flag = width != _lastW || height != _lastH;
		if (_frameBitmap == null || flag)
		{
			if (_frameBitmap != null)
			{
				((Image)_frameBitmap).Dispose();
			}
			_frameBitmap = new Bitmap(width, height, (PixelFormat)137224);
			int num = (width + 128 - 1) / 128;
			int num2 = (height + 128 - 1) / 128;
			_prevTileHashes = new ulong[num * num2];
			_lastW = width;
			_lastH = height;
			forceKeyframe = true;
		}
		Graphics val = Graphics.FromImage((Image)(object)_frameBitmap);
		try
		{
			val.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size, (CopyPixelOperation)13369376);
			ushort num3 = 100;
			try
			{
				Graphics val2 = Graphics.FromHwnd(IntPtr.Zero);
				try
				{
					num3 = (ushort)Math.Round((double)val2.DpiX / 96.0 * 100.0);
				}
				finally
				{
					((IDisposable)val2)?.Dispose();
				}
			}
			catch
			{
			}
			List<ScreenTileRecord> changedTiles = ExtractDirtyTiles(forceKeyframe);
			Point position = Cursor.Position;
			int num4 = Math.Max(0, Math.Min(width - 1, position.X - bounds.X));
			int num5 = Math.Max(0, Math.Min(height - 1, position.Y - bounds.Y));
			_frameCounter++;
			ScreenFrameCaptureResult screenFrameCaptureResult = new ScreenFrameCaptureResult();
			screenFrameCaptureResult.FrameId = _frameCounter;
			screenFrameCaptureResult.OriginX = bounds.X;
			screenFrameCaptureResult.OriginY = bounds.Y;
			screenFrameCaptureResult.Width = (ushort)width;
			screenFrameCaptureResult.Height = (ushort)height;
			screenFrameCaptureResult.DpiPercent = (ushort)((num3 == 0) ? 100 : num3);
			screenFrameCaptureResult.CursorX = (ushort)num4;
			screenFrameCaptureResult.CursorY = (ushort)num5;
			screenFrameCaptureResult.DimensionsChanged = flag;
			screenFrameCaptureResult.ChangedTiles = changedTiles;
			return screenFrameCaptureResult;
		}
		finally
		{
			((IDisposable)val)?.Dispose();
		}
	}

	private List<ScreenTileRecord> ExtractDirtyTiles(bool forceAll)
	{
		List<ScreenTileRecord> list = new List<ScreenTileRecord>();
		int width = ((Image)_frameBitmap).Width;
		int height = ((Image)_frameBitmap).Height;
		int num = (width + 128 - 1) / 128;
		int num2 = (height + 128 - 1) / 128;
		BitmapData val = _frameBitmap.LockBits(new Rectangle(0, 0, width, height), (ImageLockMode)1, (PixelFormat)137224);
		List<Rectangle> list2 = new List<Rectangle>();
		try
		{
			int stride = val.Stride;
			byte[] rowBuf = new byte[384];
			for (int i = 0; i < num2; i++)
			{
				int num3 = i * 128;
				int num4 = Math.Min(128, height - num3);
				for (int j = 0; j < num; j++)
				{
					int num5 = j * 128;
					int num6 = Math.Min(128, width - num5);
					int num7 = i * num + j;
					ulong num8 = ComputeTileHash(val.Scan0, stride, num5, num3, num6, num4, rowBuf);
					if (forceAll || _prevTileHashes[num7] != num8)
					{
						_prevTileHashes[num7] = num8;
						list2.Add(new Rectangle(num5, num3, num6, num4));
					}
				}
			}
		}
		finally
		{
			_frameBitmap.UnlockBits(val);
		}
		for (int k = 0; k < list2.Count; k++)
		{
			Rectangle rectangle = list2[k];
			Bitmap val2 = _frameBitmap.Clone(rectangle, (PixelFormat)137224);
			try
			{
				using MemoryStream memoryStream = new MemoryStream();
				if (_jpegEncoder != null)
				{
					((Image)val2).Save((Stream)memoryStream, _jpegEncoder, _jpegParams);
				}
				else
				{
					((Image)val2).Save((Stream)memoryStream, ImageFormat.Png);
				}
				list.Add(new ScreenTileRecord
				{
					X = (ushort)rectangle.X,
					Y = (ushort)rectangle.Y,
					W = (ushort)rectangle.Width,
					H = (ushort)rectangle.Height,
					ImageBytes = memoryStream.ToArray()
				});
			}
			finally
			{
				((IDisposable)val2)?.Dispose();
			}
		}
		return list;
	}

	private static ulong ComputeTileHash(IntPtr scan0, int stride, int x, int y, int tw, int th, byte[] rowBuf)
	{
		ulong num = 14695981039346656037uL;
		int num2 = tw * 3;
		for (int i = 0; i < th; i += 2)
		{
			IntPtr source = new IntPtr(scan0.ToInt64() + (long)(y + i) * (long)stride + x * 3);
			Marshal.Copy(source, rowBuf, 0, num2);
			for (int j = 0; j < num2; j += 3)
			{
				num ^= rowBuf[j];
				num *= 1099511628211L;
				num ^= rowBuf[j + 1];
				num *= 1099511628211L;
				num ^= rowBuf[j + 2];
				num *= 1099511628211L;
			}
		}
		return num;
	}

	private static ImageCodecInfo FindJpegCodec()
	{
		ImageCodecInfo[] imageEncoders = ImageCodecInfo.GetImageEncoders();
		for (int i = 0; i < imageEncoders.Length; i++)
		{
			if (string.Equals(imageEncoders[i].MimeType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
			{
				return imageEncoders[i];
			}
		}
		return null;
	}

	public void Dispose()
	{
		if (_frameBitmap != null)
		{
			((Image)_frameBitmap).Dispose();
			_frameBitmap = null;
		}
		if (_jpegParams != null)
		{
			_jpegParams.Dispose();
		}
	}
}
