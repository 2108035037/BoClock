using System;
using System.Linq;
using System.Drawing;
using System.IO;
partial class Drop
{
    public static void Sweep()
    {
        using (var d = new Drop(true))
        {
            d.RandomShots();
        }
    }
    void RandomShots()
    {
        int rounds = 240;
        int[] rates = { 60, 90, 120, 144, 165, 240 };
        float max = 0, min = 999;
        var samples = new Random(11);
        for (int i = 0; i < rounds; i++)
        {
            rng = new Random(i);
            scale = new float[] { 1f, 1.25f, 1.5f }[i % 3];
            var start = new Point(area.Left + samples.Next(area.Width), area.Top + samples.Next(area.Height));
            grab = new PointF(CX, CY);
            Scatter(start, new PointF(samples.Next(-1900, 1901), samples.Next(-1750, 1751)), i % 2 == 0);
            Check(drops.Count == Count);
            float area0 = drops.Sum(b => b.R * b.R), elapsed = 0;
            for (int j = 0; bursting && elapsed < 13; j++)
            {
                var dt = i % 4 < 2 ? 1f / rates[i / 4 % rates.Length] : (float)(.009 + samples.NextDouble() * .046);
                Cascade(dt);
                elapsed += dt;
                if (drops.Count > 0)
                    Check(Math.Abs(drops.Sum(b => b.R * b.R) - area0) < .01f);
            }
            Check(!bursting && drops.Count == 0 && merges == Count - 1 && phase == 1 && water == 1);
            min = Math.Min(min, elapsed);
            max = Math.Max(max, elapsed);
        }
        File.WriteAllText("sweep.txt", String.Format("PASS: {0} trials, 120 impact and 120 shake; 60/90/120/144/165/240 Hz + jitter; 100,125,150% DPI; radius squared conserved; merged in {1:F2}-{2:F2}s", rounds, min, max));
        foreach (var b in pool)
            b.Dispose();
    }
}
class Sim
{
    [STAThread]
    static void Main()
    {
        Drop.Sweep();
    }
}
