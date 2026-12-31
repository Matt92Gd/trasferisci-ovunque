using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace TrasferisciOvunque
{
    /// <summary>
    /// Genera l'icona moderna multi-risoluzione di Trasferisci Ovunque (scudo/frecce ciano + smeraldo su blu notte).
    /// </summary>
    public static class IconGenerator
    {
        public static Bitmap DrawBitmap(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                float pad = size * 0.06f;
                float w = size - pad * 2f;
                float r = size * 0.22f;

                using (GraphicsPath bg = RoundedRect(pad, pad, w, w, r))
                using (LinearGradientBrush grad = new LinearGradientBrush(
                    new RectangleF(pad, pad, w, w),
                    Color.FromArgb(255, 15, 28, 52),
                    Color.FromArgb(255, 9, 17, 34),
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillPath(grad, bg);
                    using (Pen border = new Pen(Color.FromArgb(210, 56, 189, 248), Math.Max(1f, size * 0.035f)))
                        g.DrawPath(border, bg);
                }

                float stroke = Math.Max(1.6f, size * 0.085f);

                // Freccia superiore (ciano → destra)
                using (Pen cyanPen = new Pen(Color.FromArgb(255, 56, 189, 248), stroke))
                {
                    cyanPen.StartCap = LineCap.Round;
                    cyanPen.EndCap = LineCap.Round;
                    cyanPen.LineJoin = LineJoin.Round;
                    float y1 = size * 0.36f;
                    g.DrawLine(cyanPen, size * 0.24f, y1, size * 0.72f, y1);
                    g.DrawLines(cyanPen, new PointF[]
                    {
                        new PointF(size * 0.58f, size * 0.23f),
                        new PointF(size * 0.73f, y1),
                        new PointF(size * 0.58f, size * 0.49f)
                    });
                }

                // Freccia inferiore + spunta verifica (smeraldo)
                using (Pen greenPen = new Pen(Color.FromArgb(255, 52, 211, 153), stroke))
                {
                    greenPen.StartCap = LineCap.Round;
                    greenPen.EndCap = LineCap.Round;
                    greenPen.LineJoin = LineJoin.Round;
                    float y2 = size * 0.66f;
                    g.DrawLine(greenPen, size * 0.28f, y2, size * 0.64f, y2);
                    g.DrawLines(greenPen, new PointF[]
                    {
                        new PointF(size * 0.40f, size * 0.54f),
                        new PointF(size * 0.27f, y2),
                        new PointF(size * 0.40f, size * 0.78f)
                    });
                }

                // Pallino verifica in basso a destra
                float dot = size * 0.14f;
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(255, 34, 197, 94)))
                    g.FillEllipse(sb, size * 0.68f, size * 0.59f, dot, dot);
            }
            return bmp;
        }

        public static byte[] BuildIco(int[] sizes)
        {
            List<byte[]> pngs = new List<byte[]>();
            for (int i = 0; i < sizes.Length; i++)
            {
                using (Bitmap b = DrawBitmap(sizes[i]))
                using (MemoryStream ms = new MemoryStream())
                {
                    b.Save(ms, ImageFormat.Png);
                    pngs.Add(ms.ToArray());
                }
            }

            using (MemoryStream ico = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ico))
            {
                bw.Write((short)0);
                bw.Write((short)1);
                bw.Write((short)sizes.Length);

                int offset = 6 + sizes.Length * 16;
                for (int i = 0; i < sizes.Length; i++)
                {
                    int s = sizes[i];
                    bw.Write((byte)(s >= 256 ? 0 : s));
                    bw.Write((byte)(s >= 256 ? 0 : s));
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((short)1);
                    bw.Write((short)32);
                    bw.Write(pngs[i].Length);
                    bw.Write(offset);
                    offset += pngs[i].Length;
                }
                for (int i = 0; i < pngs.Count; i++) bw.Write(pngs[i]);
                return ico.ToArray();
            }
        }

        private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
        {
            float d = r * 2f;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
