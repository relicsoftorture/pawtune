using System;
using System.Collections.Generic;
using PawTune.Core;

// Synthetic captures: 1 tick = 1 microsecond (TicksPerSecond = 1,000,000). Swipes are 300 ms apart, well over
// the 50 ms gap the analyzer splits them on.
static class SpeedConsistencyTests
{
    public static void Run()
    {
        Consistent_SameCountsDifferentSpeed();
        Flagged_FewerCountsWhenSlow();
        Flagged_FewerCountsWhenFast();
        Boundary_DiffAtFloorThreshold_IsConsistent();
        Boundary_DiffJustOverFloorThreshold_IsFlagged();
        Inconclusive_TooFewSwipes();
        Inconclusive_SpeedsNotFarApart();
        Inconclusive_FocusLost();
        Invalid_NoCapture();
        Invalid_NoDeltas();
        Invalid_NoTimer();
    }

    sealed class Builder
    {
        public readonly List<long> T = new List<long>();
        public readonly List<int> X = new List<int>(), Y = new List<int>();
        public readonly List<ushort> B = new List<ushort>();
        public bool Focus;
        public bool NoDeltas;
        public long TicksPerSecond = 1000000;
        public Builder Add(long us, int dx) { T.Add(us); X.Add(dx); Y.Add(0); B.Add(0); return this; }
        public RawCapture Build()
        {
            RawCapture c = new RawCapture();
            c.Ticks = T.ToArray();
            c.Count = T.Count;
            c.TicksPerSecond = TicksPerSecond;
            c.FocusLost = Focus;
            c.WindowSeconds = T.Count > 0 ? (double)T[T.Count - 1] / 1000000.0 + 1.0 : 1.0;
            if (!NoDeltas) { c.Dx = X.ToArray(); c.Dy = Y.ToArray(); c.Buttons = B.ToArray(); }
            return c;
        }
    }

    // n-1 reports of `peak`, then one report with whatever is left, so the swipe's total is exactly `total`
    // and its peak-per-report is exactly `peak` (as long as the remainder does not exceed it).
    static int[] Uniform(int total, int n, int peak)
    {
        int[] v = new int[n];
        int rem = total;
        for (int i = 0; i < n - 1; i++) { v[i] = peak; rem -= peak; }
        v[n - 1] = rem;
        return v;
    }

    static void AddSwipe(Builder b, ref long t, int[] reports)
    {
        foreach (int v in reports) { b.Add(t, v); t += 1000; }
        t += 300000;
    }

    static RawCapture FiveSwipes(int total, int n, int peak)
    {
        Builder b = new Builder();
        long t = 0;
        for (int s = 0; s < 5; s++) AddSwipe(b, ref t, Uniform(total, n, peak));
        return b.Build();
    }

    static void Consistent_SameCountsDifferentSpeed()
    {
        RawCapture slow = FiveSwipes(1000, 20, 50);   // peak 50
        RawCapture fast = FiveSwipes(1000, 5, 200);    // peak 200: 4x the slow peak
        SpeedConsistency r = SpeedConsistency.Compute(slow, fast);
        T.Ok(r.Valid, "speed: valid: " + r.InvalidReason);
        T.Eq(SpeedVerdict.Consistent, r.Verdict, "speed: same counts at a different speed is consistent");
        T.Eq(5, r.SwipesSlow, "speed: five slow swipes found");
        T.Eq(5, r.SwipesFast, "speed: five fast swipes found");
        T.Eq(50.0, r.SpeedSlow, "speed: slow peak is 50");
        T.Eq(200.0, r.SpeedFast, "speed: fast peak is 200");
    }

    static void Flagged_FewerCountsWhenSlow()
    {
        RawCapture slow = FiveSwipes(900, 20, 45);
        RawCapture fast = FiveSwipes(1000, 5, 200);
        SpeedConsistency r = SpeedConsistency.Compute(slow, fast);
        T.Eq(SpeedVerdict.FewerCountsWhenSlow, r.Verdict, "speed: slow swipes reporting fewer counts flags a downshift");
        T.Ok(r.DiffPercent > 0, "speed: diff is positive when fast beats slow: " + r.DiffPercent);
    }

    static void Flagged_FewerCountsWhenFast()
    {
        RawCapture slow = FiveSwipes(1000, 20, 50);
        RawCapture fast = FiveSwipes(900, 5, 180);
        SpeedConsistency r = SpeedConsistency.Compute(slow, fast);
        T.Eq(SpeedVerdict.FewerCountsWhenFast, r.Verdict, "speed: fast swipes reporting fewer counts is the other direction");
        T.Ok(r.DiffPercent < 0, "speed: diff is negative when slow beats fast: " + r.DiffPercent);
    }

    // Uniform swipes (no spread), so the threshold sits at its floor of 3%. 970 vs 1000 is exactly 3.0% off.
    static void Boundary_DiffAtFloorThreshold_IsConsistent()
    {
        RawCapture slow = FiveSwipes(970, 20, 50);
        RawCapture fast = FiveSwipes(1000, 5, 200);
        SpeedConsistency r = SpeedConsistency.Compute(slow, fast);
        T.Ok(Math.Abs(r.DiffPercent - 3.0) < 1e-9, "speed: diff is exactly 3.0%: " + r.DiffPercent);
        T.Ok(Math.Abs(r.ThresholdPercent - 3.0) < 1e-9, "speed: threshold floor is 3.0% with no spread: " + r.ThresholdPercent);
        T.Eq(SpeedVerdict.Consistent, r.Verdict, "speed: a diff exactly at the threshold is not flagged");
    }

    static void Boundary_DiffJustOverFloorThreshold_IsFlagged()
    {
        RawCapture slow = FiveSwipes(969, 20, 50);
        RawCapture fast = FiveSwipes(1000, 5, 200);
        SpeedConsistency r = SpeedConsistency.Compute(slow, fast);
        T.Ok(r.DiffPercent > 3.0, "speed: diff is just over 3.0%: " + r.DiffPercent);
        T.Eq(SpeedVerdict.FewerCountsWhenSlow, r.Verdict, "speed: a diff just over the threshold is flagged");
    }

    static void Inconclusive_TooFewSwipes()
    {
        Builder b = new Builder();
        long t = 0;
        for (int s = 0; s < 4; s++) AddSwipe(b, ref t, Uniform(1000, 20, 50));   // only four swipes
        RawCapture slow = b.Build();
        RawCapture fast = FiveSwipes(1000, 5, 200);
        SpeedConsistency r = SpeedConsistency.Compute(slow, fast);
        T.Ok(r.Valid, "speed: structurally valid even when inconclusive: " + r.InvalidReason);
        T.Eq(SpeedVerdict.Inconclusive, r.Verdict, "speed: fewer than five swipes is inconclusive");
        T.Eq(4, r.SwipesSlow, "speed: four slow swipes found");
        T.Ok(r.Note.IndexOf("swipes", StringComparison.OrdinalIgnoreCase) >= 0, "speed: the note explains why: " + r.Note);
    }

    static void Inconclusive_SpeedsNotFarApart()
    {
        RawCapture slow = FiveSwipes(1000, 20, 50);
        RawCapture fast = FiveSwipes(1000, 10, 100);   // only 2x the slow peak
        SpeedConsistency r = SpeedConsistency.Compute(slow, fast);
        T.Eq(SpeedVerdict.Inconclusive, r.Verdict, "speed: speeds under 3x apart is inconclusive");
        T.Ok(r.Note.IndexOf("faster", StringComparison.OrdinalIgnoreCase) >= 0, "speed: the note explains why: " + r.Note);
    }

    static void Inconclusive_FocusLost()
    {
        Builder slowB = new Builder(); slowB.Focus = true;
        long t = 0;
        for (int s = 0; s < 5; s++) AddSwipe(slowB, ref t, Uniform(1000, 20, 50));
        RawCapture fast = FiveSwipes(1000, 5, 200);
        SpeedConsistency r = SpeedConsistency.Compute(slowB.Build(), fast);
        T.Ok(r.Valid, "speed: structurally valid even when focus was lost: " + r.InvalidReason);
        T.Eq(SpeedVerdict.Inconclusive, r.Verdict, "speed: focus lost in either capture is inconclusive");
        T.Ok(r.Note.IndexOf("focus", StringComparison.OrdinalIgnoreCase) >= 0, "speed: the note names focus: " + r.Note);
    }

    static void Invalid_NoCapture()
    {
        T.Ok(!SpeedConsistency.Compute(null, FiveSwipes(1000, 5, 200)).Valid, "speed: no slow capture is invalid");
        T.Ok(!SpeedConsistency.Compute(FiveSwipes(1000, 5, 200), null).Valid, "speed: no fast capture is invalid");
    }

    static void Invalid_NoDeltas()
    {
        Builder b = new Builder(); b.NoDeltas = true; b.Add(0, 5);
        SpeedConsistency r = SpeedConsistency.Compute(b.Build(), FiveSwipes(1000, 5, 200));
        T.Ok(!r.Valid && r.InvalidReason.IndexOf("recorded", StringComparison.OrdinalIgnoreCase) >= 0, "speed: unrecorded deltas is invalid: " + r.InvalidReason);
    }

    static void Invalid_NoTimer()
    {
        Builder b = new Builder(); b.TicksPerSecond = 0; b.Add(0, 5).Add(1000, 5);
        SpeedConsistency r = SpeedConsistency.Compute(b.Build(), FiveSwipes(1000, 5, 200));
        T.Ok(!r.Valid, "speed: an unknown timer frequency is invalid: " + r.InvalidReason);
    }
}
