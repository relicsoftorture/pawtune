using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    // Press durations and bounce ("chatter") suspects from Raw Input button flags. Software sees when
    // Windows received the press, not when the switch closed: this cannot measure click latency, only
    // how short a press the switch produced and whether it re-triggered right after a release.
    public sealed class ClickStats
    {
        // RI_MOUSE_*_BUTTON_DOWN / _UP
        const int LeftDown = 0x1, LeftUp = 0x2, RightDown = 0x4, RightUp = 0x8, MiddleDown = 0x10, MiddleUp = 0x20;

        public bool Valid;
        public string InvalidReason = "";
        public int Presses, LeftPresses, RightPresses, MiddlePresses, ChatterSuspects;
        public double MinPressMs, MedianPressMs, ChatterGapMs;

        public static ClickStats Compute(RawCapture c, double chatterGapMs)
        {
            ClickStats r = new ClickStats();
            r.ChatterGapMs = chatterGapMs;
            if (c == null) { r.InvalidReason = "no capture"; return r; }
            if (c.FocusLost) { r.InvalidReason = "the window lost focus during the capture"; return r; }
            if (c.Buttons == null || c.Buttons.Length < c.Count) { r.InvalidReason = "button flags were not recorded"; return r; }
            if (c.TicksPerSecond <= 0) { r.InvalidReason = "the timer frequency is unknown"; return r; }
            int[] downs = new int[] { LeftDown, RightDown, MiddleDown };
            int[] ups = new int[] { LeftUp, RightUp, MiddleUp };
            List<double> durations = new List<double>();
            for (int b = 0; b < 3; b++)
            {
                long downAt = -1, lastUpAt = -1;
                int count = 0;
                for (int i = 0; i < c.Count; i++)
                {
                    int f = c.Buttons[i];
                    if ((f & downs[b]) != 0 && downAt < 0)
                    {
                        downAt = c.Ticks[i];
                        if (lastUpAt >= 0 && Ms(c, downAt - lastUpAt) <= chatterGapMs) r.ChatterSuspects++;
                    }
                    if ((f & ups[b]) != 0 && downAt >= 0)
                    {
                        durations.Add(Ms(c, c.Ticks[i] - downAt));
                        lastUpAt = c.Ticks[i];
                        downAt = -1;
                        count++;
                    }
                }
                if (b == 0) r.LeftPresses = count; else if (b == 1) r.RightPresses = count; else r.MiddlePresses = count;
            }
            r.Presses = durations.Count;
            if (r.Presses == 0) { r.InvalidReason = "no completed clicks were recorded"; return r; }
            double min = durations[0];
            for (int i = 1; i < durations.Count; i++) min = Math.Min(min, durations[i]);
            r.MinPressMs = min;
            r.MedianPressMs = CaptureMath.Median(durations);
            r.Valid = true;
            return r;
        }

        static double Ms(RawCapture c, long ticks)
        {
            return (double)ticks * 1000.0 / c.TicksPerSecond;
        }
    }
}
