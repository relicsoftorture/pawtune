// A software INCA: answers CompX reads and writes from an in-memory settings table, with switchable faults.
// Used by the tests (pipeline, gate, controller, benchmarks) and by `PawTune.exe --demo`. Defaults follow the
// published INCA capture; the firmware reads 0.0.0.19 like the user's unit. It models only profile 1.
// It is NOT evidence about the real device: it encodes what the documentation says the protocol does.
using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    public sealed class SimulatedInca : IFeatureChannel
    {
        sealed class Pending
        {
            public byte Status, Target, Page, Command;
            public byte[] Payload = new byte[0];
            public int PollsLeft;
            public bool NeverAck;
        }

        readonly Dictionary<Setting, byte[]> state = new Dictionary<Setting, byte[]>();
        readonly List<KeyValuePair<Setting, Setting>> sideEffects = new List<KeyValuePair<Setting, Setting>>();
        readonly List<string> wireLog = new List<string>();
        Pending pending;
        int setFeatureCalls;

        public readonly DeviceRole Role;

        // Faults and knobs.
        public int PendingPolls;                 // A0 polls before every reply
        public bool IgnoreWrites;                // acknowledge but keep the old value
        public readonly HashSet<Setting> IgnoredSettings = new HashSet<Setting>();     // same, for these settings only
        public readonly HashSet<Setting> WrongValueSettings = new HashSet<Setting>();  // store last byte + 1
        public int ClampDebounceTo = -1;         // debounce values above this are stored as this
        public bool DropAckButStore;             // store the write, never acknowledge it
        public bool LinkDown;                    // every poll answers A4
        public bool Busy;                        // every poll answers A3
        public int FailTransportAfter = -1;      // SetFeature/GetFeature fail after this many requests

        // Sister-firmware (extended) reads. Off by default: the INCA's answer to these is not known, so the
        // simulator says "unsupported" (A2) unless a test or demo configures an answer.
        public readonly Dictionary<Setting, byte[]> ExtendedAnswers = new Dictionary<Setting, byte[]>();
        public readonly Dictionary<Setting, byte> ExtendedStatuses = new Dictionary<Setting, byte>();   // answer with this status instead
        // A firmware whose "read" writes: answering the extended read also overwrites another setting.
        public readonly Dictionary<Setting, KeyValuePair<Setting, byte[]>> ExtendedMutations = new Dictionary<Setting, KeyValuePair<Setting, byte[]>>();
        public readonly List<Setting> ExtendedSeen = new List<Setting>();   // every extended read that reached the device

        public int Writes;
        public List<string> WireLog { get { return wireLog; } }

        public SimulatedInca(DeviceRole role)
        {
            Role = role;
            state[Setting.MouseFirmware] = Compx.FromHex("00 00 00 13 00 09");
            state[Setting.ReceiverFirmware] = Compx.FromHex("00 00 00 13 00 37 b0 00 10");
            state[Setting.Battery] = Compx.FromHex(role == DeviceRole.Wired ? "01 64" : "00 64");
            state[Setting.ActiveProfile] = Compx.FromHex("01");
            state[Setting.SleepTimeout] = Compx.FromHex("01 00 3c");
            state[Setting.Debounce] = Compx.FromHex("01 00");
            state[Setting.PollingRate] = Compx.FromHex(role == DeviceRole.Receiver8K ? "01 40" : "01 01");
            state[Setting.DpiStages] = Compx.FromHex("01 05 01 90 01 90 07 d0 07 d0 06 40 06 40 0c 80 0c 80 19 00 19 00");
            state[Setting.ActiveStage] = Compx.FromHex("01 02");
            state[Setting.AngleSnapping] = Compx.FromHex("01 00");
            state[Setting.LiftOff] = Compx.FromHex("01 01");
            state[Setting.MotionSync] = Compx.FromHex("01 00");
            state[Setting.RippleControl] = Compx.FromHex("01 00");
            state[Setting.HyperMode] = Compx.FromHex("01 00");
            state[Setting.SeparateAxes] = Compx.FromHex("01 00");
            state[Setting.CompetitiveMode] = Compx.FromHex("01 00");
        }

        public byte[] Get(Setting s)
        {
            byte[] v;
            return state.TryGetValue(s, out v) ? (byte[])v.Clone() : null;
        }

        public void Set(Setting s, byte[] payload) { state[s] = (byte[])payload.Clone(); }

        // Writing `trigger` also flips the last byte of `changed` (a firmware that couples two settings).
        public void AddSideEffect(Setting trigger, Setting changed)
        {
            sideEffects.Add(new KeyValuePair<Setting, Setting>(trigger, changed));
        }

        public bool SetFeature(byte[] buffer65)
        {
            if (buffer65 == null || buffer65.Length != Compx.BufferLength || buffer65[0] != 0) return false;
            setFeatureCalls++;
            if (FailTransportAfter >= 0 && setFeatureCalls > FailTransportAfter) return false;

            byte target = buffer65[3], length = buffer65[4], page = buffer65[5], command = buffer65[6];
            wireLog.Add("t" + target.ToString("x2") + " p" + page.ToString("x2") + " c" + command.ToString("x2") + " len " + length.ToString("x2"));
            Pending p = new Pending();
            p.Target = target; p.Page = page; p.Command = command;
            p.PollsLeft = PendingPolls;
            pending = p;

            if (command >= 0x80) { PrepareRead(p, target, FindExtended(buffer65)); return true; }

            Writes++;
            if (LinkDown) { p.Status = Compx.StatusLinkDown; return true; }
            if (Busy) { p.Status = Compx.StatusBusy; return true; }
            WriteCommand w = IncaWrites.Find(page, command);
            if (w == null) { p.Status = Compx.StatusUnsupported; return true; }
            int n = Math.Min((int)length, Compx.MaxPayload);
            byte[] args = new byte[n];
            Array.Copy(buffer65, 7, args, 0, n);
            Store(w.Setting, args);
            p.Status = Compx.StatusOk;
            p.Payload = args;
            p.NeverAck = DropAckButStore;
            return true;
        }

        void PrepareRead(Pending p, byte target, Setting? extended)
        {
            if (extended != null) ExtendedSeen.Add(extended.Value);
            if (LinkDown) { p.Status = Compx.StatusLinkDown; return; }
            if (Busy) { p.Status = Compx.StatusBusy; return; }
            if (extended != null) { PrepareExtended(p, extended.Value); return; }
            Setting? s = FindReadSetting(target, p.Page, p.Command);
            byte[] payload;
            if (s == null || !state.TryGetValue(s.Value, out payload)) { p.Status = Compx.StatusUnsupported; return; }
            p.Status = Compx.StatusOk;
            p.Payload = (byte[])payload.Clone();
        }

        void PrepareExtended(Pending p, Setting s)
        {
            byte status;
            if (ExtendedStatuses.TryGetValue(s, out status)) { p.Status = status; return; }
            byte[] payload;
            if (!ExtendedAnswers.TryGetValue(s, out payload)) { p.Status = Compx.StatusUnsupported; return; }
            p.Status = Compx.StatusOk;
            p.Payload = (byte[])payload.Clone();
            KeyValuePair<Setting, byte[]> bad;
            if (ExtendedMutations.TryGetValue(s, out bad)) state[bad.Key] = (byte[])bad.Value.Clone();
        }

        // The extended read this request is, if any: same target, page, command and arguments (profile first).
        static Setting? FindExtended(byte[] buffer65)
        {
            byte target = buffer65[3], page = buffer65[5], command = buffer65[6];
            foreach (ReadCommand c in IncaCommands.All)
            {
                if (!c.Extended || c.Target != target || c.Page != page || c.Command != command) continue;
                bool same = true;
                for (int i = 0; i < c.ExtraArgs.Length; i++)
                    if (buffer65[8 + i] != c.ExtraArgs[i]) same = false;
                if (same) return c.Setting;
            }
            return null;
        }

        static Setting? FindReadSetting(byte target, byte page, byte command)
        {
            foreach (ReadCommand c in IncaCommands.All)
            {
                if (c.Extended || c.Page != page || c.Command != command) continue;
                bool firmware = c.Setting == Setting.MouseFirmware || c.Setting == Setting.ReceiverFirmware;
                if (firmware && c.Target != target) continue;
                return c.Setting;
            }
            return null;
        }

        void Store(Setting s, byte[] args)
        {
            if (IgnoreWrites || IgnoredSettings.Contains(s)) return;
            byte[] stored = (byte[])args.Clone();
            if (s == Setting.Debounce && ClampDebounceTo >= 0 && stored.Length >= 2 && stored[1] > ClampDebounceTo)
                stored[1] = (byte)ClampDebounceTo;
            if (WrongValueSettings.Contains(s) && stored.Length >= 2) stored[stored.Length - 1]++;
            state[s] = stored;
            foreach (KeyValuePair<Setting, Setting> e in sideEffects)
            {
                if (e.Key != s) continue;
                byte[] other;
                if (state.TryGetValue(e.Value, out other) && other.Length >= 1) other[other.Length - 1] ^= 1;
            }
        }

        public bool GetFeature(byte[] buffer65)
        {
            if (buffer65 == null || buffer65.Length != Compx.BufferLength) return false;
            if (FailTransportAfter >= 0 && setFeatureCalls > FailTransportAfter) return false;
            if (pending == null || pending.NeverAck) { buffer65[1] = Compx.StatusPending; return true; }
            if (pending.PollsLeft > 0) { pending.PollsLeft--; buffer65[1] = Compx.StatusPending; return true; }
            buffer65[1] = pending.Status;
            buffer65[3] = pending.Target;
            buffer65[5] = pending.Page;
            buffer65[6] = pending.Command;
            if (pending.Status == Compx.StatusOk)
            {
                buffer65[4] = (byte)pending.Payload.Length;
                Array.Copy(pending.Payload, 0, buffer65, 7, pending.Payload.Length);
            }
            return true;
        }
    }
}
