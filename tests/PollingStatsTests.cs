using System;
using System.Collections.Generic;
using PawTune.Core;

static class PollingStatsTests
{
    const long Tps = 10000000; // 10 MHz, like QueryPerformanceFrequency on most Windows 10/11 PCs

    public static void Run()
    {
        Compute_Perfect8k();
        Compute_OneDoubleGap();
        Compute_Stall();
        Compute_BatchedNearZeroIntervalsCountAs1x();
        Compute_FewerThanTwoReports_IsInvalid();
        Compute_FocusLost_IsInvalid();
        Compute_P999_NearestRank();
        Compute_ZeroDuration_IsInvalid();
        Compute_UnknownNominal_IsInvalid();
        Compute_CountBeyondTicks_IsClamped();
        ToJson_UsesInvariantNumbers();
        Compute_UnknownNominal_StillReportsRate();
        Compute_1kJitter_IsNotAStall();
    }

    // Builds a capture from tick intervals (first tick at 0).
    static RawCapture Capture(IList<long> intervals)
    {
        RawCapture c = new RawCapture();
        c.TicksPerSecond = Tps;
        c.Ticks = new long[intervals.Count + 1];
        for (int i = 0; i < intervals.Count; i++) c.Ticks[i + 1] = c.Ticks[i] + intervals[i];
        c.Count = c.Ticks.Length;
        c.DeviceName = "test";
        return c;
    }

    static List<long> Repeat(long interval, int n)
    {
        List<long> l = new List<long>(n);
        for (int i = 0; i < n; i++) l.Add(interval);
        return l;
    }

    static void Compute_Perfect8k()
    {
        PollingStats s = PollingStats.Compute(Capture(Repeat(1250, 8000)), 8000);
        T.Ok(Math.Abs(s.ReportsPerSecond - 8000) <= 0.5, "8k: reports/s " + s.ReportsPerSecond);
        T.Eq(8001, s.Reports, "8k: reports");
        T.Eq(125.0, s.P50Us, "8k: p50");
        T.Eq(125.0, s.NominalUs, "8k: nominal");
        T.Eq(1.0, s.Share1x, "8k: share 1x");
        T.Eq(0L, s.MissedSlots, "8k: missed");
        T.Eq(0, s.Stalls, "8k: stalls");
        T.Ok(s.Valid, "8k: valid");
    }

    static void Compute_OneDoubleGap()
    {
        List<long> iv = Repeat(1250, 8000);
        iv[4000] = 2500;
        PollingStats s = PollingStats.Compute(Capture(iv), 8000);
        T.Eq(1.0 / 8000, s.Share2x, "gap: share 2x");
        T.Eq(1L, s.MissedSlots, "gap: missed");
        T.Eq(0, s.Stalls, "gap: no stall");
    }

    static void Compute_Stall()
    {
        List<long> iv = Repeat(1250, 8000);
        iv[100] = 15000;
        PollingStats s = PollingStats.Compute(Capture(iv), 8000);
        T.Eq(1, s.Stalls, "stall: count");
        T.Eq(11L, s.MissedSlots, "stall: missed");
        T.Eq(1500.0, s.MaxUs, "stall: max");
        T.Eq(1.0 / 8000, s.Share3xPlus, "stall: share 3x+");
    }

    static void Compute_BatchedNearZeroIntervalsCountAs1x()
    {
        List<long> iv = new List<long>();
        for (int i = 0; i < 1000; i++) iv.Add(i % 2 == 0 ? 5 : 2495);
        PollingStats s = PollingStats.Compute(Capture(iv), 8000);
        T.Eq(0.5, s.Share1x, "batched: share 1x");
        T.Eq(0.5, s.Share2x, "batched: share 2x");
    }

    static void Compute_FewerThanTwoReports_IsInvalid()
    {
        RawCapture c = new RawCapture();
        c.TicksPerSecond = Tps;
        c.Ticks = new long[] { 42 };
        c.Count = 1;
        PollingStats s = PollingStats.Compute(c, 8000);
        T.Ok(!s.Valid, "few: invalid");
        T.Ok(s.InvalidReason != null && s.InvalidReason.Contains("move the mouse"), "few: reason");
        T.Eq(0.0, s.ReportsPerSecond, "few: no divide by zero");

        RawCapture empty = new RawCapture();
        empty.TicksPerSecond = Tps;
        T.Ok(!PollingStats.Compute(empty, 8000).Valid, "few: null ticks invalid");
    }

    static void Compute_FocusLost_IsInvalid()
    {
        RawCapture c = Capture(Repeat(1250, 100));
        c.FocusLost = true;
        PollingStats s = PollingStats.Compute(c, 8000);
        T.Ok(!s.Valid, "focus: invalid");
        T.Ok(s.InvalidReason != null && s.InvalidReason.Contains("lost focus"), "focus: reason");
    }

    static void Compute_P999_NearestRank()
    {
        List<long> iv = Repeat(1250, 1000);
        iv[500] = 20000;
        PollingStats s = PollingStats.Compute(Capture(iv), 8000);
        T.Eq(125.0, s.P999Us, "p999: nearest rank");
        T.Eq(2000.0, s.MaxUs, "p999: max");
        T.Eq(125.0, s.P99Us, "p99");
    }

    static void Compute_ZeroDuration_IsInvalid()
    {
        PollingStats s = PollingStats.Compute(Capture(Repeat(0, 10)), 8000);
        T.Ok(!s.Valid, "zero duration: invalid");
        T.Ok(!double.IsInfinity(s.ReportsPerSecond) && !double.IsNaN(s.ReportsPerSecond), "zero duration: finite rate");
    }

    static void Compute_UnknownNominal_IsInvalid()
    {
        PollingStats s = PollingStats.Compute(Capture(Repeat(1250, 100)), 0);
        T.Ok(!s.Valid, "nominal 0: invalid");
        T.Ok(s.InvalidReason != null && s.InvalidReason.Contains("polling rate"), "nominal 0: reason");
    }

    static void Compute_CountBeyondTicks_IsClamped()
    {
        RawCapture c = Capture(Repeat(1250, 10));
        c.Count = 500;
        PollingStats s = PollingStats.Compute(c, 8000);
        T.Eq(11, s.Reports, "clamp: reports");
    }

    static void ToJson_UsesInvariantNumbers()
    {
        System.Globalization.CultureInfo saved = System.Threading.Thread.CurrentThread.CurrentCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            List<long> iv = Repeat(1250, 8000);
            iv[4000] = 2500;
            string j = PollingStats.Compute(Capture(iv), 8000).ToJson();
            T.Ok(j.Contains("\"share2x\":0.000125"), "json invariant decimal: " + j);
            T.Ok(j.Contains("\"valid\":true"), "json valid flag");
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = saved;
        }
    }

    static void Compute_UnknownNominal_StillReportsRate()
    {
        PollingStats s = PollingStats.Compute(Capture(Repeat(1250, 100)), 0);
        T.Ok(Math.Abs(s.ReportsPerSecond - 8000) <= 0.5, "nominal 0: reports/s still computed " + s.ReportsPerSecond);
        T.Eq(125.0, s.P50Us, "nominal 0: p50 still computed");
        T.Ok(!s.Valid, "nominal 0: still invalid");
    }

    static void Compute_1kJitter_IsNotAStall()
    {
        List<long> iv = new List<long>();
        for (int i = 0; i < 1000; i++) iv.Add(i % 2 == 0 ? 9900 : 10100);
        PollingStats s = PollingStats.Compute(Capture(iv), 1000);
        T.Eq(0, s.Stalls, "1k jitter: no stalls");
        PollingStats g = PollingStats.Compute(Capture(Repeat(10000, 10)), 500);
        T.Eq(0, g.Stalls, "500 Hz on time: no stalls");
    }
}
