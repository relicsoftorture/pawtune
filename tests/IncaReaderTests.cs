using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

static class IncaReaderTests
{
    const string ReceiverFixture = "inca-8k-receiver-fw18.txt";
    const string WiredFixture = "inca-wired-fw18.txt";

    public static void Run()
    {
        ReplayChannel_RepliesFromFixture();
        ReplayChannel_UnknownKey_RepliesUnsupported();
        ReplayChannel_CrlfFixture_ParsesLikeLf();
        ReadAll_ReceiverFixture_DecodesEveryField();
        ReadAll_WiredFixture_UnsupportedFieldsRecordedNotThrown();
        ReadAll_OnlyReadOpcodesSent();
        ReadAll_MouseSilent_SkipsRemainingMouseReads();
        ReadAll_Extended_RecordsUnsupportedExtReads();
        ReadAll_FirstPollReturnsPreviousReply_DoesNotCrossTargets();
        ReadAll_NoTwoConsecutiveRequestsShareCommand();
        ReadAll_BusyStatus_DoesNotMarkMouseSilent();
        ReadAll_ImplausibleFirmwareReplies_AreFlagged();
        Changed_IgnoresUnreadAndUnverifiedListsThem();
        Unverified_MouseSilentBothTimes_ListsEveryMouseField();
        ToJson_IsDeterministicAndOrdered();
        Json_EscapesAndJoins();
        Compare_IdenticalSnapshots_Empty();
        Compare_ChangedMotionSync_OneLine();
        Compare_BatteryIgnoredUnlessIncluded();
        Compare_UnreadField_IsReported();
    }

    internal static string Fixture(string name) { return File.ReadAllText(Path.Combine(T.FixtureDir, name)); }

    static CompxClient Client(IFeatureChannel ch, bool extended)
    {
        return new CompxClient(ch, CommandPolicy.ReadOnly(extended), delegate(int ms) { });
    }

    static IncaSnapshot Read(string fixtureText, bool extended)
    {
        ReplayChannel replay = ReplayChannel.FromText(fixtureText);
        return IncaReader.ReadAll(Client(replay, extended), replay.Role, extended);
    }

    static string V(IncaSnapshot s, Setting k)
    {
        FieldReading f = s.Get(k);
        return f == null ? "<absent>" : f.Value;
    }

    static string E(IncaSnapshot s, Setting k)
    {
        FieldReading f = s.Get(k);
        return f == null || f.Error == null ? "" : f.Error;
    }

    static void ReplayChannel_RepliesFromFixture()
    {
        ReplayChannel replay = ReplayChannel.FromText("# role: Receiver8K\n02 01 80 = 01 40\n");
        T.Eq(DeviceRole.Receiver8K, replay.Role, "replay role");
        byte[] p = Client(replay, false).Request(IncaCommands.Get(Setting.PollingRate).ToRequest(1));
        T.Eq("01 40", Compx.Hex(p), "replay payload");
        T.Eq(1, replay.Sent.Count, "replay sent count");
    }

    static void ReplayChannel_UnknownKey_RepliesUnsupported()
    {
        ReplayChannel replay = ReplayChannel.FromText("# role: Wired\n");
        CompxClient c = Client(replay, false);
        T.Throws<CompxException>(delegate { c.Request(IncaCommands.Get(Setting.MotionSync).ToRequest(1)); }, "replay unknown key throws");
        try { c.Request(IncaCommands.Get(Setting.MotionSync).ToRequest(1)); }
        catch (CompxException e) { T.Eq(CompxErrorKind.Unsupported, e.Kind, "replay unknown key is A2"); }
    }

    static void ReadAll_ReceiverFixture_DecodesEveryField()
    {
        IncaSnapshot s = Read(Fixture(ReceiverFixture), false);
        T.Eq(DeviceRole.Receiver8K, s.Role, "rx role");
        T.Eq("0.0.0.18 (37B0:0010)", V(s, Setting.ReceiverFirmware), "rx receiver fw");
        T.Eq("0.0.0.18 (PID 0x0009)", V(s, Setting.MouseFirmware), "rx mouse fw");
        T.Eq("100%", V(s, Setting.Battery), "rx battery");
        T.Eq("1", V(s, Setting.ActiveProfile), "rx profile");
        T.Eq("60 s", V(s, Setting.SleepTimeout), "rx sleep");
        T.Eq("0 ms", V(s, Setting.Debounce), "rx debounce");
        T.Eq("4000 Hz", V(s, Setting.PollingRate), "rx polling");
        T.Eq("400, 2000, 1600, 3200, 6400", V(s, Setting.DpiStages), "rx dpi");
        T.Eq("2", V(s, Setting.ActiveStage), "rx active stage");
        T.Eq("off", V(s, Setting.AngleSnapping), "rx angle snapping");
        T.Eq("1 mm", V(s, Setting.LiftOff), "rx lift-off");
        T.Eq("off", V(s, Setting.MotionSync), "rx motion sync");
        T.Eq("off", V(s, Setting.CompetitiveMode), "rx competitive");
        T.Eq("01 40", s.Get(Setting.PollingRate).RawHex, "rx polling raw kept");
        T.Eq(16, s.Fields.Count, "rx field count");
        foreach (FieldReading f in s.Fields)
        {
            T.Eq(null, f.Error, "rx no error on " + f.Setting);
            T.Ok(f.Setting < Setting.ExtSensorAngle, "rx no ext field " + f.Setting);
        }
    }

    static void ReadAll_WiredFixture_UnsupportedFieldsRecordedNotThrown()
    {
        IncaSnapshot s = Read(Fixture(WiredFixture), false);
        T.Eq(null, s.Get(Setting.ReceiverFirmware), "wired has no receiver fw field");
        T.Eq("0.0.0.18 (PID 0x0009)", V(s, Setting.MouseFirmware), "wired mouse fw");
        T.Eq("100% (charging)", V(s, Setting.Battery), "wired battery");
        T.Eq("1000 Hz", V(s, Setting.PollingRate), "wired polling");
        T.Eq("400, 2000, 1600, 3200, 6400", V(s, Setting.DpiStages), "wired dpi");
        T.Ok(E(s, Setting.MotionSync).Contains("not supported"), "wired motion sync unsupported recorded");
        T.Ok(E(s, Setting.ActiveProfile).Contains("profile assumed 1"), "wired profile fallback noted");
        T.Eq(null, V(s, Setting.MotionSync), "wired motion sync has no value");
    }

    static void ReadAll_OnlyReadOpcodesSent()
    {
        ReplayChannel replay = ReplayChannel.FromText(Fixture(ReceiverFixture));
        IncaReader.ReadAll(Client(replay, true), replay.Role, true);
        T.Ok(replay.Sent.Count >= 16, "read-only: requests were sent");
        foreach (string line in replay.Sent)
        {
            byte cmd = Convert.ToByte(line.Substring(6, 2), 16);
            T.Ok(cmd >= 0x80, "read-only: command >= 0x80 in '" + line + "'");
        }
    }

    sealed class SilentMouseChannel : IFeatureChannel
    {
        public int SetCalls;
        byte[] last;

        public bool SetFeature(byte[] b) { SetCalls++; last = (byte[])b.Clone(); return true; }

        public bool GetFeature(byte[] b)
        {
            b[3] = last[3]; b[5] = last[5]; b[6] = last[6];
            if (last[3] == IncaCommands.TargetReceiver)
            {
                byte[] p = IncaDecodeTests.H("00 00 00 12 00 37 b0 00 10");
                b[1] = Compx.StatusOk;
                b[4] = (byte)p.Length;
                Array.Copy(p, 0, b, 7, p.Length);
            }
            else b[1] = Compx.StatusPending;
            return true;
        }
    }

    static void ReadAll_MouseSilent_SkipsRemainingMouseReads()
    {
        SilentMouseChannel ch = new SilentMouseChannel();
        IncaSnapshot s = IncaReader.ReadAll(Client(ch, false), DeviceRole.Receiver8K, false);
        T.Eq("0.0.0.18 (37B0:0010)", V(s, Setting.ReceiverFirmware), "silent: receiver fw still read");
        T.Ok(E(s, Setting.MouseFirmware).Contains("not answering"), "silent: mouse fw says not answering");
        T.Ok(E(s, Setting.Battery).StartsWith("skipped"), "silent: battery skipped");
        T.Ok(E(s, Setting.CompetitiveMode).StartsWith("skipped"), "silent: last field skipped");
        T.Eq(16, s.Fields.Count, "silent: every field still listed");
        T.Eq(2, ch.SetCalls, "silent: only two requests sent");
    }

    static void ReadAll_Extended_RecordsUnsupportedExtReads()
    {
        IncaSnapshot s = Read(Fixture(ReceiverFixture), true);
        T.Eq(22, s.Fields.Count, "ext: all fields listed");
        T.Ok(E(s, Setting.ExtSensorAngle).Contains("not supported"), "ext: unsupported recorded");
        T.Eq("4000 Hz", V(s, Setting.PollingRate), "ext: normal fields unaffected");
    }

    static void ToJson_IsDeterministicAndOrdered()
    {
        IncaSnapshot s = Read(Fixture(ReceiverFixture), false);
        string a = s.ToJson(), b = s.ToJson();
        T.Eq(a, b, "json deterministic");
        T.Ok(a.StartsWith("{") && a.TrimEnd().EndsWith("}"), "json is an object");
        T.Ok(a.Contains("\"role\":\"Receiver8K\""), "json has role");
        int rx = a.IndexOf("\"ReceiverFirmware\""), mouse = a.IndexOf("\"MouseFirmware\"");
        T.Ok(rx >= 0 && rx < mouse, "json field order follows read order");
    }

    static void Json_EscapesAndJoins()
    {
        T.Eq("\"a\\\"b\\\\c\\n\\u0001\"", Json.Str("a\"b\\c\n\u0001"), "json escape");
        T.Eq("null", Json.Str(null), "json null");
        T.Eq("{\"k\":\"v\",\"n\":1}", Json.Obj("k", Json.Str("v"), "n", "1"), "json obj");
        T.Eq("[1,2]", Json.Arr(new string[] { "1", "2" }), "json arr");
        T.Eq("[]", Json.Arr(new string[0]), "json empty arr");
    }

    static void Compare_IdenticalSnapshots_Empty()
    {
        IncaSnapshot a = Read(Fixture(ReceiverFixture), false), b = Read(Fixture(ReceiverFixture), false);
        T.Eq(0, SnapshotDiff.Compare(a, b, true).Count, "diff identical");
    }

    static void Compare_ChangedMotionSync_OneLine()
    {
        string text = Fixture(ReceiverFixture);
        IncaSnapshot a = Read(text, false), b = Read(text.Replace("02 01 89 = 01 00", "02 01 89 = 01 01"), false);
        List<string> d = SnapshotDiff.Compare(a, b, false);
        T.Eq(1, d.Count, "diff one line");
        if (d.Count == 1) T.Eq("MotionSync: 01 00 -> 01 01 (off -> on)", d[0], "diff line text");
    }

    static void Compare_BatteryIgnoredUnlessIncluded()
    {
        string text = Fixture(ReceiverFixture);
        IncaSnapshot a = Read(text, false), b = Read(text.Replace("02 00 83 = 00 64", "02 00 83 = 00 5a"), false);
        T.Eq(0, SnapshotDiff.Compare(a, b, false).Count, "diff battery ignored");
        List<string> d = SnapshotDiff.Compare(a, b, true);
        T.Eq(1, d.Count, "diff battery included");
        if (d.Count == 1) T.Eq("Battery: 00 64 -> 00 5a (100% -> 90%)", d[0], "diff battery text");
    }

    // Runs on LF and CRLF text: Windows checkouts may convert the fixtures to CRLF.
    static void Compare_UnreadField_IsReported()
    {
        string lf = Fixture(ReceiverFixture).Replace("\r\n", "\n");
        foreach (string text in new string[] { lf, lf.Replace("\n", "\r\n") })
        {
            string eol = text.Contains("\r\n") ? " (crlf)" : " (lf)";
            IncaSnapshot a = Read(text, false), b = Read(text.Replace("02 01 89 = 01 00", ""), false); // leaves an empty line, which the replay skips
            List<string> d = SnapshotDiff.Compare(a, b, false);
            T.Eq(1, d.Count, "diff unread one line" + eol);
            if (d.Count == 1) T.Ok(d[0].StartsWith("MotionSync: 01 00 -> (unread)"), "diff unread text" + eol + ": " + d[0]);
        }
    }

    static void ReplayChannel_CrlfFixture_ParsesLikeLf()
    {
        string lf = Fixture(ReceiverFixture).Replace("\r\n", "\n");
        IncaSnapshot a = Read(lf, false), b = Read(lf.Replace("\n", "\r\n"), false);
        T.Eq(a.Fields.Count, b.Fields.Count, "crlf: same field count");
        T.Eq(0, SnapshotDiff.Compare(a, b, true).Count, "crlf: same snapshot as lf");
        T.Eq(DeviceRole.Receiver8K, ReplayChannel.FromText(lf.Replace("\n", "\r\n")).Role, "crlf: role parsed");
    }

    // Answers the first poll after every request with the previous A1 reply (stale buffer), then the real one.
    sealed class StaleFirstPollChannel : IFeatureChannel
    {
        readonly ReplayChannel inner;
        byte[] previousOk;
        bool firstPoll;
        public StaleFirstPollChannel(ReplayChannel inner) { this.inner = inner; }
        public bool SetFeature(byte[] b) { firstPoll = true; return inner.SetFeature(b); }
        public bool GetFeature(byte[] b)
        {
            if (firstPoll && previousOk != null) { firstPoll = false; Array.Copy(previousOk, b, b.Length); return true; }
            firstPoll = false;
            bool ok = inner.GetFeature(b);
            if (b[1] == Compx.StatusOk) previousOk = (byte[])b.Clone();
            return ok;
        }
    }

    static void ReadAll_FirstPollReturnsPreviousReply_DoesNotCrossTargets()
    {
        string text = Fixture(ReceiverFixture);
        IncaSnapshot s = IncaReader.ReadAll(Client(new StaleFirstPollChannel(ReplayChannel.FromText(text)), true), DeviceRole.Receiver8K, true);
        T.Eq("0.0.0.18 (PID 0x0009)", V(s, Setting.MouseFirmware), "stale: mouse fw not taken from receiver reply");
        T.Eq("0.0.0.18 (37B0:0010)", V(s, Setting.ReceiverFirmware), "stale: receiver fw");
        T.Eq(Setting.ReceiverFirmware, s.Fields[0].Setting, "stale: receiver fw still listed first");
        T.Eq(null, s.Get(Setting.MouseFirmware).Error, "stale: mouse fw clean");
    }

    static void ReadAll_NoTwoConsecutiveRequestsShareCommand()
    {
        ReplayChannel replay = ReplayChannel.FromText(Fixture(ReceiverFixture));
        CompxClient c = Client(replay, true);
        IncaReader.ReadAll(c, DeviceRole.Receiver8K, true);
        IncaReader.ReadAll(c, DeviceRole.Receiver8K, true);
        for (int i = 1; i < replay.Sent.Count; i++)
            T.Ok(replay.Sent[i].Substring(3, 5) != replay.Sent[i - 1].Substring(3, 5),
                "order: '" + replay.Sent[i - 1] + "' then '" + replay.Sent[i] + "' share page+command");
    }

    // Answers A3 (busy / unknown command) for one page+command, A1 replay otherwise.
    sealed class BusyForChannel : IFeatureChannel
    {
        readonly ReplayChannel inner;
        readonly byte page, command;
        byte[] last;
        public BusyForChannel(ReplayChannel inner, byte page, byte command) { this.inner = inner; this.page = page; this.command = command; }
        public bool SetFeature(byte[] b) { last = (byte[])b.Clone(); return inner.SetFeature(b); }
        public bool GetFeature(byte[] b)
        {
            bool ok = inner.GetFeature(b);
            if (last != null && last[5] == page && last[6] == command) b[1] = Compx.StatusBusy;
            return ok;
        }
    }

    static void ReadAll_BusyStatus_DoesNotMarkMouseSilent()
    {
        BusyForChannel ch = new BusyForChannel(ReplayChannel.FromText(Fixture(ReceiverFixture)), 0x01, 0x8d);
        IncaSnapshot s = IncaReader.ReadAll(Client(ch, false), DeviceRole.Receiver8K, false);
        T.Ok(E(s, Setting.SeparateAxes).Contains("A3"), "busy: error names A3: " + E(s, Setting.SeparateAxes));
        T.Ok(!E(s, Setting.SeparateAxes).Contains("not answering"), "busy: not called silent");
        T.Eq("off", V(s, Setting.CompetitiveMode), "busy: later reads still happen");
    }

    static void ReadAll_ImplausibleFirmwareReplies_AreFlagged()
    {
        string text = Fixture(ReceiverFixture)
            .Replace("00 00 81 = 00 00 00 12 00 37 b0 00 10 00 00 00 00 00 00 00", "00 00 81 = 00 00 00 12 00 09")
            .Replace("02 00 81 = 00 00 00 12 00 09", "02 00 81 = 00 00 00 12 00 37 b0 00 10 00 00 00 00 00 00 00");
        IncaSnapshot s = Read(text, false);
        T.Ok(E(s, Setting.ReceiverFirmware).Contains("stale"), "plausible: receiver fw in mouse format flagged: " + E(s, Setting.ReceiverFirmware));
        T.Ok(E(s, Setting.MouseFirmware).Contains("stale"), "plausible: mouse fw in receiver format flagged: " + E(s, Setting.MouseFirmware));
        T.Ok(s.Get(Setting.MouseFirmware).RawHex != null, "plausible: raw hex kept");
    }

    static void Changed_IgnoresUnreadAndUnverifiedListsThem()
    {
        string text = Fixture(ReceiverFixture);
        IncaSnapshot a = Read(text, false), b = Read(text.Replace("02 01 89 = 01 00", ""), false);
        T.Eq(0, SnapshotDiff.Changed(a, b, false).Count, "changed: one-sided unread is not a change");
        List<Setting> u = SnapshotDiff.Unverified(a, b, false);
        T.Eq(1, u.Count, "unverified: one field");
        if (u.Count == 1) T.Eq(Setting.MotionSync, u[0], "unverified: motion sync");
        IncaSnapshot c = Read(text.Replace("02 01 89 = 01 00", "02 01 89 = 01 01"), false);
        List<string> d = SnapshotDiff.Changed(a, c, false);
        T.Eq(1, d.Count, "changed: one line");
        if (d.Count == 1) T.Eq("MotionSync: 01 00 -> 01 01 (off -> on)", d[0], "changed: line text");
        T.Eq(0, SnapshotDiff.Unverified(a, c, false).Count, "unverified: none when all read");
    }

    static void Unverified_MouseSilentBothTimes_ListsEveryMouseField()
    {
        IncaSnapshot a = IncaReader.ReadAll(Client(new SilentMouseChannel(), false), DeviceRole.Receiver8K, false);
        IncaSnapshot b = IncaReader.ReadAll(Client(new SilentMouseChannel(), false), DeviceRole.Receiver8K, false);
        T.Eq(0, SnapshotDiff.Changed(a, b, false).Count, "silent twice: nothing changed");
        T.Eq(14, SnapshotDiff.Unverified(a, b, false).Count, "silent twice: 14 fields unverified (battery excluded)");
        T.Eq(15, SnapshotDiff.Unverified(a, b, true).Count, "silent twice: 15 with battery");
    }
}
