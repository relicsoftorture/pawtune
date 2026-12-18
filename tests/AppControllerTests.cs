using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

static class AppControllerTests
{
    public static void Run()
    {
        Detect_ListsWiredAndWireless();
        Connect_SavesStockOnce_ThenKeepsIt();
        Connect_IncompleteRead_NoStock_WritesLocked();
        Connect_BootloaderEntry_RefusedAndNeverOpened();
        Connect_UnusableEntry_RefusedAndNeverOpened();
        Apply_BeforeAcknowledge_Refused_ZeroWrites();
        Ladder_Acknowledge_ThenDebounceLocked_VerifyAngle_ThenDebounceApplies();
        Ladder_WiredVerified_DoesNotUnlockReceiver();
        SelfTestPassed_FollowsTheSelfTestPerConnection();
        UnknownFirmware_Locks();
        UnfinishedJournal_SetsNotice();
        Reentrancy_ApplyInsideChangedHandler_Throws();
        Overlap_SecondOperationWhileBusy_Throws();
        StayQuiet_RefusesEverything_ZeroWireTraffic();
        ReadInfo_UsesReadOnlyPolicy();
        Apply_RefreshesLatest();
        RestoreStock_PutsSimBack();
        RestoreStock_NeedsTheNotice_NotTheSelfTest();
        RestoreStock_OneSettingRefused_OthersStillRestored();
        StockFile_Corrupt_Or_Foreign_KeepsWritesLocked();
        Changed_OverlappingRaises_DoNotStickTheReentrancyGuard();
        ApplyProfile_AllOrRollback();
        ApplyProfile_LockedSetting_ZeroWrites();
        Settings_CorruptFile_TreatedAsNotAcknowledged();
        Settings_AcknowledgePersists();
        Detect_DeviceGone_DropsTheConnection();
        Disconnect_LocksWrites();
    }

    public sealed class CountingProvider : IDeviceProvider
    {
        public readonly SimulatedProvider Inner = new SimulatedProvider();
        public readonly List<DeviceEntry> Extra = new List<DeviceEntry>();
        public int Opens;
        public CommandPolicy LastPolicy;
        public List<DeviceEntry> Detect()
        {
            List<DeviceEntry> l = Inner.Detect();
            l.AddRange(Extra);
            return l;
        }
        public IFeatureChannel Open(DeviceEntry e, CommandPolicy policy)
        {
            Opens++;
            LastPolicy = policy;
            return Inner.Open(e, policy);
        }
    }

    public sealed class Rig
    {
        public CountingProvider P = new CountingProvider();
        public string Stock = SimTest.TempDir(), Data = SimTest.TempDir();
        public AppPaths Paths;
        public AppController C;
        public Action SleepHook;
        public Rig()
        {
            Paths = new AppPaths(Stock, Data);
            C = New(Paths);
        }
        public AppController New(AppPaths paths)
        {
            AppController c = new AppController(P, paths, delegate(int ms) { if (SleepHook != null) SleepHook(); });
            c.Detect();
            return c;
        }
        public DeviceEntry Entry(DeviceRole r)
        {
            foreach (DeviceEntry e in C.Devices) if (e.Role == r) return e;
            throw new InvalidOperationException("no entry for " + r);
        }
        public SimulatedInca Sim(DeviceRole r) { return P.Inner.Sim(r); }
        public SimulatedInca ConnectWired()
        {
            T.Ok(C.Connect(Entry(DeviceRole.Wired)), "connect wired: " + C.Status);
            return Sim(DeviceRole.Wired);
        }
        // Acknowledge + angle-snapping self-test: the ladder every other write waits for.
        public void Unlock()
        {
            C.AcknowledgeWrites();
            SelfTestResult t = C.Verify(Setting.AngleSnapping);
            T.Ok(t.Passed, "unlock: angle-snapping self-test: " + t.Message);
        }
    }

    static string StockFile(Rig r, DeviceRole role) { return Path.Combine(r.Stock, "stock-" + role + "-0.0.0.19.json"); }

    static void Detect_ListsWiredAndWireless()
    {
        Rig r = new Rig();
        T.Eq(2, r.C.Devices.Count, "detect: two connections");
        T.Ok(r.Entry(DeviceRole.Wired).Usable && r.Entry(DeviceRole.Receiver8K).Usable, "detect: both usable");
        T.Ok(r.Entry(DeviceRole.Wired).Title != r.Entry(DeviceRole.Receiver8K).Title, "detect: wired and wireless are labelled separately");
        T.Ok(r.C.Current == null, "detect: nothing is connected yet");
    }

    static void Connect_SavesStockOnce_ThenKeepsIt()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        T.Ok(r.C.StockSaved, "stock: saved after the first clean read: " + r.C.StockMessage);
        T.Eq("0.0.0.19", r.C.Firmware, "stock: firmware read");
        T.Ok(File.Exists(StockFile(r, DeviceRole.Wired)), "stock: file exists");
        string first = File.ReadAllText(StockFile(r, DeviceRole.Wired));
        sim.Set(Setting.Debounce, Compx.FromHex("01 05"));
        T.Ok(r.C.Connect(r.Entry(DeviceRole.Wired)), "stock: reconnect");
        T.Eq(first, File.ReadAllText(StockFile(r, DeviceRole.Wired)), "stock: the first snapshot is never overwritten");
        T.Ok(r.C.StockSaved, "stock: still counted as saved");
        T.Eq(0, sim.Writes, "stock: connecting writes nothing");
    }

    static void Connect_IncompleteRead_NoStock_WritesLocked()
    {
        Rig r = new Rig();
        r.Sim(DeviceRole.Wired).LinkDown = true;
        r.C.Connect(r.Entry(DeviceRole.Wired));
        r.C.AcknowledgeWrites();
        T.Ok(!r.C.StockSaved, "incomplete: no stock");
        T.Eq(0, Directory.GetFiles(r.Stock).Length, "incomplete: nothing written to the stock folder");
        WriteDecision d = r.C.DecisionFor(Setting.AngleSnapping);
        T.Ok(!d.Allowed && d.Reason != null, "incomplete: writes stay locked: " + d.Reason);
        T.Eq(0, r.Sim(DeviceRole.Wired).Writes, "incomplete: nothing written to the mouse");
    }

    static void Connect_BootloaderEntry_RefusedAndNeverOpened()
    {
        Rig r = new Rig();
        DeviceEntry boot = new DeviceEntry();
        boot.Role = DeviceRole.MouseBootloader;
        boot.Title = "Bootloader";
        boot.Usable = true; // even a provider that wrongly says usable must not get a channel opened
        boot.Config = new HidInterfaceInfo();
        r.P.Extra.Add(boot);
        r.C.Detect();
        T.Ok(!r.C.Connect(boot), "bootloader: refused");
        T.Eq(0, r.P.Opens, "bootloader: the provider's Open is never called");
        DeviceEntry unknown = new DeviceEntry();
        unknown.Role = DeviceRole.Unknown; unknown.Usable = true; unknown.Config = new HidInterfaceInfo();
        T.Ok(!r.C.Connect(unknown), "unknown role: refused");
        T.Eq(0, r.P.Opens, "unknown role: never opened");
    }

    static void Connect_UnusableEntry_RefusedAndNeverOpened()
    {
        Rig r = new Rig();
        DeviceEntry e = new DeviceEntry();
        e.Role = DeviceRole.Wired; e.Usable = false; e.Problem = "Config interface (MI_02, usage page 0xFFFF) not found.";
        T.Ok(!r.C.Connect(e), "unusable: refused");
        T.Eq(0, r.P.Opens, "unusable: never opened");
        T.Ok(r.C.Status.Contains("MI_02"), "unusable: the reason is shown: " + r.C.Status);
    }

    static void Apply_BeforeAcknowledge_Refused_ZeroWrites()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        ApplyResult a = r.C.Apply(SettingValue.Flag(Setting.AngleSnapping, true));
        T.Eq(ApplyStatus.Refused, a.Status, "unacknowledged: refused: " + a.Message);
        T.Eq(0, sim.Writes, "unacknowledged: zero writes");
        T.Ok(a.Message.ToLowerInvariant().Contains("notice"), "unacknowledged: says what to do: " + a.Message);
    }

    static void Ladder_Acknowledge_ThenDebounceLocked_VerifyAngle_ThenDebounceApplies()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        r.C.AcknowledgeWrites();
        T.Ok(r.C.DecisionFor(Setting.AngleSnapping).Allowed, "ladder: angle snapping is the first rung");
        T.Ok(!r.C.DecisionFor(Setting.Debounce).Allowed, "ladder: debounce is still locked");
        T.Eq(Badge.Experimental, r.C.BadgeFor(Setting.Debounce), "ladder: experimental before verification");
        ApplyResult early = r.C.Apply(SettingValue.DebounceMs(4));
        T.Eq(ApplyStatus.Refused, early.Status, "ladder: debounce refused before the self-test");
        T.Eq(0, sim.Writes, "ladder: and nothing was sent");

        SelfTestResult t = r.C.Verify(Setting.AngleSnapping);
        T.Ok(t.Passed, "ladder: self-test: " + t.Message);
        T.Eq(Badge.StoredOnly, r.C.BadgeFor(Setting.AngleSnapping), "ladder: angle snapping is Stored only (read back and restored; no PawTune test measures its effect)");
        T.Ok(File.Exists(r.Paths.Verified), "ladder: verified.json written");
        T.Ok(r.C.DecisionFor(Setting.Debounce).Allowed, "ladder: debounce unlocked");
        ApplyResult ok = r.C.Apply(SettingValue.DebounceMs(4));
        T.Eq(ApplyStatus.Applied, ok.Status, "ladder: debounce applied: " + ok.Message);
        T.Eq("01 04", Compx.Hex(sim.Get(Setting.Debounce)), "ladder: debounce on the mouse");
    }

    static void Ladder_WiredVerified_DoesNotUnlockReceiver()
    {
        Rig r = new Rig();
        r.ConnectWired();
        r.Unlock();
        T.Ok(r.C.DecisionFor(Setting.Debounce).Allowed, "per-connection: wired debounce unlocked");
        T.Ok(r.C.Connect(r.Entry(DeviceRole.Receiver8K)), "per-connection: connect receiver: " + r.C.Status);
        WriteDecision d = r.C.DecisionFor(Setting.Debounce);
        T.Ok(!d.Allowed && d.Reason.Contains("self-test"), "per-connection: the receiver needs its own self-test: " + d.Reason);
        T.Ok(r.C.DecisionFor(Setting.AngleSnapping).Allowed, "per-connection: but its first rung is open");
    }

    // The Safety checklist and the Tune ladder ask "did the angle-snapping self-test pass on this connection?".
    // That must not depend on the badge, which says StoredOnly once it passed.
    static void SelfTestPassed_FollowsTheSelfTestPerConnection()
    {
        Rig r = new Rig();
        T.Ok(!r.C.SelfTestPassed, "selftest flag: false with nothing connected");
        r.ConnectWired();
        r.C.AcknowledgeWrites();
        T.Ok(!r.C.SelfTestPassed, "selftest flag: false before the self-test");
        SelfTestResult t = r.C.Verify(Setting.AngleSnapping);
        T.Ok(t.Passed, "selftest flag: self-test: " + t.Message);
        T.Ok(r.C.SelfTestPassed, "selftest flag: true after it passed, although the badge reads " + r.C.BadgeFor(Setting.AngleSnapping));
        T.Ok(r.C.Connect(r.Entry(DeviceRole.Receiver8K)), "selftest flag: connect receiver: " + r.C.Status);
        T.Ok(!r.C.SelfTestPassed, "selftest flag: the receiver has not passed its own self-test");
    }

    static void UnknownFirmware_Locks()
    {
        Rig r = new Rig();
        r.Sim(DeviceRole.Wired).Set(Setting.MouseFirmware, Compx.FromHex("00 00"));
        r.C.Connect(r.Entry(DeviceRole.Wired));
        r.C.AcknowledgeWrites();
        T.Ok(r.C.Firmware == null, "firmware: unknown");
        WriteDecision d = r.C.DecisionFor(Setting.AngleSnapping);
        T.Ok(!d.Allowed && d.Reason.Contains("firmware"), "firmware: locked with a reason: " + d.Reason);
        ApplyResult a = r.C.Apply(SettingValue.Flag(Setting.AngleSnapping, true));
        T.Eq(ApplyStatus.Refused, a.Status, "firmware: apply refused");
        T.Eq(0, r.Sim(DeviceRole.Wired).Writes, "firmware: zero writes");
    }

    static void UnfinishedJournal_SetsNotice()
    {
        Rig r = new Rig();
        Journal j = new Journal(r.Paths.Journal);
        j.BeginWrite(DeviceRole.Wired, Setting.Debounce, new byte[] { 1, 0 }, new byte[] { 1, 4 });
        AppController c = r.New(r.Paths);
        T.Ok(c.UnfinishedNotice != null && c.UnfinishedNotice.Contains("Debounce"), "journal: notice names the setting: " + c.UnfinishedNotice);
        T.Ok(r.C.UnfinishedNotice == null, "journal: a clean start has no notice");
    }

    static void Reentrancy_ApplyInsideChangedHandler_Throws()
    {
        Rig r = new Rig();
        r.ConnectWired();
        r.C.AcknowledgeWrites();
        bool threw = false;
        r.C.Changed += delegate
        {
            try { r.C.Apply(SettingValue.Flag(Setting.AngleSnapping, true)); }
            catch (InvalidOperationException) { threw = true; }
        };
        r.C.Refresh();
        T.Ok(threw, "reentrancy: an operation started from a Changed handler throws");
        T.Eq(0, r.Sim(DeviceRole.Wired).Writes, "reentrancy: and wrote nothing");
    }

    static void Overlap_SecondOperationWhileBusy_Throws()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        sim.PendingPolls = 2; // forces the client to sleep between polls: a point where the first operation is mid-flight
        bool threw = false, busyDuring = false;
        r.SleepHook = delegate
        {
            busyDuring = r.C.Busy;
            try { r.C.Refresh(); } catch (InvalidOperationException) { threw = true; }
        };
        r.C.Refresh();
        r.SleepHook = null;
        T.Ok(busyDuring, "overlap: Busy is true while an operation runs");
        T.Ok(threw, "overlap: a second concurrent operation throws");
        T.Ok(!r.C.Busy, "overlap: Busy clears afterwards");
    }

    static void StayQuiet_RefusesEverything_ZeroWireTraffic()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        r.Unlock();
        int before = sim.WireLog.Count, opens = r.P.Opens;
        r.C.StayQuiet = delegate { return true; };
        ApplyResult a = r.C.Apply(SettingValue.DebounceMs(4));
        T.Eq(ApplyStatus.Refused, a.Status, "quiet: apply refused");
        T.Ok(a.Message.ToLowerInvariant().Contains("quiet"), "quiet: says why: " + a.Message);
        T.Ok(!r.C.Verify(Setting.AngleSnapping).Passed, "quiet: verify refused");
        T.Eq(ApplyStatus.Refused, r.C.RestoreStock()[0].Status, "quiet: restore refused");
        SettingProfile p = new SettingProfile(); p.Name = "x"; p.Values.Add(SettingValue.DebounceMs(4));
        T.Eq(ApplyStatus.Refused, r.C.ApplyProfile(p)[0].Status, "quiet: profile refused");
        T.Ok(r.C.ReadInfo(r.Entry(DeviceRole.Receiver8K)) == null, "quiet: read-only info refused too");
        r.C.Refresh();
        T.Ok(!r.C.Connect(r.Entry(DeviceRole.Receiver8K)), "quiet: connect refused");
        T.Eq(before, sim.WireLog.Count, "quiet: zero wire traffic on the connected mouse");
        T.Eq(0, r.Sim(DeviceRole.Receiver8K).WireLog.Count, "quiet: zero wire traffic on the other connection");
        T.Eq(opens, r.P.Opens, "quiet: no channel was opened");
        r.C.StayQuiet = null;
        T.Eq(ApplyStatus.Applied, r.C.Apply(SettingValue.DebounceMs(4)).Status, "quiet: works again once the game is gone");
    }

    static void ReadInfo_UsesReadOnlyPolicy()
    {
        Rig r = new Rig();
        IncaSnapshot snap = r.C.ReadInfo(r.Entry(DeviceRole.Receiver8K));
        T.Ok(snap != null && snap.Get(Setting.MouseFirmware) != null && snap.Get(Setting.MouseFirmware).RawHex != null, "info: the snapshot is read");
        T.Ok(snap.Role == DeviceRole.Receiver8K, "info: role recorded");
        T.Ok(r.C.Current == null, "info: reading info does not connect");
        string why;
        CompxRequest write = new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x08, 2, 1, 4);
        T.Ok(!r.P.LastPolicy.Allows(write, out why), "info: a write through that channel is refused");
        T.Ok(why.Contains("read-only"), "info: because the policy is read-only: " + why);
        T.Eq(0, r.Sim(DeviceRole.Receiver8K).Writes, "info: zero writes");
    }

    static void Apply_RefreshesLatest()
    {
        Rig r = new Rig();
        r.ConnectWired();
        r.Unlock();
        T.Eq(ApplyStatus.Applied, r.C.Apply(SettingValue.DebounceMs(4)).Status, "latest: applied");
        T.Eq("01 04", r.C.Latest.Get(Setting.Debounce).RawHex, "latest: the displayed snapshot shows the new value");
    }

    static void RestoreStock_PutsSimBack()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        r.Unlock();
        string original = Compx.Hex(sim.Get(Setting.Debounce));
        r.C.Apply(SettingValue.DebounceMs(4));
        r.C.Apply(SettingValue.Flag(Setting.MotionSync, true));
        T.Ok(Compx.Hex(sim.Get(Setting.Debounce)) != original, "restore: the mouse was changed");
        List<ApplyResult> results = r.C.RestoreStock();
        T.Ok(results.Count >= 2, "restore: both changes are put back");
        foreach (ApplyResult a in results) T.Eq(ApplyStatus.Applied, a.Status, "restore: " + a.Setting + ": " + a.Message);
        T.Eq(original, Compx.Hex(sim.Get(Setting.Debounce)), "restore: debounce back");
        T.Eq("01 00", Compx.Hex(sim.Get(Setting.MotionSync)), "restore: motion sync back");
        T.Eq(0, r.C.RestoreStock().Count, "restore: a second restore has nothing to do");
    }

    // Restore needs the accepted notice (it writes), but not the angle-snapping ladder (it is the way back).
    static void RestoreStock_NeedsTheNotice_NotTheSelfTest()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();               // saves the stock snapshot
        sim.Set(Setting.Debounce, Compx.FromHex("01 07"));  // changed behind PawTune's back (Aurora, or a crash)
        AppController fresh = r.New(new AppPaths(r.Stock, SimTest.TempDir())); // new data dir: no acknowledgement, nothing verified
        T.Ok(fresh.Connect(r.Entry(DeviceRole.Wired)), "fresh restore: connect");
        int before = sim.Writes;
        List<ApplyResult> refused = fresh.RestoreStock();
        T.Ok(refused.Count == 1 && refused[0].Status == ApplyStatus.Refused, "fresh restore: refused before the notice is accepted");
        T.Ok(refused.Count == 1 && refused[0].Message != null && refused[0].Message.ToLowerInvariant().Contains("notice"), "fresh restore: the reason names the notice");
        T.Eq(before, sim.Writes, "fresh restore: and nothing was written");
        T.Ok(!fresh.RestoreAvailable, "fresh restore: the Restore button state says it is not available yet");
        fresh.AcknowledgeWrites();
        T.Ok(fresh.RestoreAvailable, "fresh restore: available once the notice is accepted");
        T.Ok(!fresh.DecisionFor(Setting.Debounce).Allowed, "fresh restore: ordinary writes are still locked behind the self-test");
        List<ApplyResult> results = fresh.RestoreStock();
        T.Eq(1, results.Count, "fresh restore: one value to put back");
        if (results.Count > 0) T.Eq(ApplyStatus.Applied, results[0].Status, "fresh restore: applied: " + results[0].Message);
        T.Eq("01 00", Compx.Hex(sim.Get(Setting.Debounce)), "fresh restore: back at stock");
        T.Ok(!fresh.DecisionFor(Setting.Debounce).Allowed, "fresh restore: and the lock is back on afterwards");
    }

    static void RestoreStock_OneSettingRefused_OthersStillRestored()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        r.Unlock();
        r.C.Apply(SettingValue.DebounceMs(4));
        r.C.Apply(SettingValue.Flag(Setting.MotionSync, true));
        sim.IgnoredSettings.Add(Setting.MotionSync);        // the mouse now keeps its value for this one
        int before = sim.Writes;
        List<ApplyResult> results = r.C.RestoreStock();
        T.Eq(2, results.Count, "partial: both settings tried");
        T.Eq("01 00", Compx.Hex(sim.Get(Setting.Debounce)), "partial: debounce is at stock");
        T.Eq(2, sim.Writes - before, "partial: no extra undo writes");
        bool sawFailure = false;
        foreach (ApplyResult a in results) if (a.Setting == Setting.MotionSync && a.Status == ApplyStatus.NotApplied) sawFailure = true;
        T.Ok(sawFailure, "partial: motion sync is reported as not applied");
        T.Ok(r.C.Status.Contains("1 of 2"), "partial: the status line counts what went back: " + r.C.Status);
    }

    // A stock file that cannot be used to go back must not count as "a way back" for the write gate.
    static void StockFile_Corrupt_Or_Foreign_KeepsWritesLocked()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        string file = StockFile(r, DeviceRole.Wired);
        string good = File.ReadAllText(file);
        foreach (string bad in new string[] { "garbage{", good.Replace("\"Wired\"", "\"Receiver8K\"") })
        {
            File.WriteAllText(file, bad);
            AppController fresh = r.New(new AppPaths(r.Stock, SimTest.TempDir()));
            T.Ok(fresh.Connect(r.Entry(DeviceRole.Wired)), "bad stock: connect still works (reads are fine)");
            T.Ok(!fresh.StockSaved, "bad stock: not counted as saved");
            T.Ok(fresh.StockMessage != null && fresh.StockMessage.Contains("not valid"), "bad stock: the reason is shown: " + fresh.StockMessage);
            fresh.AcknowledgeWrites();
            int before = sim.Writes;
            T.Ok(!fresh.DecisionFor(Setting.AngleSnapping).Allowed, "bad stock: even the first rung stays locked");
            T.Eq(ApplyStatus.Refused, fresh.Apply(SettingValue.Flag(Setting.AngleSnapping, true)).Status, "bad stock: the write is refused");
            T.Eq(ApplyStatus.Refused, fresh.RestoreStock()[0].Status, "bad stock: restore is refused, with a reason");
            T.Eq(before, sim.Writes, "bad stock: nothing was written");
        }
    }

    // Two operations on different threads can both be inside their Changed handlers; leaving them in either
    // order must leave nobody marked as "inside a handler", or a later operation on that thread throws.
    static void Changed_OverlappingRaises_DoNotStickTheReentrancyGuard()
    {
        Rig r = new Rig();
        r.ConnectWired();
        System.Threading.ManualResetEvent t1In = new System.Threading.ManualResetEvent(false), t2In = new System.Threading.ManualResetEvent(false);
        System.Threading.ManualResetEvent t1Go = new System.Threading.ManualResetEvent(false), t2Go = new System.Threading.ManualResetEvent(false);
        System.Threading.ManualResetEvent again = new System.Threading.ManualResetEvent(false);
        int t1Id = -1, t2Id = -1; bool t1Blocking = true; Exception second = null;
        r.C.Changed += delegate
        {
            int me = System.Threading.Thread.CurrentThread.ManagedThreadId;
            if (me == t1Id && t1Blocking) { t1Blocking = false; t1In.Set(); t1Go.WaitOne(5000); }
            else if (me == t2Id) { t2In.Set(); t2Go.WaitOne(5000); }
        };
        System.Threading.Thread t1 = new System.Threading.Thread(delegate()
        {
            t1Id = System.Threading.Thread.CurrentThread.ManagedThreadId;
            r.C.Refresh();                       // blocks inside its Changed handler
            again.WaitOne(5000);
            try { r.C.Refresh(); } catch (Exception e) { second = e; }
        });
        System.Threading.Thread t2 = new System.Threading.Thread(delegate()
        {
            t2Id = System.Threading.Thread.CurrentThread.ManagedThreadId;
            r.C.Refresh();
        });
        t1.Start();
        T.Ok(t1In.WaitOne(5000), "overlap: the first thread reached its handler");
        t2.Start();
        T.Ok(t2In.WaitOne(5000), "overlap: the second thread reached its handler while the first was still inside");
        t1Go.Set(); t1.Join(0);                  // the first one leaves its handler first ...
        System.Threading.Thread.Sleep(200);
        t2Go.Set(); t2.Join(5000);               // ... the second one last
        again.Set(); t1.Join(5000);
        T.Ok(second == null, "overlap: a later operation on the first thread is not refused as re-entrant: " + (second == null ? "" : second.Message));
    }

    static void ApplyProfile_AllOrRollback()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        r.Unlock();
        sim.IgnoredSettings.Add(Setting.MotionSync);
        SettingProfile p = new SettingProfile();
        p.Name = "test";
        p.Values.Add(SettingValue.DebounceMs(3));
        p.Values.Add(SettingValue.Flag(Setting.RippleControl, true));
        p.Values.Add(SettingValue.Flag(Setting.MotionSync, true));
        List<ApplyResult> results = r.C.ApplyProfile(p);
        T.Eq(3, results.Count, "profile: three results");
        T.Eq(ApplyStatus.BatchRolledBack, results[0].Status, "profile: first undone");
        T.Eq(ApplyStatus.BatchRolledBack, results[1].Status, "profile: second undone");
        T.Eq(ApplyStatus.NotApplied, results[2].Status, "profile: third is the one that failed");
        T.Eq("01 00", Compx.Hex(sim.Get(Setting.Debounce)), "profile: debounce back");
        T.Eq("01 00", Compx.Hex(sim.Get(Setting.RippleControl)), "profile: ripple back");
    }

    static void ApplyProfile_LockedSetting_ZeroWrites()
    {
        Rig r = new Rig();
        SimulatedInca sim = r.ConnectWired();
        r.C.AcknowledgeWrites(); // angle snapping still unverified: debounce is locked
        SettingProfile p = new SettingProfile();
        p.Name = "locked";
        p.Values.Add(SettingValue.Flag(Setting.AngleSnapping, true));
        p.Values.Add(SettingValue.DebounceMs(3));
        List<ApplyResult> results = r.C.ApplyProfile(p);
        T.Eq(1, results.Count, "locked profile: one refusal");
        T.Eq(ApplyStatus.Refused, results[0].Status, "locked profile: refused: " + results[0].Message);
        T.Eq(0, sim.Writes, "locked profile: nothing written, not even the allowed first value");
    }

    static void Settings_CorruptFile_TreatedAsNotAcknowledged()
    {
        Rig r = new Rig();
        File.WriteAllText(r.Paths.Settings, "{{{ not json");
        AppController c = r.New(r.Paths);
        T.Ok(!c.Acknowledged, "settings: a corrupt file means not acknowledged");
        c.Connect(r.Entry(DeviceRole.Wired));
        T.Ok(!c.DecisionFor(Setting.AngleSnapping).Allowed, "settings: writes stay locked");
        c.AcknowledgeWrites();
        T.Ok(c.Acknowledged, "settings: acknowledging works afterwards");
    }

    static void Settings_AcknowledgePersists()
    {
        Rig r = new Rig();
        r.C.AcknowledgeWrites();
        AppController again = r.New(r.Paths);
        T.Ok(again.Acknowledged, "settings: the acknowledgement survives a restart");
        AppController other = r.New(new AppPaths(r.Stock, SimTest.TempDir()));
        T.Ok(!other.Acknowledged, "settings: a new data folder starts unacknowledged");
    }

    static void Detect_DeviceGone_DropsTheConnection()
    {
        Rig r = new Rig();
        r.ConnectWired();
        r.Unlock();
        T.Ok(r.C.DecisionFor(Setting.Debounce).Allowed, "gone: writes were open");
        r.P.Inner.Unplug(DeviceRole.Wired);
        r.C.Detect();
        T.Ok(r.C.Current == null, "gone: the connection is dropped");
        T.Ok(!r.C.DecisionFor(Setting.Debounce).Allowed, "gone: writes are locked again");
        ApplyResult a = r.C.Apply(SettingValue.DebounceMs(4));
        T.Eq(ApplyStatus.Refused, a.Status, "gone: apply refused");
        T.Eq(1, r.C.Devices.Count, "gone: only the receiver is listed");
        r.P.Inner.Plug(DeviceRole.Wired);
        r.C.Detect();
        T.Eq(2, r.C.Devices.Count, "gone: plugging it back lists it again");
    }

    static void Disconnect_LocksWrites()
    {
        Rig r = new Rig();
        r.ConnectWired();
        r.Unlock();
        r.C.Disconnect();
        T.Ok(r.C.Current == null && r.C.Latest == null, "disconnect: nothing is held");
        T.Ok(!r.C.DecisionFor(Setting.AngleSnapping).Allowed, "disconnect: locked");
    }
}
