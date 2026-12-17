using System;
using System.IO;

namespace PawTune.Core
{
    // Where PawTune keeps its files. Stock snapshots live apart from everything else (they are the way back
    // and are never overwritten); the rest is per-user data.
    public sealed class AppPaths
    {
        public readonly string StockDir, DataDir;

        public AppPaths(string stockDir, string dataDir)
        {
            if (string.IsNullOrEmpty(stockDir)) throw new ArgumentException("stockDir");
            if (string.IsNullOrEmpty(dataDir)) throw new ArgumentException("dataDir");
            StockDir = stockDir;
            DataDir = dataDir;
        }

        public string Journal { get { return Path.Combine(DataDir, "journal.jsonl"); } }
        public string Verified { get { return Path.Combine(DataDir, "verified.json"); } }
        public string Settings { get { return Path.Combine(DataDir, "settings.json"); } }
        public string Profiles { get { return Path.Combine(DataDir, "profiles"); } }
        public string Benchmarks { get { return Path.Combine(DataDir, "benchmarks"); } }

        // %ProgramData%\PawTune for stock snapshots (as the Probe already does), %LOCALAPPDATA%\PawTune for the rest.
        public static AppPaths Default()
        {
            return new AppPaths(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "PawTune"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PawTune"));
        }
    }

    // User choices that survive a restart. A missing or corrupt file means defaults: nothing acknowledged.
    public sealed class AppSettings
    {
        public bool Acknowledged;
        public bool CloseToTray;

        public static AppSettings Load(string path)
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(path)) return s;
                object parsed; string error;
                if (!JsonParse.TryParse(File.ReadAllText(path), out parsed, out error)) return s;
                System.Collections.Generic.Dictionary<string, object> o = parsed as System.Collections.Generic.Dictionary<string, object>;
                object v;
                if (o != null && o.TryGetValue("acknowledged", out v) && v is bool) s.Acknowledged = (bool)v;
                if (o != null && o.TryGetValue("closeToTray", out v) && v is bool) s.CloseToTray = (bool)v;
            }
            catch (Exception) { return new AppSettings(); }
            return s;
        }

        public bool TrySave(string path, out string message)
        {
            try
            {
                AtomicFile.WriteAll(path, Json.Obj("acknowledged", Acknowledged ? "true" : "false", "closeToTray", CloseToTray ? "true" : "false") + "\n");
                message = null;
                return true;
            }
            catch (Exception e)
            {
                message = "Could not save settings (" + e.Message + "). They apply until PawTune closes.";
                return false;
            }
        }
    }
}
