using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Drop
{
    [DllImport("user32.dll", EntryPoint = "LoadImageW")]
    static extern IntPtr LoadIconSize(IntPtr module, IntPtr id, uint type, int w, int h, uint flags);
    static Icon WaterIcon(int size)
    {
        var module = Marshal.GetHINSTANCE(typeof(Drop).Module);
        // The group resource is compiled into the exe. LR_SHARED keeps ownership in Windows.
        IntPtr h = LoadIconSize(module, (IntPtr)32512, 1, size, size, 0x8000);
        return h != IntPtr.Zero ? Icon.FromHandle(h) : Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }

    TrayGlass trayPopup;
    void OpenTray(Point at)
    {
        if (trayPopup != null && !trayPopup.IsDisposed)
        {
            trayPopup.Close();
            return;
        }
        pollMode = 0;
        FollowDisplay(at, time.ElapsedMilliseconds);
        trayPopup = new TrayGlass(this, scale);
        trayPopup.OpenAt(at);
    }
    void MenuAction(int row, Point anchor)
    {
        switch (row)
        {
            case 0:
                Toggle();
                break;
            case 1:
                StopClock();
                Reveal();
                break;
            case 2:
                ClearDrops();
                panel = falling = false;
                phase = progress = 1;
                side = 1;
                var a = Screen.PrimaryScreen.WorkingArea;
                DockAt(a.Right - 1, a.Top, false);
                Save();
                Reveal();
                break;
            case 3:
                ReleaseScene();
                if (isolated)
                {
                    if (SetWindowDisplayAffinity(Handle, 0))
                        isolated = false;
                }
                else
                    isolated = SetWindowDisplayAffinity(Handle, 0x11);
                dirty = true;
                timer.Animate();
                break;
            case 4:
            case 5:
                trayPopup = new TrayGlass(this, scale, row == 4 ? AuthorPage.Contact : AuthorPage.Support);
                trayPopup.OpenAt(anchor);
                break;
            case 6:
                Close();
                break;
        }
    }

    sealed partial class TrayGlass : Form
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        const int MW = 242, MH = 360, Rows = 7;
        readonly int panelWidth, panelHeight;
        Point opening;
        int CountActions { get { return page == AuthorPage.Menu ? Rows : AuthorCount; } }
        readonly Drop owner;
        float dpi;
        readonly Surface layer = new Surface();
        Bitmap card;
        bool dim;
        int selected = -1, downRow = -1;
        readonly string[] labels;
        public TrayGlass(Drop parent, float scale, AuthorPage initial = AuthorPage.Menu)
        {
            owner = parent;
            page = initial;
            panelWidth = page == AuthorPage.Menu ? MW : page == AuthorPage.Contact ? 388 : 506;
            panelHeight = page == AuthorPage.Menu ? MH : 424;
            dpi = scale;
            labels = new[] { parent.clock.running ? "暂停计时" : parent.clock.left == parent.clock.Total && !parent.clock.off ? "开始专注" : "继续计时",
                "重置本轮", "找回水滴", "截图录屏兼容", "联系作者", "赞赏作者", "退出泊时钟" };
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            Text = page == AuthorPage.Contact ? "联系作者" : page == AuthorPage.Support ? "赞赏作者" : ProductTitle;
            ClientSize = new Size((int)Math.Ceiling(panelWidth * dpi), (int)Math.Ceiling(panelHeight * dpi));
        }
        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                p.ExStyle |= 0x80000 | 0x80;
                return p;
            }
        }
        public void OpenAt(Point anchor)
        {
            opening = anchor;
            Rectangle a = Screen.FromPoint(anchor).WorkingArea;
            dpi = Math.Min(dpi, Math.Min(a.Width / (float)panelWidth, a.Height / (float)panelHeight));
            ClientSize = new Size(Math.Min(a.Width, (int)Math.Ceiling(panelWidth * dpi)), Math.Min(a.Height, (int)Math.Ceiling(panelHeight * dpi)));
            int left = (int)Clamp(anchor.X - Width / 2, a.Left, a.Right - Width);
            int top = anchor.Y - Height;
            if (top < a.Top)
                top = anchor.Y;
            Location = new Point(left, (int)Clamp(top, a.Top, a.Bottom - Height));
            // Sample only the future footprint, while this popup is still invisible.
            using (var shot = new Bitmap(Width, Height, PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(shot))
                {
                    try
                    {
                        g.CopyFromScreen(Location, Point.Empty, Size, CopyPixelOperation.SourceCopy);
                    }
                    catch (System.ComponentModel.Win32Exception) { g.Clear(C("CBDCE4")); }
                }
                Prepare(shot);
            }
            Repaint();
            Show();
            SetForegroundWindow(Handle);
            Activate();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (card != null)
                {
                    card.Dispose();
                    card = null;
                }
                DisposeAuthor();
                layer.Dispose();
            }
            base.Dispose(disposing);
        }
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!IsDisposed && !Disposing && Visible)
                Close();
        }
        static int RowY(int i)
        {
            return 81 + i * 37 + (i >= 2 ? 6 : 0) + (i >= 4 ? 6 : 0) + (i == 6 ? 6 : 0);
        }
        int HitRow(Point p)
        {
            if (page != AuthorPage.Menu)
                return HitAuthor(p.X / dpi, p.Y / dpi);
            if (p.X < 19 * dpi || p.X >= (MW - 19) * dpi)
                return -1;
            for (int i = 0; i < Rows; i++)
                if (Math.Abs(p.Y / dpi - RowY(i)) < 18.5f)
                    return i;
            return -1;
        }
        void SelectRow(int i)
        {
            if (selected == i)
                return;
            selected = i;
            if (page != AuthorPage.Menu) Cursor = selected >= 0 ? Cursors.Hand : Cursors.Default;
            Repaint();
        }
        void Choose(int i)
        {
            if (i < 0)
                return;
            if (page != AuthorPage.Menu)
            {
                AuthorAction(i);
                return;
            }
            Close();
            owner.MenuAction(i, opening);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            SelectRow(HitRow(e.Location));
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            SelectRow(-1);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                downRow = HitRow(e.Location);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && HitRow(e.Location) == downRow)
                Choose(downRow);
            downRow = -1;
        }
        protected override bool ProcessCmdKey(ref Message m, Keys key)
        {
            if (key == Keys.Escape)
            {
                if (page == AuthorPage.Enlarged) SetPage(AuthorPage.Support);
                else Close();
            }
            else if (key == Keys.Up || key == (Keys.Shift | Keys.Tab) || key == Keys.Left)
                SelectRow(selected < 0 ? CountActions - 1 : (selected + CountActions - 1) % CountActions);
            else if (key == Keys.Down || key == Keys.Tab || key == Keys.Right)
                SelectRow((selected + 1) % CountActions);
            else if (key == Keys.Enter || key == Keys.Space)
                Choose(selected);
            else
                return base.ProcessCmdKey(ref m, key);
            return true;
        }
        // Cache the optical layer for the lifetime of the popup. Hover needs no further screen reads.
        void Prepare(Bitmap shot)
        {
            card = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(card))
            using (var small = new Bitmap(shot, panelWidth / 7, panelHeight / 7))
            using (var soft = new Bitmap(small, panelWidth, panelHeight))
            using (var path = Round(12, 12, panelWidth - 24, panelHeight - 24, 28))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(dpi, dpi);
                bool previous = owner.panelDark;
                try
                {
                    owner.Glass(g, path, true, soft);
                    dim = owner.panelDark;
                }
                finally { owner.panelDark = previous; }
                using (var tint = new SolidBrush(Color.FromArgb(82, dim ? C("101C25") : C("F2F9FF"))))
                    g.FillPath(tint, path);
                if (page != AuthorPage.Menu) return;
                Color ink = dim ? Color.White : Ink;
                using (var icon = WaterIcon(48))
                using (var mark = icon.ToBitmap())
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(mark, 28, 24, 26, 26);
                }
                Label(g, ProductTitle, 104, 37, 14.4f, ink);
                Label(g, owner.timer.Hz + " Hz", 192, 37, 11.5f, Color.FromArgb(177, ink), "Segoe UI");
                using (var p = new Pen(Color.FromArgb(36, ink), .8f))
                    foreach (int y in new[] { 59, 139, 219, 299 })
                        g.DrawLine(p, 32, y, MW - 32, y);
            }
        }
        void Repaint()
        {
            if (card == null || IsDisposed || Disposing)
                return;
            using (var g = layer.Begin(Width, Height, 1))
                DrawMenu(g);
            layer.Present(Handle, Location, Size);
        }
        void DrawMenu(Graphics g)
        {
            g.DrawImageUnscaled(card, 0, 0);
            g.ScaleTransform(dpi, dpi);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color ink = dim ? Color.White : Ink;
            if (page != AuthorPage.Menu)
            {
                DrawAuthor(g, ink);
                return;
            }
            for (int i = 0; i < Rows; i++)
            {
                float y = RowY(i);
                if (selected == i)
                {
                    using (var b = new SolidBrush(Color.FromArgb(dim ? 36 : 112, Color.White)))
                    using (var path = Round(20, y - 17, MW - 40, 34, 16))
                        g.FillPath(b, path);
                }
                Color text = selected == i ? Accent(dim) : ink;
                Label(g, labels[i], 62 + labels[i].Length * 7.15f, y, 14.3f, text);
                Glyph(g, i, y, i == 0 ? Accent(dim) : text);
                if (i == 4 || i == 5)
                {
                    using (var pen = Stroke(Color.FromArgb(160, ink), 1.4f))
                        g.DrawLines(pen, new[] { new PointF(198, y - 4), new PointF(202, y), new PointF(198, y + 4) });
                }
                if (i == 3)
                {
                    bool enabled = !owner.isolated;
                    using (var shape = Round(181, y - 8, 30, 16, 8))
                    using (var b = new SolidBrush(enabled ? C("287ED1") : Color.FromArgb(70, ink)))
                        g.FillPath(b, shape);
                    Oval(g, Color.White, enabled ? 197 : 183, y - 6, 12);
                }
            }
        }
        void Glyph(Graphics g, int i, float y, Color color)
        {
            var state = g.Save();
            g.TranslateTransform(41, y);
            using (var p = new Pen(color, 1.55f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (i)
                {
                    case 0:
                        if (owner.clock.running)
                        {
                            p.Width = 3.1f;
                            g.DrawLine(p, -3, -5, -3, 5);
                            g.DrawLine(p, 3, -5, 3, 5);
                        }
                        else
                        {
                            var pts = new[] { new Point(-4, -6), new Point(6, 0), new Point(-4, 6) };
                            using (var b = new SolidBrush(color))
                                g.FillPolygon(b, pts);
                            g.DrawPolygon(p, pts);
                        }
                        break;
                    case 1:
                        g.DrawArc(p, -6.6f, -6.6f, 13.2f, 13.2f, -156, 299);
                        g.DrawLines(p, new[] { new Point(-7, -7), new Point(-7, -2), new Point(-2, -2) });
                        break;
                    case 2:
                        g.DrawEllipse(p, -6, -6, 12, 12);
                        foreach (int k in new[] { -1, 1 })
                        {
                            g.DrawLine(p, 0, 5 * k, 0, 8 * k);
                            g.DrawLine(p, 5 * k, 0, 8 * k, 0);
                        }
                        Oval(g, color, -1.7f, -1.7f, 3.4f);
                        break;
                    case 3:
                        using (var r = Round(-8, -6, 16, 11, 2.5f))
                            g.DrawPath(p, r);
                        g.DrawLine(p, -3, 8, 3, 8);
                        Oval(g, color, -2.2f, -2.7f, 4.4f);
                        break;
                    case 4:
                        g.DrawEllipse(p, -3.3f, -7, 6.6f, 6.6f);
                        g.DrawArc(p, -7, 1.8f, 14, 10, 180, 180);
                        break;
                    case 5:
                        using (var heart = Heart(0, 0, 7)) g.DrawPath(p, heart);
                        break;
                    case 6:
                        g.DrawArc(p, -6.6f, -6, 13.2f, 13.2f, -54, 288);
                        g.DrawLine(p, 0, -8, 0, 0);
                        break;
                }
            }
            g.Restore(state);
        }
    }
}
