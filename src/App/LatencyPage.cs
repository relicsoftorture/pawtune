using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // First page: plain-language advice for the stock settings LatencyAdvisor knows about, each with "Test it"
    // (opens the matching Benchmark comparison) and, when a concrete change can't hurt anything else, "Apply"
    // (the existing gated AppController.Apply). Reads nothing and sends nothing on its own: it only looks at
    // the snapshot the Device/Tune pages already keep current.
    internal sealed class LatencyPage : PageBase
    {
        static readonly Setting[] RowOrder = new Setting[]
        {
            Setting.Debounce, Setting.PollingRate, Setting.MotionSync, Setting.CompetitiveMode,
            Setting.RippleControl, Setting.AngleSnapping, Setting.DpiStages, Setting.HyperMode, Setting.SleepTimeout
        };

        readonly PText verdict;
        readonly List<LatencyRow> rows = new List<LatencyRow>();

        public LatencyPage(UiContext x)
            : base(x, "Latency", "What the stock settings reported to cost latency look like on your mouse right now, and what is worth testing.")
        {
            PCard head = new PCard();
            verdict = head.Add(new PText("", TextKind.Bold));
            AddCard(head);

            PCard list = new PCard();
            list.AddHeading("Settings");
            foreach (Setting s in RowOrder)
            {
                LatencyRow r = new LatencyRow(X, s);
                rows.Add(r);
                list.Add(r, 0);
            }
            AddCard(list);

            PCard no = new PCard();
            no.AddHeading("What this page can't tell you");
            no.Add(new PText("This is advice from LAMZU's and reviewers' own reported numbers (see docs/research/), not a measurement of your mouse. Click latency and motion latency can't be measured in software at all; Benchmark says what can be.", TextKind.Body));
            AddCard(no);
        }

        public override void RefreshView()
        {
            AppController c = X.C;
            bool connected = c.Current != null;
            List<Advice> advice = connected ? LatencyAdvisor.Evaluate(c.Latest, c.Current.Role) : new List<Advice>();
            Dictionary<Setting, Advice> bySetting = new Dictionary<Setting, Advice>();
            foreach (Advice a in advice) bySetting[a.Setting] = a;

            if (!connected)
            {
                verdict.Kind = TextKind.Warn;
                verdict.SetText("Not connected. Connect on the Device page to see advice for your mouse.");
            }
            else
            {
                int test = 0;
                foreach (Advice a in advice) if (a.Verdict == AdviceVerdict.Test) test++;
                if (test == 0) { verdict.Kind = TextKind.Good; verdict.SetText("Nothing flagged: every stock setting checked here is already at its lower-latency choice."); }
                else { verdict.Kind = TextKind.Warn; verdict.SetText(test + " setting(s) below worth testing."); }
            }

            foreach (LatencyRow r in rows)
            {
                Advice a;
                bySetting.TryGetValue(r.Setting, out a);
                r.Refresh(a, connected);
            }
            ArrangeAll();
        }

        // Test hook: applies the row's suggestion as if its Apply button were clicked. False if there wasn't one
        // to click (no suggestion, or it is locked).
        public bool TestApply(Setting s)
        {
            foreach (LatencyRow r in rows) if (r.Setting == s) return r.TryApply();
            return false;
        }
    }

    // One row of advice: name and verdict badge, what the mouse holds now, why, and Test it / Apply.
    internal sealed class LatencyRow : VStack
    {
        readonly UiContext x;
        public readonly Setting Setting;
        readonly PText now, why, result;
        readonly PBadge badge = new PBadge();
        readonly PButton apply, test;
        SettingValue suggest;

        public LatencyRow(UiContext x, Setting setting)
        {
            this.x = x;
            Setting = setting;
            BackColor = Theme.Card;
            Pad = new Padding(0, Theme.S(12), 0, Theme.S(12));
            Gap = Theme.S(6);

            HRow head = new HRow();
            head.Add(new PText(Names.Of(setting), TextKind.Bold), 0);
            head.AddRight(badge, -1);
            Add(head);

            now = Add(new PText("", TextKind.Body));
            why = Add(new PText("", TextKind.Small));

            HRow bar = new HRow();
            test = Ui.Button("Test it", ButtonKind.Soft, delegate { DoTest(); });
            apply = Ui.Button("Apply", ButtonKind.Primary, delegate { DoApply(); });
            bar.Add(test, -1);
            bar.AddRight(apply, -1);
            Add(bar, Theme.S(4));
            result = Add(new PText("", TextKind.Body));
            result.Visible = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }

        public void Refresh(Advice a, bool connected)
        {
            result.Visible = false;
            if (a == null)
            {
                badge.Set("Not read", Theme.GreyFg, Theme.GreyBg);
                now.SetText(connected ? "On the mouse: not read" : "On the mouse: not connected");
                why.SetHintText(connected ? "Could not be read on this connection." : "Connect on the Device page first.");
                suggest = null;
                apply.Visible = false;
                test.Visible = false;
                return;
            }
            now.SetText("On the mouse: " + a.Now);
            why.SetHintText(a.Why);
            suggest = a.Suggest;
            switch (a.Verdict)
            {
                case AdviceVerdict.Good: badge.Set("Good", Theme.MintFg, Theme.MintBg); break;
                case AdviceVerdict.Test: badge.Set("Worth testing", Theme.AmberFg, Theme.AmberBg); break;
                default: badge.Set("Info", Theme.GreyFg, Theme.GreyBg); break;
            }
            bool canApply = suggest != null && connected && x.C.DecisionFor(Setting).Allowed;
            apply.Visible = suggest != null;
            apply.Enabled = canApply && x.CanAct;
            test.Visible = a.CanTest;
            test.Enabled = connected && x.CanAct;
        }

        public bool TryApply()
        {
            if (!apply.Visible || !apply.Enabled) return false;
            DoApply();
            return true;
        }

        void DoApply()
        {
            if (!x.CanAct || suggest == null) return;
            ApplyResult res = null;
            x.Do(delegate { res = x.C.Apply(suggest); }, delegate { Show(res); });
        }

        void Show(ApplyResult r)
        {
            if (r == null) return;
            TextKind kind = r.Status == ApplyStatus.Applied ? TextKind.Good : (r.Status == ApplyStatus.RollbackFailed ? TextKind.Danger : TextKind.Warn);
            result.Kind = kind;
            result.Visible = true;
            result.SetText(Names.Status(r.Status) + ": " + (r.Message ?? ""));
            Flow.Relayout(this);
        }

        void DoTest()
        {
            int i = Array.IndexOf(MainForm.PageNames, "Benchmark");
            BenchPage bp = i >= 0 ? x.Form.PageAt(i) as BenchPage : null;
            if (bp != null) bp.Prepare(Setting);
            x.Form.ShowPage("Benchmark");
        }
    }
}
