using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace PawTune.Core
{
    public sealed class DeviceEntry
    {
        public DeviceRole Role;
        public string Title;
        public HidInterfaceInfo Config;   // the vendor config interface, null when none may be opened
        public string Problem;            // why it can't be used, null when fine
        public bool Usable;

        public static string TitleFor(DeviceRole role)
        {
            switch (role)
            {
                case DeviceRole.Wired: return "Wired (USB cable)";
                case DeviceRole.Receiver8K: return "Wireless (8K receiver)";
                case DeviceRole.Receiver1K: return "Wireless (1K receiver)";
                case DeviceRole.MouseBootloader:
                case DeviceRole.ReceiverBootloader: return "Bootloader mode (not touched)";
                default: return "Unrecognised LAMZU device (not touched)";
            }
        }
    }

    // What Restore stock would change, worked out without writing anything.
    public sealed class RestorePreview
    {
        public List<SettingValue> Plan = new List<SettingValue>();
        public List<string> Skipped = new List<string>();
        public string Error;       // why no preview is possible; null when Plan is valid (it may be empty)
        public string StockPath;
    }

    public interface IDeviceProvider
    {
        List<DeviceEntry> Detect();
        IFeatureChannel Open(DeviceEntry e, CommandPolicy policy);
    }

    // Everything the UI does with the mouse goes through here, one operation at a time:
    // connect -> read -> (acknowledge -> self-test) -> apply -> verify -> restore.
    // Operations block, so the UI runs them on a worker thread; Changed fires on that thread, after the
    // operation finished, and a handler must not start another operation (it throws).
    public sealed class AppController : IWriteGrants, IDisposable
    {
        public const string QuietMessage = "PawTune is staying quiet while a game or full-screen app is in front. Nothing was sent to the mouse.";

        readonly IDeviceProvider provider;
        readonly AppPaths paths;
        readonly Action<int> sleep;
        readonly Journal journal;
        readonly VerifiedStore verified;
        readonly AppSettings settings;
        readonly object gate = new object();
        bool busy, restoring;
        // "This thread is inside a Changed handler". Per thread, so overlapping raises on different threads can't leave it stuck.
        readonly ThreadLocal<bool> inChanged = new ThreadLocal<bool>();
        IFeatureChannel channel;
        CompxClient client;
        ApplyPipeline pipe;

        public List<DeviceEntry> Devices = new List<DeviceEntry>();
        public DeviceEntry Current { get; private set; }
        public IncaSnapshot Latest { get; private set; }
        public string Firmware { get; private set; }
        public bool StockSaved { get; private set; }
        public string StockMessage { get; private set; }
        public string UnfinishedNotice { get; private set; }
        public string Status { get; private set; }
        public List<string> RestoreNotes = new List<string>();
        public Func<bool> StayQuiet;
        public event Action Changed;
        // After a sister-mouse read that changed (or could not be confirmed not to change) something, probing stays
        // locked until PawTune restarts.
        public bool ProbeLocked { get { return probeLock != null; } }
        public string ProbeLockReason { get { return probeLock; } }
        string probeLock;

        public AppController(IDeviceProvider provider, AppPaths paths, Action<int> sleepMs)
        {
            if (provider == null) throw new ArgumentNullException("provider");
            if (paths == null) throw new ArgumentNullException("paths");
            this.provider = provider;
            this.paths = paths;
            this.sleep = sleepMs;
            journal = new Journal(paths.Journal);
            verified = new VerifiedStore(paths.Verified);
            settings = AppSettings.Load(paths.Settings);
            Status = "";
            RefreshNotice();
        }

        public AppPaths Paths { get { return paths; } }
        public Journal Journal { get { return journal; } }
        public VerifiedStore Verified { get { return verified; } }
        public bool Acknowledged { get { return settings.Acknowledged; } }
        public bool CloseToTray { get { return settings.CloseToTray; } }

        // Applies for this run even when it can't be saved; returns the reason when saving failed, else null.
        public string SetCloseToTray(bool on)
        {
            settings.CloseToTray = on;
            string msg;
            return settings.TrySave(paths.Settings, out msg) ? null : msg;
        }
        public bool Busy { get { lock (gate) { return busy; } } }

        public void Dispose() { DropConnection(); inChanged.Dispose(); }

        // ---- no device traffic -------------------------------------------------------------------

        // Enumerates only. If the connected device is gone, the connection is dropped (unless an operation is
        // running; the next Detect then catches it), so writes can't be aimed at a vanished handle.
        public void Detect()
        {
            List<DeviceEntry> found = provider.Detect();
            Devices = found ?? new List<DeviceEntry>();
            DeviceEntry cur = Current;
            if (cur != null)
            {
                bool present = false;
                foreach (DeviceEntry e in Devices) if (e.Role == cur.Role && e.Usable) present = true;
                if (!present)
                {
                    lock (gate)
                    {
                        if (!busy) { DropConnection(); Status = cur.Title + " is no longer connected."; }
                    }
                }
            }
            Raise();
        }

        public void Disconnect()
        {
            lock (gate)
            {
                if (busy) throw new InvalidOperationException("Another device operation is still running.");
                DropConnection();
            }
            Status = "Disconnected.";
            Raise();
        }

        public void AcknowledgeWrites()
        {
            settings.Acknowledged = true;
            string msg;
            if (!settings.TrySave(paths.Settings, out msg)) Status = msg;
            Raise();
        }

        public WriteDecision DecisionFor(Setting s)
        {
            if (Current == null)
            {
                WriteDecision none = new WriteDecision();
                none.Allowed = false;
                none.Reason = "Connect to a mouse first.";
                return none;
            }
            return WriteGate.Decide(s, Context(), verified);
        }

        public Badge BadgeFor(Setting s) { return Capability.BadgeOf(s, Context(), verified); }

        // True once the angle-snapping self-test has passed on THIS connection and firmware. Ask this, not the
        // badge: a passed self-test reads StoredOnly, because no PawTune test measures that setting's effect.
        public bool SelfTestPassed
        {
            get
            {
                return Current != null && !string.IsNullOrEmpty(Firmware)
                    && verified.IsVerified(Setting.AngleSnapping, Current.Role, Firmware);
            }
        }

        public bool IsGranted(Setting s)
        {
            if (restoring) return RestoreAllowed(s);
            return DecisionFor(s).Allowed;
        }

        WriteContext Context()
        {
            WriteContext c = new WriteContext();
            c.Role = Current == null ? DeviceRole.Unknown : Current.Role;
            c.Firmware = Firmware;
            c.StockSaved = StockSaved;
            c.Acknowledged = settings.Acknowledged;
            return c;
        }

        // Putting the mouse back to what it held is the safest write there is, so Restore stock does not wait for
        // the angle-snapping self-test. It still writes to the mouse, so it needs the accepted notice, a known
        // firmware and a stock snapshot that loads.
        bool RestoreAllowed(Setting s)
        {
            return IncaWrites.Get(s) != null && RestoreAvailable;
        }

        public bool RestoreAvailable
        {
            get
            {
                return settings.Acknowledged && Current != null && !IncaIds.IsBootloader(Current.Role)
                    && Current.Role != DeviceRole.Unknown && !string.IsNullOrEmpty(Firmware) && StockSaved;
            }
        }

        // ---- device operations (single-flight; refuse while a game is in front) -----------------

        public bool Connect(DeviceEntry e)
        {
            return Op<bool>(delegate
            {
                if (e == null) { Status = "No connection was chosen."; return false; }
                if (!e.Usable) { Status = e.Problem ?? "This connection can't be used."; return false; }
                if (IncaIds.IsBootloader(e.Role) || e.Role == DeviceRole.Unknown)
                {
                    Status = "This device is in bootloader mode or not recognised. PawTune sends nothing to it.";
                    return false;
                }
                DropConnection();
                CommandPolicy policy = CommandPolicy.ReadWrite(e.Role, this, false);
                IFeatureChannel ch;
                try { ch = provider.Open(e, policy); }
                catch (Exception ex) { Status = "Could not open " + e.Title + ": " + ex.Message; return false; }
                channel = ch;
                client = new CompxClient(channel, policy, sleep);
                pipe = new ApplyPipeline(client, e.Role, journal);
                Current = e;
                ReadAndKeepStock();
                RefreshNotice();
                Status = Firmware == null
                    ? "Connected to " + e.Title + ", but the mouse did not answer, so changes stay locked."
                    : "Connected to " + e.Title + " (firmware " + Firmware + ").";
                return true;
            }, delegate(string why) { Status = why; return false; });
        }

        public void Refresh()
        {
            Op<bool>(delegate
            {
                if (client == null) { Status = "Not connected to a mouse."; return false; }
                ReadAndKeepStock();
                RefreshNotice();
                Status = "Read the mouse again.";
                return true;
            }, delegate(string why) { Status = why; return false; });
        }

        // Read-only look at a connection without connecting to it (the read-only policy never allows a write).
        public IncaSnapshot ReadInfo(DeviceEntry e)
        {
            return Op<IncaSnapshot>(delegate
            {
                if (e == null || !e.Usable || IncaIds.IsBootloader(e.Role) || e.Role == DeviceRole.Unknown)
                {
                    Status = e != null && e.Problem != null ? e.Problem : "That connection can't be read.";
                    return null;
                }
                CommandPolicy policy = CommandPolicy.ReadOnly(false);
                IFeatureChannel ch;
                try { ch = provider.Open(e, policy); }
                catch (Exception ex) { Status = "Could not open " + e.Title + ": " + ex.Message; return null; }
                try { return IncaReader.ReadAll(new CompxClient(ch, policy, sleep), e.Role, false); }
                finally { Close(ch); }
            }, delegate(string why) { Status = why; return null; });
        }

        // One opt-in sister-firmware read (ExtendedProbe.Commands), for the Lab page. Needs what a write needs
        // short of the self-test (connected, firmware known, notice accepted, stock snapshot saved). Sends it on
        // its own read-only channel whose policy allows that one extra read and nothing that writes, between
        // two full reads of the mouse.
        public ProbeResult ProbeExtended(Setting s)
        {
            return Op<ProbeResult>(delegate
            {
                if (!ExtendedProbe.IsProbeable(s)) return Probed(ProbeResult.Refusal(s, "That is not one of the six sister-mouse reads. Nothing was sent."));
                if (probeLock != null) return Probed(ProbeResult.Refusal(s, "Probing is locked for this run: " + probeLock));
                if (Current == null || client == null) return Probed(ProbeResult.Refusal(s, "Connect to a mouse first. Nothing was sent."));
                if (IncaIds.IsBootloader(Current.Role) || Current.Role == DeviceRole.Unknown)
                    return Probed(ProbeResult.Refusal(s, "This device is in bootloader mode or not recognised. Nothing was sent."));
                if (string.IsNullOrEmpty(Firmware)) return Probed(ProbeResult.Refusal(s, "The firmware version could not be read, so nothing is sent. Refresh and try again."));
                if (!settings.Acknowledged) return Probed(ProbeResult.Refusal(s, "Accept the safety notice first (Safety page). Nothing was sent."));
                if (!StockSaved) return Probed(ProbeResult.Refusal(s, "No stock snapshot is saved for this mouse, so there is nothing to restore to. Nothing was sent."));

                string id;
                try { id = journal.BeginProbe(Current.Role, s); }
                catch (Exception ex) { return Probed(ProbeResult.Refusal(s, "The journal could not be written (" + ex.Message + "), so nothing was sent.")); }

                CommandPolicy policy = CommandPolicy.ReadOnlyWith(new Setting[] { s });
                IFeatureChannel ch;
                try { ch = provider.Open(Current, policy); }
                catch (Exception ex)
                {
                    journal.EndWrite(id, "probe: refused", null, "could not open a channel: " + ex.Message);
                    return Probed(ProbeResult.Refusal(s, "Could not open a read-only channel: " + ex.Message + " Nothing was sent."));
                }
                ProbeResult r;
                try { r = ExtendedProbe.Run(new CompxClient(ch, policy, sleep), Current.Role, s); }
                catch (Exception ex)
                {
                    journal.EndWrite(id, "probe: failed", null, ex.Message);
                    RefreshNotice();
                    return Probed(ProbeResult.Refusal(s, "The probe stopped unexpectedly: " + ex.Message + " Check the mouse; Restore stock puts it back."));
                }
                finally { Close(ch); }

                byte[] bytes = r.Payload == null ? null : Compx.FromHex(r.Payload);
                journal.EndWrite(id, "probe: " + r.Outcome.ToString().ToLowerInvariant(), bytes,
                    (r.Status != null ? "status " + r.Status : "nothing sent") + (r.Changed.Count > 0 ? "; changed: " + string.Join("; ", r.Changed.ToArray()) : ""));
                if (ExtendedProbe.LocksProbing(r.Outcome))
                {
                    probeLock = r.Changed.Count > 0
                        ? ExtendedProbe.Name(s) + " was read and then " + string.Join("; ", r.Changed.ToArray()) + ". Use Restore stock, then restart PawTune."
                        : ExtendedProbe.Name(s) + " was read, but the settings could not be read again to confirm nothing changed. Restart PawTune after checking the mouse.";
                    ReadLatest();
                }
                RefreshNotice();
                return Probed(r);
            }, delegate(string why) { return Probed(ProbeResult.Refusal(s, why)); });
        }

        ProbeResult Probed(ProbeResult r) { Status = r.Message; return r; }

        public ApplyResult Apply(SettingValue v)
        {
            return Op<ApplyResult>(delegate
            {
                if (pipe == null) return Refused(v.Setting, "Not connected to a mouse.");
                WriteDecision d = DecisionFor(v.Setting);
                if (!d.Allowed) return Refused(v.Setting, d.Reason);
                ApplyResult r = pipe.Apply(v);
                if (r.Status != ApplyStatus.Refused && r.Status != ApplyStatus.Unreadable) ReadLatest();
                RefreshNotice();
                Status = r.Message;
                return r;
            }, delegate(string why) { return Refused(v.Setting, why); });
        }

        public SelfTestResult Verify(Setting s)
        {
            return Op<SelfTestResult>(delegate
            {
                if (pipe == null) return Failed("Not connected to a mouse.");
                WriteDecision d = DecisionFor(s);
                if (!d.Allowed) return Failed(d.Reason);
                SelfTestResult r = SelfTest.Run(pipe, client, Current.Role, s, verified, Firmware);
                ReadLatest();
                RefreshNotice();
                Status = r.Message;
                return r;
            }, delegate(string why) { return Failed(why); });
        }

        // Reads the mouse and compares it with the stock snapshot; sends nothing but reads.
        public RestorePreview PreviewRestore()
        {
            return Op<RestorePreview>(delegate
            {
                RestorePreview p = new RestorePreview();
                if (pipe == null) { p.Error = "Not connected to a mouse."; return p; }
                p.StockPath = StockStore.PathFor(paths.StockDir, Current.Role, Firmware);
                IncaSnapshot stock; string err;
                if (!StockSaved || !StockRestore.TryLoad(paths.StockDir, Current.Role, Firmware, out stock, out err))
                {
                    StockRestore.TryLoad(paths.StockDir, Current.Role, Firmware, out stock, out err);
                    p.Error = err ?? "No stock snapshot is saved for this connection.";
                    return p;
                }
                IncaSnapshot now = IncaReader.ReadAll(client, Current.Role, false);
                p.Plan = StockRestore.Plan(stock, now, out p.Skipped);
                return p;
            }, delegate(string why) { RestorePreview p = new RestorePreview(); p.Error = why; return p; });
        }

        static AbReport Halted(Condition a, Condition b, string why)
        {
            AbReport r = new AbReport();
            r.ConditionA = a == null ? null : a.Name;
            r.ConditionB = b == null ? null : b.Name;
            r.Stopped = why;
            r.Restored = true;
            r.RestoreMessage = "Nothing was changed.";
            return r;
        }

        // Alternates two conditions on the connected mouse and compares how reports reach Windows. Every
        // setting involved must be unlocked first, so a locked run sends nothing at all; the runner puts the
        // original values back afterwards.
        public AbReport RunAb(Condition a, Condition b, int pairs, int seconds, IBenchHost host)
        {
            return Op<AbReport>(delegate
            {
                if (pipe == null) return Halted(a, b, "Not connected to a mouse.");
                if (pairs < 1 || pairs > 5) return Halted(a, b, "Choose 1 to 5 pairs.");
                if (seconds < 5 || seconds > 30) return Halted(a, b, "Choose 5 to 30 seconds per run.");
                int values = 0;
                foreach (Condition c in new Condition[] { a, b })
                    foreach (SettingValue v in c.Values)
                    {
                        values++;
                        WriteDecision d = DecisionFor(v.Setting);
                        if (!d.Allowed) return Halted(a, b, v.Setting + " is locked: " + d.Reason + " Nothing was changed.");
                        string why;
                        if (!IncaWrites.Validate(Current.Role, v.Setting, v.ToArgs(1), out why))
                            return Halted(a, b, v.Setting + " doesn't fit this connection: " + why + " Nothing was changed.");
                    }
                if (values == 0) return Halted(a, b, "There is nothing to compare.");
                AbReport rep = AbRunner.Run(pipe, client, Current.Role, a, b, pairs, seconds, host);
                ReadLatest();
                Status = rep.Stopped != null ? rep.Stopped : "A/B test finished. " + rep.RestoreMessage;
                return rep;
            }, delegate(string why) { return Halted(a, b, why); });
        }

        public List<ApplyResult> RestoreStock()
        {
            return Op<List<ApplyResult>>(delegate
            {
                RestoreNotes = new List<string>();
                if (pipe == null) return One(Refused(Setting.ActiveProfile, "Not connected to a mouse."));
                if (!settings.Acknowledged) return One(Refused(Setting.ActiveProfile, "Accept the untested-writes notice on the Tune page first: Restore stock writes to the mouse too. Nothing was changed."));
                IncaSnapshot stock; string err;
                if (!StockSaved || !StockRestore.TryLoad(paths.StockDir, Current.Role, Firmware, out stock, out err))
                {
                    StockRestore.TryLoad(paths.StockDir, Current.Role, Firmware, out stock, out err);
                    return One(Refused(Setting.ActiveProfile, err ?? "No stock snapshot is saved for this connection."));
                }
                IncaSnapshot now = IncaReader.ReadAll(client, Current.Role, false);
                List<string> skipped;
                List<SettingValue> plan = StockRestore.Plan(stock, now, out skipped);
                RestoreNotes = skipped;
                List<ApplyResult> results;
                restoring = true;
                try { results = StockRestore.Run(pipe, plan); }
                finally { restoring = false; }
                ReadLatest();
                RefreshNotice();
                int restored = 0;
                foreach (ApplyResult a in results) if (a.Ok) restored++;
                Status = results.Count == 0
                    ? (skipped.Count == 0 ? "The mouse already matches its stock snapshot." : skipped[0])
                    : "Restore finished: " + restored + " of " + results.Count + " setting(s) back at stock and read back.";
                return results;
            }, delegate(string why) { return One(Refused(Setting.ActiveProfile, why)); });
        }

        public List<ApplyResult> ApplyProfile(SettingProfile p)
        {
            return Op<List<ApplyResult>>(delegate
            {
                if (pipe == null) return One(Refused(Setting.ActiveProfile, "Not connected to a mouse."));
                List<string> problems = ProfileStore.Validate(p, Current.Role);
                if (problems.Count > 0) return One(Refused(Setting.ActiveProfile, "This profile doesn't fit this connection: " + string.Join("; ", problems.ToArray())));
                foreach (SettingValue v in p.Values)
                {
                    WriteDecision d = DecisionFor(v.Setting);
                    if (!d.Allowed) return One(Refused(v.Setting, v.Setting + " is locked: " + d.Reason + " Nothing was changed."));
                }
                IncaSnapshot now = IncaReader.ReadAll(client, Current.Role, false);
                List<SettingValue> todo = new List<SettingValue>();
                foreach (SettingValue v in p.Values)
                {
                    FieldReading f = now.Get(v.Setting);
                    SettingValue cur = f == null || f.RawHex == null || f.Error != null ? null : SettingValue.FromRaw(v.Setting, Compx.FromHex(f.RawHex));
                    if (cur != null && Compx.Hex(cur.Data) == Compx.Hex(v.Data)) continue;
                    todo.Add(v);
                }
                List<ApplyResult> results = pipe.ApplyBatch(todo);
                ReadLatest();
                RefreshNotice();
                Status = results.Count == 0 ? "The mouse already matches this profile." : "Profile applied: " + results.Count + " setting(s) processed.";
                return results;
            }, delegate(string why) { return One(Refused(Setting.ActiveProfile, why)); });
        }

        // ---- internals ---------------------------------------------------------------------------

        T Op<T>(Func<T> body, Func<string, T> quiet)
        {
            lock (gate)
            {
                if (inChanged.Value)
                    throw new InvalidOperationException("A Changed handler must not start a device operation.");
                if (busy) throw new InvalidOperationException("Another device operation is still running.");
                busy = true;
            }
            try
            {
                if (StayQuiet != null && StayQuiet()) return quiet(QuietMessage);
                return body();
            }
            finally
            {
                lock (gate) { busy = false; }
                Raise();
            }
        }

        void Raise()
        {
            Action handler = Changed;
            if (handler == null) return;
            bool previous = inChanged.Value;
            inChanged.Value = true;
            try { handler(); }
            finally { inChanged.Value = previous; }
        }

        void ReadLatest()
        {
            Latest = IncaReader.ReadAll(client, Current.Role, false);
        }

        void ReadAndKeepStock()
        {
            ReadLatest();
            FieldReading fw = Latest.Get(Setting.MouseFirmware);
            Firmware = fw != null && fw.RawHex != null && fw.Error == null
                ? IncaDecode.Firmware(Compx.FromHex(fw.RawHex), false).Version : null;
            if (Firmware == null)
            {
                StockSaved = false;
                StockMessage = "No stock snapshot: the firmware version could not be read.";
                return;
            }
            string msg;
            bool saved = StockStore.TrySave(Latest, paths.StockDir, out msg);
            string file = StockStore.PathFor(paths.StockDir, Current.Role, Firmware);
            // "Saved" means a file that loads and belongs to this connection: a corrupt one is no way back.
            IncaSnapshot onFile; string why;
            StockSaved = StockRestore.TryLoad(paths.StockDir, Current.Role, Firmware, out onFile, out why);
            if (StockSaved) StockMessage = !saved && !msg.Contains("already exists") ? "Stock snapshot on file (kept): " + file : msg;
            else if (File.Exists(file)) StockMessage = why + " PawTune never overwrites a stock file: move or delete it, then connect again to save a fresh snapshot.";
            else StockMessage = msg;
        }

        void RefreshNotice()
        {
            List<JournalEntry> open;
            try { open = journal.Unfinished(); }
            catch (Exception) { open = new List<JournalEntry>(); }
            if (open.Count == 0) { UnfinishedNotice = null; return; }
            List<string> parts = new List<string>();
            for (int i = 0; i < open.Count && i < 3; i++) parts.Add(open[i].Setting + " (" + open[i].Role + ", " + open[i].Utc + ")");
            UnfinishedNotice = "An earlier change never reported a result: " + string.Join("; ", parts.ToArray())
                + (open.Count > 3 ? " and " + (open.Count - 3) + " more" : "")
                + ". The mouse may hold an unexpected value; check it, or use Restore stock.";
        }

        void DropConnection()
        {
            Close(channel);
            channel = null; client = null; pipe = null;
            Current = null; Latest = null; Firmware = null; StockSaved = false; StockMessage = null;
        }

        static void Close(IFeatureChannel ch)
        {
            IDisposable d = ch as IDisposable;
            if (d != null) { try { d.Dispose(); } catch (Exception) { } }
        }

        static ApplyResult Refused(Setting s, string message)
        {
            ApplyResult r = new ApplyResult();
            r.Setting = s;
            r.Status = ApplyStatus.Refused;
            r.Message = message;
            return r;
        }

        static SelfTestResult Failed(string message)
        {
            SelfTestResult r = new SelfTestResult();
            r.Passed = false;
            r.Message = message;
            return r;
        }

        static List<ApplyResult> One(ApplyResult r)
        {
            List<ApplyResult> l = new List<ApplyResult>();
            l.Add(r);
            return l;
        }
    }
}
