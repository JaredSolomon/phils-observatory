// Reads the borrowed telescope textures and writes Phil's Observatory's recolored copies.
// Used by Make-Textures.ps1 (Add-Type); not part of the mod.
//  - DXT1 .dds (Tarsier's two telescopes): decoded to pixels. KSP stores .dds upside down
//    compared with .png, so the rows are flipped to get .png orientation.
//  - .png (the TB-75M): read as is.
// Recolor: pixels whose hue is in the source's "foil" range move to the target hue, keeping
// their lightness and texture; everything else (greys, whites, blacks) is left alone.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class TextureTool
{
    public static Bitmap ReadDxt1(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        if (b.Length < 128 || b[0] != 'D' || b[1] != 'D' || b[2] != 'S' || b[3] != ' ') throw new Exception("not a DDS file: " + path);
        int height = BitConverter.ToInt32(b, 12), width = BitConverter.ToInt32(b, 16);
        string fourcc = System.Text.Encoding.ASCII.GetString(b, 84, 4);
        if (fourcc != "DXT1") throw new Exception("only DXT1 is supported, got " + fourcc);
        var px = new int[width * height];
        int o = 128;
        for (int by = 0; by < height; by += 4)
            for (int bx = 0; bx < width; bx += 4)
            {
                ushort c0 = BitConverter.ToUInt16(b, o), c1 = BitConverter.ToUInt16(b, o + 2);
                uint bits = BitConverter.ToUInt32(b, o + 4);
                o += 8;
                int[] pal = new int[4];
                pal[0] = Rgb565(c0); pal[1] = Rgb565(c1);
                if (c0 > c1) { pal[2] = Mix(pal[0], pal[1], 2, 1); pal[3] = Mix(pal[0], pal[1], 1, 2); }
                else { pal[2] = Mix(pal[0], pal[1], 1, 1); pal[3] = 0; }
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++)
                    {
                        int idx = (int)((bits >> (2 * (y * 4 + x))) & 3);
                        int c = pal[idx];
                        if (idx == 3 && c0 <= c1) c = 0; else c |= unchecked((int)0xFF000000);
                        int fy = height - 1 - (by + y);   // flip to .png orientation
                        px[fy * width + bx + x] = c;
                    }
            }
        return FromArgb(px, width, height);
    }

    static int Rgb565(ushort c)
    {
        int r = (c >> 11) & 31, g = (c >> 5) & 63, bl = c & 31;
        return ((r << 3 | r >> 2) << 16) | ((g << 2 | g >> 4) << 8) | (bl << 3 | bl >> 2);
    }

    static int Mix(int a, int b, int wa, int wb)
    {
        int r = (((a >> 16) & 255) * wa + ((b >> 16) & 255) * wb) / (wa + wb);
        int g = (((a >> 8) & 255) * wa + ((b >> 8) & 255) * wb) / (wa + wb);
        int bl = ((a & 255) * wa + (b & 255) * wb) / (wa + wb);
        return (r << 16) | (g << 8) | bl;
    }

    public static Bitmap ReadPng(string path)
    {
        using (var src = new Bitmap(path)) return new Bitmap(src);   // detach from the file
    }

    static Bitmap FromArgb(int[] px, int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++) Marshal.Copy(px, y * w, d.Scan0 + y * d.Stride, w);
        bmp.UnlockBits(d);
        return bmp;
    }

    static int[] ToArgb(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        var px = new int[w * h];
        using (var copy = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(copy)) g.DrawImage(bmp, 0, 0, w, h);
            BitmapData d = copy.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < h; y++) Marshal.Copy(d.Scan0 + y * d.Stride, px, y * w, w);
            copy.UnlockBits(d);
        }
        return px;
    }

    // Moves every pixel whose hue lies within [hueFrom-hueRange, hueFrom+hueRange] (degrees) and whose
    // saturation is at least minSat to hueTo, scaling its saturation by satScale. Lightness is kept.
    public static Bitmap Recolor(Bitmap src, double hueFrom, double hueRange, double minSat, double hueTo, double satScale)
    {
        int[] px = ToArgb(src);
        for (int i = 0; i < px.Length; i++)
        {
            int c = px[i];
            int a = (c >> 24) & 255;
            double r = ((c >> 16) & 255) / 255.0, g = ((c >> 8) & 255) / 255.0, b = (c & 255) / 255.0;
            RgbToHsl(r, g, b, out double hh, out double s, out double l);
            double dh = Math.Abs(((hh - hueFrom + 540) % 360) - 180);
            if (s < minSat || dh > hueRange) continue;
            // Soft edge over the last third of the range, so seams don't show.
            double w = Math.Min(1, (hueRange - dh) / (hueRange / 3 + 1e-6));
            double nh = hueTo, ns = Math.Min(1, s * satScale);
            HslToRgb(nh, ns, l, out double nr, out double ng, out double nb);
            nr = r + (nr - r) * w; ng = g + (ng - g) * w; nb = b + (nb - b) * w;
            px[i] = (a << 24) | (To8(nr) << 16) | (To8(ng) << 8) | To8(nb);
        }
        return FromArgb(px, src.Width, src.Height);
    }

    // A histogram of hues among saturated pixels, 12 bins of 30 degrees, for choosing a range.
    public static string HueReport(Bitmap src, double minSat)
    {
        int[] px = ToArgb(src);
        var bins = new int[12];
        int sat = 0;
        foreach (int c in px)
        {
            double r = ((c >> 16) & 255) / 255.0, g = ((c >> 8) & 255) / 255.0, b = (c & 255) / 255.0;
            RgbToHsl(r, g, b, out double h, out double s, out double l);
            if (s < minSat || l < 0.06 || l > 0.96) continue;
            sat++;
            bins[(int)(h / 30) % 12]++;
        }
        var sb = new System.Text.StringBuilder();
        sb.AppendFormat("{0} of {1} pixels saturated (>= {2}): ", sat, px.Length, minSat);
        for (int i = 0; i < 12; i++) sb.AppendFormat("{0}-{1}:{2:0.0}% ", i * 30, i * 30 + 30, 100.0 * bins[i] / Math.Max(1, px.Length));
        return sb.ToString();
    }

    // Covers printed lettering: each column of the box is filled with a blend from the pixel just above
    // the box to the pixel just below it (so the panel's shading carries on), then new lettering is
    // written centred in the box.
    public static void Relabel(Bitmap bmp, int x, int y, int w, int h, string text, string fontName, float size, int argb)
    {
        for (int cx = x; cx < x + w; cx++)
        {
            Color top = bmp.GetPixel(cx, y - 1), bottom = bmp.GetPixel(cx, y + h);
            for (int cy = y; cy < y + h; cy++)
            {
                double t = (cy - y + 1) / (double)(h + 1);
                bmp.SetPixel(cx, cy, Color.FromArgb(255,
                    (int)(top.R + (bottom.R - top.R) * t), (int)(top.G + (bottom.G - top.G) * t), (int)(top.B + (bottom.B - top.B) * t)));
            }
        }
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var f = new Font(fontName, size, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var br = new SolidBrush(Color.FromArgb(argb)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(text, f, br, new RectangleF(x, y, w, h), sf);
        }
    }

    public static void SavePng(Bitmap bmp, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        bmp.Save(path, ImageFormat.Png);
    }

    // Two pictures side by side, scaled to a given height, for the before/after check.
    public static void SideBySide(Bitmap a, Bitmap b, int height, string path)
    {
        int wa = a.Width * height / a.Height, wb = b.Width * height / b.Height;
        using (var o = new Bitmap(wa + wb + 8, height, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(o))
            {
                g.Clear(Color.FromArgb(9, 12, 19));
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(a, 0, 0, wa, height);
                g.DrawImage(b, wa + 8, 0, wb, height);
            }
            SavePng(o, path);
        }
    }

    static int To8(double v) => Math.Max(0, Math.Min(255, (int)Math.Round(v * 255)));

    static void RgbToHsl(double r, double g, double b, out double h, out double s, out double l)
    {
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        l = (max + min) / 2;
        if (max - min < 1e-9) { h = 0; s = 0; return; }
        double d = max - min;
        s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
        if (max == r) h = ((g - b) / d + (g < b ? 6 : 0)) * 60;
        else if (max == g) h = ((b - r) / d + 2) * 60;
        else h = ((r - g) / d + 4) * 60;
    }

    static void HslToRgb(double h, double s, double l, out double r, out double g, out double b)
    {
        if (s < 1e-9) { r = g = b = l; return; }
        double q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q;
        r = Hue(p, q, h / 360 + 1.0 / 3); g = Hue(p, q, h / 360); b = Hue(p, q, h / 360 - 1.0 / 3);
    }

    static double Hue(double p, double q, double t)
    {
        if (t < 0) t += 1; if (t > 1) t -= 1;
        if (t < 1.0 / 6) return p + (q - p) * 6 * t;
        if (t < 0.5) return q;
        if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
        return p;
    }
}
