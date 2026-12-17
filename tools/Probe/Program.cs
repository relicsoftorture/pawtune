using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PawTune.Core;

// PawTune Probe (M1): read-only. Finds the INCA, reads every allow-listed setting before and after,
// optionally measures report delivery with a foreground Raw Input window, and writes a report.
// It cannot send a write: CompxClient refuses anything CommandPolicy does not allow, and the
// policy only knows read commands (>= 0x80).
namespace PawTune.Probe
{
    static class Program
    {
        public const string Version = "0.1.0-m1";
        const int ExitOk = 0, ExitUsage = 1, ExitNoInca = 2, ExitChanged = 3, ExitInternal = 4;

        sealed class Options
        {
            public string Replay;
            public bool NoCapture, Diff, Extended, Help;
            public int CaptureSeconds = 10, Runs = 3;
            public string Out;
        }

        // One device target with an open channel and its client.
        sealed class Session
        {
            public ProbeTarget Target;
            public IFeatureChannel Channel;
            public CompxClient Client;
            public IncaSnapshot Before, After;
            public List<string> Diff = new List<string>();
        }

        sealed class CaptureRun
        {
            public int Index;
            public RawCapture Capture;
            public PollingStats Stats;
        }

        const string Usage =
            "PawTune-Probe.exe [--replay <fixture>] [--no-capture] [--capture-seconds N] [--runs N] [--diff] [--extended] [--out <dir>]\n" +
            "  Read-only. Exit codes: 0 ok, 1 bad arguments, 2 no INCA found, 3 settings changed between before and after, 4 internal error.";

        [STAThread]
        static int Main(string[] args)
        {
            Options o;
            try { o = Parse(args); }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                Console.Error.WriteLine(Usage);
                return ExitUsage;
            }
            if (o.Help) { Console.WriteLine(Usage); return ExitOk; }
            try { return Run(o); }
            catch (Exception e)
            {
                Console.Error.WriteLine("Internal error: " + e);
                return ExitInternal;
            }
        }

        static Options Parse(string[] args)
        {
            Options o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--replay": o.Replay = Value(args, ref i); break;
                    case "--no-capture": o.NoCapture = true; break;
                    case "--capture-seconds": o.CaptureSeconds = Int(Value(args, ref i), 1, 600, "--capture-seconds"); break;
                    case "--runs": o.Runs = Int(Value(args, ref i), 1, 20, "--runs"); break;
                    case "--diff": o.Diff = true; break;
                    case "--extended": o.Extended = true; break;
                    case "--out": o.Out = Value(args, ref i); break;
                    case "--help": case "-h": case "/?": o.Help = true; break;
                    default: throw new ArgumentException("Unknown argument: " + args[i]);
                }
            }
            return o;
        }

        static string Value(string[] args, ref int i)
        {
            if (i + 1 >= args.Length) throw new ArgumentException(args[i] + " needs a value");
            return args[++i];
        }

        static int Int(string s, int min, int max, string name)
        {
            int v;
            if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) || v < min || v > max)
                throw new ArgumentException(name + " must be a number from " + min + " to " + max);
            return v;
        }

        static int Run(Options o)
        {
            bool replay = o.Replay != null;
            DateTime startedUtc = DateTime.UtcNow;
            string outDir = o.Out ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PawTune-Probe-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(outDir);

            Console.WriteLine("PawTune Probe " + Version + " (read-only)" + (replay ? " - replay of " + o.Replay : ""));

            // 1-2. Find targets.
            List<ProbeTarget> targets;
            ReplayChannel replayChannel = null;
            if (replay)
            {
                replayChannel = ReplayChannel.FromText(File.ReadAllText(o.Replay));
                ProbeTarget t = new ProbeTarget();
                t.Role = replayChannel.Role;
                t.Config = new HidInterfaceInfo();
                t.Config.Path = "replay:" + Path.GetFileName(o.Replay);
                t.Config.Product = "replay";
                targets = new List<ProbeTarget>();
                targets.Add(t);
            }
            else targets = LiveTargets();

            Console.WriteLine();
            Console.WriteLine("Devices:");
            if (targets.Count == 0) Console.WriteLine("  none with vendor ID 37B0");
            foreach (ProbeTarget t in targets)
                Console.WriteLine("  " + t.Role + ": " + (t.Problem ?? ("config interface " + t.Config.Path)));

            // Extended reads: one explicit confirmation per command.
            List<Setting> confirmed = new List<Setting>();
            if (o.Extended)
            {
                foreach (ReadCommand c in IncaCommands.All)
                {
                    if (!c.Extended) continue;
                    Console.Write("Read " + c.Setting + "? It is a read on sister firmware, untested on INCA. [y/N] ");
                    string a = Console.ReadLine();
                    if (a != null && (a.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) || a.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase)))
                        confirmed.Add(c.Setting);
                    else Console.WriteLine("  skipped");
                }
            }
            CommandPolicy policy = CommandPolicy.ReadOnlyWith(confirmed);
            bool readExtended = confirmed.Count > 0;

            List<Session> sessions = new List<Session>();
            try
            {
                foreach (ProbeTarget t in targets)
                {
                    if (t.Config == null) continue;
                    Session s = new Session();
                    s.Target = t;
                    s.Channel = replay ? (IFeatureChannel)replayChannel : OpenLive(t.Config);
                    s.Client = new CompxClient(s.Channel, policy, replay ? (Action<int>)delegate(int ms) { } : null);
                    sessions.Add(s);
                }
                if (sessions.Count == 0)
                {
                    Console.WriteLine();
                    Console.WriteLine("No INCA found that PawTune may talk to. Connect the cable or the 8K receiver and run again.");
                    return ExitNoInca;
                }

                if (o.Diff) return AuroraDiff(Preferred(sessions), readExtended, outDir);

                // 3. Before snapshots and the stock snapshot (written once, never overwritten).
                string stockDir = replay ? outDir : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "PawTune");
                foreach (Session s in sessions)
                {
                    Console.WriteLine();
                    Console.WriteLine("Reading " + s.Target.Role + " ...");
                    s.Before = IncaReader.ReadAll(s.Client, s.Target.Role, readExtended);
                    PrintSnapshot(s.Before);
                    Console.WriteLine("  " + SaveStock(s.Before, stockDir));
                }

                // 4. Report-delivery captures (no device traffic while capturing).
                Session capTarget = Preferred(sessions);
                List<CaptureRun> runs = new List<CaptureRun>();
                string captureNote = null;
                if (o.NoCapture) captureNote = "skipped (--no-capture)";
                else if (replay) captureNote = "skipped (replay mode has no Raw Input)";
                else
                {
                    Console.WriteLine();
                    Console.WriteLine("Polling capture on " + capTarget.Target.Role + ": " + o.Runs + " run(s) of " + o.CaptureSeconds + " s.");
                    Console.WriteLine("A small window opens for each run. Click it once, then keep moving the INCA in circles until it closes.");
                    for (int i = 1; i <= o.Runs; i++)
                    {
                        Console.Write("Press Enter to start run " + i + "/" + o.Runs + " ");
                        Console.ReadLine();
                        CaptureRun r = new CaptureRun();
                        r.Index = i;
                        r.Capture = LiveCapture(o.CaptureSeconds);
                        runs.Add(r);
                        Console.WriteLine("  run " + i + ": " + (r.Capture.Count) + " INCA reports" + (r.Capture.FocusLost ? " (window lost focus: run invalid)" : ""));
                    }
                }

                // 5-6. After snapshots and the before/after comparison.
                bool changed = false;
                foreach (Session s in sessions)
                {
                    s.After = IncaReader.ReadAll(s.Client, s.Target.Role, readExtended);
                    s.Diff = SnapshotDiff.Compare(s.Before, s.After, false);
                    if (s.Diff.Count > 0) changed = true;
                }

                int nominal = NominalHz(capTarget);
                foreach (CaptureRun r in runs) r.Stats = PollingStats.Compute(r.Capture, nominal);

                List<KeyValuePair<string, string>> env = replay
                    ? new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("environment", "not collected in replay mode") }
                    : LiveEnvironment(capTarget.Target.Config.Path);

                // 7. Files.
                WriteReport(outDir, startedUtc, replay ? "replay" : "live", targets, sessions, capTarget, runs, captureNote, nominal, env);
                Console.WriteLine();
                foreach (Session s in sessions)
                {
                    if (s.Diff.Count == 0) continue;
                    Console.WriteLine("SETTINGS CHANGED between the before and after reads on " + s.Target.Role + ":");
                    foreach (string line in s.Diff) Console.WriteLine("  " + line);
                }
                foreach (CaptureRun r in runs) Console.WriteLine("Run " + r.Index + ": " + StatsLine(r.Stats));
                Console.WriteLine("Report written to " + Path.GetFullPath(outDir));
                return changed ? ExitChanged : ExitOk;
            }
            finally
            {
                foreach (Session s in sessions)
                {
                    IDisposable d = s.Channel as IDisposable;
                    if (d != null) d.Dispose();
                }
            }
        }

        // The receiver if present (wireless is the priority), else the cable.
        static Session Preferred(List<Session> sessions)
        {
            foreach (Session s in sessions) if (IncaIds.IsReceiver(s.Target.Role)) return s;
            return sessions[0];
        }

        static int NominalHz(Session s)
        {
            foreach (IncaSnapshot snap in new IncaSnapshot[] { s.Before, s.After })
            {
                if (snap == null) continue;
                FieldReading f = snap.Get(Setting.PollingRate);
                if (f == null || f.RawHex == null) continue;
                byte[] p = Compx.FromHex(f.RawHex);
                if (p.Length < 2) continue;
                int? hz = IncaDecode.PollingHz(p[1]);
                if (hz.HasValue) return hz.Value;
            }
            return 0;
        }

        static int AuroraDiff(Session s, bool readExtended, string outDir)
        {
            Console.WriteLine();
            Console.WriteLine("Aurora differential mode on " + s.Target.Role + ". Reading the current settings ...");
            IncaSnapshot a = IncaReader.ReadAll(s.Client, s.Target.Role, readExtended);
            PrintSnapshot(a);
            Console.WriteLine();
            Console.WriteLine("Change ONE setting in LAMZU Aurora now, then press Enter");
            Console.WriteLine("(leave Aurora idle or close it before pressing Enter)");
            Console.ReadLine();
            IncaSnapshot b = IncaReader.ReadAll(s.Client, s.Target.Role, readExtended);
            List<string> diff = SnapshotDiff.Compare(a, b, false);
            Console.WriteLine();
            if (diff.Count == 0) Console.WriteLine("No difference found. The setting may not be one PawTune can read, or it was not saved.");
            foreach (string line in diff) Console.WriteLine("  " + line);
            File.WriteAllText(Path.Combine(outDir, "aurora-diff.json"),
                Json.Obj("probe", Json.Str("PawTune Probe " + Version), "role", Json.Str(s.Target.Role.ToString()),
                    "before", a.ToJson(), "after", b.ToJson(), "diff", Json.Arr(Quoted(diff))) + "\n", new UTF8Encoding(false));
            File.WriteAllLines(Path.Combine(outDir, "commands-sent.txt"), Prefixed(s), new UTF8Encoding(false));
            Console.WriteLine("Saved " + Path.GetFullPath(Path.Combine(outDir, "aurora-diff.json")));
            return ExitOk;
        }

        static string SaveStock(IncaSnapshot snap, string dir)
        {
            foreach (FieldReading f in snap.Fields)
                if (f.RawHex == null && !IsExtended(f.Setting))
                    return "Stock snapshot not saved: " + f.Setting + " could not be read (" + f.Error + ").";
            FieldReading fw = snap.Get(Setting.MouseFirmware);
            string version = IncaDecode.Firmware(Compx.FromHex(fw.RawHex), false).Version ?? "unknown";
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "stock-" + snap.Role + "-" + version + ".json");
            if (File.Exists(path)) return "Stock snapshot already exists (kept, not overwritten): " + path;
            File.WriteAllText(path, snap.ToJson() + "\n", new UTF8Encoding(false));
            return "Stock snapshot saved: " + path;
        }

        static bool IsExtended(Setting s)
        {
            ReadCommand c = IncaCommands.Get(s);
            return c != null && c.Extended;
        }

        static void PrintSnapshot(IncaSnapshot snap)
        {
            foreach (FieldReading f in snap.Fields)
                Console.WriteLine("  " + f.Setting.ToString().PadRight(18) + (f.Value ?? ("- " + f.Error)));
        }

        // ---- files ----

        static void WriteReport(string outDir, DateTime startedUtc, string mode, List<ProbeTarget> targets, List<Session> sessions,
            Session capTarget, List<CaptureRun> runs, string captureNote, int nominal, List<KeyValuePair<string, string>> env)
        {
            UTF8Encoding utf8 = new UTF8Encoding(false);
            List<string> tj = new List<string>();
            foreach (ProbeTarget t in targets)
                tj.Add(Json.Obj("role", Json.Str(t.Role.ToString()), "path", Json.Str(t.Config != null ? t.Config.Path : null),
                    "product", Json.Str(t.Config != null ? t.Config.Product : null), "problem", Json.Str(t.Problem)));
            List<string> sj = new List<string>();
            int requests = 0;
            List<string> sent = new List<string>();
            foreach (Session s in sessions)
            {
                sj.Add(Json.Obj("role", Json.Str(s.Target.Role.ToString()), "before", s.Before.ToJson(), "after", s.After.ToJson(),
                    "changed", Json.Arr(Quoted(s.Diff))));
                requests += s.Client.RequestsSent;
                sent.AddRange(Prefixed(s));
            }
            List<string> rj = new List<string>();
            foreach (CaptureRun r in runs)
            {
                List<string> per = new List<string>();
                foreach (KeyValuePair<string, int> kv in r.Capture.ReportsPerDevice)
                    per.Add(Json.Str(kv.Key) + ":" + kv.Value.ToString(CultureInfo.InvariantCulture));
                rj.Add(Json.Obj("run", r.Index.ToString(CultureInfo.InvariantCulture), "device", Json.Str(r.Capture.DeviceName),
                    "reportsPerDevice", "{" + string.Join(",", per.ToArray()) + "}", "stats", r.Stats.ToJson()));
            }
            List<string> ej = new List<string>();
            foreach (KeyValuePair<string, string> kv in env) { ej.Add(kv.Key); ej.Add(Json.Str(kv.Value)); }

            string report = Json.Obj(
                "probe", Json.Str("PawTune Probe " + Version),
                "utc", Json.Str(startedUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)),
                "mode", Json.Str(mode),
                "targets", Json.Arr(tj),
                "snapshots", Json.Arr(sj),
                "capture", Json.Obj("target", Json.Str(capTarget.Target.Role.ToString()), "nominalHz", nominal.ToString(CultureInfo.InvariantCulture),
                    "note", Json.Str(captureNote), "runs", Json.Arr(rj)),
                "environment", Json.Obj(ej.ToArray()),
                "requestsSent", requests.ToString(CultureInfo.InvariantCulture),
                "sentLog", Json.Arr(Quoted(sent)));
            File.WriteAllText(Path.Combine(outDir, "probe-report.json"), report + "\n", utf8);
            File.WriteAllLines(Path.Combine(outDir, "commands-sent.txt"), sent.ToArray(), utf8);
            File.WriteAllText(Path.Combine(outDir, "summary.txt"),
                Summary(startedUtc, mode, targets, sessions, capTarget, runs, captureNote, nominal, env, requests), utf8);
        }

        static string Summary(DateTime startedUtc, string mode, List<ProbeTarget> targets, List<Session> sessions, Session capTarget,
            List<CaptureRun> runs, string captureNote, int nominal, List<KeyValuePair<string, string>> env, int requests)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("PawTune Probe " + Version + " - " + startedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC - " + mode + " - read-only");
            b.AppendLine();
            b.AppendLine("Devices");
            foreach (ProbeTarget t in targets) b.AppendLine("  " + t.Role.ToString().PadRight(19) + (t.Problem ?? "OK  " + t.Config.Path));
            foreach (Session s in sessions)
            {
                b.AppendLine();
                b.AppendLine((s.Target.Role + " settings").PadRight(32) + "Compare with LAMZU Aurora (labels approximate; --diff maps them)");
                foreach (FieldReading f in s.Before.Fields)
                    b.AppendLine("  " + f.Setting.ToString().PadRight(18) + (f.Value ?? ("- " + f.Error)).PadRight(30) + " " + AuroraHint(f.Setting));
                b.AppendLine(s.Diff.Count == 0
                    ? "  Before/after reads: identical (nothing changed during the probe)."
                    : "  Before/after reads: CHANGED (see below). Exit code 3.");
                foreach (string line in s.Diff) b.AppendLine("    " + line);
            }
            b.AppendLine();
            b.AppendLine("Report delivery on " + capTarget.Target.Role + (nominal > 0 ? " (nominal " + nominal + " Hz)" : " (polling rate unread)"));
            if (captureNote != null) b.AppendLine("  " + captureNote);
            foreach (CaptureRun r in runs) b.AppendLine("  run " + r.Index + ": " + StatsLine(r.Stats));
            b.AppendLine("  These are host arrival times from Raw Input. They show how evenly reports reach Windows,");
            b.AppendLine("  not click or motion latency, which software alone cannot measure. Pauses in your movement");
            b.AppendLine("  show up as stalls and missed slots, so keep moving for the whole run.");
            b.AppendLine();
            b.AppendLine("Environment");
            foreach (KeyValuePair<string, string> kv in env) b.AppendLine("  " + kv.Key.PadRight(20) + kv.Value);
            b.AppendLine();
            b.AppendLine("Requests sent: " + requests + ", all reads (see commands-sent.txt).");
            return b.ToString();
        }

        static string StatsLine(PollingStats s)
        {
            if (!s.Valid && s.Reports < 2) return "invalid: " + s.InvalidReason;
            string line = string.Format(CultureInfo.InvariantCulture,
                "{0:0} reports/s, p50 {1:0} us, p99 {2:0} us, p99.9 {3:0} us, max {4:0} us, 1x {5:0.0}%, 2x {6:0.0}%, 3x+ {7:0.0}%, missed slots {8}, stalls {9}",
                s.ReportsPerSecond, s.P50Us, s.P99Us, s.P999Us, s.MaxUs, s.Share1x * 100, s.Share2x * 100, s.Share3xPlus * 100, s.MissedSlots, s.Stalls);
            return line + (s.Valid ? "" : "  [invalid: " + s.InvalidReason + "]");
        }

        static string AuroraHint(Setting s)
        {
            switch (s)
            {
                case Setting.ReceiverFirmware: return "receiver firmware version";
                case Setting.MouseFirmware: return "mouse firmware version";
                case Setting.Battery: return "battery";
                case Setting.ActiveProfile: return "active profile";
                case Setting.SleepTimeout: return "sleep time (10 s to 30 min)";
                case Setting.Debounce: return "debounce time";
                case Setting.PollingRate: return "polling rate (receiver 500-8000, cable 125-1000)";
                case Setting.DpiStages: return "DPI stages, left to right";
                case Setting.ActiveStage: return "selected DPI stage (1 = first)";
                case Setting.AngleSnapping: return "angle snapping";
                case Setting.LiftOff: return "lift-off distance (0.7 / 1 / 2 mm)";
                case Setting.MotionSync: return "motion sync";
                case Setting.RippleControl: return "ripple control";
                case Setting.HyperMode: return "unconfirmed label (hyper mode?)";
                case Setting.SeparateAxes: return "separate X/Y DPI";
                case Setting.CompetitiveMode: return "unconfirmed label (competitive / 20K FPS?)";
                default: return "sister-firmware read; no known Aurora equivalent";
            }
        }

        static string[] Prefixed(Session s)
        {
            List<string> l = new List<string>();
            foreach (string line in s.Client.SentLog) l.Add(s.Target.Role + " " + line);
            return l.ToArray();
        }

        static List<string> Quoted(IEnumerable<string> items)
        {
            List<string> l = new List<string>();
            foreach (string i in items) l.Add(Json.Str(i));
            return l;
        }

        // ---- live-only (Win32). Kept in separate methods so replay mode never touches them. ----

        static List<ProbeTarget> LiveTargets()
        {
            return ProbePlan.Select(PawTune.Win.HidEnumerator.Enumerate(IncaIds.Vid));
        }

        static IFeatureChannel OpenLive(HidInterfaceInfo config)
        {
            return PawTune.Win.HidFeatureChannel.Open(config);
        }

        static RawCapture LiveCapture(int seconds)
        {
            return PawTune.Win.RawInputCapture.Run(seconds, "VID_37B0");
        }

        static List<KeyValuePair<string, string>> LiveEnvironment(string configPath)
        {
            return PawTune.Win.EnvironmentInfo.Collect(configPath);
        }
    }
}
