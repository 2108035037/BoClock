using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.IO;
partial class Drop
{
    string output;
    readonly List<double> ends = new List<double>();
    readonly List<double> work = new List<double>();
    readonly List<double> positions = new List<double>();
    partial void PositionSubmitted()
    {
        if (part == 1)
            positions.Add(Now);
    }
    int part = -1;
    double start, begin;
    int g0, g2, idleDraws;
    Point mid;
    double Now
    {
        get
        {
            return time.Elapsed.TotalMilliseconds;
        }
    }
    void Segment(int next)
    {
        if (part >= 0)
        {
            var gaps = ends.Skip(1).Select((p, i) => p - ends[i]).OrderBy(t => t).ToArray();
            if (gaps.Length > 2)
            {
                double wall = Now - start;
                File.AppendAllText(output, String.Format("{0} frames={1} elapsed={2:F0} Hz={3:F1} ms(p50/p95/max)={4:F1}/{5:F1}/{6:F1} >25ms={7} work(ms)={8:F2} GCs={9}/{10} CPU={11:F2}%\r\n",
                 new[] { "warmup", "drag", "reveal", "spray", "regrow", "retract", "hidden" }[part], ends.Count, wall, 1000 / gaps.Average(), gaps[gaps.Length / 2], gaps[(int)(gaps.Length * .95)], gaps.Last(), gaps.Count(p => p > 25), work.Average(), GC.CollectionCount(0) - g0, GC.CollectionCount(2) - g2, (Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds - begin) * 100 / wall / Environment.ProcessorCount));
            }
        }
        if (part == 1)
        {
            var gaps = positions.Skip(1).Select((p, i) => p - positions[i]).OrderBy(t => t).ToArray();
            Check(gaps.Length > 2);
            File.AppendAllText(output, String.Format("Drag window position submissions={0} Hz={1:F1} p95={2:F1} ms\r\n",
                positions.Count, 1000 / gaps.Average(), gaps[(int)(gaps.Length * .95)]));
        }
        ends.Clear();
        work.Clear();
        part = next;
        start = Now;
        begin = Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds;
        g0 = GC.CollectionCount(0);
        g2 = GC.CollectionCount(2);
    }
    void ProbeStep()
    {
        double t = Now - start;
        if (part == 0 && t > 2200)
        {
            File.AppendAllText(output, "Target " + timer.Hz + " Hz. Idle before drag: " + submissions + " draws\r\n");
            Segment(1);
            drag = true;
            grab = new PointF(CX, CY);
            pressed = 0;
        }
        else if (part == 1 && t > 4300)
        {
            Segment(2);
            drag = false;
            pressed = -1;
            dx = dy = vx = vy = 0;
            DockAt(area.Right - 1, area.Top, false);
            clock.Toggle(time.ElapsedMilliseconds);
            until = 0;
            leave = 0;
            blocked = true;
        }
        else if (part == 2 && t > 2450)
        {
            Segment(3);
            rng = new Random(42);
            grab = new PointF(CX, CY);
            Scatter(mid, new PointF(1550, -250));
        }
        if (part == 3 && expandAt >= 0)
            Segment(4);
        if (part == 4 && !bursting)
        {
            Segment(5);
            Check(merges == Count - 1 && clock.running && water == 1);
            until = leave = 0;
            blocked = true;
        }
        else if (part == 5 && progress == 0 && lag == 0)
        {
            Segment(6);
            idleDraws = submissions;
        }
        else if (part == 6 && t >= 3000)
        {
            Segment(7);
            File.AppendAllText(output, "Hidden redraw count: " + (submissions - idleDraws) + "\r\n");
            Check(submissions == idleDraws && clock.running && clock.left < clock.Total);
            File.AppendAllText(output, "PASS");
            Close();
            return;
        }
        if (part >= 7)
            return;
        if (t > 18000)
            throw new Exception("Frame probe timed out");
        double mark = Now;
        Point cur = part == 1 ? new Point(mid.X + (int)(243 * Math.Sin(.005 * t)), mid.Y + (int)(132 * Math.Cos(.006 * t))) : part == 2 && t > 1250 ? new Point(area.Right - 1, area.Top + 40) : mid;
        StepAt(cur);
        if (part != 2 || speed != 0)
        {
            ends.Add(Now);
            work.Add(Now - mark);
        }
    }
    void RunProbe(string file)
    {
        output = file;
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
            scale = g.DpiX / 96f;
        File.WriteAllText(output, "WinForms message loop, UI update intervals, DPI scale " + scale + "\r\n");
        side = 1;
        DockAt(area.Right - 1, area.Top, false);
        mid = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        Bounds = new Rectangle((int)x, (int)y, W, H);
        Shown += (s, e) => { Segment(0); Reveal(); timer.Start(this, ProbeStep); };
        FormClosed += (s, e) => { timer.Stop(); };
        Application.Run(this);
    }
    [STAThread]
    static int ProbeMain(string file)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        try
        {
            using (var d = new Drop(true))
                d.RunProbe(file);
            return 0;
        }
        catch (Exception ex) { File.AppendAllText(file, ex.ToString()); return 1; }
    }
    public static int LaunchProbe(string file)
    {
        return ProbeMain(file);
    }
}
class Probe
{
    [STAThread]
    static int Main(string[] args)
    {
        return Drop.LaunchProbe(args[0]);
    }
}
