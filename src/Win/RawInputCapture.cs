using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.Win
{
    // Foreground-only Raw Input capture. Registered only while its own window exists (flags 0, no
    // RIDEV_INPUTSINK), unregistered on close; there is no background listener. Each WM_INPUT is
    // stamped with QPC (Stopwatch) first. These are host processing times: Raw Input carries no
    // device timestamps, and a busy message loop can deliver several reports back to back.
    public static class RawInputCapture
    {
        public static RawCapture Run(int seconds, string deviceFilter)
        {
            return Run(seconds, deviceFilter, null, null);
        }

        // `title` and `instruction` tell the user what to do during this particular test (move, stay still, click).
        // Safe to call from a worker thread: a non-STA caller gets its own STA thread with its own message loop,
        // so the app's UI thread is never blocked and no second message loop starts on it.
        public static RawCapture Run(int seconds, string deviceFilter, string title, string instruction)
        {
            if (seconds < 1) seconds = 1;
            RawCapture result = null;
            ThreadStart body = delegate
            {
                using (CaptureForm f = new CaptureForm(seconds, deviceFilter, title, instruction))
                {
                    Application.Run(f);
                    result = f.Result();
                }
            };
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA) body();
            else
            {
                Thread t = new Thread(body);
                t.SetApartmentState(ApartmentState.STA);
                t.Start();
                t.Join();
            }
            return result;
        }

        sealed class DeviceStamps
        {
            public string Name;
            public bool Matches;
            public long[] Ticks;
            public int[] Dx, Dy;
            public ushort[] Buttons;
            public int Count;
        }

        sealed class CaptureForm : Form
        {
            readonly int seconds;
            readonly string filter;
            readonly string instruction;
            readonly int capacity;
            readonly Dictionary<IntPtr, DeviceStamps> devices = new Dictionary<IntPtr, DeviceStamps>();
            readonly System.Windows.Forms.Timer stopTimer = new System.Windows.Forms.Timer();
            readonly System.Windows.Forms.Timer uiTimer = new System.Windows.Forms.Timer();
            readonly Label status = new Label();
            readonly uint headerSize = (uint)Marshal.SizeOf(typeof(Native.RAWINPUTHEADER));
            bool registered, everActive, focusLost;
            long started, ended;
            int unreadable; // reports whose motion/buttons could not be read, so deltas are not trustworthy
            readonly uint mouseSize = (uint)Marshal.SizeOf(typeof(Native.RAWINPUTMOUSE));

            public CaptureForm(int seconds, string filter, string title, string instruction)
            {
                this.seconds = seconds;
                this.filter = filter ?? "";
                this.instruction = string.IsNullOrEmpty(instruction) ? "Click here, then keep moving the INCA in circles." : instruction;
                capacity = Math.Min(seconds, 600) * 16000 + 1024; // 2x headroom over 8000 reports/s
                Text = string.IsNullOrEmpty(title) ? "PawTune: move the INCA in circles until this closes" : title;
                TopMost = true;
                StartPosition = FormStartPosition.CenterScreen;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                ClientSize = new Size(460, 130);
                status.Dock = DockStyle.Fill;
                status.TextAlign = ContentAlignment.MiddleCenter;
                status.Font = new Font("Segoe UI", 11f);
                status.Text = this.instruction;
                Controls.Add(status);
                stopTimer.Interval = seconds * 1000;
                stopTimer.Tick += delegate { Close(); };
                uiTimer.Interval = 250;
                uiTimer.Tick += delegate { UpdateStatus(); };
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                Native.RAWINPUTDEVICE[] rid = new Native.RAWINPUTDEVICE[1];
                rid[0].usUsagePage = 0x01; // Generic Desktop
                rid[0].usUsage = 0x02;     // Mouse
                rid[0].dwFlags = 0;        // foreground only
                rid[0].hwndTarget = Handle;
                registered = Native.RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE)));
                if (!registered) status.Text = "Raw Input registration failed (error " + Marshal.GetLastWin32Error() + ").";
            }

            protected override void OnShown(EventArgs e)
            {
                base.OnShown(e);
                Activate();
                started = Stopwatch.GetTimestamp();
                stopTimer.Start();
                uiTimer.Start();
            }

            protected override void OnActivated(EventArgs e) { base.OnActivated(e); everActive = true; }

            protected override void OnDeactivate(EventArgs e)
            {
                base.OnDeactivate(e);
                if (stopTimer.Enabled) focusLost = true;
            }

            protected override void OnFormClosing(FormClosingEventArgs e)
            {
                stopTimer.Stop();
                uiTimer.Stop();
                if (started != 0 && ended == 0) ended = Stopwatch.GetTimestamp();
                if (registered)
                {
                    Native.RAWINPUTDEVICE[] rid = new Native.RAWINPUTDEVICE[1];
                    rid[0].usUsagePage = 0x01;
                    rid[0].usUsage = 0x02;
                    rid[0].dwFlags = Native.RIDEV_REMOVE;
                    rid[0].hwndTarget = IntPtr.Zero;
                    Native.RegisterRawInputDevices(rid, 1, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE)));
                    registered = false;
                }
                base.OnFormClosing(e);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == Native.WM_INPUT)
                {
                    long now = Stopwatch.GetTimestamp();
                    Native.RAWINPUTMOUSE mouse;
                    uint size = mouseSize;
                    if (Native.GetRawInputMouse(m.LParam, Native.RID_INPUT, out mouse, ref size, headerSize) != unchecked((uint)-1)
                        && mouse.header.dwType == Native.RIM_TYPEMOUSE)
                        Stamp(mouse.header.hDevice, now, mouse.lLastX, mouse.lLastY, mouse.usButtonFlags,
                            (mouse.usFlags & Native.MOUSE_MOVE_ABSOLUTE) != 0);
                    else
                    {
                        // Keep the timestamp (polling stats still hold) but remember that motion was not read.
                        Native.RAWINPUTHEADER h;
                        uint hsize = headerSize;
                        if (Native.GetRawInputData(m.LParam, Native.RID_HEADER, out h, ref hsize, headerSize) != unchecked((uint)-1))
                            Stamp(h.hDevice, now, 0, 0, 0, true);
                    }
                }
                base.WndProc(ref m); // DefWindowProc cleans up the raw input buffer
            }

            void Stamp(IntPtr device, long now, int dx, int dy, ushort buttons, bool unreadableMotion)
            {
                DeviceStamps d;
                if (!devices.TryGetValue(device, out d))
                {
                    d = new DeviceStamps();
                    d.Name = DeviceName(device);
                    d.Matches = d.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (d.Matches)
                    {
                        d.Ticks = new long[capacity];
                        d.Dx = new int[capacity];
                        d.Dy = new int[capacity];
                        d.Buttons = new ushort[capacity];
                    }
                    devices[device] = d;
                }
                if (d.Matches && d.Count < d.Ticks.Length)
                {
                    d.Ticks[d.Count] = now;
                    d.Dx[d.Count] = dx;
                    d.Dy[d.Count] = dy;
                    d.Buttons[d.Count] = buttons;
                    if (unreadableMotion) unreadable++;
                }
                d.Count++;
            }

            static string DeviceName(IntPtr device)
            {
                uint chars = 0;
                Native.GetRawInputDeviceInfoW(device, Native.RIDI_DEVICENAME, null, ref chars);
                if (chars == 0 || chars > 4096) return "";
                StringBuilder sb = new StringBuilder((int)chars + 1);
                return Native.GetRawInputDeviceInfoW(device, Native.RIDI_DEVICENAME, sb, ref chars) == unchecked((uint)-1) ? "" : sb.ToString();
            }

            DeviceStamps Busiest()
            {
                DeviceStamps best = null;
                foreach (DeviceStamps d in devices.Values)
                    if (d.Matches && (best == null || d.Count > best.Count)) best = d;
                return best;
            }

            void UpdateStatus()
            {
                DeviceStamps b = Busiest();
                double elapsed = (Stopwatch.GetTimestamp() - started) / (double)Stopwatch.Frequency;
                status.Text = instruction + "\n" + (b == null ? "No INCA reports yet" : b.Count + " INCA reports")
                    + "   (" + Math.Max(0, seconds - (int)elapsed) + " s left)";
            }

            public RawCapture Result()
            {
                RawCapture c = new RawCapture();
                c.TicksPerSecond = Stopwatch.Frequency;
                c.FocusLost = focusLost || !everActive;
                if (started != 0)
                    c.WindowSeconds = ((ended != 0 ? ended : Stopwatch.GetTimestamp()) - started) / (double)Stopwatch.Frequency;
                DeviceStamps b = Busiest();
                if (b != null)
                {
                    c.Ticks = b.Ticks;
                    c.Count = Math.Min(b.Count, b.Ticks.Length);
                    c.DeviceName = b.Name;
                    if (unreadable == 0)
                    {
                        c.Dx = b.Dx;
                        c.Dy = b.Dy;
                        c.Buttons = b.Buttons;
                    }
                }
                else c.Ticks = new long[0];
                foreach (DeviceStamps d in devices.Values)
                {
                    string key = d.Name.Length > 0 ? d.Name : "(unnamed device)";
                    int prev;
                    c.ReportsPerDevice.TryGetValue(key, out prev);
                    c.ReportsPerDevice[key] = prev + d.Count;
                }
                return c;
            }
        }
    }
}
