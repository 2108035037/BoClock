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
    float fallSpeed;
    int Edge(Point mouse, Rectangle bounds)
    {
        int[] gaps = { Math.Abs(mouse.X - bounds.Left), Math.Abs(bounds.Right - 1 - mouse.X), Math.Abs(mouse.Y - bounds.Top), Math.Abs(bounds.Bottom - 1 - mouse.Y) };
        return gaps.Min() <= 64 * scale ? Array.IndexOf(gaps, gaps.Min()) : -1;
    }
    void DropAt(Point mouse)
    {
        last = time.ElapsedMilliseconds;
        area = Screen.FromPoint(mouse).WorkingArea;
        int edge = Edge(mouse, area);
        float cx = mouse.X + (CX - grab.X) * scale, cy = mouse.Y + (CY - grab.Y) * scale;
        drag = false;
        phase = progress = 1;
        speed = lag = lagV = 0;
        dx = dy = vx = vy = 0;

        if (edge < 0)
        {
            Launch(cx, cy, ThrowVelocity(mouse, time.ElapsedMilliseconds));
        }
        else
        {
            side = edge;
            DockAt(Clamp(cx, area.Left, area.Right - 1), Clamp(cy, area.Top, area.Bottom - 1), false);
            dx = Clamp((cx - x) / scale - CX, -76, 76);
            dy = Clamp((cy - y) / scale - CY, -70, 70);
            Land();
        }
        dirty = true;
        timer.Animate();
    }
    void Land()
    {
        falling = false;
        fallSpeed = 0;
        until = time.ElapsedMilliseconds + 1100;
        if (tray != null)
            Save();
    }
    float horiz, heading, flightAge, launchTop;
    readonly List<Sample> motion = new List<Sample>();
    void Track(Point p, long t)
    {
        motion.Add(new Sample { a = p.X / scale, b = p.Y / scale, t = t });
        while (motion.Count > 1 && motion[0].t < t - 105)
            motion.RemoveAt(0);
    }
    P ThrowVelocity(Point p, long t)
    {
        Track(p, t);
        var a = motion[0];
        var b = motion[motion.Count - 1];
        float secs = Math.Max(24, t - a.t) / 1000f;
        float u = (b.a - a.a) / secs, v = (b.b - a.b) / secs;
        float speed = (float)Math.Sqrt(u * u + v * v);
        if (speed < 105)
            return new P();
        float f = Math.Min(.92f, 1650 / speed);
        return new P(u * f, v * f);
    }
    void Launch(float cx, float cy, P v)
    {
        falling = true;
        flightAge = 0;
        horiz = v.X;
        fallSpeed = v.Y;
        heading = v.IsEmpty ? (float)Math.PI / 2 : (float)Math.Atan2(fallSpeed, horiz);
        x = Clamp(cx, area.Left + 66 * scale, area.Right - 66 * scale) - CX * scale;
        y = Math.Max(cy, area.Top + 55 * scale) - CY * scale;
        launchTop = (y - area.Top) / scale + CY;
    }
    void Gravity(float dt)
    {
        int n = Math.Max(1, (int)Math.Ceiling(dt / .008f));
        float step = dt / n;
        for (int i = 0; i < n && falling; i++)
        {
            flightAge += step;
            float u = (x - area.Left) / scale + CX, v = (y - area.Top) / scale + CY;
            float width = area.Width / scale, height = area.Height / scale;
            horiz *= 1 - .16f * step;
            u += horiz * step;
            v += (fallSpeed + 1120 * step) * step;
            fallSpeed = Math.Min(2200, fallSpeed + 2240 * step);
            float angle = (float)Math.Atan2(fallSpeed, horiz);
            float diff = angle - heading;
            heading += (float)Math.Atan2(Math.Sin(diff), Math.Cos(diff)) * (1 - (float)Math.Exp(-10 * step));
            float hw = 43 + 13 * Math.Abs((float)Math.Cos(heading)), hh = 43 + 12 * Math.Abs((float)Math.Sin(heading));
            if (u < hw || u > width - hw)
            {
                u = Clamp(u, hw, width - hw);
                horiz = (u == hw ? 1 : -1) * Math.Abs(horiz) * .59f;
            }
            if (v < hh)
            {
                v = hh;
                fallSpeed = Math.Abs(fallSpeed) * .42f;
            }
            launchTop = Math.Min(launchTop, v);
            x = area.Left + (u - CX) * scale;
            y = area.Top + (v - CY) * scale;
            if (v + hh >= height && fallSpeed > 0)
            {
                float cx = area.Left + u * scale;
                if (v - launchTop > height * .54f && fallSpeed > 1050)
                {
                    Scatter(new Point((int)cx, area.Bottom - 1), new P(horiz, fallSpeed), true);
                    return;
                }
                side = 3;
                DockAt(cx, area.Bottom - 1, false);
                dx = Clamp((cx - x) / scale - CX, -70, 70);
                dy = Clamp(fallSpeed * .016f, 5, 26);
                vy = -45;
                lag = 5;
                lagV = -18;
                Land();
            }
        }
        dirty = true;
    }
    void FlightPath(GraphicsPath p)
    {
        // Local +X is the rounded leading edge. The tail follows the velocity with a lag.
        float f = Ease(flightAge / .13f), stretch = Clamp((Math.Abs(horiz) + Math.Abs(fallSpeed)) / 1800, 0, 1);
        float nose = 48 + 7 * stretch, tail = 61 + 18 * stretch, r = 45 - 5 * stretch;
        p.AddBezier(-tail, 0, -tail * .54f, -5, -r * .52f, -r, 5, -r);
        p.AddBezier(5, -r, 31, -r, nose, -r * .61f, nose, 0);
        p.AddBezier(nose, 0, nose, r * .61f, 31, r, 5, r);
        p.AddBezier(5, r, -r * .52f, r, -tail * .54f, 5, -tail, 0);
        p.CloseFigure();
        using (var tr = new Matrix())
        {
            tr.Translate(CX, CY);
            tr.Rotate(heading * 180 / (float)Math.PI);
            p.Transform(tr);
        }
        if (f < 1)
        {
            // Blend the held ellipse into the rotating flight path without snapping.
            var pts = p.PathPoints;
            for (int i = 0; i < pts.Length; i++)
            {
                double a = heading + Math.PI + (i / 3) * Math.PI * .5;
                if (i % 3 == 2)
                    a += Math.PI * .5;
                double tangent = i % 3 == 0 ? 0 : i % 3 == 1 ? .552285 : -.552285;
                float ox = CX + 78 * (float)(Math.Cos(a) - tangent * Math.Sin(a));
                float oy = CY + 38 * (float)(Math.Sin(a) + tangent * Math.Cos(a));
                pts[i] = new P(ox + (pts[i].X - ox) * f, oy + (pts[i].Y - oy) * f);
            }
            p.Reset();
            p.AddBeziers(pts);
            p.CloseFigure();
        }
    }
    // A shake needs four fast strokes, including three clear reversals.
    class Gesture
    {
        Point start; long stamp, lastTurn; int turns; float ux, uy;
        public void Reset(Point p, long now)
        {
            start = p;
            stamp = lastTurn = now;
            turns = 0;
            ux = uy = 0;
        }
        public bool Push(Point p, long now, float dpi, out P v)
        {
            v = new P();
            float a = (p.X - start.X) / dpi, b = (p.Y - start.Y) / dpi;
            double len = Math.Sqrt(a * a + b * b);
            long ms = now - stamp;
            if (ms > 205 || now - lastTurn > 380)
            {
                Reset(p, now);
                return false;
            }
            if (len < 52 || ms < 8)
                return false;
            start = p;
            stamp = now;
            if (len * 1000 / ms < 680)
            {
                Reset(p, now);
                return false;
            }
            float u = (float)(a / len), w = (float)(b / len);
            if (ux * u + uy * w < -.48f)
            {
                turns++;
                lastTurn = now;
            }
            else if (ux == 0 && uy == 0)
                lastTurn = now;
            ux = u;
            uy = w;
            v = new P(a * 1000 / ms, b * 1000 / ms);
            return turns >= 3;
        }
    }
    Gesture gesture = new Gesture();

}
