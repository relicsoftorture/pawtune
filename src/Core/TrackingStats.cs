using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    // Helpers shared by the analyzers below.
    static class CaptureMath
    {
        public static double Median(List<double> v)
        {
            if (v.Count == 0) return 0.0;
            List<double> s = new List<double>(v);
            s.Sort();
            int m = s.Count / 2;
            return (s.Count % 2 == 1) ? s[m] : (s[m - 1] + s[m]) / 2.0;
        }

        public static bool HasDeltas(RawCapture c)
        {
            return c != null && c.Dx != null && c.Dy != null && c.Dx.Length >= c.Count && c.Dy.Length >= c.Count;
        }

        public static double SecondsOf(RawCapture c)
        {
            if (c.WindowSeconds > 0.0) return c.WindowSeconds;
            if (c.Count >= 2 && c.TicksPerSecond > 0)
                return (double)(c.Ticks[c.Count - 1] - c.Ticks[0]) / c.TicksPerSecond;
            return 0.0;
        }
    }

    // How many reports the sensor sends while the mouse lies untouched. Counts are sensor counts as
    // Windows received them; this is a noise check, not a latency measurement.
    public sealed class NoiseStats
    {
        public bool Valid;
        public string InvalidReason = "";
        public string Note = "";
        public int Reports, MovingReports;
        public long CountsAbs;
        public double Seconds, MovingPerMinute;

        public static NoiseStats Compute(RawCapture c)
        {
            NoiseStats n = new NoiseStats();
            if (c == null) { n.InvalidReason = "no capture"; return n; }
            if (c.FocusLost) { n.InvalidReason = "the window lost focus during the capture"; return n; }
            if (!CaptureMath.HasDeltas(c)) { n.InvalidReason = "motion deltas were not recorded"; return n; }
            n.Seconds = CaptureMath.SecondsOf(c);
            if (n.Seconds <= 0.0) { n.InvalidReason = "the capture window length is unknown"; return n; }
            n.Reports = c.Count;
            for (int i = 0; i < c.Count; i++)
            {
                if (c.Dx[i] != 0 || c.Dy[i] != 0)
                {
                    n.MovingReports++;
                    n.CountsAbs += Math.Abs((long)c.Dx[i]) + Math.Abs((long)c.Dy[i]);
                }
            }
            n.MovingPerMinute = n.MovingReports * 60.0 / n.Seconds;
            if (c.Count == 0)
                n.Note = "No reports arrived. A still sensor sends none, but this is also what a capture that never saw the INCA looks like; run the polling test to confirm the device is seen.";
            n.Valid = true;
            return n;
        }
    }

    // Compares counts reported for a ruler-measured swipe against the configured DPI.
    // Real sensors can deviate by a percent or two; this reports the number, it does not correct it.
    public sealed class CpiCheck
    {
        public bool Valid;
        public string InvalidReason = "";
        public char Axis = 'X';
        public double CountsAlongAxis, MeasuredCpi, NominalDpi, ErrorPercent, DistanceMm;

        public static CpiCheck Compute(RawCapture c, double distanceMm, int nominalDpi)
        {
            CpiCheck r = new CpiCheck();
            r.DistanceMm = distanceMm;
            r.NominalDpi = nominalDpi;
            if (c == null) { r.InvalidReason = "no capture"; return r; }
            if (distanceMm <= 0.0) { r.InvalidReason = "the swipe distance must be greater than zero"; return r; }
            if (nominalDpi <= 0) { r.InvalidReason = "the configured DPI is unknown"; return r; }
            if (c.FocusLost) { r.InvalidReason = "the window lost focus during the capture"; return r; }
            if (!CaptureMath.HasDeltas(c)) { r.InvalidReason = "motion deltas were not recorded"; return r; }
            long sx = 0, sy = 0;
            for (int i = 0; i < c.Count; i++) { sx += c.Dx[i]; sy += c.Dy[i]; }
            long ax = Math.Abs(sx), ay = Math.Abs(sy);
            if (ax == 0 && ay == 0) { r.InvalidReason = "no movement was recorded"; return r; }
            r.Axis = ax >= ay ? 'X' : 'Y';
            r.CountsAlongAxis = (double)Math.Max(ax, ay);
            r.MeasuredCpi = r.CountsAlongAxis / (distanceMm / 25.4);
            r.ErrorPercent = (r.MeasuredCpi - nominalDpi) / nominalDpi * 100.0;
            r.Valid = true;
            return r;
        }
    }

    // How many reports trail off after a fast flick stops. INFERRED metric: it counts reports Windows
    // received after the peak, which mixes sensor smoothing, the mouse's report scheduling and the way
    // the hand decelerates. Compare the same hand motion before/after a setting, not absolute values.
    public sealed class TailStats
    {
        public const double SegmentGapMs = 50.0;
        public const int MinSegmentReports = 10;
        public const int MinPeakSpeed = 8;

        public bool Valid;
        public string InvalidReason = "";
        public string Note = "INFERRED metric: reports delivered after the fast part of a flick, not measured sensor smoothing.";
        public int Flicks;
        public double MedianTailReports, MedianTailMs;

        public static TailStats Compute(RawCapture c)
        {
            TailStats t = new TailStats();
            if (c == null) { t.InvalidReason = "no capture"; return t; }
            if (c.FocusLost) { t.InvalidReason = "the window lost focus during the capture"; return t; }
            if (!CaptureMath.HasDeltas(c)) { t.InvalidReason = "motion deltas were not recorded"; return t; }
            if (c.TicksPerSecond <= 0) { t.InvalidReason = "the timer frequency is unknown"; return t; }
            double gapTicks = SegmentGapMs / 1000.0 * c.TicksPerSecond;
            List<double> tailReports = new List<double>();
            List<double> tailMs = new List<double>();
            int start = 0;
            for (int i = 1; i <= c.Count; i++)
            {
                bool split = i == c.Count || (c.Ticks[i] - c.Ticks[i - 1]) >= gapTicks;
                if (!split) continue;
                Segment(c, start, i, tailReports, tailMs);
                start = i;
            }
            t.Flicks = tailReports.Count;
            if (t.Flicks == 0)
            {
                t.InvalidReason = "no flick found: it needs at least " + MinSegmentReports + " reports with a peak of " + MinPeakSpeed + " counts";
                return t;
            }
            t.MedianTailReports = CaptureMath.Median(tailReports);
            t.MedianTailMs = CaptureMath.Median(tailMs);
            t.Valid = true;
            return t;
        }

        static void Segment(RawCapture c, int from, int to, List<double> tailReports, List<double> tailMs)
        {
            if (to - from < MinSegmentReports) return;
            int peak = 0;
            for (int i = from; i < to; i++) peak = Math.Max(peak, Math.Abs(c.Dx[i]) + Math.Abs(c.Dy[i]));
            if (peak < MinPeakSpeed) return;
            int hi = from;
            for (int i = from; i < to; i++)
                if ((Math.Abs(c.Dx[i]) + Math.Abs(c.Dy[i])) * 2 >= peak) hi = i;
            int moving = 0;
            for (int i = hi + 1; i < to; i++)
                if (c.Dx[i] != 0 || c.Dy[i] != 0) moving++;
            tailReports.Add(moving);
            tailMs.Add((double)(c.Ticks[to - 1] - c.Ticks[hi]) * 1000.0 / c.TicksPerSecond);
        }
    }
}
