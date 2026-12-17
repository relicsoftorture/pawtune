using System;
using PawTune.Core;

namespace PawTune.App
{
    // Reads display text out of a snapshot. Anything not read cleanly shows as the fallback, never as a guess.
    internal static class Snap
    {
        public static byte[] Payload(IncaSnapshot s, Setting st)
        {
            if (s == null) return null;
            FieldReading f = s.Get(st);
            if (f == null || f.RawHex == null || f.Error != null) return null;
            return Compx.FromHex(f.RawHex);
        }

        public static string Text(IncaSnapshot s, Setting st, string fallback)
        {
            byte[] p = Payload(s, st);
            return p == null ? fallback : IncaReader.Format(st, p);
        }

        public static string Why(IncaSnapshot s, Setting st)
        {
            if (s == null) return "not read yet";
            FieldReading f = s.Get(st);
            if (f == null) return "not read";
            return f.Error ?? "no reply";
        }

        public static string TextOrWhy(IncaSnapshot s, Setting st)
        {
            byte[] p = Payload(s, st);
            return p == null ? Why(s, st) : IncaReader.Format(st, p);
        }

        public static string MouseFirmware(IncaSnapshot s)
        {
            byte[] p = Payload(s, Setting.MouseFirmware);
            if (p == null) return null;
            return IncaDecode.Firmware(p, false).Version;
        }
    }
}
