using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

static class StockRestoreTests
{
    public static void Run()
    {
        Plan_OnlyChangedSettings();
        Plan_SkipsUnreadStockFields();
        Plan_ProfileMismatch_EmptyWithReason();
        Plan_NeverIncludesReadOnlySettings();
        Run_RestoresSimToStock();
        Run_RestoresDpiStageCount();
        TryLoad_BadHex_And_OtherRole_Rejected();
        Run_OneRefusedSetting_DoesNotUndoTheOthers();
        TryLoad_FindsTheFileStockStoreWrote();
        TryLoad_Missing_And_CorruptJson_ReturnError();
        Profile_SaveLoad_RoundTrip();
        Profile_BadNames_Rejected();
        Profile_CorruptFile_ListedNotThrown();
        Profile_Validate_8000HzOnWired_ReportsProblem();
        FromSnapshot_CapturesOnlyWritableCleanFields();
        Profile_Delete();
    }

    static IncaSnapshot Read(SimulatedInca sim)
    {
        return IncaReader.ReadAll(SimTest.Client(sim, null), sim.Role, false);
    }

    static List<Setting> Settings(List<SettingValue> plan)
    {
        List<Setting> l = new List<Setting>();
        foreach (SettingValue v in plan) l.Add(v.Setting);
        return l;
    }

    static void Plan_OnlyChangedSettings()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot stock = Read(sim);
        sim.Set(Setting.Debounce, Compx.FromHex("01 05"));
        sim.Set(Setting.PollingRate, Compx.FromHex("01 02"));
        sim.Set(Setting.AngleSnapping, Compx.FromHex("01 01"));
        List<string> skipped;
        List<SettingValue> plan = StockRestore.Plan(stock, Read(sim), out skipped);
        T.Eq(3, plan.Count, "plan: three changed settings");
        T.Ok(Settings(plan).Contains(Setting.Debounce) && Settings(plan).Contains(Setting.PollingRate) && Settings(plan).Contains(Setting.AngleSnapping), "plan: the right three");
        T.Eq(0, skipped.Count, "plan: nothing skipped");
        List<string> none;
        T.Eq(0, StockRestore.Plan(stock, Read(new SimulatedInca(DeviceRole.Wired)), out none).Count, "plan: nothing to do when nothing changed");
    }

    static void Plan_SkipsUnreadStockFields()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot stock = Read(sim);
        FieldReading f = stock.Get(Setting.Debounce);
        f.RawHex = null; f.Value = null; f.Error = "mouse not answering";
        sim.Set(Setting.Debounce, Compx.FromHex("01 05"));
        List<string> skipped;
        List<SettingValue> plan = StockRestore.Plan(stock, Read(sim), out skipped);
        T.Ok(!Settings(plan).Contains(Setting.Debounce), "plan: unread stock field is not restored");
        T.Ok(skipped.Count == 1 && skipped[0].Contains("Debounce"), "plan: skipped lists Debounce: " + string.Join("|", skipped.ToArray()));
    }

    static void Plan_ProfileMismatch_EmptyWithReason()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot stock = Read(sim);
        sim.Set(Setting.ActiveProfile, Compx.FromHex("02"));
        sim.Set(Setting.Debounce, Compx.FromHex("02 05"));
        List<string> skipped;
        List<SettingValue> plan = StockRestore.Plan(stock, Read(sim), out skipped);
        T.Eq(0, plan.Count, "plan: profile mismatch gives an empty plan");
        T.Ok(skipped.Count >= 1 && skipped[0].Contains("profile"), "plan: reason names the profile: " + string.Join("|", skipped.ToArray()));
    }

    static void Plan_NeverIncludesReadOnlySettings()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot stock = Read(sim);
        sim.Set(Setting.SeparateAxes, Compx.FromHex("01 01"));
        sim.Set(Setting.ActiveStage, Compx.FromHex("01 04"));
        sim.Set(Setting.Battery, Compx.FromHex("00 10"));
        List<string> skipped;
        T.Eq(0, StockRestore.Plan(stock, Read(sim), out skipped).Count, "plan: read-only settings are never restored");
    }

    static void Run_RestoresSimToStock()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot stock = Read(sim);
        sim.Set(Setting.Debounce, Compx.FromHex("01 05"));
        sim.Set(Setting.PollingRate, Compx.FromHex("01 02"));
        sim.Set(Setting.AngleSnapping, Compx.FromHex("01 01"));
        List<string> skipped;
        List<SettingValue> plan = StockRestore.Plan(stock, Read(sim), out skipped);
        CompxClient c = SimTest.Client(sim, new SimTest.AllGrants());
        ApplyPipeline pipe = new ApplyPipeline(c, DeviceRole.Wired, new Journal(Path.Combine(SimTest.TempDir(), "j.jsonl")));
        List<ApplyResult> results = StockRestore.Run(pipe, plan);
        foreach (ApplyResult r in results) T.Eq(ApplyStatus.Applied, r.Status, "run: " + r.Setting + " restored: " + r.Message);
        foreach (FieldReading f in stock.Fields)
            if (IncaWrites.Get(f.Setting) != null) T.Eq(f.RawHex, Compx.Hex(sim.Get(f.Setting)), "run: " + f.Setting + " equals stock");
    }

    static void Run_RestoresDpiStageCount()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot stock = Read(sim);
        sim.Set(Setting.DpiStages, Compx.FromHex("01 02 03 20 03 20 06 40 06 40"));
        List<string> skipped;
        List<SettingValue> plan = StockRestore.Plan(stock, Read(sim), out skipped);
        T.Eq(1, plan.Count, "dpi: one change planned");
        CompxClient c = SimTest.Client(sim, new SimTest.AllGrants());
        ApplyPipeline pipe = new ApplyPipeline(c, DeviceRole.Wired, new Journal(Path.Combine(SimTest.TempDir(), "j.jsonl")));
        List<ApplyResult> results = StockRestore.Run(pipe, plan);
        T.Eq(ApplyStatus.Applied, results[0].Status, "dpi: restored: " + results[0].Message);
        T.Eq(stock.Get(Setting.DpiStages).RawHex, Compx.Hex(sim.Get(Setting.DpiStages)), "dpi: five-stage table back");
    }

    static void TryLoad_FindsTheFileStockStoreWrote()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Receiver8K);
        IncaSnapshot stock = Read(sim);
        string dir = SimTest.TempDir(), msg;
        T.Ok(StockStore.TrySave(stock, dir, out msg), "load: save: " + msg);
        IncaSnapshot back; string err;
        T.Ok(StockRestore.TryLoad(dir, DeviceRole.Receiver8K, "0.0.0.19", out back, out err), "load: found: " + err);
        T.Eq(stock.Fields.Count, back.Fields.Count, "load: same fields");
        T.Ok(!StockRestore.TryLoad(dir, DeviceRole.Wired, "0.0.0.19", out back, out err), "load: other role has no stock");
    }

    static void TryLoad_Missing_And_CorruptJson_ReturnError()
    {
        string dir = SimTest.TempDir();
        IncaSnapshot s; string err;
        T.Ok(!StockRestore.TryLoad(dir, DeviceRole.Wired, "0.0.0.19", out s, out err) && err.Contains("No stock"), "load: missing gives a clear error: " + err);
        File.WriteAllText(Path.Combine(dir, "stock-Wired-0.0.0.19.json"), "{ nope");
        T.Ok(!StockRestore.TryLoad(dir, DeviceRole.Wired, "0.0.0.19", out s, out err) && err.Contains("not valid"), "load: corrupt gives an error: " + err);
        T.Ok(!StockRestore.TryLoad(dir, DeviceRole.Wired, null, out s, out err), "load: unknown firmware gives an error");
        T.Ok(!StockRestore.TryLoad(dir, DeviceRole.Wired, "../x", out s, out err), "load: firmware text can't escape the folder");
        T.Ok(!StockRestore.TryLoad(dir, DeviceRole.Wired, "0.0.0.19\n", out s, out err), "load: trailing newline in the firmware text is rejected");
    }

    static void TryLoad_BadHex_And_OtherRole_Rejected()
    {
        string dir = SimTest.TempDir();
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        string good = Read(sim).ToJson();
        string path = Path.Combine(dir, "stock-Wired-0.0.0.19.json");
        IncaSnapshot s; string err;
        File.WriteAllText(path, good);
        T.Ok(StockRestore.TryLoad(dir, DeviceRole.Wired, "0.0.0.19", out s, out err), "load: the untouched snapshot loads: " + err);
        // a raw value that is not hex used to load and then throw inside the restore preview
        string badHex = System.Text.RegularExpressions.Regex.Replace(good, "\"raw\": ?\"[0-9a-f ]+\"", "\"raw\": \"zz\"");
        T.Ok(badHex != good, "load: the test file really was changed");
        File.WriteAllText(path, badHex);
        T.Ok(!StockRestore.TryLoad(dir, DeviceRole.Wired, "0.0.0.19", out s, out err) && err.Contains("not valid"), "load: bad hex is rejected as not valid: " + err);
        // a snapshot of another connection copied under this connection's name
        File.WriteAllText(path, Read(new SimulatedInca(DeviceRole.Receiver8K)).ToJson());
        T.Ok(!StockRestore.TryLoad(dir, DeviceRole.Wired, "0.0.0.19", out s, out err) && err.Contains("Receiver8K"), "load: a snapshot of another connection is rejected: " + err);
    }

    // The way back must not give up on everything because one setting will not go back.
    static void Run_OneRefusedSetting_DoesNotUndoTheOthers()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot stock = Read(sim);
        sim.Set(Setting.Debounce, Compx.FromHex("01 07"));
        sim.Set(Setting.MotionSync, Compx.FromHex("01 01"));
        sim.IgnoredSettings.Add(Setting.MotionSync);            // the mouse acknowledges this one and keeps its value
        List<string> skipped;
        List<SettingValue> plan = StockRestore.Plan(stock, Read(sim), out skipped);
        T.Ok(Settings(plan).Contains(Setting.Debounce) && Settings(plan).Contains(Setting.MotionSync), "partial restore: both are planned");
        ApplyPipeline pipe = new ApplyPipeline(SimTest.Client(sim, new SimTest.AllGrants()), DeviceRole.Wired, new Journal(Path.Combine(SimTest.TempDir(), "j.jsonl")));
        int before = sim.Writes;
        List<ApplyResult> results = StockRestore.Run(pipe, plan);
        T.Eq(2, results.Count, "partial restore: both settings were tried");
        foreach (ApplyResult r in results)
        {
            if (r.Setting == Setting.Debounce) T.Eq(ApplyStatus.Applied, r.Status, "partial restore: debounce went back: " + r.Message);
            if (r.Setting == Setting.MotionSync) T.Eq(ApplyStatus.NotApplied, r.Status, "partial restore: motion sync is reported as not applied");
        }
        T.Eq("01 00", Compx.Hex(sim.Get(Setting.Debounce)), "partial restore: debounce stays at stock instead of being rewritten");
        T.Eq(2, sim.Writes - before, "partial restore: one write per setting, no undo writes for the one that did go back");
    }

    static SettingProfile Sample()
    {
        SettingProfile p = new SettingProfile();
        p.Name = "Desk pad - 800";
        p.Note = "my pad";
        p.Values.Add(SettingValue.Dpi(new int[] { 800, 1600 }));
        p.Values.Add(SettingValue.Flag(Setting.MotionSync, false));
        p.Values.Add(SettingValue.LiftOffMm(1));
        return p;
    }

    static void Profile_SaveLoad_RoundTrip()
    {
        string dir = SimTest.TempDir(), msg;
        T.Ok(ProfileStore.TrySave(dir, Sample(), out msg), "profile: save: " + msg);
        List<string> problems;
        List<SettingProfile> all = ProfileStore.LoadAll(dir, out problems);
        T.Eq(0, problems.Count, "profile: no problems");
        T.Eq(1, all.Count, "profile: one loaded");
        T.Eq("Desk pad - 800", all[0].Name, "profile: name");
        T.Eq("my pad", all[0].Note, "profile: note");
        T.Eq(3, all[0].Values.Count, "profile: three values");
        T.Eq(Compx.Hex(Sample().Values[0].Data), Compx.Hex(all[0].Values[0].Data), "profile: dpi data");
        T.Ok(ProfileStore.TrySave(dir, Sample(), out msg), "profile: saving again overwrites: " + msg);
        T.Eq(1, ProfileStore.LoadAll(dir, out problems).Count, "profile: still one");
    }

    static void Profile_BadNames_Rejected()
    {
        string dir = SimTest.TempDir(), msg;
        foreach (string bad in new string[] { "../x", "a/b", "a\\b", "con:", "", "   ", new string('a', 41), "x\ny", "name\n", null })
        {
            SettingProfile p = Sample();
            p.Name = bad;
            T.Ok(!ProfileStore.TrySave(dir, p, out msg), "profile: name <" + bad + "> rejected");
        }
        T.Eq(0, Directory.GetFiles(dir).Length, "profile: nothing written for bad names");
    }

    static void Profile_CorruptFile_ListedNotThrown()
    {
        string dir = SimTest.TempDir(), msg;
        ProfileStore.TrySave(dir, Sample(), out msg);
        File.WriteAllText(Path.Combine(dir, "profile-broken.json"), "{ nope");
        File.WriteAllText(Path.Combine(dir, "profile-badvalue.json"), "{\"name\":\"badvalue\",\"values\":[{\"setting\":\"Battery\",\"data\":\"01\"}]}");
        List<string> problems;
        List<SettingProfile> all = ProfileStore.LoadAll(dir, out problems);
        T.Eq(1, all.Count, "profile: only the good one loads");
        T.Eq(2, problems.Count, "profile: both bad files listed: " + string.Join("|", problems.ToArray()));
        List<string> p2;
        T.Eq(0, ProfileStore.LoadAll(Path.Combine(dir, "missing"), out p2).Count, "profile: missing folder reads as empty");
    }

    static void Profile_Validate_8000HzOnWired_ReportsProblem()
    {
        SettingProfile p = new SettingProfile();
        p.Name = "fast";
        p.Values.Add(SettingValue.PollingHz(DeviceRole.Receiver8K, 8000));
        p.Values.Add(SettingValue.DebounceMs(2));
        List<string> wired = ProfileStore.Validate(p, DeviceRole.Wired);
        T.Eq(1, wired.Count, "validate: one problem on the cable: " + string.Join("|", wired.ToArray()));
        T.Ok(wired[0].Contains("PollingRate"), "validate: names the setting");
        T.Eq(0, ProfileStore.Validate(p, DeviceRole.Receiver8K).Count, "validate: fine on the 8K receiver");
    }

    static void FromSnapshot_CapturesOnlyWritableCleanFields()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot s = Read(sim);
        s.Get(Setting.Debounce).RawHex = null;
        s.Get(Setting.Debounce).Error = "x";
        SettingProfile p = ProfileStore.FromSnapshot("now", s);
        T.Eq("now", p.Name, "fromsnapshot: name");
        List<Setting> got = Settings(p.Values);
        T.Ok(!got.Contains(Setting.Debounce), "fromsnapshot: unread field left out");
        T.Ok(!got.Contains(Setting.Battery) && !got.Contains(Setting.MouseFirmware) && !got.Contains(Setting.SeparateAxes) && !got.Contains(Setting.ActiveStage), "fromsnapshot: read-only fields left out");
        T.Eq(9, got.Count, "fromsnapshot: the nine other writable settings");
    }

    static void Profile_Delete()
    {
        string dir = SimTest.TempDir(), msg;
        ProfileStore.TrySave(dir, Sample(), out msg);
        T.Ok(!ProfileStore.TryDelete(dir, "../x"), "profile: delete refuses a path");
        T.Ok(ProfileStore.TryDelete(dir, "Desk pad - 800"), "profile: delete works");
        List<string> problems;
        T.Eq(0, ProfileStore.LoadAll(dir, out problems).Count, "profile: gone");
        T.Ok(!ProfileStore.TryDelete(dir, "Desk pad - 800"), "profile: deleting twice reports false");
    }
}
