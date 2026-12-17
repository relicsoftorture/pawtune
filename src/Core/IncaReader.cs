using System.Collections.Generic;
using System.Globalization;

namespace PawTune.Core
{
    // Reads every allow-listed setting into a snapshot. Read-only: it only sends IncaCommands reads
    // through CompxClient, whose CommandPolicy refuses anything else.
    public static class IncaReader
    {
        public const string SkippedMouse = "skipped: mouse not answering (move or wake it)";
        public const string ProfileAssumed = "profile assumed 1";

        // Profile-scoped reads in send order. No two consecutive requests share page+command, because a
        // CompX device can hand back its previous reply on the first poll and the reply echo (status,
        // page, command) could not tell them apart. The per-button debounce reads (same command, other
        // argument) are therefore interleaved with other reads.
        static readonly Setting[] ScopedOrder =
        {
            Setting.SleepTimeout, Setting.Debounce, Setting.PollingRate, Setting.DpiStages, Setting.ActiveStage,
            Setting.AngleSnapping, Setting.LiftOff, Setting.MotionSync, Setting.RippleControl, Setting.HyperMode,
            Setting.SeparateAxes, Setting.CompetitiveMode,
            Setting.ExtDebounceLeft, Setting.ExtSensorAngle, Setting.ExtDebounceRight, Setting.ExtLightning,
            Setting.ExtDebounceMiddle, Setting.ExtWheelGuard
        };

        public static IncaSnapshot ReadAll(CompxClient c, DeviceRole role, bool extended)
        {
            IncaSnapshot snap = new IncaSnapshot();
            snap.Role = role;
            snap.TakenUtc = System.DateTime.UtcNow;
            bool mouseSilent = false;

            // Receiver firmware (t00 p00 c81) is read after Battery/ActiveProfile so it never directly follows
            // the mouse firmware read (t02 p00 c81), but it is listed first.
            snap.Fields.Add(ReadOne(c, Setting.MouseFirmware, 1, ref mouseSilent));
            snap.Fields.Add(ReadOne(c, Setting.Battery, 1, ref mouseSilent));
            FieldReading prof = ReadOne(c, Setting.ActiveProfile, 1, ref mouseSilent);
            snap.Fields.Add(prof);
            if (IncaIds.IsReceiver(role)) snap.Fields.Insert(0, ReadOne(c, Setting.ReceiverFirmware, 1, ref mouseSilent));

            byte profile = 1;
            int decoded = prof.RawHex != null ? IncaDecode.ActiveProfile(Compx.FromHex(prof.RawHex)) : -1;
            if (decoded >= 1 && decoded <= CommandPolicy.MaxProfile) profile = (byte)decoded;
            else if (!mouseSilent)
                prof.Error = (prof.Error != null ? prof.Error + "; " : "profile " + decoded + " out of range; ") + ProfileAssumed;

            foreach (Setting s in ScopedOrder)
            {
                ReadCommand cmd = IncaCommands.Get(s);
                if (cmd.Extended && !extended) continue;
                snap.Fields.Add(ReadOne(c, s, profile, ref mouseSilent));
            }
            return snap;
        }

        static FieldReading ReadOne(CompxClient c, Setting s, byte profile, ref bool mouseSilent)
        {
            ReadCommand cmd = IncaCommands.Get(s);
            FieldReading f = new FieldReading();
            f.Setting = s;
            bool toMouse = cmd.Target == IncaCommands.TargetMouse;
            if (toMouse && mouseSilent) { f.Error = SkippedMouse; return f; }
            try
            {
                byte[] p = c.Request(cmd.ToRequest(profile));
                f.RawHex = Compx.Hex(p);
                f.Value = Format(s, p);
                f.Error = Implausible(s, p);
            }
            catch (CompxException e)
            {
                // Only pending (A0) or link-down (A4) to the end means the mouse is not there. A3 means busy or
                // an unknown command: that field fails, the remaining reads still go out.
                if (e.Kind == CompxErrorKind.NoAnswer && toMouse && e.LastStatus != ReplyKind.Busy)
                {
                    mouseSilent = true;
                    f.Error = "mouse not answering (move or wake it): " + e.Message;
                }
                else f.Error = e.Message;
            }
            return f;
        }

        // The two firmware replies share page+command but have different layouts (capture, fw 0.0.0.18):
        // the receiver's carries its VID:PID 37 b0 00 10 at bytes 5-8, the mouse's ends with its PID.
        static string Implausible(Setting s, byte[] p)
        {
            bool receiverShaped = p.Length >= 9 && p[5] == 0x37 && p[6] == 0xB0;
            if (s == Setting.ReceiverFirmware && !receiverShaped)
                return "reply is not shaped like receiver firmware (possible stale reply for another request); raw kept";
            if (s == Setting.MouseFirmware && receiverShaped)
                return "reply looks like the receiver's firmware (possible stale reply for another request); raw kept";
            return null;
        }

        public static string Format(Setting s, byte[] p)
        {
            switch (s)
            {
                case Setting.ReceiverFirmware:
                {
                    FirmwareInfo fw = IncaDecode.Firmware(p, true);
                    if (fw.Version == null) return "unknown";
                    return fw.Vid < 0 ? fw.Version : fw.Version + " (" + fw.Vid.ToString("X4") + ":" + fw.Pid.ToString("X4") + ")";
                }
                case Setting.MouseFirmware:
                {
                    FirmwareInfo fw = IncaDecode.Firmware(p, false);
                    if (fw.Version == null) return "unknown";
                    return fw.Pid < 0 ? fw.Version : fw.Version + " (PID 0x" + fw.Pid.ToString("X4") + ")";
                }
                case Setting.Battery:
                {
                    BatteryInfo b = IncaDecode.Battery(p);
                    if (b.Percent < 0) return "unknown";
                    return b.Percent + "%" + (b.Charging ? " (charging)" : "");
                }
                case Setting.ActiveProfile:
                    return Int(IncaDecode.ActiveProfile(p), "");
                case Setting.SleepTimeout:
                {
                    if (p.Length < 3) return "unknown";
                    int? sec = IncaDecode.SleepSeconds(p);
                    return sec.HasValue ? sec.Value + " s" : "disabled";
                }
                case Setting.Debounce:
                    return Int(IncaDecode.DebounceMs(p), " ms");
                case Setting.PollingRate:
                {
                    if (p.Length < 2) return "unknown";
                    int? hz = IncaDecode.PollingHz(p[1]);
                    return hz.HasValue ? hz.Value + " Hz" : Unknown(p[1]);
                }
                case Setting.DpiStages:
                {
                    DpiStage[] st = IncaDecode.DpiStages(p);
                    if (st.Length == 0) return "unknown";
                    List<string> parts = new List<string>();
                    foreach (DpiStage d in st) parts.Add(d.X == d.Y ? d.X.ToString() : d.X + "x" + d.Y);
                    return string.Join(", ", parts.ToArray());
                }
                case Setting.ActiveStage:
                    return Int(IncaDecode.ActiveStage(p), "");
                case Setting.LiftOff:
                {
                    if (p.Length < 2) return "unknown";
                    double? mm = IncaDecode.LiftOffMm(p[1]);
                    return mm.HasValue ? mm.Value.ToString(CultureInfo.InvariantCulture) + " mm" : Unknown(p[1]);
                }
                case Setting.AngleSnapping:
                case Setting.MotionSync:
                case Setting.RippleControl:
                case Setting.HyperMode:
                case Setting.SeparateAxes:
                case Setting.CompetitiveMode:
                {
                    if (p.Length < 2) return "unknown";
                    bool? on = IncaDecode.Flag(p);
                    return on.HasValue ? (on.Value ? "on" : "off") : Unknown(p[1]);
                }
                default:
                    return "raw " + Compx.Hex(p); // extended reads: no verified decoder yet
            }
        }

        static string Int(int v, string unit) { return v < 0 ? "unknown" : v + unit; }

        static string Unknown(byte code) { return "unknown (0x" + code.ToString("x2") + ")"; }
    }
}
