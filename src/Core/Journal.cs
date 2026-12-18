// Append-only record of every write PawTune makes: an "intent" line before the write and a "result" line after.
// An intent without a result means PawTune (or the PC) stopped mid-write, and the next start shows it.
// One JSON object per line (journal.jsonl). BeginWrite throws if it cannot record (so nothing is sent
// without a record); EndWrite never throws (the write already happened).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PawTune.Core
{
    public sealed class JournalEntry
    {
        public string Id, Kind, Utc, Setting, Role, Before, Expected, After, Result, Note;
    }

    public sealed class Journal
    {
        readonly string path;
        public Journal(string path) { this.path = path; }
        public string Path { get { return path; } }

        public string BeginWrite(DeviceRole role, Setting setting, byte[] before, byte[] expected)
        {
            string id = Guid.NewGuid().ToString("N").Substring(0, 12);
            Append(Json.Obj("id", Json.Str(id), "kind", Json.Str("intent"), "utc", Json.Str(Now()),
                "setting", Json.Str(setting.ToString()), "role", Json.Str(role.ToString()),
                "before", Json.Str(Compx.Hex(before)), "expected", Json.Str(Compx.Hex(expected))));
            return id;
        }

        // A probe is a read, but a read once wrote on a sister CompX mouse, so it is journaled like a write: an
        // intent line first (BeginProbe throws if it cannot record, so nothing is sent without a record), then a
        // result. A probe with no result shows up as an unfinished change on the next start.
        public string BeginProbe(DeviceRole role, Setting setting)
        {
            string id = Guid.NewGuid().ToString("N").Substring(0, 12);
            Append(Json.Obj("id", Json.Str(id), "kind", Json.Str("intent"), "utc", Json.Str(Now()),
                "setting", Json.Str(setting.ToString()), "role", Json.Str(role.ToString()),
                "note", Json.Str("read-only probe of a sister-firmware command")));
            return id;
        }

        public void EndWrite(string id, string result, byte[] after, string note)
        {
            try
            {
                Append(Json.Obj("id", Json.Str(id), "kind", Json.Str("result"), "utc", Json.Str(Now()),
                    "result", Json.Str(result), "after", Json.Str(after == null ? null : Compx.Hex(after)), "note", Json.Str(note)));
            }
            catch (Exception) { }
        }

        public List<JournalEntry> ReadAll()
        {
            List<JournalEntry> list = new List<JournalEntry>();
            string[] lines;
            try { lines = File.Exists(path) ? File.ReadAllLines(path) : new string[0]; }
            catch (Exception) { return list; }
            foreach (string line in lines)
            {
                if (line.Trim().Length == 0) continue;
                object v; string err;
                if (!JsonParse.TryParse(line, out v, out err)) continue;
                Dictionary<string, object> o = v as Dictionary<string, object>;
                if (o == null || !(Get(o, "id") is string)) continue;
                JournalEntry e = new JournalEntry();
                e.Id = Get(o, "id") as string; e.Kind = Get(o, "kind") as string; e.Utc = Get(o, "utc") as string;
                e.Setting = Get(o, "setting") as string; e.Role = Get(o, "role") as string;
                e.Before = Get(o, "before") as string; e.Expected = Get(o, "expected") as string;
                e.After = Get(o, "after") as string; e.Result = Get(o, "result") as string; e.Note = Get(o, "note") as string;
                list.Add(e);
            }
            return list;
        }

        public List<JournalEntry> Unfinished()
        {
            List<JournalEntry> all = ReadAll();
            HashSet<string> done = new HashSet<string>();
            foreach (JournalEntry e in all) if (e.Kind == "result") done.Add(e.Id);
            List<JournalEntry> open = new List<JournalEntry>();
            foreach (JournalEntry e in all) if (e.Kind == "intent" && !done.Contains(e.Id)) open.Add(e);
            return open;
        }

        void Append(string line)
        {
            string dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (FileStream fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(line + "\n");
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush();
            }
        }

        static object Get(Dictionary<string, object> o, string key)
        {
            object v;
            return o.TryGetValue(key, out v) ? v : null;
        }

        static string Now() { return DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture); }
    }
}
