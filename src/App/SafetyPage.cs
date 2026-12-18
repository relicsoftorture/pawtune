using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // A details list that sizes itself to the width the layout gives it. Owner-drawn so the header and rows
    // take the dark palette instead of native Windows ListView chrome; a row's or sub-item's own ForeColor/
    // BackColor (set by callers to flag an excluded or failed entry) still wins via the same ambient fallback
    // WinForms already gives ListViewItem.ForeColor/BackColor when a value was never set explicitly.
    internal sealed class FillList : ListView, IFlow
    {
        readonly int[] weights;
        public FillList(int height, string[] columns, int[] weights)
        {
            this.weights = weights;
            View = View.Details;
            FullRowSelect = true;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            BorderStyle = BorderStyle.FixedSingle;
            Font = Theme.Small;
            HideSelection = true;
            Height = height;
            OwnerDraw = true;
            BackColor = Theme.Card;
            ForeColor = Theme.Ink;
            HandleCreated += delegate { PawTune.Win.DarkMode.UseDarkControlTheme(this); };
            DrawColumnHeader += OnDrawColumnHeader;
            DrawItem += OnDrawItem;
            DrawSubItem += OnDrawSubItem;
            foreach (string c in columns) Columns.Add(c, 80);
        }

        public int Arrange(int width)
        {
            Width = width;
            int avail = Math.Max(Theme.S(200), width - SystemInformation.VerticalScrollBarWidth - Theme.S(6));
            int total = 0;
            foreach (int w in weights) total += w;
            for (int i = 0; i < Columns.Count; i++) Columns[i].Width = avail * weights[i] / total;
            return Height;
        }

        static void OnDrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.Raised)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, Theme.Small, e.Bounds, Theme.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            using (Pen p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        // DrawItem fires once per row before its DrawSubItem calls; the content is fully handled per sub-item.
        static void OnDrawItem(object sender, DrawListViewItemEventArgs e) { }

        void OnDrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            Color back = e.Item.Selected ? Theme.AccentSoft : e.SubItem.BackColor;
            Color fore = e.SubItem.ForeColor;
            using (SolidBrush b = new SolidBrush(back)) e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Font, e.Bounds, fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    // What PawTune promises, why changes are currently locked or open, the journal of every write, and how to recover.
    internal sealed class SafetyPage : PageBase
    {
        readonly PBadge gConn = new PBadge(), gFw = new PBadge(), gAck = new PBadge(), gStock = new PBadge(), gSnap = new PBadge();
        readonly PText gateResult, quietText, auroraText, folderMsg, journalNote;
        readonly FillList journal;
        readonly PButton openFolder;
        readonly PToggle trayToggle = new PToggle();
        readonly PText trayMsg;
        string journalSig = "";

        public SafetyPage(UiContext x)
            : base(x, "Safety", "What PawTune will and won't do, why changes are locked or open right now, and everything it has written to the mouse.")
        {
            PCard rules = new PCard();
            rules.AddHeading("The rules");
            string[] lines = new string[]
            {
                "It only talks to the INCA's configuration interface, with commands from a fixed allow-list. Anything not on the list is never sent, not even to look. The one opt-in exception is the six sister-mouse reads on the Lab page: each is sent only when you confirm it, on its own read-only channel, between two full reads of the mouse to catch a change, and the matching write commands are never sent.",
                "It never flashes firmware and never touches a device that is in update (bootloader) mode.",
                "Every change is a cycle: read the setting, write it, read it back, and put the old value back if the mouse didn't keep the new one. Each cycle is written to the journal below before the write happens.",
                "A stock snapshot is saved before the first change, so there is always a way back.",
                "It stays quiet while Windows reports a game or full-screen app in front. Games in a borderless window are not always reported that way, so PawTune only reads the mouse by itself (after a plug or unplug) while its own window is in front; everything else happens when you press a button. It never reads or touches game processes.",
                "No drivers, no input injection, no always-on mouse listener. During a benchmark it reads only mouse motion and button timestamps, only while the test runs.",
                "Every setting is labelled Experimental until it has been read back on your own INCA. Latency is not something software can measure, so nothing here claims it."
            };
            foreach (string l in lines) rules.Add(new PText(l, TextKind.Body));
            AddCard(rules);

            PCard gate = new PCard();
            gate.AddHeading("Changes on this connection");
            gate.Add(Check(gConn, "A mouse is connected"));
            gate.Add(Check(gFw, "Its firmware version was read"));
            gate.Add(Check(gAck, "You accepted the notice on the Tune page"));
            gate.Add(Check(gStock, "A stock snapshot is saved"));
            gate.Add(Check(gSnap, "The angle-snapping self-test passed on this connection and firmware"));
            gateResult = gate.Add(new PText("", TextKind.Body), Theme.S(4));
            AddCard(gate);

            PCard jc = new PCard();
            jc.AddHeading("Journal of writes");
            journalNote = jc.Add(new PText("", TextKind.Muted));
            journal = new FillList(Theme.S(300), new string[] { "When (UTC)", "Setting", "Connection", "Before", "Wrote", "After", "Result" },
                new int[] { 20, 14, 12, 14, 14, 14, 16 });
            jc.Add(journal);
            AddCard(jc);

            PCard rec = new PCard();
            rec.AddHeading("If something goes wrong");
            string[] fix = new string[]
            {
                "A change didn't stick: PawTune undoes it and says so. Nothing to do.",
                "PawTune was closed or the PC lost power in the middle of a write: the Device page shows a notice on the next start. Check the setting, or use Restore stock on the Profiles page.",
                "The mouse stopped answering: switch it off and on, unplug and replug the receiver, try another USB port on the PC itself (not a hub), or connect the cable. Then press Detect again.",
                "A device shows up as an update-mode device: finish or retry the update with LAMZU's official updater. PawTune won't touch it and never flashes firmware.",
                "Settings feel wrong after experimenting: Profiles, then Restore stock. It shows exactly what will change before it writes."
            };
            foreach (string l in fix) rec.Add(new PText(l, TextKind.Body));
            AddCard(rec);

            PCard win = new PCard();
            win.AddHeading("The window");
            HRow tr = new HRow();
            tr.Add(trayToggle, -1);
            tr.Add(new PText("Keep PawTune in the notification area when I close the window", TextKind.Body), 0);
            win.Add(tr);
            win.Add(new PText("PawTune never starts with Windows by itself and runs no timers in the background. While the window is hidden PawTune does nothing; when you open it, it looks for the mouse again. Exit from the tray icon's menu.", TextKind.Muted));
            trayMsg = win.Add(new PText("", TextKind.Warn));
            trayMsg.Visible = false;
            trayToggle.CheckedChanged += delegate
            {
                string msg = X.C.SetCloseToTray(trayToggle.Checked);
                trayMsg.Visible = msg != null;
                if (msg != null) trayMsg.SetText(msg);
                ArrangeAll();
            };
            AddCard(win);

            PCard env = new PCard();
            env.AddHeading("This PC");
            quietText = env.Add(new PText("", TextKind.Body));
            auroraText = env.Add(new PText("", TextKind.Body));
            PText sv, dv;
            HRow a = Ui.KeyValue("Data", "", out dv);
            HRow b = Ui.KeyValue("Stock snapshots", "", out sv);
            dv.SetText(X.Paths.DataDir);
            sv.SetText(X.Paths.StockDir);
            ((PText)a.Controls[0]).Width = Theme.S(130);
            ((PText)b.Controls[0]).Width = Theme.S(130);
            env.Add(a);
            env.Add(b);
            HRow bar = new HRow();
            openFolder = Ui.Button("Open data folder", ButtonKind.Soft, delegate { OpenFolder(); });
            bar.Add(openFolder, -1);
            env.Add(bar, Theme.S(4));
            folderMsg = env.Add(new PText("", TextKind.Warn));
            folderMsg.Visible = false;
            AddCard(env);
        }

        static HRow Check(PBadge badge, string text)
        {
            HRow r = new HRow();
            r.Add(badge, -1);
            r.Add(new PText(text, TextKind.Body), 0);
            return r;
        }

        // For the UI selftest: what the "self-test passed" row says right now.
        internal string SelfTestRowText { get { return gSnap.Text; } }

        static void Mark(PBadge b, bool ok, string yes, string no)
        {
            if (ok) b.Set(yes, Theme.MintFg, Theme.MintBg); else b.Set(no, Theme.GreyFg, Theme.GreyBg);
        }

        public override void RefreshView()
        {
            AppController c = X.C;
            bool conn = c.Current != null;
            Mark(gConn, conn, "Yes", "No");
            Mark(gFw, conn && c.Firmware != null, "Yes", "No");
            Mark(gAck, c.Acknowledged, "Yes", "Not yet");
            Mark(gStock, conn && c.StockSaved, "Yes", "No");
            Mark(gSnap, conn && c.SelfTestPassed, "Passed", "Not yet");

            if (!conn) { gateResult.Kind = TextKind.Muted; gateResult.SetText("Connect to a mouse to see what can be changed."); }
            else
            {
                WriteDecision d = c.DecisionFor(Setting.PollingRate);
                if (d.Allowed) { gateResult.Kind = TextKind.Good; gateResult.SetText("All settings are unlocked on this connection (they stay Experimental until verified)."); }
                else { gateResult.Kind = TextKind.Warn; gateResult.SetText("Locked: " + d.Reason); }
            }

            bool quiet = false;
            try { quiet = c.StayQuiet != null && c.StayQuiet(); } catch (Exception) { }
            quietText.Kind = quiet ? TextKind.Warn : TextKind.Body;
            quietText.SetText(quiet ? "A game or full-screen app is in front: PawTune is staying quiet and sends nothing to the mouse." : "No game or full-screen app in front: PawTune may talk to the mouse when you ask it to.");
            bool aurora = X.AuroraRunning();
            auroraText.Kind = aurora ? TextKind.Warn : TextKind.Body;
            auroraText.SetText(aurora ? "LAMZU Aurora is running. Close it before changing settings here so the two don't fight over the mouse." : "LAMZU Aurora is not running.");

            trayToggle.SetSilently(X.C.CloseToTray);
            RefreshJournal();
            ArrangeAll();
        }

        void RefreshJournal()
        {
            List<JournalEntry> all = X.C.Journal.ReadAll();
            string sig = all.Count + ":" + (all.Count > 0 ? all[all.Count - 1].Id + all[all.Count - 1].Kind : "");
            if (sig == journalSig) return;
            journalSig = sig;

            Dictionary<string, JournalEntry> intents = new Dictionary<string, JournalEntry>();
            Dictionary<string, JournalEntry> results = new Dictionary<string, JournalEntry>();
            List<string> order = new List<string>();
            foreach (JournalEntry e in all)
            {
                if (e.Kind == "intent") { if (!intents.ContainsKey(e.Id)) { intents[e.Id] = e; order.Add(e.Id); } }
                else if (e.Kind == "result") results[e.Id] = e;
            }
            journal.BeginUpdate();
            journal.Items.Clear();
            int unfinished = 0, shown = 0, probes = 0;
            for (int i = order.Count - 1; i >= 0 && shown < 200; i--, shown++)
            {
                JournalEntry a = intents[order[i]];
                JournalEntry r;
                bool done = results.TryGetValue(a.Id, out r);
                if (!done) unfinished++;
                bool probe = a.Note != null && a.Note.StartsWith("read-only probe");
                if (probe) probes++;
                ListViewItem it = new ListViewItem(a.Utc ?? "");
                it.SubItems.Add(a.Setting ?? "");
                it.SubItems.Add(a.Role ?? "");
                it.SubItems.Add(a.Before ?? "");
                it.SubItems.Add(a.Expected ?? "");
                it.SubItems.Add(done ? (r.After ?? "-") : "-");
                it.SubItems.Add(done ? (r.Result ?? "") : "UNFINISHED");
                if (!done) { it.BackColor = Theme.AmberBg; it.ForeColor = Theme.AmberFg; }
                else if (r.Result == "rollback-failed" || r.Result == "probe: changedsomething" || r.Result == "probe: notconfirmed") it.ForeColor = Theme.Danger;
                else if (r.Result != "applied" && !(probe && r.Result == "probe: answered")) it.ForeColor = Theme.AmberFg;
                journal.Items.Add(it);
            }
            journal.EndUpdate();
            journalNote.SetText(order.Count == 0
                ? "Nothing has been written to a mouse yet. Each write will appear here, newest first, with the bytes before, the bytes written and the bytes read back."
                : (order.Count - probes) + " write(s)" + (probes > 0 ? " and " + probes + " read-only probe(s)" : "") + " recorded" + (order.Count > 200 ? " (newest 200 shown)" : "") + ". Bytes are shown in hex."
                    + (unfinished > 0 ? " " + unfinished + " unfinished: PawTune stopped before it could check them." : ""));
        }

        void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(X.Paths.DataDir);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + X.Paths.DataDir + "\"") { UseShellExecute = true });
                folderMsg.Visible = false;
            }
            catch (Exception e)
            {
                folderMsg.SetText("Couldn't open the folder: " + e.Message + " Path: " + X.Paths.DataDir);
                folderMsg.Visible = true;
            }
            ArrangeAll();
        }
    }
}
