using System;
using System.Collections.Generic;
using System.Globalization;

namespace PawTune.Core
{
    public sealed class FieldReading
    {
        public Setting Setting;
        public string RawHex;  // reply payload as hex; null when the read failed
        public string Value;   // decoded, human-readable; null when the read failed
        public string Error;   // why the read failed or was skipped; may also carry a note
    }

    public sealed class IncaSnapshot
    {
        public DeviceRole Role;
        public DateTime TakenUtc;
        public readonly List<FieldReading> Fields = new List<FieldReading>();

        public FieldReading Get(Setting s)
        {
            foreach (FieldReading f in Fields) if (f.Setting == s) return f;
            return null;
        }

        public string ToJson()
        {
            List<string> fields = new List<string>();
            foreach (FieldReading f in Fields)
                fields.Add(Json.Obj("setting", Json.Str(f.Setting.ToString()), "raw", Json.Str(f.RawHex),
                    "value", Json.Str(f.Value), "error", Json.Str(f.Error)));
            return Json.Obj(
                "role", Json.Str(Role.ToString()),
                "takenUtc", Json.Str(TakenUtc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)),
                "fields", Json.Arr(fields));
        }
    }

    // Compares two snapshots by raw reply bytes. A field read on one side but not the other is a
    // difference too ("(unread)"): we cannot claim a setting is unchanged without reading it.
    public static class SnapshotDiff
    {
        public static List<string> Compare(IncaSnapshot a, IncaSnapshot b, bool includeBattery)
        {
            List<string> lines = new List<string>();
            if (a.Role != b.Role) lines.Add("Role: " + a.Role + " -> " + b.Role);
            foreach (Setting s in Order(a, b))
            {
                if (s == Setting.Battery && !includeBattery) continue;
                FieldReading fa = a.Get(s), fb = b.Get(s);
                string ra = Raw(fa), rb = Raw(fb);
                if (ra == rb) continue;
                lines.Add(s + ": " + ra + " -> " + rb + " (" + Shown(fa) + " -> " + Shown(fb) + ")");
            }
            return lines;
        }

        // Settings read on both sides whose raw bytes differ: a real change.
        public static List<string> Changed(IncaSnapshot a, IncaSnapshot b, bool includeBattery)
        {
            List<string> lines = new List<string>();
            foreach (Setting s in Order(a, b))
            {
                if (s == Setting.Battery && !includeBattery) continue;
                FieldReading fa = a.Get(s), fb = b.Get(s);
                if (fa == null || fb == null || fa.RawHex == null || fb.RawHex == null || fa.RawHex == fb.RawHex) continue;
                lines.Add(s + ": " + fa.RawHex + " -> " + fb.RawHex + " (" + Shown(fa) + " -> " + Shown(fb) + ")");
            }
            return lines;
        }

        // Settings that could not be read on either side: "unchanged" cannot be claimed for them.
        public static List<Setting> Unverified(IncaSnapshot a, IncaSnapshot b, bool includeBattery)
        {
            List<Setting> list = new List<Setting>();
            foreach (Setting s in Order(a, b))
            {
                if (s == Setting.Battery && !includeBattery) continue;
                FieldReading fa = a.Get(s), fb = b.Get(s);
                if (fa == null || fb == null || fa.RawHex == null || fb.RawHex == null) list.Add(s);
            }
            return list;
        }

        static List<Setting> Order(IncaSnapshot a, IncaSnapshot b)
        {
            List<Setting> order = new List<Setting>();
            foreach (FieldReading f in a.Fields) if (!order.Contains(f.Setting)) order.Add(f.Setting);
            foreach (FieldReading f in b.Fields) if (!order.Contains(f.Setting)) order.Add(f.Setting);
            return order;
        }

        static string Raw(FieldReading f)
        {
            if (f == null) return "(absent)";
            return f.RawHex ?? "(unread)";
        }

        static string Shown(FieldReading f)
        {
            if (f == null) return "absent";
            if (f.Value != null) return f.Value;
            return f.Error ?? "unread";
        }
    }
}
