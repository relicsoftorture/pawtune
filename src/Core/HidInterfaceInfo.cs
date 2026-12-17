using System;
using System.Globalization;

namespace PawTune.Core
{
    // One HID collection as Windows enumerates it (filled by src/Win/HidEnumerator).
    public sealed class HidInterfaceInfo
    {
        public string Path, Product;
        public int Vid, Pid, UsagePage, Usage, FeatureReportLength, InputReportLength;

        public string ToJson()
        {
            return Json.Obj("path", Json.Str(Path), "product", Json.Str(Product),
                "vid", Json.Str("0x" + Vid.ToString("x4")), "pid", Json.Str("0x" + Pid.ToString("x4")),
                "usagePage", Json.Str("0x" + UsagePage.ToString("x4")), "usage", Json.Str("0x" + Usage.ToString("x4")),
                "featureReportLength", FeatureReportLength.ToString(CultureInfo.InvariantCulture),
                "inputReportLength", InputReportLength.ToString(CultureInfo.InvariantCulture));
        }

        // "&mi_02" in the device path -> 2 (hex digits, case-insensitive); -1 when absent.
        public static int InterfaceNumber(string path) { return HexAfter(path, "&mi_"); }

        // "&col04" in the device path -> 4; -1 when absent.
        public static int CollectionNumber(string path) { return HexAfter(path, "&col"); }

        // "vid_37b0&pid_000a" in the device path. Lets the enumerator identify a device without opening it.
        public static bool TryParseVidPid(string path, out int vid, out int pid)
        {
            vid = HexAfter(path, "vid_", 4);
            pid = HexAfter(path, "pid_", 4);
            return vid >= 0 && pid >= 0;
        }

        static int HexAfter(string path, string marker) { return HexAfter(path, marker, 2); }

        static int HexAfter(string path, string marker, int digits)
        {
            if (path == null) return -1;
            int i = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (i < 0 || i + marker.Length + digits > path.Length) return -1;
            int v;
            return int.TryParse(path.Substring(i + marker.Length, digits), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) ? v : -1;
        }
    }
}
