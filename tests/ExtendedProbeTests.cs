using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

// The sister-mouse probe: six opt-in reads, sent one at a time, each between two full reads of the mouse.
static class ExtendedProbeTests
{
    static readonly Setting[] SisterReads =
    {
        Setting.ExtSensorAngle, Setting.ExtLightning, Setting.ExtDebounceLeft,
        Setting.ExtDebounceRight, Setting.ExtDebounceMiddle, Setting.ExtWheelGuard
    };

    public static void Run()
    {
        Commands_AreExactlyTheSixExtendedReads();
        Refused_WithoutConnection_NothingSent();
        Refused_WithoutTheAcceptedNotice_NothingSent();
        Refused_ForASettingThatIsNotOneOfTheSix_NothingSent();
        Refused_WhileAGameIsInFront_NothingSent();
        Refused_WhenTheJournalCannotRecord_NothingSent();
        Refused_WhenTheBaselineCannotBeRead_NothingSent();
        Answered_ReportsStatusAndBytes_AndTouchesNothing();
        Answered_DebounceReadsArriveWithTheirOwnArguments();
        Unsupported_A2_IsReportedAsNotOnThisFirmware();
        LinkDown_And_Busy_AreNoAnswerWithTheStatusSeen();
        ReadThatChangesASetting_IsDetected_AndLocksFurtherProbes();
        Probe_UsesAPolicyThatAllowsOnlyThatOneExtraRead();
        Journal_RecordsEachProbe_AndNoUnfinishedNotice();
    }

    static AppControllerTests.Rig Ready()
    {
        AppControllerTests.Rig r = new AppControllerTests.Rig();
        r.ConnectWired();
        r.C.AcknowledgeWrites();
        return r;
    }

    static void Commands_AreExactlyTheSixExtendedReads()
    {
        T.Eq(6, ExtendedProbe.Commands.Length, "probe: six commands");
        List<Setting> fromTable = new List<Setting>();
        foreach (ReadCommand c in IncaCommands.All) if (c.Extended) fromTable.Add(c.Setting);
        T.Eq(fromTable.Count, ExtendedProbe.Commands.Length, "probe: as many as the extended reads in the command table");
        foreach (Setting s in SisterReads) T.Ok(Array.IndexOf(ExtendedProbe.Commands, s) >= 0, "probe: lists " + s);
        foreach (Setting s in ExtendedProbe.Commands) T.Ok(ExtendedProbe.Name(s).Length > 0, "probe: " + s + " has a plain name");
    }

    static void Refused_WithoutConnection_NothingSent()
    {
        AppControllerTests.Rig r = new AppControllerTests.Rig();
        ProbeResult p = r.C.ProbeExtended(Setting.ExtLightning);
        T.Eq(ProbeOutcome.Refused, p.Outcome, "no connection: refused");
        T.Ok(p.Message.Contains("Connect"), "no connection: says to connect: " + p.Message);
        T.Eq(0, r.Sim(DeviceRole.Wired).WireLog.Count, "no connection: nothing on the wire");
    }

    static void Refused_WithoutTheAcceptedNotice_NothingSent()
    {
        AppControllerTests.Rig r = new AppControllerTests.Rig();
        SimulatedInca sim = r.ConnectWired();
        int wire = sim.WireLog.Count;
        int opens = r.P.Opens;
        ProbeResult p = r.C.ProbeExtended(Setting.ExtLightning);
        T.Eq(ProbeOutcome.Refused, p.Outcome, "no notice: refused");
        T.Ok(p.Message.Contains("notice"), "no notice: says why: " + p.Message);
        T.Eq(wire, sim.WireLog.Count, "no notice: nothing sent");
        T.Eq(opens, r.P.Opens, "no notice: no second channel opened");
        T.Eq(0, sim.ExtendedSeen.Count, "no notice: no sister read reached the mouse");
    }

    static void Refused_ForASettingThatIsNotOneOfTheSix_NothingSent()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        int wire = sim.WireLog.Count;
        foreach (Setting s in new Setting[] { Setting.Debounce, Setting.MotionSync, Setting.MouseFirmware })
        {
            ProbeResult p = r.C.ProbeExtended(s);
            T.Eq(ProbeOutcome.Refused, p.Outcome, "not one of the six: " + s + " refused");
        }
        T.Eq(wire, sim.WireLog.Count, "not one of the six: nothing sent");
    }

    static void Refused_WhileAGameIsInFront_NothingSent()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        int wire = sim.WireLog.Count;
        r.C.StayQuiet = delegate { return true; };
        ProbeResult p = r.C.ProbeExtended(Setting.ExtLightning);
        T.Eq(ProbeOutcome.Refused, p.Outcome, "game in front: refused");
        T.Eq(AppController.QuietMessage, p.Message, "game in front: the usual quiet message");
        T.Eq(wire, sim.WireLog.Count, "game in front: nothing sent");
    }

    static void Refused_WhenTheJournalCannotRecord_NothingSent()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        Directory.CreateDirectory(r.Paths.Journal);   // a folder where the journal file should be: appending fails
        int wire = sim.WireLog.Count;
        ProbeResult p = r.C.ProbeExtended(Setting.ExtLightning);
        T.Eq(ProbeOutcome.Refused, p.Outcome, "journal unwritable: refused");
        T.Ok(p.Message.Contains("journal"), "journal unwritable: says why: " + p.Message);
        T.Eq(wire, sim.WireLog.Count, "journal unwritable: nothing sent, not even the baseline read");
        T.Eq(0, sim.ExtendedSeen.Count, "journal unwritable: no sister read");
    }

    static void Refused_WhenTheBaselineCannotBeRead_NothingSent()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        sim.LinkDown = true;
        ProbeResult p = r.C.ProbeExtended(Setting.ExtLightning);
        T.Eq(ProbeOutcome.Refused, p.Outcome, "baseline unreadable: refused");
        T.Ok(p.Message.Contains("first"), "baseline unreadable: says the settings could not be read first: " + p.Message);
        T.Eq(0, sim.ExtendedSeen.Count, "baseline unreadable: the sister read was not sent");
        T.Ok(!r.C.ProbeLocked, "baseline unreadable: that is not a reason to lock probing");
    }

    static void Answered_ReportsStatusAndBytes_AndTouchesNothing()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        sim.ExtendedAnswers[Setting.ExtLightning] = Compx.FromHex("01 02 03 04");
        ProbeResult p = r.C.ProbeExtended(Setting.ExtLightning);
        T.Eq(ProbeOutcome.Answered, p.Outcome, "answered: outcome");
        T.Eq("A1", p.Status, "answered: status code");
        T.Eq("01 02 03 04", p.Payload, "answered: raw bytes");
        T.Eq(0, p.Changed.Count, "answered: nothing else changed");
        T.Ok(p.Message.Contains("answered"), "answered: plain message: " + p.Message);
        T.Ok(p.Message.Contains("01 02 03 04"), "answered: the bytes are in the message");
        T.Eq(1, sim.ExtendedSeen.Count, "answered: exactly one sister read");
        T.Eq(Setting.ExtLightning, sim.ExtendedSeen[0], "answered: the one that was asked for");
        T.Eq(0, sim.Writes, "answered: zero writes");
        T.Ok(!r.C.ProbeLocked, "answered: probing stays available");
        T.Ok(r.C.Latest != null, "answered: the displayed snapshot is still there");
    }

    static void Answered_DebounceReadsArriveWithTheirOwnArguments()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        sim.ExtendedAnswers[Setting.ExtDebounceLeft] = Compx.FromHex("aa");
        sim.ExtendedAnswers[Setting.ExtDebounceRight] = Compx.FromHex("bb");
        ProbeResult l = r.C.ProbeExtended(Setting.ExtDebounceLeft);
        ProbeResult q = r.C.ProbeExtended(Setting.ExtDebounceRight);
        ProbeResult m = r.C.ProbeExtended(Setting.ExtDebounceMiddle);
        T.Eq("aa", l.Payload, "debounce left: its own bytes");
        T.Eq("bb", q.Payload, "debounce right: its own bytes");
        T.Eq(ProbeOutcome.Unsupported, m.Outcome, "debounce middle: not configured on the sim, so unsupported");
        T.Eq(3, sim.ExtendedSeen.Count, "debounce: three sister reads in all");
        T.Eq(Setting.ExtDebounceMiddle, sim.ExtendedSeen[2], "debounce: middle was told apart from left and right");
    }

    static void Unsupported_A2_IsReportedAsNotOnThisFirmware()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        ProbeResult p = r.C.ProbeExtended(Setting.ExtSensorAngle);
        T.Eq(ProbeOutcome.Unsupported, p.Outcome, "A2: outcome");
        T.Eq("A2", p.Status, "A2: status code");
        T.Eq(null, p.Payload, "A2: no bytes");
        T.Ok(p.Message.Contains("not support"), "A2: plain message: " + p.Message);
        T.Eq(0, sim.Writes, "A2: zero writes");
        T.Ok(!r.C.ProbeLocked, "A2: probing stays available");
    }

    static void LinkDown_And_Busy_AreNoAnswerWithTheStatusSeen()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        sim.ExtendedStatuses[Setting.ExtLightning] = Compx.StatusLinkDown;
        sim.ExtendedStatuses[Setting.ExtWheelGuard] = Compx.StatusBusy;
        ProbeResult down = r.C.ProbeExtended(Setting.ExtLightning);
        T.Eq(ProbeOutcome.NoAnswer, down.Outcome, "A4: outcome");
        T.Eq("A4", down.Status, "A4: status code");
        T.Ok(down.Message.Contains("link"), "A4: says the link is down: " + down.Message);
        ProbeResult busy = r.C.ProbeExtended(Setting.ExtWheelGuard);
        T.Eq(ProbeOutcome.NoAnswer, busy.Outcome, "A3: outcome");
        T.Eq("A3", busy.Status, "A3: status code");
        T.Ok(busy.Message.Contains("busy"), "A3: says busy or unknown: " + busy.Message);
        T.Ok(!r.C.ProbeLocked, "no answer: probing stays available");
    }

    static void ReadThatChangesASetting_IsDetected_AndLocksFurtherProbes()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        sim.ExtendedAnswers[Setting.ExtWheelGuard] = Compx.FromHex("01 00 00 00");
        sim.ExtendedMutations[Setting.ExtWheelGuard] = new KeyValuePair<Setting, byte[]>(Setting.MotionSync, Compx.FromHex("01 01"));
        T.Eq("01 00", r.C.Latest.Get(Setting.MotionSync).RawHex, "misbehaving read: motion sync starts off");
        ProbeResult p = r.C.ProbeExtended(Setting.ExtWheelGuard);
        T.Eq(ProbeOutcome.ChangedSomething, p.Outcome, "misbehaving read: detected");
        T.Ok(p.Changed.Count == 1 && p.Changed[0].StartsWith("MotionSync"), "misbehaving read: names the setting that moved");
        T.Ok(p.Message.Contains("Restore stock"), "misbehaving read: points to Restore stock: " + p.Message);
        T.Ok(r.C.ProbeLocked, "misbehaving read: probing is locked");
        T.Ok((r.C.ProbeLockReason ?? "").Contains("MotionSync"), "misbehaving read: the lock says why");
        T.Eq("01 01", r.C.Latest.Get(Setting.MotionSync).RawHex, "misbehaving read: the display shows what the mouse holds now");
        int seen = sim.ExtendedSeen.Count;
        int wire = sim.WireLog.Count;
        ProbeResult again = r.C.ProbeExtended(Setting.ExtLightning);
        T.Eq(ProbeOutcome.Refused, again.Outcome, "locked: the next probe is refused");
        T.Eq(seen, sim.ExtendedSeen.Count, "locked: no further sister read");
        T.Eq(wire, sim.WireLog.Count, "locked: nothing sent at all");
        T.Eq(0, sim.Writes, "misbehaving read: PawTune itself wrote nothing");
    }

    static void Probe_UsesAPolicyThatAllowsOnlyThatOneExtraRead()
    {
        AppControllerTests.Rig r = Ready();
        r.Sim(DeviceRole.Wired).ExtendedAnswers[Setting.ExtLightning] = Compx.FromHex("00 00 00 00");
        r.C.ProbeExtended(Setting.ExtLightning);
        CommandPolicy used = r.P.LastPolicy;
        string why;
        T.Ok(used.Allows(IncaCommands.Get(Setting.ExtLightning).ToRequest(1), out why), "policy: the probed read is allowed");
        T.Ok(!used.Allows(IncaCommands.Get(Setting.ExtWheelGuard).ToRequest(1), out why), "policy: another sister read is not: " + why);
        T.Ok(!used.Allows(IncaCommands.Get(Setting.ExtDebounceLeft).ToRequest(1), out why), "policy: nor debounce");
        T.Ok(!used.Allows(new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x12, 2, 1, 0), out why), "policy: the sister WRITE opcode 0x12 is refused");
        T.Ok(!used.Allows(new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x14, 2, 1, 0), out why), "policy: 0x14 refused");
        T.Ok(!used.Allows(new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x18, 2, 1, 0), out why), "policy: 0x18 refused");
        T.Ok(!used.Allows(new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x19, 2, 1, 0), out why), "policy: 0x19 refused");
    }

    static void Journal_RecordsEachProbe_AndNoUnfinishedNotice()
    {
        AppControllerTests.Rig r = Ready();
        SimulatedInca sim = r.Sim(DeviceRole.Wired);
        sim.ExtendedAnswers[Setting.ExtLightning] = Compx.FromHex("01 02 03 04");
        r.C.ProbeExtended(Setting.ExtLightning);
        r.C.ProbeExtended(Setting.ExtSensorAngle);   // unsupported on the sim
        List<JournalEntry> all = r.C.Journal.ReadAll();
        int intents = 0; List<string> results = new List<string>();
        foreach (JournalEntry e in all)
        {
            if (e.Kind == "intent" && e.Setting == "ExtLightning") intents++;
            if (e.Kind == "result" && e.Result != null) results.Add(e.Result);
        }
        T.Eq(1, intents, "journal: an intent line before the probe");
        T.Ok(results.Contains("probe: answered"), "journal: the answered result");
        T.Ok(results.Contains("probe: unsupported"), "journal: the unsupported result");
        T.Eq(0, r.C.Journal.Unfinished().Count, "journal: nothing left unfinished");
        T.Eq(null, r.C.UnfinishedNotice, "journal: no 'earlier change never reported' notice");
    }
}
