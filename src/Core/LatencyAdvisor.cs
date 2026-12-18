// Reads an already-taken snapshot and says, for the stock settings PawTune already knows how to write, which
// ones are reported to cost latency and are worth testing, which already sit at the lower-latency choice, and
// which have no established effect. It sends nothing and reads nothing itself; it only looks at what is already
// in the snapshot. Every Suggest, when not null, is a SettingValue the Tune page's own Apply already knows how
// to send through the verified pipeline -- this file adds no new write path.
//
// Thresholds and claims are cited to docs/research/: TechPowerUp's INCA review (REPORTED) for debounce, Motion
// Sync and Competitive mode; XBAB's PAW3950 smoothing claim (REPORTED) for the DPI downshift line. A setting
// that could not be read is always Info with no suggestion: silence is not a claim either way.
using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    public enum AdviceVerdict { Good, Test, Info }

    public sealed class Advice
    {
        public readonly Setting Setting;
        public readonly string Title;
        public string Now = "not read";
        public AdviceVerdict Verdict = AdviceVerdict.Info;
        public string Why = "Not read yet.";
        public SettingValue Suggest;   // null: nothing concrete to apply
        public bool CanTest;           // a related Benchmark test exists for this row

        public Advice(Setting setting, string title) { Setting = setting; Title = title; }
    }

    public static class LatencyAdvisor
    {
        const int CompetitiveWiredCeilingHz = 2000;
        const int SmoothingDpiCeiling = 5000;

        public static List<Advice> Evaluate(IncaSnapshot snap, DeviceRole role)
        {
            List<Advice> list = new List<Advice>();
            if (snap == null) return list;

            int? hz = PollingHz(snap);
            AddDebounce(list, snap);
            AddPolling(list, snap, role);
            AddMotionSync(list, snap, hz);
            AddCompetitive(list, snap, role, hz);
            AddFlagOff(list, snap, Setting.RippleControl, "Ripple control", true,
                "A sensor smoothing option. Smoothing trades jitter for delay (REPORTED, docs/research/feasibility-report.md item 3); off keeps raw tracking.",
                "Off already keeps raw tracking: smoothing can only add delay.");
            AddFlagOff(list, snap, Setting.AngleSnapping, "Angle snapping", true,
                "Straightens small wobbles into a line. That correction can only add delay to a direction change; off preserves the raw path.",
                "Off already preserves the raw path.");
            AddDpiDownshift(list, snap);
            AddHyper(list, snap);
            AddSleep(list, snap);
            return list;
        }

        static byte[] Payload(IncaSnapshot snap, Setting s)
        {
            FieldReading f = snap.Get(s);
            if (f == null || f.RawHex == null || f.Error != null) return null;
            return Compx.FromHex(f.RawHex);
        }

        static int? PollingHz(IncaSnapshot snap)
        {
            byte[] p = Payload(snap, Setting.PollingRate);
            if (p == null || p.Length < 2) return null;
            return IncaDecode.PollingHz(p[1]);
        }

        static void AddDebounce(List<Advice> list, IncaSnapshot snap)
        {
            Advice a = new Advice(Setting.Debounce, "Click debounce");
            a.CanTest = true;   // the Click and chatter test in Benchmark
            byte[] p = Payload(snap, Setting.Debounce);
            if (p == null) { list.Add(a); return; }
            a.Now = IncaReader.Format(Setting.Debounce, p);
            int ms = IncaDecode.DebounceMs(p);
            if (ms > 0)
            {
                a.Verdict = AdviceVerdict.Test;
                a.Suggest = SettingValue.DebounceMs(0);
                a.Why = "INCA click latency is reported at about 0.4 ms wireless at 0 ms debounce (REPORTED, TechPowerUp); every ms of debounce can only add to that. Check the click/chatter test in Benchmark before keeping 0.";
            }
            else
            {
                a.Verdict = AdviceVerdict.Good;
                a.Why = "Already at the lowest debounce.";
            }
            list.Add(a);
        }

        static void AddPolling(List<Advice> list, IncaSnapshot snap, DeviceRole role)
        {
            Advice a = new Advice(Setting.PollingRate, "Polling rate");
            a.CanTest = true;
            byte[] p = Payload(snap, Setting.PollingRate);
            if (p == null || p.Length < 2) { list.Add(a); return; }
            a.Now = IncaReader.Format(Setting.PollingRate, p);
            int? hz = IncaDecode.PollingHz(p[1]);
            int max = 0;
            foreach (int r in RateTable.HzFor(role)) if (r > max) max = r;
            if (!hz.HasValue || max == 0)
            {
                a.Why = "This connection's rate table or the mouse's current rate could not be read.";
            }
            else if (hz.Value < max)
            {
                a.Verdict = AdviceVerdict.Test;
                byte code;
                if (RateTable.TryCode(role, max, out code)) a.Suggest = SettingValue.PollingHz(role, max);
                a.Why = "This connection supports up to " + max + " Hz. A higher rate only helps delivery evenness if the PC keeps up with it: check the Polling A/B in Benchmark before keeping a change.";
            }
            else
            {
                a.Verdict = AdviceVerdict.Good;
                a.Why = "Already at this connection's highest supported rate (" + max + " Hz).";
            }
            list.Add(a);
        }

        static void AddMotionSync(List<Advice> list, IncaSnapshot snap, int? hz)
        {
            Advice a = new Advice(Setting.MotionSync, "Motion Sync");
            a.CanTest = true;
            byte[] p = Payload(snap, Setting.MotionSync);
            if (p == null) { list.Add(a); return; }
            a.Now = IncaReader.Format(Setting.MotionSync, p);
            bool? on = IncaDecode.Flag(p);
            if (on != true)
            {
                a.Verdict = AdviceVerdict.Good;
                a.Why = "Off already preserves the fastest possible report; Motion Sync can only add delay.";
            }
            else if (hz.HasValue && hz.Value >= 8000)
            {
                a.Verdict = AdviceVerdict.Info;
                a.Why = "On, but reported to cost close to nothing at 8000 Hz (REPORTED: a sister LAMZU review found \"no effect at 8000 Hz\"). Turning it off is unlikely to change anything measurable here.";
            }
            else
            {
                a.Verdict = AdviceVerdict.Test;
                a.Suggest = SettingValue.Flag(Setting.MotionSync, false);
                a.Why = "Reported to cost roughly half a report interval at lower polling rates on a sister LAMZU mouse (REPORTED, TechPowerUp). Test it with the Polling A/B; its effect on latency itself can't be measured here.";
            }
            list.Add(a);
        }

        static void AddCompetitive(List<Advice> list, IncaSnapshot snap, DeviceRole role, int? hz)
        {
            Advice a = new Advice(Setting.CompetitiveMode, "Competitive mode");
            a.CanTest = true;
            byte[] p = Payload(snap, Setting.CompetitiveMode);
            if (p == null) { list.Add(a); return; }
            a.Now = IncaReader.Format(Setting.CompetitiveMode, p);
            bool? on = IncaDecode.Flag(p);
            if (role != DeviceRole.Wired)
            {
                a.Verdict = AdviceVerdict.Info;
                a.Why = "Reported to only take effect wired, below " + CompetitiveWiredCeilingHz + " Hz (REPORTED, TechPowerUp); this connection is wireless, so no effect is expected either way.";
            }
            else if (on != true && hz.HasValue && hz.Value < CompetitiveWiredCeilingHz)
            {
                a.Verdict = AdviceVerdict.Test;
                a.Suggest = SettingValue.Flag(Setting.CompetitiveMode, true);
                a.Why = "Reported to lead by slightly more than 0.5 ms over a reference mouse, wired below " + CompetitiveWiredCeilingHz + " Hz (REPORTED, TechPowerUp). Test it with the Benchmark A/B.";
            }
            else if (on == true && hz.HasValue && hz.Value < CompetitiveWiredCeilingHz)
            {
                a.Verdict = AdviceVerdict.Good;
                a.Why = "Already on, matching the reported wired, low-rate benefit.";
            }
            else
            {
                a.Verdict = AdviceVerdict.Info;
                a.Why = "Reported to have no effect wired at " + CompetitiveWiredCeilingHz + " Hz or more; its state here is not expected to change anything measurable.";
            }
            list.Add(a);
        }

        static void AddFlagOff(List<Advice> list, IncaSnapshot snap, Setting s, string title, bool canTest, string testWhy, string goodWhy)
        {
            Advice a = new Advice(s, title);
            a.CanTest = canTest;
            byte[] p = Payload(snap, s);
            if (p == null) { list.Add(a); return; }
            a.Now = IncaReader.Format(s, p);
            bool? on = IncaDecode.Flag(p);
            if (on == true)
            {
                a.Verdict = AdviceVerdict.Test;
                a.Suggest = SettingValue.Flag(s, false);
                a.Why = testWhy;
            }
            else
            {
                a.Verdict = AdviceVerdict.Good;
                a.Why = goodWhy;
            }
            list.Add(a);
        }

        static void AddDpiDownshift(List<Advice> list, IncaSnapshot snap)
        {
            Advice a = new Advice(Setting.DpiStages, "Low-speed DPI downshift");
            a.CanTest = false;   // navigates to Benchmark's Speed consistency test, not an A/B flag flip
            byte[] p = Payload(snap, Setting.DpiStages);
            if (p == null) { list.Add(a); return; }
            a.Now = IncaReader.Format(Setting.DpiStages, p);
            DpiStage[] stages = IncaDecode.DpiStages(p);
            bool high = false;
            foreach (DpiStage st in stages) if (st.X > SmoothingDpiCeiling) high = true;
            if (high)
            {
                a.Verdict = AdviceVerdict.Test;
                a.Why = "PAW3950 sensors are reported to add frame-based smoothing above " + SmoothingDpiCeiling
                    + " DPI, and extra smoothing for a time after the mouse is set down (REPORTED, XBAB; docs/research/feasibility-report.md item 5). The Speed consistency test in Benchmark checks for this without a ruler. DPI is not changed automatically: it controls sensitivity, not only latency.";
            }
            else
            {
                a.Verdict = AdviceVerdict.Good;
                a.Why = "No DPI stage is above the reported " + SmoothingDpiCeiling + " DPI smoothing line.";
            }
            list.Add(a);
        }

        static void AddHyper(List<Advice> list, IncaSnapshot snap)
        {
            Advice a = new Advice(Setting.HyperMode, "Hyper mode");
            a.CanTest = true;
            byte[] p = Payload(snap, Setting.HyperMode);
            if (p == null) { list.Add(a); return; }
            a.Now = IncaReader.Format(Setting.HyperMode, p);
            a.Verdict = AdviceVerdict.Info;
            a.Why = "LAMZU does not document what this changes. Change it on its own and keep the read-back if you try it.";
            list.Add(a);
        }

        static void AddSleep(List<Advice> list, IncaSnapshot snap)
        {
            Advice a = new Advice(Setting.SleepTimeout, "Sleep timeout");
            a.CanTest = false;   // wake delay cannot be measured here; no related Benchmark test
            byte[] p = Payload(snap, Setting.SleepTimeout);
            if (p == null) { list.Add(a); return; }
            a.Now = IncaReader.Format(Setting.SleepTimeout, p);
            a.Verdict = AdviceVerdict.Info;
            a.Why = "A longer timeout avoids any wake delay (which can't be measured here) at a battery cost. That is a trade-off, not a latency fix.";
            list.Add(a);
        }
    }
}
