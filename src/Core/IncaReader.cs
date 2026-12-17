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

        public static IncaSnapshot ReadAll(CompxClient c, DeviceRole role, bool extended)
        {
            IncaSnapshot snap = new IncaSnapshot();
            snap.Role = role;
            snap.TakenUtc = System.DateTime.UtcNow;
            bool mouseSilent = false;

            if (IncaIds.IsReceiver(role)) snap.Fields.Add(ReadOne(c, Setting.ReceiverFirmware, 1, ref mouseSilent));
            snap.Fields.Add(ReadOne(c, Setting.MouseFirmware, 1, ref mouseSilent));
            snap.Fields.Add(ReadOne(c, Setting.Battery, 1, ref mouseSilent));
            FieldReading prof = ReadOne(c, Setting.ActiveProfile, 1, ref mouseSilent);
            snap.Fields.Add(prof);

            byte profile = 1;
            int decoded = prof.RawHex != null ? IncaDecode.ActiveProfile(Bytes(prof.RawHex)) : -1;
            if (decoded >= 1 && decoded <= CommandPolicy.MaxProfile) profile = (byte)decoded;
            else if (!mouseSilent)
                prof.Error = (prof.Error != null ? prof.Error + "; " : "profile " + decoded + " out of range; ") + ProfileAssumed;

            foreach (ReadCommand cmd in IncaCommands.All)
            {
                if (!cmd.ProfileScoped || (cmd.Extended && !extended)) continue;
                snap.Fields.Add(ReadOne(c, cmd.Setting, profile, ref mouseSilent));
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
            }
            catch (CompxException e)
            {
                if (e.Kind == CompxErrorKind.NoAnswer && toMouse)
                {
                    mouseSilent = true;
                    f.Error = "mouse not answering (move or wake it): " + e.Message;
                }
                else f.Error = e.Message;
            }
            return f;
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

        static byte[] Bytes(string hex)
        {
            if (hex.Length == 0) return new byte[0];
            string[] parts = hex.Split(' ');
            byte[] b = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++) b[i] = byte.Parse(parts[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return b;
        }
    }
}
