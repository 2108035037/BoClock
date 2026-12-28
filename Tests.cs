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
    static void Check(bool b)
    {
        if (!b)
            throw new Exception("Check failed");
    }
    void Test()
    {

        using (var bmp = new Bitmap(960, 560))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                using (var bg = new LinearGradientBrush(new R(0, 0, 960, 560), C("B8DAD9"), C("517394"), 54f))
                    g.FillRectangle(bg, 0, 0, 960, 560);
                for (int i = 0; i < 4; i++)
                {
                    var st = g.Save();
                    g.TranslateTransform(2 * (i % 2) * 240 - 40, 280 * (i / 2) + 50);
                    g.ScaleTransform(2, 2);
                    g.SetClip(new R(20, -24, 240, 138));
                    progress = new[] { 0f, .37f, .7f, 1f }[i];
                    PaintDrop(g);
                    g.Restore(st);
                }
            }
            bmp.Save("preview.png");
        }
        Check(clock.Display == "25:00");
        var edgeClock = new Clock();
        Check(!edgeClock.Toggle(0));
        Check(edgeClock.Toggle(1500000) && !edgeClock.running && edgeClock.off);
        Check(!edgeClock.Tick(1500001) && edgeClock.Display == "05:00");
        Check(tones[0].IsLoadCompleted && tones[1].IsLoadCompleted);
        Check(tones[1].Stream.Length > tones[0].Stream.Length && tones[0].Stream.Length > 200000);
        clock.Toggle(0);
        Check(!clock.Tick(1000) && clock.Display == "24:59");
        clock.Toggle(1000);
        clock.Toggle(5000);
        Check(clock.Tick(1504000) && clock.off && clock.Display == "05:00");
        Check(clock.Tick(1804000) && !clock.off && clock.Display == "25:00");
        Check(clock.Tick(5404000) && clock.Display == "25:00");
        clock.Reset();
        Check(Hit(new P(120, 23)) == 2 && Hit(new P(178, 52)) == 1 && Hit(new P(205, 52)) == 3);
        panel = false;
        DockAt(area.Right - 1, area.Top, true);
        Check(Near(new Point(area.Right - 1, area.Top)));
        drag = true;
        dx = 50;
        grab = new P(20, 30);
        Check(Warp(20, 30).X == 20 && Warp(230, 30).X > 270);
        drag = false;
        Render();
        tones[0].Load();
        tones[1].Load();
        dx = dy = 0;
        Toggle();
        Check(clock.running);
        phase = progress = 0;
        speed = 0;
        dirty = true;
        blocked = false;
        StepAt(new Point(area.Left + 300, area.Top + 300));
        using (var film = Skin())
        {
            film.Flatten();
            Check(progress == 0 && film.GetBounds().Width < 8);
        }
        StepAt(new Point(area.Right - 1, area.Top + 45));
        Check(Visible && progress > 0);
        clock.focus = 37;
        StopClock();
        Check(!clock.running && clock.Display == "37:00");
        Hide();
        clock.Reset();
        for (int i = 0; i < 4; i++)
        {
            side = i;
            DockAt(area.Left + area.Width / 2, area.Top + area.Height / 2, false);
            progress = 1;
            using (var shape = Skin())
            {
                if (!shape.IsVisible(CX + 55, CY + 5) || !shape.IsVisible(CX + 45, CY - 5) || !shape.IsVisible(CX + 50, CY) || !shape.IsVisible(LightX, LightY + 1))
                    throw new Exception("Side " + i + " " + shape.IsVisible(CX + 50, CY));
            }
            for (int j = 0; j <= 24; j++)
            {
                progress = j / 24f;
                using (var bmp = new Bitmap(300, 180))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.TranslateTransform(20, 25);
                    PaintDrop(g);
                }
            }
            Check(Near(new Point(i == 0 ? area.Left : i == 1 ? area.Right - 1 : (int)x + 124, i == 2 ? area.Top : i == 3 ? area.Bottom - 1 : (int)y + 44)));
        }
        var mid = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        grab = new P(CX, CY);
        DropAt(mid);
        Check(falling);
        float oldY = y;
        Gravity(.016f);
        Check(y > oldY);
        for (int frame = 0; frame < 300 && falling; frame++)
            Gravity(.016f);
        Check(!falling && side == 3 && Math.Abs(x + CX - mid.X) < 2);
        motion.Clear();
        Track(mid, 0);
        P thrown = ThrowVelocity(new Point(mid.X + 72, mid.Y - 36), 80);
        Check(thrown.X > 700 && thrown.Y < 0);
        Check(ThrowVelocity(mid, 300).IsEmpty);
        Launch(mid.X, mid.Y, thrown);
        float startX = x, startY = y, initialAngle = heading;
        for (int i = 0; i < 7; i++)
            Gravity(.016f);
        Check(x > startX + 50 && y < startY && heading > initialAngle);
        for (int i = 0; i < 14; i++)
            Gravity(.016f);
        Check(fallSpeed > 0 && heading > 0);
        Launch(mid.X, area.Top + 90, new P());
        rng = new Random(1);
        for (int i = 0; i < 300 && falling; i++)
            Gravity(.016f);
        Check(bursting && drops.Count == Count && drops.Any(b => b.U < 0) && drops.Any(b => b.U > 0));
        float originalArea = drops.Sum(b => b.R * b.R);
        for (int i = 0; i < 48; i++)
            Cascade(.08f);
        Check(merges > 0 && Math.Abs(drops.Sum(b => b.R * b.R) - originalArea) < .01f);
        for (int i = 0; i < 120 && bursting; i++)
            Cascade(.08f);
        Check(merges == Count - 1 && !bursting && drops.Count == 0 && water == 1 && phase == 1);
        Hide();
        Check(Edge(new Point(area.Left + 65, mid.Y), area) == -1);
        Check(Edge(new Point(area.Left + 64, mid.Y), area) == 0);
        Check(Edge(new Point(area.Right - 2, mid.Y), area) == 1);
        Check(Edge(new Point(mid.X, area.Top + 2), area) == 2);
        Check(Edge(new Point(mid.X, area.Bottom - 2), area) == 3);
        side = 3;
        y = area.Bottom - 100;
        panel = false;
        df = 25;
        dr = 5;
        clock.focus = 25;
        clock.Reset();
        dx = dy = vx = vy = lagV = 0;
        panel = true;
        Check(Hit(new P(93, Offset + 30)) == 4 && Hit(new P(204, Offset + 78)) == 7);
        dark = panelDark = false;
        lag = 0;
        panel = false;
        drag = true;
        Check(isolated);
        for (int frame = 0; frame < 28; frame++)
        {
            x = area.Left + 100 + frame * 4;
            y = area.Top + 140;
            UpdateScene(time.ElapsedMilliseconds);
            Render();
            System.Threading.Thread.Sleep(7);
        }
        Check(liveFrames > 0);
        drag = false;
        panel = false;
        y = area.Bottom - 100;
        side = 3;
        using (demo = new Bitmap(280, 290))
        {
            using (var g = Graphics.FromImage(demo))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bg = new LinearGradientBrush(new R(0, 0, 280, 290), C("BEDFEB"), C("7B95C2"), 63f))
                    g.FillRectangle(bg, 0, 0, 280, 290);
                using (var b = new LinearGradientBrush(new R(20, 0, 245, 260), C("FCD6BB"), C("D98798"), 60f))
                    g.FillEllipse(b, 55, -25, 185, 240);
                using (var b = new LinearGradientBrush(new R(30, 0, 250, 290), C("FCF3E1"), C("A085BF"), 62f))
                    g.FillEllipse(b, 115, -47, 205, 272);
                using (var b = new LinearGradientBrush(new R(0, 0, 280, 290), C("DCEDFA"), C("7199D2"), 55f))
                    g.FillEllipse(b, -68, 165, 270, 277);
                using (var pen = new Pen(Color.FromArgb(147, 255, 255, 255), 1))
                    for (int i = 0; i < 5; i++)
                        g.DrawEllipse(pen, 109 - i * 5, -62 - i * 4, 211 + i * 10, 294 + i * 9);
            }
            using (var b = new Bitmap(560, 580))
            {
                using (var g = Graphics.FromImage(b))
                {
                    g.DrawImage(demo, 0, 0, 560, 580);
                    g.ScaleTransform(2, 2);
                    g.TranslateTransform(20, 190);
                    PaintDrop(g);
                }
                b.Save("Water-Alpha.png");
            }
        }
        demo = null;
        FollowDisplay(mid, time.ElapsedMilliseconds);
        Check(timer.Hz == RefreshRate(Screen.FromPoint(mid).DeviceName));
        TrayGlass.Verify(this);
        TrayGlass.VerifyAuthors(this);
        File.WriteAllText("checks.log", "PASS; timer, edge, shake, landing, optical layer, tray, contact, support, QR zoom, thanks and icon; background updates=" + liveFrames + "; display=" + timer.Hz + " Hz");
    }
}


partial class Drop
{
    sealed partial class TrayGlass
    {
        public static void Verify(Drop d)
        {
            using (var menu = new TrayGlass(d, 2))
            using (var bg = new Bitmap(920, 820))
            {
                using (var g = Graphics.FromImage(bg))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var air = new LinearGradientBrush(new R(0, 0, 920, 640), C("9AC4DD"), C("EDEBE1"), 71))
                        g.FillRectangle(air, 0, 0, 920, 640);
                    using (var b = new LinearGradientBrush(new R(0, 0, 920, 640), C("FAF4E3"), C("B9D3D8"), 89))
                        g.FillEllipse(b, -592, 154, 1442, 702);
                    using (var b = new LinearGradientBrush(new R(0, 0, 920, 640), C("ACCED5"), C("5A8DAC"), 76))
                        g.FillEllipse(b, -320, 491, 1080, 404);
                    using (var b = new LinearGradientBrush(new R(0, 0, 920, 640), C("F9F2E6"), C("8AB8CF"), 43))
                        g.FillEllipse(b, 310, 312, 1200, 810);
                    using (var b = new LinearGradientBrush(new R(0, 0, 920, 640), C("CFE7EB"), C("4482A4"), 76))
                        g.FillEllipse(b, 518, 447, 1156, 640);
                    using (var mark = WaterIcon(256))
                    using (var icon = mark.ToBitmap())
                    {
                        Check(icon.Width == 256 && icon.GetPixel(0, 0).A == 0);
                        g.DrawImageUnscaled(icon, 88, 184);
                    }
                }
                using (var crop = bg.Clone(new Rectangle(398, 40, menu.Width, menu.Height), PixelFormat.Format32bppArgb))
                    menu.Prepare(crop);
                Check(!menu.dim && menu.HitRow(new Point(96, 2 * RowY(3))) == 3);
                using (var g = Graphics.FromImage(bg))
                {
                    g.TranslateTransform(398, 40);
                    menu.DrawMenu(g);
                }
                bg.Save("Tray.png");
            }
            using (var menu = new TrayGlass(d, 1))
            using (var bg = new Bitmap(MW, MH))
            {
                using (var g = Graphics.FromImage(bg))
                    g.Clear(C("173046"));
                menu.Prepare(bg);
                menu.selected = 0;
                using (var g = Graphics.FromImage(bg))
                    menu.DrawMenu(g);
                Check(menu.dim);
                bg.Save("Tray-dark.png");
            }
            Rectangle work = d.area;
            var p = new Point(work.Right - 1, work.Bottom - 1);
            d.OpenTray(p);
            var m = d.trayPopup;
            Check(m.Visible && work.Contains(m.Bounds));
            var msg = new Message();
            m.ProcessCmdKey(ref msg, Keys.Down);
            Check(m.selected == 0);
            m.ProcessCmdKey(ref msg, Keys.Enter);
            Check(m.IsDisposed && d.clock.running);
            d.OpenTray(p);
            m = d.trayPopup;
            var e = new MouseEventArgs(MouseButtons.Left, 1, 84, RowY(1), 0);
            m.OnMouseDown(e);
            m.OnMouseUp(e);
            Check(m.IsDisposed && !d.clock.running && d.clock.Display == "25:00");
            d.OpenTray(p);
            m = d.trayPopup;
            m.ProcessCmdKey(ref msg, Keys.Escape);
            Check(m.IsDisposed);
        }
    }
}
