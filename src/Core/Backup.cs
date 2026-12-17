using System;
using System.Collections.Generic;
using System.Globalization;

namespace PawTune.Core
{
    // One JSON file holding what the user may want to carry to another PC or keep before experimenting:
    // the current reading, the stock snapshot (the way back) and the saved profiles.
    // Importing only ever yields profiles and a stock snapshot as data; nothing here touches the mouse.
    public static class BackupBundle
    {
        public const string Format = "pawtune-backup-1";

        public static string Build(IncaSnapshot current, IncaSnapshot stock, IList<SettingProfile> profiles)
        {
            List<string> ps = new List<string>();
            if (profiles != null) foreach (SettingProfile p in profiles) ps.Add(ProfileStore.ToJson(p));
            return Json.Obj(
                "format", Json.Str(Format),
                "createdUtc", Json.Str(DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
                "current", current == null ? "null" : current.ToJson(),
                "stock", stock == null ? "null" : stock.ToJson(),
                "profiles", Json.Arr(ps)) + "\n";
        }

        // false only when the file is not a PawTune backup at all (`problems` says why). Individual profiles
        // that are invalid are skipped and listed in `problems` while the rest are returned.
        public static bool TryParse(string json, out List<SettingProfile> profiles, out IncaSnapshot stock, out List<string> problems)
        {
            profiles = new List<SettingProfile>();
            stock = null;
            problems = new List<string>();
            object root; string err;
            if (!JsonParse.TryParse(json, out root, out err)) { problems.Add("not valid JSON (" + err + ")"); return false; }
            Dictionary<string, object> o = root as Dictionary<string, object>;
            object fmt;
            if (o == null || !o.TryGetValue("format", out fmt) || !(fmt is string) || (string)fmt != Format)
            { problems.Add("this is not a PawTune backup (wrong or missing format tag)"); return false; }

            object stockObj;
            if (o.TryGetValue("stock", out stockObj) && stockObj != null)
            {
                IncaSnapshot s; string why;
                string text = Rebuild(stockObj);
                if (text != null && SnapshotIo.TryParse(text, out s, out why)) stock = s;
                else problems.Add("the stock snapshot in the backup could not be read");
            }

            object list;
            if (o.TryGetValue("profiles", out list) && list is List<object>)
            {
                int i = 0;
                foreach (object item in (List<object>)list)
                {
                    SettingProfile p; string why;
                    if (ProfileStore.TryParseProfile(item, out p, out why)) profiles.Add(p);
                    else problems.Add("profile " + (i + 1) + " skipped: " + why);
                    i++;
                }
            }
            return true;
        }

        // SnapshotIo reads JSON text, so re-serialize the already parsed object (strings, numbers, bools, null, lists, objects).
        static string Rebuild(object v)
        {
            if (v == null) return "null";
            if (v is string) return Json.Str((string)v);
            if (v is bool) return (bool)v ? "true" : "false";
            if (v is double) return ((double)v).ToString("R", CultureInfo.InvariantCulture);
            List<object> l = v as List<object>;
            if (l != null)
            {
                List<string> items = new List<string>();
                foreach (object x in l) { string t = Rebuild(x); if (t == null) return null; items.Add(t); }
                return Json.Arr(items);
            }
            Dictionary<string, object> d = v as Dictionary<string, object>;
            if (d != null)
            {
                List<string> pairs = new List<string>();
                foreach (KeyValuePair<string, object> kv in d)
                {
                    string t = Rebuild(kv.Value);
                    if (t == null) return null;
                    pairs.Add(kv.Key);
                    pairs.Add(t);
                }
                return Json.Obj(pairs.ToArray());
            }
            return null;
        }
    }
}
