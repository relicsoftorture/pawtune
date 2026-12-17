using System.Collections.Generic;

namespace PawTune.Core
{
    public sealed class ProbeTarget
    {
        public DeviceRole Role;
        public HidInterfaceInfo Config; // null when this target must not or cannot be talked to
        public string Problem;          // null when OK
    }

    // Decides which HID interface, if any, the probe may open per INCA role. Only the vendor
    // config collection (usage page 0xFFFF, usage 0, 65-byte feature report) is ever chosen, and
    // never for a bootloader or an unrecognised product ID.
    public static class ProbePlan
    {
        public const string BootloaderProblem = "Bootloader mode detected. PawTune sends nothing; finish or retry the update with LAMZU's official updater.";
        public const string NoConfigProblem = "Config interface (MI_02, usage page 0xFFFF) not found.";
        public const string UnknownProblem = "LAMZU device with an unrecognised product ID. PawTune sends nothing to it.";

        public static List<ProbeTarget> Select(IList<HidInterfaceInfo> all)
        {
            Dictionary<DeviceRole, ProbeTarget> byRole = new Dictionary<DeviceRole, ProbeTarget>();
            foreach (HidInterfaceInfo h in all)
            {
                if (h == null || h.Vid != IncaIds.Vid) continue;
                DeviceRole role = IncaIds.RoleOf(h.Vid, h.Pid);
                ProbeTarget t;
                if (!byRole.TryGetValue(role, out t))
                {
                    t = new ProbeTarget();
                    t.Role = role;
                    byRole[role] = t;
                }
                if (t.Config == null && IsConfig(h) && role != DeviceRole.Unknown && !IncaIds.IsBootloader(role))
                    t.Config = h;
            }

            List<ProbeTarget> result = new List<ProbeTarget>();
            foreach (DeviceRole role in new DeviceRole[] { DeviceRole.Wired, DeviceRole.Receiver8K, DeviceRole.Receiver1K,
                DeviceRole.MouseBootloader, DeviceRole.ReceiverBootloader, DeviceRole.Unknown })
            {
                ProbeTarget t;
                if (!byRole.TryGetValue(role, out t)) continue;
                if (IncaIds.IsBootloader(role)) t.Problem = BootloaderProblem;
                else if (role == DeviceRole.Unknown) t.Problem = UnknownProblem;
                else if (t.Config == null) t.Problem = NoConfigProblem;
                result.Add(t);
            }
            return result;
        }

        // Role of a device from its path, e.g. a Raw Input device name "\\?\HID#VID_37B0&PID_0009&MI_00#...".
        public static DeviceRole RoleOfDevicePath(string path)
        {
            int vid, pid;
            return HidInterfaceInfo.TryParseVidPid(path, out vid, out pid) ? IncaIds.RoleOf(vid, pid) : DeviceRole.Unknown;
        }

        // The connection that actually reaches the mouse: a receiver whose mouse answered, else any
        // connection whose mouse answered, else a receiver, else the first. Wireless is the priority.
        public static IncaSnapshot PreferredForMouse(IList<IncaSnapshot> snapshots)
        {
            IncaSnapshot anyAnswered = null, anyReceiver = null;
            foreach (IncaSnapshot s in snapshots)
            {
                FieldReading fw = s.Get(Setting.MouseFirmware);
                bool answered = fw != null && fw.RawHex != null;
                bool receiver = IncaIds.IsReceiver(s.Role);
                if (answered && receiver) return s;
                if (answered && anyAnswered == null) anyAnswered = s;
                if (receiver && anyReceiver == null) anyReceiver = s;
            }
            if (anyAnswered != null) return anyAnswered;
            if (anyReceiver != null) return anyReceiver;
            return snapshots.Count > 0 ? snapshots[0] : null;
        }

        public static bool IsConfig(HidInterfaceInfo h)
        {
            return h.UsagePage == 0xFFFF && h.Usage == 0x0000 && h.FeatureReportLength == 65;
        }
    }
}
