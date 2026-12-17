using System;

namespace PawTune.Core
{
    // Decoders for INCA CompX reply payloads. Layouts from the published INCA capture
    // (docs/research/notes/lamzu-protocol-openmouse.md section 2). Every method tolerates a
    // short or unexpected payload by returning null / -1 instead of throwing, because a newer
    // firmware (the user's 0.0.0.19) may differ from the documented 0.0.0.18.
    public sealed class FirmwareInfo
    {
        public string Version; // "0.0.0.18"; null if the payload is too short
        public int Vid = -1;   // receiver replies only
        public int Pid = -1;
    }

    public sealed class BatteryInfo
    {
        public bool Charging;
        public int Percent = -1;
    }

    public struct DpiStage
    {
        public int X;
        public int Y;
    }

    public enum RateFamily { OneK, EightK, Shared }

    public static class IncaDecode
    {
        public static FirmwareInfo Firmware(byte[] p, bool receiver)
        {
            FirmwareInfo f = new FirmwareInfo();
            if (p == null || p.Length < 4) return f;
            f.Version = p[0] + "." + p[1] + "." + p[2] + "." + p[3];
            if (receiver)
            {
                if (p.Length >= 9)
                {
                    f.Vid = U16(p, 5);
                    f.Pid = U16(p, 7);
                }
            }
            else if (p.Length >= 6)
            {
                f.Pid = U16(p, 4);
            }
            return f;
        }

        public static BatteryInfo Battery(byte[] p)
        {
            BatteryInfo b = new BatteryInfo();
            if (p == null || p.Length < 2) return b;
            b.Charging = p[0] != 0;
            b.Percent = p[1];
            return b;
        }

        public static int ActiveProfile(byte[] p)
        {
            return p != null && p.Length >= 1 ? p[0] : -1;
        }

        public static int? SleepSeconds(byte[] p)
        {
            if (p == null || p.Length < 3) return null;
            int s = U16(p, 1);
            if (s == 0 || s >= 0xFF00) return null;
            return s;
        }

        public static int DebounceMs(byte[] p)
        {
            return p != null && p.Length >= 2 ? p[1] : -1;
        }

        public static int? PollingHz(byte code)
        {
            switch (code)
            {
                case 0x08: return 125;
                case 0x04: return 250;
                case 0x02: return 500;
                case 0x01: return 1000;
                case 0x10: return 1000;
                case 0x20: return 2000;
                case 0x40: return 4000;
                case 0x80: return 8000;
                default: return null;
            }
        }

        // Only meaningful for codes PollingHz knows; 0x02 (500 Hz) is valid in both families.
        public static RateFamily FamilyOf(byte code)
        {
            if (code == 0x02) return RateFamily.Shared;
            if (code >= 0x10) return RateFamily.EightK;
            return RateFamily.OneK;
        }

        // Payload: [profile, count, then count x (X hi, X lo, Y hi, Y lo)]. Only complete stages are returned.
        public static DpiStage[] DpiStages(byte[] p)
        {
            if (p == null || p.Length < 2) return new DpiStage[0];
            int n = Math.Min(p[1], (p.Length - 2) / 4);
            DpiStage[] stages = new DpiStage[n];
            for (int i = 0; i < n; i++)
            {
                stages[i].X = U16(p, 2 + i * 4);
                stages[i].Y = U16(p, 4 + i * 4);
            }
            return stages;
        }

        public static int ActiveStage(byte[] p)
        {
            return p != null && p.Length >= 2 ? p[1] : -1;
        }

        // The DPI (X) of the active stage, or null when the two replies don't say. The stage number the mouse
        // reports is 1-based ("01 02" = stage 2; CONFIRMED in docs/research/notes/lamzu-protocol-openmouse.md section 2).
        public static int? ActiveDpi(byte[] stagesPayload, byte[] activePayload)
        {
            if (stagesPayload == null || activePayload == null) return null;
            DpiStage[] stages = DpiStages(stagesPayload);
            int n = ActiveStage(activePayload);
            if (n < 1 || n > stages.Length) return null;
            return stages[n - 1].X;
        }

        public static bool? Flag(byte[] p)
        {
            if (p == null || p.Length < 2) return null;
            if (p[1] == 0) return false;
            if (p[1] == 1) return true;
            return null;
        }

        // Bit 7 set: value is in tenths of a millimetre (0x87 = 0.7 mm). Otherwise whole millimetres.
        public static double? LiftOffMm(byte code)
        {
            int v = code & 0x7F;
            if (v == 0) return null;
            return (code & 0x80) != 0 ? v / 10.0 : v;
        }

        static int U16(byte[] p, int i)
        {
            return (p[i] << 8) | p[i + 1];
        }
    }
}
