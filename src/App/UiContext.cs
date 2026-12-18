using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // Runs device work off the UI thread. One job at a time; `done` runs on the UI thread with the exception, if any.
    internal sealed class UiRunner
    {
        readonly Control owner;
        public event Action StateChanged;
        public bool Running { get; private set; }

        public UiRunner(Control owner) { this.owner = owner; }

        public bool Run(Action work, Action<Exception> done)
        {
            if (Running) return false;
            Running = true;
            Notify();
            ThreadPool.QueueUserWorkItem(delegate
            {
                Exception err = null;
                try { work(); }
                catch (Exception e) { err = e; }
                Post(delegate
                {
                    Running = false;
                    try { if (done != null) done(err); }
                    finally { Notify(); }
                });
            });
            return true;
        }

        void Notify() { Action a = StateChanged; if (a != null) a(); }

        public void Post(Action a)
        {
            try { if (owner.IsHandleCreated && !owner.IsDisposed) owner.BeginInvoke(a); }
            catch (InvalidOperationException) { }
        }
    }

    // Everything a page needs: the controller, the runner and a few shared lookups.
    internal sealed class UiContext
    {
        public AppController C;
        public UiRunner Runner;
        public MainForm Form;
        public AppPaths Paths;
        public bool Demo;
        public Func<bool> AuroraRunning = delegate { return false; };
        public Func<DeviceRole, SimulatedInca> DemoSim;         // demo only: the simulated mouse behind a connection (for the UI self-test)
        public Func<int> DemoHz = delegate { return 1000; };   // demo only: the simulated mouse's current polling rate
        public List<KeyValuePair<string, string>> Facts;        // environment facts, collected on demand
        public readonly Dictionary<DeviceRole, IncaSnapshot> Info = new Dictionary<DeviceRole, IncaSnapshot>();
        readonly object infoLock = new object();
        public string LastError;

        public bool CanAct { get { return !Runner.Running && !C.Busy; } }

        // A job is running (or a device operation is in flight): closing the window has to wait for it.
        public bool Working { get { return Runner.Running || C.Busy; } }

        // Set by a long job (the A/B test) while it runs: asks it to finish after its current step and put things back.
        public Action RequestStop;
        public void StopWork() { Action a = RequestStop; if (a != null) a(); }

        // Set by the main window: PawTune's own window is the one in front. Automatic reads (a plug or unplug) only
        // happen then, because the shell's full-screen check does not see borderless-window games.
        public Func<bool> WindowActive;
        public bool PendingDeviceChange;
        public bool TakePendingDeviceChange() { bool p = PendingDeviceChange; PendingDeviceChange = false; return p; }

        // The device watcher saw a plug or unplug. Reads the connections only if the window is in front and idle;
        // otherwise it is remembered and handled when the window is activated again.
        public bool OnDeviceChanged()
        {
            if (!CanAct || WindowActive == null || !WindowActive()) { PendingDeviceChange = true; return false; }
            PendingDeviceChange = false;
            Do(delegate { DetectAndConnect(); });
            return true;
        }

        public IncaSnapshot InfoFor(DeviceRole role)
        {
            lock (infoLock) { IncaSnapshot s; return Info.TryGetValue(role, out s) ? s : null; }
        }

        public void SetInfo(DeviceRole role, IncaSnapshot s)
        {
            lock (infoLock) { if (s == null) Info.Remove(role); else Info[role] = s; }
        }

        // Worker-thread job: list connections, connect to the best one if none is connected, and read the others.
        // Wireless comes first: it is the priority.
        public void DetectAndConnect()
        {
            C.Detect();
            if (C.Current == null)
            {
                DeviceEntry best = null;
                foreach (DeviceRole role in new DeviceRole[] { DeviceRole.Receiver8K, DeviceRole.Receiver1K, DeviceRole.Wired })
                    foreach (DeviceEntry e in C.Devices)
                        if (best == null && e.Role == role && e.Usable) best = e;
                if (best != null) C.Connect(best);
            }
            ReadOthers();
        }

        public void ReadOthers()
        {
            foreach (DeviceEntry e in C.Devices)
            {
                if (!e.Usable) continue;
                if (C.Current != null && e.Role == C.Current.Role) { SetInfo(e.Role, null); continue; }
                SetInfo(e.Role, C.ReadInfo(e));
            }
        }

        // Runs `work` on the worker, then refreshes every view. Errors land in the status strip.
        public bool Do(Action work)
        {
            return Runner.Run(work, delegate(Exception e)
            {
                if (e != null) LastError = "Unexpected problem: " + e.Message;
                Form.RefreshAll();
            });
        }

        // Same, with a callback on the UI thread before the refresh.
        public bool Do(Action work, Action onUi)
        {
            return Runner.Run(work, delegate(Exception e)
            {
                if (e != null) LastError = "Unexpected problem: " + e.Message;
                if (onUi != null) onUi();
                Form.RefreshAll();
            });
        }
    }
}
