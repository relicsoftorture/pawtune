using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    // Turns analyzer results into the named numbers a saved run keeps. An invalid result produces nothing:
    // a run that didn't measure anything is shown to the user but never saved as a "result".
    public static class BenchMetrics
    {
        public static List<BenchMetric> Noise(NoiseStats s)
        {
            List<BenchMetric> m = new List<BenchMetric>();
            if (s == null || !s.Valid) return m;
            m.Add(new BenchMetric("moving reports per minute", s.MovingPerMinute, "/min"));
            m.Add(new BenchMetric("counts while still", s.CountsAbs, "counts"));
            m.Add(new BenchMetric("reports", s.Reports, ""));
            return m;
        }

        public static List<BenchMetric> Cpi(CpiCheck s)
        {
            List<BenchMetric> m = new List<BenchMetric>();
            if (s == null || !s.Valid) return m;
            m.Add(new BenchMetric("measured CPI", s.MeasuredCpi, "CPI"));
            m.Add(new BenchMetric("error", s.ErrorPercent, "%"));
            m.Add(new BenchMetric("counts along axis", s.CountsAlongAxis, "counts"));
            m.Add(new BenchMetric("configured DPI", s.NominalDpi, "DPI"));
            return m;
        }

        public static List<BenchMetric> Tail(TailStats s)
        {
            List<BenchMetric> m = new List<BenchMetric>();
            if (s == null || !s.Valid) return m;
            m.Add(new BenchMetric("flicks", s.Flicks, ""));
            m.Add(new BenchMetric("median tail reports", s.MedianTailReports, "reports"));
            m.Add(new BenchMetric("median tail ms", s.MedianTailMs, "ms"));
            return m;
        }

        public static List<BenchMetric> Speed(SpeedConsistency s)
        {
            List<BenchMetric> m = new List<BenchMetric>();
            if (s == null || !s.Valid) return m;
            m.Add(new BenchMetric("median counts, slow swipes", s.MedianCountsSlow, "counts"));
            m.Add(new BenchMetric("median counts, fast swipes", s.MedianCountsFast, "counts"));
            m.Add(new BenchMetric("difference", s.DiffPercent, "%"));
            m.Add(new BenchMetric("flagged above", s.ThresholdPercent, "%"));
            return m;
        }

        public static List<BenchMetric> Click(ClickStats s)
        {
            List<BenchMetric> m = new List<BenchMetric>();
            if (s == null || !s.Valid) return m;
            m.Add(new BenchMetric("presses", s.Presses, ""));
            m.Add(new BenchMetric("shortest press", s.MinPressMs, "ms"));
            m.Add(new BenchMetric("median press", s.MedianPressMs, "ms"));
            m.Add(new BenchMetric("chatter suspects", s.ChatterSuspects, ""));
            return m;
        }

        // One polling capture (the Diagnostics health check).
        public static List<BenchMetric> Polling(PollingStats s)
        {
            List<BenchMetric> m = new List<BenchMetric>();
            if (s == null || !s.Valid) return m;
            m.Add(new BenchMetric("reports per second", s.ActiveReportsPerSecond, "/s"));
            m.Add(new BenchMetric("on-time intervals", s.Share1x * 100.0, "%"));
            m.Add(new BenchMetric("p99 vs nominal", s.NominalUs > 0 ? s.P99Us / s.NominalUs : 0.0, "x"));
            m.Add(new BenchMetric("stalls", s.ActiveStalls, ""));
            m.Add(new BenchMetric("missed slots", s.ActiveMissedSlots, ""));
            m.Add(new BenchMetric("pauses over 100 ms", s.Pauses, ""));
            return m;
        }

        // Median across the usable runs of each condition. Excluded and invalid runs don't count.
        public static List<BenchMetric> Ab(AbReport r)
        {
            List<BenchMetric> m = new List<BenchMetric>();
            if (r == null) return m;
            for (int cond = 0; cond < 2; cond++)
            {
                string p = cond == 0 ? "A " : "B ";
                List<double> rate = new List<double>(), p99 = new List<double>(), p99x = new List<double>(), max = new List<double>(),
                    stalls = new List<double>(), missed = new List<double>(), onTime = new List<double>();
                foreach (AbRun run in r.Runs)
                {
                    if (run.Condition != cond || run.Excluded || run.Stats == null || !run.Stats.Valid) continue;
                    rate.Add(run.Stats.ActiveReportsPerSecond);
                    p99.Add(run.Stats.P99Us);
                    p99x.Add(run.Stats.NominalUs > 0 ? run.Stats.P99Us / run.Stats.NominalUs : 0.0);
                    max.Add(run.Stats.ActiveMaxUs);
                    stalls.Add(run.Stats.ActiveStalls);
                    missed.Add(run.Stats.ActiveMissedSlots);
                    onTime.Add(run.Stats.Share1x * 100.0);
                }
                if (rate.Count == 0) continue;
                m.Add(new BenchMetric(p + "reports per second", CaptureMath.Median(rate), "/s"));
                m.Add(new BenchMetric(p + "p99 interval", CaptureMath.Median(p99), "us"));
                m.Add(new BenchMetric(p + "p99 vs nominal", CaptureMath.Median(p99x), "x"));
                m.Add(new BenchMetric(p + "max interval", CaptureMath.Median(max), "us"));
                m.Add(new BenchMetric(p + "stalls", CaptureMath.Median(stalls), "per run"));
                m.Add(new BenchMetric(p + "missed slots", CaptureMath.Median(missed), "per run"));
                m.Add(new BenchMetric(p + "on-time intervals", CaptureMath.Median(onTime), "%"));
            }
            return m;
        }
    }
}
