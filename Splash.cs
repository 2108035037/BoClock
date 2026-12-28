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
    // One continuous liquid outline. Both the bead and clock use this cap profile.
    static float Dome(float u)
    {
        float r = Math.Max(0, 1 - u * u);
        return r * (.59f + .41f * r);
    }
    static void Cap(GraphicsPath path, float cx, float floor, float half, float height, float lean)
    {
        int count = Math.Max(24, (int)(half * 1.6f));
        P[] pts = new P[count + 1];
        for (int i = 0; i <= count; i++)
        {
            float u = 2f * i / count - 1, z = Dome(u);
            pts[i] = new P(cx + half * u + lean * z, floor - height * z);
        }
        path.AddLines(pts);
        path.CloseFigure();
    }
    const int Count = 9;
    const float FuseTime = .58f;
    class Pearl : Form
    {
        public float X, Y, U, V, R, Delay, Pulse, Rate;
        public bool ground, hiddenFromSample;
        public float fuse, aa, ab, ah, bh, ax, bx;
        public bool Joining
        {
            get
            {
                return fuse > 0;
            }
        }
        public float MixT
        {
            get
            {
                return Ease((1 - fuse / FuseTime - .21f) / .79f);
            }
        }
        public float Half
        {
            get
            {
                return R * (ground ? 1.24f + Pulse : 1);
            }
        }
        public float High
        {
            get
            {
                return R * (ground ? .75f - Pulse * .41f : 1);
            }
        }
        public float LeftReach
        {
            get
            {
                return Joining ? Half + (aa - ax - Half) * (1 - MixT) : Half;
            }
        }
        public float RightReach
        {
            get
            {
                return Joining ? Half + (ab + bx - Half) * (1 - MixT) : Half;
            }
        }
        public float WidthNeeded
        {
            get
            {
                return Math.Max(LeftReach, RightReach);
            }
        }
        public float TopReach
        {
            get
            {
                return Joining ? Math.Max(High, Math.Max(ah, bh)) : High;
            }
        }

        public bool built;
        protected override bool ShowWithoutActivation
        {
            get
            {
                return true;
            }
        }
        protected override CreateParams CreateParams
        {
            get
            {
                var c = base.CreateParams;
                c.ExStyle |= 0x80800A0;
                return c;
            }
        }
        public Pearl()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(-32000, -32000, 4, 4);
        }
        public void Reset(float radius, bool exclude)
        {
            R = radius;
            ground = built = false;
            Pulse = Rate = fuse = 0;
            if (!IsHandleCreated || hiddenFromSample != exclude)
                hiddenFromSample = SetWindowDisplayAffinity(Handle, exclude ? 0x11u : 0u) && exclude;
        }
        // Store both original profiles before replacing their masses by their sum.
        public void Bind(Pearl other)
        {
            float total = R * R + other.R * other.R, ratio = other.R * other.R / total;
            float center = X + (other.X - X) * ratio;
            ax = X - center;
            bx = other.X - center;
            aa = Half;
            ab = other.Half;
            ah = High;
            bh = other.High;
            U = (U + (other.U - U) * ratio) * .58f;
            V = 0;
            X = center;
            R = (float)Math.Sqrt(total);
            Pulse = Rate = 0;
            fuse = FuseTime;
        }
        public void Spring(float dt)
        {
            if (Joining)
            {
                fuse = Math.Max(0, fuse - dt);
                if (fuse == 0)
                    Rate = 4.3f;
            }
            Rate += (-453 * Pulse - 10 * Rate) * dt;
            Pulse += Rate * dt;
            if (Math.Abs(Pulse) + Math.Abs(Rate) < .002f)
                Rate = Pulse = 0;
        }
        public void Profile(GraphicsPath path, float cx, float floor)
        {
            if (!Joining)
            {
                Cap(path, cx, floor, Half, High * 2, 0);
                return;
            }
            float age = 1 - fuse / FuseTime, k = MixT;
            float l = ax - aa, r = bx + ab, lo = ax + aa * .57f, hi = bx - ab * .57f;
            float baseH = Math.Min(ah, bh), thread = baseH * .53f, opening = Ease((age - .13f) / .32f);
            int count = Math.Max(48, (int)((r - l) * 1.65f));
            var pts = new P[(count + 1) * 2];
            for (int i = 0; i <= count; i++)
            {
                float u = (float)i / count, px = l + (r - l) * u;
                float outer = Math.Max(2 * ah * Dome((px - ax) / aa), 2 * bh * Dome((px - bx) / ab));
                float a = Clamp((px - lo) / Math.Max(.1f, hi - lo), 0, 1);
                float arch = 4 * a * (1 - a);
                float bottom = 0;
                if (px > lo && px < hi)
                {
                    float lower = thread * (1 - opening) * arch;
                    float cap = thread + 1.23f + baseH * (opening * .26f + .21f * (1 - arch));
                    float excess = Math.Max(0, .36f * baseH - Math.Abs(outer - cap));
                    outer = Math.Max(outer, cap) + excess * excess / (1.44f * baseH);
                    bottom = lower;
                }
                float q = 2 * u - 1;
                float xx = cx + px * (1 - k) + Half * q * k;
                pts[i] = new P(xx, floor - (outer * (1 - k) + 2 * High * Dome(q) * k));
                pts[pts.Length - 1 - i] = new P(xx, floor - bottom * (1 - k));
            }
            path.AddPolygon(pts);
        }
        protected readonly Surface layer = new Surface();
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                layer.Dispose();
            base.Dispose(disposing);
        }
        Point lastPosition;
        public void Place(Drop owner, bool refresh)
        {
            float dpi = owner.scale, rx = WidthNeeded, ry = TopReach;
            int n = (int)Math.Ceiling((2 * rx + 10) * dpi), m = (int)Math.Ceiling((2 * ry + 10) * dpi);
            Rectangle bounds = owner.area;
            Point pos = new Point(bounds.Left + (int)Math.Round((X - rx - 5) * dpi), ground ? bounds.Bottom - m + (int)Math.Round(5 * dpi) : bounds.Top + (int)Math.Round((Y - ry - 5) * dpi));
            if (built && !Joining && Math.Abs(Pulse) < .002f && !refresh)
            {
                if (pos != lastPosition)
                {
                    if (owner.moves != IntPtr.Zero)
                        owner.moves = DeferWindowPos(owner.moves, Handle, IntPtr.Zero, pos.X, pos.Y, 0, 0, MoveOnly);
                    if (owner.moves == IntPtr.Zero)
                        SetWindowPos(Handle, IntPtr.Zero, pos.X, pos.Y, 0, 0, MoveOnly);
                    lastPosition = pos;
                }
                return;
            }
            {
                using (var g = layer.Begin(n, m, dpi))
                using (var path = new GraphicsPath())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    if (ground)
                        Profile(path, rx + 5, 5 + ry * 2);
                    else
                        path.AddEllipse(5, 5, rx * 2, ry * 2);
                    owner.pearlPos = pos;
                    owner.smallRadius = R;
                    owner.Glass(g, path, false);
                    owner.smallRadius = 0;
                    if (!ground)
                        using (var pen = new Pen(Color.FromArgb(186, 255, 255, 255), Math.Max(.8f, R * .09f)))
                        {
                            pen.StartCap = pen.EndCap = LineCap.Round;
                            g.DrawArc(pen, 5 + .25f * rx, 5 + .23f * ry, 1.5f * rx, 1.52f * ry, 218, 42);
                        }
                    else
                        using (var pen = new Pen(Color.FromArgb((int)(145 * MixT), 255, 255, 255), Math.Max(.9f, R * .05f)))
                        {
                            pen.StartCap = pen.EndCap = LineCap.Round;
                            g.DrawBezier(pen, rx + 5 - Half * .49f, 5 + ry * .79f, rx + 5 - Half * .38f, 5 + ry * .49f, rx + 5 - Half * .27f, 5 + ry * .38f, rx + 5 - Half * .13f, 5 + ry * .33f);
                        }
                }
                layer.Present(Handle, pos, new Size(n, m));
                lastPosition = pos;
            }
            built = true;
            if (!Visible)
                Show();
        }
    }
    readonly List<Pearl> pool = new List<Pearl>();
    void WarmOne()
    {
        if (pool.Count >= Count)
            return;
        var b = new Pearl();
        b.Reset(7, isolated);
        pool.Add(b);
        // The first layered-window show is expensive. Spread that work over idle ticks.
#if !PHYSICS_ONLY
        b.Show();
        b.Hide();
#endif
    }
    [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int count);
    [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr batch);
    IntPtr moves;
    void PaintPearls()
    {
        if (drops.Count == 0)
            return;
        if (AcceptScene())
            pearlFrames++;
        if (isolated && burstAge >= sampleAt && drops.All(b => b.hiddenFromSample))
        {
            bool air = drops.Any(b => !b.ground);
            int pad = air ? 145 : 48;
            int l = (int)Math.Floor((drops.Min(b => b.X - b.WidthNeeded) - pad) * scale);
            int t = (int)Math.Floor((drops.Min(b => b.Y - b.TopReach) - pad) * scale);
            int r = (int)Math.Ceiling((drops.Max(b => b.X + b.WidthNeeded) + pad) * scale);
            int d = (int)Math.Ceiling((drops.Max(b => b.Y + b.TopReach) + pad) * scale);
            var roi = Rectangle.Intersect(area, Rectangle.FromLTRB(area.Left + l, area.Top + t, area.Left + r, area.Top + d));
            sampleAt = burstAge + (air ? .083f : .118f);
            Snapshot(roi);
        }
        try
        {
            int groups = Math.Max(2, (timer.Hz + 19) / 20);
            moves = BeginDeferWindowPos(drops.Count);
            refreshGroup = (refreshGroup + 1) % groups;
            for (int i = 0; i < drops.Count && i <= burstAge * 185; i++)
                drops[i].Place(this, i % groups == refreshGroup);
        }
        finally
        {
            if (moves != IntPtr.Zero)
                EndDeferWindowPos(moves);
            moves = IntPtr.Zero;
            smallRadius = 0;
        }
    }
    readonly List<Pearl> floorDrops = new List<Pearl>(Count);
    void MergeFloor(float h, float w, float dt)
    {
        floorDrops.Clear();
        foreach (var b in drops)
            if (b.ground)
                floorDrops.Add(b);
        floorDrops.Sort((a, b) => a.X < b.X ? -1 : (a.X > b.X ? 1 : 0));
        for (int i = 1; i < floorDrops.Count; i++)
        {
            Pearl a = floorDrops[i - 1], b = floorDrops[i];
            float gap = b.X - b.LeftReach - a.X - a.RightReach;
            if (gap > 44)
                continue;
            float proportion = b.R * b.R / (a.R * a.R + b.R * b.R);
            if (a.Joining || b.Joining)
            {
                if (gap < 1)
                {
                    float shift = 1 - gap;
                    a.X = Math.Max(a.LeftReach, a.X - shift * proportion);
                    b.X = Math.Min(w - b.RightReach, Math.Max(a.X + a.RightReach + b.LeftReach + 1, b.X + shift * (1 - proportion)));
                    if (a.U > b.U)
                    {
                        float drift = a.U + (b.U - a.U) * proportion;
                        a.U = b.U = drift;
                    }
                }
                continue;
            }
            float reach = Clamp(6 + Math.Min(a.R, b.R) * .48f, 7, 15);
            if (gap <= reach)
            {
                a.Bind(b);
                a.X = Clamp(a.X, a.LeftReach, w - a.RightReach);
                a.Y = h - a.High;
                b.Hide();
                drops.Remove(b);
                merges++;
                floorDrops.RemoveAt(i--);
            }
            else
            {
                float pull = Ease((44 - gap) / (44 - reach)) * 1450 * dt;
                a.U += pull * proportion;
                b.U -= pull * (1 - proportion);
            }
        }
    }
    List<Pearl> drops = new List<Pearl>();
    Random rng = new Random();
    float burstAge = -1, joinX, water = 1, poolRadius;
    int rebounds;
    bool bursting
    {
        get
        {
            return burstAge >= 0;
        }
    }
    void ClearDrops()
    {
        foreach (var b in drops)
            b.Hide();
        drops.Clear();
        floorDrops.Clear();
        ReleaseScene();
        burstAge = expandAt = -1;
        sampleAt = 0;
        water = 1;
    }
    void Scatter(Point p, P direction, bool impact = false)
    {
        float cx = p.X + (CX - grab.X) * scale, cy = p.Y + (CY - grab.Y) * scale;
        if (impact)
        {
            cx = p.X;
            cy = p.Y - 12 * scale;
        }
        pressed = -1;
        drag = falling = panel = false;
        Capture = false;
        trail.Clear();
        ClearDrops();
        area = Screen.FromPoint(p).WorkingArea;
        float w = area.Width / scale, h = area.Height / scale;
        joinX = Clamp((cx - area.Left) / scale, 136, w - 136);
        float from = (float)Math.Atan2(direction.Y, direction.X);
        float strength = Clamp((float)Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y) * .78f, 780, 1780);
        burstAge = water = 0;
        merges = pearlFrames = rebounds = 0;
        dx = dy = vx = vy = lag = lagV = speed = 0;
        phase = progress = 0;
        side = 3;
        DockAt(area.Left + joinX * scale, area.Bottom - 1, false);
        animLast = time.ElapsedMilliseconds;
        Hide();
        timer.Animate();
        try
        {
            for (int i = 0; i < Count; i++)
            {
                float size = i == 0 ? 16 : 4.5f + 9 * (float)Math.Pow(rng.NextDouble(), 1.45);
                if (pool.Count <= i)
                    WarmOne();
                var b = pool[i];
                b.Reset(size, isolated);
                drops.Add(b);
                float theta = from + (float)(rng.NextDouble() - .5) * (i % 4 == 0 ? 3.1f : 1.7f);
                float power = strength * (.45f + (float)rng.NextDouble() * .85f);
                b.U = (float)Math.Cos(theta) * power;
                b.V = (float)Math.Sin(theta) * power - 60;
                if (impact)
                {
                    float ratio = (i / (float)(Count - 1)) * 2 - 1;
                    b.U = ratio * (.38f * strength + 210) + direction.X * .28f;
                    b.V = -(float)(.27 + .47 * rng.NextDouble()) * strength * (1 - .38f * Math.Abs(ratio));
                }
                b.X = Clamp((cx - area.Left) / scale, size, w - size);
                b.Y = Clamp((cy - area.Top) / scale, size, h - size);
                b.Delay = (float)rng.NextDouble() * .38f;
            }
#if !PHYSICS_ONLY
            PaintPearls();
#endif
        }
        catch { ClearDrops(); phase = progress = 1; Show(); dirty = true; }
    }
    static float Ease(float k)
    {
        k = Clamp(k, 0, 1);
        return k * k * (3 - 2 * k);
    }
    float expandAt = -1, entryPulse, entryX;
    void Cascade(float dt)
    {
        float w = area.Width / scale, h = area.Height / scale;
        burstAge += dt;
        if (expandAt < 0)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(dt / .008f));
            float step = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                foreach (var b in drops)
                {
                    if (b.ground)
                    {
                        b.Spring(step);
                        float pull = Ease((burstAge - 1.8f - b.Delay) / 1.56f);
                        // Damped horizontal return. Capture force acts before contact.
                        float goal = (joinX - b.X) * pull * 3.5f;
                        b.U += (goal - b.U) * step * (4 + pull * 3);
                        b.X += b.U * step;
                        b.Y = h - b.High;
                    }
                    else
                    {
                        b.V += 2520 * step;
                        b.U *= 1 - .27f * step;
                        b.X += b.U * step;
                        b.Y += b.V * step;
                        if (b.Y < b.R)
                        {
                            b.Y = b.R;
                            b.V = Math.Abs(b.V) * .67f;
                            rebounds++;
                        }
                        if (b.Y >= h - b.R && b.V > 0)
                        {
                            b.Y = h - b.R;
                            b.U *= .72f;
                            b.V = -b.V * .32f;
                            rebounds++;
                            if (Math.Abs(b.V) < 145)
                            {
                                b.ground = true;
                                b.V = 0;
                                b.Pulse = .21f;
                                b.Y = h - b.High;
                                b.built = false;
                            }
                        }
                    }
                    if (b.X < b.LeftReach || b.X > w - b.RightReach)
                    {
                        b.X = Clamp(b.X, b.LeftReach, w - b.RightReach);
                        b.U *= -.60f;
                        rebounds++;
                    }
                }
                MergeFloor(h, w, step);
            }
#if !PHYSICS_ONLY
            PaintPearls();
#endif
            var lastDrop = drops[0];
            if (drops.Count == 1 && lastDrop.ground && !lastDrop.Joining && burstAge > 2.55f &&
               Math.Abs(lastDrop.X - joinX) < 3 && Math.Abs(lastDrop.Pulse) < .017f && Math.Abs(lastDrop.Rate) < .55f)
            {
                poolRadius = lastDrop.R;
                entryPulse = lastDrop.Pulse;
                entryX = lastDrop.X - joinX;
                expandAt = burstAge;
                ReleaseScene();
            }
            else
                return;
        }
#if !PHYSICS_ONLY
        UpdateScene(time.ElapsedMilliseconds);
#endif
        float elapsed = burstAge - expandAt;
        float k = Ease(elapsed / 1.22f);
        phase = progress = k;
        water = Ease((elapsed - .93f) / 1.04f);
        lag = 0;
#if !PHYSICS_ONLY
        Render();
        if (!Visible)
            Show();
#endif
        if (drops.Count > 0)
        {
            drops[0].Hide();
            drops.Clear();
        }
        if (elapsed >= 2.03f)
        {
            ClearDrops();
            lag = 0;
            phase = progress = 1;
            until = time.ElapsedMilliseconds + 1600;
            dirty = true;
            if (tray != null)
                Save();
        }
    }
    void FillWave(Graphics g)
    {
        if (water >= 1)
            return;
        float line = CY + 19 - water * 40;
        using (var region = new GraphicsPath())
        {
            var pts = new List<P>();
            for (int i = -96; i <= 96; i += 2)
                pts.Add(new P(CX + i, line + 2.1f * (float)Math.Sin(i * .117 + water * 9) + 1.7f * (float)Math.Cos(i * .054 - water * 12)));
            pts.Add(new P(CX + 96, CY + 42));
            pts.Add(new P(CX - 96, CY + 42));
            region.AddPolygon(pts.ToArray());
            g.SetClip(region, CombineMode.Intersect);
        }
    }
}
