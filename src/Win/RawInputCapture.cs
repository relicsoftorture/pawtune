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
            if (seconds < 1) seconds = 1;
            RawCapture result = null;
            ThreadStart body = delegate
            {
                using (CaptureForm f = new CaptureForm(seconds, deviceFilter))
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
            public int Count;
        }

        sealed class CaptureForm : Form
        {
            readonly int seconds;
            readonly string filter;
            readonly int capacity;
            readonly Dictionary<IntPtr, DeviceStamps> devices = new Dictionary<IntPtr, DeviceStamps>();
            readonly System.Windows.Forms.Timer stopTimer = new System.Windows.Forms.Timer();
            readonly System.Windows.Forms.Timer uiTimer = new System.Windows.Forms.Timer();
            readonly Label status = new Label();
            readonly uint headerSize = (uint)Marshal.SizeOf(typeof(Native.RAWINPUTHEADER));
            bool registered, everActive, focusLost;
            long started;

            public CaptureForm(int seconds, string filter)
            {
                this.seconds = seconds;
                this.filter = filter ?? "";
                capacity = Math.Min(seconds, 600) * 16000 + 1024; // 2x headroom over 8000 reports/s
                Text = "PawTune: move the INCA in circles until this closes";
                TopMost = true;
                StartPosition = FormStartPosition.CenterScreen;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                ClientSize = new Size(460, 110);
                status.Dock = DockStyle.Fill;
                status.TextAlign = ContentAlignment.MiddleCenter;
                status.Font = new Font("Segoe UI", 11f);
                status.Text = "Click here, then keep moving the INCA in circles.";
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
                    Native.RAWINPUTHEADER h;
                    uint size = headerSize;
                    if (Native.GetRawInputData(m.LParam, Native.RID_HEADER, out h, ref size, headerSize) != unchecked((uint)-1))
                        Stamp(h.hDevice, now);
                }
                base.WndProc(ref m); // DefWindowProc cleans up the raw input buffer
            }

            void Stamp(IntPtr device, long now)
            {
                DeviceStamps d;
                if (!devices.TryGetValue(device, out d))
                {
                    d = new DeviceStamps();
                    d.Name = DeviceName(device);
                    d.Matches = d.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (d.Matches) d.Ticks = new long[capacity];
                    devices[device] = d;
                }
                if (d.Matches && d.Count < d.Ticks.Length) d.Ticks[d.Count] = now;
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
                status.Text = (b == null ? "No INCA movement yet. Move the INCA in circles." : b.Count + " INCA reports")
                    + "   (" + Math.Max(0, seconds - (int)elapsed) + " s left)";
            }

            public RawCapture Result()
            {
                RawCapture c = new RawCapture();
                c.TicksPerSecond = Stopwatch.Frequency;
                c.FocusLost = focusLost || !everActive;
                DeviceStamps b = Busiest();
                if (b != null)
                {
                    c.Ticks = b.Ticks;
                    c.Count = Math.Min(b.Count, b.Ticks.Length);
                    c.DeviceName = b.Name;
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
