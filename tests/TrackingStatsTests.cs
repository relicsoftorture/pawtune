using System;
using System.Collections.Generic;
using PawTune.Core;

// Synthetic captures: 1 tick = 1 microsecond (TicksPerSecond = 1,000,000).
static class TrackingStatsTests
{
    public static void Run()
    {
        Noise_StillMouse_ZeroMoving();
        Noise_30MovingOf1000_Counts();
        Noise_NoDeltas_Invalid();
        Noise_FocusLost_Invalid();
        Cpi_ExactAndError();
        Cpi_UsesLargerAxis();
        Cpi_BadInput_Invalid();
        Tail_Decay_Of8Reports_Counts8();
        Tail_AbruptStop_Counts0();
        Tail_MedianOfThreeFlicks();
        Tail_Jiggle_Ignored();
        Click_ShortPress_MinMs();
        Click_Bounce_FlaggedChatter();
        Click_PerButtonSplit();
        Click_NoButtons_Invalid();
    }

    sealed class Builder
    {
        public readonly List<long> T = new List<long>();
        public readonly List<int> X = new List<int>(), Y = new List<int>();
        public readonly List<ushort> B = new List<ushort>();
        public double Window;
        public bool Focus;
        public bool NoDeltas;
        public Builder Add(long us, int dx, int dy, int buttons)
        {
            T.Add(us); X.Add(dx); Y.Add(dy); B.Add((ushort)buttons);
            return this;
        }
        public RawCapture Build()
        {
            RawCapture c = new RawCapture();
            c.Ticks = T.ToArray();
            c.Count = T.Count;
            c.TicksPerSecond = 1000000;
            c.FocusLost = Focus;
            c.WindowSeconds = Window;
            if (!NoDeltas) { c.Dx = X.ToArray(); c.Dy = Y.ToArray(); c.Buttons = B.ToArray(); }
            return c;
        }
    }

    static void Noise_StillMouse_ZeroMoving()
    {
        Builder b = new Builder(); b.Window = 10;
        NoiseStats n = NoiseStats.Compute(b.Build());
        T.Ok(n.Valid, "noise: a mouse that sent nothing is a valid, quiet result: " + n.InvalidReason);
        T.Eq(0, n.MovingReports, "noise: no moving reports");
        T.Eq(0.0, n.MovingPerMinute, "noise: zero per minute");
    }

    static void Noise_30MovingOf1000_Counts()
    {
        Builder b = new Builder(); b.Window = 10;
        for (int i = 0; i < 1000; i++) b.Add(i * 1000, i % 33 == 0 && i / 33 < 30 ? 1 : 0, i % 33 == 0 && i / 33 < 30 ? -2 : 0, 0);
        NoiseStats n = NoiseStats.Compute(b.Build());
        T.Ok(n.Valid, "noise: valid: " + n.InvalidReason);
        T.Eq(1000, n.Reports, "noise: reports");
        T.Eq(30, n.MovingReports, "noise: 30 moving reports");
        T.Eq(90L, n.CountsAbs, "noise: |dx|+|dy| summed");
        T.Eq(180.0, n.MovingPerMinute, "noise: 30 in 10 s = 180 per minute");
    }

    static void Noise_NoDeltas_Invalid()
    {
        Builder b = new Builder(); b.Window = 10; b.NoDeltas = true; b.Add(0, 0, 0, 0).Add(1000, 0, 0, 0);
        NoiseStats n = NoiseStats.Compute(b.Build());
        T.Ok(!n.Valid && n.InvalidReason.Contains("recorded"), "noise: unrecorded deltas are invalid: " + n.InvalidReason);
    }

    static void Noise_FocusLost_Invalid()
    {
        Builder b = new Builder(); b.Window = 10; b.Focus = true; b.Add(0, 1, 0, 0).Add(1000, 0, 0, 0);
        T.Ok(!NoiseStats.Compute(b.Build()).Valid, "noise: focus lost is invalid");
    }

    static void Cpi_ExactAndError()
    {
        Builder b = new Builder();
        for (int i = 0; i < 100; i++) b.Add(i * 1000, 16, 0, 0);
        CpiCheck c = CpiCheck.Compute(b.Build(), 25.4, 1600);
        T.Ok(c.Valid, "cpi: valid: " + c.InvalidReason);
        T.Eq('X', c.Axis, "cpi: axis X");
        T.Eq(1600.0, c.CountsAlongAxis, "cpi: counts");
        T.Ok(Math.Abs(c.MeasuredCpi - 1600.0) < 1e-9, "cpi: 1600 counts over one inch is 1600 CPI");
        T.Ok(Math.Abs(c.ErrorPercent) < 1e-9, "cpi: no error");
        Builder b2 = new Builder();
        b2.Add(0, 1621, 0, 0);
        CpiCheck e = CpiCheck.Compute(b2.Build(), 25.4, 1600);
        T.Ok(Math.Abs(e.ErrorPercent - 1.3125) < 1e-9, "cpi: 1621 vs 1600 is +1.3125 %: " + e.ErrorPercent);
    }

    static void Cpi_UsesLargerAxis()
    {
        Builder b = new Builder();
        b.Add(0, 100, -1000, 0).Add(1000, 0, -700, 0);
        CpiCheck c = CpiCheck.Compute(b.Build(), 50.8, 800);
        T.Eq('Y', c.Axis, "cpi: the larger axis is used");
        T.Eq(1700.0, c.CountsAlongAxis, "cpi: absolute sum along Y");
        T.Ok(Math.Abs(c.MeasuredCpi - 850.0) < 1e-9, "cpi: 1700 counts over two inches is 850 CPI");
    }

    static void Cpi_BadInput_Invalid()
    {
        Builder b = new Builder(); b.Add(0, 100, 0, 0);
        T.Ok(!CpiCheck.Compute(b.Build(), 0, 800).Valid, "cpi: zero distance invalid");
        T.Ok(!CpiCheck.Compute(b.Build(), 25.4, 0).Valid, "cpi: zero nominal invalid");
        Builder none = new Builder(); none.Add(0, 0, 0, 0);
        T.Ok(!CpiCheck.Compute(none.Build(), 25.4, 800).Valid, "cpi: no movement invalid");
        Builder nd = new Builder(); nd.NoDeltas = true; nd.Add(0, 0, 0, 0);
        T.Ok(!CpiCheck.Compute(nd.Build(), 25.4, 800).Valid, "cpi: unrecorded deltas invalid");
    }

    // 12 fast reports (speed 10) then a decay; reports 125 microseconds apart (8 kHz).
    static void AddFlick(Builder b, long startUs, int[] tail)
    {
        long t = startUs;
        for (int i = 0; i < 12; i++) { b.Add(t, 10, 0, 0); t += 125; }
        foreach (int s in tail) { b.Add(t, s, 0, 0); t += 125; }
    }

    static void Tail_Decay_Of8Reports_Counts8()
    {
        Builder b = new Builder();
        AddFlick(b, 0, new int[] { 4, 3, 3, 2, 2, 1, 1, 1 });
        TailStats t = TailStats.Compute(b.Build());
        T.Ok(t.Valid, "tail: valid: " + t.InvalidReason);
        T.Eq(1, t.Flicks, "tail: one flick");
        T.Eq(8.0, t.MedianTailReports, "tail: eight decaying reports");
        T.Ok(Math.Abs(t.MedianTailMs - 1.0) < 1e-9, "tail: 8 reports at 125 us = 1 ms: " + t.MedianTailMs);
        T.Ok(t.Note.Contains("INFERRED"), "tail: labelled as an inferred metric");
    }

    static void Tail_AbruptStop_Counts0()
    {
        Builder b = new Builder();
        AddFlick(b, 0, new int[0]);
        TailStats t = TailStats.Compute(b.Build());
        T.Ok(t.Valid, "tail: abrupt stop is still a flick: " + t.InvalidReason);
        T.Eq(0.0, t.MedianTailReports, "tail: nothing after the stop");
    }

    static void Tail_MedianOfThreeFlicks()
    {
        Builder b = new Builder();
        AddFlick(b, 0, new int[] { 4, 3, 3, 2, 2, 1, 1, 1 });
        AddFlick(b, 100000, new int[] { 4, 3, 3, 2, 2, 1, 1, 1 });
        AddFlick(b, 200000, new int[] { 4, 3, 2, 2, 1, 1 });
        TailStats t = TailStats.Compute(b.Build());
        T.Eq(3, t.Flicks, "tail: three flicks");
        T.Eq(8.0, t.MedianTailReports, "tail: median of 8, 8, 6");
    }

    static void Tail_Jiggle_Ignored()
    {
        Builder b = new Builder();
        for (int i = 0; i < 20; i++) b.Add(i * 125, 3, 0, 0);
        TailStats t = TailStats.Compute(b.Build());
        T.Ok(!t.Valid && t.Flicks == 0, "tail: a gentle jiggle is not a flick: " + t.InvalidReason);
    }

    static void Click_ShortPress_MinMs()
    {
        Builder b = new Builder();
        b.Add(0, 0, 0, 0x1).Add(30000, 0, 0, 0x2).Add(200000, 0, 0, 0x1).Add(280000, 0, 0, 0x2);
        ClickStats c = ClickStats.Compute(b.Build(), 5);
        T.Ok(c.Valid, "click: valid: " + c.InvalidReason);
        T.Eq(2, c.Presses, "click: two presses");
        T.Eq(30.0, c.MinPressMs, "click: shortest 30 ms");
        T.Eq(55.0, c.MedianPressMs, "click: median of 30 and 80 ms");
        T.Eq(0, c.ChatterSuspects, "click: no chatter");
    }

    static void Click_Bounce_FlaggedChatter()
    {
        Builder b = new Builder();
        b.Add(0, 0, 0, 0x1).Add(40000, 0, 0, 0x2).Add(43000, 0, 0, 0x1).Add(60000, 0, 0, 0x2);
        ClickStats c = ClickStats.Compute(b.Build(), 5);
        T.Eq(2, c.Presses, "click: bounce counts two presses");
        T.Eq(1, c.ChatterSuspects, "click: re-press 3 ms after the release is chatter");
        ClickStats loose = ClickStats.Compute(b.Build(), 2);
        T.Eq(0, loose.ChatterSuspects, "click: a 2 ms threshold does not flag a 3 ms gap");
    }

    static void Click_PerButtonSplit()
    {
        Builder b = new Builder();
        b.Add(0, 0, 0, 0x1).Add(20000, 0, 0, 0x2).Add(30000, 0, 0, 0x4).Add(60000, 0, 0, 0x8).Add(70000, 0, 0, 0x10).Add(90000, 0, 0, 0x20).Add(100000, 0, 0, 0x10);
        ClickStats c = ClickStats.Compute(b.Build(), 5);
        T.Eq(1, c.LeftPresses, "click: left");
        T.Eq(1, c.RightPresses, "click: right");
        T.Eq(1, c.MiddlePresses, "click: middle (the unmatched down is ignored)");
        T.Eq(3, c.Presses, "click: total");
    }

    static void Click_NoButtons_Invalid()
    {
        Builder b = new Builder(); b.NoDeltas = true; b.Add(0, 0, 0, 0);
        ClickStats c = ClickStats.Compute(b.Build(), 5);
        T.Ok(!c.Valid, "click: unrecorded buttons invalid");
        Builder none = new Builder(); none.Add(0, 5, 5, 0).Add(1000, 5, 5, 0);
        T.Ok(!ClickStats.Compute(none.Build(), 5).Valid, "click: no presses invalid");
    }
}
