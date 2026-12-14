using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace AlKobri.Host
{
	internal enum IconKind
	{
		Star,
		Copy,
		Plus,
		Close,
		Wifi,
		Lock,
		Device,
		Folder,
		Screen,
		Sliders
	}

	/// <summary>Vector icons drawn with GDI+ so they never depend on an emoji font.</summary>
	internal static class Icons
	{
		public static void Draw(Graphics g, IconKind kind, RectangleF r, Color color, float weight)
		{
			SmoothingMode old = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen pen = new Pen(color, weight))
			using (SolidBrush brush = new SolidBrush(color))
			{
				pen.StartCap = LineCap.Round;
				pen.EndCap = LineCap.Round;
				pen.LineJoin = LineJoin.Round;
				float x = r.X;
				float y = r.Y;
				float w = r.Width;
				float h = r.Height;
				switch (kind)
				{
				case IconKind.Star:
				{
					// Four-point spark used as the product mark inside the logo tile.
					PointF[] pts = new PointF[8];
					for (int i = 0; i < 8; i++)
					{
						double ang = -Math.PI / 2.0 + (double)i * Math.PI / 4.0;
						float rad = (i % 2 == 0) ? 0.50f : 0.16f;
						pts[i] = new PointF(x + w * 0.5f + (float)Math.Cos(ang) * w * rad, y + h * 0.5f + (float)Math.Sin(ang) * h * rad);
					}
					g.FillPolygon(brush, pts);
					break;
				}
				case IconKind.Copy:
				{
					RectangleF back = new RectangleF(x + w * 0.30f, y + h * 0.08f, w * 0.62f, h * 0.62f);
					using (GraphicsPath path = Theme.RoundedRect(new Rectangle((int)back.X, (int)back.Y, (int)back.Width, (int)back.Height), (int)(w * 0.14f)))
					{
						g.DrawPath(pen, path);
					}
					RectangleF front = new RectangleF(x + w * 0.08f, y + h * 0.30f, w * 0.62f, h * 0.62f);
					using (GraphicsPath path2 = Theme.RoundedRect(new Rectangle((int)front.X, (int)front.Y, (int)front.Width, (int)front.Height), (int)(w * 0.14f)))
					{
						using (SolidBrush fill = new SolidBrush(Theme.CardBg))
						{
							g.FillPath(fill, path2);
						}
						g.DrawPath(pen, path2);
					}
					break;
				}
				case IconKind.Plus:
				{
					g.DrawLine(pen, x + w * 0.5f, y + h * 0.18f, x + w * 0.5f, y + h * 0.82f);
					g.DrawLine(pen, x + w * 0.18f, y + h * 0.5f, x + w * 0.82f, y + h * 0.5f);
					break;
				}
				case IconKind.Close:
				{
					g.DrawLine(pen, x + w * 0.25f, y + h * 0.25f, x + w * 0.75f, y + h * 0.75f);
					g.DrawLine(pen, x + w * 0.75f, y + h * 0.25f, x + w * 0.25f, y + h * 0.75f);
					break;
				}
				case IconKind.Wifi:
				{
					using (GraphicsPath path = new GraphicsPath())
					{
						path.AddArc(new RectangleF(x - w * 0.30f, y + h * 0.02f, w * 1.60f, h * 1.60f), 220f, 100f);
						g.DrawPath(pen, path);
					}
					using (GraphicsPath path2 = new GraphicsPath())
					{
						path2.AddArc(new RectangleF(x + w * 0.02f, y + h * 0.26f, w * 0.96f, h * 0.96f), 220f, 100f);
						g.DrawPath(pen, path2);
					}
					g.FillEllipse(brush, x + w * 0.40f, y + h * 0.66f, w * 0.20f, h * 0.20f);
					break;
				}
				case IconKind.Lock:
				{
					using (GraphicsPath path = new GraphicsPath())
					{
						path.AddArc(new RectangleF(x + w * 0.26f, y + h * 0.06f, w * 0.48f, h * 0.48f), 180f, 180f);
						g.DrawPath(pen, path);
					}
					using (GraphicsPath body = Theme.RoundedRect(new Rectangle((int)(x + w * 0.14f), (int)(y + h * 0.42f), (int)(w * 0.72f), (int)(h * 0.48f)), (int)(w * 0.14f)))
					{
						g.DrawPath(pen, body);
					}
					break;
				}
				case IconKind.Device:
				{
					using (GraphicsPath path = Theme.RoundedRect(new Rectangle((int)(x + w * 0.18f), (int)(y + h * 0.06f), (int)(w * 0.64f), (int)(h * 0.88f)), (int)(w * 0.16f)))
					{
						g.DrawPath(pen, path);
					}
					g.DrawLine(pen, x + w * 0.40f, y + h * 0.80f, x + w * 0.60f, y + h * 0.80f);
					break;
				}
				case IconKind.Folder:
				{
					using (GraphicsPath path = new GraphicsPath())
					{
						path.AddLines(new PointF[]
						{
							new PointF(x + w * 0.06f, y + h * 0.24f),
							new PointF(x + w * 0.42f, y + h * 0.24f),
							new PointF(x + w * 0.52f, y + h * 0.38f),
							new PointF(x + w * 0.94f, y + h * 0.38f),
							new PointF(x + w * 0.94f, y + h * 0.82f),
							new PointF(x + w * 0.06f, y + h * 0.82f)
						});
						path.CloseFigure();
						g.DrawPath(pen, path);
					}
					break;
				}
				case IconKind.Screen:
				{
					RectangleF box = new RectangleF(x, y + h * 0.10f, w, h * 0.66f);
					using (GraphicsPath path = Theme.RoundedRect(new Rectangle((int)box.X, (int)box.Y, (int)box.Width, (int)box.Height), (int)(w * 0.16f)))
					{
						g.DrawPath(pen, path);
					}
					g.DrawLine(pen, x + w * 0.30f, y + h * 0.94f, x + w * 0.70f, y + h * 0.94f);
					g.DrawLine(pen, x + w * 0.50f, y + h * 0.76f, x + w * 0.50f, y + h * 0.94f);
					break;
				}
				case IconKind.Sliders:
				{
					g.DrawLine(pen, x, y + h * 0.24f, x + w, y + h * 0.24f);
					g.DrawLine(pen, x, y + h * 0.50f, x + w, y + h * 0.50f);
					g.DrawLine(pen, x, y + h * 0.76f, x + w, y + h * 0.76f);
					g.FillEllipse(brush, x + w * 0.22f - w * 0.10f, y + h * 0.24f - w * 0.10f, w * 0.20f, w * 0.20f);
					g.FillEllipse(brush, x + w * 0.62f - w * 0.10f, y + h * 0.50f - w * 0.10f, w * 0.20f, w * 0.20f);
					g.FillEllipse(brush, x + w * 0.40f - w * 0.10f, y + h * 0.76f - w * 0.10f, w * 0.20f, w * 0.20f);
					break;
				}
				}
			}
			g.SmoothingMode = old;
		}
	}
}
