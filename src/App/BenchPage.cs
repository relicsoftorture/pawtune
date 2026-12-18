using System;
using System.Collections.Generic;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // Software-only benchmarks: how input reports reach Windows. Each run is saved and compared with the previous one.
    internal sealed class BenchPage : PageBase
    {
        // ---- A/B controls
        readonly ComboBox whatBox, aBox, bBox;
        readonly NumericUpDown pairsBox, secondsBox;
        readonly HRow abPick;
        readonly PText abFlagNote, abEstimate, abLock, abProgress, abHead, abLines, abDelta;
        readonly PButton abRun, abCancel;
        readonly FillList abRuns;
        readonly PText abRunsNote;
        BenchHost abHost;
        string abSig = "";

        // ---- single tests
        readonly TestCard noiseCard, cpiCard, speedCard, tailCard, clickCard;
        readonly NumericUpDown noiseSecs, cpiMm, cpiDpi, speedSecs, tailSecs, clickSecs, clickGap;

        // ---- history
        readonly FillList history;
        readonly PText historyNote;
        string historySig = "";

        static readonly string[] Compares = new string[] { "Polling rate", "Motion Sync", "Hyper mode", "Competitive mode", "Ripple control", "Angle snapping" };
        // Compares[0] (polling rate) picks two rates instead of a flag; every other entry is this setting off vs on.
        static readonly Setting[] CompareFlag = new Setting[] { Setting.PollingRate, Setting.MotionSync, Setting.HyperMode, Setting.CompetitiveMode, Setting.RippleControl, Setting.AngleSnapping };

        public BenchPage(UiContext x)
            : base(x, "Benchmark", "Measure how evenly input reaches Windows, and compare a setting before and after. Software can't measure latency, and nothing here claims to.")
        {
            PCard intro = new PCard();
            intro.AddHeading("How these tests work");
            intro.Add(new PText("Each test opens a small PawTune window that takes focus and listens to the INCA's mouse reports only while it is open. Keep it in front: Windows throttles input for background apps, so a run that loses focus is thrown away. Every result is saved and shown against your previous run of the same test, together with the settings that changed in between.", TextKind.Body));
            if (x.Demo) intro.Add(new PText("Demo mode: the capture window is replaced by synthetic data so you can see the analysis. These numbers say nothing about any real mouse.", TextKind.Warn));
            AddCard(intro);

            // ---------------- polling A/B
            PCard ab = new PCard();
            ab.AddHeading("Polling A/B");
            ab.Add(new PText("Alternates two conditions on your mouse (A, A, then B, A, B, A...) and compares how evenly reports arrive. The first two A runs show how much two identical runs differ on their own, so a difference only counts when it is bigger than that. PawTune puts your settings back afterwards.", TextKind.Muted));
            HRow r1 = new HRow();
            whatBox = Ui.Combo(Theme.S(160), Compares);
            whatBox.SelectedIndexChanged += delegate { UpdateAbChoices(); };
            r1.Add(new PText("Compare", TextKind.Muted), Theme.S(70));
            r1.Add(whatBox, -1);
            ab.Add(r1);
            abPick = new HRow();
            aBox = Ui.Combo(Theme.S(110));
            bBox = Ui.Combo(Theme.S(110));
            abPick.Add(new PText("A", TextKind.Muted), Theme.S(70));
            abPick.Add(aBox, -1);
            abPick.Add(new PText("B", TextKind.Muted), Theme.S(24));
            abPick.Add(bBox, -1);
            ab.Add(abPick);
            abFlagNote = ab.Add(new PText("", TextKind.Body));
            HRow r2 = new HRow();
            pairsBox = Ui.Number(1, 5, 2, Theme.S(60));
            secondsBox = Ui.Number(5, 30, 10, Theme.S(60));
            pairsBox.ValueChanged += delegate { UpdateEstimate(); };
            secondsBox.ValueChanged += delegate { UpdateEstimate(); };
            r2.Add(new PText("Pairs", TextKind.Muted), Theme.S(70));
            r2.Add(pairsBox, -1);
            r2.Add(new PText("Seconds per run", TextKind.Muted), Theme.S(120));
            r2.Add(secondsBox, -1);
            ab.Add(r2);
            abEstimate = ab.Add(new PText("", TextKind.Small));
            abLock = ab.Add(new PText("", TextKind.Warn));
            HRow r3 = new HRow();
            abRun = Ui.Button("Start A/B test", ButtonKind.Primary, delegate { RunAb(); });
            abCancel = Ui.Button("Stop after this run", ButtonKind.Soft, delegate { if (abHost != null) abHost.Stop = true; });
            r3.Add(abRun, -1);
            r3.Add(abCancel, -1);
            ab.Add(r3);
            abProgress = ab.Add(new PText("", TextKind.Muted));
            abHead = ab.Add(new PText("", TextKind.Bold));
            abRuns = new FillList(Theme.S(210), new string[] { "Run", "Condition", "Reports/s", "p99 (us)", "Max (us)", "Stalls", "Missed", "Pauses", "Note" },
                new int[] { 8, 13, 12, 11, 11, 8, 9, 8, 20 });
            ab.Add(abRuns);
            abRunsNote = ab.Add(new PText("Reports/s, max interval, stalls and missed slots leave out pauses (gaps over 100 ms) in your movement. A run that was repeated shows as \"2nd try\".", TextKind.Muted));
            abLines = ab.Add(new PText("", TextKind.Body));
            abDelta = ab.Add(new PText("", TextKind.Muted));
            AddCard(ab);

            // ---------------- single tests
            noiseSecs = Ui.Number(5, 60, 10, Theme.S(60));
            noiseCard = new TestCard("Stationary noise", "Counts any movement the sensor reports while you don't touch the mouse.",
                "Take your hand off the mouse when the window opens.", delegate { RunNoise(); });
            noiseCard.Add(Row("Seconds", noiseSecs));
            noiseCard.Finish("Start noise test");
            AddCard(noiseCard);

            cpiMm = Ui.Number(20, 2000, 100, Theme.S(80));
            cpiDpi = Ui.Number(50, 30000, 1600, Theme.S(90));
            cpiDpi.Increment = 50;
            cpiCard = new TestCard("CPI check", "Compares the counts the mouse reports over a distance you measure with a ruler against the DPI it is set to.",
                "Lay a ruler along the swipe. When the window opens, move the mouse exactly that distance in a straight line, sideways, and stop. Once only.", delegate { RunCpi(); });
            HRow cr = Row("Distance (mm)", cpiMm);
            cr.Add(new PText("Configured DPI", TextKind.Muted), Theme.S(110));
            cr.Add(cpiDpi, -1);
            cpiCard.Add(cr);
            cpiCard.Finish("Start CPI check");
            AddCard(cpiCard);

            speedSecs = Ui.Number(5, 30, 15, Theme.S(60));
            speedCard = new TestCard("Speed consistency", "Checks whether the sensor reports fewer counts for a slow swipe than a fast one making about the same motion, a sign of PAW3950-style smoothing above 5000 DPI (see the Latency page). No ruler needed.",
                "Two short capture windows open one after another. In the first, swipe slowly at least 5 times, pausing between each. In the second, swipe the same way but quickly.", delegate { RunSpeed(); });
            speedCard.Add(Row("Seconds per capture", speedSecs));
            speedCard.Finish("Start speed consistency test");
            AddCard(speedCard);

            tailSecs = Ui.Number(5, 60, 15, Theme.S(60));
            tailCard = new TestCard("Flick tail", "Counts the reports that keep arriving after a fast flick stops. Compare it before and after a setting, with the same kind of flicks.",
                "Flick left and right, stopping hard each time, with a short pause between flicks.", delegate { RunTail(); });
            tailCard.Add(Row("Seconds", tailSecs));
            tailCard.Finish("Start flick test");
            AddCard(tailCard);

            clickSecs = Ui.Number(5, 60, 15, Theme.S(60));
            clickGap = Ui.Number(1, 50, 10, Theme.S(60));
            clickCard = new TestCard("Click and chatter", "Measures the shortest press the mouse reports and flags clicks that look doubled. Run it after every debounce change.",
                "Tap each button about 20 times, quickly and evenly.", delegate { RunClick(); });
            HRow kr = Row("Seconds", clickSecs);
            kr.Add(new PText("Chatter gap (ms)", TextKind.Muted), Theme.S(120));
            kr.Add(clickGap, -1);
            clickCard.Add(kr);
            clickCard.Finish("Start click test");
            AddCard(clickCard);

            // ---------------- history
            PCard hc = new PCard();
            hc.AddHeading("Saved runs");
            historyNote = hc.Add(new PText("", TextKind.Muted));
            history = new FillList(Theme.S(240), new string[] { "When (UTC)", "Test", "Connection", "Result" }, new int[] { 18, 32, 11, 39 });
            hc.Add(history);
            AddCard(hc);

            // ---------------- what software can't see
            PCard no = new PCard();
            no.AddHeading("Not measurable here");
            string[] items = new string[]
            {
                "Click latency (switch closing to the USB report). Nothing in software sees when the switch closed. Reviewers use an electrical probe or NVIDIA LDAT (REPORTED); an open-source option is Finalmouse's XLAT board (CONFIRMED to exist). PawTune does not need either and does not claim a click-latency number.",
                "Motion latency (hand movement to the first report). No software reference for when the sensor moved (INFERRED).",
                "Wake-up delay from sleep, and the radio timing between mouse and receiver (INFERRED: no software-visible signal).",
                "A smoother-looking report stream is not proof of lower latency. Use these tests to catch dropped or uneven reports and chatter, and decide by feel and by what you can verify."
            };
            foreach (string t in items) no.Add(new PText(t, TextKind.Body));
            AddCard(no);

            UpdateAbChoices();
        }

        static HRow Row(string label, Control c)
        {
            HRow r = new HRow();
            r.Add(new PText(label, TextKind.Muted), Theme.S(110));
            r.Add(c, -1);
            return r;
        }

        // ---------------- refresh

        public override void RefreshView()
        {
            bool connected = X.C.Current != null;
            DeviceRole role = connected ? X.C.Current.Role : DeviceRole.Unknown;
            string sig = role.ToString();
            if (sig != abSig) { abSig = sig; UpdateAbChoices(); }

            string why = null;
            if (!connected) why = "Connect to a mouse on the Device page to run the A/B test.";
            else
            {
                Setting needed = NeededSetting();
                WriteDecision d = X.C.DecisionFor(needed);
                if (!d.Allowed) why = Names.Of(needed) + " is locked: " + d.Reason;
            }
            abLock.Visible = why != null;
            if (why != null) abLock.SetText(why);
            abRun.Enabled = X.CanAct && why == null && (whatBox.SelectedIndex > 0 || aBox.Items.Count > 1);
            abCancel.Enabled = abHost != null && !abHost.Stop;
            bool can = X.CanAct;
            noiseCard.Run.Enabled = can; cpiCard.Run.Enabled = can; tailCard.Run.Enabled = can; clickCard.Run.Enabled = can;
            UpdateDpiFromMouse();
            RefreshHistory();
            ArrangeAll();
        }

        string dpiSig = "";
        void UpdateDpiFromMouse()
        {
            byte[] stages = Snap.Payload(X.C.Latest, Setting.DpiStages);
            byte[] active = Snap.Payload(X.C.Latest, Setting.ActiveStage);
            string sig = (stages == null ? "-" : Compx.Hex(stages)) + "/" + (active == null ? "-" : Compx.Hex(active));
            if (sig == dpiSig) return;
            dpiSig = sig;
            int? dpi = IncaDecode.ActiveDpi(stages, active);   // the reported stage number is 1-based
            if (dpi.HasValue && dpi.Value >= cpiDpi.Minimum && dpi.Value <= cpiDpi.Maximum) cpiDpi.Value = dpi.Value;
        }

        Setting NeededSetting()
        {
            int i = whatBox.SelectedIndex;
            return i >= 0 && i < CompareFlag.Length ? CompareFlag[i] : Setting.PollingRate;
        }

        // Called from the Latency page's "Test it": picks this setting's A/B in the Compare box, and for polling
        // rate, A/B values at the mouse's current rate vs this connection's highest rate. Any other setting (one
        // the A/B here doesn't cover, such as debounce) just leaves the Compare box as it was.
        public void Prepare(Setting s)
        {
            int idx = Array.IndexOf(CompareFlag, s);
            if (idx < 0) return;
            whatBox.SelectedIndex = idx;
            UpdateAbChoices();
            if (idx == 0 && X.C.Current != null)
            {
                int[] rates = RateTable.HzFor(X.C.Current.Role);
                int? cur = PollingHz(Snap.Payload(X.C.Latest, Setting.PollingRate));
                int max = 0;
                foreach (int r in rates) if (r > max) max = r;
                int ia = cur.HasValue ? Array.IndexOf(rates, cur.Value) : -1;
                int ib = Array.IndexOf(rates, max);
                if (ia >= 0) aBox.SelectedIndex = ia;
                if (ib >= 0) bBox.SelectedIndex = ib;
            }
            ArrangeAll();
        }

        static int? PollingHz(byte[] p) { return p != null && p.Length >= 2 ? IncaDecode.PollingHz(p[1]) : null; }

        void UpdateAbChoices()
        {
            bool polling = whatBox.SelectedIndex <= 0;
            abPick.Visible = polling;
            abFlagNote.Visible = !polling;
            if (!polling) abFlagNote.SetText("A: " + Compares[whatBox.SelectedIndex] + " off     B: " + Compares[whatBox.SelectedIndex] + " on.     Your own setting is restored afterwards.");
            aBox.Items.Clear(); bBox.Items.Clear();
            if (polling && X.C.Current != null)
            {
                int[] rates = RateTable.HzFor(X.C.Current.Role);
                foreach (int hz in rates) { aBox.Items.Add(hz + " Hz"); bBox.Items.Add(hz + " Hz"); }
                int a = Array.IndexOf(rates, 1000);
                if (a < 0) a = 0;
                if (aBox.Items.Count > 0) { aBox.SelectedIndex = a; bBox.SelectedIndex = rates.Length - 1; }
            }
            UpdateEstimate();
            ArrangeAll();
        }

        void UpdateEstimate()
        {
            int runs = 2 + 2 * (int)pairsBox.Value;
            int secs = runs * ((int)secondsBox.Value + 3);
            abEstimate.SetText(runs + " runs of " + secondsBox.Value + " s, about " + (secs >= 90 ? (secs / 60) + " min " + (secs % 60) + " s" : secs + " s")
                + " in all. Keep the capture window in front and keep moving the mouse in circles during each run.");
        }

        // ---------------- A/B

        string BuildConditions(DeviceRole role, out Condition a, out Condition b)
        {
            a = new Condition(); b = new Condition();
            if (whatBox.SelectedIndex <= 0)
            {
                int[] rates = RateTable.HzFor(role);
                if (aBox.SelectedIndex < 0 || bBox.SelectedIndex < 0 || aBox.SelectedIndex >= rates.Length || bBox.SelectedIndex >= rates.Length)
                    return "Pick a polling rate for A and for B.";
                int ha = rates[aBox.SelectedIndex], hb = rates[bBox.SelectedIndex];
                if (ha == hb) return "A and B are the same rate. Pick two different rates.";
                a.Name = ha + " Hz"; b.Name = hb + " Hz";
                a.Values.Add(SettingValue.PollingHz(role, ha));
                b.Values.Add(SettingValue.PollingHz(role, hb));
                return null;
            }
            Setting s = NeededSetting();
            a.Name = Names.Of(s) + " off"; b.Name = Names.Of(s) + " on";
            a.Values.Add(SettingValue.Flag(s, false));
            b.Values.Add(SettingValue.Flag(s, true));
            return null;
        }

        void RunAb()
        {
            if (!X.CanAct || X.C.Current == null) return;
            Condition a, b;
            string why = BuildConditions(X.C.Current.Role, out a, out b);
            if (why != null) { abProgress.Kind = TextKind.Warn; abProgress.SetText(why); abProgress.Visible = true; ArrangeAll(); return; }
            int pairs = (int)pairsBox.Value, seconds = (int)secondsBox.Value;
            BenchHost host = new BenchHost(X, delegate(string t) { abProgress.Kind = TextKind.Muted; abProgress.SetText(t); abProgress.Visible = true; ArrangeAll(); });
            abHost = host;
            X.RequestStop = delegate { host.Stop = true; };   // closing the window asks the test to finish and restore
            ClearAbResults();
            abProgress.Kind = TextKind.Muted;
            abProgress.SetText(X.Demo ? "Demo: using synthetic data..." : "Starting. A small capture window opens for each run.");
            abProgress.Visible = true;
            AbReport rep = null; BenchOutcome o = null; string delta = null;
            X.Do(delegate
            {
                List<KeyValuePair<string, string>> facts = EnvFacts.Collect(X);
                rep = X.C.RunAb(a, b, pairs, seconds, host);
                o = BenchText.Ab(rep);
                if (o.Valid) delta = Save(o, facts);
            }, delegate { abHost = null; X.RequestStop = null; ShowAb(rep, o, delta); });
        }

        void ClearAbResults()
        {
            abHead.Visible = false; abLines.Visible = false; abDelta.Visible = false; abRuns.Items.Clear(); abRuns.Visible = false; abRunsNote.Visible = false;
        }

        void ShowAb(AbReport rep, BenchOutcome o, string delta)
        {
            abProgress.Visible = false;
            if (rep == null) { ArrangeAll(); return; }
            bool clean = rep.Stopped == null && rep.Restored;
            abHead.Kind = clean ? TextKind.Good : TextKind.Warn;
            abHead.SetText(o != null && o.Valid ? o.Headline : (rep.Stopped ?? "No usable data."));
            abHead.Visible = true;
            abRuns.BeginUpdate();
            abRuns.Items.Clear();
            foreach (AbRun run in rep.Runs)
            {
                ListViewItem it = new ListViewItem((run.Index + 1) + (run.Attempt > 1 ? " (2nd try)" : ""));
                it.SubItems.Add(run.Name ?? "");
                bool ok = run.Stats != null && run.Stats.Valid;
                it.SubItems.Add(ok ? BenchStore.Num(run.Stats.ActiveReportsPerSecond) : "-");
                it.SubItems.Add(ok ? BenchStore.Num(run.Stats.P99Us) : "-");
                it.SubItems.Add(ok ? BenchStore.Num(run.Stats.ActiveMaxUs) : "-");
                it.SubItems.Add(ok ? run.Stats.ActiveStalls.ToString() : "-");
                it.SubItems.Add(ok ? run.Stats.ActiveMissedSlots.ToString() : "-");
                it.SubItems.Add(ok ? run.Stats.Pauses.ToString() : "-");
                it.SubItems.Add(run.Excluded ? "excluded: " + run.ExcludedReason : (run.Applied != null ? "apply failed" : ""));
                if (run.Excluded || run.Applied != null) it.ForeColor = Theme.AmberFg;
                abRuns.Items.Add(it);
            }
            abRuns.EndUpdate();
            abRuns.Visible = rep.Runs.Count > 0;
            abRunsNote.Visible = rep.Runs.Count > 0;
            List<string> lines = new List<string>();
            if (o != null && o.Valid) lines.AddRange(o.Lines);
            else { lines.Add(rep.RestoreMessage ?? ""); lines.Add(rep.Disclaimer); }
            abLines.SetText(string.Join("\n", lines.ToArray()));
            abLines.Visible = true;
            abDelta.SetText(delta ?? "");
            abDelta.Visible = !string.IsNullOrEmpty(delta);
            ArrangeAll();
        }

        // ---------------- single tests

        void RunNoise()
        {
            int secs = (int)noiseSecs.Value;
            RunSingle(noiseCard, delegate { return Captures.Noise(X, secs); }, delegate(RawCapture c) { return BenchText.Noise(NoiseStats.Compute(c)); });
        }

        void RunCpi()
        {
            int secs = 10;
            double mm = (double)cpiMm.Value;
            int dpi = (int)cpiDpi.Value;
            RunSingle(cpiCard, delegate { return Captures.Swipe(X, mm, dpi, secs); }, delegate(RawCapture c) { return BenchText.Cpi(CpiCheck.Compute(c, mm, dpi)); });
        }

        void RunTail()
        {
            int secs = (int)tailSecs.Value;
            RunSingle(tailCard, delegate { return Captures.Flicks(X, secs); }, delegate(RawCapture c) { return BenchText.Tail(TailStats.Compute(c)); });
        }

        void RunSpeed()
        {
            int secs = (int)speedSecs.Value;
            RawCapture slow = null;
            RunSingle(speedCard,
                delegate { slow = Captures.SpeedSlow(X, secs); return slow == null ? null : Captures.SpeedFast(X, secs); },
                delegate(RawCapture fast) { return BenchText.Speed(SpeedConsistency.Compute(slow, fast)); });
        }

        void RunClick()
        {
            int secs = (int)clickSecs.Value;
            double gap = (double)clickGap.Value;
            RunSingle(clickCard, delegate { return Captures.Clicks(X, secs); }, delegate(RawCapture c) { return BenchText.Click(ClickStats.Compute(c, gap)); });
        }

        void RunSingle(TestCard card, Func<RawCapture> capture, Func<RawCapture, BenchOutcome> analyze)
        {
            if (!X.CanAct) return;
            BenchOutcome o = null; string delta = null;
            card.Started(X.Demo ? "Demo: using synthetic data..." : "A small window is opening and will take focus. Follow its prompt.");
            ArrangeAll();
            X.Do(delegate
            {
                RawCapture cap = capture();
                if (cap == null)
                {
                    o = new BenchOutcome();
                    o.Invalid = "Not counted: the capture window could not run.";
                    return;
                }
                o = analyze(cap);
                if (o.Valid) delta = Save(o, EnvFacts.Collect(X));
            }, delegate { card.Show(o, delta); ArrangeAll(); });
        }

        // Worker thread: saves the run and returns the before/after text.
        string Save(BenchOutcome o, List<KeyValuePair<string, string>> facts)
        {
            BenchRecord rec = BenchText.ToRecord(X, o, facts);
            string msg;
            if (!BenchStore.TrySave(X.Paths.Benchmarks, rec, out msg)) return msg;
            List<string> problems;
            return BenchText.Delta(BenchStore.LoadAll(X.Paths.Benchmarks, out problems), rec);
        }

        // ---------------- history

        void RefreshHistory()
        {
            List<string> problems;
            List<BenchRecord> all = BenchStore.LoadAll(X.Paths.Benchmarks, out problems);
            string sig = all.Count + ":" + (all.Count > 0 ? all[0].Id : "");
            if (sig == historySig) return;
            historySig = sig;
            history.BeginUpdate();
            history.Items.Clear();
            for (int i = 0; i < all.Count && i < 100; i++)
            {
                BenchRecord r = all[i];
                ListViewItem it = new ListViewItem(r.Utc ?? "");
                it.SubItems.Add(r.Title + (r.Demo ? " (demo)" : ""));
                it.SubItems.Add(r.Role ?? "");
                it.SubItems.Add(r.Summary ?? "");
                history.Items.Add(it);
            }
            history.EndUpdate();
            historyNote.SetText(all.Count == 0
                ? "No runs saved yet. Each finished test is saved in " + X.Paths.Benchmarks + "."
                : all.Count + " run(s) saved in " + X.Paths.Benchmarks + ", newest first." + (problems.Count > 0 ? " Skipped " + problems.Count + " unreadable file(s)." : ""));
        }

        // Demo and self-test only: runs every test once on synthetic data, one after another, then calls `finished`.
        public void DemoRunAll(Action finished)
        {
            List<Action> steps = new List<Action>();
            steps.Add(RunNoise); steps.Add(RunCpi); steps.Add(RunSpeed); steps.Add(RunTail); steps.Add(RunClick); steps.Add(RunAb);
            Timer t = new Timer();
            t.Interval = 100;
            t.Tick += delegate
            {
                if (!X.CanAct) return;
                if (steps.Count == 0)
                {
                    t.Stop(); t.Dispose();
                    if (finished != null) finished();
                    return;
                }
                Action a = steps[0];
                steps.RemoveAt(0);
                a();
            };
            t.Start();
        }

        // ---------------- one single-purpose test

        sealed class TestCard : PCard
        {
            public PButton Run;
            PText status, headline, lines, delta;
            readonly EventHandler onRun;

            public TestCard(string title, string what, string how, EventHandler onRun)
            {
                this.onRun = onRun;
                AddHeading(title);
                Add(new PText(what, TextKind.Body));
                Add(new PText(how, TextKind.Muted));
            }

            public void Finish(string runLabel)
            {
                HRow r = new HRow();
                Run = Ui.Button(runLabel, ButtonKind.Primary, onRun);
                r.Add(Run, -1);
                status = r.Add(new PText("", TextKind.Small), 0);
                Add(r, Theme.S(4));
                headline = Add(new PText("", TextKind.Bold));
                lines = Add(new PText("", TextKind.Muted));
                delta = Add(new PText("", TextKind.Muted));
                headline.Visible = false; lines.Visible = false; delta.Visible = false;
            }

            public void Started(string text)
            {
                status.SetText(text);
                headline.Visible = false; lines.Visible = false; delta.Visible = false;
            }

            public void Show(BenchOutcome o, string deltaText)
            {
                status.SetText("");
                if (o == null) return;
                headline.Visible = true;
                if (!o.Valid)
                {
                    headline.Kind = TextKind.Warn;
                    headline.SetText(o.Invalid ?? "Not counted.");
                    lines.Visible = false; delta.Visible = false;
                    return;
                }
                headline.Kind = TextKind.Good;
                headline.SetText(o.Headline);
                lines.SetText(string.Join("\n", o.Lines.ToArray()));
                lines.Visible = o.Lines.Count > 0;
                delta.SetText(deltaText ?? "");
                delta.Visible = !string.IsNullOrEmpty(deltaText);
            }
        }
    }
}
