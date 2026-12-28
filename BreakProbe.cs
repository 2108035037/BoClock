#if BREAK_PROBE
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Drive the actual frame pump and layered windows without moving the system
// pointer, editing settings, sleeping on the UI thread or playing reminders.
partial class Drop
{
    const string BreakLog = "break-check.txt";

    static void RequireBreak(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    void StartShortPhase(bool rest)
    {
        clock.Reset();
        clock.off = rest;
        clock.left = 450;
        clock.Toggle(time.ElapsedMilliseconds);
        until = leave = 0;
        phase = progress = speed = lag = lagV = 0;
        dirty = true;
        timer.Animate();
    }

    IEnumerable<Point> CheckAutoReveal(Point away, bool enteringRest)
    {
        int prior = alertCount, released = dripsReleased;
        StartShortPhase(!enteringRest);
        long started = time.ElapsedMilliseconds;
        bool partialFrame = false;
        while (phase < 1)
        {
            yield return away;
            RequireBreak(time.ElapsedMilliseconds - started < 4000, "No automatic reveal");
            if (alertCount == prior)
                RequireBreak(phase == 0, "Opened before expiry");
            if (phase > 0 && phase < 1) partialFrame = true;
            RequireBreak(!Dripping && dripsReleased == released, "Drip during passive reveal");
        }
        RequireBreak(partialFrame && Visible && clock.running && clock.off == enteringRest,
            "Missing animated transition or wrong timer state");
        RequireBreak(alertCount == prior + 1 && lastAlertRest == enteringRest,
            "Missing, duplicate or reversed reminder");
        RequireBreak(clock.left > clock.Total - 4000 && clock.left <= clock.Total,
            "Wrong countdown after transition");
        File.AppendAllText(BreakLog, (enteringRest ? "Focus to break" : "Break to focus") +
            " animated, one alert, display=" + clock.Display + Environment.NewLine);
    }

    IEnumerable<Point> BreakScenario()
    {
        Point mid = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        Point right = new Point(area.Right - 1, area.Top + (int)(60 * scale));
        foreach (Point p in CheckAutoReveal(mid, true)) yield return p;

        long start = time.ElapsedMilliseconds;
        while (progress != 0)
        {
            yield return mid;
            RequireBreak(time.ElapsedMilliseconds - start < 12000, "Auto reveal did not retract");
            RequireBreak(!Dripping && dripsReleased == 0 && alertCount == 1, "Passive drip or repeat alert");
        }
        start = time.ElapsedMilliseconds;
        while (phase < .98f)
        {
            yield return right;
            RequireBreak(time.ElapsedMilliseconds - start < 3500, "Right edge did not open");
            RequireBreak(dripsReleased == 0, "Drip released before opening");
        }
        long shown = time.ElapsedMilliseconds, lastDrop = shown;
        var intervals = new List<long>();
        var frames = new List<double>();
        bool bud = false, airborne = false;
        double lastFrame = time.Elapsed.TotalMilliseconds;
        while (time.ElapsedMilliseconds - shown < 3200 || time.ElapsedMilliseconds - start < 3500)
        {
            yield return right;
            double now = time.Elapsed.TotalMilliseconds;
            frames.Add(now - lastFrame);
            lastFrame = now;
            bud |= Dripping;
            airborne |= HasFallingDrip;
            if (dripsReleased != intervals.Count)
            {
                RequireBreak(dripsReleased == intervals.Count + 1, "Skipped or simultaneous drops");
                long t = time.ElapsedMilliseconds;
                intervals.Add(t - lastDrop);
                lastDrop = t;
            }
        }
        RequireBreak(bud && airborne && intervals.Count == 3, "Expected attached bud and three falling drops");
        RequireBreak(intervals.All(ms => ms >= 800 && ms <= 1200), "Incorrect drip cadence");
        frames.Sort();
        File.AppendAllText(BreakLog, string.Format(
            "Right edge: release intervals {0} ms, target {1} Hz, UI updates {2:F1} Hz, p95 {3:F1} ms\r\n",
            string.Join("/", intervals), timer.Hz, 1000 / frames.Average(), frames[(int)(frames.Count * .95)]));

        start = time.ElapsedMilliseconds;
        do
        {
            yield return mid;
            RequireBreak(dripsReleased == 3 && alertCount == 1, "Extra drop or sound after pointer left");
            RequireBreak(time.ElapsedMilliseconds - start < 6000, "Lingering drip or clock");
        }
        while (progress > 0 || Dripping || HasFallingDrip || dripsLanded < 3);
        RequireBreak(dripsLanded == 3, "Unexpected landing count");

        foreach (int edge in new[] {0,2})
        {
            int prior = dripsReleased;
            side = edge;
            Point hot = edge == 0 ? new Point(area.Left,mid.Y) : new Point(mid.X,area.Top);
            DockAt(hot.X,hot.Y,false);
            dirty = true;
            start = time.ElapsedMilliseconds;
            bool refracted = false;
            while (time.ElapsedMilliseconds-start < 2100)
            {
                yield return hot;
                if (this.bud != null && this.bud.Strip != null && this.bud.Visible) refracted = true;
            }
            RequireBreak(dripsReleased == prior + 1 && alertCount == 1,"Wrong edge emission");
            if (isolated) RequireBreak(refracted, "Missing narrow optical strip");
            while (progress > 0 || Dripping || HasFallingDrip)
            {
                yield return mid;
                RequireBreak(time.ElapsedMilliseconds-start < 5500,"Extra drip or obstructed retraction");
            }
            RequireBreak(dripsReleased == prior + 1 && dripsLanded == dripsReleased,"Left/top uncollected drip");
            File.AppendAllText(BreakLog, "Edge " + edge + " released and landed once, optical strip=" + refracted + Environment.NewLine);
        }
        // Hold each excluded state long enough to expose an accidental release.
        side = 3;
        Point bottom = new Point(mid.X, area.Bottom - 1);
        DockAt(bottom.X, bottom.Y, false);
        dirty = true;
        start = time.ElapsedMilliseconds;
        while (time.ElapsedMilliseconds - start < 2300)
        {
            yield return bottom;
            RequireBreak(!Dripping && dripsReleased == 5 && clock.off && clock.running, "Drip on floor");
        }
        RequireBreak(phase == 1, "Bottom was not open");
        Toggle();
        side = 2;
        Point top = new Point(mid.X, area.Top);
        DockAt(top.X, top.Y, false);
        start = time.ElapsedMilliseconds;
        while (time.ElapsedMilliseconds - start < 1300)
        {
            yield return top;
            RequireBreak(!Dripping && dripsReleased == 5 && !clock.running && clock.off, "Drip while paused");
        }
        RequireBreak(phase == 1 && alertCount == 1, "Pause changed alert or display");
        foreach (Point p in CheckAutoReveal(mid, false)) yield return p;
        start = time.ElapsedMilliseconds;
        while (time.ElapsedMilliseconds - start < 1400)
        {
            yield return top;
            RequireBreak(!Dripping && dripsReleased == 5 && alertCount == 2, "Drip or repeated alert in focus");
        }
        File.AppendAllText(BreakLog, "PASS: 5 landed, 2 transition alerts only, no passive, bottom, paused or focus drips.");
    }

    public static int RunBreakProbe()
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        File.WriteAllText(BreakLog, "WinForms break animation, synthetic cursor, muted alerts\r\n");
        try
        {
            using (var form = new Drop(true))
                form.PlayBreakScenario();
            return 0;
        }
        catch (Exception e)
        {
            File.AppendAllText(BreakLog, "FAIL " + e);
            return 1;
        }
    }

    void PlayBreakScenario()
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        side = 1;
        DockAt(area.Right - 1, area.Top, false);
        Bounds = new Rectangle((int)x, (int)y, W, H);
        using (var script = BreakScenario().GetEnumerator())
        {
            Exception failure = null;
            Shown += (sender, args) =>
            {
                script.MoveNext();
                timer.Start(this, () =>
                {
                    try
                    {
                        StepAt(script.Current);
                        if (script.MoveNext()) return;
                    }
                    catch (Exception ex) { failure = ex; }
                    Close();
                });
            };
            FormClosed += (sender, args) => timer.Stop();
            Application.Run(this);
            if (failure != null) throw failure;
        }
    }
}

class BreakProbe
{
    [STAThread]
    static int Main() { return Drop.RunBreakProbe(); }
}
#endif
