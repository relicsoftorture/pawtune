using System;
using System.Collections.Generic;
using PawTune.Core;

// Shared by the pipeline, gate, controller and benchmark tests.
static class SimTest
{
    public sealed class AllGrants : IWriteGrants
    {
        public bool IsGranted(Setting s) { return true; }
    }

    public sealed class SomeGrants : IWriteGrants
    {
        public readonly HashSet<Setting> On = new HashSet<Setting>();
        public bool IsGranted(Setting s) { return On.Contains(s); }
    }

    public static CompxClient Client(SimulatedInca sim, IWriteGrants grants)
    {
        CommandPolicy p = grants == null ? CommandPolicy.ReadOnly(false) : CommandPolicy.ReadWrite(sim.Role, grants, false);
        return new CompxClient(sim, p, delegate(int ms) { });
    }

    public static string TempDir()
    {
        string d = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pawtune-test-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(d);
        return d;
    }
}

static class SimulatedIncaTests
{
    public static void Run()
    {
        Sim_ReadAll_MatchesDefaults_Wired();
        Sim_ReadAll_MatchesDefaults_Receiver();
        Sim_Write_StoresAndEchoes();
        Sim_IgnoreWrites_AcksButKeeps();
        Sim_Clamp_StoresEightForTwelve();
        Sim_LinkDown_RepliesA4();
        Sim_DropAckButStore_NeverAcks();
        Sim_PendingPolls_AreWaitedOut();
        Sim_UnknownRead_IsUnsupported();
        Sim_FailTransportAfter();
        Sim_SideEffect_ChangesAnotherSetting();
    }

    static void Sim_ReadAll_MatchesDefaults_Wired()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        IncaSnapshot s = IncaReader.ReadAll(SimTest.Client(sim, null), DeviceRole.Wired, false);
        foreach (FieldReading f in s.Fields) T.Ok(f.Error == null && f.RawHex != null, "sim wired: " + f.Setting + " read cleanly: " + f.Error);
        T.Ok(s.Get(Setting.MouseFirmware).Value.Contains("0.0.0.19"), "sim wired: firmware 0.0.0.19: " + s.Get(Setting.MouseFirmware).Value);
        T.Ok(s.Get(Setting.PollingRate).Value.Contains("1000 Hz"), "sim wired: 1000 Hz: " + s.Get(Setting.PollingRate).Value);
        T.Eq("01 00", s.Get(Setting.Debounce).RawHex, "sim wired: debounce raw");
        T.Eq(0, sim.Writes, "sim wired: reading writes nothing");
    }

    static void Sim_ReadAll_MatchesDefaults_Receiver()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Receiver8K);
        IncaSnapshot s = IncaReader.ReadAll(SimTest.Client(sim, null), DeviceRole.Receiver8K, false);
        foreach (FieldReading f in s.Fields) T.Ok(f.Error == null && f.RawHex != null, "sim receiver: " + f.Setting + " read cleanly: " + f.Error);
        T.Ok(s.Get(Setting.PollingRate).Value.Contains("4000 Hz"), "sim receiver: 4000 Hz: " + s.Get(Setting.PollingRate).Value);
        T.Ok(s.Get(Setting.ReceiverFirmware).Value.Contains("37B0:0010"), "sim receiver: receiver firmware names its ids: " + s.Get(Setting.ReceiverFirmware).Value);
    }

    static void Sim_Write_StoresAndEchoes()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        CompxClient c = SimTest.Client(sim, new SimTest.AllGrants());
        WriteCommand w = IncaWrites.Get(Setting.Debounce);
        byte[] reply = c.Request(new CompxRequest(IncaCommands.TargetMouse, w.Page, w.Command, 2, 1, 5));
        T.Eq("01 05", Compx.Hex(reply), "sim: write ack echoes the arguments");
        T.Eq(1, sim.Writes, "sim: one write counted");
        byte[] back = c.Request(IncaCommands.Get(Setting.Debounce).ToRequest(1));
        T.Eq("01 05", Compx.Hex(back), "sim: read returns the new value");
        T.Eq("01 05", Compx.Hex(sim.Get(Setting.Debounce)), "sim: Get returns the stored payload");
    }

    static void Sim_IgnoreWrites_AcksButKeeps()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        sim.IgnoreWrites = true;
        CompxClient c = SimTest.Client(sim, new SimTest.AllGrants());
        WriteCommand w = IncaWrites.Get(Setting.Debounce);
        c.Request(new CompxRequest(IncaCommands.TargetMouse, w.Page, w.Command, 2, 1, 5));
        T.Eq("01 00", Compx.Hex(sim.Get(Setting.Debounce)), "sim: ignored write keeps the old value");
        T.Eq(1, sim.Writes, "sim: ignored write still counted");
    }

    static void Sim_Clamp_StoresEightForTwelve()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        sim.ClampDebounceTo = 8;
        CompxClient c = SimTest.Client(sim, new SimTest.AllGrants());
        WriteCommand w = IncaWrites.Get(Setting.Debounce);
        c.Request(new CompxRequest(IncaCommands.TargetMouse, w.Page, w.Command, 2, 1, 12));
        T.Eq("01 08", Compx.Hex(sim.Get(Setting.Debounce)), "sim: clamped to 8");
    }

    static void Sim_LinkDown_RepliesA4()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Receiver8K);
        sim.LinkDown = true;
        CompxClient c = SimTest.Client(sim, null);
        try { c.Request(IncaCommands.Get(Setting.Battery).ToRequest(1)); T.Ok(false, "sim: link down should not answer"); }
        catch (CompxException e) { T.Eq(CompxErrorKind.NoAnswer, e.Kind, "sim: link down is NoAnswer"); T.Eq(ReplyKind.LinkDown, e.LastStatus, "sim: last status is link down"); }
    }

    static void Sim_DropAckButStore_NeverAcks()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        sim.DropAckButStore = true;
        CompxClient c = SimTest.Client(sim, new SimTest.AllGrants());
        WriteCommand w = IncaWrites.Get(Setting.Debounce);
        try { c.Request(new CompxRequest(IncaCommands.TargetMouse, w.Page, w.Command, 2, 1, 5)); T.Ok(false, "sim: dropped ack should time out"); }
        catch (CompxException e) { T.Eq(CompxErrorKind.NoAnswer, e.Kind, "sim: dropped ack is NoAnswer"); }
        T.Eq("01 05", Compx.Hex(sim.Get(Setting.Debounce)), "sim: value changed although never acknowledged");
    }

    static void Sim_PendingPolls_AreWaitedOut()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        sim.PendingPolls = 2;
        CompxClient c = SimTest.Client(sim, null);
        byte[] p = c.Request(IncaCommands.Get(Setting.Battery).ToRequest(1));
        T.Eq("01 64", Compx.Hex(p), "sim: wired battery reads charging 100%");
        T.Ok(c.SentLog[0].Contains("ok after 3 polls"), "sim: three polls needed: " + c.SentLog[0]);
    }

    static void Sim_UnknownRead_IsUnsupported()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        CompxClient c = new CompxClient(sim, CommandPolicy.ReadOnly(true), delegate(int ms) { });
        try { c.Request(IncaCommands.Get(Setting.ExtSensorAngle).ToRequest(1)); T.Ok(false, "sim: extended read should be unsupported"); }
        catch (CompxException e) { T.Eq(CompxErrorKind.Unsupported, e.Kind, "sim: unknown read replies A2"); }
    }

    static void Sim_FailTransportAfter()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        sim.FailTransportAfter = 1;
        CompxClient c = SimTest.Client(sim, null);
        c.Request(IncaCommands.Get(Setting.Battery).ToRequest(1));
        try { c.Request(IncaCommands.Get(Setting.Battery).ToRequest(1)); T.Ok(false, "sim: second request should fail"); }
        catch (CompxException e) { T.Eq(CompxErrorKind.Transport, e.Kind, "sim: transport failure after N requests"); }
    }

    static void Sim_SideEffect_ChangesAnotherSetting()
    {
        SimulatedInca sim = new SimulatedInca(DeviceRole.Wired);
        sim.AddSideEffect(Setting.MotionSync, Setting.RippleControl);
        CompxClient c = SimTest.Client(sim, new SimTest.AllGrants());
        WriteCommand w = IncaWrites.Get(Setting.MotionSync);
        c.Request(new CompxRequest(IncaCommands.TargetMouse, w.Page, w.Command, 2, 1, 1));
        T.Eq("01 01", Compx.Hex(sim.Get(Setting.MotionSync)), "sim: trigger stored");
        T.Eq("01 01", Compx.Hex(sim.Get(Setting.RippleControl)), "sim: side effect flipped ripple");
    }
}
