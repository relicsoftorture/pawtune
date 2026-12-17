// Loads a snapshot written by IncaSnapshot.ToJson() (the stock snapshot on disk, backups).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PawTune.Core
{
    public static class SnapshotIo
    {
        public static bool TryParse(string json, out IncaSnapshot snap, out string error)
        {
            snap = null;
            object root;
            if (!JsonParse.TryParse(json, out root, out error)) { error = "not valid JSON: " + error; return false; }
            Dictionary<string, object> o = root as Dictionary<string, object>;
            if (o == null) { error = "snapshot must be a JSON object"; return false; }

            DeviceRole role;
            string roleText = Text(o, "role");
            if (roleText == null || !Enum.TryParse(roleText, out role) || !Enum.IsDefined(typeof(DeviceRole), role))
            { error = "unknown role: " + (roleText ?? "(missing)"); return false; }

            List<object> fields = Get(o, "fields") as List<object>;
            if (fields == null) { error = "snapshot has no fields list"; return false; }

            IncaSnapshot result = new IncaSnapshot();
            result.Role = role;
            DateTime taken;
            string takenText = Text(o, "takenUtc");
            if (takenText != null && DateTime.TryParse(takenText, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out taken)) result.TakenUtc = taken;

            foreach (object item in fields)
            {
                Dictionary<string, object> f = item as Dictionary<string, object>;
                if (f == null) { error = "a field entry is not an object"; return false; }
                string name = Text(f, "setting");
                Setting setting;
                if (name == null || !Enum.TryParse(name, out setting) || !Enum.IsDefined(typeof(Setting), setting))
                { error = "unknown setting: " + (name ?? "(missing)"); return false; }
                FieldReading r = new FieldReading();
                r.Setting = setting;
                r.RawHex = Text(f, "raw");
                if (r.RawHex != null)
                {
                    try { Compx.FromHex(r.RawHex); }
                    catch (FormatException) { error = "the raw value of " + setting + " is not hex"; return false; }
                }
                r.Value = Text(f, "value");
                r.Error = Text(f, "error");
                result.Fields.Add(r);
            }
            snap = result;
            error = null;
            return true;
        }

        static object Get(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) ? v : null;
        }

        static string Text(Dictionary<string, object> o, string key) { return Get(o, key) as string; }
    }
}
