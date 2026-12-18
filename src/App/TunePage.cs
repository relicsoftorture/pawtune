using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    internal sealed class TunePage : PageBase
    {
        readonly List<SettingRow> rows = new List<SettingRow>();
        readonly PBadge step1 = new PBadge(), step2 = new PBadge(), step3 = new PBadge();
        readonly PText step2Text, whyText, noticeText, introText, summaryText;
        readonly HRow r1Row, r2Row, r3Row;
        readonly PButton accept, selfTest, readAgain;
        readonly ComboBox pollingBox;
        readonly HRow dpiBoxes = new HRow();
        readonly List<NumericUpDown> dpiNums = new List<NumericUpDown>();
        DeviceRole pollingRole = DeviceRole.Unknown;

        public TunePage(UiContext x)
            : base(x, "Tune", "Change settings stored in the mouse. Every change is read back, and undone automatically if the mouse doesn't hold it.")
        {
            // ---- the ladder
            PCard gate = new PCard();
            gate.AddHeading("Unlocking changes");
            summaryText = gate.Add(new PText("", TextKind.Good));
            summaryText.Visible = false;
            introText = gate.Add(new PText("Writes unlock in three steps. You accept the notice once; the stock snapshot and the self-test are repeated for each connection and firmware version. The write commands come from documentation of similar LAMZU mice, so each setting stays Experimental until it is read back on your INCA.", TextKind.Muted));

            r1Row = new HRow();
            r1Row.Add(step1, -1);
            r1Row.Add(new PText("Accept the notice", TextKind.Bold), 0);
            accept = Ui.Button("I understand", ButtonKind.Primary, delegate { X.C.AcknowledgeWrites(); X.Form.RefreshAll(); });
            r1Row.AddRight(accept, -1);
            gate.Add(r1Row);
            noticeText = gate.Add(new PText("PawTune changes settings inside your mouse. It checks every change by reading it back and puts the old value back if the mouse didn't keep the new one, and it keeps a way back (the stock snapshot). It never flashes firmware. Changes outside what LAMZU Aurora offers may behave differently on your firmware; that is what the next step finds out.", TextKind.Small));

            r2Row = new HRow();
            r2Row.Add(step2, -1);
            step2Text = r2Row.Add(new PText("Angle-snapping self-test on this connection", TextKind.Bold), 0);
            selfTest = Ui.Button("Run self-test", ButtonKind.Primary, delegate { RunSelfTest(); });
            r2Row.AddRight(selfTest, -1);
            gate.Add(r2Row, Theme.S(4));

            r3Row = new HRow();
            r3Row.Add(step3, -1);
            r3Row.Add(new PText("Every other setting unlocks", TextKind.Bold), 0);
            gate.Add(r3Row, Theme.S(4));

            whyText = gate.Add(new PText("", TextKind.Warn), Theme.S(4));
            HRow bar = new HRow();
            readAgain = Ui.Button("Read the mouse again", ButtonKind.Soft, delegate { if (X.CanAct) X.Do(delegate { X.C.Refresh(); }); });
            bar.Add(readAgain, -1);
            gate.Add(bar, Theme.S(4));
            AddCard(gate);

            // ---- latency
            PCard latency = new PCard();
            latency.AddHeading("Latency");
            pollingBox = Ui.Combo(Theme.S(130));
            SettingRow polling = Row(latency, Setting.PollingRate, "Polling rate",
                "How often the mouse reports to the PC. Only rates this connection supports are listed. Check the effect in Benchmark before keeping a change.", pollingBox);
            polling.ReadEditor = delegate
            {
                if (pollingBox.SelectedIndex < 0 || X.C.Current == null) return null;
                int hz;
                return int.TryParse(Digits(pollingBox.SelectedItem.ToString()), out hz) ? SettingValue.PollingHz(X.C.Current.Role, hz) : null;
            };
            polling.ShowOnMouse = delegate(byte[] p)
            {
                int? hz = p.Length >= 2 ? IncaDecode.PollingHz(p[1]) : null;
                if (hz.HasValue) SelectItem(pollingBox, hz.Value + " Hz");
            };

            NumericUpDown deb = Ui.Number(0, 15, 0, Theme.S(90));
            SettingRow debounce = Row(latency, Setting.Debounce, "Click debounce (ms)",
                "Lower can feel quicker but may double-click. Check the click test in Benchmark. Software can't measure click latency.", deb);
            debounce.ReadEditor = delegate { return SettingValue.DebounceMs((int)deb.Value); };
            debounce.ShowOnMouse = delegate(byte[] p) { if (p.Length >= 2 && p[1] <= 15) deb.Value = p[1]; };

            NumericUpDown sleep = Ui.Number(10, 1800, 60, Theme.S(100));
            sleep.Increment = 10;
            SettingRow sl = Row(latency, Setting.SleepTimeout, "Sleep timeout (seconds)",
                "How long the mouse waits before sleeping. Shorter saves battery. Wake-up delay can't be measured in software.", sleep);
            sl.ReadEditor = delegate { return SettingValue.SleepSeconds((int)sleep.Value); };
            sl.ShowOnMouse = delegate(byte[] p)
            {
                int? s = IncaDecode.SleepSeconds(p);
                if (s.HasValue && s.Value >= 10 && s.Value <= 1800) sleep.Value = s.Value;
            };
            AddCard(latency);

            // ---- sensor
            PCard sensor = new PCard();
            sensor.AddHeading("Sensor");
            SettingRow dpi = Row(sensor, Setting.DpiStages, "DPI stages",
                "Edit the value of each stage (steps of 50, X and Y equal). The number of stages stays as it is.", null);
            dpiBoxes.BackColor = Theme.Card;
            dpi.AddBelow(dpiBoxes);
            dpi.ReadEditor = delegate
            {
                if (dpiNums.Count == 0) return null;
                int[] v = new int[dpiNums.Count];
                for (int i = 0; i < v.Length; i++) v[i] = (int)dpiNums[i].Value;
                return SettingValue.Dpi(v);
            };
            dpi.ShowOnMouse = delegate(byte[] p) { ShowDpi(SettingValue.NormalizeReply(Setting.DpiStages, p)); };

            ComboBox lift = Ui.Combo(Theme.S(110), "0.7 mm", "1 mm", "2 mm");
            SettingRow lo = Row(sensor, Setting.LiftOff, "Lift-off distance",
                "How high the mouse can be lifted before it stops tracking. 0.7 mm is reported on sister LAMZU devices and unverified on the INCA.", lift);
            lo.ReadEditor = delegate { return SettingValue.LiftOffMm(lift.SelectedIndex == 0 ? 0.7 : (lift.SelectedIndex == 1 ? 1.0 : 2.0)); };
            lo.ShowOnMouse = delegate(byte[] p)
            {
                double? mm = p.Length >= 2 ? IncaDecode.LiftOffMm(p[1]) : null;
                if (mm.HasValue) SelectItem(lift, (mm.Value == 0.7 ? "0.7" : mm.Value.ToString("0")) + " mm");
            };

            Flag(sensor, Setting.AngleSnapping, "Angle snapping", "Straightens small wobbles in a line. Keep it off for aim. It is the first rung of the ladder because it is the safest toggle to test.");
            Flag(sensor, Setting.MotionSync, "Motion Sync", "Aligns sensor frames with USB reports. At 8K, measure before deciding. Its effect on latency can't be measured in software.");
            Flag(sensor, Setting.RippleControl, "Ripple control", "A sensor smoothing option in LAMZU's own settings. What it does exactly is reported, not confirmed, on the INCA.");
            Flag(sensor, Setting.HyperMode, "Hyper mode", "A LAMZU option whose exact effect isn't documented. Change one thing at a time and keep the read-back.");
            Flag(sensor, Setting.CompetitiveMode, "Competitive mode", "A LAMZU option whose exact effect isn't documented. Change one thing at a time and keep the read-back.");
            AddCard(sensor);

            // ---- read-only
            PCard ro = new PCard();
            ro.AddHeading("Shown, not changed");
            ReadOnlyRow(ro, Setting.ActiveProfile, "Active profile", "Switch profiles with the mouse itself. PawTune works on the active one.");
            ReadOnlyRow(ro, Setting.ActiveStage, "Active DPI stage", "Switch stages with the mouse's DPI button.");
            ReadOnlyRow(ro, Setting.SeparateAxes, "Separate X/Y", "PawTune keeps X and Y equal, so it doesn't change this.");
            AddCard(ro);
        }

        SettingRow Row(PCard card, Setting s, string name, string hint, Control editor)
        {
            SettingRow r = new SettingRow(X, s, name, hint, editor, false);
            rows.Add(r);
            card.Add(r, 0);
            return r;
        }

        void Flag(PCard card, Setting s, string name, string hint)
        {
            PToggle t = new PToggle();
            SettingRow r = Row(card, s, name, hint, t);
            r.ReadEditor = delegate { return SettingValue.Flag(s, t.Checked); };
            r.ShowOnMouse = delegate(byte[] p) { bool? on = IncaDecode.Flag(p); if (on.HasValue) t.SetSilently(on.Value); };
        }

        void ReadOnlyRow(PCard card, Setting s, string name, string hint)
        {
            SettingRow r = new SettingRow(X, s, name, hint, null, true);
            rows.Add(r);
            card.Add(r, 0);
        }

        static string Digits(string s)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            foreach (char c in s) if (char.IsDigit(c)) b.Append(c);
            return b.ToString();
        }

        static void SelectItem(ComboBox box, string text)
        {
            int i = box.Items.IndexOf(text);
            if (i >= 0) box.SelectedIndex = i;
        }

        void ShowDpi(byte[] p)
        {
            DpiStage[] st = IncaDecode.DpiStages(p);
            if (st.Length != dpiNums.Count)
            {
                dpiBoxes.Controls.Clear();
                dpiNums.Clear();
                dpiBoxes.ClearSlots();
                for (int i = 0; i < st.Length; i++)
                {
                    NumericUpDown n = Ui.Number(50, 30000, 800, Theme.S(86));
                    n.Increment = 50;
                    dpiNums.Add(n);
                    dpiBoxes.Add(n, -1);
                }
            }
            for (int i = 0; i < st.Length; i++)
                dpiNums[i].Value = Math.Max(50, Math.Min(30000, st[i].X));
        }

        void RunSelfTest()
        {
            if (!X.CanAct) return;
            SelfTestResult res = null;
            X.Do(delegate { res = X.C.Verify(Setting.AngleSnapping); }, delegate
            {
                foreach (SettingRow r in rows) if (r.Setting == Setting.AngleSnapping) { r.ClearResult(); }
                whyText.Kind = res != null && res.Passed ? TextKind.Good : TextKind.Danger;
                whyText.Visible = true;
                whyText.SetText(res == null ? "" : res.Message);
            });
        }

        public override void RefreshView()
        {
            AppController c = X.C;
            bool connected = c.Current != null;
            bool ack = c.Acknowledged;
            bool angleDone = connected && c.SelfTestPassed;
            bool canSelfTest = connected && c.DecisionFor(Setting.AngleSnapping).Allowed && !angleDone;

            Stage(step1, ack ? 2 : 1);
            Stage(step2, angleDone ? 2 : (ack && connected ? 1 : 0));
            Stage(step3, angleDone ? 2 : 0);
            accept.Visible = !ack;
            noticeText.Visible = !ack;
            selfTest.Visible = !angleDone;
            selfTest.Enabled = canSelfTest && X.CanAct;
            step2Text.SetText(connected ? "Angle-snapping self-test on " + c.Current.Title : "Angle-snapping self-test (connect on the Device page first)");

            bool unlocked = ack && angleDone;
            introText.Visible = !unlocked;
            r1Row.Visible = !unlocked;
            r2Row.Visible = !unlocked;
            r3Row.Visible = !unlocked;
            summaryText.Visible = unlocked;
            if (unlocked) summaryText.SetText("Unlocked" + (connected ? " on " + c.Current.Title : "") + ".");

            if (!connected) { whyText.Kind = TextKind.Warn; whyText.Visible = true; whyText.SetText("Not connected to a mouse."); }
            else
            {
                WriteDecision d = c.DecisionFor(Setting.Debounce);
                if (!d.Allowed) { whyText.Kind = TextKind.Warn; whyText.Visible = true; whyText.SetText("Why the other settings are locked: " + d.Reason); }
                else if (whyText.Kind == TextKind.Warn) whyText.Visible = false;
            }
            readAgain.Enabled = connected && X.CanAct;

            if (connected && pollingRole != c.Current.Role)
            {
                pollingRole = c.Current.Role;
                pollingBox.Items.Clear();
                foreach (int hz in RateTable.HzFor(pollingRole)) pollingBox.Items.Add(hz + " Hz");
                if (pollingBox.Items.Count > 0) pollingBox.SelectedIndex = 0;
                foreach (SettingRow r in rows) if (r.Setting == Setting.PollingRate) { r.ClearResult(); }
            }
            pollingBox.Enabled = connected;
            foreach (SettingRow r in rows) r.RefreshRow();
            ArrangeAll();
        }

        // 0 waiting, 1 next, 2 done
        static void Stage(PBadge b, int stage)
        {
            if (stage == 2) b.Set("Done", Theme.MintFg, Theme.MintBg);
            else if (stage == 1) b.Set("Next", Theme.AccentDeep, Theme.AccentSoft);
            else b.Set("Waiting", Theme.GreyFg, Theme.GreyBg);
        }
    }
}
