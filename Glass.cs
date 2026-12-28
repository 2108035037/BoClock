using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Media;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using P = System.Drawing.PointF;
using R = System.Drawing.RectangleF;

partial class Drop
{
    // The render loop never waits for a screen read. Only the newest completed
    // crop is consumed; a missing crop leaves native alpha transparency intact.
    bool AcceptScene()
    {
        lock (pixelsLock)
        {
            if (staged == null)
                return false;
            if (backdrop != null)
                backdrop.Dispose();
            backdrop = staged;
            staged = null;
            region = stagedRegion;
            return true;
        }
    }
    void UpdateScene(long now)
    {
        if (!isolated || progress <= 0 || demo != null)
            return;
        if (AcceptScene())
        {
            dirty = true;
            liveFrames++;
        }
        bool motion = falling || (drag && now - lastMove < 310);
        if (now < nextLight && (!motion || nextLight - now <= 38) && region.Contains((int)(x + CX * scale), (int)(y + CY * scale)))
            return;
        nextLight = now + (motion ? 38 : 1100);
        int pad = motion ? 124 : 21;
        var roi = Rectangle.FromLTRB((int)x - (int)(pad * scale), (int)(y + ((panel && Offset < 0 ? -164 : 0) - pad) * scale),
          (int)(x + (W + pad) * scale), (int)(y + (H + pad + (panel && Offset > 0 ? 164 : 0)) * scale));
        Snapshot(Rectangle.Intersect(roi, SystemInformation.VirtualScreen), !motion);
    }
    Bitmap demo = null;
    int liveFrames;
    Bitmap SampleUnder(Rectangle box, int offset, Dew dew = null)
    {
        Bitmap src = dew == null ? (demo ?? backdrop) : dew.Strip;
        Rectangle sourceRegion = dew == null ? region : dew.Track;
        if (src == null)
            return null;
        bool pearl = dew != null || (smallRadius > 0 && expandAt < 0);
        int left = pearl ? pearlPos.X : (int)x, top = pearl ? pearlPos.Y : (int)y;
        var from = demo != null && dew == null ? new Rectangle(20 + box.X, 190 + box.Y + offset, box.Width, box.Height) :
         new Rectangle(left - sourceRegion.Left + (int)(box.X * scale), top - sourceRegion.Top + (int)((box.Y + offset) * scale),
           (int)Math.Ceiling(box.Width * scale), (int)Math.Ceiling(box.Height * scale));
        if (!new Rectangle(0, 0, src.Width, src.Height).Contains(from.X + from.Width / 2, from.Y + from.Height / 2))
            return null;
        Bitmap result = new Bitmap(box.Width, box.Height);
        using (var g = Graphics.FromImage(result))
            g.DrawImage(src, new Rectangle(0, 0, box.Width, box.Height), from, GraphicsUnit.Pixel);
        return result;
    }
    // All lenses are processed sequentially by the UI thread. The active range
    // is w*h, even when the preceding lens was larger.
    int[] maskPixels, sourcePixels, blurPixels, resultPixels;
    void Reserve(int count)
    {
        if (maskPixels != null && maskPixels.Length >= count)
            return;
        int size = Math.Max(65536, (count + 4095) & ~4095);
        maskPixels = new int[size];
        sourcePixels = new int[size];
        blurPixels = new int[size];
        resultPixels = new int[size];
    }
    static void ReadPixels(Bitmap b, int[] dest)
    {
        var data = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(data.Scan0, dest, 0, b.Width * b.Height);
        }
        finally { b.UnlockBits(data); }
    }
    // Separable seven-pixel diffusion. The source and output also serve as line
    // buffers, so the filter requires no extra bitmap or array.
    static void Diffuse(int[] src, int[] tmp, int[] dst, int w, int h)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            int count = pass == 0 ? h : w, length = pass == 0 ? w : h;
            int stride = pass == 0 ? 1 : w, row = pass == 0 ? w : 1;
            int[] from = pass == 0 ? src : tmp, to = pass == 0 ? tmp : dst;
            for (int i = 0; i < count; i++)
            {
                int k = i * row, red = 0, green = 0, blue = 0;
                for (int j = -3; j < length + 3; j++)
                {
                    int c = from[k + Math.Max(0, Math.Min(length - 1, j)) * stride];
                    red += (c >> 16) & 255;
                    green += (c >> 8) & 255;
                    blue += c & 255;
                    if (j < 3)
                        continue;
                    to[k + (j - 3) * stride] = ((red / 7) << 16) | ((green / 7) << 8) | (blue / 7);
                    c = from[k + Math.Max(0, j - 6) * stride];
                    red -= (c >> 16) & 255;
                    green -= (c >> 8) & 255;
                    blue -= c & 255;
                }
            }
        }
    }
    static int Mix(int a, int b, int f)
    {
        int q = 256 - f;
        return (int)((((a & 0xff00ff) * q + (b & 0xff00ff) * f) & 0xff00ff00u) >> 8) | ((((a & 65280) * q + (b & 65280) * f) >> 8) & 65280);
    }
    static int Fetch(int[] a, int w, int h, float u, float v)
    {
        u = Clamp(u, 0, w - 1.01f);
        v = Clamp(v, 0, h - 1.01f);
        int x = (int)u, y = (int)v, k = y * w + x, t = (int)((u - x) * 256);
        return Mix(Mix(a[k], a[k + 1], t), Mix(a[k + w], a[k + w + 1], t), (int)((v - y) * 256));
    }
    // Two-pass chamfer distance and a smoothed gradient follow the actual deforming outline.
    static void Distance(int[] d, int w, int h)
    {
        for (int i = 0; i < w * h; i++)
            d[i] = d[i] == 0 ? 0 : 999;
        for (int j = 1; j < h - 1; j++)
            for (int k = j * w + 1; k < (j + 1) * w - 1; k++)
                if (d[k] != 0)
                    d[k] = Math.Min(Math.Min(d[k - 1], d[k - w]) + 3, Math.Min(d[k - w - 1], d[k - w + 1]) + 4);
        for (int j = h - 2; j > 0; j--)
            for (int k = (j + 1) * w - 2; k > j * w; k--)
                if (d[k] != 0)
                    d[k] = Math.Min(d[k], Math.Min(Math.Min(d[k + 1], d[k + w]) + 3, Math.Min(d[k + w - 1], d[k + w + 1]) + 4));
    }
    void Glass(Graphics g, GraphicsPath path, bool settings, Bitmap popup = null, Dew dew = null)
    {
        var state = g.Save();
        // Scale contact shadows down with the tiny bead instead of giving it a clock-sized halo.
        float shadow = dew == null ? 1 : .27f;
        g.TranslateTransform(0, 2 * shadow);
        for (int i = 4; i <= 10; i += 6)
            using (var pen = new Pen(Color.FromArgb(11, 10, 18, 32), i * shadow))
                g.DrawPath(pen, path);
        g.Restore(state);
        g.SetClip(path, CombineMode.Intersect);
        var box = Rectangle.Ceiling(path.GetBounds());
        box.Inflate(12, 12);
        int w = box.Width, h = box.Height;
        using (var scene = popup != null ? popup.Clone(box, PixelFormat.Format32bppArgb) :
            demo != null || isolated ? SampleUnder(box, settings ? (int)Offset : 0, dew) : null)
        {
            if (scene != null)
            {
                using (var layer = new Bitmap(w, h))
                {
                    using (var mask = Graphics.FromImage(layer))
                    {
                        mask.TranslateTransform(-box.X, -box.Y);
                        mask.FillPath(Brushes.White, path);
                    }
                    Reserve(w * h);
                    int[] d = maskPixels, a = resultPixels, original = sourcePixels, soft = blurPixels;
                    ReadPixels(layer, d);
                    ReadPixels(scene, original);
                    Distance(d, w, h);
                    Diffuse(original, a, soft, w, h);
                    Array.Clear(a, 0, w * h);
                    long sum = 0;
                    int n = 0;
                    for (int k = 0; k < w * h; k += 7)
                        if (d[k] > 18)
                        {
                            int c = soft[k];
                            sum += ((c >> 16) & 255) * 54 + ((c >> 8) & 255) * 183 + (c & 255) * 19;
                            n++;
                        }
                    bool dim = settings ? panelDark : dark;
                    if (n > 0)
                        dim = sum / (256 * n) < (dim ? 137 : 116);
                    if (settings)
                        panelDark = dim;
                    else if (dew == null && (smallRadius == 0 || expandAt >= 0))
                        dark = dim;
                    for (int j = 3; j < h - 3; j++)
                        for (int i = 3; i < w - 3; i++)
                        {
                            int k = j * w + i;
                            if (d[k] == 0)
                            {
                                a[k] = 0;
                                continue;
                            }
                            float edge = Math.Max(0, 1 - (d[k] - 2) / (smallRadius > 0 ? Clamp(smallRadius * 1.7f, 6, 28) : settings ? 27f : 32f));
                            int c = soft[k];
                            if (edge > 0)
                            {
                                float nx = d[k + 3] - d[k - 3] + d[k + w + 2] - d[k + w - 2] + d[k - w + 2] - d[k - w - 2];
                                float ny = d[k + w * 3] - d[k - w * 3] + d[k + w * 2 + 1] - d[k - w * 2 + 1] + d[k + w * 2 - 1] - d[k - w * 2 - 1];
                                float len = (float)Math.Sqrt(nx * nx + ny * ny + 1);
                                nx /= len;
                                ny /= len;
                                float bend = edge * edge * (smallRadius > 0 ? Math.Min(8.5f, smallRadius * .48f) : settings ? 6.5f : 8.5f);
                                int lens = Fetch(soft, w, h, i + nx * bend, j + ny * bend);
                                int detail = Fetch(original, w, h, i + nx * bend, j + ny * bend);
                                c = Mix(lens, detail, (int)(edge * 148));
                                int bounce = Fetch(soft, w, h, i - 8 * nx, j - 8 * ny);
                                c = Mix(c, bounce, (int)(edge * 47));
                                float incidence = nx * .52f + ny * .85f;
                                float spec = incidence * incidence;
                                spec *= spec;
                                int shine = (int)(edge * edge * edge * (18 + spec * (incidence > 0 ? 123 : 71)));
                                c = Mix(c, 0, (int)(edge * (1 - edge) * 71));
                                c = Mix(c, 0xffffff, shine);
                            }
                            c = Mix(c, dim ? 0x0e1420 : 0xf6faff, settings ? 40 : 30);
                            int opacity = (int)((settings ? 133 : 104) + edge * (settings ? 100 : 130));
                            a[k] = c | (opacity << 24);
                        }
                    var bits = layer.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    Marshal.Copy(a, 0, bits.Scan0, w * h);
                    layer.UnlockBits(bits);
                    g.DrawImage(layer, box);
                }
            }
            else
                using (var b = new SolidBrush(Color.FromArgb(70, (settings ? panelDark : dark) ? Color.Black : Color.White)))
                    g.FillPath(b, path);
        }
        using (var gradient = new LinearGradientBrush(new R(box.X, box.Y, w, h), Color.FromArgb(98, 255, 255, 255), Color.FromArgb(52, 14, 22, 35), 68f))
        using (var pen = new Pen(gradient, dew == null ? 1.3f : .74f))
            g.DrawPath(pen, path);
    }
    Bitmap backdrop;
    Rectangle region;
    Point pearlPos;
    float smallRadius, sampleAt;
    int merges, pearlFrames, refreshGroup;
    readonly object pixelsLock = new object();
    Bitmap staged;
    Rectangle stagedRegion;
    bool reading;
    int epoch;
    int lastHash;
    Rectangle hashRegion;
    void ReleaseScene()
    {
        nextLight = 0;
        lock (pixelsLock)
        {
            epoch++;
            hashRegion = Rectangle.Empty;
            if (staged != null)
            {
                staged.Dispose();
                staged = null;
            }
        }
        if (backdrop != null)
        {
            backdrop.Dispose();
            backdrop = null;
        }
    }
    void Snapshot(Rectangle rect, bool stationary = false)
    {
        int id;
        if (rect.Width < 1 || rect.Height < 1)
            return;
        lock (pixelsLock)
        {
            if (reading)
                return;
            reading = true;
            id = epoch;
        }
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            Bitmap shot = null;
            try
            {
                shot = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppRgb);
                using (var g = Graphics.FromImage(shot))
                    g.CopyFromScreen(rect.Location, Point.Empty, rect.Size, CopyPixelOperation.SourceCopy);
                int hash = 17;
                if (stationary)
                {
                    // Compare a small sample grid before asking the UI to redraw.
                    for (int y = 8; y < shot.Height; y += 17)
                        for (int x = 8; x < shot.Width; x += 17)
                            unchecked
                            {
                                hash = hash * 31 + shot.GetPixel(x, y).ToArgb();
                            }
                }
                lock (pixelsLock)
                {
                    if (id == epoch && (!stationary || rect != hashRegion || hash != lastHash))
                    {
                        if (staged != null)
                            staged.Dispose();
                        hashRegion = stationary ? rect : Rectangle.Empty;
                        lastHash = hash;
                        staged = shot;
                        stagedRegion = rect;
                        shot = null;
                    }
                }
            }
            catch (Exception) { }
            finally
            {
                if (shot != null)
                    shot.Dispose();
                lock (pixelsLock)
                {
                    reading = false;
                }
            }
        });
    }
}
