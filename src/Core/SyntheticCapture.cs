using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    // Made-up captures for the demo and for tests: 1 tick = 1 microsecond. They exercise the real analyzers
    // end to end; they say nothing about any real mouse and the demo labels every result as synthetic.
    public static class SyntheticCapture
    {
        sealed class Rng
        {
            ulong s;
            public Rng(int seed) { s = 0x9E3779B97F4A7C15UL ^ (ulong)(uint)seed; if (s == 0) s = 1; }
            public double Next()   // [0, 1)
            {
                s ^= s >> 12; s ^= s << 25; s ^= s >> 27;
                return ((s * 0x2545F4914F6CDD1DUL) >> 11) / 9007199254740992.0;
            }
        }

        sealed class B
        {
            public readonly List<long> T = new List<long>();
            public readonly List<int> X = new List<int>(), Y = new List<int>();
            public readonly List<ushort> Btn = new List<ushort>();
            public void Add(long us, int dx, int dy, int buttons) { T.Add(us); X.Add(dx); Y.Add(dy); Btn.Add((ushort)buttons); }
            public RawCapture Build(double windowSeconds)
            {
                RawCapture c = new RawCapture();
                c.Ticks = T.ToArray();
                c.Count = T.Count;
                c.TicksPerSecond = 1000000;
                c.WindowSeconds = windowSeconds;
                c.Dx = X.ToArray(); c.Dy = Y.ToArray(); c.Buttons = Btn.ToArray();
                c.DeviceName = "synthetic";
                return c;
            }
        }

        // Reports at `hz` with arrival jitter of +/- jitter/2 of a period.
        public static RawCapture Polling(int hz, double seconds, double jitter, int seed)
        {
            B b = new B();
            Rng rng = new Rng(seed);
            double period = 1e6 / Math.Max(1, hz);
            int n = (int)Math.Round(hz * seconds);
            long last = 0;
            for (int i = 0; i < n; i++)
            {
                long t = (long)Math.Round(i * period + (rng.Next() - 0.5) * jitter * period);
                if (t < last) t = last;
                last = t;
                b.Add(t, (i & 1) == 0 ? 1 : -1, 0, 0);
            }
            return b.Build(seconds);
        }

        // Nothing touches the mouse: no reports at all.
        public static RawCapture Still(double seconds) { return new B().Build(seconds); }

        // A straight swipe along X over `distanceMm` at `dpi`, with the sensor reading `errorPercent` off.
        public static RawCapture Swipe(double distanceMm, int dpi, double errorPercent)
        {
            B b = new B();
            long total = (long)Math.Round(distanceMm / 25.4 * dpi * (1.0 + errorPercent / 100.0));
            const int reports = 200;
            long each = total / reports, extra = total % reports;
            for (int i = 0; i < reports; i++) b.Add(i * 1000L, (int)(each + (i < extra ? 1 : 0)), 0, 0);
            return b.Build(1.0);
        }

        // `flicks` quick movements with a decaying tail of `tailReports` small reports, 200 ms apart.
        public static RawCapture Flicks(int flicks, int tailReports)
        {
            B b = new B();
            int[] ramp = new int[] { 6, 12, 20, 30, 40, 30, 20 };
            long t = 0;
            for (int f = 0; f < flicks; f++)
            {
                foreach (int v in ramp) { b.Add(t, v, 0, 0); t += 1000; }
                for (int i = 0; i < tailReports; i++) { b.Add(t, Math.Max(1, 4 - i / 2), 0, 0); t += 1000; }
                t += 200000;
            }
            return b.Build(t / 1e6);
        }

        // `count` swipes of exactly `countsTotal` |dx| counts each, at `peakPerReport` counts per report (so this
        // sets the swipe's peak speed), `gapMs` apart. Pick a `gapMs` over SpeedConsistency's 50 ms split and a
        // `countsTotal` that is a multiple of `peakPerReport` so every report but a none is at the full peak.
        public static RawCapture Swipes(int count, int countsTotal, int peakPerReport, double gapMs)
        {
            B b = new B();
            int peak = Math.Max(1, peakPerReport);
            int reports = countsTotal / peak;
            int rem = countsTotal - reports * peak;
            long t = 0;
            for (int s = 0; s < count; s++)
            {
                for (int i = 0; i < reports; i++) { b.Add(t, peak, 0, 0); t += 1000; }
                if (rem > 0) { b.Add(t, rem, 0, 0); t += 1000; }
                t += (long)(gapMs * 1000.0);
            }
            return b.Build(t / 1e6);
        }

        // Left-button presses held `pressMs`, `gapMs` between release and the next press.
        public static RawCapture Clicks(int presses, double pressMs, double gapMs)
        {
            B b = new B();
            double t = 100000;   // microseconds
            for (int i = 0; i < presses; i++)
            {
                b.Add((long)t, 0, 0, 0x1);
                t += pressMs * 1000.0;
                b.Add((long)t, 0, 0, 0x2);
                t += gapMs * 1000.0;
            }
            return b.Build(t / 1e6);
        }
    }
}
