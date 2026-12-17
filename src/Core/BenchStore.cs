using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PawTune.Core
{
    public sealed class BenchMetric
    {
        public string Name, Unit;
        public double Value;
        public BenchMetric(string name, double value, string unit) { Name = name; Value = value; Unit = unit ?? ""; }
    }

    // One saved benchmark run: what was measured, on which connection and settings, in which environment.
    public sealed class BenchRecord
    {
        public string Id, Kind, Title, Utc, Role, Firmware, Summary;
        public bool Demo;
        public List<KeyValuePair<string, string>> Environment = new List<KeyValuePair<string, string>>();
        public List<KeyValuePair<string, string>> Settings = new List<KeyValuePair<string, string>>();
        public List<BenchMetric> Metrics = new List<BenchMetric>();
        public List<string> Notes = new List<string>();

        // Runs are comparable when the test, the connection and (for A/B) the compared conditions are the same.
        public string Key { get { return Kind + "|" + Role + "|" + Title; } }
    }

    public sealed class MetricDelta
    {
        public string Name, Unit;
        public double Before, After;
        public double Change { get { return After - Before; } }
        public string Text
        {
            get
            {
                double c = Change;
                string u = Unit.Length > 0 ? " " + Unit : "";
                return Name + ": " + BenchStore.Num(Before) + " -> " + BenchStore.Num(After) + u
                    + " (" + (c > 0 ? "+" : "") + BenchStore.Num(c) + u + ")";
            }
        }
    }

    public sealed class SettingChange
    {
        public string Setting, Before, After;   // Before == null: newly present; After == null: gone
    }

    // Benchmark runs as JSON files, one per run. Everything here is plain data: nothing touches the mouse.
    public static class BenchStore
    {
        public const string Format = "pawtune-bench-1";

        public static string Num(double v)
        {
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        // The settings the app can write, as they were read, in words ("PollingRate" -> "1000 Hz").
        public static List<KeyValuePair<string, string>> SettingsOf(IncaSnapshot snap)
        {
            List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
            if (snap == null) return list;
            foreach (SettingValue v in ProfileStore.FromSnapshot("x", snap).Values)
                list.Add(new KeyValuePair<string, string>(v.Setting.ToString(), v.Describe()));
            return list;
        }

        public static bool TrySave(string dir, BenchRecord r, out string message)
        {
            try
            {
                if (string.IsNullOrEmpty(r.Utc)) r.Utc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
                string stamp = Clean(r.Utc, 24);
                string kind = Clean((r.Kind ?? "run").ToLowerInvariant(), 20);
                string id = stamp + "-" + kind;
                int n = 2;
                while (File.Exists(Path.Combine(dir, id + ".json"))) id = stamp + "-" + kind + "-" + (n++);
                r.Id = id;
                AtomicFile.WriteAll(Path.Combine(dir, id + ".json"), ToJson(r) + "\n");
                message = "Saved " + id;
                return true;
            }
            catch (Exception e) { message = "Run not saved: " + e.Message; return false; }
        }

        static string Clean(string s, int max)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s) if (char.IsLetterOrDigit(c) && c < 128 || c == '-') sb.Append(c);
            if (sb.Length == 0) sb.Append("run");
            return sb.Length > max ? sb.ToString(0, max) : sb.ToString();
        }

        static string ToJson(BenchRecord r)
        {
            List<string> env = new List<string>(), set = new List<string>(), met = new List<string>(), notes = new List<string>();
            foreach (KeyValuePair<string, string> kv in r.Environment) env.Add(Json.Obj("k", Json.Str(kv.Key), "v", Json.Str(kv.Value)));
            foreach (KeyValuePair<string, string> kv in r.Settings) set.Add(Json.Obj("k", Json.Str(kv.Key), "v", Json.Str(kv.Value)));
            foreach (BenchMetric m in r.Metrics)
                met.Add(Json.Obj("name", Json.Str(m.Name), "value", Number(m.Value), "unit", Json.Str(m.Unit)));
            foreach (string n in r.Notes) notes.Add(Json.Str(n));
            return Json.Obj(
                "format", Json.Str(Format), "id", Json.Str(r.Id), "kind", Json.Str(r.Kind), "title", Json.Str(r.Title),
                "utc", Json.Str(r.Utc), "role", Json.Str(r.Role), "firmware", Json.Str(r.Firmware),
                "demo", r.Demo ? "true" : "false", "summary", Json.Str(r.Summary),
                "environment", Json.Arr(env), "settings", Json.Arr(set), "metrics", Json.Arr(met), "notes", Json.Arr(notes));
        }

        static string Number(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return v.ToString("R", CultureInfo.InvariantCulture);
        }

        // Newest first. Files that can't be read are listed in `problems` and skipped.
        public static List<BenchRecord> LoadAll(string dir, out List<string> problems)
        {
            problems = new List<string>();
            List<BenchRecord> list = new List<BenchRecord>();
            string[] files;
            try { files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json") : new string[0]; }
            catch (Exception e) { problems.Add("could not list " + dir + ": " + e.Message); return list; }
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string f in files)
            {
                string label = Path.GetFileName(f);
                try
                {
                    object v; string err;
                    if (!JsonParse.TryParse(File.ReadAllText(f), out v, out err)) { problems.Add(label + ": not valid JSON"); continue; }
                    BenchRecord r;
                    string why;
                    if (!TryParse(v, out r, out why)) { problems.Add(label + ": " + why); continue; }
                    list.Add(r);
                }
                catch (Exception e) { problems.Add(label + ": " + e.Message); }
            }
            list.Sort(delegate(BenchRecord a, BenchRecord b)
            {
                int c = string.CompareOrdinal(b.Utc ?? "", a.Utc ?? "");
                return c != 0 ? c : string.CompareOrdinal(b.Id ?? "", a.Id ?? "");
            });
            return list;
        }

        static bool TryParse(object v, out BenchRecord r, out string why)
        {
            r = null; why = null;
            Dictionary<string, object> o = v as Dictionary<string, object>;
            if (o == null || Str(o, "format") != Format) { why = "not a PawTune benchmark file"; return false; }
            BenchRecord x = new BenchRecord();
            x.Id = Str(o, "id"); x.Kind = Str(o, "kind"); x.Title = Str(o, "title"); x.Utc = Str(o, "utc");
            x.Role = Str(o, "role"); x.Firmware = Str(o, "firmware"); x.Summary = Str(o, "summary");
            object demo;
            x.Demo = o.TryGetValue("demo", out demo) && demo is bool && (bool)demo;
            if (string.IsNullOrEmpty(x.Id) || string.IsNullOrEmpty(x.Kind)) { why = "missing id or kind"; return false; }
            Pairs(o, "environment", x.Environment);
            Pairs(o, "settings", x.Settings);
            object ml;
            if (o.TryGetValue("metrics", out ml) && ml is List<object>)
                foreach (object item in (List<object>)ml)
                {
                    Dictionary<string, object> m = item as Dictionary<string, object>;
                    object val;
                    if (m == null || !m.TryGetValue("value", out val) || !(val is double) || Str(m, "name") == null) continue;
                    x.Metrics.Add(new BenchMetric(Str(m, "name"), (double)val, Str(m, "unit")));
                }
            object nl;
            if (o.TryGetValue("notes", out nl) && nl is List<object>)
                foreach (object item in (List<object>)nl) if (item is string) x.Notes.Add((string)item);
            r = x;
            return true;
        }

        static string Str(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) ? v as string : null;
        }

        static void Pairs(Dictionary<string, object> o, string key, List<KeyValuePair<string, string>> into)
        {
            object l;
            if (!o.TryGetValue(key, out l) || !(l is List<object>)) return;
            foreach (object item in (List<object>)l)
            {
                Dictionary<string, object> d = item as Dictionary<string, object>;
                if (d == null || Str(d, "k") == null) continue;
                into.Add(new KeyValuePair<string, string>(Str(d, "k"), Str(d, "v") ?? ""));
            }
        }

        // The closest older run of the same test on the same connection (and the same compared conditions).
        public static BenchRecord Previous(List<BenchRecord> all, BenchRecord r)
        {
            BenchRecord best = null;
            foreach (BenchRecord x in all)
            {
                if (x == r || x.Key != r.Key) continue;
                if (Order(x, r) >= 0) continue;
                if (best == null || Order(x, best) > 0) best = x;
            }
            return best;
        }

        static int Order(BenchRecord a, BenchRecord b)
        {
            int c = string.CompareOrdinal(a.Utc ?? "", b.Utc ?? "");
            return c != 0 ? c : string.CompareOrdinal(a.Id ?? "", b.Id ?? "");
        }

        // Metrics present in both runs, in the order of the newer run. No verdict: whether lower or higher is better depends on the metric.
        public static List<MetricDelta> Compare(BenchRecord now, BenchRecord before)
        {
            List<MetricDelta> list = new List<MetricDelta>();
            foreach (BenchMetric m in now.Metrics)
                foreach (BenchMetric p in before.Metrics)
                    if (p.Name == m.Name)
                    {
                        MetricDelta d = new MetricDelta();
                        d.Name = m.Name; d.Unit = m.Unit; d.Before = p.Value; d.After = m.Value;
                        list.Add(d);
                        break;
                    }
            return list;
        }

        // What differs in the mouse's settings between the two runs: this is what "before/after" is about.
        public static List<SettingChange> SettingChanges(BenchRecord now, BenchRecord before)
        {
            List<SettingChange> list = new List<SettingChange>();
            Dictionary<string, string> old = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> kv in before.Settings) old[kv.Key] = kv.Value;
            HashSet<string> seen = new HashSet<string>();
            foreach (KeyValuePair<string, string> kv in now.Settings)
            {
                seen.Add(kv.Key);
                string was;
                if (!old.TryGetValue(kv.Key, out was)) { SettingChange c = new SettingChange(); c.Setting = kv.Key; c.After = kv.Value; list.Add(c); }
                else if (was != kv.Value) { SettingChange c = new SettingChange(); c.Setting = kv.Key; c.Before = was; c.After = kv.Value; list.Add(c); }
            }
            foreach (KeyValuePair<string, string> kv in before.Settings)
                if (!seen.Contains(kv.Key)) { SettingChange c = new SettingChange(); c.Setting = kv.Key; c.Before = kv.Value; list.Add(c); }
            return list;
        }
    }
}
