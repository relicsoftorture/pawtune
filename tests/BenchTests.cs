using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

// Benchmark records, metric extraction, synthetic captures and the controller's A/B entry point.
static class BenchTests
{
    public static void Run()
    {
        Store_RoundTrip();
        Store_CorruptAndForeignFilesSkipped();
        Store_NewestFirst();
        Store_SameSecondSavesDoNotCollide();
        Store_UnwritableDir_ReturnsFalse();
        Previous_SameKeyOnly();
        Compare_DeltasForSharedMetrics();
        SettingChanges_ChangedAddedRemoved();
        SettingsOf_ListsWritableSettings();
        Metrics_Invalid_ProducesNothing();
        Metrics_Valid_Named();
        Metrics_Ab_MedianPerCondition();
        Metrics_Polling_NamedAndInvalidEmpty();
        Synthetic_Polling_HitsNominal();
        Synthetic_AllAnalyzersAcceptTheirData();
        RunAb_Unlocked_RunsAndRestores();
        RunAb_Locked_ZeroWritesNoCaptures();
        RunAb_NotConnected_Stopped();
        RunAb_Quiet_ZeroTraffic();
        RunAb_BadArguments_Refused();
    }

    static BenchRecord Rec(string kind, string title, string utc, string role, double v)
    {
        BenchRecord r = new BenchRecord();
        r.Kind = kind; r.Title = title; r.Utc = utc; r.Role = role; r.Firmware = "0.0.0.19";
        r.Summary = "summary " + utc;
        r.Metrics.Add(new BenchMetric("stalls", v, "per run"));
        r.Metrics.Add(new BenchMetric("max gap", v * 10, "us"));
        r.Settings.Add(new KeyValuePair<string, string>("PollingRate", "1000 Hz"));
        r.Environment.Add(new KeyValuePair<string, string>("windows.build", "26100.1"));
        r.Notes.Add("a note");
        return r;
    }

    static string Dir() { return Path.Combine(SimTest.TempDir(), "bench"); }

    static void Store_RoundTrip()
    {
        string dir = Dir();
        BenchRecord r = Rec("noise", "Stationary noise", "2026-12-17T10:00:00Z", "Receiver8K", 3.5);
        r.Demo = true;
        string msg;
        T.Ok(BenchStore.TrySave(dir, r, out msg), "store: saved: " + msg);
        T.Ok(r.Id != null && r.Id.Length > 0, "store: id assigned");
        List<string> problems;
        List<BenchRecord> all = BenchStore.LoadAll(dir, out problems);
        T.Eq(1, all.Count, "store: one record");
        T.Eq(0, problems.Count, "store: no problems");
        BenchRecord b = all[0];
        T.Eq(r.Id, b.Id, "store: id");
        T.Eq("noise", b.Kind, "store: kind");
        T.Eq("Stationary noise", b.Title, "store: title");
        T.Eq("2026-12-17T10:00:00Z", b.Utc, "store: utc");
        T.Eq("Receiver8K", b.Role, "store: role");
        T.Eq("0.0.0.19", b.Firmware, "store: firmware");
        T.Ok(b.Demo, "store: demo flag");
        T.Eq("summary 2026-12-17T10:00:00Z", b.Summary, "store: summary");
        T.Eq(2, b.Metrics.Count, "store: metrics");
        T.Eq("stalls", b.Metrics[0].Name, "store: metric name");
        T.Eq(3.5, b.Metrics[0].Value, "store: metric value");
        T.Eq("us", b.Metrics[1].Unit, "store: metric unit");
        T.Eq("PollingRate", b.Settings[0].Key, "store: setting key");
        T.Eq("1000 Hz", b.Settings[0].Value, "store: setting value");
        T.Eq("windows.build", b.Environment[0].Key, "store: env key");
        T.Eq("a note", b.Notes[0], "store: note");
    }

    static void Store_CorruptAndForeignFilesSkipped()
    {
        string dir = Dir();
        string msg;
        BenchStore.TrySave(dir, Rec("noise", "t", "2026-12-17T10:00:00Z", "Wired", 1), out msg);
        File.WriteAllText(Path.Combine(dir, "broken.json"), "{ not json");
        File.WriteAllText(Path.Combine(dir, "foreign.json"), "{\"format\":\"something-else\",\"id\":\"x\",\"kind\":\"noise\",\"metrics\":[]}");
        File.WriteAllText(Path.Combine(dir, "notes.txt"), "ignore me");
        List<string> problems;
        List<BenchRecord> all = BenchStore.LoadAll(dir, out problems);
        T.Eq(1, all.Count, "skip: only the real record loads");
        T.Eq(2, problems.Count, "skip: the two bad .json files are listed, the .txt is not");
        T.Eq(0, BenchStore.LoadAll(Path.Combine(dir, "nope"), out problems).Count, "skip: a missing folder is an empty list");
    }

    static void Store_NewestFirst()
    {
        string dir = Dir();
        string msg;
        BenchStore.TrySave(dir, Rec("noise", "t", "2026-12-17T10:00:00Z", "Wired", 1), out msg);
        BenchStore.TrySave(dir, Rec("noise", "t", "2026-12-17T12:00:00Z", "Wired", 2), out msg);
        BenchStore.TrySave(dir, Rec("noise", "t", "2026-12-17T11:00:00Z", "Wired", 3), out msg);
        List<string> problems;
        List<BenchRecord> all = BenchStore.LoadAll(dir, out problems);
        T.Eq("2026-12-17T12:00:00Z", all[0].Utc, "order: newest first");
        T.Eq("2026-12-17T10:00:00Z", all[2].Utc, "order: oldest last");
    }

    static void Store_SameSecondSavesDoNotCollide()
    {
        string dir = Dir();
        string msg;
        BenchRecord a = Rec("noise", "t", "2026-12-17T10:00:00Z", "Wired", 1);
        BenchRecord b = Rec("noise", "t", "2026-12-17T10:00:00Z", "Wired", 2);
        T.Ok(BenchStore.TrySave(dir, a, out msg), "collide: first");
        T.Ok(BenchStore.TrySave(dir, b, out msg), "collide: second");
        T.Ok(a.Id != b.Id, "collide: distinct ids");
        List<string> problems;
        T.Eq(2, BenchStore.LoadAll(dir, out problems).Count, "collide: both kept");
    }

    static void Store_UnwritableDir_ReturnsFalse()
    {
        string file = Path.Combine(SimTest.TempDir(), "iamafile");
        File.WriteAllText(file, "x");
        string msg;
        bool ok = BenchStore.TrySave(file, Rec("noise", "t", "2026-12-17T10:00:00Z", "Wired", 1), out msg);
        T.Ok(!ok, "unwritable: false, no throw");
        T.Ok(msg != null && msg.Length > 0, "unwritable: says why");
    }

    static void Previous_SameKeyOnly()
    {
        List<BenchRecord> all = new List<BenchRecord>();
        BenchRecord now = Rec("noise", "Stationary noise", "2026-12-17T12:00:00Z", "Wired", 1);
        now.Id = "now";
        BenchRecord older = Rec("noise", "Stationary noise", "2026-12-17T11:00:00Z", "Wired", 2); older.Id = "older";
        BenchRecord oldest = Rec("noise", "Stationary noise", "2026-12-17T09:00:00Z", "Wired", 3); oldest.Id = "oldest";
        BenchRecord otherKind = Rec("tail", "Stationary noise", "2026-12-17T11:30:00Z", "Wired", 4); otherKind.Id = "k";
        BenchRecord otherRole = Rec("noise", "Stationary noise", "2026-12-17T11:40:00Z", "Receiver8K", 5); otherRole.Id = "r";
        BenchRecord otherTitle = Rec("noise", "Different title", "2026-12-17T11:50:00Z", "Wired", 6); otherTitle.Id = "t";
        BenchRecord newer = Rec("noise", "Stationary noise", "2026-12-17T13:00:00Z", "Wired", 7); newer.Id = "newer";
        all.AddRange(new BenchRecord[] { newer, now, otherTitle, otherRole, otherKind, older, oldest });
        BenchRecord p = BenchStore.Previous(all, now);
        T.Ok(p != null && p.Id == "older", "previous: the closest older record of the same kind, connection and title");
        T.Ok(BenchStore.Previous(all, oldest) == null, "previous: none before the first run");
    }

    static void Compare_DeltasForSharedMetrics()
    {
        BenchRecord before = Rec("noise", "t", "2026-12-17T10:00:00Z", "Wired", 4);
        BenchRecord now = Rec("noise", "t", "2026-12-17T11:00:00Z", "Wired", 1);
        now.Metrics.Add(new BenchMetric("only now", 9, ""));
        before.Metrics.Add(new BenchMetric("only before", 9, ""));
        List<MetricDelta> d = BenchStore.Compare(now, before);
        T.Eq(2, d.Count, "compare: only metrics present in both");
        T.Eq("stalls", d[0].Name, "compare: name");
        T.Eq(4.0, d[0].Before, "compare: before");
        T.Eq(1.0, d[0].After, "compare: after");
        T.Eq(-3.0, d[0].Change, "compare: change");
        T.Ok(d[0].Text.Contains("4") && d[0].Text.Contains("1") && d[0].Text.Contains("stalls"), "compare: text names the metric and both values: " + d[0].Text);
    }

    static void SettingChanges_ChangedAddedRemoved()
    {
        BenchRecord before = Rec("noise", "t", "2026-12-17T10:00:00Z", "Wired", 1);
        BenchRecord now = Rec("noise", "t", "2026-12-17T11:00:00Z", "Wired", 1);
        before.Settings.Clear(); now.Settings.Clear();
        before.Settings.Add(new KeyValuePair<string, string>("PollingRate", "1000 Hz"));
        before.Settings.Add(new KeyValuePair<string, string>("Debounce", "4 ms"));
        before.Settings.Add(new KeyValuePair<string, string>("LiftOff", "1 mm"));
        now.Settings.Add(new KeyValuePair<string, string>("PollingRate", "8000 Hz"));
        now.Settings.Add(new KeyValuePair<string, string>("Debounce", "4 ms"));
        now.Settings.Add(new KeyValuePair<string, string>("MotionSync", "on"));
        List<SettingChange> c = BenchStore.SettingChanges(now, before);
        T.Eq(3, c.Count, "changes: changed, removed and added; unchanged is left out");
        Dictionary<string, SettingChange> by = new Dictionary<string, SettingChange>();
        foreach (SettingChange x in c) by[x.Setting] = x;
        T.Eq("1000 Hz", by["PollingRate"].Before, "changes: before");
        T.Eq("8000 Hz", by["PollingRate"].After, "changes: after");
        T.Ok(by["LiftOff"].After == null, "changes: removed has no after");
        T.Ok(by["MotionSync"].Before == null, "changes: added has no before");
    }

    static void SettingsOf_ListsWritableSettings()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot snap = IncaReader.ReadAll(SimTest.Client(sim, null), DeviceRole.Wired, false);
        List<KeyValuePair<string, string>> s = BenchStore.SettingsOf(snap);
        T.Ok(s.Count >= 8, "settings: the writable settings are listed (" + s.Count + ")");
        bool polling = false;
        foreach (KeyValuePair<string, string> kv in s) if (kv.Key == "PollingRate" && kv.Value.Contains("Hz")) polling = true;
        T.Ok(polling, "settings: polling rate reads as Hz");
    }

    static void Metrics_Invalid_ProducesNothing()
    {
        T.Eq(0, BenchMetrics.Noise(new NoiseStats()).Count, "invalid noise");
        T.Eq(0, BenchMetrics.Cpi(new CpiCheck()).Count, "invalid cpi");
        T.Eq(0, BenchMetrics.Tail(new TailStats()).Count, "invalid tail");
        T.Eq(0, BenchMetrics.Click(new ClickStats()).Count, "invalid click");
    }

    static bool Has(List<BenchMetric> m, string name)
    {
        foreach (BenchMetric x in m) if (x.Name == name) return true;
        return false;
    }

    static void Metrics_Valid_Named()
    {
        NoiseStats n = NoiseStats.Compute(SyntheticCapture.Still(10));
        List<BenchMetric> mn = BenchMetrics.Noise(n);
        T.Ok(Has(mn, "moving reports per minute") && Has(mn, "counts while still"), "noise metrics");
        CpiCheck c = CpiCheck.Compute(SyntheticCapture.Swipe(100, 1600, 0.5), 100, 1600);
        List<BenchMetric> mc = BenchMetrics.Cpi(c);
        T.Ok(Has(mc, "measured CPI") && Has(mc, "error"), "cpi metrics");
        TailStats t = TailStats.Compute(SyntheticCapture.Flicks(5, 8));
        List<BenchMetric> mt = BenchMetrics.Tail(t);
        T.Ok(Has(mt, "median tail reports") && Has(mt, "median tail ms") && Has(mt, "flicks"), "tail metrics");
        ClickStats k = ClickStats.Compute(SyntheticCapture.Clicks(10, 60, 120), 5);
        List<BenchMetric> mk = BenchMetrics.Click(k);
        T.Ok(Has(mk, "presses") && Has(mk, "shortest press") && Has(mk, "chatter suspects"), "click metrics");
    }

    static AbRun RunOf(int cond, int hz, double jitter, int seed, bool excluded)
    {
        AbRun r = new AbRun();
        r.Condition = cond; r.Name = cond == 0 ? "A" : "B"; r.NominalHz = hz;
        r.Stats = PollingStats.Compute(SyntheticCapture.Polling(hz, 2, jitter, seed), hz);
        r.Excluded = excluded;
        return r;
    }

    static void Metrics_Ab_MedianPerCondition()
    {
        AbReport rep = new AbReport();
        rep.Runs.Add(RunOf(0, 1000, 0.02, 1, false));
        rep.Runs.Add(RunOf(0, 1000, 0.02, 2, false));
        rep.Runs.Add(RunOf(1, 1000, 0.02, 3, false));
        rep.Runs.Add(RunOf(1, 1000, 0.02, 4, true));   // excluded: must not count
        List<BenchMetric> m = BenchMetrics.Ab(rep);
        T.Ok(Has(m, "A reports per second") && Has(m, "B reports per second"), "ab: both conditions have metrics");
        T.Ok(Has(m, "A p99 interval") && Has(m, "B stalls"), "ab: p99 and stalls");
        T.Ok(Has(m, "A p99 vs nominal") && Has(m, "B p99 vs nominal"), "ab: p99 relative to the nominal interval, comparable across rates");
        AbReport onlyA = new AbReport();
        onlyA.Runs.Add(RunOf(0, 1000, 0.02, 1, false));
        onlyA.Runs.Add(RunOf(1, 1000, 0.02, 2, true));
        List<BenchMetric> m2 = BenchMetrics.Ab(onlyA);
        T.Ok(Has(m2, "A reports per second") && !Has(m2, "B reports per second"), "ab: a condition with no valid run has no metrics");
    }

    static void Metrics_Polling_NamedAndInvalidEmpty()
    {
        PollingStats ok = PollingStats.Compute(SyntheticCapture.Polling(1000, 3, 0.02, 5), 1000);
        List<BenchMetric> m = BenchMetrics.Polling(ok);
        T.Ok(Has(m, "reports per second") && Has(m, "on-time intervals") && Has(m, "p99 vs nominal") && Has(m, "stalls") && Has(m, "missed slots"), "polling metrics");
        PollingStats bad = PollingStats.Compute(SyntheticCapture.Polling(1000, 3, 0.02, 5), 0);
        T.Eq(0, BenchMetrics.Polling(bad).Count, "polling metrics: an invalid result produces nothing");
        T.Eq(0, BenchMetrics.Polling(null).Count, "polling metrics: null produces nothing");
    }

    static void Synthetic_Polling_HitsNominal()
    {
        foreach (int hz in new int[] { 1000, 8000 })
        {
            PollingStats s = PollingStats.Compute(SyntheticCapture.Polling(hz, 3, 0.05, 7), hz);
            T.Ok(s.Valid, "synthetic polling " + hz + ": valid");
            T.Ok(Math.Abs(s.ReportsPerSecond - hz) < hz * 0.03, "synthetic polling " + hz + ": rate " + s.ReportsPerSecond);
        }
    }

    static void Synthetic_AllAnalyzersAcceptTheirData()
    {
        NoiseStats n = NoiseStats.Compute(SyntheticCapture.Still(10));
        T.Ok(n.Valid && n.MovingReports == 0, "synthetic still: valid and quiet");
        CpiCheck c = CpiCheck.Compute(SyntheticCapture.Swipe(100, 1600, 1.0), 100, 1600);
        T.Ok(c.Valid && Math.Abs(c.ErrorPercent - 1.0) < 0.2, "synthetic swipe: error ~1%: " + c.ErrorPercent);
        TailStats t = TailStats.Compute(SyntheticCapture.Flicks(5, 8));
        T.Ok(t.Valid && t.Flicks == 5, "synthetic flicks: 5 found: " + t.InvalidReason + " " + t.Flicks);
        ClickStats k = ClickStats.Compute(SyntheticCapture.Clicks(10, 60, 120), 5);
        T.Ok(k.Valid && k.Presses == 10 && k.ChatterSuspects == 0, "synthetic clicks: 10, no chatter: " + k.InvalidReason);
        ClickStats bounce = ClickStats.Compute(SyntheticCapture.Clicks(10, 60, 3), 5);
        T.Ok(bounce.Valid && bounce.ChatterSuspects > 0, "synthetic clicks with a 3 ms gap are chatter suspects");
    }

    // ---- AppController.RunAb

    sealed class SimHost : IBenchHost
    {
        public SimulatedInca Sim;
        public int Captures;
        public bool Cancelled { get { return false; } }
        public void Progress(string text) { }
        public void Settle(int ms) { }
        public RawCapture Capture(int seconds)
        {
            Captures++;
            int? hz = IncaDecode.PollingHz(Sim.Get(Setting.PollingRate)[1]);
            return SyntheticCapture.Polling(hz.Value, 1, 0.02, Captures);
        }
    }

    sealed class Rig
    {
        public SimulatedProvider P = new SimulatedProvider();
        public AppController C;
        public SimHost Host = new SimHost();
        public Rig(bool unlock)
        {
            C = new AppController(P, new AppPaths(SimTest.TempDir(), SimTest.TempDir()), delegate(int ms) { });
            C.Detect();
            foreach (DeviceEntry e in C.Devices)
                if (e.Role == DeviceRole.Wired) { C.Connect(e); break; }
            Host.Sim = P.Sim(DeviceRole.Wired);
            if (unlock) { C.AcknowledgeWrites(); C.Verify(Setting.AngleSnapping); }
        }
        public static Condition Polling(int hz)
        {
            Condition c = new Condition();
            c.Name = hz + " Hz";
            c.Values.Add(SettingValue.PollingHz(DeviceRole.Wired, hz));
            return c;
        }
    }

    static void RunAb_Unlocked_RunsAndRestores()
    {
        Rig r = new Rig(true);
        byte[] before = r.Host.Sim.Get(Setting.PollingRate);
        AbReport rep = r.C.RunAb(Rig.Polling(500), Rig.Polling(1000), 2, 5, r.Host);
        T.Ok(rep.Stopped == null, "runAb: completed: " + rep.Stopped);
        T.Eq(6, rep.Runs.Count, "runAb: A,A then (B,A) x 2");
        T.Eq(6, r.Host.Captures, "runAb: one capture per run");
        T.Ok(rep.Restored, "runAb: settings restored: " + rep.RestoreMessage);
        T.Eq(Compx.Hex(before), Compx.Hex(r.Host.Sim.Get(Setting.PollingRate)), "runAb: the mouse holds its original polling rate again");
        T.Ok(!r.C.Busy, "runAb: not busy afterwards");
    }

    static void RunAb_Locked_ZeroWritesNoCaptures()
    {
        Rig r = new Rig(false);
        int writes = r.Host.Sim.Writes;
        AbReport rep = r.C.RunAb(Rig.Polling(500), Rig.Polling(1000), 2, 5, r.Host);
        T.Ok(rep.Stopped != null && rep.Stopped.ToLowerInvariant().Contains("locked"), "runAb locked: says locked: " + rep.Stopped);
        T.Eq(0, rep.Runs.Count, "runAb locked: no runs");
        T.Eq(0, r.Host.Captures, "runAb locked: no captures");
        T.Eq(writes, r.Host.Sim.Writes, "runAb locked: zero writes");
    }

    static void RunAb_NotConnected_Stopped()
    {
        SimulatedProvider p = new SimulatedProvider();
        AppController c = new AppController(p, new AppPaths(SimTest.TempDir(), SimTest.TempDir()), delegate(int ms) { });
        c.Detect();
        SimHost h = new SimHost();
        AbReport rep = c.RunAb(Rig.Polling(500), Rig.Polling(1000), 2, 5, h);
        T.Ok(rep.Stopped != null && rep.Stopped.Contains("Not connected"), "runAb: not connected: " + rep.Stopped);
        T.Eq(0, h.Captures, "runAb: nothing captured");
    }

    static void RunAb_Quiet_ZeroTraffic()
    {
        Rig r = new Rig(true);
        int writes = r.Host.Sim.Writes, wire = r.Host.Sim.WireLog.Count;
        r.C.StayQuiet = delegate { return true; };
        AbReport rep = r.C.RunAb(Rig.Polling(500), Rig.Polling(1000), 2, 5, r.Host);
        T.Ok(rep.Stopped != null && rep.Stopped.ToLowerInvariant().Contains("quiet"), "runAb quiet: says why: " + rep.Stopped);
        T.Eq(writes, r.Host.Sim.Writes, "runAb quiet: zero writes");
        T.Eq(wire, r.Host.Sim.WireLog.Count, "runAb quiet: zero wire traffic");
        T.Eq(0, r.Host.Captures, "runAb quiet: no captures");
    }

    static void RunAb_BadArguments_Refused()
    {
        Rig r = new Rig(true);
        int writes = r.Host.Sim.Writes;
        foreach (int[] a in new int[][] { new int[] { 0, 5 }, new int[] { 6, 5 }, new int[] { 2, 4 }, new int[] { 2, 31 } })
        {
            AbReport rep = r.C.RunAb(Rig.Polling(500), Rig.Polling(1000), a[0], a[1], r.Host);
            T.Ok(rep.Stopped != null && rep.Runs.Count == 0, "runAb args " + a[0] + "/" + a[1] + ": refused: " + rep.Stopped);
        }
        T.Eq(writes, r.Host.Sim.Writes, "runAb args: zero writes");
        T.Eq(0, r.Host.Captures, "runAb args: zero captures");
    }
}
