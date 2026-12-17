using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

static class AbRunnerTests
{
    public static void Run()
    {
        Schedule_Pairs2_Is_0_0_1_0_1_0();
        Bootstrap_SameSeed_SameResult();
        Bootstrap_IdenticalSamples_CiContainsZero();
        Bootstrap_ClearShift_CiExcludesZero();
        Bootstrap_BadArguments_Throw();
        Run_AppliesConditionsAndRestoresOriginal();
        Run_CancelMidway_StillRestores();
        Run_ApplyFails_StopsAndRestores();
        Run_FocusLostRun_ExcludedAndListed();
        Run_UnreadableOriginals_NothingWritten();
        Run_RestoreFails_ReportedLoudly();
        Run_NoDifference_VerdictSaysUnchanged();
        Differs_ShiftWithinAaNoise_IsNotADifference();
        Report_HasDisclaimerAndDeliveryWording();
        Verdicts_DifferentRates_JudgeEvennessNotTheRate();
        Pauses_DoNotCreateADifference();
        Pauses_RunThatBarelyMoved_IsExcluded();
        Retry_OneLostRun_IsRunAgainAndTheVerdictStands();
        Retry_FailsTwice_StaysExcludedWithoutAThirdTry();
        Retry_IsCapped();
        Retry_NotForAFailedCapture();
    }

    // Synthesizes a capture from the simulated mouse's current polling code, so the benchmark sees
    // what the device was really set to when the capture started.
    sealed class FakeHost : IBenchHost
    {
        public SimulatedInca Sim;
        public int Captures, Settles, CancelAfter = -1;
        public readonly HashSet<int> FocusLostOn = new HashSet<int>();
        public readonly HashSet<int> FailOn = new HashSet<int>();     // capture indexes that return null
        // capture index -> microseconds of stillness inserted in the middle (the person stopped moving)
        public readonly Dictionary<int, long> PauseUsOn = new Dictionary<int, long>();
        public bool LinkDownWhenCancelled;
        public readonly List<string> Messages = new List<string>();
        public bool Cancelled
        {
            get
            {
                bool c = CancelAfter >= 0 && Captures >= CancelAfter;
                if (c && LinkDownWhenCancelled) Sim.LinkDown = true;
                return c;
            }
        }
        public void Progress(string text) { Messages.Add(text); }
        public void Settle(int ms) { Settles++; }
        public RawCapture Capture(int seconds)
        {
            int index = Captures++;
            if (FailOn.Contains(index)) return null;
            int? hz = IncaDecode.PollingHz(Sim.Get(Setting.PollingRate)[1]);
            RawCapture c = new RawCapture();
            c.TicksPerSecond = 1000000;
            int n = hz.Value * seconds;
            long step = 1000000L / hz.Value;
            c.Ticks = new long[n];
            for (int i = 0; i < n; i++) c.Ticks[i] = i * step;
            long gap;
            if (PauseUsOn.TryGetValue(index, out gap)) for (int i = n / 2; i < n; i++) c.Ticks[i] += gap;
            c.Count = n;
            c.WindowSeconds = seconds;
            c.FocusLost = FocusLostOn.Contains(index);
            return c;
        }
    }

    sealed class Rig
    {
        public SimulatedInca Sim;
        public SimTest.SomeGrants Grants = new SimTest.SomeGrants();
        public ApplyPipeline Pipe;
        public CompxClient Client;
        public FakeHost Host = new FakeHost();
        public Rig(DeviceRole role, params Setting[] granted)
        {
            Sim = new SimulatedInca(role);
            foreach (Setting s in granted) Grants.On.Add(s);
            Client = SimTest.Client(Sim, Grants);
            Pipe = new ApplyPipeline(Client, role, new Journal(Path.Combine(SimTest.TempDir(), "journal.jsonl")));
            Host.Sim = Sim;
        }
        public AbReport Go(Condition a, Condition b, int pairs)
        {
            return AbRunner.Run(Pipe, Client, Sim.Role, a, b, pairs, 1, Host);
        }
    }

    static Condition Cond(string name, params SettingValue[] values)
    {
        Condition c = new Condition();
        c.Name = name;
        c.Values.AddRange(values);
        return c;
    }

    static Rig PollingRig()
    {
        return new Rig(DeviceRole.Receiver8K, Setting.PollingRate);
    }

    static Condition Hz(DeviceRole role, int hz)
    {
        return Cond(hz + " Hz", SettingValue.PollingHz(role, hz));
    }

    static void Schedule_Pairs2_Is_0_0_1_0_1_0()
    {
        T.Eq("0,0,1,0,1,0", string.Join(",", Array.ConvertAll(AbSchedule.Build(2), delegate(int i) { return i.ToString(); })), "schedule: A,A then (B,A) x 2");
        T.Eq(2 + 2 * 5, AbSchedule.Build(5).Length, "schedule: length for 5 pairs");
        T.Eq(2, AbSchedule.Build(0).Length, "schedule: zero pairs is still the baseline");
    }

    static double[] Seq(double from, int n)
    {
        double[] v = new double[n];
        for (int i = 0; i < n; i++) v[i] = from + i;
        return v;
    }

    static void Bootstrap_SameSeed_SameResult()
    {
        double d1, lo1, hi1, d2, lo2, hi2;
        Bootstrap.MedianDiffCi(Seq(1, 7), Seq(3, 7), 500, 42, out d1, out lo1, out hi1);
        Bootstrap.MedianDiffCi(Seq(1, 7), Seq(3, 7), 500, 42, out d2, out lo2, out hi2);
        T.Ok(d1 == d2 && lo1 == lo2 && hi1 == hi2, "bootstrap: the same seed gives the same interval");
        T.Eq(2.0, d1, "bootstrap: difference of medians");
        T.Ok(lo1 <= d1 && d1 <= hi1, "bootstrap: the difference sits inside its own interval");
    }

    static void Bootstrap_IdenticalSamples_CiContainsZero()
    {
        double d, lo, hi;
        Bootstrap.MedianDiffCi(Seq(10, 9), Seq(10, 9), 1000, 7, out d, out lo, out hi);
        T.Eq(0.0, d, "bootstrap: identical samples differ by zero");
        T.Ok(lo <= 0.0 && hi >= 0.0, "bootstrap: interval contains zero: " + lo + ".." + hi);
    }

    static void Bootstrap_ClearShift_CiExcludesZero()
    {
        double d, lo, hi;
        Bootstrap.MedianDiffCi(Seq(1, 9), Seq(101, 9), 1000, 7, out d, out lo, out hi);
        T.Eq(100.0, d, "bootstrap: clear shift measured");
        T.Ok(lo > 0.0, "bootstrap: interval excludes zero: " + lo + ".." + hi);
    }

    static void Bootstrap_BadArguments_Throw()
    {
        double d, lo, hi;
        T.Throws<ArgumentException>(delegate { Bootstrap.MedianDiffCi(new double[0], Seq(1, 3), 500, 1, out d, out lo, out hi); }, "bootstrap: empty sample");
        T.Throws<ArgumentOutOfRangeException>(delegate { Bootstrap.MedianDiffCi(Seq(1, 3), Seq(1, 3), 100, 1, out d, out lo, out hi); }, "bootstrap: fewer than 200 resamples");
    }

    static void Run_AppliesConditionsAndRestoresOriginal()
    {
        Rig r = PollingRig();
        AbReport rep = r.Go(Hz(r.Sim.Role, 8000), Hz(r.Sim.Role, 2000), 2);
        T.Eq(6, rep.Runs.Count, "run: A,A,B,A,B,A");
        T.Eq("01 40", Compx.Hex(r.Sim.Get(Setting.PollingRate)), "run: the mouse ends on its original 4000 Hz");
        T.Eq(6, r.Sim.Writes, "run: A, B, A, B, A and the restore; repeated A,A is not rewritten");
        T.Eq(6, r.Host.Captures, "run: six captures");
        T.Eq(6, r.Host.Settles, "run: settled before each capture");
        T.Ok(rep.Stopped == null, "run: not stopped early: " + rep.Stopped);
        T.Ok(rep.Restored, "run: originals restored: " + rep.RestoreMessage);
        double a = rep.Runs[0].Stats.ReportsPerSecond, b = rep.Runs[2].Stats.ReportsPerSecond;
        T.Ok(Math.Abs(a / b - 4.0) < 0.05, "run: A delivered about 4x the reports of B: " + a + " vs " + b);
        T.Eq("8000 Hz", rep.Runs[0].Name, "run: names");
        bool notCompared = false;
        foreach (string v in rep.Verdicts) if (v.StartsWith("Reports per second") && v.Contains("not compared")) notCompared = true;
        T.Ok(notCompared, "run: different rates: reports/s is not compared (it differs by design): " + string.Join(" | ", rep.Verdicts.ToArray()));
    }

    static void Run_CancelMidway_StillRestores()
    {
        Rig r = PollingRig();
        r.Host.CancelAfter = 3;
        AbReport rep = r.Go(Hz(r.Sim.Role, 8000), Hz(r.Sim.Role, 2000), 3);
        T.Eq(3, rep.Runs.Count, "cancel: only the runs before the cancel are kept");
        T.Ok(rep.Stopped != null && rep.Stopped.ToLowerInvariant().Contains("cancel"), "cancel: says so: " + rep.Stopped);
        T.Eq("01 40", Compx.Hex(r.Sim.Get(Setting.PollingRate)), "cancel: still restored to 4000 Hz");
        T.Ok(rep.Restored, "cancel: restore reported");
    }

    static void Run_ApplyFails_StopsAndRestores()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce);
        r.Sim.ClampDebounceTo = 8;
        AbReport rep = r.Go(Cond("2 ms", SettingValue.DebounceMs(2)), Cond("12 ms", SettingValue.DebounceMs(12)), 2);
        T.Ok(rep.Stopped != null, "apply fails: the run stops: " + rep.Stopped);
        AbRun last = rep.Runs[rep.Runs.Count - 1];
        T.Eq(ApplyStatus.RolledBack, last.Applied.Status, "apply fails: the failing apply is listed");
        T.Ok(last.Stats == null, "apply fails: no stats for a run that never happened");
        T.Eq("01 00", Compx.Hex(r.Sim.Get(Setting.Debounce)), "apply fails: debounce back at the original");
        T.Ok(rep.Restored, "apply fails: restored: " + rep.RestoreMessage);
    }

    static void Run_FocusLostRun_ExcludedAndListed()
    {
        Rig r = PollingRig();
        r.Host.FocusLostOn.Add(3);
        AbReport rep = r.Go(Hz(r.Sim.Role, 8000), Hz(r.Sim.Role, 2000), 2);
        T.Eq(7, rep.Runs.Count, "focus: every attempt is listed, the retry too");
        T.Ok(rep.Runs[3].Excluded, "focus: the run that lost focus is excluded");
        T.Ok(rep.Runs[3].ExcludedReason != null && rep.Runs[3].ExcludedReason.Contains("focus"), "focus: reason names focus: " + rep.Runs[3].ExcludedReason);
        T.Ok(!rep.Runs[2].Excluded && !rep.Runs[4].Excluded && !rep.Runs[5].Excluded, "focus: its neighbours and the retry are kept");
        T.Eq(3, rep.Runs[4].Index, "focus: the retry has the same slot");
        T.Eq(2, rep.Runs[4].Attempt, "focus: and is the second attempt");
        T.Ok(rep.Verdicts.Count > 0, "focus: a verdict is still produced from the valid runs");
    }

    static void Run_UnreadableOriginals_NothingWritten()
    {
        Rig r = PollingRig();
        r.Sim.LinkDown = true;
        AbReport rep = r.Go(Hz(r.Sim.Role, 8000), Hz(r.Sim.Role, 2000), 1);
        T.Eq(0, r.Sim.Writes, "unreadable: nothing is written when the originals can't be read");
        T.Eq(0, r.Host.Captures, "unreadable: nothing is captured either");
        T.Ok(rep.Stopped != null && rep.Stopped.Contains("original"), "unreadable: says why: " + rep.Stopped);
    }

    static void Run_RestoreFails_ReportedLoudly()
    {
        Rig r = PollingRig();
        r.Host.CancelAfter = 2;
        r.Host.LinkDownWhenCancelled = true;
        AbReport rep = r.Go(Hz(r.Sim.Role, 8000), Hz(r.Sim.Role, 2000), 2);
        T.Ok(!rep.Restored, "restore fails: not reported as restored");
        T.Ok(rep.RestoreMessage != null && rep.RestoreMessage.Contains("Restore stock"), "restore fails: points at Restore stock: " + rep.RestoreMessage);
    }

    static void Run_NoDifference_VerdictSaysUnchanged()
    {
        Rig r = PollingRig();
        AbReport rep = r.Go(Hz(r.Sim.Role, 4000), Hz(r.Sim.Role, 4000), 2);
        T.Eq(0, r.Sim.Writes, "same: identical conditions write nothing (4000 Hz is already set)");
        T.Eq(3, rep.Verdicts.Count, "same rate: the original three verdicts (reports/s, P99, stalls)");
        foreach (string v in rep.Verdicts)
            T.Ok(v.Contains("no difference") || v.Contains("not enough"), "same: verdict does not claim a difference: " + v);
    }

    static void Report_HasDisclaimerAndDeliveryWording()
    {
        Rig r = PollingRig();
        AbReport rep = r.Go(Hz(r.Sim.Role, 8000), Hz(r.Sim.Role, 2000), 2);
        T.Ok(rep.Disclaimer.Contains("click") && rep.Disclaimer.Contains("motion") && rep.Disclaimer.Contains("not measure"), "disclaimer: " + rep.Disclaimer);
        T.Ok(rep.Disclaimer.Contains("100 ms") && rep.Disclaimer.Contains("pause"), "disclaimer: says pauses are left out: " + rep.Disclaimer);
        T.Eq(4, rep.Verdicts.Count, "verdicts at different rates: reports/s (not compared), P99 vs nominal, on-time share, stalls");
        foreach (string v in rep.Verdicts) T.Ok(v.Contains("delivery to Windows"), "verdict wording: " + v);
    }

    static void Verdicts_DifferentRates_JudgeEvennessNotTheRate()
    {
        Rig r = PollingRig();
        AbReport rep = r.Go(Hz(r.Sim.Role, 8000), Hz(r.Sim.Role, 2000), 2);
        string p99 = null, onTime = null;
        foreach (string v in rep.Verdicts)
        {
            if (v.StartsWith("P99 interval as a multiple of the nominal interval")) p99 = v;
            if (v.StartsWith("On-time intervals")) onTime = v;
            T.Ok(!v.StartsWith("P99 interval (") , "different rates: the absolute-time P99 verdict is gone: " + v);
        }
        T.Ok(p99 != null && p99.Contains("no difference"), "different rates: perfectly regular streams at 8000 and 2000 Hz have the same P99 relative to nominal: " + p99);
        T.Ok(onTime != null && onTime.Contains("no difference"), "different rates: both are always on time: " + onTime);
    }

    // The person pausing for 300 ms in every B run must not look like B delivering slower or stalling.
    static void Pauses_DoNotCreateADifference()
    {
        Rig r = PollingRig();
        r.Host.PauseUsOn[2] = 300000;
        r.Host.PauseUsOn[4] = 300000;
        AbReport rep = r.Go(Hz(r.Sim.Role, 4000), Hz(r.Sim.Role, 4000), 2);
        T.Ok(!rep.Runs[2].Excluded && !rep.Runs[4].Excluded, "pauses: runs with a 300 ms pause are kept (70% moving)");
        T.Ok(rep.Runs[2].Stats.ReportsPerSecond < 3500, "pauses: the raw rate is dragged down: " + rep.Runs[2].Stats.ReportsPerSecond);
        T.Eq(3, rep.Verdicts.Count, "pauses: reports/s, P99, stalls");
        foreach (string v in rep.Verdicts)
            T.Ok(v.Contains("no difference"), "pauses: a pause is not a difference: " + v);
        List<BenchMetric> m = BenchMetrics.Ab(rep);
        double bRate = 0;
        foreach (BenchMetric x in m) if (x.Name == "B reports per second") bRate = x.Value;
        T.Ok(Math.Abs(bRate - 4000) < 1, "pauses: the saved B rate is the rate while moving: " + bRate);
    }

    // Moving for a third of the window is too thin to compare: the run is listed and excluded, with the reason.
    static void Pauses_RunThatBarelyMoved_IsExcluded()
    {
        Rig r = PollingRig();
        r.Host.PauseUsOn[3] = 2000000;
        AbReport rep = r.Go(Hz(r.Sim.Role, 4000), Hz(r.Sim.Role, 4000), 2);
        T.Ok(rep.Runs[3].Excluded, "thin run: excluded");
        T.Ok(rep.Runs[3].ExcludedReason != null && rep.Runs[3].ExcludedReason.Contains("moved"), "thin run: reason: " + rep.Runs[3].ExcludedReason);
        T.Ok(!rep.Runs[2].Excluded && !rep.Runs[4].Excluded, "thin run: its neighbours are kept");
        T.Eq(2, rep.Runs[4].Attempt, "thin run: and the next capture is its retry");
    }

    // Your B condition ended with one usable run because one capture lost focus. It is run once more.
    static void Retry_OneLostRun_IsRunAgainAndTheVerdictStands()
    {
        Rig r = PollingRig();
        r.Host.FocusLostOn.Add(4);                                   // the first B run after the A/A pair
        AbReport rep = r.Go(Hz(r.Sim.Role, 4000), Hz(r.Sim.Role, 4000), 2);
        T.Eq(7, rep.Runs.Count, "retry: one extra attempt");
        T.Ok(rep.Runs[4].Excluded && !rep.Runs[5].Excluded, "retry: the first attempt is excluded, the second kept");
        int b = 0;
        foreach (AbRun x in rep.Runs) if (x.Condition == 1 && !x.Excluded) b++;
        T.Eq(2, b, "retry: B has its two valid runs");
        foreach (string v in rep.Verdicts)
            T.Ok(!v.Contains("not enough valid runs"), "retry: a verdict is produced: " + v);
        T.Eq(1, rep.Runs[0].Attempt, "retry: a first attempt is attempt 1");
        T.Ok(rep.Restored, "retry: restored: " + rep.RestoreMessage);
    }

    static void Retry_FailsTwice_StaysExcludedWithoutAThirdTry()
    {
        Rig r = PollingRig();
        r.Host.FocusLostOn.Add(3);
        r.Host.FocusLostOn.Add(4);
        AbReport rep = r.Go(Hz(r.Sim.Role, 4000), Hz(r.Sim.Role, 4000), 2);
        T.Eq(7, rep.Runs.Count, "retry twice: two attempts for the slot, no third");
        T.Ok(rep.Runs[3].Excluded && rep.Runs[4].Excluded, "retry twice: both excluded and listed");
        T.Ok(!rep.Runs[5].Excluded, "retry twice: the next slot goes on");
        T.Eq(4, rep.Runs[5].Index, "retry twice: the next slot is next");
    }

    // A bad session (window never in front) must not run every slot twice for ever.
    static void Retry_IsCapped()
    {
        Rig r = PollingRig();
        for (int i = 0; i < 40; i++) r.Host.FocusLostOn.Add(i);
        AbReport rep = r.Go(Hz(r.Sim.Role, 4000), Hz(r.Sim.Role, 4000), 2);
        T.Eq(8, rep.Runs.Count, "cap: 6 slots plus at most 2 retries (one per pair)");
        T.Ok(rep.Stopped == null, "cap: the schedule still finishes: " + rep.Stopped);
        foreach (string v in rep.Verdicts) T.Ok(v.Contains("not enough valid runs"), "cap: and says there is nothing to compare: " + v);
    }

    // A capture that failed (not one that lost focus) stops the test; it is not retried.
    static void Retry_NotForAFailedCapture()
    {
        Rig r = PollingRig();
        r.Host.FailOn.Add(3);
        AbReport rep = r.Go(Hz(r.Sim.Role, 4000), Hz(r.Sim.Role, 4000), 2);
        T.Eq(4, rep.Runs.Count, "failed capture: no retry, the test stops");
        T.Ok(rep.Stopped != null && rep.Stopped.Contains("capture failed"), "failed capture: " + rep.Stopped);
        T.Ok(rep.Restored, "failed capture: restored");
    }

    static void Differs_ShiftWithinAaNoise_IsNotADifference()
    {
        double d, lo, hi;
        double[] a = new double[] { 10, 10, 10, 10 }, b = new double[] { 11, 11, 11, 11 };
        T.Ok(!AbRunner.Differs(a, b, 5.0, out d, out lo, out hi), "noise gate: a shift of 1 with A/A noise 5 is not a difference");
        T.Ok(lo > 0.0, "noise gate: the interval alone would have excluded zero");
        T.Ok(AbRunner.Differs(a, b, 0.5, out d, out lo, out hi), "noise gate: the same shift with A/A noise 0.5 is a difference");
        T.Ok(!AbRunner.Differs(a, a, 0.0, out d, out lo, out hi), "noise gate: identical samples never differ");
    }
}
