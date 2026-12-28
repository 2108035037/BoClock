using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;
using P = System.Drawing.PointF;

partial class Drop
{
    // Offline preview uses the application's actual outline, dial, optics and bead profiles.
    // All backgrounds are synthetic and no screen pixels are recorded.
    static Bitmap Wallpaper()
    {
        var bmp = new Bitmap(960, 840);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var light = new LinearGradientBrush(new Rectangle(0, 0, 960, 840), C("FFE9CB"), C("A0CFE5"), 68f))
                g.FillRectangle(light, 0, 0, 960, 840);
            for (int i = 0; i < 5; i++)
            {
                using (var band = new GraphicsPath())
                {
                    float a = i * 108;
                    band.AddBezier(-30, 311 + a, -5 + i * 36, -58 + a, 530 + i * 103, 688 + a, 1000, 50 + a);
                    band.AddLine(1000, 50 + a, 1000, 900);
                    band.AddLine(1000, 900, -30, 900);
                    band.CloseFigure();
                    Color[] shades = { C("B4D7E6"), C("76B6CF"), C("C4E9EB"), C("80BCC8"), C("507B9F") };
                    using (var grad = new LinearGradientBrush(new Rectangle(0, 0, 950, 840), Color.FromArgb(226, shades[i]), Color.FromArgb(220, i == 0 ? C("EAF2EC") : i == 1 ? C("E3F3EB") : i == 2 ? C("8BBBCF") : C("4E718C")), 64f))
                        g.FillPath(grad, band);
                    using (var edge = new Pen(Color.FromArgb(125, 255, 255, 255), 1.9f))
                        g.DrawPath(edge, band);
                }
            }
        }
        return bmp;
    }
    void DrawPreviewDew(Graphics g, Dew d, P at, float growth, float flight, float contact, float alpha)
    {
        Point p = new Point((int)Math.Round(at.X - 20), (int)Math.Round(at.Y - 20));
        using (var cell = new Bitmap(132, 132))
        using (var brush = new ImageAttributes())
        {
            using (var h = Graphics.FromImage(cell))
            {
                h.ScaleTransform(3, 3);
                d.PaintDew(this, h, growth, flight, contact, p);
            }
            var cm = new ColorMatrix();
            cm.Matrix33 = alpha;
            brush.SetColorMatrix(cm);
            var rect = new Rectangle((int)Math.Round((at.X - 20) * 3), (int)Math.Round((at.Y - 20) * 3), 132, 132);
            g.DrawImage(cell, rect, 0, 0, 132, 132, GraphicsUnit.Pixel, brush);
        }
    }
    void DrawPreviewFrame(Graphics g, Dew d, float t, Bitmap bg)
    {
        g.DrawImageUnscaled(bg, 0, 0);
        bool rest = t < 8.4f;
        float start = rest ? .35f : 8.4f;
        float a = Clamp((t - start) * 1.22f, 0, 1);
        if (rest && t > 7.06f)
            a = Clamp(1 - (t - 7.06f) * 1.38f, 0, 1);
        phase = a;
        progress = Ease(a);
        clock.running = true;
        clock.off = rest;
        clock.left = clock.Total - (int)(Math.Max(0, t - start) * 1000);
        var state = g.Save();
        g.ScaleTransform(3, 3);
        g.TranslateTransform(x, y);
        PaintDrop(g);
        g.Restore(state);
        var neck = DewAnchor();
        if (t >= 3.23f && t < 6.36f)
        {
            float age = (t - 3.23f) % 1;
            DrawPreviewDew(g, d, neck, age, -1, -1, Ease(age / .18f));
        }
        for (int i = 0; i < 3; i++)
        {
            float dt = t - 4.23f - i;
            if (dt < 0)
                continue;
            float launch = neck.Y + 2.27f * d.R;
            float contact = dt - (float)((Math.Sqrt(42 * 42 + 4480 * (280 - launch - d.R)) - 42) / 2240);
            if (contact >= .46f)
                continue;
            float pos = contact >= 0 ? 280 : launch + (42 + 1120 * dt) * dt;
            DrawPreviewDew(g, d, new P(neck.X, pos), -1, dt, contact, 1 - Ease((contact - .19f) / .27f));
        }
        if (t > 2.72f && t < 6.9f)
        {
            float k = Ease((t - 2.72f) / .51f) * Ease((6.9f - t) / .54f);
            var pos = new Point((int)((50 + 101 * k) * 3), (int)((181 - 113 * k) * 3));
            Cursors.SizeAll.DrawStretched(g, new Rectangle(pos.X - 25, pos.Y - 25, 50, 50));
        }
    }
    public static void Movie()
    {
        using (var app = new Drop(true))
            app.PreviewMovie();
    }
    void PreviewMovie()
    {
        side = 1;
        x = 60;
        y = 22;
        scale = 1;
        isolated = true;
        string args = "-hide_banner -loglevel error -y -f rawvideo -pix_fmt bgra -s 960x840 -framerate 60 -i pipe:0 -i Spring.wav -i Pond.wav -filter_complex \"[1:a]adelay=350:all=1[a];[2:a]adelay=8400:all=1[b];[a][b]amix=inputs=2:normalize=0,apad[reminder]\" -map 0:v -map \"[reminder]\" -t 11.45 -c:v libx264 -threads 3 -preset veryfast -crf 16 -pix_fmt yuv420p -c:a aac -b:a 160k -movflags +faststart Preview.mp4";
        var spec = new ProcessStartInfo("ffmpeg.exe", args) { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
        using (var ff = Process.Start(spec))
        using (var bg = Wallpaper())
        using (var frame = new Bitmap(960, 840, PixelFormat.Format32bppArgb))
        using (var d = new Dew())
        {
            region = new Rectangle(0, 0, 320, 280);
            backdrop = new Bitmap(bg, 320, 280);
            d.Track = region;
            d.Strip = new Bitmap(backdrop);
            d.R = 5.6f;
            var raw = new byte[960 * 840 * 4];
            using (var input = ff.StandardInput.BaseStream)
                for (int i = 0; i < 687; i++)
                {
                    using (var g = Graphics.FromImage(frame))
                        DrawPreviewFrame(g, d, i / 60f, bg);
                    if (i == 251 || i == 272)
                        frame.Save("Sample-" + i + ".png");
                    var bits = frame.LockBits(new Rectangle(0, 0, 960, 840), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    Marshal.Copy(bits.Scan0, raw, 0, raw.Length);
                    frame.UnlockBits(bits);
                    input.Write(raw, 0, raw.Length);
                }
            ff.WaitForExit();
            if (ff.ExitCode != 0)
                throw new Exception("ffmpeg failed");
        }
    }
}
class Preview
{
    [STAThread]
    static int Main()
    {
        try
        {
            Drop.Movie();
            return 0;
        }
        catch (Exception ex) { File.WriteAllText("preview-error.log", ex.ToString()); return 1; }
    }
}
