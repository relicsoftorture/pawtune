// Which (setting, connection, firmware) combinations have passed the self-test on THIS PC's mouse.
// verified.json is the only thing that lifts a setting from Experimental. A missing or corrupt file means
// nothing is verified; a failed save is reported, never thrown.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PawTune.Core
{
    public sealed class VerifiedStore
    {
        readonly string path;
        public VerifiedStore(string path) { this.path = path; }
        public string Path { get { return path; } }

        public bool IsVerified(Setting s, DeviceRole role, string firmware)
        {
            if (string.IsNullOrEmpty(firmware)) return false;
            foreach (string[] e in Load())
                if (e[0] == s.ToString() && e[1] == role.ToString() && e[2] == firmware) return true;
            return false;
        }

        public bool Record(Setting s, DeviceRole role, string firmware, out string message)
        {
            if (string.IsNullOrEmpty(firmware)) { message = "Not recorded: the firmware version is unknown."; return false; }
            try
            {
                List<string[]> entries = Load();
                bool present = false;
                foreach (string[] e in entries)
                    if (e[0] == s.ToString() && e[1] == role.ToString() && e[2] == firmware) { present = true; break; }
                if (!present)
                    entries.Add(new string[] { s.ToString(), role.ToString(), firmware, DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) });
                List<string> rows = new List<string>();
                foreach (string[] e in entries)
                    rows.Add(Json.Obj("setting", Json.Str(e[0]), "role", Json.Str(e[1]), "firmware", Json.Str(e[2]), "utc", Json.Str(e[3])));
                AtomicFile.WriteAll(path, Json.Obj("entries", Json.Arr(rows)) + "\n");
                message = "Recorded " + s + " as verified on " + role + " firmware " + firmware + ".";
                return true;
            }
            catch (Exception ex)
            {
                message = "Could not save the verification record (" + ex.Message + "). The setting stays Experimental.";
                return false;
            }
        }

        // [setting, role, firmware, utc] per entry; empty when the file is missing or unreadable.
        List<string[]> Load()
        {
            List<string[]> list = new List<string[]>();
            try
            {
                if (!System.IO.File.Exists(path)) return list;
                object v; string err;
                if (!JsonParse.TryParse(System.IO.File.ReadAllText(path), out v, out err)) return list;
                Dictionary<string, object> o = v as Dictionary<string, object>;
                object arr;
                List<object> items = o != null && o.TryGetValue("entries", out arr) ? arr as List<object> : null;
                if (items == null) return list;
                foreach (object item in items)
                {
                    Dictionary<string, object> e = item as Dictionary<string, object>;
                    if (e == null) continue;
                    string a = Text(e, "setting"), b = Text(e, "role"), c = Text(e, "firmware"), d = Text(e, "utc");
                    if (a != null && b != null && c != null) list.Add(new string[] { a, b, c, d ?? "" });
                }
            }
            catch (Exception) { return new List<string[]>(); }
            return list;
        }

        static string Text(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) ? v as string : null;
        }
    }
}
