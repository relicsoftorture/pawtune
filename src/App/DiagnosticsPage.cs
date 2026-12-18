using System;
using System.Collections.Generic;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // What on this PC affects 8K polling, how steady the reports are right now, and plain setup guidance.
    // Everything here is read-only: it never changes Windows settings.
    internal sealed class DiagnosticsPage : PageBase
    {
        static readonly string[] Keys = new string[] { "windows.build", "usb.parentChain", "usb.allowPowerOff", "cuteos.imodLog", "cuteos.imodToolLast", "rawaccel.driver" };
        readonly Dictionary<string, PText> values = new Dictionary<string, PText>();
        readonly Dictionary<string, PText> hints = new Dictionary<string, PText>();
        readonly PText auroraText, quietText, healthStatus, healthHead, healthLines, healthDelta;
        readonly PButton check, health;
        bool collecting;

        public DiagnosticsPage(UiContext x)
            : base(x, "Diagnostics", "What on this PC affects 8K polling and how steady reports are right now, plus setup guidance; this page only reads and never changes Windows settings.")
        {
            PCard env = new PCard();
            env.AddHeading("This PC");
            foreach (string key in Keys)
            {
                PText v;
                HRow r = Ui.KeyValue(EnvFacts.Label(key), "not checked yet", out v);
                ((PText)r.Controls[0]).Width = Theme.S(210);
                env.Add(r);
                values[key] = v;
                PText h = env.Add(new PText("", TextKind.Small), -Theme.S(6));
                h.Visible = false;
                hints[key] = h;
            }
            HRow bar = new HRow();
            check = Ui.Button("Check again", ButtonKind.Soft, delegate { Collect(); });
            bar.Add(check, -1);
            bar.Add(new PText("Reads the registry, the device tree and Windows power settings. Takes a moment.", TextKind.Small), 0);
            env.Add(bar, Theme.S(4));
            AddCard(env);

            PCard run = new PCard();
            run.AddHeading("Running programs");
            auroraText = run.Add(new PText("", TextKind.Body));
            quietText = run.Add(new PText("", TextKind.Body));
            AddCard(run);

            PCard hc = new PCard();
            hc.AddHeading("Polling health check (5 seconds)");
            hc.Add(new PText("A short capture of the INCA's reports against the polling rate the mouse is set to. A small window opens; keep it in front and keep moving the mouse in circles. The result is saved and compared with your previous check.", TextKind.Body));
            HRow hr = new HRow();
            health = Ui.Button("Run health check", ButtonKind.Primary, delegate { RunHealth(); });
            hr.Add(health, -1);
            healthStatus = hr.Add(new PText("", TextKind.Small), 0);
            hc.Add(hr, Theme.S(4));
            healthHead = hc.Add(new PText("", TextKind.Bold));
            healthLines = hc.Add(new PText("", TextKind.Muted));
            healthDelta = hc.Add(new PText("", TextKind.Muted));
            healthHead.Visible = false; healthLines.Visible = false; healthDelta.Visible = false;
            AddCard(hc);

            PCard g = new PCard();
            g.AddHeading("Getting steady 8K");
            g.Add(new PText("Each point says how well it is known. CONFIRMED: read in a primary source. REPORTED: from a secondary source or a vendor. INFERRED: reasoning, not checked.", TextKind.Muted));
            string[] tips = new string[]
            {
                "Plug the receiver into a port directly on the PC (the back panel on a desktop), not a hub. 8K needs a High-Speed USB link to the receiver. (INFERRED)",
                "Keep the receiver close to the mouse and away from USB 3 ports and drives. USB 3 signals add noise around 2.4 GHz; a USB 2.0 extension cable lets you place the receiver where it has a clear line. (REPORTED: an Intel white paper on USB 3.0 interference)",
                "Windows' USB controller must batch interrupts at 125 microseconds or finer for 8000 Hz; Windows 8 and later default to about 50 microseconds. Tools that change this exist (CuteOS has one). Measure with the A/B test before and after, and note that PawTune records the state with every benchmark. (REPORTED: TechPowerUp)",
                "Windows 11 throttles raw mouse input for background programs. That is why PawTune's capture window must stay in front. (REPORTED: Windows Developer Blog via TechPowerUp)",
                "USB selective suspend mostly matters for waking from idle. There is no evidence it changes 8K stability while you move the mouse. Treat advice that says otherwise as unverified unless your own A/B shows a difference. (INFERRED)",
                "If a game stutters at 8K while the health check looks even, the cost is probably the game or PC handling the extra input, not the mouse. Lowering the rate (for example to 4000 Hz) is the quickest way to find out. (INFERRED)"
            };
            foreach (string t in tips) g.Add(new PText(t, TextKind.Body));
            AddCard(g);
        }

        public override void OnShown()
        {
            base.OnShown();
            if (X.Facts == null && X.CanAct) Collect();
        }

        public override void RefreshView()
        {
            bool aurora = X.AuroraRunning();
            auroraText.Kind = aurora ? TextKind.Warn : TextKind.Body;
            auroraText.SetText(aurora ? "LAMZU Aurora is running. It can talk to the mouse at the same time as PawTune; close it while testing or changing settings." : "LAMZU Aurora is not running.");
            bool quiet = false;
            try { quiet = X.C.StayQuiet != null && X.C.StayQuiet(); } catch (Exception) { }
            quietText.Kind = quiet ? TextKind.Warn : TextKind.Body;
            quietText.SetText(quiet ? "A game or full-screen app is in front. PawTune is staying quiet." : "No game or full-screen app in front.");

            List<KeyValuePair<string, string>> facts = X.Facts;
            foreach (string key in Keys)
            {
                string v = "not checked yet";
                if (facts != null)
                {
                    v = "not reported";
                    foreach (KeyValuePair<string, string> kv in facts) if (kv.Key == key) v = kv.Value;
                }
                values[key].SetText(v);
                string hint = Hint(key, v);
                hints[key].Visible = hint != null;
                if (hint != null) hints[key].SetText(hint);
            }
            check.Enabled = X.CanAct && !collecting;
            health.Enabled = X.CanAct && X.C.Current != null && HzNow() > 0;
            healthStatus.SetText(X.C.Current == null ? "Connect to a mouse first: the check needs to know the polling rate it is set to." : (HzNow() > 0 ? "" : "The mouse's polling rate could not be read."));
            ArrangeAll();
        }

        static string Hint(string key, string value)
        {
            if (value == null || value.StartsWith("unavailable") || value.StartsWith("demo") || value == "not checked yet") return null;
            switch (key)
            {
                case "cuteos.imodLog":
                case "cuteos.imodToolLast":
                    return value == "absent" ? null : "The IMOD tool turns off the USB controller's interrupt moderation, which changes 8K results. It is recorded with every benchmark so runs from different states aren't mixed up. (CONFIRMED in your CuteOS scripts)";
                case "rawaccel.driver":
                    return value == "present" ? "Raw Accel is a filter driver in the mouse input path. For a clean comparison, run the benchmark with it disabled too. (INFERRED)" : null;
                case "usb.allowPowerOff":
                    return value.StartsWith("yes") ? "Windows may switch this port off when idle. That mostly affects waking up, not steady movement. (INFERRED; unverified for 8K)" : null;
                case "usb.parentChain":
                    return "Read from the child outward. More than one USB hub or root entry before the PC's controller means the receiver is behind a hub. (INFERRED)";
                default: return null;
            }
        }

        // Demo and self-test only.
        public void DemoRun() { RunHealth(); }

        int HzNow()
        {
            byte[] p = Snap.Payload(X.C.Latest, Setting.PollingRate);
            int? hz = p != null && p.Length >= 2 ? IncaDecode.PollingHz(p[1]) : null;
            return hz.HasValue ? hz.Value : 0;
        }

        void Collect()
        {
            if (!X.CanAct || collecting) return;
            collecting = true;
            RefreshView();
            X.Do(delegate { EnvFacts.Collect(X); }, delegate { collecting = false; });
        }

        void RunHealth()
        {
            if (!X.CanAct || X.C.Current == null) return;
            int hz = HzNow();
            if (hz <= 0) return;
            healthStatus.SetText(X.Demo ? "Demo: using synthetic data..." : "A small window is opening and will take focus. Keep moving the mouse in circles.");
            healthHead.Visible = false; healthLines.Visible = false; healthDelta.Visible = false;
            ArrangeAll();
            BenchOutcome o = null; string delta = null;
            X.Do(delegate
            {
                RawCapture cap = X.Demo
                    ? SyntheticCapture.Polling(hz, 3, 0.04, 11)
                    : PawTune.Win.RawInputCapture.Run(5, "VID_37B0", "PawTune: polling health check", "Click here, then keep moving the INCA in circles. Keep this window in front.");
                if (cap == null) { o = new BenchOutcome(); o.Invalid = "Not counted: the capture window could not run."; return; }
                o = BenchText.Health(PollingStats.Compute(cap, hz), hz, cap.DeviceName);
                if (!o.Valid) return;
                BenchRecord rec = BenchText.ToRecord(X, o, EnvFacts.Collect(X));
                string msg;
                if (!BenchStore.TrySave(X.Paths.Benchmarks, rec, out msg)) { delta = msg; return; }
                List<string> problems;
                delta = BenchText.Delta(BenchStore.LoadAll(X.Paths.Benchmarks, out problems), rec);
            }, delegate
            {
                healthStatus.SetText("");
                if (o == null) return;
                healthHead.Visible = true;
                if (!o.Valid) { healthHead.Kind = TextKind.Warn; healthHead.SetText(o.Invalid ?? "Not counted."); }
                else
                {
                    healthHead.Kind = TextKind.Good;
                    healthHead.SetText(o.Headline);
                    healthLines.SetText(string.Join("\n", o.Lines.ToArray()));
                    healthLines.Visible = true;
                    healthDelta.SetText(delta ?? "");
                    healthDelta.Visible = !string.IsNullOrEmpty(delta);
                }
                ArrangeAll();
            });
        }
    }
}
