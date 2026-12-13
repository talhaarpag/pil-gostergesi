// Tepsi sembolü PNG'lerini üretir.
//  - ikonlar\kaynak\mouse.png ve klavye.png varsa (siyah çizgi, şeffaf zemin): beyaza çevirir,
//    boş kenarları kırpar ve 16/32 px'e küçültür.
//  - Yoksa Windows 11'in Segoe Fluent Icons yazı tipinden çizer.
// Kullanım: ikon-uret.exe ikonlar
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

class IkonUret
{
    static void FromFont(int codepoint, int size, string path)
    {
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        using (var font = new Font("Segoe Fluent Icons", size, GraphicsUnit.Pixel))
        using (var sf = new StringFormat(StringFormat.GenericTypographic))
        {
            g.Clear(Color.Transparent);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            string t = char.ConvertFromUtf32(codepoint);
            var sz = g.MeasureString(t, font, PointF.Empty, sf);
            g.DrawString(t, font, Brushes.White,
                (float)Math.Round((size - sz.Width) / 2), (float)Math.Round((size - sz.Height) / 2), sf);
            bmp.Save(path, ImageFormat.Png);
        }
    }

    // Kaynak görseli beyaz yapar, opak piksellerin sınırına kırpar.
    static Bitmap WhiteCropped(string src)
    {
        using (var orig = new Bitmap(src))
        {
            int minX = orig.Width, minY = orig.Height, maxX = -1, maxY = -1;
            var white = new Bitmap(orig.Width, orig.Height, PixelFormat.Format32bppArgb);
            for (int y = 0; y < orig.Height; y++)
                for (int x = 0; x < orig.Width; x++)
                {
                    var c = orig.GetPixel(x, y);
                    // Şeffaf zemin: alfa korunur. Opak beyaz zemin varsa koyuluk alfa olur.
                    int a = c.A == 255 ? 255 - (c.R + c.G + c.B) / 3 : c.A;
                    if (a > 16) { minX = Math.Min(minX, x); minY = Math.Min(minY, y); maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y); }
                    white.SetPixel(x, y, Color.FromArgb(a, 255, 255, 255));
                }
            if (maxX < 0) return white;
            var crop = white.Clone(new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1), PixelFormat.Format32bppArgb);
            white.Dispose();
            return crop;
        }
    }

    // Çizgi kalınlığı (hedef boyutta piksel cinsinden ek genişlik, her yöne) ve kenar koyulaştırma.
    static float Kalinlik = 0.35f;
    const float AlfaGuclendir = 1.8f;

    // Beyaz/alfa görselde alfa kanalını kare çekirdekle genişletir (çizgileri kalınlaştırır).
    static Bitmap Dilate(Bitmap src, int r)
    {
        // Önce her yana r piksel boşluk ekle, sonra yatay ve dikey en büyük filtre uygula.
        int w = src.Width + 2 * r, h = src.Height + 2 * r;
        var a = new byte[w * h];
        for (int y = 0; y < src.Height; y++)
            for (int x = 0; x < src.Width; x++) a[(y + r) * w + x + r] = src.GetPixel(x, y).A;
        var tmp = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte m = 0;
                for (int k = Math.Max(0, x - r); k <= Math.Min(w - 1, x + r); k++) if (a[y * w + k] > m) m = a[y * w + k];
                tmp[y * w + x] = m;
            }
        var outp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte m = 0;
                for (int k = Math.Max(0, y - r); k <= Math.Min(h - 1, y + r); k++) if (tmp[k * w + x] > m) m = tmp[k * w + x];
                outp.SetPixel(x, y, Color.FromArgb(m, 255, 255, 255));
            }
        return outp;
    }

    static void Fit(Bitmap orig, int size, string path)
    {
        // Hedef boyuta göre çizgileri kalınlaştır.
        float pre = Math.Min((float)size / orig.Width, (float)size / orig.Height);
        int r = (int)Math.Round(Kalinlik / pre);
        Bitmap src = r > 0 ? Dilate(orig, r) : orig;

        // Büyükten küçüğe yarıya inerek küçült: tek adımdan daha temiz kenar verir.
        Bitmap cur = src;
        int w = src.Width, h = src.Height;
        float scale = Math.Min((float)size / w, (float)size / h);
        int tw = Math.Max(1, (int)Math.Round(w * scale)), th = Math.Max(1, (int)Math.Round(h * scale));
        while (cur.Width / 2 >= tw * 2 && cur.Height / 2 >= th * 2)
        {
            var half = new Bitmap(cur.Width / 2, cur.Height / 2, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(half))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(cur, new Rectangle(0, 0, half.Width, half.Height));
            }
            if (cur != src) cur.Dispose();
            cur = half;
        }
        using (var outp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(outp))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(cur, new Rectangle((size - tw) / 2, (size - th) / 2, tw, th));
            // Soluk kenar piksellerini koyulaştır
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int al = (int)Math.Min(255, outp.GetPixel(x, y).A * AlfaGuclendir);
                    outp.SetPixel(x, y, Color.FromArgb(al, 255, 255, 255));
                }
            outp.Save(path, ImageFormat.Png);
        }
        if (cur != src) cur.Dispose();
        if (src != orig) src.Dispose();
    }

    // 16 px için elle tasarlanmış sade klavye (kullanıcının çizim tarzında: kablo, yuvarlak köşe,
    // iki sıra tuş + boşluk tuşu). '#' = beyaz piksel. 32 px sürümü bunun 2 katıdır.
    static readonly string[] SadeKlavye = {
        "................",
        "................",
        ".....##.........",
        ".......#........",
        ".......#........",
        "..#############.",
        ".#.............#",
        ".#.##.##.##.##.#",
        ".#.............#",
        ".#.##.##.##.##.#",
        ".#.............#",
        ".#.##.#####.##.#",
        ".#.............#",
        "..#############.",
        "................",
        "................" };

    static void FromPixels(string[] shape, int scale, string path)
    {
        int size = 16 * scale;
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    if (shape[y][x] == '#') g.FillRectangle(Brushes.White, x * scale, y * scale, scale, scale);
            bmp.Save(path, ImageFormat.Png);
        }
    }

    static void Make(string dir, string name, int codepoint)
    {
        string src = Path.Combine(Path.Combine(dir, "kaynak"), name + ".png");
        if (name == "klavye" && !File.Exists(src))
        {
            FromPixels(SadeKlavye, 1, Path.Combine(dir, name + ".png"));
            FromPixels(SadeKlavye, 2, Path.Combine(dir, name + "@2x.png"));
        }
        else if (File.Exists(src))
        {
            using (var w = WhiteCropped(src))
            {
                Fit(w, 16, Path.Combine(dir, name + ".png"));
                Fit(w, 32, Path.Combine(dir, name + "@2x.png"));
            }
        }
        else
        {
            FromFont(codepoint, 16, Path.Combine(dir, name + ".png"));
            FromFont(codepoint, 32, Path.Combine(dir, name + "@2x.png"));
        }
    }

    static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : "ikonlar";
        Directory.CreateDirectory(dir);
        Kalinlik = 0.35f; Make(dir, "mouse", 0xE962);   // Segoe Fluent: Mouse
        // Klavye: kaynak\klavye.png varsa o kullanılır; yoksa sade piksel tasarım.
        // (Detaylı çizim kaynak\klavye-detayli.png olarak saklı; 16 px'de tuşları seçilemiyor.)
        Kalinlik = 0.12f; Make(dir, "klavye", 0xE765);
        Kalinlik = 0.35f; Make(dir, "kulaklik", 0xE7F6); // Segoe Fluent: Headphone
        Kalinlik = 0.35f; Make(dir, "kumanda", 0xE7FC);  // Segoe Fluent: Game
    }
}
