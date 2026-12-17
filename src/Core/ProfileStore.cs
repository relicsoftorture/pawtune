// Named sets of settings ("surface profiles"), stored app-side as profile-<name>.json. Applying one goes
// through ApplyPipeline.ApplyBatch (every value read back, all-or-rollback). A profile made on one connection
// can be invalid on another (8000 Hz on the cable), so Validate checks it against the connection.
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace PawTune.Core
{
    public sealed class SettingProfile
    {
        public string Name, Note;
        public List<SettingValue> Values = new List<SettingValue>();
    }

    public static class ProfileStore
    {
        static readonly Regex SafeName = new Regex(@"^[A-Za-z0-9 _-]{1,40}\z");

        public static bool IsValidName(string name) { return name != null && SafeName.IsMatch(name) && name.Trim().Length > 0; }

        static string PathFor(string dir, string name) { return System.IO.Path.Combine(dir, "profile-" + name + ".json"); }

        public static string ToJson(SettingProfile p)
        {
            List<string> values = new List<string>();
            foreach (SettingValue v in p.Values) values.Add(v.ToJson());
            return Json.Obj("name", Json.Str(p.Name), "note", Json.Str(p.Note), "values", Json.Arr(values));
        }

        public static bool Exists(string dir, string name)
        {
            return IsValidName(name) && File.Exists(PathFor(dir, name));
        }

        // One parsed JSON profile object; `problem` says why not when it returns false. Names are validated here,
        // so nothing parsed from a file or a backup can ever name a path.
        public static bool TryParseProfile(object parsed, out SettingProfile profile, out string problem)
        {
            profile = null;
            Dictionary<string, object> o = parsed as Dictionary<string, object>;
            object name, note, values;
            if (o == null || !o.TryGetValue("name", out name) || !(name is string) || !IsValidName((string)name)) { problem = "missing or invalid name"; return false; }
            if (!o.TryGetValue("values", out values) || !(values is List<object>)) { problem = "no values list"; return false; }
            SettingProfile p = new SettingProfile();
            p.Name = (string)name;
            p.Note = o.TryGetValue("note", out note) ? note as string : null;
            int i = 0;
            foreach (object item in (List<object>)values)
            {
                SettingValue sv;
                if (!SettingValue.TryFromJson(item, out sv)) { problem = "value " + i + " is not a writable setting"; return false; }
                p.Values.Add(sv);
                i++;
            }
            profile = p;
            problem = null;
            return true;
        }

        public static bool TrySave(string dir, SettingProfile p, out string message)
        {
            if (p == null || !IsValidName(p.Name)) { message = "A profile name may use letters, digits, spaces, '-' and '_' (1 to 40 characters)."; return false; }
            try
            {
                AtomicFile.WriteAll(PathFor(dir, p.Name), ToJson(p) + "\n");
                message = "Profile saved: " + p.Name;
                return true;
            }
            catch (System.Exception e) { message = "Profile not saved: " + e.Message; return false; }
        }

        public static List<SettingProfile> LoadAll(string dir, out List<string> problems)
        {
            problems = new List<string>();
            List<SettingProfile> list = new List<SettingProfile>();
            string[] files;
            try { files = Directory.Exists(dir) ? Directory.GetFiles(dir, "profile-*.json") : new string[0]; }
            catch (System.Exception e) { problems.Add(dir + ": " + e.Message); return list; }
            System.Array.Sort(files, System.StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string label = System.IO.Path.GetFileName(file);
                try
                {
                    object v; string err;
                    if (!JsonParse.TryParse(File.ReadAllText(file), out v, out err)) { problems.Add(label + ": not valid JSON (" + err + ")"); continue; }
                    SettingProfile p; string why;
                    if (TryParseProfile(v, out p, out why)) list.Add(p);
                    else problems.Add(label + ": " + why);
                }
                catch (System.Exception e) { problems.Add(label + ": " + e.Message); }
            }
            return list;
        }

        public static bool TryDelete(string dir, string name)
        {
            if (!IsValidName(name)) return false;
            try
            {
                string path = PathFor(dir, name);
                if (!File.Exists(path)) return false;
                File.Delete(path);
                return true;
            }
            catch (System.Exception) { return false; }
        }

        // Every writable setting that was read cleanly in the snapshot.
        public static SettingProfile FromSnapshot(string name, IncaSnapshot snap)
        {
            SettingProfile p = new SettingProfile();
            p.Name = name;
            foreach (WriteCommand w in IncaWrites.All)
            {
                FieldReading f = snap.Get(w.Setting);
                if (f == null || f.RawHex == null || f.Error != null) continue;
                SettingValue v = SettingValue.FromRaw(w.Setting, Compx.FromHex(f.RawHex));
                if (v != null) p.Values.Add(v);
            }
            return p;
        }

        // One line per value that is not acceptable on this connection.
        public static List<string> Validate(SettingProfile p, DeviceRole role)
        {
            List<string> problems = new List<string>();
            foreach (SettingValue v in p.Values)
            {
                string why;
                if (!IncaWrites.Validate(role, v.Setting, v.ToArgs(1), out why)) problems.Add(v.Setting + ": " + why);
            }
            return problems;
        }
    }
}
