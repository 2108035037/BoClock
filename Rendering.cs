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
    // Keep a top-down premultiplied DIB selected into a memory DC across frames.
    // A layer is private to one window. Changing the visible bounds does not
    // require rebuilding its pixel buffer.
    sealed class Surface : IDisposable
    {
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, int[] header, uint usage, out IntPtr bits, IntPtr section, uint offset);
        IntPtr dc, old, dib;
        Bitmap bitmap;
        public Graphics Begin(int width, int height, float dpi)
        {
            if (bitmap == null || bitmap.Width < width || bitmap.Height < height)
            {
                int w = (Math.Max(bitmap == null ? 0 : bitmap.Width, width) + 31) & ~31;
                int h = (Math.Max(bitmap == null ? 0 : bitmap.Height, height) + 31) & ~31;
                Dispose();
                IntPtr bits;
                dc = CreateCompatibleDC(IntPtr.Zero);
                dib = CreateDIBSection(dc, new int[] { 40, w, -h, 0x200001, 0, 0, 0, 0, 0, 0 }, 0, out bits, IntPtr.Zero, 0);
                if (bits == IntPtr.Zero || dc == IntPtr.Zero)
                    throw new InvalidOperationException("无法分配绘图缓冲区");
                old = SelectObject(dc, dib);
                bitmap = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
            }
            var g = Graphics.FromImage(bitmap);
            g.Clear(Color.Transparent);
            g.ScaleTransform(dpi, dpi);
            return g;
        }
        public void Present(IntPtr handle, Point pos, Size size, byte opacity = 255)
        {
            int blend = 0x1000000 | (opacity << 16);
            Point zero = Point.Empty;
            if (!UpdateLayeredWindow(handle, IntPtr.Zero, ref pos, ref size, dc, ref zero, 0, ref blend, 2))
                throw new InvalidOperationException("透明窗口更新失败");
        }
        public void Dispose()
        {
            if (bitmap != null)
            {
                bitmap.Dispose();
                bitmap = null;
            }
            if (old != IntPtr.Zero)
                SelectObject(dc, old);
            if (dib != IntPtr.Zero)
                DeleteObject(dib);
            if (dc != IntPtr.Zero)
                DeleteDC(dc);
            old = dc = dib = IntPtr.Zero;
        }
    }
    readonly Surface surface = new Surface();
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (dial != null)
            {
                dial.Dispose();
                dial = null;
            }
            foreach (var d in dewPool)
                d.Dispose();
            dewPool.Clear();
            foreach (var tone in tones)
            {
                var pcm = tone.Stream;
                tone.Dispose();
                if (pcm != null)
                    pcm.Dispose();
            }
            surface.Dispose();
            timer.Dispose();
            ClearDrops();
            foreach (var b in pool)
                b.Dispose();
            pool.Clear();
        }
        base.Dispose(disposing);
    }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    const uint MoveOnly = 0x415;
    long lastTexture;
    int textureMode;
    float textureX, textureY;
    int submissions;
    partial void PositionSubmitted();
    void Render()
    {
        submissions++;
        int mode = drag ? 1 : falling ? 2 : 0;
        long now = time.ElapsedMilliseconds;
        // On fast displays move the existing layer first, even on the frames
        // that rebuild the lens. This prevents the cursor waiting for the blur.
        bool moved = false;
        if (mode != 0 && mode == textureMode && timer.Hz > 95)
        {
            moved = SetWindowPos(Handle, IntPtr.Zero, (int)Math.Round(x + textureX),
                (int)Math.Round(y + textureY), 0, 0, MoveOnly);
            if (moved)
            {
                PositionSubmitted();
                if (now - lastTexture < 14)
                    return;
            }
        }
        textureMode = mode;
        lastTexture = now;
        using (var outline = Skin())
        {
            var clip = outline.GetBounds();
            if (panel)
                clip = R.Union(clip, new R(0, Offset, W, 154));
            clip.Inflate(9, 9);
            if (drag)
                clip = new R(CX - 158, CY - 108, 316, 216);
            else if (falling)
                clip = new R(CX - 92, CY - 92, 184, 184);
            var pt = new Point((int)Math.Floor(x + clip.Left * scale), (int)Math.Floor(y + clip.Top * scale));
            var sz = new Size((int)Math.Ceiling(clip.Width * scale) + 2, (int)Math.Ceiling(clip.Height * scale) + 2);
            using (var g = surface.Begin(sz.Width, sz.Height, scale))
            {
                g.TranslateTransform((x - pt.X) / scale, (y - pt.Y) / scale);
                PaintDrop(g, outline);
            }
            textureX = pt.X - x;
            textureY = pt.Y - y;
            surface.Present(Handle, pt, sz);
            if (!moved && mode != 0)
                PositionSubmitted();
        }
    }
    static Color C(string hex)
    {
        return ColorTranslator.FromHtml("#" + hex);
    }
    static Color Ink = C("080B11");
    static void Oval(Graphics g, Color c, float x, float y, float d)
    {
        using (var b = new SolidBrush(c))
            g.FillEllipse(b, x, y, d, d);
    }
    static GraphicsPath Round(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        float d = 2 * r;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    static void Label(Graphics g, string s, float x, float y, float size, Color c, string family = "Microsoft YaHei UI")
    {
        using (var path = new GraphicsPath())
        using (var b = new SolidBrush(c))
        using (var ff = new FontFamily(family))
        using (var fmt = StringFormat.GenericTypographic)
        {
            path.AddString(s, ff, 0, size, new P(), fmt);
            R r = path.GetBounds();
            var state = g.Save();
            g.TranslateTransform(x - r.X - r.Width / 2, y - r.Y - r.Height / 2);
            g.FillPath(b, path);
            g.Restore(state);
        }
    }
    // Digits move with the liquid but their outlines change only once per second.
    GraphicsPath dial;
    int dialSecond = -1;
    R dialBounds;
    void DrawTime(Graphics g, Color fg)
    {
        int second = (clock.left + 999) / 1000;
        if (dial == null || second != dialSecond)
        {
            if (dial == null)
                dial = new GraphicsPath();
            else
                dial.Reset();
            string s = clock.Display;
            using (var ff = new FontFamily("Segoe UI Semibold"))
            using (var fmt = StringFormat.GenericTypographic)
                dial.AddString(s, ff, 0, s.Length > 5 ? 21 : 26, PointF.Empty, fmt);
            dialBounds = dial.GetBounds();
            dialSecond = second;
        }
        var state = g.Save();
        g.TranslateTransform(CX - 24 - dialBounds.X - dialBounds.Width / 2, CY - dialBounds.Y - dialBounds.Height / 2);
        using (var brush = new SolidBrush(fg))
            g.FillPath(brush, dial);
        g.Restore(state);
    }
    P Warp(float a, float b)
    {
        float d2 = (a - grab.X) * (a - grab.X) + (b - grab.Y) * (b - grab.Y);
        float f = 1 - (float)Math.Exp(-d2 / 10500);
        if (!drag)
            f = .8f;
        if (drag && trail.Count > 1)
        {
            Sample end = trail[trail.Count - 1], old = trail[0];
            long target = end.t - (long)(300 * f);
            for (int i = 1; i < trail.Count; i++)
            {
                Sample next = trail[i];
                if (next.t >= target)
                {
                    float k = Clamp((target - old.t) / (float)Math.Max(1, next.t - old.t), 0, 1);
                    float tx = old.a + (next.a - old.a) * k - end.a, ty = old.b + (next.b - old.b) * k - end.b;
                    return new P(a + f * (.64f * dx + .36f * Clamp(tx, -70, 70)), b + f * (.64f * dy + .36f * Clamp(ty, -60, 60)));
                }
                old = next;
            }
        }
        return new P(a + dx * f, b + dy * f);
    }
    float CX
    {
        get
        {
            return side == 1 ? 153 : side == 0 ? 95 : 124;
        }
    }
    float CY
    {
        get
        {
            return side < 2 ? 50 : side == 2 ? 49 : 63;
        }
    }
    float LightY
    {
        get
        {
            return CY - (side == 2 ? 18 : 27);
        }
    }
    float LightX
    {
        get
        {
            return CX + (side == 0 ? 33 : side == 2 ? 18 : -33);
        }
    }
    GraphicsPath Skin()
    {
        var path = new GraphicsPath();
        if (falling)
        {
            FlightPath(path);
            return path;
        }
        if (drag)
        {
            var pts = new P[96];
            for (int i = 0; i < 96; i++)
            {
                double theta = i * Math.PI / 48;
                pts[i] = Warp(CX + 78 * (float)Math.Cos(theta), CY + 38 * (float)Math.Sin(theta));
            }
            path.AddPolygon(pts);
            return path;
        }
        if (side == 3)
        {
            float e = progress;
            float squash = Clamp(dy * .72f + lag * .38f, -9, 20) * e;
            float half = 29 + 76 * e + squash * .57f;
            float tall = 5 + 69 * e - squash;
            float center = 124;
            if (bursting)
            {
                float lift = Ease((burstAge - expandAt - .16f) / 1.07f);
                center += entryX * (1 - e);
                float seedWidth = poolRadius * (1.24f + entryPulse);
                float high = poolRadius * (1.5f - .82f * entryPulse);
                float ripple = (float)Math.Sin(Math.PI * e * 2) * e * (1 - e);
                half = seedWidth + (105 - seedWidth) * e + 12 * ripple;
                tall = high + (74 - high) * lift - 8 * ripple;
            }
            Cap(path, center, 100, half, tall, dx * .36f);
            return path;
        }
        // Depth and width evolve separately. Contact points stay pinned to the edge.
        float t = progress, spread = t * t * (3 - 2 * t), bulge = (float)Math.Sin(t * Math.PI);
        float depth = 5 + (side < 2 ? 179 : 94) * t + lag * t * .75f;
        float r = 30 + 8 * spread;
        float neck = 3 + 22 * spread - 5 * bulge;
        float fall = side < 2 ? 12 * spread + 7 * bulge + lag * .9f : 0;
        float wide = side < 2 ? 14 + 23 * spread : 14 + 64 * spread;
        float mid = depth * (.83f - .24f * spread - .07f * bulge);
        Func<float, float, P> map = (a, b) =>
        {
            float u = side < 2 ? (side == 1 ? 260 - a : a - 12) : 124 + b;
            float v = side < 2 ? 36 + b : (side == 2 ? a - 12 : 100 - a);
            float w = Clamp(a / 70, 0, 1);
            return new P(u + dx * w * .48f, v + dy * w * .45f);
        };
        float n = 21 - 7 * spread - 5 * bulge - lag * .32f;
        float rise = side < 2 ? 0 : -5 * spread;
        if (t < .01f)
        {
            path.AddBezier(map(-1, -30), map(7, -27), map(7, 27), map(-1, 30));
            path.CloseFigure();
            return path;
        }
        path.AddBezier(map(-1, -r), map(neck * .33f, -r + 3), map(neck * .22f, -n), map(neck, -n));
        path.AddBezier(map(neck, -n), map(neck + (mid - neck) * .36f, -n), map(mid * (.96f - .29f * spread), fall - wide + rise), map(mid, fall - wide + rise));
        path.AddBezier(map(mid, fall - wide + rise), map(mid + (depth - mid) * .64f, fall - wide + rise), map(depth, fall - wide * .56f), map(depth, fall));
        path.AddBezier(map(depth, fall), map(depth, fall + wide * .64f), map(mid + (depth - mid) * .58f, fall + wide), map(mid, fall + wide));
        path.AddBezier(map(mid, fall + wide), map(mid * (.96f - .31f * spread), fall + wide), map(neck + (mid - neck) * .39f, n + 12 * spread), map(neck, n + 12 * spread));
        path.AddBezier(map(neck, n + 12 * spread), map(neck * .22f, n + 12 * spread), map(neck * .33f, r - 4), map(-1, r));
        path.CloseFigure();
        return path;
    }
    static void Glow(Graphics g, float x, float y, float r, int alpha)
    {
        using (var p = new GraphicsPath())
        {
            p.AddEllipse(x - r, y - r, r * 2, r * 2);
            using (var b = new PathGradientBrush(p))
            {
                b.CenterColor = Color.FromArgb(alpha, 255, 255, 255);
                b.SurroundColors = new[] { Color.FromArgb(0, 255, 255, 255) };
                g.FillPath(b, p);
            }
        }
    }
    static Color Accent(bool dim)
    {
        return dim ? C("78C9FF") : C("004AAC");
    }
    // Coordinates in this compositor are logical pixels. Capture only the current footprint.
    void Settings(Graphics g)
    {
        var s = g.Save();
        g.TranslateTransform(0, Offset);
        using (var path = Round(1, 1, 246, 152, 28))
            Glass(g, path, true);
        Color tint = panelDark ? Color.White : Ink;
        using (var pen = new Pen(Color.FromArgb(31, tint), .75f))
        {
            g.DrawLine(pen, 24, 54, 224, 54);
            g.DrawLine(pen, 24, 103, 224, 103);
            g.DrawLine(pen, 124, 115, 124, 137);
        }
        for (int i = 0; i < 2; i++)
        {
            int row = 30 + 48 * i;
            using (var pen = new Pen(i == 0 ? Accent(panelDark) : tint, 1.9f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                if (i == 0)
                {
                    g.DrawEllipse(pen, 26, row - 9, 18, 18);
                    Oval(g, pen.Color, 31, row - 4, 8);
                }
                else
                {
                    using (var moon = new GraphicsPath())
                    {
                        moon.AddBezier(37, row - 9, 20, row - 8, 25, row + 15, 40, row + 8);
                        moon.AddBezier(40, row + 8, 42, row + 7, 43, row + 5, 44, row + 3);
                        moon.AddBezier(44, row + 3, 36, row + 5, 32, row - 4, 37, row - 9);
                        g.DrawPath(pen, moon);
                    }
                }
            }
            Label(g, (i == 0 ? df : dr).ToString(), 148, row, 20, tint, "Segoe UI Semibold");
            for (int j = 0; j < 2; j++)
            {
                int px = 93 + j * 111;
                using (var pen = new Pen(pressed == 4 + 2 * i + j ? Accent(panelDark) : tint, 2))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawLine(pen, px - 6, row, px + 6, row);
                    if (j == 1)
                        g.DrawLine(pen, px, row - 6, px, row + 6);
                }
            }
        }
        using (var pen = new Pen(tint, 2.1f))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            g.DrawLine(pen, 56, 121, 67, 132);
            g.DrawLine(pen, 56, 132, 67, 121);
            pen.Color = Accent(panelDark);
            g.DrawLines(pen, new[] { new P(178, 126), new P(184, 132), new P(195, 120) });
        }
        g.Restore(s);
    }
    void PaintDrop(Graphics g)
    {
        using (var p = Skin())
            PaintDrop(g, p);
    }
    void PaintDrop(Graphics g, GraphicsPath path)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        if (panel)
            Settings(g);
        {
            if (bursting)
                smallRadius = poolRadius * (1 - progress);
            Glass(g, path, false);
            smallRadius = 0;
            if (bursting && progress < .75f)
            {
                float rx = poolRadius * (1.24f + entryPulse), ry = poolRadius * (.75f - entryPulse * .5f), c = 124 + entryX;
                using (var p = new Pen(Color.FromArgb((int)(145 * (1 - progress / .75f)), 255, 255, 255), Math.Max(.9f, poolRadius * .05f)))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawBezier(p, c - rx * .49f, 100 - ry * 1.21f, c - rx * .38f, 100 - ry * 1.51f, c - rx * .27f, 100 - ry * 1.62f, c - rx * .13f, 100 - ry * 1.67f);
                }
            }
            if (progress < .96f)
            {
                float a = side == 0 ? -9 : side == 1 ? 257 : 124, b = side == 2 ? -9 : side == 3 ? 97 : 36;
                Glow(g, a, b, 16, 48);
            }
            if (progress < .78f || (falling && flightAge >= .11f))
                return;
            int alpha = (int)(255 * Clamp((progress - .78f) / .21f, 0, 1));
            if (falling)
                alpha = (int)(alpha * (1 - Ease(flightAge / .11f)));
            P center = drag ? Warp(CX, CY) : new P(CX + dx * .48f, CY + dy * .45f + lag * .55f);
            g.TranslateTransform(center.X - CX, center.Y - CY);
            Color fg = Color.FromArgb(alpha, dark ? Color.White : Ink);
            float l = LightX, v = LightY;

            using (var pen = new Pen(Color.FromArgb(alpha * 2 / 3, 255, 255, 255), 1.65f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                float sign = l < CX ? 1 : -1;
                g.DrawBezier(pen, l - 13 * sign, v + 5, l - 6 * sign, v, l + 4 * sign, v - 2, l + 14 * sign, v - 3);

            }
            if (water <= 0)
                return;
            FillWave(g);
            float bx = CX + 25, by = CY;
            Color active = Color.FromArgb(alpha, clock.off ? (dark ? C("71F3C6") : C("00644C")) : Accent(dark));
            using (var brush = new SolidBrush(active))
            using (var neutral = new SolidBrush(fg))
            {
                using (var stop = Round(CX + 44.5f, by - 5.5f, 11, 11, 2.8f))
                    g.FillPath(neutral, stop);
                if (clock.running)
                {
                    for (int i = 0; i < 2; i++)
                        using (var bar = Round(bx - 5.5f + i * 7, by - 7, 4, 14, 1.6f))
                            g.FillPath(brush, bar);
                }
                else
                    using (var play = new GraphicsPath())
                    {
                        play.AddLine(bx - 4.5f, by - 5.8f, bx - 4.5f, by + 5.8f);
                        play.AddBezier(bx - 4.5f, by + 5.8f, bx - 4.5f, by + 7.2f, bx - 3.4f, by + 7.6f, bx - 2.2f, by + 6.9f);
                        play.AddLine(bx - 2.2f, by + 6.9f, bx + 7, by + 1.4f);
                        play.AddBezier(bx + 7, by + 1.4f, bx + 8.1f, by + .6f, bx + 8.1f, by - .6f, bx + 7, by - 1.4f);
                        play.AddLine(bx + 7, by - 1.4f, bx - 2.2f, by - 6.9f);
                        play.AddBezier(bx - 2.2f, by - 6.9f, bx - 3.4f, by - 7.6f, bx - 4.5f, by - 7.2f, bx - 4.5f, by - 5.8f);
                        g.FillPath(brush, play);
                    }
            }
            DrawTime(g, fg);
        }
    }
}
