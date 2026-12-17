using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

static class ApplyPipelineTests
{
    public static void Run()
    {
        Apply_Debounce_Applied();
        Apply_IgnoredWrite_NotApplied();
        Apply_Clamped_RolledBack();
        Apply_StoresWrongValue_RollbackFailed();
        Apply_NoAckButStored_AppliedWithNote();
        Apply_LinkDown_Unreadable_ZeroWrites();
        Apply_UngrantedSetting_Refused_ZeroWrites();
        Apply_SideEffect_Reported();
        Apply_DpiCountChange_RefusedUnlessAllowed();
        Apply_WrongFamilyPolling_Refused_ZeroWrites();
        Apply_PollingOnReceiver_Applied();
        Apply_JournalUnwritable_Refused_ZeroWrites();
        Journal_Unfinished_IntentWithoutResult();
        Journal_CorruptLine_Skipped();
        Journal_EveryLineIsOneJsonObject();
        ApplyBatch_ThirdFails_RollsBackFirstTwo();
        AtomicFile_Replaces_AndLeavesNoTemp();
    }

    sealed class Rig
    {
        public SimulatedInca Sim;
        public SimTest.SomeGrants Grants = new SimTest.SomeGrants();
        public Journal Journal;
        public string Dir;
        public CompxClient Client;
        public ApplyPipeline Pipe;
        public Rig(DeviceRole role, params Setting[] granted)
        {
            Sim = new SimulatedInca(role);
            foreach (Setting s in granted) Grants.On.Add(s);
            Dir = SimTest.TempDir();
            Journal = new Journal(Path.Combine(Dir, "journal.jsonl"));
            Client = SimTest.Client(Sim, Grants);
            Pipe = new ApplyPipeline(Client, role, Journal);
        }
        public int WriteOpcodesOnTheWire()
        {
            int n = 0;
            foreach (string line in Sim.WireLog)
            {
                // "t02 p00 c08 len 02": the command byte is the third token
                string cmd = line.Split(' ')[2].Substring(1);
                if (Convert.ToInt32(cmd, 16) < 0x80) n++;
            }
            return n;
        }
    }

    static void Apply_Debounce_Applied()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce);
        ApplyResult a = r.Pipe.Apply(SettingValue.DebounceMs(5));
        T.Eq(ApplyStatus.Applied, a.Status, "apply: debounce applied: " + a.Message);
        T.Ok(a.Ok, "apply: Ok");
        T.Eq("01 05", Compx.Hex(r.Sim.Get(Setting.Debounce)), "apply: device holds 5");
        T.Eq(1, r.Sim.Writes, "apply: exactly one write");
        T.Eq(1, r.WriteOpcodesOnTheWire(), "apply: exactly one write opcode on the wire");
        T.Eq("01 00", Compx.Hex(a.Before), "apply: before recorded");
        T.Eq("01 05", Compx.Hex(a.After), "apply: after recorded");
        T.Eq(0, a.SideEffects.Count, "apply: no side effects");
        T.Ok(a.Message.Contains("5 ms"), "apply: message says what happened: " + a.Message);
        List<JournalEntry> j = r.Journal.ReadAll();
        T.Eq(2, j.Count, "apply: journal has intent and result");
        T.Eq("intent", j[0].Kind, "apply: first journal line is the intent");
        T.Eq("applied", j[1].Result, "apply: result recorded");
        T.Eq(0, r.Journal.Unfinished().Count, "apply: nothing unfinished");
    }

    static void Apply_IgnoredWrite_NotApplied()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce);
        r.Sim.IgnoreWrites = true;
        ApplyResult a = r.Pipe.Apply(SettingValue.DebounceMs(5));
        T.Eq(ApplyStatus.NotApplied, a.Status, "ignored: not applied: " + a.Message);
        T.Eq(1, r.Sim.Writes, "ignored: no rollback write needed");
        T.Eq("01 00", Compx.Hex(r.Sim.Get(Setting.Debounce)), "ignored: device unchanged");
        T.Ok(a.Message.Contains("kept the old value"), "ignored: message: " + a.Message);
    }

    static void Apply_Clamped_RolledBack()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce);
        r.Sim.ClampDebounceTo = 8;
        ApplyResult a = r.Pipe.Apply(SettingValue.DebounceMs(12));
        T.Eq(ApplyStatus.RolledBack, a.Status, "clamped: rolled back: " + a.Message);
        T.Eq(2, r.Sim.Writes, "clamped: request plus rollback");
        T.Eq("01 00", Compx.Hex(r.Sim.Get(Setting.Debounce)), "clamped: restored to the original");
        T.Ok(a.Message.Contains("8"), "clamped: message names what the mouse held: " + a.Message);
        T.Eq(0, r.Journal.Unfinished().Count, "clamped: journal finished");
    }

    static void Apply_StoresWrongValue_RollbackFailed()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce);
        r.Sim.WrongValueSettings.Add(Setting.Debounce);
        ApplyResult a = r.Pipe.Apply(SettingValue.DebounceMs(5));
        T.Eq(ApplyStatus.RollbackFailed, a.Status, "wrong value: rollback failed: " + a.Message);
        T.Ok(a.Message.Contains("Restore stock"), "wrong value: tells the user what to do: " + a.Message);
        T.Eq(2, r.Sim.Writes, "wrong value: one rollback attempt");
        T.Ok(!a.Ok, "wrong value: not Ok");
    }

    static void Apply_NoAckButStored_AppliedWithNote()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce);
        r.Sim.DropAckButStore = true;
        ApplyResult a = r.Pipe.Apply(SettingValue.DebounceMs(5));
        T.Eq(ApplyStatus.Applied, a.Status, "no ack: applied by read-back: " + a.Message);
        T.Ok(a.Message.Contains("not acknowledged"), "no ack: note present: " + a.Message);
        T.Eq("01 05", Compx.Hex(r.Sim.Get(Setting.Debounce)), "no ack: device holds 5");
    }

    static void Apply_LinkDown_Unreadable_ZeroWrites()
    {
        Rig r = new Rig(DeviceRole.Receiver8K, Setting.Debounce);
        r.Sim.LinkDown = true;
        ApplyResult a = r.Pipe.Apply(SettingValue.DebounceMs(5));
        T.Eq(ApplyStatus.Unreadable, a.Status, "link down: unreadable: " + a.Message);
        T.Eq(0, r.Sim.Writes, "link down: nothing written");
        T.Eq(0, r.Journal.ReadAll().Count, "link down: nothing journaled");
    }

    static void Apply_UngrantedSetting_Refused_ZeroWrites()
    {
        Rig r = new Rig(DeviceRole.Wired);
        ApplyResult a = r.Pipe.Apply(SettingValue.DebounceMs(5));
        T.Eq(ApplyStatus.Refused, a.Status, "ungranted: refused: " + a.Message);
        T.Eq(0, r.Sim.Writes, "ungranted: nothing written");
        T.Eq(0, r.Journal.ReadAll().Count, "ungranted: nothing journaled");
        T.Ok(a.Message.Contains("not unlocked"), "ungranted: reason: " + a.Message);
    }

    static void Apply_SideEffect_Reported()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.MotionSync);
        r.Sim.AddSideEffect(Setting.MotionSync, Setting.RippleControl);
        ApplyResult a = r.Pipe.Apply(SettingValue.Flag(Setting.MotionSync, true));
        T.Eq(ApplyStatus.Applied, a.Status, "side effect: applied: " + a.Message);
        T.Eq(1, a.SideEffects.Count, "side effect: one reported");
        if (a.SideEffects.Count == 1) T.Eq(Setting.RippleControl, a.SideEffects[0], "side effect: ripple changed");
        T.Ok(a.Message.Contains("RippleControl"), "side effect: named in the message: " + a.Message);
    }

    static void Apply_DpiCountChange_RefusedUnlessAllowed()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.DpiStages);
        ApplyResult same = r.Pipe.Apply(SettingValue.Dpi(new int[] { 400, 2000, 1600, 3200, 6500 }));
        T.Eq(ApplyStatus.Applied, same.Status, "dpi: same stage count applies: " + same.Message);
        int writes = r.Sim.Writes;
        ApplyResult fewer = r.Pipe.Apply(SettingValue.Dpi(new int[] { 800, 1600 }));
        T.Eq(ApplyStatus.Refused, fewer.Status, "dpi: stage count change refused: " + fewer.Message);
        T.Ok(fewer.Message.Contains("stage count"), "dpi: reason: " + fewer.Message);
        T.Eq(writes, r.Sim.Writes, "dpi: refusal sent nothing");
        ApplyResult allowed = r.Pipe.Apply(SettingValue.Dpi(new int[] { 800, 1600 }), true);
        T.Eq(ApplyStatus.Applied, allowed.Status, "dpi: allowed when asked (stock restore): " + allowed.Message);
        T.Eq("01 02 03 20 03 20 06 40 06 40", Compx.Hex(r.Sim.Get(Setting.DpiStages)), "dpi: table stored");
    }

    static void Apply_WrongFamilyPolling_Refused_ZeroWrites()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.PollingRate);
        ApplyResult a = r.Pipe.Apply(SettingValue.PollingHz(DeviceRole.Receiver8K, 8000));
        T.Eq(ApplyStatus.Refused, a.Status, "family: 8K code on the cable refused: " + a.Message);
        T.Eq(0, r.Sim.Writes, "family: nothing written");
    }

    static void Apply_PollingOnReceiver_Applied()
    {
        Rig r = new Rig(DeviceRole.Receiver8K, Setting.PollingRate);
        ApplyResult a = r.Pipe.Apply(SettingValue.PollingHz(DeviceRole.Receiver8K, 8000));
        T.Eq(ApplyStatus.Applied, a.Status, "polling: applied on the 8K receiver: " + a.Message);
        T.Eq("01 80", Compx.Hex(r.Sim.Get(Setting.PollingRate)), "polling: device holds 8000 Hz code");
        T.Ok(a.Message.Contains("8000 Hz"), "polling: message: " + a.Message);
    }

    static void Apply_JournalUnwritable_Refused_ZeroWrites()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce);
        string blocker = Path.Combine(r.Dir, "blocker");
        File.WriteAllText(blocker, "x");
        Journal bad = new Journal(Path.Combine(blocker, "journal.jsonl"));
        ApplyPipeline pipe = new ApplyPipeline(r.Client, DeviceRole.Wired, bad);
        ApplyResult a = pipe.Apply(SettingValue.DebounceMs(5));
        T.Eq(ApplyStatus.Refused, a.Status, "journal: unwritable journal refuses: " + a.Message);
        T.Eq(0, r.Sim.Writes, "journal: nothing written without a record");
        T.Ok(a.Message.Contains("journal"), "journal: reason names the journal: " + a.Message);
    }

    static void Journal_Unfinished_IntentWithoutResult()
    {
        string dir = SimTest.TempDir();
        Journal j = new Journal(Path.Combine(dir, "journal.jsonl"));
        string id = j.BeginWrite(DeviceRole.Wired, Setting.Debounce, Compx.FromHex("01 00"), Compx.FromHex("01 05"));
        List<JournalEntry> open = j.Unfinished();
        T.Eq(1, open.Count, "journal: one unfinished intent");
        if (open.Count == 1)
        {
            T.Eq(id, open[0].Id, "journal: same id");
            T.Eq("Debounce", open[0].Setting, "journal: setting recorded");
            T.Eq("01 00", open[0].Before, "journal: before recorded");
            T.Eq("01 05", open[0].Expected, "journal: expected recorded");
        }
        j.EndWrite(id, "applied", Compx.FromHex("01 05"), null);
        T.Eq(0, j.Unfinished().Count, "journal: finished after EndWrite");
    }

    static void Journal_CorruptLine_Skipped()
    {
        string dir = SimTest.TempDir();
        string path = Path.Combine(dir, "journal.jsonl");
        Journal j = new Journal(path);
        string id = j.BeginWrite(DeviceRole.Wired, Setting.Debounce, Compx.FromHex("01 00"), Compx.FromHex("01 05"));
        File.AppendAllText(path, "this is not json\n{\"id\":\n\n");
        j.EndWrite(id, "applied", Compx.FromHex("01 05"), "ok");
        List<JournalEntry> all = j.ReadAll();
        T.Eq(2, all.Count, "journal: corrupt lines skipped, good lines kept");
        T.Eq(0, new Journal(Path.Combine(dir, "missing.jsonl")).ReadAll().Count, "journal: missing file reads as empty");
    }

    static void Journal_EveryLineIsOneJsonObject()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce);
        r.Pipe.Apply(SettingValue.DebounceMs(5));
        string[] lines = File.ReadAllLines(Path.Combine(r.Dir, "journal.jsonl"));
        T.Eq(2, lines.Length, "journal: two lines");
        foreach (string line in lines)
        {
            object v; string err;
            T.Ok(JsonParse.TryParse(line, out v, out err) && v is Dictionary<string, object>, "journal: line is a JSON object: " + line);
        }
    }

    static void ApplyBatch_ThirdFails_RollsBackFirstTwo()
    {
        Rig r = new Rig(DeviceRole.Wired, Setting.Debounce, Setting.SleepTimeout, Setting.HyperMode);
        r.Sim.IgnoredSettings.Add(Setting.HyperMode);
        List<ApplyResult> rs = r.Pipe.ApplyBatch(new SettingValue[]
        {
            SettingValue.DebounceMs(3), SettingValue.SleepSeconds(120), SettingValue.Flag(Setting.HyperMode, true)
        });
        T.Eq(3, rs.Count, "batch: three results");
        T.Eq(ApplyStatus.BatchRolledBack, rs[0].Status, "batch: first rolled back: " + rs[0].Message);
        T.Eq(ApplyStatus.BatchRolledBack, rs[1].Status, "batch: second rolled back: " + rs[1].Message);
        T.Eq(ApplyStatus.NotApplied, rs[2].Status, "batch: third not applied: " + rs[2].Message);
        T.Eq("01 00", Compx.Hex(r.Sim.Get(Setting.Debounce)), "batch: debounce restored");
        T.Eq("01 00 3c", Compx.Hex(r.Sim.Get(Setting.SleepTimeout)), "batch: sleep restored");
    }

    static void AtomicFile_Replaces_AndLeavesNoTemp()
    {
        string dir = SimTest.TempDir();
        string path = Path.Combine(dir, "sub", "x.json");
        AtomicFile.WriteAll(path, "one");
        AtomicFile.WriteAll(path, "two");
        T.Eq("two", File.ReadAllText(path), "atomic: second write replaced the first");
        T.Eq(1, Directory.GetFiles(Path.Combine(dir, "sub")).Length, "atomic: no temp file left behind");
    }
}
