// Multi-size icon generator for the desktop timer. Build separately with Framework csc.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;


class IconMaker
{
    struct Light
    {
        public double R, G, B;
        public Light(double r, double g, double b)
        {
            R = r;
            G = g;
            B = b;
        }
        public static Light operator +(Light a, Light b)
        {
            return new Light(a.R + b.R, a.G + b.G, a.B + b.B);
        }
        public static Light operator *(Light a, double k)
        {
            return new Light(a.R * k, a.G * k, a.B * k);
        }
        public static Light Mix(Light a, Light b, double k)
        {
            k = Clip(k);
            return a * (1 - k) + b * k;
        }
        public int Argb(double alpha)
        {
            return ((int)(255 * alpha + 0.5) << 24) | (Byte(R) << 16) | (Byte(G) << 8) | Byte(B);
        }
    }
    static int Byte(double v)
    {
        return (int)(Math.Max(0, Math.Min(255, v)) + .5);
    }
    static double Sq(double v)
    {
        return v * v;
    }
    static double Clip(double t)
    {
        return Math.Max(0, Math.Min(t, 1));
    }
    static double Smooth(double t)
    {
        t = Clip(t);
        return t * t * (3 - 2 * t);
    }
    static double Bell(double t)
    {
        return Math.Exp(-t * t);
    }
    static readonly Light white = new Light(255, 255, 255);
    static readonly Light black = new Light(0, 0, 0);
    static readonly Light silver = new Light(210, 231, 248);
    static readonly Light ink = new Light(22, 46, 67);
    static readonly Light slate = new Light(55, 96, 125);
    static readonly Light mint = new Light(156, 227, 225);

    // A water bead resting on a flat pane, with a gently rounded contact edge.
    static double Bead(double x, double y)
    {
        const double half = .474, height = .74, top = .085;
        double q = (y - top - height) / height;
        double t = (x - .5) / half;
        double r = Math.Sqrt(t * t + q * q);
        double a = (r - 1) * (.47 + .27 * q * q);
        double b = y - top - height - .036 * (1 - t * t);
        double f = Math.Max(0, .196 - Math.Abs(a - b));
        return Math.Max(a, b) + f * f / (4 * .196);
    }
    static double Line(double x, double y, double dx, double dy)
    {
        double k = Clip((x * dx + y * dy) / (dx * dx + dy * dy));
        return Math.Sqrt(Sq(x - k * dx) + Sq(y - k * dy));
    }
    static Light Render(double x, double y, double k, out double opacity)
    {
        double d = -Bead(x, y);
        if (d < 0)
        {
            opacity = .26 * Bell((y - .857) / .028) * Bell(Math.Pow((x - .51) / .431, 4)) + .19 * Bell(d / (.013 + .019 * k));
            return new Light(21, 47, 67);
        }
        double a = Bead(x + .0005, y) - Bead(x - .0005, y);
        double b = Bead(x, y + .0005) - Bead(x, y - .0005);
        double norm = Math.Max(.0000001, Math.Sqrt(a * a + b * b));
        double nx = a / norm, ny = b / norm;
        double l = (-.6 * nx - .8 * ny);
        // Wide diffused light through the body of the bead.
        double s = Math.Exp(-d / .038);
        double u = x - nx * .04 * s, v = y - ny * .07 * s;
        var c = Light.Mix(new Light(241, 250, 253), new Light(126, 165, 193), Smooth((v - .15) / .69));
        var h = v + .28 * u - .97 * Sq(u - .52);
        c = Light.Mix(c, new Light(222, 248, 245), .65 * Bell((h - .636) / .172));
        c = Light.Mix(c, new Light(233, 247, 252), .76 * Bell((v - .723 - .45 * Sq(u - .38)) / .051));
        c = Light.Mix(c, mint, .51 * Bell((v - .697 + .92 * Sq(u - .61)) / .068));
        c = Light.Mix(c, new Light(110, 144, 172), .34 * Bell((v - .71 + 1.13 * Sq(u - .59)) / .045));
        c = Light.Mix(c, slate, .45 * Bell((d - .025) / .025) * (.70 - .42 * l));
        c = Light.Mix(c, white, .43 * Bell((d - .042) / .028) * Smooth(l));
        c = Light.Mix(c, white, .77 * Bell((d - .014) / (.009 + .015 * k)) * Math.Abs(l));
        c = Light.Mix(c, slate, .77 * Bell(d / (.006 + .013 * k)));
        c = Light.Mix(c, white, .92 * Bell((d - .058) / (.011 + .012 * k)) * Smooth(l) * Bell((x - .321) / .088));
        double glint = y > .5 ? 20 : Sq((x - .357) / .068) + Sq((d - .039 - .041 * (x - .357)) / .006);
        c = Light.Mix(c, white, Smooth((1.4 - glint) * 2));
        c = Light.Mix(c, white, .85 * Bell((d - .031) / .006) * Smooth(-l) * Bell((x - .687) / .147));
        opacity = .70 + .22 * s + .20 * k + .27 * Bell(glint * .72);
        c = Light.Mix(c, silver, .22 * k);
        double dx = x - .5, dy = y - .50;
        double r = Math.Sqrt(Sq(dx) + Sq(dy));
        if (k < .7)
        {
            // Only four subtle dial marks remain on large tiles.
            double mark = Line(Math.Max(Math.Abs(dx), Math.Abs(dy)) - .239, Math.Min(Math.Abs(dx), Math.Abs(dy)), .024, 0);
            if (mark < .0085)
                c = Light.Mix(c, slate, .67);
        }
        double longHand = Line(dx, dy, .149, -.145);
        double shortHand = Line(dx, dy, -.112, -.069);
        double stroke = .019 + .027 * k;
        if (Math.Min(longHand, shortHand) < stroke || r < .032 + .017 * k)
        {
            c = ink;
            opacity = 1;
        }
        return c;
    }
    static Bitmap Make(int n)
    {
        // Thicker hands and a brighter body at taskbar scale; sample each size directly.
        int aa = n < 128 ? 6 : 3;
        double k = Clip((56 - n) / 40.0);
        var b = new Bitmap(n, n, PixelFormat.Format32bppArgb);
        var bytes = new int[n * n];
        Parallel.For(0, n, j =>
        {
            for (int i = 0; i < n; i++)
            {
                var c = black;
                double sum = 0;
                for (int aj = 0; aj < aa; aj++)
                    for (int ai = 0; ai < aa; ai++)
                    {
                        double x = (i + (ai + .5) / aa) / n, y = (j + (aj + .5) / aa) / n, opacity;
                        Light p = Render(x, y, k, out opacity);
                        opacity = Clip(opacity);
                        c = c + p * opacity;
                        sum += opacity;
                    }
                if (sum > .5 / 255 * aa * aa)
                    bytes[j * n + i] = (c * (1.0 / sum)).Argb(sum / (aa * aa));
            }
        });
        var info = b.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(bytes, 0, info.Scan0, n * n);
        b.UnlockBits(info);
        return b;
    }
    // Use 32-bit DIB entries plus AND masks for shell scaling, PNG for the largest sizes.
    static byte[] IcoImage(Bitmap b)
    {
        int n = b.Width;
        using (var m = new MemoryStream())
        {
            if (n >= 128)
                b.Save(m, ImageFormat.Png);
            else
            {
                var w = new BinaryWriter(m);
                int row = ((n + 31) / 32) * 4;
                w.Write(40);
                w.Write(n);
                w.Write(2 * n);
                w.Write((short)1);
                w.Write((short)32);
                w.Write(0);
                w.Write(n * (n * 4 + row));
                w.Write(new byte[16]);
                for (int j = n - 1; j >= 0; j--)
                    for (int i = 0; i < n; i++)
                        w.Write(b.GetPixel(i, j).ToArgb());
                for (int j = n - 1; j >= 0; j--)
                {
                    var mask = new byte[row];
                    for (int i = 0; i < n; i++)
                        if (b.GetPixel(i, j).A == 0)
                            mask[i / 8] |= (byte)(128 >> (i % 8));
                    w.Write(mask);
                }
            }
            return m.ToArray();
        }
    }
    public static void Main()
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };
        var data = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
            using (var b = Make(sizes[i]))
                data[i] = IcoImage(b);
        using (var w = new BinaryWriter(File.Create("water.ico")))
        {
            w.Write((short)0);
            w.Write((short)1);
            w.Write((short)sizes.Length);
            int pos = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)sizes[i]);
                w.Write((byte)sizes[i]);
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)32);
                w.Write(data[i].Length);
                w.Write(pos);
                pos += data[i].Length;
            }
            foreach (var bytes in data)
                w.Write(bytes);
        }
        using (var b = Make(512))
            b.Save("Icon.png", ImageFormat.Png);
        using (var b = new Bitmap(580, 284))
        {
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.FromArgb(247, 248, 249));
                g.FillRectangle(Brushes.Black, 0, 142, 580, 142);
                int x = 16;
                foreach (int n in sizes)
                {
                    if (n > 128)
                        continue;
                    using (var frame = Make(n))
                    {
                        g.DrawImageUnscaled(frame, x, 71 - n / 2);
                        g.DrawImageUnscaled(frame, x, 213 - n / 2);
                    }
                    x += n + 10;
                }
            }
            b.Save("IconSizes.png", ImageFormat.Png);
        }
    }
}
