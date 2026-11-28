using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PromptRecovery
{
    // The app mark: a cobalt rounded square with the "history" glyph (Remix Icon).
    // Drawn in code so the tray, the window and the .exe icon are always the same.
    public static class Brand
    {
        const string Glyph = "M12 2C17.5228 2 22 6.47715 22 12C22 17.5228 17.5228 22 12 22C6.47715 22 2 17.5228 2 12H4C4 16.4183 7.58172 20 12 20C16.4183 20 20 16.4183 20 12C20 7.58172 16.4183 4 12 4C9.25022 4 6.82447 5.38734 5.38451 7.50024L8 7.5V9.5H2V3.5H4L3.99989 5.99918C5.82434 3.57075 8.72873 2 12 2ZM13 7L12.9998 11.585L16.2426 14.8284L14.8284 16.2426L10.9998 12.413L11 7H13Z";

        static readonly Color Accent500 = Color.FromRgb(0x4a, 0x68, 0xe8);
        static readonly Color Accent600 = Color.FromRgb(0x38, 0x58, 0xe0);
        static readonly Color Neutral500 = Color.FromRgb(0x71, 0x74, 0x7c);
        static readonly Color Neutral600 = Color.FromRgb(0x53, 0x56, 0x5e);

        public static byte[] Png(int size, bool paused = false)
        {
            var dv = new DrawingVisual();
            using (var g = dv.RenderOpen())
            {
                var grad = new LinearGradientBrush(paused ? Neutral500 : Accent500, paused ? Neutral600 : Accent600, 90);
                double r = size * 0.24;
                g.DrawRoundedRectangle(grad, null, new Rect(0, 0, size, size), r, r);
                var geo = Geometry.Parse(Glyph).Clone();
                double s = size * 0.62 / 24.0, off = size * 0.19;
                geo.Transform = new MatrixTransform(s, 0, 0, s, off, off);
                g.DrawGeometry(Brushes.White, null, geo);
            }
            var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        }

        // .ico with PNG frames (Vista+ format).
        public static byte[] Ico(bool paused, params int[] sizes)
        {
            var frames = new List<byte[]>();
            foreach (var s in sizes) frames.Add(Png(s, paused));
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write((short)0); w.Write((short)1); w.Write((short)frames.Count);
            int offset = 6 + 16 * frames.Count;
            for (int i = 0; i < frames.Count; i++)
            {
                int s = sizes[i];
                w.Write((byte)(s >= 256 ? 0 : s)); w.Write((byte)(s >= 256 ? 0 : s));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(frames[i].Length); w.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var f in frames) w.Write(f);
            w.Flush();
            return ms.ToArray();
        }

        public static System.Drawing.Icon Icon(bool paused = false)
        {
            using var ms = new MemoryStream(Ico(paused, 16, 20, 24, 32, 40, 48, 64, 256));
            return new System.Drawing.Icon(ms);
        }
    }
}
