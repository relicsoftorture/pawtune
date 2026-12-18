using System;
using System.Drawing;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // One setting: name and badge, a hint, what the mouse holds now, an editor, Apply and Verify, and the plain outcome.
    internal sealed class SettingRow : VStack
    {
        readonly UiContext x;
        public readonly Setting Setting;
        readonly PText current, result, locked;
        readonly PBadge badge = new PBadge();
        readonly PButton apply, verify;
        readonly HRow editLine = new HRow();
        string lastHex;
        public bool ReadOnly;
        public Func<SettingValue> ReadEditor;    // the value the editor shows now; null when it isn't valid
        public Action<byte[]> ShowOnMouse;       // put the mouse's value (reply payload) into the editor
        public Func<string> Unit = delegate { return ""; };

        public SettingRow(UiContext x, Setting setting, string name, string hintText, Control editor, bool readOnly)
        {
            this.x = x;
            Setting = setting;
            ReadOnly = readOnly;
            BackColor = Theme.Card;
            Pad = new Padding(0, Theme.S(12), 0, Theme.S(12));
            Gap = Theme.S(6);

            HRow head = new HRow();
            head.Add(new PText(name, TextKind.Bold), 0);
            head.AddRight(badge, -1);
            Add(head);
            PText hint = Add(new PText("", TextKind.Small));
            hint.SetHintText(hintText);

            current = new PText("", TextKind.Body);
            editLine.Add(current, 0);
            apply = new PButton("Apply", ButtonKind.Primary);
            apply.MinWidth = Theme.S(64);
            verify = new PButton("Verify", ButtonKind.Soft);
            verify.MinWidth = Theme.S(64);
            apply.Click += delegate { DoApply(); };
            verify.Click += delegate { DoVerify(); };
            if (!readOnly)
            {
                editLine.AddRight(verify, -1);
                editLine.AddRight(apply, -1);
                if (editor != null) editLine.AddRight(editor, -1);
            }
            Add(editLine);
            locked = Add(new PText("", TextKind.Small));
            result = Add(new PText("", TextKind.Body));
            result.Visible = false;
        }

        // A second line for wide editors (the DPI stages).
        public void AddBelow(Control c) { Controls.Add(c); Reorder(c); }
        void Reorder(Control c) { Controls.SetChildIndex(c, Controls.GetChildIndex(locked)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
        }

        public void RefreshRow()
        {
            IncaSnapshot snap = x.C.Latest;
            bool connected = x.C.Current != null;
            byte[] p = Snap.Payload(snap, Setting);
            string now = !connected ? "not connected" : (p == null ? Snap.Why(snap, Setting) : IncaReader.Format(Setting, p));
            current.SetText("On the mouse: " + now);

            string hex = p == null ? null : Compx.Hex(p);
            if (hex != lastHex)
            {
                lastHex = hex;
                if (p != null && ShowOnMouse != null) ShowOnMouse(p);
            }

            if (ReadOnly) badge.Set("Read-only", Theme.GreyFg, Theme.GreyBg);
            else badge.SetBadge(x.C.BadgeFor(Setting));

            bool open = !ReadOnly && connected && x.C.DecisionFor(Setting).Allowed;
            bool act = open && x.CanAct;
            apply.Enabled = act;
            verify.Enabled = act;
            locked.Visible = !ReadOnly && !open;
            if (locked.Visible) locked.SetText(!connected ? "Connect on the Device page first." : "Locked: finish the steps at the top of this page.");
        }

        public void ClearResult() { result.Visible = false; }

        void ShowResult(string text, TextKind kind)
        {
            result.Kind = kind;
            result.Visible = true;
            result.SetText(text);
            Flow.Relayout(this);
        }

        void DoApply()
        {
            if (!x.CanAct) return;
            SettingValue v;
            try { v = ReadEditor == null ? null : ReadEditor(); }
            catch (ArgumentException e) { ShowResult("Not changed: " + e.Message + ".", TextKind.Warn); return; }
            if (v == null) { ShowResult("Not changed: that value isn't valid.", TextKind.Warn); return; }
            ApplyResult res = null;
            x.Do(delegate { res = x.C.Apply(v); }, delegate { Show(res); });
        }

        void Show(ApplyResult r)
        {
            if (r == null) return;
            string msg = r.Message ?? "";
            string head;
            TextKind kind = TextKind.Warn;
            switch (r.Status)
            {
                case ApplyStatus.Applied: head = "Applied. "; kind = TextKind.Good; break;
                case ApplyStatus.NotApplied: head = "Not applied. "; break;
                case ApplyStatus.RolledBack: head = "Rolled back. "; break;
                case ApplyStatus.RollbackFailed: head = "Rollback failed. "; kind = TextKind.Danger; break;
                case ApplyStatus.Unreadable: head = "Nothing was written. "; break;
                default: head = "Refused. "; break;
            }
            string extra = r.SideEffects != null && r.SideEffects.Count > 0 ? " Also changed on the mouse: " + string.Join(", ", r.SideEffects.ConvertAll<string>(delegate(Setting s) { return s.ToString(); }).ToArray()) + "." : "";
            ShowResult(head + msg + extra, kind);
            if (r.Status != ApplyStatus.Applied)
            {
                byte[] p = Snap.Payload(x.C.Latest, Setting);
                if (p != null && ShowOnMouse != null) ShowOnMouse(p);
            }
        }

        void DoVerify()
        {
            if (!x.CanAct) return;
            SelfTestResult res = null;
            x.Do(delegate { res = x.C.Verify(Setting); }, delegate
            {
                if (res != null) ShowResult((res.Passed ? "Verified. " : "Self-test failed. ") + res.Message, res.Passed ? TextKind.Good : TextKind.Danger);
            });
        }
    }
}
