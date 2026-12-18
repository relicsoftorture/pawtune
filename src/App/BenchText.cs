using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PawTune.Core;

namespace PawTune.App
{
    // What a finished test says, in plain words, plus the numbers a saved run keeps.
    internal sealed class BenchOutcome
    {
        public string Kind, Title;
        public bool Valid;
        public string Invalid;
        public string Headline;
        public List<string> Lines = new List<string>();
        public List<BenchMetric> Metrics = new List<BenchMetric>();
        public List<string> Notes = new List<string>();
    }

    internal static class BenchText
    {
        public const string Disclaimer = "This shows how input reports reach Windows (arrival times seen by this app). It is not latency: software cannot see click latency or motion latency.";

        static string N(double v) { return BenchStore.Num(v); }

        static BenchOutcome Invalid(string kind, string title, string why)
        {
            BenchOutcome o = new BenchOutcome();
            o.Kind = kind; o.Title = title; o.Valid = false;
            o.Invalid = "Not counted: " + why + ".";
            return o;
        }

        public static BenchOutcome Health(PollingStats s, int nominalHz, string device)
        {
            if (!s.Valid) return Invalid("polling-health", "Polling health check", s.InvalidReason);
            BenchOutcome o = new BenchOutcome();
            o.Kind = "polling-health"; o.Title = "Polling health check at " + nominalHz + " Hz"; o.Valid = true;
            o.Metrics = BenchMetrics.Polling(s);
            double pct = s.Reports > 1 ? s.ReportsPerSecond / nominalHz * 100.0 : 0.0;
            o.Headline = N(s.ReportsPerSecond) + " reports per second against " + nominalHz + " Hz set (" + N(pct) + " %). "
                + N(s.Share1x * 100.0) + " % of intervals landed on their slot, " + s.Stalls + " stall(s) longer than " + N(s.StallThresholdUs) + " us, "
                + s.MissedSlots + " missed slot(s).";
            o.Lines.Add("Slow movement sends fewer reports than the polling rate on many mice, so keep moving the mouse in circles during the check; a low reports-per-second figure from a half-hearted wiggle isn't a fault.");
            if (!string.IsNullOrEmpty(device)) o.Lines.Add("Busiest device seen: " + device);
            o.Lines.Add(Disclaimer);
            o.Notes.Add(Disclaimer);
            return o;
        }

        public static BenchOutcome Noise(NoiseStats s)
        {
            if (!s.Valid) return Invalid("noise", "Stationary noise", s.InvalidReason);
            BenchOutcome o = new BenchOutcome();
            o.Kind = "noise"; o.Title = "Stationary noise"; o.Valid = true;
            o.Metrics = BenchMetrics.Noise(s);
            if (s.MovingReports == 0)
                o.Headline = "Quiet: " + s.Reports + " reports in " + N(s.Seconds) + " s, none carried movement.";
            else
                o.Headline = s.MovingReports + " of " + s.Reports + " reports carried movement in " + N(s.Seconds) + " s while the mouse lay still ("
                    + N(s.MovingPerMinute) + " per minute, " + s.CountsAbs + " counts in total).";
            o.Lines.Add("A mouse left alone should report no movement. A few counts can come from a vibrating desk or a dirty or reflective surface.");
            if (s.Note.Length > 0) o.Lines.Add(s.Note);
            o.Notes.Add("Counts as Windows received them. This is a noise check, not a latency measurement.");
            return o;
        }

        public static BenchOutcome Cpi(CpiCheck c)
        {
            if (!c.Valid) return Invalid("cpi", "CPI check", c.InvalidReason);
            BenchOutcome o = new BenchOutcome();
            o.Kind = "cpi"; o.Title = "CPI check at " + c.NominalDpi + " DPI over " + N(c.DistanceMm) + " mm"; o.Valid = true;
            o.Metrics = BenchMetrics.Cpi(c);
            o.Headline = "Measured " + N(c.MeasuredCpi) + " CPI over " + N(c.DistanceMm) + " mm (" + (c.ErrorPercent >= 0 ? "+" : "") + N(c.ErrorPercent)
                + " % against the configured " + c.NominalDpi + ", axis " + c.Axis + ").";
            o.Lines.Add("Real sensors can be a percent or two off, and a hand-held ruler swipe adds its own error. PawTune reports the number and does not correct anything.");
            o.Notes.Add("Counts along the larger axis divided by the ruler distance.");
            return o;
        }

        public static BenchOutcome Tail(TailStats t)
        {
            if (!t.Valid) return Invalid("tail", "Flick tail", t.InvalidReason);
            BenchOutcome o = new BenchOutcome();
            o.Kind = "tail"; o.Title = "Flick tail"; o.Valid = true;
            o.Metrics = BenchMetrics.Tail(t);
            o.Headline = t.Flicks + " flicks: after the fast part, a median of " + N(t.MedianTailReports) + " reports over " + N(t.MedianTailMs) + " ms still arrived.";
            o.Lines.Add("Compare the same kind of flicks before and after a setting. Your hand slowing down is part of the number, so one run alone proves nothing about sensor smoothing.");
            o.Lines.Add(t.Note);
            o.Notes.Add(t.Note);
            return o;
        }

        public static BenchOutcome Speed(SpeedConsistency s)
        {
            if (!s.Valid) return Invalid("speed", "Speed consistency", s.InvalidReason);
            BenchOutcome o = new BenchOutcome();
            o.Kind = "speed"; o.Title = "Speed consistency";
            if (s.Verdict == SpeedVerdict.Inconclusive)
            {
                o.Valid = false;
                o.Invalid = "Not counted: " + s.Note;
                return o;
            }
            o.Valid = true;
            o.Metrics = BenchMetrics.Speed(s);
            string verdict = s.Verdict == SpeedVerdict.Consistent ? "Consistent"
                : s.Verdict == SpeedVerdict.FewerCountsWhenSlow ? "Fewer counts when slow (downshift-like)"
                : "Fewer counts when fast";
            o.Headline = verdict + ": " + N(s.MedianCountsSlow) + " counts/swipe slow vs " + N(s.MedianCountsFast) + " counts/swipe fast ("
                + (s.DiffPercent >= 0 ? "+" : "") + N(s.DiffPercent) + " %, flagged above " + N(s.ThresholdPercent) + " %).";
            o.Lines.Add(s.Note);
            o.Lines.Add("Swipes: " + s.SwipesSlow + " slow (peak " + N(s.SpeedSlow) + " counts/report), " + s.SwipesFast + " fast (peak " + N(s.SpeedFast) + " counts/report).");
            o.Notes.Add(s.Note);
            return o;
        }

        public static BenchOutcome Click(ClickStats k)
        {
            if (!k.Valid) return Invalid("click", "Click and chatter", k.InvalidReason);
            BenchOutcome o = new BenchOutcome();
            o.Kind = "click"; o.Title = "Click and chatter"; o.Valid = true;
            o.Metrics = BenchMetrics.Click(k);
            o.Headline = k.Presses + " presses (left " + k.LeftPresses + ", right " + k.RightPresses + ", middle " + k.MiddlePresses + "). Shortest press "
                + N(k.MinPressMs) + " ms, median " + N(k.MedianPressMs) + " ms. "
                + (k.ChatterSuspects == 0 ? "No chatter suspects." : k.ChatterSuspects + " chatter suspect(s): a press that began within " + N(k.ChatterGapMs) + " ms of the previous release.");
            o.Lines.Add("Chatter means one physical click was reported as two. Lowering debounce can cause it; run this after every debounce change.");
            o.Lines.Add("This does not measure click latency: nothing in software sees when the switch actually closed.");
            o.Notes.Add("Press lengths and gaps are host arrival times of the button reports.");
            return o;
        }

        public static BenchOutcome Ab(AbReport r)
        {
            BenchOutcome o = new BenchOutcome();
            o.Kind = "polling-ab";
            o.Title = "Polling A/B: " + r.ConditionA + " vs " + r.ConditionB;
            o.Metrics = BenchMetrics.Ab(r);
            o.Valid = o.Metrics.Count > 0;
            if (!o.Valid) { o.Invalid = r.Stopped ?? "no run produced usable data."; return o; }
            int usable = 0;
            foreach (AbRun run in r.Runs) if (!run.Excluded && run.Stats != null && run.Stats.Valid) usable++;
            o.Headline = usable + " usable run(s) of " + r.Runs.Count + (r.Stopped != null ? ". " + r.Stopped : ".");
            foreach (string v in r.Verdicts) o.Lines.Add(v);
            o.Lines.Add(r.RestoreMessage ?? "");
            o.Lines.Add(r.Disclaimer);
            foreach (string v in r.Verdicts) o.Notes.Add(v);
            if (r.Stopped != null) o.Notes.Add(r.Stopped);
            o.Notes.Add(r.Disclaimer);
            return o;
        }

        public static BenchRecord ToRecord(UiContext x, BenchOutcome o, List<KeyValuePair<string, string>> facts)
        {
            BenchRecord rec = new BenchRecord();
            rec.Kind = o.Kind; rec.Title = o.Title;
            rec.Utc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            rec.Role = x.C.Current == null ? "Unknown" : x.C.Current.Role.ToString();
            rec.Firmware = x.C.Firmware;
            rec.Demo = x.Demo;
            rec.Summary = o.Headline;
            rec.Metrics = o.Metrics;
            rec.Notes = o.Notes;
            rec.Settings = BenchStore.SettingsOf(x.C.Latest);
            if (facts != null) rec.Environment = facts;
            return rec;
        }

        // The before/after text for a freshly saved run.
        public static string Delta(List<BenchRecord> all, BenchRecord rec)
        {
            BenchRecord prev = BenchStore.Previous(all, rec);
            if (prev == null) return "First saved run of this test on this connection: nothing to compare yet.";
            StringBuilder sb = new StringBuilder();
            sb.Append("Compared with the previous run (").Append(prev.Utc).Append("):");
            List<SettingChange> ch = BenchStore.SettingChanges(rec, prev);
            if (ch.Count == 0) sb.Append("\nSettings: unchanged since then.");
            else
            {
                sb.Append("\nSettings that changed since then: ");
                List<string> parts = new List<string>();
                foreach (SettingChange c in ch)
                    parts.Add(c.Setting + " " + (c.Before ?? "(not read)") + " -> " + (c.After ?? "(not read)"));
                sb.Append(string.Join("; ", parts.ToArray())).Append('.');
            }
            List<MetricDelta> deltas = BenchStore.Compare(rec, prev);
            if (deltas.Count == 0) sb.Append("\nNo numbers in common with that run.");
            foreach (MetricDelta d in deltas) sb.Append("\n  ").Append(d.Text);
            if (prev.Demo != rec.Demo) sb.Append("\nNote: one of these two runs used demo data.");
            return sb.ToString();
        }
    }
}
