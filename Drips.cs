using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading;
using System.Windows.Forms;
using P = System.Drawing.PointF;

partial class Drop
{
    // The attached bead and the detached ones live independently of the
    // large clock. They share the same glass shader and click-through layers.
    readonly List<Dew> dewPool = new List<Dew>(3);
    Dew bud;
    long releaseAt;
    int dripsReleased, dripsLanded;
    long retractBudAt;
    float budProgress;
    bool Dripping
    {
        get
        {
            return bud != null;
        }
    }
    bool HasFallingDrip
    {
        get
        {
            foreach (var d in dewPool)
                if (d.Active && d != bud)
                    return true;
            return false;
        }
    }
    P hoverPoint;
    bool overDrop;
    int hoverSide = -1;
    bool OverGlass(P p)
    {
        if (p != hoverPoint || side != hoverSide || speed != 0 || lag != 0)
        {
            hoverPoint = p;
            hoverSide = side;
            using (var skin = Skin())
                overDrop = skin.IsVisible(p);
        }
        return overDrop;
    }

    P DewAnchor()
    {
        // Evaluate the same bottom contact point as Skin() at full opening.
        float u = side == 2 ? 124 : side == 0 ? .59f * (184 + .75f * lag) - 12 :
            260 - .59f * (184 + .75f * lag);
        float v = side == 2 ? 87 + .75f * lag : 85 + .9f * lag;
        return new P(x + (u + dx * .48f) * scale, y + (v + dy * .45f) * scale);
    }
    Dew NewBud(P at)
    {
        Dew bead = null;
        foreach (var d in dewPool)
            if (!d.Active)
            {
                bead = d;
                break;
            }
        if (bead == null)
        {
            bead = new Dew();
            dewPool.Add(bead);
        }
        float room = (area.Bottom - at.Y) / scale;
        float r = Math.Min(5.6f + .34f * (float)Math.Sin(dripsReleased * 2.4), room / 3.6f);
        bead.StartAt(at, Math.Max(2.5f, r), scale, area, isolated);
        return bead;
    }
    void UpdateDrips(long now, bool enabled)
    {
        foreach (var drop in dewPool)
            if (drop.Active && drop != bud)
                drop.Flight(this, now);

        if (!enabled)
        {
            if (bud != null)
            {
                // Draw the unfinished bead back into the surface on pointer leave.
                if (retractBudAt == 0)
                    retractBudAt = now;
                float u = (now - retractBudAt) / 135f;
                if (u < 1 && phase >= .98f && clock.off && clock.running && !bursting &&
                    !falling && !drag && side < 3 && !panel && bud.Visible)
                {
                    bud.Grow(this, now, DewAnchor(), budProgress * (1 - Ease(u)));
                    return;
                }
                bud.Finish();
                bud = null;
            }
            retractBudAt = 0;
            releaseAt = 0;
            return;
        }
        if (retractBudAt != 0)
        {
            if (bud != null)
                bud.Finish();
            bud = null;
            retractBudAt = 0;
        }
        P at = DewAnchor();
        if (bud == null)
        {
            releaseAt = now + 1000;
            bud = NewBud(at);
        }
        if (now >= releaseAt)
        {
            // Keep a fixed beat across refresh rates. Never replay missed drops after sleep.
            bud.Detach(at, now);
            dripsReleased++;
            bud.Flight(this, now);
            releaseAt += 1000;
            if (releaseAt <= now + 100)
                releaseAt = now + 1000;
            bud = NewBud(at);
        }
        budProgress = 1 - (releaseAt - now) * .001f;
        bud.Grow(this, now, at, budProgress);
    }

    sealed class Dew : Pearl
    {
        const float Center = 20, GravityRate = 2240;
        int floor;
        float dpi, launchX, launchY;
        long freed, nextTexture;
        bool landed;
        double impact;
        public bool Active;
        public volatile Bitmap Strip;
        public Rectangle Track;
        int generation;
        readonly object gate = new object();

        public void StartAt(P at, float radius, float scale, Rectangle bounds, bool exclude)
        {
            Reset(radius, exclude);
            Active = true;
            landed = false;
            dpi = scale;
            floor = bounds.Bottom;
            nextTexture = 0;
            // The whole straight trajectory needs just one narrow, asynchronous sample.
            if (!hiddenFromSample || !exclude)
                return;
            int pad = (int)Math.Ceiling(32 * scale);
            var crop = Rectangle.Intersect(bounds, Rectangle.FromLTRB((int)at.X - pad,
                    (int)at.Y - pad, (int)at.X + pad, floor));
            if (crop.Width <= 0 || crop.Height <= 0)
                return;
            Track = crop;
            int id = generation;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap sample = null;
                try
                {
                    sample = new Bitmap(crop.Width, crop.Height, PixelFormat.Format32bppRgb);
                    using (var g = Graphics.FromImage(sample))
                        g.CopyFromScreen(crop.Location, Point.Empty, crop.Size, CopyPixelOperation.SourceCopy);
                    lock (gate)
                    {
                        if (id == generation)
                        {
                            Strip = sample;
                            sample = null;
                        }
                    }
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (ArgumentException) { }
                finally { if (sample != null) sample.Dispose(); }
            });
        }
        void ReleaseStrip()
        {
            lock (gate)
            {
                generation++;
                if (Strip != null)
                    Strip.Dispose();
                Strip = null;
            }
        }
        public void Finish()
        {
            Active = false;
            if (Visible)
                Hide();
            ReleaseStrip();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                ReleaseStrip();
            base.Dispose(disposing);
        }
        public void Detach(P at, long now)
        {
            freed = now;
            nextTexture = 0;
            launchX = at.X;
            launchY = at.Y + 2.27f * R * dpi;
            double distance = Math.Max(0, (floor - launchY) / dpi - R);
            impact = (Math.Sqrt(42 * 42 + 2 * GravityRate * distance) - 42) / GravityRate;
        }
        public void Grow(Drop owner, long now, P at, float t)
        {
            if (t < .025f)
            {
                if (Visible)
                    Hide();
                return;
            }
            if (now < nextTexture)
                return;
            nextTexture = now + (t < .7f ? 28 : 13);
            Draw(owner, at, t, -1, -1, (byte)(255 * Ease(t / .18f)));
        }
        public void Flight(Drop owner, long now)
        {
            float t = (now - freed) * .001f;
            float contact = t - (float)impact;
            if (contact >= 0 && !landed)
            {
                landed = true;
                nextTexture = 0;
                owner.dripsLanded++;
            }
            if (contact > .46f)
            {
                Finish();
                return;
            }
            float py = landed ? floor : launchY + dpi * (42 + .5f * GravityRate * t) * t;
            P at = new P(launchX, py);
            var pt = Origin(at);
            if (!landed && Visible)
                SetWindowPos(Handle, IntPtr.Zero, pt.X, pt.Y, 0, 0, MoveOnly);
            if (now < nextTexture)
                return;
            nextTexture = now + (landed || t < .15f ? 14 : 26);
            byte opacity = (byte)(255 * (1 - Ease((contact - .19f) / .27f)));
            Draw(owner, at, -1, t, contact, opacity);
        }
        Point Origin(P at)
        {
            return new Point((int)Math.Round(at.X - Center * dpi),
                (int)Math.Round(at.Y - Center * dpi));
        }
        // A sessile neck narrows under tension. The pointed end follows the
        // round nose, then retracts when surface tension recoils after release.
        static void Outline(GraphicsPath p, float r, float growth, float flight, float contact)
        {
            float c = Center;
            if (growth >= 0)
            {
                float g = Ease(growth), pull = Ease((growth - .64f) / .36f);
                float width = r * (.48f + .52f * Ease(growth * 1.42f));
                float height = r * (.17f + 1.54f * g + 1.56f * pull);
                float waist = width * (1 - .93f * pull);
                float foot = r * (1.5f - .7f * pull);
                float y = c + height, shoulder = y - Math.Min(height * .48f, width);
                p.AddBezier(c - foot, c - 2, c - foot, c, c - waist, c, c - waist, c + height * .24f);
                p.AddBezier(c - waist, c + height * .24f, c - waist, c + height * .33f, c - width, shoulder - width * .28f, c - width, shoulder);
                p.AddBezier(c - width, shoulder, c - width, y - (y - shoulder) * .44f, c - width * .54f, y, c, y);
                p.AddBezier(c, y, c + width * .54f, y, c + width, y - (y - shoulder) * .44f, c + width, shoulder);
                p.AddBezier(c + width, shoulder, c + width, shoulder - width * .28f, c + waist, c + height * .33f, c + waist, c + height * .24f);
                p.AddBezier(c + waist, c + height * .24f, c + waist, c, c + foot, c, c + foot, c - 2);
                p.CloseFigure();
                return;
            }
            if (contact >= 0)
            {
                float pulse = (float)(Math.Exp(-9 * contact) * Math.Sin(36 * contact));
                float width = r * (1.14f + .85f * pulse + .67f * Ease(contact / .35f));
                float height = r * (1.82f - .72f * pulse - 1.72f * Ease(contact / .44f));
                Cap(p, c, c, width, Math.Max(.22f, height), 0);
                return;
            }
            float recoil = (float)(Math.Exp(-13 * flight) * Math.Cos(39 * flight));
            float speed = Clamp(flight * 1.15f, 0, 1);
            float half = r * (1 - .11f * speed - .07f * recoil);
            float top = c - r * (1 + 1.12f * recoil + .59f * speed);
            float tip = r * (.45f * Ease(flight / .11f) * (1 - .8f * speed));
            p.AddBezier(c, top, c - tip, top, c - half, c - r * .52f, c - half, c);
            p.AddBezier(c - half, c, c - half, c + r * .56f, c - half * .55f, c + r, c, c + r);
            p.AddBezier(c, c + r, c + half * .55f, c + r, c + half, c + r * .56f, c + half, c);
            p.AddBezier(c + half, c, c + half, c - r * .52f, c + tip, top, c, top);
            p.CloseFigure();
        }
        void Draw(Drop owner, P at, float growth, float flight, float contact, byte opacity)
        {
            int n = (int)Math.Ceiling(44 * dpi);
            Point origin = Origin(at);
            using (var g = layer.Begin(n, n, dpi))
            {
                g.TranslateTransform((at.X - origin.X) / dpi - Center, (at.Y - origin.Y) / dpi - Center);
                PaintDew(owner, g, growth, flight, contact, origin);
            }
            layer.Present(Handle, origin, new Size(n, n), opacity);
            if (!Visible)
                Show();
        }
        public void PaintDew(Drop owner, Graphics g, float growth, float flight, float contact, Point origin)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var outline = new GraphicsPath())
            {
                Outline(outline, R, growth, flight, contact);
                if (growth >= 0)
                    g.SetClip(new RectangleF(0, Center - .9f, 44, 24), CombineMode.Intersect);
                if (contact >= 0)
                    g.SetClip(new RectangleF(0, 0, 44, Center), CombineMode.Intersect);
                owner.pearlPos = origin;
                owner.smallRadius = R;
                try
                {
                    owner.Glass(g, outline, false, null, this);
                }
                finally { owner.smallRadius = 0; }
                var box = outline.GetBounds();
                if (box.Height < 3)
                    return;
                float w = Math.Min(R, box.Height * .47f);
                float y = box.Bottom - w * 1.55f;
                using (var pen = new Pen(Color.FromArgb(186, Color.White), Math.Max(.75f, R * .14f)))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, Center - w * .74f, y, w * 1.52f, w * 1.42f, 207, 52);
                }
            }
        }
    }
}
