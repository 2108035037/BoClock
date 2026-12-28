using System;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

partial class Drop
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string device, int mode, [In, Out] byte[] data);

    static int RefreshRate(string device)
    {
        // DEVMODEW.dmSize and dmDisplayFrequency, both independent of pointer width.
        byte[] mode = new byte[220];
        mode[68] = 220;
        int hz = EnumDisplaySettings(device, -1, mode) ? BitConverter.ToInt32(mode, 184) : 0;
        return hz >= 20 && hz <= 1000 ? hz : 60;
    }
    Rectangle currentDisplay;
    long pollMode;
    void FollowDisplay(Point cursor, long now)
    {
        Point point = drag ? cursor : new Point((int)(x + CX * scale), (int)(y + CY * scale));
        if (currentDisplay.Contains(point) && now < pollMode)
            return;
        Screen screen = Screen.FromPoint(point);
        currentDisplay = screen.Bounds;
        timer.Hz = RefreshRate(screen.DeviceName);
        pollMode = now + 4000;
    }

    // Keep a single frame pending. Post a native window message so input can
    // be interleaved with drawing even if the previous frame overran.
    sealed class FramePump : IDisposable
    {
        public const int Pulse = 0x8000 + 731;
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW")]
        static extern IntPtr NewTimer(IntPtr p, IntPtr name, uint flags, uint access);
        [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IntPtr timer, ref long due, int period, IntPtr callback, IntPtr arg, bool resume);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint ms);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        volatile bool done;
        volatile int idle = 60;
        public volatile int Hz = 60;
        int pending;
        Action tick;
        IntPtr target;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        Thread thread;
        public void Animate()
        {
            if (idle == 0 || done)
                return;
            idle = 0;
            wake.Set();
        }
        public void Rest(int ms)
        {
            idle = ms;
        }
        public void Start(Control owner, Action action)
        {
            target = owner.Handle;
            tick = action;
            thread = new Thread(Loop) { IsBackground = true, Name = "泊时钟 · 画面调度" };
            thread.Start();
        }
        public void Deliver()
        {
            Interlocked.Exchange(ref pending, 0);
            if (!done && tick != null)
                tick();
        }
        void Loop()
        {
            IntPtr h = NewTimer(IntPtr.Zero, IntPtr.Zero, 2, 0x100002);
            long next = Stopwatch.GetTimestamp();
            try
            {
                while (!done)
                {
                    int delay = idle;
                    if (delay > 0)
                    {
                        wake.WaitOne(delay);
                        next = Stopwatch.GetTimestamp();
                    }
                    else
                    {
                        long step = Stopwatch.Frequency / Hz, now = Stopwatch.GetTimestamp();
                        next += step;
                        if (next <= now)
                            next = now;
                        else
                        {
                            long due = -Math.Max(1, (next - now) * 10000000L / Stopwatch.Frequency);
                            if (h != IntPtr.Zero && SetWaitableTimer(h, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                                WaitForSingleObject(h, 60);
                            else
                                Thread.Sleep(Math.Max(1, (int)(-due / 10000)));
                        }
                    }
                    if (done || Interlocked.CompareExchange(ref pending, 1, 0) != 0)
                        continue;
                    if (!PostMessage(target, Pulse, IntPtr.Zero, IntPtr.Zero))
                        Interlocked.Exchange(ref pending, 0);
                }
            }
            finally { if (h != IntPtr.Zero) CloseHandle(h); }
        }
        public void Stop()
        {
            if (!done)
            {
                done = true;
                wake.Set();
            }
        }
        public void Dispose()
        {
            Stop();
            if (thread != null)
                thread.Join();
            wake.Dispose();
        }
    }
    readonly FramePump timer = new FramePump();
}
