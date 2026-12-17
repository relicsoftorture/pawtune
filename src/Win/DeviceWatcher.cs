using System;
using System.Windows.Forms;

namespace PawTune.Win
{
    // Tells the app that a device was plugged in or removed. Windows broadcasts WM_DEVICECHANGE to
    // top-level windows; this keeps one hidden. Messages are coalesced for 500 ms, the timer only runs
    // after a message, and nothing here touches a device. Create and dispose it on the UI thread.
    public sealed class DeviceWatcher : IDisposable
    {
        const int WM_DEVICECHANGE = 0x0219;
        readonly Action onChange;
        readonly Window window;
        readonly Timer timer = new Timer();

        public DeviceWatcher(Action onChange)
        {
            if (onChange == null) throw new ArgumentNullException("onChange");
            this.onChange = onChange;
            timer.Interval = 500;
            timer.Tick += delegate { timer.Stop(); this.onChange(); };
            window = new Window(this);
            CreateParams cp = new CreateParams();
            cp.Caption = "PawTune device watcher";
            window.CreateHandle(cp);
        }

        void Touched()
        {
            timer.Stop();
            timer.Start();
        }

        public void Dispose()
        {
            timer.Stop();
            timer.Dispose();
            window.DestroyHandle();
        }

        sealed class Window : NativeWindow
        {
            readonly DeviceWatcher owner;
            public Window(DeviceWatcher owner) { this.owner = owner; }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_DEVICECHANGE) owner.Touched();
                base.WndProc(ref m);
            }
        }
    }
}
