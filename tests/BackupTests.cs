using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

static class BackupTests
{
    public static void Run()
    {
        Backup_RoundTrip_ProfilesAndStock();
        Backup_NoStock_NullStock();
        Backup_WrongFormat_Rejected();
        Backup_NotJson_Rejected();
        Backup_BadProfiles_SkippedAndListed();
        Backup_HostileName_NeverUsable();
        Profile_Exists_ByName();
        PreviewRestore_ListsChanges_WritesNothing();
        PreviewRestore_NoStock_ReportsError();
        PreviewRestore_WhileQuiet_SendsNothing();
    }

    static SettingProfile Profile(string name, params SettingValue[] values)
    {
        SettingProfile p = new SettingProfile();
        p.Name = name; p.Note = "note for " + name;
        p.Values.AddRange(values);
        return p;
    }

    static IncaSnapshot Snap(SimulatedInca sim)
    {
        CompxClient c = SimTest.Client(sim, null);
        return IncaReader.ReadAll(c, sim.Role, false);
    }

    static void Backup_RoundTrip_ProfilesAndStock()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot cur = Snap(sim);
        List<SettingProfile> ps = new List<SettingProfile>();
        ps.Add(Profile("desk", SettingValue.DebounceMs(3), SettingValue.Flag(Setting.MotionSync, true)));
        ps.Add(Profile("glass pad", SettingValue.PollingHz(DeviceRole.Wired, 500)));
        string json = BackupBundle.Build(cur, cur, ps);
        List<SettingProfile> back; IncaSnapshot stock; List<string> problems;
        T.Ok(BackupBundle.TryParse(json, out back, out stock, out problems), "backup: parses its own output");
        T.Eq(0, problems.Count, "backup: no problems");
        T.Eq(2, back.Count, "backup: both profiles");
        T.Eq("desk", back[0].Name, "backup: name");
        T.Eq("note for desk", back[0].Note, "backup: note");
        T.Eq(2, back[0].Values.Count, "backup: values");
        T.Eq("03", Compx.Hex(back[0].Values[0].Data), "backup: debounce value");
        T.Eq(Setting.MotionSync, back[0].Values[1].Setting, "backup: second setting");
        T.Ok(stock != null && stock.Role == DeviceRole.Wired, "backup: stock snapshot comes back");
        T.Eq(cur.Get(Setting.PollingRate).RawHex, stock.Get(Setting.PollingRate).RawHex, "backup: stock values intact");
    }

    static void Backup_NoStock_NullStock()
    {
        string json = BackupBundle.Build(null, null, new List<SettingProfile>());
        List<SettingProfile> back; IncaSnapshot stock; List<string> problems;
        T.Ok(BackupBundle.TryParse(json, out back, out stock, out problems), "no stock: parses");
        T.Ok(stock == null && back.Count == 0, "no stock: nothing invented");
    }

    static void Backup_WrongFormat_Rejected()
    {
        List<SettingProfile> back; IncaSnapshot stock; List<string> problems;
        T.Ok(!BackupBundle.TryParse("{\"format\":\"something-else\",\"profiles\":[]}", out back, out stock, out problems), "format: wrong tag rejected");
        T.Ok(problems.Count > 0 && problems[0].Contains("format"), "format: says why: " + (problems.Count > 0 ? problems[0] : ""));
        T.Ok(!BackupBundle.TryParse("[]", out back, out stock, out problems), "format: an array is not a bundle");
    }

    static void Backup_NotJson_Rejected()
    {
        List<SettingProfile> back; IncaSnapshot stock; List<string> problems;
        T.Ok(!BackupBundle.TryParse("{{{ nope", out back, out stock, out problems), "not json: rejected");
        T.Ok(back.Count == 0 && problems.Count > 0, "not json: a reason, no profiles");
    }

    static void Backup_BadProfiles_SkippedAndListed()
    {
        string json = "{\"format\":\"" + BackupBundle.Format + "\",\"profiles\":["
            + "{\"name\":\"good\",\"note\":null,\"values\":[{\"setting\":\"Debounce\",\"data\":\"02\"}]},"
            + "{\"name\":\"bad value\",\"note\":null,\"values\":[{\"setting\":\"Battery\",\"data\":\"01\"}]},"
            + "{\"name\":\"no values\"},"
            + "42]}";
        List<SettingProfile> back; IncaSnapshot stock; List<string> problems;
        T.Ok(BackupBundle.TryParse(json, out back, out stock, out problems), "bad profiles: bundle still parses");
        T.Eq(1, back.Count, "bad profiles: only the good one survives");
        T.Eq("good", back[0].Name, "bad profiles: which one");
        T.Eq(3, problems.Count, "bad profiles: each skipped entry is listed: " + string.Join(" | ", problems.ToArray()));
    }

    static void Backup_HostileName_NeverUsable()
    {
        string json = "{\"format\":\"" + BackupBundle.Format + "\",\"profiles\":["
            + "{\"name\":\"../../evil\",\"values\":[{\"setting\":\"Debounce\",\"data\":\"02\"}]},"
            + "{\"name\":\"a\\nb\",\"values\":[{\"setting\":\"Debounce\",\"data\":\"02\"}]},"
            + "{\"name\":\"C:\\\\x\",\"values\":[{\"setting\":\"Debounce\",\"data\":\"02\"}]}]}";
        List<SettingProfile> back; IncaSnapshot stock; List<string> problems;
        BackupBundle.TryParse(json, out back, out stock, out problems);
        T.Eq(0, back.Count, "hostile names: none imported");
        T.Eq(3, problems.Count, "hostile names: all three reported");
    }

    static void Profile_Exists_ByName()
    {
        string dir = SimTest.TempDir();
        string msg;
        T.Ok(!ProfileStore.Exists(dir, "x"), "exists: not yet");
        ProfileStore.TrySave(dir, Profile("x", SettingValue.DebounceMs(1)), out msg);
        T.Ok(ProfileStore.Exists(dir, "x"), "exists: after saving");
        T.Ok(!ProfileStore.Exists(dir, "../x"), "exists: a path is never a name");
    }

    sealed class Rig
    {
        public CountingProvider P = new CountingProvider();
        public AppController C;
        public Rig(string stockDir)
        {
            C = new AppController(P, new AppPaths(stockDir, SimTest.TempDir()), delegate(int ms) { });
            C.Detect();
        }
        public DeviceEntry Wired() { foreach (DeviceEntry e in C.Devices) if (e.Role == DeviceRole.Wired) return e; return null; }
    }

    sealed class CountingProvider : IDeviceProvider
    {
        public readonly SimulatedProvider Inner = new SimulatedProvider();
        public List<DeviceEntry> Detect() { return Inner.Detect(); }
        public IFeatureChannel Open(DeviceEntry e, CommandPolicy policy) { return Inner.Open(e, policy); }
    }

    static void PreviewRestore_ListsChanges_WritesNothing()
    {
        Rig r = new Rig(SimTest.TempDir());
        r.C.Connect(r.Wired());
        r.C.AcknowledgeWrites();
        T.Ok(r.C.Verify(Setting.AngleSnapping).Passed, "preview: unlock");
        T.Eq(ApplyStatus.Applied, r.C.Apply(SettingValue.DebounceMs(4)).Status, "preview: change something");
        int writes = r.P.Inner.Sim(DeviceRole.Wired).Writes;
        RestorePreview p = r.C.PreviewRestore();
        T.Ok(p.Error == null, "preview: no error: " + p.Error);
        T.Eq(1, p.Plan.Count, "preview: one setting would change");
        T.Eq(Setting.Debounce, p.Plan[0].Setting, "preview: which");
        T.Ok(p.StockPath != null && p.StockPath.Contains("stock-Wired-0.0.0.19"), "preview: names the stock file: " + p.StockPath);
        T.Eq(writes, r.P.Inner.Sim(DeviceRole.Wired).Writes, "preview: wrote nothing");
    }

    static void PreviewRestore_NoStock_ReportsError()
    {
        Rig r = new Rig(SimTest.TempDir());
        RestorePreview none = r.C.PreviewRestore();
        T.Ok(none.Error != null && none.Plan.Count == 0, "no stock: not connected is an error: " + none.Error);
        r.P.Inner.Sim(DeviceRole.Wired).LinkDown = true;
        r.C.Connect(r.Wired());
        RestorePreview p = r.C.PreviewRestore();
        T.Ok(p.Error != null && p.Plan.Count == 0, "no stock: nothing to restore from: " + p.Error);
    }

    static void PreviewRestore_WhileQuiet_SendsNothing()
    {
        Rig r = new Rig(SimTest.TempDir());
        r.C.Connect(r.Wired());
        int wire = r.P.Inner.Sim(DeviceRole.Wired).WireLog.Count;
        r.C.StayQuiet = delegate { return true; };
        RestorePreview p = r.C.PreviewRestore();
        T.Ok(p.Error != null && p.Error.ToLowerInvariant().Contains("quiet"), "quiet: refused: " + p.Error);
        T.Eq(wire, r.P.Inner.Sim(DeviceRole.Wired).WireLog.Count, "quiet: zero wire traffic");
    }
}
