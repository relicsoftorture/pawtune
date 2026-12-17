using System;
using System.Collections.Generic;
using System.Globalization;

namespace PawTune.Core
{
    // One foreground Raw Input capture: a QPC timestamp per input report from the INCA.
    public sealed class RawCapture
    {
        public long[] Ticks;
        public int Count;
        public long TicksPerSecond;
        public bool FocusLost;
        // Seconds the capture window was open (0 = unknown, derive it from the timestamps).
        public double WindowSeconds;
        // Per-report relative motion and Raw Input button flags, parallel to Ticks (null = not recorded).
        public int[] Dx, Dy;
        public ushort[] Buttons;
        public string DeviceName;
        public Dictionary<string, int> ReportsPerDevice = new Dictionary<string, int>();
    }

    // Report-delivery statistics. Host arrival times only: Raw Input carries no device timestamps,
    // so this measures how evenly reports reach Windows, not motion or click latency.
    public sealed class PollingStats
    {
        public const double StallUs = 1000.0;

        public int Reports;
        public double Seconds, ReportsPerSecond, NominalUs;
        public double P50Us, P90Us, P99Us, P999Us, MaxUs;
        public double Share1x, Share2x, Share3xPlus;
        public long MissedSlots;
        public int Stalls;
        public double StallThresholdUs;
        public bool Valid;
        public string InvalidReason;

        public static PollingStats Compute(RawCapture c, int nominalHz)
        {
            PollingStats s = new PollingStats();
            int count = c.Ticks == null ? 0 : Math.Min(c.Count, c.Ticks.Length);
            s.Reports = Math.Max(0, count);
            if (count < 2) return s.Invalidate("no reports: move the mouse during capture");
            if (c.TicksPerSecond <= 0) return s.Invalidate("no timer frequency");
            s.Seconds = (c.Ticks[count - 1] - c.Ticks[0]) / (double)c.TicksPerSecond;
            if (s.Seconds <= 0) return s.Invalidate("capture has zero duration");
            s.ReportsPerSecond = (count - 1) / s.Seconds;

            int n = count - 1;
            double[] us = new double[n];
            for (int i = 0; i < n; i++) us[i] = (c.Ticks[i + 1] - c.Ticks[i]) * 1e6 / c.TicksPerSecond;

            // A stall is an interval over 1 ms and over two report slots, so on-time 1 kHz / 500 Hz
            // intervals with normal jitter are not counted.
            s.StallThresholdUs = nominalHz > 0 ? Math.Max(StallUs, 2e6 / nominalHz) : StallUs;
            if (nominalHz > 0)
            {
                s.NominalUs = 1e6 / nominalHz;
                int k1 = 0, k2 = 0, k3 = 0;
                for (int i = 0; i < n; i++)
                {
                    long k = Math.Max(1L, (long)Math.Round(us[i] / s.NominalUs, MidpointRounding.AwayFromZero));
                    if (k == 1) k1++; else if (k == 2) k2++; else k3++;
                    s.MissedSlots += k - 1;
                }
                s.Share1x = k1 / (double)n;
                s.Share2x = k2 / (double)n;
                s.Share3xPlus = k3 / (double)n;
            }
            for (int i = 0; i < n; i++) if (us[i] > s.StallThresholdUs) s.Stalls++;

            Array.Sort(us);
            s.P50Us = Rank(us, 0.50);
            s.P90Us = Rank(us, 0.90);
            s.P99Us = Rank(us, 0.99);
            s.P999Us = Rank(us, 0.999);
            s.MaxUs = us[n - 1];

            if (nominalHz <= 0) return s.Invalidate("unknown polling rate: intervals not classified");
            if (c.FocusLost) return s.Invalidate("window lost focus; Windows throttles background input");
            s.Valid = true;
            return s;
        }

        // Nearest rank: sorted[ceil(p*n) - 1]. The epsilon keeps 0.999*1000 from rounding up to 1000.
        static double Rank(double[] sorted, double p)
        {
            int idx = (int)Math.Ceiling(p * sorted.Length - 1e-9) - 1;
            return sorted[Math.Max(0, Math.Min(sorted.Length - 1, idx))];
        }

        PollingStats Invalidate(string reason)
        {
            Valid = false;
            InvalidReason = reason;
            return this;
        }

        public string ToJson()
        {
            return Json.Obj(
                "reports", Reports.ToString(CultureInfo.InvariantCulture),
                "seconds", Num(Seconds),
                "reportsPerSecond", Num(ReportsPerSecond),
                "nominalUs", Num(NominalUs),
                "p50Us", Num(P50Us), "p90Us", Num(P90Us), "p99Us", Num(P99Us), "p999Us", Num(P999Us), "maxUs", Num(MaxUs),
                "share1x", Num(Share1x), "share2x", Num(Share2x), "share3xPlus", Num(Share3xPlus),
                "missedSlots", MissedSlots.ToString(CultureInfo.InvariantCulture),
                "stalls", Stalls.ToString(CultureInfo.InvariantCulture),
                "stallThresholdUs", Num(StallThresholdUs),
                "valid", Valid ? "true" : "false",
                "invalidReason", Json.Str(InvalidReason));
        }

        internal static string Num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return v.ToString("0.######", CultureInfo.InvariantCulture);
        }
    }
}
