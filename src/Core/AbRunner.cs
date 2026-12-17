using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    // One benchmark condition: a named set of setting values (for example "8000 Hz").
    public sealed class Condition
    {
        public string Name;
        public List<SettingValue> Values = new List<SettingValue>();
    }

    public static class AbSchedule
    {
        // Condition indexes (0 = A, 1 = B): A,A as an A/A baseline, then (B,A) x pairs. Alternating
        // B and A in time keeps drift (thermal, battery, other apps) from favouring one condition.
        public static int[] Build(int pairs)
        {
            if (pairs < 0) pairs = 0;
            int[] s = new int[2 + 2 * pairs];
            s[0] = 0; s[1] = 0;
            for (int i = 0; i < pairs; i++) { s[2 + 2 * i] = 1; s[3 + 2 * i] = 0; }
            return s;
        }
    }

    public interface IBenchHost
    {
        RawCapture Capture(int seconds);
        void Settle(int ms);
        bool Cancelled { get; }
        void Progress(string text);
    }

    public sealed class AbRun
    {
        public int Index, Condition;      // Condition: 0 = A, 1 = B
        public int Attempt = 1;           // 2 = the run was repeated because the first attempt could not be used
        public string Name;
        public PollingStats Stats;        // null when the run never happened
        public ApplyResult Applied;       // the apply that failed, or null
        public bool Excluded;
        public string ExcludedReason;
        public int NominalHz;
    }

    public sealed class AbReport
    {
        public readonly List<AbRun> Runs = new List<AbRun>();
        public readonly List<string> Verdicts = new List<string>();
        public string Disclaimer = "This compares how evenly input reports reach Windows (arrival times seen by this app). It does not measure click latency or motion latency: software cannot observe either, and a faster-looking report stream does not prove lower latency. A gap over 100 ms counts as a pause in your movement and is left out of the rate and stall figures; a real USB hiccup that long would be left out too.";
        public string Stopped;          // null when every scheduled run completed
        public bool Restored;           // every touched setting is back at its value from before the run
        public string RestoreMessage;
        public string ConditionA, ConditionB;
    }

    public static class AbRunner
    {
        const int ResamplesPerMetric = 2000;
        const int Seed = 20261217;

        public static AbReport Run(ApplyPipeline pipe, CompxClient client, DeviceRole role, Condition a, Condition b,
            int pairs, int seconds, IBenchHost host)
        {
            AbReport report = new AbReport();
            report.ConditionA = a.Name;
            report.ConditionB = b.Name;
            List<Setting> touched = new List<Setting>();
            foreach (SettingValue v in a.Values) if (!touched.Contains(v.Setting)) touched.Add(v.Setting);
            foreach (SettingValue v in b.Values) if (!touched.Contains(v.Setting)) touched.Add(v.Setting);

            // Originals first: a setting that can't be read is never changed.
            Dictionary<Setting, SettingValue> originals = new Dictionary<Setting, SettingValue>();
            IncaSnapshot start = IncaReader.ReadAll(client, role, false);
            foreach (Setting s in touched)
            {
                SettingValue o = FromSnapshot(start, s);
                if (o == null)
                {
                    report.Stopped = "Could not read the original " + s + " from the mouse, so nothing was changed.";
                    report.Restored = true;
                    report.RestoreMessage = "Nothing was changed.";
                    return report;
                }
                originals[s] = o;
            }

            Dictionary<Setting, byte[]> state = new Dictionary<Setting, byte[]>();
            foreach (KeyValuePair<Setting, SettingValue> kv in originals) state[kv.Key] = kv.Value.Data;
            int[] schedule = AbSchedule.Build(pairs);
            int current = -1;
            try
            {
                int retriesLeft = Math.Max(1, pairs);      // across the whole test, so a bad session can't double its length
                bool stop = false;
                for (int i = 0; i < schedule.Length && !stop; i++)
                {
                    if (host.Cancelled) { report.Stopped = "Cancelled after " + i + " of " + schedule.Length + " runs."; break; }
                    Condition cond = schedule[i] == 0 ? a : b;

                    if (current != schedule[i])
                    {
                        host.Progress("Run " + (i + 1) + " of " + schedule.Length + ": " + cond.Name);
                        AbRun first = NewRun(i, schedule[i], cond, 1);
                        ApplyResult bad = ApplyCondition(pipe, cond, state);
                        if (bad != null)
                        {
                            first.Applied = bad;
                            report.Runs.Add(first);
                            report.Stopped = "Stopped: " + bad.Setting + " was not applied (" + bad.Status + "). " + bad.Message;
                            break;
                        }
                        current = schedule[i];
                    }

                    // A run that lost focus, came back invalid or barely moved is run once more (the condition stays
                    // applied). A failed apply, an unreadable rate or a failed capture stops the test instead.
                    for (int attempt = 1; attempt <= 2; attempt++)
                    {
                        if (attempt == 2 && host.Cancelled) { report.Stopped = "Cancelled after " + i + " of " + schedule.Length + " runs."; stop = true; break; }
                        AbRun run = NewRun(i, schedule[i], cond, attempt);
                        host.Progress("Run " + (i + 1) + " of " + schedule.Length + (attempt == 2 ? " (repeating: the first try could not be used)" : "") + ": " + cond.Name);
                        host.Settle(1000);

                        int hz = ReadNominalHz(client, role);
                        if (hz <= 0)
                        {
                            run.Excluded = true;
                            run.ExcludedReason = "the polling rate could not be read back from the mouse";
                            report.Runs.Add(run);
                            report.Stopped = "Stopped: the polling rate could not be read back before run " + (i + 1) + ".";
                            stop = true;
                            break;
                        }
                        run.NominalHz = hz;
                        RawCapture cap = host.Capture(seconds);
                        if (cap == null)
                        {
                            run.Excluded = true;
                            run.ExcludedReason = "the capture failed";
                            report.Runs.Add(run);
                            report.Stopped = "Stopped: the capture failed on run " + (i + 1) + ".";
                            stop = true;
                            break;
                        }
                        run.Stats = PollingStats.Compute(cap, hz);
                        if (cap.FocusLost) { run.Excluded = true; run.ExcludedReason = "the capture window lost focus"; }
                        else if (!run.Stats.Valid) { run.Excluded = true; run.ExcludedReason = run.Stats.InvalidReason; }
                        else if (!run.Stats.EnoughMotion)
                        {
                            run.Excluded = true;
                            run.ExcludedReason = "the mouse moved for only " + Math.Round(run.Stats.ActiveShare * 100) + "% of the capture window; keep moving it the whole time";
                        }
                        report.Runs.Add(run);
                        if (!run.Excluded || attempt == 2 || retriesLeft <= 0) break;
                        retriesLeft--;
                    }
                }
            }
            finally
            {
                string msg;
                report.Restored = Restore(pipe, client, role, originals, out msg);
                report.RestoreMessage = msg;
            }
            Verdicts(report);
            return report;
        }

        // Applies each value that differs from what the mouse holds; returns the first failed result.
        static ApplyResult ApplyCondition(ApplyPipeline pipe, Condition cond, Dictionary<Setting, byte[]> state)
        {
            foreach (SettingValue v in cond.Values)
            {
                byte[] have;
                if (state.TryGetValue(v.Setting, out have) && Same(have, v.Data)) continue;
                ApplyResult r = pipe.Apply(v);
                if (!r.Ok) return r;
                state[v.Setting] = v.Data;
            }
            return null;
        }

        static bool Restore(ApplyPipeline pipe, CompxClient client, DeviceRole role, Dictionary<Setting, SettingValue> originals, out string message)
        {
            IncaSnapshot now = IncaReader.ReadAll(client, role, false);
            List<string> failures = new List<string>();
            foreach (KeyValuePair<Setting, SettingValue> kv in originals)
            {
                SettingValue cur = FromSnapshot(now, kv.Key);
                if (cur != null && Same(cur.Data, kv.Value.Data)) continue;
                ApplyResult r = pipe.Apply(kv.Value, true);
                if (!r.Ok) failures.Add(kv.Key + ": " + r.Message);
            }
            if (failures.Count == 0) { message = "Your settings are back to what they were before the test."; return true; }
            message = "Could not put every setting back (" + string.Join("; ", failures.ToArray()) + "). Open Safety and use Restore stock.";
            return false;
        }

        static SettingValue FromSnapshot(IncaSnapshot snap, Setting s)
        {
            FieldReading f = snap.Get(s);
            if (f == null || f.RawHex == null || f.Error != null) return null;
            return SettingValue.FromRaw(s, Compx.FromHex(f.RawHex));
        }

        static int ReadNominalHz(CompxClient client, DeviceRole role)
        {
            IncaSnapshot snap = IncaReader.ReadAll(client, role, false);
            SettingValue v = FromSnapshot(snap, Setting.PollingRate);
            if (v == null || v.Data.Length < 1) return 0;
            int? hz = IncaDecode.PollingHz(v.Data[0]);
            return hz.HasValue ? hz.Value : 0;
        }

        static AbRun NewRun(int index, int condition, Condition cond, int attempt)
        {
            AbRun run = new AbRun();
            run.Index = index; run.Condition = condition; run.Name = cond.Name; run.Attempt = attempt;
            return run;
        }

        static bool Same(byte[] x, byte[] y)
        {
            if (x == null || y == null || x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
            return true;
        }

        delegate double Metric(PollingStats s);

        static void Verdicts(AbReport report)
        {
            Metric rps = delegate(PollingStats s) { return s.ActiveReportsPerSecond; };
            Metric p99 = delegate(PollingStats s) { return s.P99Us; };
            Metric stalls = delegate(PollingStats s) { return s.ActiveStalls; };
            int hzA = 0, hzB = 0;
            foreach (AbRun r in report.Runs)
            {
                if (r.NominalHz <= 0) continue;
                if (r.Condition == 0 && hzA == 0) hzA = r.NominalHz;
                if (r.Condition == 1 && hzB == 0) hzB = r.NominalHz;
            }
            if (hzA > 0 && hzB > 0 && hzA != hzB)
            {
                // Comparing polling rates: the rate and the interval lengths differ by design, so those are not
                // judged. Evenness is: the P99 interval as a multiple of the nominal one, and the share of intervals
                // that land on their slot.
                Metric p99x = delegate(PollingStats s) { return s.NominalUs > 0 ? s.P99Us / s.NominalUs : 0.0; };
                Metric onTime = delegate(PollingStats s) { return s.Share1x * 100.0; };
                report.Verdicts.Add("Reports per second (delivery to Windows): not compared. A runs at " + hzA + " Hz and B at " + hzB
                    + " Hz, so the rate and the interval lengths differ by design; judge evenness below.");
                report.Verdicts.Add(Verdict(report, "P99 interval as a multiple of the nominal interval", " x", p99x));
                report.Verdicts.Add(Verdict(report, "On-time intervals", " %", onTime));
                report.Verdicts.Add(Verdict(report, "Stalls", "", stalls));
                return;
            }
            report.Verdicts.Add(Verdict(report, "Reports per second", "", rps));
            report.Verdicts.Add(Verdict(report, "P99 interval", " us", p99));
            report.Verdicts.Add(Verdict(report, "Stalls", "", stalls));
        }

        static string Verdict(AbReport report, string label, string unit, Metric m)
        {
            List<double> aAll = new List<double>(), bAll = new List<double>(), baseline = new List<double>();
            foreach (AbRun r in report.Runs)
            {
                if (r.Excluded || r.Stats == null) continue;
                double v = m(r.Stats);
                if (r.Condition == 0) { aAll.Add(v); if (r.Index < 2) baseline.Add(v); } else bAll.Add(v);
            }
            string head = label + " (delivery to Windows): ";
            if (aAll.Count < 2 || bAll.Count < 2)
                return head + "not enough valid runs to compare (need at least 2 for each condition, have " + aAll.Count + " for A and " + bAll.Count + " for B).";
            double noise = baseline.Count == 2 ? Math.Abs(baseline[0] - baseline[1]) : Spread(aAll);
            double diff, lo, hi;
            bool differs = Differs(aAll.ToArray(), bAll.ToArray(), noise, out diff, out lo, out hi);
            string numbers = "B minus A = " + F(diff) + unit + " (95% interval " + F(lo) + " to " + F(hi) + "; A/A noise " + F(noise) + ")";
            if (differs)
                return head + "differs. " + numbers + ".";
            return head + "no difference beyond run-to-run noise. " + numbers + ".";
        }

        // A difference is only reported when the bootstrap interval excludes zero AND the shift is larger
        // than the difference seen between two identical (A/A) runs.
        public static bool Differs(double[] a, double[] b, double noise, out double diff, out double lo, out double hi)
        {
            Bootstrap.MedianDiffCi(a, b, ResamplesPerMetric, Seed, out diff, out lo, out hi);
            bool excludesZero = lo > 0.0 || hi < 0.0;
            return excludesZero && Math.Abs(diff) > noise;
        }

        static double Spread(List<double> v)
        {
            double min = v[0], max = v[0];
            foreach (double d in v) { min = Math.Min(min, d); max = Math.Max(max, d); }
            return max - min;
        }

        static string F(double v)
        {
            return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
