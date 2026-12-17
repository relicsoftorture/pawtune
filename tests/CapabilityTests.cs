using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

static class CapabilityTests
{
    public static void Run()
    {
        Gate_NotAcknowledged_Locked();
        Gate_NullOrEmptyFirmware_Locked();
        Gate_BootloaderAndUnknownRole_Locked();
        Gate_NoStock_Locked();
        Gate_AngleSnap_AllowedAsLadderEntry();
        Gate_Others_LockedUntilAngleSnapVerified_SameRoleAndFirmware();
        Gate_ReadOnlySettings_Unsupported();
        Badge_Table();
        Store_RoundTrip();
        Store_CorruptFile_EmptyNoThrow();
        Store_UnwritableDir_RecordFalseWithMessage();
        PickTestValue_Cases();
        SelfTest_HealthySim_PassesAndRecords_StateRestored();
        SelfTest_ClampingSim_FailsNotRecorded_StateRestored();
        SelfTest_RestoreStepFails_NotPassedNotRecorded();
        SelfTest_DpiAndPolling_RestoreExactly();
    }

    static VerifiedStore Store() { return new VerifiedStore(Path.Combine(SimTest.TempDir(), "verified.json")); }

    static WriteContext Ctx(DeviceRole role, string fw, bool stock, bool ack)
    {
        WriteContext c = new WriteContext();
        c.Role = role; c.Firmware = fw; c.StockSaved = stock; c.Acknowledged = ack;
        return c;
    }

    static WriteContext Good() { return Ctx(DeviceRole.Wired, "0.0.0.19", true, true); }

    static void Gate_NotAcknowledged_Locked()
    {
        WriteDecision d = WriteGate.Decide(Setting.AngleSnapping, Ctx(DeviceRole.Wired, "0.0.0.19", true, false), Store());
        T.Ok(!d.Allowed && d.Reason.Contains("notice"), "gate: not acknowledged locks writes: " + d.Reason);
    }

    static void Gate_NullOrEmptyFirmware_Locked()
    {
        foreach (string fw in new string[] { null, "" })
        {
            WriteDecision d = WriteGate.Decide(Setting.AngleSnapping, Ctx(DeviceRole.Wired, fw, true, true), Store());
            T.Ok(!d.Allowed && d.Reason.Contains("firmware"), "gate: unknown firmware locks writes: " + d.Reason);
        }
    }

    static void Gate_BootloaderAndUnknownRole_Locked()
    {
        foreach (DeviceRole role in new DeviceRole[] { DeviceRole.MouseBootloader, DeviceRole.ReceiverBootloader, DeviceRole.Unknown })
        {
            WriteDecision d = WriteGate.Decide(Setting.AngleSnapping, Ctx(role, "0.0.0.19", true, true), Store());
            T.Ok(!d.Allowed, "gate: " + role + " locks writes");
        }
    }

    static void Gate_NoStock_Locked()
    {
        WriteDecision d = WriteGate.Decide(Setting.AngleSnapping, Ctx(DeviceRole.Wired, "0.0.0.19", false, true), Store());
        T.Ok(!d.Allowed && d.Reason.Contains("stock"), "gate: no stock snapshot locks writes: " + d.Reason);
    }

    static void Gate_AngleSnap_AllowedAsLadderEntry()
    {
        WriteDecision d = WriteGate.Decide(Setting.AngleSnapping, Good(), Store());
        T.Ok(d.Allowed && d.Reason == null, "gate: angle snapping is the ladder entry: " + d.Reason);
    }

    static void Gate_Others_LockedUntilAngleSnapVerified_SameRoleAndFirmware()
    {
        VerifiedStore st = Store();
        WriteDecision d = WriteGate.Decide(Setting.Debounce, Good(), st);
        T.Ok(!d.Allowed && d.Reason.Contains("angle"), "gate: debounce locked before the ladder step: " + d.Reason);
        string msg;
        T.Ok(st.Record(Setting.AngleSnapping, DeviceRole.Wired, "0.0.0.19", out msg), "gate: record ladder step: " + msg);
        T.Ok(WriteGate.Decide(Setting.Debounce, Good(), st).Allowed, "gate: debounce unlocked after the ladder step");
        T.Ok(!WriteGate.Decide(Setting.Debounce, Ctx(DeviceRole.Wired, "0.0.0.20", true, true), st).Allowed, "gate: another firmware stays locked");
        T.Ok(!WriteGate.Decide(Setting.Debounce, Ctx(DeviceRole.Receiver8K, "0.0.0.19", true, true), st).Allowed, "gate: wired verification does not unlock the receiver");
    }

    static void Gate_ReadOnlySettings_Unsupported()
    {
        VerifiedStore st = Store();
        string msg;
        st.Record(Setting.AngleSnapping, DeviceRole.Wired, "0.0.0.19", out msg);
        Setting[] readOnly = new Setting[] { Setting.SeparateAxes, Setting.ActiveStage, Setting.ActiveProfile, Setting.Battery,
            Setting.MouseFirmware, Setting.ReceiverFirmware, Setting.ExtSensorAngle, Setting.ExtLightning, Setting.ExtDebounceLeft, Setting.ExtWheelGuard };
        foreach (Setting s in readOnly)
        {
            WriteDecision d = WriteGate.Decide(s, Good(), st);
            T.Ok(!d.Allowed, "gate: " + s + " is never writable");
            T.Eq(Badge.Unsupported, Capability.BadgeOf(s, Good(), st), "badge: " + s + " is Unsupported");
        }
    }

    static void Badge_Table()
    {
        VerifiedStore st = Store();
        WriteContext c = Good();
        T.Eq(Badge.Experimental, Capability.BadgeOf(Setting.PollingRate, c, st), "badge: polling Experimental before verification");
        T.Eq(Badge.Experimental, Capability.BadgeOf(Setting.MotionSync, c, st), "badge: motion sync Experimental before verification");
        string msg;
        st.Record(Setting.PollingRate, DeviceRole.Wired, "0.0.0.19", out msg);
        st.Record(Setting.MotionSync, DeviceRole.Wired, "0.0.0.19", out msg);
        T.Eq(Badge.Verified, Capability.BadgeOf(Setting.PollingRate, c, st), "badge: polling Verified (effect measurable)");
        T.Eq(Badge.StoredOnly, Capability.BadgeOf(Setting.MotionSync, c, st), "badge: motion sync StoredOnly (effect not measurable in software)");
        T.Eq(Badge.Experimental, Capability.BadgeOf(Setting.PollingRate, Ctx(DeviceRole.Receiver8K, "0.0.0.19", true, true), st), "badge: verification is per connection");
        T.Ok(Capability.EffectMeasurable(Setting.PollingRate) && Capability.EffectMeasurable(Setting.DpiStages)
            && Capability.EffectMeasurable(Setting.Debounce), "badge: measurable set (polling A/B, CPI check, click test)");
        T.Ok(!Capability.EffectMeasurable(Setting.AngleSnapping), "badge: nothing in PawTune measures angle snapping, so it must not claim to");
        st.Record(Setting.AngleSnapping, DeviceRole.Wired, "0.0.0.19", out msg);
        T.Eq(Badge.StoredOnly, Capability.BadgeOf(Setting.AngleSnapping, c, st), "badge: a verified angle-snapping toggle is Stored only");
        T.Ok(!Capability.EffectMeasurable(Setting.MotionSync) && !Capability.EffectMeasurable(Setting.HyperMode)
            && !Capability.EffectMeasurable(Setting.CompetitiveMode) && !Capability.EffectMeasurable(Setting.SleepTimeout), "badge: not-measurable set");
        foreach (Badge b in new Badge[] { Badge.Verified, Badge.StoredOnly, Badge.Experimental, Badge.Unsupported })
            T.Ok(Capability.Explain(b).Length > 10, "badge: legend text for " + b);
    }

    static void Store_RoundTrip()
    {
        string path = Path.Combine(SimTest.TempDir(), "verified.json");
        VerifiedStore a = new VerifiedStore(path);
        string msg;
        T.Ok(!a.IsVerified(Setting.Debounce, DeviceRole.Wired, "0.0.0.19"), "store: empty at first");
        T.Ok(a.Record(Setting.Debounce, DeviceRole.Wired, "0.0.0.19", out msg), "store: record: " + msg);
        T.Ok(a.Record(Setting.Debounce, DeviceRole.Wired, "0.0.0.19", out msg), "store: recording twice is fine: " + msg);
        VerifiedStore b = new VerifiedStore(path);
        T.Ok(b.IsVerified(Setting.Debounce, DeviceRole.Wired, "0.0.0.19"), "store: a fresh instance sees it");
        T.Ok(!b.IsVerified(Setting.Debounce, DeviceRole.Wired, "0.0.0.18"), "store: other firmware not verified");
        T.Ok(!b.IsVerified(Setting.Debounce, DeviceRole.Receiver8K, "0.0.0.19"), "store: other role not verified");
        T.Ok(!b.IsVerified(Setting.SleepTimeout, DeviceRole.Wired, "0.0.0.19"), "store: other setting not verified");
        object v; string err;
        T.Ok(JsonParse.TryParse(File.ReadAllText(path), out v, out err), "store: file is valid JSON: " + err);
        T.Eq(1, Directory.GetFiles(Path.GetDirectoryName(path)).Length, "store: no temp files left");
    }

    static void Store_CorruptFile_EmptyNoThrow()
    {
        string path = Path.Combine(SimTest.TempDir(), "verified.json");
        File.WriteAllText(path, "{ this is not json");
        VerifiedStore s = new VerifiedStore(path);
        T.Ok(!s.IsVerified(Setting.Debounce, DeviceRole.Wired, "0.0.0.19"), "store: corrupt file reads as nothing verified");
        string msg;
        T.Ok(s.Record(Setting.Debounce, DeviceRole.Wired, "0.0.0.19", out msg), "store: a corrupt file is replaced on the next record: " + msg);
        T.Ok(s.IsVerified(Setting.Debounce, DeviceRole.Wired, "0.0.0.19"), "store: recorded after a corrupt start");
    }

    static void Store_UnwritableDir_RecordFalseWithMessage()
    {
        string dir = SimTest.TempDir();
        string blocker = Path.Combine(dir, "blocker");
        File.WriteAllText(blocker, "x");
        VerifiedStore s = new VerifiedStore(Path.Combine(blocker, "verified.json"));
        string msg;
        bool ok = true;
        try { ok = s.Record(Setting.Debounce, DeviceRole.Wired, "0.0.0.19", out msg); }
        catch (Exception e) { T.Ok(false, "store: threw: " + e.Message); return; }
        T.Ok(!ok && !string.IsNullOrEmpty(msg), "store: unwritable location returns false with a message: " + msg);
    }

    static byte[] P(string hex) { return Compx.FromHex(hex); }

    static string Args(SettingValue v) { return v == null ? "(null)" : Compx.Hex(v.ToArgs(1)); }

    static void PickTestValue_Cases()
    {
        T.Eq("01 01", Args(SelfTest.PickTestValue(Setting.MotionSync, DeviceRole.Wired, P("01 00"))), "pick: flag off -> on");
        T.Eq("01 00", Args(SelfTest.PickTestValue(Setting.AngleSnapping, DeviceRole.Wired, P("01 01"))), "pick: flag on -> off");
        T.Eq("01 01", Args(SelfTest.PickTestValue(Setting.Debounce, DeviceRole.Wired, P("01 00"))), "pick: debounce 0 -> 1");
        T.Eq("01 0e", Args(SelfTest.PickTestValue(Setting.Debounce, DeviceRole.Wired, P("01 0f"))), "pick: debounce 15 -> 14");
        T.Eq("01 00 46", Args(SelfTest.PickTestValue(Setting.SleepTimeout, DeviceRole.Wired, P("01 00 3c"))), "pick: sleep 60 -> 70");
        T.Eq("01 06 fe", Args(SelfTest.PickTestValue(Setting.SleepTimeout, DeviceRole.Wired, P("01 07 08"))), "pick: sleep 1800 -> 1790");
        T.Eq("01 20", Args(SelfTest.PickTestValue(Setting.PollingRate, DeviceRole.Receiver8K, P("01 40"))), "pick: 4000 Hz -> 2000 Hz");
        T.Eq("01 10", Args(SelfTest.PickTestValue(Setting.PollingRate, DeviceRole.Receiver8K, P("01 02"))), "pick: 500 Hz -> 1000 Hz (lowest goes up)");
        T.Eq("01 02", Args(SelfTest.PickTestValue(Setting.PollingRate, DeviceRole.Wired, P("01 01"))), "pick: wired 1000 Hz -> 500 Hz");
        T.Eq("01 02", Args(SelfTest.PickTestValue(Setting.LiftOff, DeviceRole.Wired, P("01 01"))), "pick: lift-off 1 -> 2");
        T.Eq("01 01", Args(SelfTest.PickTestValue(Setting.LiftOff, DeviceRole.Wired, P("01 02"))), "pick: lift-off 2 -> 1");
        T.Eq("01 01", Args(SelfTest.PickTestValue(Setting.LiftOff, DeviceRole.Wired, P("01 87"))), "pick: lift-off 0.7 -> 1");
        T.Eq("01 02 01 c2 01 c2 03 20 03 20", Args(SelfTest.PickTestValue(Setting.DpiStages, DeviceRole.Wired, P("01 02 01 90 01 90 03 20 03 20"))), "pick: first DPI stage +50");
        T.Eq("01 01 74 fe 74 fe", Args(SelfTest.PickTestValue(Setting.DpiStages, DeviceRole.Wired, P("01 01 75 30 75 30"))), "pick: 30000 -> 29950");
        T.Ok(SelfTest.PickTestValue(Setting.Debounce, DeviceRole.Wired, P("01")) == null, "pick: short payload gives null");
        T.Ok(SelfTest.PickTestValue(Setting.SeparateAxes, DeviceRole.Wired, P("01 00")) == null, "pick: unwritable gives null");
        T.Ok(SelfTest.PickTestValue(Setting.PollingRate, DeviceRole.Wired, P("01 80")) == null, "pick: polling code not in the family gives null");
    }

    sealed class Rig
    {
        public SimulatedInca Sim;
        public CompxClient Client;
        public ApplyPipeline Pipe;
        public VerifiedStore Store;
        public Rig(DeviceRole role) : this(role, null) { }
        public Rig(DeviceRole role, IFeatureChannel wrap)
        {
            Sim = new SimulatedInca(role);
            Client = new CompxClient(wrap ?? Sim, CommandPolicy.ReadWrite(role, new SimTest.AllGrants(), false), delegate(int ms) { });
            Pipe = new ApplyPipeline(Client, role, new Journal(Path.Combine(SimTest.TempDir(), "journal.jsonl")));
            Store = CapabilityTests.Store();
        }
    }

    static void SelfTest_HealthySim_PassesAndRecords_StateRestored()
    {
        Rig r = new Rig(DeviceRole.Wired);
        string before = Compx.Hex(r.Sim.Get(Setting.AngleSnapping));
        SelfTestResult t = SelfTest.Run(r.Pipe, r.Client, DeviceRole.Wired, Setting.AngleSnapping, r.Store, "0.0.0.19");
        T.Ok(t.Passed, "selftest: passes on a healthy device: " + t.Message);
        T.Eq(2, t.Steps.Count, "selftest: two steps (test value, restore)");
        T.Eq(before, Compx.Hex(r.Sim.Get(Setting.AngleSnapping)), "selftest: device state restored");
        T.Ok(r.Store.IsVerified(Setting.AngleSnapping, DeviceRole.Wired, "0.0.0.19"), "selftest: recorded as verified");
        T.Eq(2, r.Sim.Writes, "selftest: exactly two writes");
    }

    static void SelfTest_ClampingSim_FailsNotRecorded_StateRestored()
    {
        Rig r = new Rig(DeviceRole.Wired);
        r.Sim.ClampDebounceTo = 0;
        SelfTestResult t = SelfTest.Run(r.Pipe, r.Client, DeviceRole.Wired, Setting.Debounce, r.Store, "0.0.0.19");
        T.Ok(!t.Passed, "selftest: fails when the device clamps: " + t.Message);
        T.Ok(!r.Store.IsVerified(Setting.Debounce, DeviceRole.Wired, "0.0.0.19"), "selftest: failure is not recorded");
        T.Eq("01 00", Compx.Hex(r.Sim.Get(Setting.Debounce)), "selftest: device state restored after failure");
        T.Ok(t.Message.Contains("Debounce"), "selftest: message names the setting: " + t.Message);
    }

    sealed class IgnoreAfterFirstWrite : IFeatureChannel
    {
        readonly SimulatedInca inner;
        bool tripped;
        public IgnoreAfterFirstWrite(SimulatedInca inner) { this.inner = inner; }
        public bool SetFeature(byte[] b)
        {
            bool r = inner.SetFeature(b);
            if (b[6] < 0x80 && !tripped) { tripped = true; inner.IgnoreWrites = true; }
            return r;
        }
        public bool GetFeature(byte[] b) { return inner.GetFeature(b); }
    }

    static void SelfTest_RestoreStepFails_NotPassedNotRecorded()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        Rig r = new Rig(DeviceRole.Wired, new IgnoreAfterFirstWrite(sim));
        // the rig built its own sim; point the pipeline at the wrapped one instead
        r.Sim = sim;
        SelfTestResult t = SelfTest.Run(r.Pipe, r.Client, DeviceRole.Wired, Setting.AngleSnapping, r.Store, "0.0.0.19");
        T.Ok(!t.Passed, "selftest: fails when the original can't be put back: " + t.Message);
        T.Ok(!r.Store.IsVerified(Setting.AngleSnapping, DeviceRole.Wired, "0.0.0.19"), "selftest: not recorded");
        T.Ok(t.Message.Contains("Restore stock"), "selftest: tells the user to restore stock: " + t.Message);
        T.Eq("01 01", Compx.Hex(sim.Get(Setting.AngleSnapping)), "selftest: the device is left on the test value (and the message says so)");
    }

    static void SelfTest_DpiAndPolling_RestoreExactly()
    {
        Rig r = new Rig(DeviceRole.Receiver8K);
        string dpi = Compx.Hex(r.Sim.Get(Setting.DpiStages)), rate = Compx.Hex(r.Sim.Get(Setting.PollingRate));
        T.Ok(SelfTest.Run(r.Pipe, r.Client, DeviceRole.Receiver8K, Setting.DpiStages, r.Store, "0.0.0.19").Passed, "selftest: DPI passes");
        T.Ok(SelfTest.Run(r.Pipe, r.Client, DeviceRole.Receiver8K, Setting.PollingRate, r.Store, "0.0.0.19").Passed, "selftest: polling passes");
        T.Eq(dpi, Compx.Hex(r.Sim.Get(Setting.DpiStages)), "selftest: DPI table restored exactly");
        T.Eq(rate, Compx.Hex(r.Sim.Get(Setting.PollingRate)), "selftest: polling restored exactly");
    }
}
