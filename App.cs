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

[assembly: System.Reflection.AssemblyTitle("泊时钟 Alpha")]
[assembly: System.Reflection.AssemblyProduct("泊时钟 Alpha")]
[assembly: System.Reflection.AssemblyDescription("泊时钟 Alpha · 液态玻璃专注时钟")]
// Display Alpha in the Windows Details tab as well as the product name.
[assembly: System.Reflection.AssemblyFileVersion("Alpha")]
[assembly: System.Reflection.AssemblyInformationalVersion("Alpha")]
[assembly: System.Reflection.AssemblyCompany("Broken Motto")]

class Clock
{
    public int focus = 25, rest = 5, left = 1500000;
    public bool running, off;
    long end;
    public int Total
    {
        get
        {
            return (off ? rest : focus) * 60000;
        }
    }
    public void Reset()
    {
        running = off = false;
        left = Total;
    }
    public bool Tick(long now)
    {
        if (!running)
            return false;
        bool bell = now >= end;
        if (bell)
        {
            long cycle = (focus + rest) * 60000;
            end += (now - end) / cycle * cycle;
            do
            {
                off = !off;
                end += Total;
            } while (end <= now);
        }
        left = (int)(end - now);
        return bell;
    }
    public bool Toggle(long now)
    {
        bool boundary = running && Tick(now);
        if (!running)
            end = now + left;
        running = !running;
        return boundary;
    }
    public string Display
    {
        get
        {
            int s = (left + 999) / 1000;
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
    }
}
partial class Drop : Form
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dc, ref Point pt, ref Size sz, IntPtr src, ref Point zero, int key, ref int blend, int flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr b);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr b);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    protected override CreateParams CreateParams
    {
        get
        {
            var c = base.CreateParams;
            c.ExStyle |= 0x80000 | 0x80 | 0x8000000;
            return c;
        }
    }
    protected override bool ShowWithoutActivation
    {
        get
        {
            return true;
        }
    }
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint mode);
    bool isolated;
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        isolated = SetWindowDisplayAffinity(Handle, 0x11);
    }
    const string ProductTitle = "泊时钟 Alpha";
    const int W = 248, H = 88;
    float scale = 1, x, y, progress = 1, speed, dx, dy, vx, vy;
    int side = 1, df, dr, pressed = -1, prev = -1;
    bool panel, drag, blocked, dirty = true;
    P grab, down;
    struct Sample
    {
        public long t; public float a, b;
    }
    List<Sample> trail = new List<Sample>();
    Rectangle area;
    bool dark;
    Clock clock = new Clock();
    Stopwatch time = Stopwatch.StartNew();
    long last, until, leave, animLast;
    NotifyIcon tray;
    readonly SoundPlayer[] tones = { Cue("Pond.wav"), Cue("Spring.wav") };
    string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LittlePomodoro", "settings.txt");
    static float Clamp(float n, float a, float b)
    {
        return Math.Max(a, Math.Min(b, n));
    }
    // Embed the PCM in the exe. Play() never waits for a file or network read.
    static SoundPlayer Cue(string name)
    {
        using (var resource = typeof(Drop).Assembly.GetManifestResourceStream(name))
        {
            var pcm = new MemoryStream((int)resource.Length);
            resource.CopyTo(pcm);
            pcm.Position = 0;
            var sound = new SoundPlayer(pcm);
            sound.Load();
            return sound;
        }
    }
#if BREAK_PROBE
    int alertCount;
    bool lastAlertRest;
#endif
    bool deferredReveal;
    void PhaseChanged()
    {
        if (bursting || falling || drag)
            deferredReveal = true;
        else
            Reveal(4200);
#if BREAK_PROBE
        alertCount++;
        lastAlertRest = clock.off;
#else
        try
        {
            tones[clock.off ? 1 : 0].Play();
        }
        catch (Exception) { SystemSounds.Asterisk.Play(); }
#endif
    }
    public Drop(bool test)
    {
        Text = ProductTitle;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
            scale = g.DpiX / 96f;
        area = Screen.PrimaryScreen.WorkingArea;
        x = area.Right - (W + 12) * scale;
        y = area.Top + 12 * scale;
        if (test)
        {
            scale = 1;
            return;
        }
        try
        {
            var t = File.ReadAllLines(config).Select(int.Parse).ToArray();
            if (t.Length == 5)
            {
                clock.focus = (int)Clamp(t[0], 1, 180);
                clock.rest = (int)Clamp(t[1], 1, 60);
                clock.Reset();
                side = (int)Clamp(t[2], 0, 3);
                DockAt(t[3], t[4], false);
            }
        }
        catch { }
        Bounds = new Rectangle((int)x, (int)y, W, H);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray = new NotifyIcon { Text = ProductTitle, Icon = WaterIcon(SystemInformation.SmallIconSize.Width) };
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                Reveal();
            if (e.Button == MouseButtons.Right)
                OpenTray(Cursor.Position);
        };
        tray.Visible = true;
        FormClosed += (s, e) =>
        {
            timer.Stop();
            if (trayPopup != null)
                trayPopup.Dispose();
            tray.Visible = false;
            tray.Dispose();
        };
        Shown += (s, e) => { Reveal(); timer.Start(this, Step); };
    }
    void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(config));
            File.WriteAllLines(config, new[] { clock.focus, clock.rest, side, (int)(x + W * scale / 2), (int)(y + H * scale / 2) }.Select(i => i.ToString()).ToArray());
        }
        catch { tray.ShowBalloonTip(3000, "泊时钟", "无法保存设置，本次运行仍然有效。", ToolTipIcon.Warning); }
    }
    void DockAt(float cx, float cy, bool nearest)
    {
        area = Screen.FromPoint(new Point((int)cx, (int)cy)).WorkingArea;
        float a = area.Left + 136 * scale, b = area.Right - 136 * scale, c = area.Top + 56 * scale, d = area.Bottom - 56 * scale;
        if (nearest)
        {
            float[] dist = { cx - a, b - cx, cy - c, d - cy };
            side = Array.IndexOf(dist, dist.Min());
        }
        cx = Clamp(cx, a, b);
        cy = Clamp(cy, c, d);
        if (side == 0 || cx - a < 22 * scale)
            cx = a;
        if (side == 1 || b - cx < 22 * scale)
            cx = b;
        if (side == 2 || cy - c < 22 * scale)
            cy = c;
        if (side == 3 || d - cy < 22 * scale)
            cy = d;
        x = cx - 124 * scale;
        y = cy - 44 * scale;
    }

    bool panelDark;
    long nextLight;
    float lag, lagV, phase = 1;
    void StopClock()
    {
        timer.Animate();
        clock.Reset();
        deferredReveal = false;
        panel = false;
        blocked = false;
        dirty = true;
        until = time.ElapsedMilliseconds + 1500;
    }
    void Reveal(int duration = 2300)
    {
        blocked = false;
        until = time.ElapsedMilliseconds + duration;
        dirty = true;
        timer.Animate();
    }
    void Toggle()
    {
        if (clock.Toggle(time.ElapsedMilliseconds))
            PhaseChanged();
        panel = false;
        dirty = true;
        if (clock.running)
        {
            blocked = true;
            leave = 0;
            until = 0;
            timer.Animate();
        }
        else
            Reveal();
    }
    bool Near(Point p)
    {
        float u = (p.X - x) / scale, v = (p.Y - y) / scale;
        bool corner = (x - area.Left < 14 * scale || area.Right - x - W * scale < 14 * scale) && (y - area.Top < 14 * scale || area.Bottom - y - H * scale < 14 * scale);
        return ((side < 2 || corner) && Math.Abs(v - 44) < 60 && (side == 0 || corner && x - area.Left < 14 * scale ? Math.Abs(u + 12) < 20 : Math.Abs(u - W - 12) < 20)) ||
        ((side >= 2 || corner) && Math.Abs(u - 124) < 140 && (side == 2 || corner && y - area.Top < 14 * scale ? Math.Abs(v + 12) < 16 : Math.Abs(v - H - 12) < 16));
    }
    float Offset
    {
        get
        {
            return y + 260 * scale > area.Bottom ? -164 : 98;
        }
    }
    P Local(Point p)
    {
        return new P((p.X - x) / scale, (p.Y - y) / scale);
    }
    bool falling;
    void Step()
    {
        StepAt(Cursor.Position);
    }
    long lastMove;
    void StepAt(Point cur)
    {
        long now = time.ElapsedMilliseconds;
        FollowDisplay(cur, now);
        float dt = Clamp((now - last) / 1000f, .001f, .08f);
        last = now;
        if (clock.Tick(now))
            PhaseChanged();
        if (deferredReveal && !bursting && !falling && !drag)
        {
            deferredReveal = false;
            Reveal(4200);
        }
        if (bursting)
            UpdateDrips(now, false);
        if (!bursting && !drag && !falling && pool.Count < Count && speed == 0 && phase == 1 && pressed < 0)
            WarmOne();
        if (bursting)
        {
            Cascade(Clamp((now - animLast) / 1000f, .001f, .085f));
            animLast = now;
            return;
        }
        P p = Local(cur);
        bool near = Near(cur), inside = new R(-12, -12, W + 24, H + 24).Contains(p);
        if (!inside || near)
            blocked = false;
        if (!blocked && (inside && phase > .04 && speed >= 0 || near))
            leave = now + 480;
        if (falling)
        {
            Gravity(dt);
            if (bursting)
                return;
        }
        bool open = falling || !clock.running || panel || pressed >= 0 || now < until || !blocked && (near || now < leave);
        if (!open && progress == 0 && !dirty && lag == 0 && !Dripping && !HasFallingDrip)
        {
            timer.Rest(50);
            return;
        }

        if (!Visible && open)
        {
            Show();
            dirty = true;
        }
        float target = open ? 1 : 0;
        if (phase != target)
        {
            if (speed == 0)
                dt = Math.Min(1f / timer.Hz, dt);
            float before = progress;
            phase = Clamp(phase + dt * (open ? 1.22f : -1.38f), 0, 1);
            progress = phase * phase * (3 - 2 * phase);
            speed = (progress - before) / dt;
            dirty = true;
            if (phase == target)
                speed = 0;
        }
        float wanted = Clamp(speed * 4, -8, 8);
        int substeps = (int)Math.Ceiling(dt / .009f);
        float sub = dt / substeps;
        for (int i = 0; i < substeps; i++)
        {
            lagV += ((wanted - lag) * 138 - 11 * lagV) * sub;
            lag += lagV * sub;
        }
        if (Math.Abs(lag) + Math.Abs(lagV) > .04f)
            dirty = true;
        else
            lag = lagV = 0;


        if (drag)
        {
            float nx = cur.X / scale - grab.X, ny = cur.Y / scale - grab.Y;
            if (Math.Abs(x - nx * scale) + Math.Abs(y - ny * scale) > .1f)
                lastMove = now;
            trail.Add(new Sample { t = now, a = nx, b = ny });
            while (trail.Count > 2 && now - trail[1].t > 300)
                trail.RemoveAt(0);
            dx = Clamp(dx + x / scale - nx, -70, 70);
            dy = Clamp(dy + y / scale - ny, -60, 60);
            x = nx * scale;
            y = ny * scale;
            if (now - lastMove < 310)
                dirty = true;
        }
        if (Math.Abs(dx) + Math.Abs(dy) + Math.Abs(vx) + Math.Abs(vy) > .04)
        {
            for (int i = 0; i < substeps; i++)
            {
                vx += (-245 * dx - 22 * vx) * sub;
                vy += (-245 * dy - 22 * vy) * sub;
                dx += vx * sub;
                dy += vy * sub;
            }
            dirty = true;
        }
        else
            dx = dy = vx = vy = 0;
        bool showDew = clock.running && clock.off && side != 3 && phase >= .98f && open &&
            !panel && !drag && !falling && !blocked && (near || (inside && OverGlass(p)));
        UpdateDrips(now, showDew);
        UpdateScene(now);
        if (prev != (clock.left + 999) / 1000)
        {
            prev = (clock.left + 999) / 1000;
            dirty = true;
        }
        if (dirty)
        {
            Render();
            dirty = false;
        }
        if (Dripping || HasFallingDrip || falling || (drag && now - lastMove < 310) || speed != 0 || lag != 0 || dx != 0 || dy != 0)
            timer.Animate();
        // Polling the pointer or countdown in these states does not schedule a redraw.
        else if (progress == 0 || pool.Count < Count)
            timer.Rest(50);
        else
            timer.Rest(clock.running && !panel ? 65 : 250);
    }
    int Hit(P p)
    {
        if (panel && p.Y >= Offset && p.Y <= Offset + 154)
        {
            float v = p.Y - Offset;
            if (v > 103)
                return p.X < 124 ? 8 : 9;
            if (p.X >= 69 && p.X <= 117)
                return v < 53 ? 4 : 6;
            if (p.X >= 180 && p.X <= 228)
                return v < 53 ? 5 : 7;
            return 10;
        }
        if (Math.Abs(p.X - LightX) < 18 && Math.Abs(p.Y - LightY - 1) < 8)
            return 2;
        if (Math.Abs(p.Y - CY) < 15)
        {
            if (Math.Abs(p.X - CX - 25) < 13)
                return 1;
            if (Math.Abs(p.X - CX - 50) < 13)
                return 3;
        }
        return 0;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == FramePump.Pulse)
        {
            timer.Deliver();
            return;
        }
        if (m.Msg == 0x007E || m.Msg == 0x001A)
        {
            pollMode = 0;
            dirty = true;
            nextLight = 0;
        }
        if (m.Msg == 0x84 && (bursting || falling || progress < .9f))
        {
            m.Result = new IntPtr(-1);
            return;
        }
        if (m.Msg == 0x84 && !drag && progress > .98f)
        {
            var p = Local(Cursor.Position);
            if (!(panel && new R(0, Offset, W, 154).Contains(p)))
            {
                using (var skin = Skin())
                    if (!skin.IsVisible(p))
                    {
                        m.Result = new IntPtr(-1);
                        return;
                    }
            }
        }
        base.WndProc(ref m);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left)
            return;
        down = Cursor.Position;
        motion.Clear();
        Track(Cursor.Position, time.ElapsedMilliseconds);
        gesture.Reset(Cursor.Position, time.ElapsedMilliseconds);
        grab = Local(Cursor.Position);
        pressed = Hit(grab);
        Capture = true;
        timer.Animate();
        dirty = true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var q = Cursor.Position;
        if (pressed >= 0)
        {
            if (!drag || Math.Abs(q.X - (x + grab.X * scale)) + Math.Abs(q.Y - (y + grab.Y * scale)) > .1f)
                timer.Animate();
            Track(q, time.ElapsedMilliseconds);
        }
        if (drag)
        {
            P direction;
            if (gesture.Push(q, time.ElapsedMilliseconds, scale, out direction))
            {
                Scatter(q, direction);
                return;
            }
        }
        int h = Hit(Local(q));
        Cursor = drag || h == 0 ? Cursors.SizeAll : Cursors.Default;
        if (pressed >= 0 && pressed <= 3 && !drag && (Math.Abs(q.X - down.X) + Math.Abs(q.Y - down.Y) > 4 * scale))
        {
            drag = true;
            lastMove = time.ElapsedMilliseconds;
            Cursor = Cursors.SizeAll;
            trail.Clear();
            trail.Add(new Sample { t = time.ElapsedMilliseconds, a = x / scale, b = y / scale });
            panel = false;
        }
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture && pressed >= 0)
            Release(false);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            Release(true);
    }
    void Release(bool click)
    {
        timer.Animate();
        int k = pressed;
        pressed = -1;
        Capture = false;
        dirty = true;
        if (drag)
        {
            Cursor = Cursors.SizeAll;
            DropAt(Cursor.Position);
            return;
        }
        if (!click || k != Hit(Local(Cursor.Position)))
            return;
        switch (k)
        {
            case 1:
                Toggle();
                break;
            case 3:
                StopClock();
                break;
            case 2:
                panel = !panel;
                nextLight = 0;
                df = clock.focus;
                dr = clock.rest;
                break;
            case 4:
                df = Math.Max(1, df - 1);
                break;
            case 5:
                df = Math.Min(180, df + 1);
                break;
            case 6:
                dr = Math.Max(1, dr - 1);
                break;
            case 7:
                dr = Math.Min(60, dr + 1);
                break;
            case 8:
                panel = false;
                break;
            case 9:
                bool fresh = !clock.running && clock.left == clock.Total;
                clock.focus = df;
                clock.rest = dr;
                if (fresh)
                    clock.left = clock.Total;
                Save();
                panel = false;
                break;
        }
    }
    [STAThread]
    static int Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
#if CHECKS
  if(args.Length>0&&args[0]=="--test"){try{using(var d=new Drop(true))d.Test();return 0;}catch(Exception ex){File.WriteAllText("checks.log",ex.ToString());return 1;}}
#endif
        bool first;
        using (var mutex = new System.Threading.Mutex(true, "Local\\LittlePomodoro_by_tto_11", out first))
        {
            if (!first)
            {
                MessageBox.Show("泊时钟已在运行。请先退出旧程序，或单击托盘水滴找回。", ProductTitle);
                return 0;
            }
            Application.Run(new Drop(false));
        }
        return 0;
    }
}
