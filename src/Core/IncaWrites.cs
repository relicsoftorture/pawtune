// The complete list of write commands PawTune may ever send (M2). Every write goes to the mouse
// (target 0x02); nothing is ever written to the receiver (target 0x00). Each opcode is the read opcode with
// bit 7 cleared (INFERRED pattern, holds for every pair in docs/research/notes/lamzu-protocol-openmouse.md §2).
// The encodings are CONFIRMED on sister CompX devices (Vancer Akitsu 8K, LunaFury). On an INCA (wired, firmware
// 0.0.0.19) AngleSnapping 01/04, PollingRate 01/00 and MotionSync 01/09 are CONFIRMED too: written, read back and
// restored (docs/research/notes/inca-first-run-wired-fw19.md). The rest are still REPORTED/INFERRED for the INCA, and
// every setting stays Experimental until the user's own unit reads it back. Page 0 command 0x00 (bootloader) and 0x0A (RF-ID rewrite) are deliberately absent.
using System.Collections.ObjectModel;

namespace PawTune.Core
{
    public sealed class WriteCommand
    {
        public readonly Setting Setting;
        public readonly byte Page, Command;
        public WriteCommand(Setting setting, byte page, byte command) { Setting = setting; Page = page; Command = command; }
    }

    public static class IncaWrites
    {
        public static readonly ReadOnlyCollection<WriteCommand> All = new ReadOnlyCollection<WriteCommand>(new WriteCommand[]
        {
            new WriteCommand(Setting.SleepTimeout, IncaCommands.PageDevice, 0x07),
            new WriteCommand(Setting.Debounce, IncaCommands.PageDevice, 0x08),
            new WriteCommand(Setting.PollingRate, IncaCommands.PageProfile, 0x00),
            new WriteCommand(Setting.DpiStages, IncaCommands.PageProfile, 0x01),
            new WriteCommand(Setting.AngleSnapping, IncaCommands.PageProfile, 0x04),
            new WriteCommand(Setting.LiftOff, IncaCommands.PageProfile, 0x08),
            new WriteCommand(Setting.MotionSync, IncaCommands.PageProfile, 0x09),
            new WriteCommand(Setting.RippleControl, IncaCommands.PageProfile, 0x0a),
            new WriteCommand(Setting.HyperMode, IncaCommands.PageProfile, 0x0b),
            new WriteCommand(Setting.CompetitiveMode, IncaCommands.PageProfile, 0x13),
        });

        public static WriteCommand Get(Setting s)
        {
            foreach (WriteCommand w in All) if (w.Setting == s) return w;
            return null;
        }

        public static WriteCommand Find(byte page, byte command)
        {
            foreach (WriteCommand w in All) if (w.Page == page && w.Command == command) return w;
            return null;
        }

        public static bool IsFlag(Setting s)
        {
            return s == Setting.AngleSnapping || s == Setting.MotionSync || s == Setting.RippleControl
                || s == Setting.HyperMode || s == Setting.CompetitiveMode;
        }

        // args = [profile, values...]. reason is null when the arguments are acceptable for this connection.
        public static bool Validate(DeviceRole role, Setting s, byte[] args, out string reason)
        {
            if (IncaIds.IsBootloader(role) || role == DeviceRole.Unknown) { reason = "no writes to " + role; return false; }
            if (Get(s) == null) { reason = s + " has no write command"; return false; }
            if (args == null || args.Length < 2) { reason = "write arguments too short"; return false; }
            if (args[0] < 1 || args[0] > CommandPolicy.MaxProfile) { reason = "profile " + args[0] + " is not 1.." + CommandPolicy.MaxProfile; return false; }

            if (IsFlag(s))
            {
                if (args.Length != 2 || args[1] > 1) { reason = s + " takes one value, 0 or 1"; return false; }
                reason = null; return true;
            }
            switch (s)
            {
                case Setting.SleepTimeout:
                    {
                        if (args.Length != 3) { reason = "sleep timeout takes two value bytes"; return false; }
                        int secs = (args[1] << 8) | args[2];
                        if (secs < 10 || secs > 1800) { reason = "sleep timeout " + secs + " s is outside 10..1800"; return false; }
                        reason = null; return true;
                    }
                case Setting.Debounce:
                    if (args.Length != 2 || args[1] > 15) { reason = "debounce must be 0..15 ms"; return false; }
                    reason = null; return true;
                case Setting.PollingRate:
                    if (args.Length != 2 || !RateTable.IsCode(role, args[1])) { reason = "polling code 0x" + (args.Length > 1 ? args[1].ToString("x2") : "??") + " does not belong to " + role; return false; }
                    reason = null; return true;
                case Setting.LiftOff:
                    if (args.Length != 2 || (args[1] != 0x87 && args[1] != 0x01 && args[1] != 0x02)) { reason = "lift-off code must be 0x87, 0x01 or 0x02"; return false; }
                    reason = null; return true;
                case Setting.DpiStages:
                    {
                        int n = args[1];
                        if (n < 1 || n > IncaCommands.MaxDpiStages) { reason = "stage count must be 1.." + IncaCommands.MaxDpiStages; return false; }
                        if (args.Length != 2 + 4 * n) { reason = "DPI table length does not match its stage count"; return false; }
                        for (int i = 0; i < n; i++)
                        {
                            int x = (args[2 + i * 4] << 8) | args[3 + i * 4];
                            int y = (args[4 + i * 4] << 8) | args[5 + i * 4];
                            if (x != y) { reason = "stage " + (i + 1) + " has different X and Y (not supported)"; return false; }
                            if (x < 50 || x > 30000 || x % 50 != 0) { reason = "stage " + (i + 1) + " DPI " + x + " must be 50..30000 in steps of 50"; return false; }
                        }
                        reason = null; return true;
                    }
            }
            reason = s + " has no validator"; return false;
        }
    }
}
