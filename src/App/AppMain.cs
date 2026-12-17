using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using PawTune.Core;
using PawTune.Win;

namespace PawTune.App
{
    internal static class AppMain
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool demo = false, selftest = false, unlock = false;
            string page = "Device";
            Size size = Size.Empty;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--demo") demo = true;
                else if (a == "--selftest-ui") selftest = true;
                else if (a == "--unlock") unlock = true;
                else if (a == "--page" && i + 1 < args.Length) page = args[++i];
                else if (a == "--size" && i + 1 < args.Length) size = ParseSize(args[++i]);
                else if (a == "--help" || a == "-h" || a == "/?")
                {
                    Console.WriteLine("PawTune [--demo] [--page Device|Tune|Profiles|Benchmark|Diagnostics|Safety|Lab] [--size WxH] [--selftest-ui] [--unlock]");
                    Console.WriteLine("  --demo     use a simulated INCA; nothing is sent to a real mouse");
                    Console.WriteLine("  --unlock   (demo only) pre-accept the notice and run the angle-snapping self-test on the simulated mouse");
                    return 0;
                }
            }
            if (!selftest) ShellGuards.EnableDpiAwareness();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.Init();

            UiContext ctx = BuildContext(demo);
            MainForm form = new MainForm(ctx);
            if (!size.IsEmpty) { form.ClientSize = size; }
            if (demo) SeedDemoProfiles(ctx);
            if (demo && unlock) UnlockDemo(ctx);

            if (selftest) return SelfTest(ctx, form);

            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                ctx.LastError = "Unexpected problem: " + e.Exception.Message;
                try { ctx.Form.RefreshAll(); } catch (Exception) { }
            };
            form.Shown += delegate { form.ShowPage(page); };
            using (DeviceWatcherHolder holder = new DeviceWatcherHolder(ctx, demo))
                Application.Run(form);
            ctx.C.Dispose();
            return 0;
        }

        static UiContext BuildContext(bool demo)
        {
            UiContext ctx = new UiContext();
            ctx.Demo = demo;
            IDeviceProvider provider;
            AppPaths paths;
            if (demo)
            {
                provider = new SimulatedProvider();
                string root = Path.Combine(Path.GetTempPath(), "pawtune-demo-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                paths = new AppPaths(Path.Combine(root, "stock"), Path.Combine(root, "data"));
            }
            else
            {
                provider = new WinDeviceProvider();
                paths = AppPaths.Default();
                ctx.AuroraRunning = ShellGuards.AuroraRunning;
            }
            ctx.Paths = paths;
            ctx.C = new AppController(provider, paths, null);
            if (!demo) ctx.C.StayQuiet = ShellGuards.GameInFront;
            Control marshal = new Control();
            marshal.CreateControl();
            ctx.Runner = new UiRunner(marshal);
            return ctx;
        }

        // Two example profiles so the Profiles page has something to show in the demo.
        static void SeedDemoProfiles(UiContext ctx)
        {
            string msg;
            SettingProfile a = new SettingProfile();
            a.Name = "Desk 1000 Hz"; a.Note = "Example profile (demo).";
            a.Values.Add(SettingValue.PollingHz(DeviceRole.Receiver8K, 1000));
            a.Values.Add(SettingValue.DebounceMs(4));
            a.Values.Add(SettingValue.Flag(Setting.MotionSync, true));
            ProfileStore.TrySave(ctx.Paths.Profiles, a, out msg);
            SettingProfile b = new SettingProfile();
            b.Name = "Wireless 8K"; b.Note = "Example profile (demo).";
            b.Values.Add(SettingValue.PollingHz(DeviceRole.Receiver8K, 8000));
            b.Values.Add(SettingValue.DebounceMs(2));
            b.Values.Add(SettingValue.Dpi(new int[] { 800, 1600, 3200 }));
            ProfileStore.TrySave(ctx.Paths.Profiles, b, out msg);
        }

        static void UnlockDemo(UiContext ctx)
        {
            ctx.C.Detect();
            DeviceEntry receiver = null;
            foreach (DeviceEntry e in ctx.C.Devices) if (e.Role == DeviceRole.Receiver8K) receiver = e;
            if (receiver == null) return;
            ctx.C.Connect(receiver);
            ctx.C.AcknowledgeWrites();
            ctx.C.Verify(Setting.AngleSnapping);
            ctx.ReadOthers();
        }

        static Size ParseSize(string s)
        {
            string[] p = s.ToLowerInvariant().Split('x');
            int w, h;
            if (p.Length == 2 && int.TryParse(p[0], out w) && int.TryParse(p[1], out h) && w >= 600 && h >= 400) return new Size(w, h);
            return Size.Empty;
        }

        // Builds every page at two window sizes and checks that nothing sticks out of its container.
        static int SelfTest(UiContext ctx, MainForm form)
        {
            List<string> bad = new List<string>();
            form.Show();
            Pump(ctx, 40);
            foreach (Size size in new Size[] { new Size(Theme.S(1160), Theme.S(760)), new Size(Theme.S(980), Theme.S(640)) })
            {
                form.ClientSize = size;
                for (int i = 0; i < MainForm.PageNames.Length; i++)
                {
                    form.ShowPage(i);
                    Pump(ctx, 6);
                    form.RefreshAll();
                    PageBase p = form.CurrentPage;
                    p.ArrangeAll();
                    CheckBounds(p, MainForm.PageNames[i] + "@" + size.Width + "x" + size.Height, bad, true);
                }
            }
            form.Close();
            if (bad.Count > 0)
            {
                foreach (string b in bad) Console.WriteLine("ui selftest: " + b);
                Console.WriteLine("ui selftest: FAILED (" + bad.Count + " problems)");
                return 1;
            }
            Console.WriteLine("ui selftest: ok");
            return 0;
        }

        static void Pump(UiContext ctx, int rounds)
        {
            for (int i = 0; i < rounds; i++)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(15);
            }
        }

        // Every visible child must sit inside its parent horizontally (vertical overflow is scrolling).
        static void CheckBounds(Control parent, string path, List<string> bad, bool scrollsVertically)
        {
            foreach (Control c in parent.Controls)
            {
                if (!c.Visible) continue;
                string here = path + "/" + c.GetType().Name + (string.IsNullOrEmpty(c.Text) ? "" : "[" + Trim(c.Text) + "]");
                if (c.Left < 0 || c.Right > parent.ClientSize.Width + 1)
                    bad.Add("outside its parent horizontally: " + here + " (" + c.Left + ".." + c.Right + " of " + parent.ClientSize.Width + ")");
                if (!scrollsVertically && (c.Top < 0 || c.Bottom > parent.ClientSize.Height + 1))
                    bad.Add("outside its parent vertically: " + here);
                CheckBounds(c, here, bad, c is VStack || c is PageBase);
            }
        }

        static string Trim(string s) { return s.Length > 24 ? s.Substring(0, 24) : s; }

        // Owns the hidden window that notices plug/unplug; created only for the real device provider.
        sealed class DeviceWatcherHolder : IDisposable
        {
            readonly DeviceWatcher watcher;
            public DeviceWatcherHolder(UiContext ctx, bool demo)
            {
                if (demo) return;
                watcher = new DeviceWatcher(delegate { if (ctx.CanAct) ctx.Do(delegate { ctx.DetectAndConnect(); }); });
            }
            public void Dispose() { if (watcher != null) watcher.Dispose(); }
        }
    }
}
