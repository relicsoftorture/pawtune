using System;
using System.Globalization;

namespace PawTune.Core
{
    // One HID collection as Windows enumerates it (filled by src/Win/HidEnumerator).
    public sealed class HidInterfaceInfo
    {
        public string Path, Product;
        public int Vid, Pid, UsagePage, Usage, FeatureReportLength, InputReportLength;

        // "&mi_02" in the device path -> 2 (hex digits, case-insensitive); -1 when absent.
        public static int InterfaceNumber(string path) { return HexAfter(path, "&mi_"); }

        // "&col04" in the device path -> 4; -1 when absent.
        public static int CollectionNumber(string path) { return HexAfter(path, "&col"); }

        static int HexAfter(string path, string marker)
        {
            if (path == null) return -1;
            int i = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (i < 0 || i + marker.Length + 2 > path.Length) return -1;
            int v;
            return int.TryParse(path.Substring(i + marker.Length, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) ? v : -1;
        }
    }
}
