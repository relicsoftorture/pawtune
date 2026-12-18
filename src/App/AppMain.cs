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
            bool demo = false, selftest = false, unlock = false, autorun = false, quiet = false;
            string page = "Device";
            string renderDir = null;
            Size size = Size.Empty;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if (a == "--demo") demo = true;
                else if (a == "--selftest-ui") selftest = true;
                else if (a == "--unlock") unlock = true;
                else if (a == "--autorun") autorun = true;
                else if (a == "--quiet") quiet = true;
                else if (a == "--page" && i + 1 < args.Length) page = args[++i];
                else if (a == "--size" && i + 1 < args.Length) size = ParseSize(args[++i]);
                else if (a == "--render-dir" && i + 1 < args.Length) renderDir = args[++i];
                else if (a == "--help" || a == "-h" || a == "/?")
                {
                    Console.WriteLine("PawTune [--demo] [--page Latency|Device|Tune|Profiles|Benchmark|Diagnostics|Safety|Lab] [--size WxH] [--selftest-ui] [--unlock] [--autorun] [--quiet] [--render-dir DIR]");
                    Console.WriteLine("  --demo     use a simulated INCA; nothing is sent to a real mouse");
                    Console.WriteLine("  --unlock   (demo only) pre-accept the notice and run the angle-snapping self-test on the simulated mouse");
                    Console.WriteLine("  --autorun  (demo only, with --page Benchmark) run every benchmark once on synthetic data");
                    Console.WriteLine("  --quiet    (demo only) behave as if a game were in front: the quiet banner shows and nothing is sent");
                    Console.WriteLine("  --render-dir DIR  draw every page to PNG files in DIR (what this PC's Windows really draws), then exit");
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
            if (demo && quiet) ctx.C.StayQuiet = delegate { return true; };
            if (demo && unlock) UnlockDemo(ctx);

            if (selftest) return SelfTest(ctx, form);
            if (renderDir != null) return RenderPages(ctx, form, renderDir);

            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                ctx.LastError = "Unexpected problem: " + e.Exception.Message;
                try { ctx.Form.RefreshAll(); } catch (Exception) { }
            };
            form.Shown += delegate
            {
                form.ShowPage(page);
                BenchPage bp = form.CurrentPage as BenchPage;
                if (demo && autorun && bp != null) bp.DemoRunAll(null);
            };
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
                SimulatedProvider sp = new SimulatedProvider();
                provider = sp;
                ctx.DemoSim = delegate(DeviceRole role) { return sp.Sim(role); };
                ctx.DemoHz = delegate
                {
                    DeviceRole role = ctx.C != null && ctx.C.Current != null ? ctx.C.Current.Role : DeviceRole.Receiver8K;
                    byte[] v = sp.Sim(role).Get(Setting.PollingRate);
                    int? hz = v != null && v.Length >= 2 ? IncaDecode.PollingHz(v[1]) : null;
                    return hz.HasValue ? hz.Value : 1000;
                };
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

        // Draws every page, scrolled in screen-high steps, to PNG files: <Page>-<n>.png from the control tree
        // (DrawToBitmap) and <Page>-<n>-screen.png from the real screen where that works. CI uploads them so the
        // way Windows itself draws the native controls (combo boxes, number boxes) can be looked at.
        static int RenderPages(UiContext ctx, MainForm form, string dir)
        {
            Directory.CreateDirectory(dir);
            form.ClientSize = new Size(Theme.S(1160), Theme.S(760));
            form.Show();
            Pump(ctx, 40);
            int files = 0;
            for (int i = 0; i < MainForm.PageNames.Length; i++)
            {
                form.ShowPage(i);
                Pump(ctx, 8);
                form.RefreshAll();
                PageBase p = form.CurrentPage;
                p.ArrangeAll();
                int step = Math.Max(100, p.ClientSize.Height - Theme.S(40));
                int total = p.DisplayRectangle.Height;
                int offset = 0;
                for (int shot = 1; shot <= 8; shot++)
                {
                    p.AutoScrollPosition = new Point(0, offset);
                    Pump(ctx, 4);
                    string baseName = Path.Combine(dir, MainForm.PageNames[i] + "-" + shot);
                    try
                    {
                        using (Bitmap bmp = new Bitmap(form.Width, form.Height))
                        {
                            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                            bmp.Save(baseName + ".png", System.Drawing.Imaging.ImageFormat.Png);
                            files++;
                        }
                    }
                    catch (Exception e) { Console.WriteLine("render: " + MainForm.PageNames[i] + " " + shot + " (control tree): " + e.Message); }
                    try
                    {
                        using (Bitmap bmp = new Bitmap(form.Width, form.Height))
                        using (Graphics g = Graphics.FromImage(bmp))
                        {
                            g.CopyFromScreen(form.Location, Point.Empty, form.Size);
                            bmp.Save(baseName + "-screen.png", System.Drawing.Imaging.ImageFormat.Png);
                            files++;
                        }
                    }
                    catch (Exception e) { Console.WriteLine("render: " + MainForm.PageNames[i] + " " + shot + " (screen): " + e.Message); }
                    offset += step;
                    if (offset + p.ClientSize.Height - step >= total + step) break;
                }
            }
            Console.WriteLine("render: wrote " + files + " file(s) to " + dir);
            if (!form.IsDisposed) form.Close();
            ctx.C.Dispose();
            return files > 0 ? 0 : 1;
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
            if (ctx.Demo) { BenchSelfTest(ctx, form, bad); LatencySelfTest(ctx, form, bad); SafetySelfTest(ctx, form, bad); LabSelfTest(ctx, form, bad); QuietSelfTest(ctx, form, bad); }
            ContrastSelfTest(bad);
            InputsSelfTest(bad);
            DeviceChangeSelfTest(ctx, bad);
            CloseSelfTest(ctx, form, bad);
            if (!form.IsDisposed) form.Close();
            if (bad.Count > 0)
            {
                foreach (string b in bad) Console.WriteLine("ui selftest: " + b);
                Console.WriteLine("ui selftest: FAILED (" + bad.Count + " problems)");
                return 1;
            }
            Console.WriteLine("ui selftest: ok");
            return 0;
        }

        // Demo only: unlock, run every benchmark once on synthetic data, then check that all five runs were saved
        // and that the page with its results still fits at both window sizes.
        static void BenchSelfTest(UiContext ctx, MainForm form, List<string> bad)
        {
            if (ctx.C.Current == null) { ctx.C.Detect(); foreach (DeviceEntry e in ctx.C.Devices) if (e.Role == DeviceRole.Receiver8K) { ctx.C.Connect(e); break; } }
            if (ctx.C.Current == null) { bad.Add("bench: the demo has no receiver to connect to"); return; }
            ctx.C.AcknowledgeWrites();
            ctx.C.Verify(Setting.AngleSnapping);
            form.ClientSize = new Size(Theme.S(1160), Theme.S(760));
            form.ShowPage("Benchmark");
            Pump(ctx, 6);
            BenchPage bp = form.CurrentPage as BenchPage;
            if (bp == null) { bad.Add("bench: the Benchmark page did not open"); return; }
            bool done = false;
            bp.DemoRunAll(delegate { done = true; });
            for (int i = 0; i < 3000 && !(done && ctx.CanAct); i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
            if (!done || !ctx.CanAct) { bad.Add("bench: the demo run did not finish within 60 s"); return; }
            Pump(ctx, 6);
            int saved = Directory.Exists(ctx.Paths.Benchmarks) ? Directory.GetFiles(ctx.Paths.Benchmarks, "*.json").Length : 0;
            if (saved != 6) bad.Add("bench: expected 6 saved runs, found " + saved);
            if (!string.IsNullOrEmpty(ctx.LastError)) bad.Add("bench: " + ctx.LastError);
            foreach (Size size in new Size[] { new Size(Theme.S(1160), Theme.S(760)), new Size(Theme.S(980), Theme.S(640)) })
            {
                form.ClientSize = size;
                form.RefreshAll();
                bp.ArrangeAll();
                CheckBounds(bp, "Benchmark(results)@" + size.Width + "x" + size.Height, bad, true);
            }

            form.ShowPage("Diagnostics");
            Pump(ctx, 10);
            DiagnosticsPage dp = form.CurrentPage as DiagnosticsPage;
            if (dp == null) { bad.Add("bench: the Diagnostics page did not open"); return; }
            for (int i = 0; i < 500 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
            dp.DemoRun();
            for (int i = 0; i < 1500 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
            Pump(ctx, 6);
            saved = Directory.GetFiles(ctx.Paths.Benchmarks, "*.json").Length;
            if (saved != 7) bad.Add("bench: expected 7 saved runs after the health check, found " + saved);
            foreach (Size size in new Size[] { new Size(Theme.S(1160), Theme.S(760)), new Size(Theme.S(980), Theme.S(640)) })
            {
                form.ClientSize = size;
                form.RefreshAll();
                dp.ArrangeAll();
                CheckBounds(dp, "Diagnostics(results)@" + size.Width + "x" + size.Height, bad, true);
            }
        }

        // Demo only, after BenchSelfTest has unlocked writes and passed the angle-snapping self-test: opening the
        // Latency page must send nothing, and its Apply must send exactly one write through the gated pipeline.
        static void LatencySelfTest(UiContext ctx, MainForm form, List<string> bad)
        {
            if (ctx.C.Current == null || ctx.DemoSim == null) { bad.Add("latency: the demo has no connected simulated mouse"); return; }
            if (!ctx.C.SelfTestPassed) { bad.Add("latency: the self-test did not pass before this check ran"); return; }
            SimulatedInca sim = ctx.DemoSim(ctx.C.Current.Role);
            sim.Set(Setting.PollingRate, Compx.FromHex("01 40"));   // 4000 Hz on the 8K receiver: below its 8000 Hz ceiling
            ctx.Do(delegate { ctx.C.Refresh(); });
            for (int i = 0; i < 1500 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }

            int writes0 = sim.Writes;
            form.ClientSize = new Size(Theme.S(1160), Theme.S(760));
            form.ShowPage("Latency");
            Pump(ctx, 6);
            form.RefreshAll();
            LatencyPage lp = form.CurrentPage as LatencyPage;
            if (lp == null) { bad.Add("latency: the Latency page did not open"); return; }
            if (sim.Writes != writes0) bad.Add("latency: opening the page wrote to the mouse (" + (sim.Writes - writes0) + " write(s))");

            bool started = lp.TestApply(Setting.PollingRate);
            if (!started) { bad.Add("latency: no row offered an Apply for polling rate (expected 4000 Hz to flag below the 8000 Hz ceiling)"); return; }
            for (int i = 0; i < 1500 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
            Pump(ctx, 6);
            if (sim.Writes != writes0 + 1) bad.Add("latency: Apply did not send exactly one write (" + (sim.Writes - writes0) + ")");

            foreach (Size size in new Size[] { new Size(Theme.S(1160), Theme.S(760)), new Size(Theme.S(980), Theme.S(640)) })
            {
                form.ClientSize = size;
                form.RefreshAll();
                lp.ArrangeAll();
                CheckBounds(lp, "Latency(results)@" + size.Width + "x" + size.Height, bad, true);
            }
            if (!string.IsNullOrEmpty(ctx.LastError)) bad.Add("latency: " + ctx.LastError);
        }

        // WCAG 2.x AA floor (4.5:1) for every text/background pair the dark palette actually puts together.
        static void ContrastSelfTest(List<string> bad)
        {
            Tuple<Color, Color, string>[] pairs = new Tuple<Color, Color, string>[]
            {
                Tuple.Create(Theme.Ink, Theme.Bg, "Ink/Bg"),
                Tuple.Create(Theme.Ink, Theme.Card, "Ink/Card"),
                Tuple.Create(Theme.Ink, Theme.Rail, "Ink/Rail"),
                Tuple.Create(Theme.Ink, Theme.Raised, "Ink/Raised"),
                Tuple.Create(Theme.Muted, Theme.Bg, "Muted/Bg"),
                Tuple.Create(Theme.Muted, Theme.Card, "Muted/Card"),
                Tuple.Create(Theme.Muted, Theme.Rail, "Muted/Rail"),
                Tuple.Create(Theme.AccentText, Theme.Bg, "AccentText/Bg"),
                Tuple.Create(Theme.AccentText, Theme.Card, "AccentText/Card"),
                Tuple.Create(Theme.AccentText, Theme.AccentSoft, "AccentText/AccentSoft"),
                Tuple.Create(Color.White, Theme.Accent, "White/Accent"),
                Tuple.Create(Theme.MintFg, Theme.MintBg, "MintFg/MintBg"),
                Tuple.Create(Theme.MintFg, Theme.Card, "MintFg/Card"),
                Tuple.Create(Theme.SkyFg, Theme.SkyBg, "SkyFg/SkyBg"),
                Tuple.Create(Theme.SkyFg, Theme.Card, "SkyFg/Card"),
                Tuple.Create(Theme.AmberFg, Theme.AmberBg, "AmberFg/AmberBg"),
                Tuple.Create(Theme.AmberFg, Theme.Card, "AmberFg/Card"),
                Tuple.Create(Theme.GreyFg, Theme.GreyBg, "GreyFg/GreyBg"),
                Tuple.Create(Theme.GreyFg, Theme.Card, "GreyFg/Card"),
                Tuple.Create(Theme.Danger, Theme.DangerSoft, "Danger/DangerSoft"),
                Tuple.Create(Theme.Danger, Theme.Card, "Danger/Card"),
            };
            foreach (Tuple<Color, Color, string> pair in pairs)
            {
                double ratio = Theme.Contrast(pair.Item1, pair.Item2);
                if (ratio < 4.5) bad.Add("contrast: " + pair.Item3 + " is only " + ratio.ToString("0.00") + ":1 (need 4.5:1)");
            }
        }

        // Native boxes take their colours and size from Windows unless told otherwise. On a real INCA run the A/B
        // inputs looked faint or empty, so ours state ink on the dark Raised token and a width that holds a two-digit number.
        static void InputsSelfTest(List<string> bad)
        {
            NumericUpDown n = Ui.Number(1, 5, 2, Theme.S(60));
            ComboBox c = Ui.Combo(Theme.S(110), "1000 Hz", "8000 Hz");
            TextBox t = Ui.Edit(Theme.S(120), 20);
            if (n.ForeColor != Theme.Ink || n.BackColor != Theme.Raised) bad.Add("inputs: the number box does not state its own colours");
            if (c.ForeColor != Theme.Ink || c.BackColor != Theme.Raised) bad.Add("inputs: the combo box does not state its own colours");
            if (t.ForeColor != Theme.Ink || t.BackColor != Theme.Raised) bad.Add("inputs: the text box does not state its own colours");
            if (n.Width < Theme.S(72)) bad.Add("inputs: the number box is too narrow (" + n.Width + " px)");
        }

        // Demo only, after BenchSelfTest has passed the angle-snapping self-test: the Safety checklist must say so.
        static void SafetySelfTest(UiContext ctx, MainForm form, List<string> bad)
        {
            if (!ctx.C.SelfTestPassed) { bad.Add("safety: the self-test did not pass in this run"); return; }
            form.ShowPage("Safety");
            Pump(ctx, 6);
            form.RefreshAll();
            SafetyPage sp = form.CurrentPage as SafetyPage;
            if (sp == null) { bad.Add("safety: the Safety page did not open"); return; }
            if (sp.SelfTestRowText != "Passed") bad.Add("safety: the self-test row says \"" + sp.SelfTestRowText + "\" although the self-test passed");
        }

        // Demo only: the sister-mouse card on the Lab page. Declining the confirmation sends nothing; accepting sends
        // exactly one read-only request, and the result shows beside it. The card has to fit at both window sizes
        // with every result showing.
        static void LabSelfTest(UiContext ctx, MainForm form, List<string> bad)
        {
            if (ctx.C.Current == null || ctx.DemoSim == null) { bad.Add("lab: the demo has no connected simulated mouse"); return; }
            SimulatedInca sim = ctx.DemoSim(ctx.C.Current.Role);
            form.ClientSize = new Size(Theme.S(1160), Theme.S(760));
            form.ShowPage("Lab");
            Pump(ctx, 6);
            form.RefreshAll();
            LabPage lp = form.CurrentPage as LabPage;
            if (lp == null) { bad.Add("lab: the Lab page did not open"); return; }
            Func<string, string, bool> keep = lp.Confirm;
            int asked = 0;
            try
            {
                int wire = sim.WireLog.Count, writes0 = sim.Writes;
                lp.Confirm = delegate { asked++; return false; };
                lp.Probe(Setting.ExtLightning);
                for (int i = 0; i < 500 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                if (asked != 1) bad.Add("lab: the confirmation was asked " + asked + " times for one probe");
                if (sim.WireLog.Count != wire || sim.ExtendedSeen.Count != 0) bad.Add("lab: declining the confirmation still sent something");

                lp.Confirm = delegate { asked++; return true; };
                lp.Probe(Setting.ExtLightning);
                for (int i = 0; i < 1500 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                Pump(ctx, 6);
                if (asked != 2) bad.Add("lab: the confirmation was not asked before the second probe");
                if (sim.ExtendedSeen.Count != 1 || sim.ExtendedSeen[0] != Setting.ExtLightning) bad.Add("lab: confirming did not send exactly the one read (" + sim.ExtendedSeen.Count + ")");
                if (sim.Writes != writes0) bad.Add("lab: a probe wrote to the mouse");
                string shown = lp.ResultText(Setting.ExtLightning);
                if (shown == null || shown.IndexOf("not support", StringComparison.OrdinalIgnoreCase) < 0) bad.Add("lab: the result is not shown beside the command: " + shown);

                // Every result visible: fill the other five in with the demo mouse's answers, then check the layout.
                lp.Confirm = delegate { return true; };
                foreach (Setting s in ExtendedProbe.Commands)
                {
                    if (s == Setting.ExtLightning) continue;
                    lp.Probe(s);
                    for (int i = 0; i < 1500 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                }
                Pump(ctx, 6);
                if (sim.ExtendedSeen.Count != 6) bad.Add("lab: expected six sister reads in all, the mouse saw " + sim.ExtendedSeen.Count);
                foreach (Size size in new Size[] { new Size(Theme.S(1160), Theme.S(760)), new Size(Theme.S(980), Theme.S(640)) })
                {
                    form.ClientSize = size;
                    form.RefreshAll();
                    lp.ArrangeAll();
                    CheckBounds(lp, "Lab(results)@" + size.Width + "x" + size.Height, bad, true);
                }

                // A game in front: the button does nothing and the mouse sees nothing.
                Func<bool> before = ctx.C.StayQuiet;
                ctx.C.StayQuiet = delegate { return true; };
                try
                {
                    int seen = sim.ExtendedSeen.Count, w2 = sim.WireLog.Count;
                    lp.Probe(Setting.ExtWheelGuard);
                    for (int i = 0; i < 500 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                    if (sim.ExtendedSeen.Count != seen || sim.WireLog.Count != w2) bad.Add("lab: a probe was sent while a game was in front");
                }
                finally { ctx.C.StayQuiet = before; }
                if (sim.Writes != writes0) bad.Add("lab: the probes wrote to the mouse");
            }
            finally { lp.Confirm = keep; }
            if (!string.IsNullOrEmpty(ctx.LastError)) bad.Add("lab: " + ctx.LastError);
        }

        // Demo only: with a game "in front" the banner shows on every page, nothing sticks out, and a write is refused.
        static void QuietSelfTest(UiContext ctx, MainForm form, List<string> bad)
        {
            if (ctx.C.Current == null) return;
            int writes = 0;
            // The status strip and the banner must stay inside the window with the demo guard text showing, quiet or not.
            form.ClientSize = new Size(Theme.S(1160), Theme.S(760));
            form.RefreshAll();
            CheckBounds(form, "shell", bad, false);
            if (form.StatusBarHeight > Theme.S(48)) bad.Add("shell: the status bar grew to " + form.StatusBarHeight + " px for short texts");
            Func<bool> before = ctx.C.StayQuiet;
            ctx.C.StayQuiet = delegate { return true; };
            try
            {
                form.ClientSize = new Size(Theme.S(1160), Theme.S(760));
                for (int i = 0; i < MainForm.PageNames.Length; i++)
                {
                    form.ShowPage(i);
                    Pump(ctx, 4);
                    form.RefreshAll();
                    if (!form.QuietBannerVisible) bad.Add("quiet: no banner on " + MainForm.PageNames[i]);
                    form.CurrentPage.ArrangeAll();
                    CheckBounds(form, "quiet/" + MainForm.PageNames[i], bad, false);
                    if (form.StatusBarHeight > Theme.S(48)) bad.Add("quiet/" + MainForm.PageNames[i] + ": the status bar grew to " + form.StatusBarHeight + " px");
                }
                ApplyResult r = ctx.C.Apply(SettingValue.DebounceMs(3));
                if (r.Status != ApplyStatus.Refused || r.Message == null || r.Message.IndexOf("quiet", StringComparison.OrdinalIgnoreCase) < 0)
                    bad.Add("quiet: a change was not refused with the quiet message (" + r.Status + ")");
                writes++;
            }
            finally { ctx.C.StayQuiet = before; }
            form.RefreshAll();
            if (form.QuietBannerVisible) bad.Add("quiet: the banner stayed after the game left");
            if (writes != 1) bad.Add("quiet: selftest did not reach its end");
        }

        // Plug/unplug events only trigger reads while PawTune's own window is in front; otherwise they are remembered.
        static void DeviceChangeSelfTest(UiContext ctx, List<string> bad)
        {
            Func<bool> before = ctx.WindowActive;
            try
            {
                ctx.WindowActive = delegate { return false; };
                bool started = ctx.OnDeviceChanged();
                if (started || ctx.Runner.Running) bad.Add("device change: started a device read while PawTune was not in front");
                if (!ctx.PendingDeviceChange) bad.Add("device change: the event was not remembered for when the window comes back");
                ctx.WindowActive = delegate { return true; };
                if (!ctx.OnDeviceChanged()) bad.Add("device change: did nothing while PawTune was in front");
                for (int i = 0; i < 300 && !ctx.CanAct; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                if (!ctx.CanAct) bad.Add("device change: the read did not finish");
                if (ctx.PendingDeviceChange) bad.Add("device change: still pending after it was handled");
            }
            finally { ctx.WindowActive = before; }
        }

        // Closing the window while a job runs must not abandon the job (an A/B test has to put the user's setting
        // back): the close waits, the job is asked to stop, and the window closes by itself once the job is done.
        static void CloseSelfTest(UiContext ctx, MainForm form, List<string> bad)
        {
            bool stopAsked = false;
            ctx.RequestStop = delegate { stopAsked = true; };
            try
            {
                if (!ctx.Do(delegate { System.Threading.Thread.Sleep(500); })) { bad.Add("close: could not start a job"); return; }
                form.Close();
                if (form.IsDisposed) { bad.Add("close: the window closed while a job was running"); return; }
                if (!form.CloseDeferred) bad.Add("close: the close was not marked as waiting for the job");
                if (!stopAsked) bad.Add("close: the running job was not asked to stop");
                for (int i = 0; i < 400 && !form.IsDisposed; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(20); }
                if (!form.IsDisposed) bad.Add("close: the window did not close after the job ended");
            }
            finally { ctx.RequestStop = null; }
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
                    bad.Add("outside its parent vertically: " + here + " (" + c.Top + ".." + c.Bottom + " of " + parent.ClientSize.Height + ")");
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
                watcher = new DeviceWatcher(delegate { ctx.OnDeviceChanged(); });
            }
            public void Dispose() { if (watcher != null) watcher.Dispose(); }
        }
    }
}
