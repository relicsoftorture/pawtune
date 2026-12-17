using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // Saved setting sets, backup/import, and the way back to the stock snapshot.
    internal sealed class ProfilesPage : PageBase
    {
        readonly VStack list = new VStack();
        readonly PCard listCard = new PCard();
        readonly PText emptyText, problemsText, resultText, saveMsg, backupMsg;
        readonly TextBox nameBox;
        readonly PButton save, export, import, restore;
        readonly PText stockState, stockPath;
        readonly List<ProfileCard> cards = new List<ProfileCard>();
        string signature = "";

        public ProfilesPage(UiContext x)
            : base(x, "Profiles", "Save the mouse's current settings under a name, switch between sets, and keep a backup. Applying goes through the same read-back check as the Tune page.")
        {
            listCard.AddHeading("Saved profiles");
            emptyText = listCard.Add(new PText("No profiles yet. Connect, then use 'Save current settings as' below.", TextKind.Muted));
            problemsText = listCard.Add(new PText("", TextKind.Warn));
            list.BackColor = Theme.Card;
            list.Gap = Theme.S(12);
            listCard.Add(list);
            resultText = listCard.Add(new PText("", TextKind.Body));
            resultText.Visible = false;
            AddCard(listCard);

            PCard saveCard = new PCard();
            saveCard.AddHeading("Save current settings as");
            saveCard.Add(new PText("Copies what the mouse holds right now (polling, debounce, sleep, DPI, lift-off and the toggles) into a named profile on this PC. Letters, digits, spaces, '-' and '_'.", TextKind.Muted));
            HRow sr = new HRow();
            nameBox = Ui.Edit(Theme.S(220), 40);
            save = Ui.Button("Save profile", ButtonKind.Primary, delegate { SaveCurrent(); });
            sr.Add(nameBox, -1);
            sr.Add(save, -1);
            saveCard.Add(sr);
            saveMsg = saveCard.Add(new PText("", TextKind.Body));
            saveMsg.Visible = false;
            AddCard(saveCard);

            PCard backup = new PCard();
            backup.AddHeading("Backup");
            backup.Add(new PText("One file with your profiles, the stock snapshot and the latest reading, to keep or move to another PC. Importing adds profiles only: the stock snapshot in a file is not imported, because PawTune only trusts a snapshot it took itself from the mouse.", TextKind.Muted));
            HRow br = new HRow();
            export = Ui.Button("Export backup...", ButtonKind.Soft, delegate { Export(); });
            import = Ui.Button("Import profiles...", ButtonKind.Soft, delegate { Import(); });
            br.Add(export, -1);
            br.Add(import, -1);
            backup.Add(br);
            backupMsg = backup.Add(new PText("", TextKind.Body));
            backupMsg.Visible = false;
            AddCard(backup);

            PCard stock = new PCard();
            stock.AddHeading("Stock snapshot: the way back");
            stock.Add(new PText("'Stock' is what the mouse held the first time PawTune read it on this connection and firmware. It is not necessarily LAMZU's factory setting (if you had already changed something in Aurora, that change is part of 'stock').", TextKind.Muted));
            PText sv;
            HRow a = Ui.KeyValue("Snapshot", "", out sv);
            stockState = sv;
            stock.Add(a);
            PText pv;
            HRow b = Ui.KeyValue("File", "", out pv);
            stockPath = pv;
            stock.Add(b);
            ((PText)a.Controls[0]).Width = Theme.S(100);
            ((PText)b.Controls[0]).Width = Theme.S(100);
            HRow rr = new HRow();
            restore = Ui.Button("Restore stock...", ButtonKind.Danger, delegate { RestoreStock(); });
            rr.Add(restore, -1);
            rr.Add(new PText("Shows exactly what would change first, then writes it back with the same read-back check.", TextKind.Small), 0);
            stock.Add(rr, Theme.S(4));
            AddCard(stock);
        }

        public override void RefreshView()
        {
            List<string> problems;
            List<SettingProfile> profiles = ProfileStore.LoadAll(X.Paths.Profiles, out problems);
            DeviceRole role = X.C.Current == null ? DeviceRole.Unknown : X.C.Current.Role;
            List<string> sig = new List<string>();
            sig.Add(role.ToString());
            foreach (SettingProfile p in profiles) sig.Add(ProfileStore.ToJson(p));
            string s = string.Join("\n", sig.ToArray());
            if (s != signature) Rebuild(s, profiles, role);
            foreach (ProfileCard c in cards) c.RefreshCard();

            emptyText.Visible = profiles.Count == 0;
            problemsText.Visible = problems.Count > 0;
            if (problems.Count > 0) problemsText.SetText("Skipped " + problems.Count + " unreadable profile file(s): " + string.Join(" ", problems.ToArray()));

            bool connected = X.C.Current != null;
            save.Enabled = X.CanAct && connected && X.C.Latest != null;
            export.Enabled = X.CanAct;
            import.Enabled = X.CanAct;
            restore.Enabled = X.CanAct && connected && X.C.RestoreAvailable;
            stockState.SetText(!connected ? "Connect to a mouse to see its snapshot."
                : (X.C.StockSaved ? (X.C.Acknowledged ? "saved" : "saved. Accept the notice on the Tune page to enable Restore, which writes to the mouse.") : (X.C.StockMessage ?? "not saved")));
            stockPath.SetText(!connected || X.C.Firmware == null ? "-" : StockStore.PathFor(X.C.Paths.StockDir, X.C.Current.Role, X.C.Firmware));
            ArrangeAll();
        }

        void Rebuild(string sig, List<SettingProfile> profiles, DeviceRole role)
        {
            signature = sig;
            Control[] old = new Control[list.Controls.Count];
            list.Controls.CopyTo(old, 0);
            foreach (Control c in old) { list.Controls.Remove(c); c.Dispose(); }
            cards.Clear();
            foreach (SettingProfile p in profiles)
            {
                ProfileCard c = new ProfileCard(this, p);
                cards.Add(c);
                list.Add(c);
            }
        }

        void ShowResult(PText t, string text, TextKind kind) { t.Kind = kind; t.SetText(text); t.Visible = !string.IsNullOrEmpty(text); ArrangeAll(); }

        // ---------- save / delete / apply

        void SaveCurrent()
        {
            if (!X.CanAct || X.C.Latest == null) return;
            string name = nameBox.Text.Trim();
            if (!ProfileStore.IsValidName(name)) { ShowResult(saveMsg, "A profile name may use letters, digits, spaces, '-' and '_' (1 to 40 characters).", TextKind.Warn); return; }
            if (ProfileStore.Exists(X.Paths.Profiles, name) &&
                MessageBox.Show(this, "A profile named '" + name + "' already exists. Replace it?", "PawTune", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            SettingProfile p = ProfileStore.FromSnapshot(name, X.C.Latest);
            string msg;
            bool ok = ProfileStore.TrySave(X.Paths.Profiles, p, out msg);
            ShowResult(saveMsg, msg + (ok ? " (" + p.Values.Count + " settings)." : ""), ok ? TextKind.Good : TextKind.Warn);
            if (ok) nameBox.Text = "";
            X.Form.RefreshAll();
        }

        void Delete(SettingProfile p)
        {
            if (!X.CanAct) return;
            if (MessageBox.Show(this, "Delete the profile '" + p.Name + "'? The mouse itself is not changed.", "PawTune", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            bool ok = ProfileStore.TryDelete(X.Paths.Profiles, p.Name);
            ShowResult(resultText, ok ? "Deleted '" + p.Name + "'." : "Could not delete '" + p.Name + "'.", ok ? TextKind.Muted : TextKind.Warn);
            X.Form.RefreshAll();
        }

        void Apply(SettingProfile p)
        {
            if (!X.CanAct) return;
            List<ApplyResult> res = null;
            X.Do(delegate { res = X.C.ApplyProfile(p); }, delegate
            {
                TextKind kind;
                string text = Names.Summarize(res, out kind);
                ShowResult(resultText, "'" + p.Name + "': " + text, kind);
            });
        }

        // ---------- backup

        void Export()
        {
            if (!X.CanAct) return;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "Export PawTune backup";
                d.Filter = "PawTune backup (*.json)|*.json";
                d.FileName = "pawtune-backup-" + DateTime.Now.ToString("yyyyMMdd") + ".json";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    List<string> problems;
                    List<SettingProfile> profiles = ProfileStore.LoadAll(X.Paths.Profiles, out problems);
                    IncaSnapshot stock = null;
                    if (X.C.Current != null && X.C.Firmware != null)
                    {
                        string err;
                        if (!StockRestore.TryLoad(X.C.Paths.StockDir, X.C.Current.Role, X.C.Firmware, out stock, out err)) stock = null;
                    }
                    AtomicFile.WriteAll(d.FileName, BackupBundle.Build(X.C.Latest, stock, profiles));
                    ShowResult(backupMsg, "Backup written: " + d.FileName + " (" + profiles.Count + " profile(s)" + (stock != null ? ", stock snapshot" : ", no stock snapshot for this connection") + ").", TextKind.Good);
                }
                catch (Exception e) { ShowResult(backupMsg, "Backup not written: " + e.Message, TextKind.Warn); }
            }
        }

        void Import()
        {
            if (!X.CanAct) return;
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Import PawTune backup";
                d.Filter = "PawTune backup (*.json)|*.json|All files (*.*)|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                string text;
                try { text = File.ReadAllText(d.FileName); }
                catch (Exception e) { ShowResult(backupMsg, "Could not read the file: " + e.Message, TextKind.Warn); return; }
                List<SettingProfile> profiles; IncaSnapshot stock; List<string> problems;
                if (!BackupBundle.TryParse(text, out profiles, out stock, out problems))
                {
                    ShowResult(backupMsg, "Nothing imported: " + string.Join(" ", problems.ToArray()), TextKind.Warn);
                    return;
                }
                int added = 0, replaced = 0, kept = 0;
                foreach (SettingProfile p in profiles)
                {
                    bool exists = ProfileStore.Exists(X.Paths.Profiles, p.Name);
                    if (exists && MessageBox.Show(this, "A profile named '" + p.Name + "' already exists. Replace it with the one from the file?", "PawTune", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { kept++; continue; }
                    string msg;
                    if (ProfileStore.TrySave(X.Paths.Profiles, p, out msg)) { if (exists) replaced++; else added++; }
                    else problems.Add("'" + p.Name + "' not saved: " + msg);
                }
                string summary = "Imported " + added + " new, replaced " + replaced + ", kept " + kept + " existing."
                    + (stock != null ? " The stock snapshot in the file was not imported." : "")
                    + (problems.Count > 0 ? " Skipped: " + string.Join(" ", problems.ToArray()) : "");
                ShowResult(backupMsg, summary, problems.Count > 0 ? TextKind.Warn : TextKind.Good);
                X.Form.RefreshAll();
            }
        }

        // ---------- stock

        void RestoreStock()
        {
            if (!X.CanAct || X.C.Current == null) return;
            RestorePreview prev = null;
            X.Do(delegate { prev = X.C.PreviewRestore(); }, delegate
            {
                if (prev == null) return;
                if (prev.Error != null) { ShowResult(resultText, "Restore stock: " + prev.Error, TextKind.Warn); return; }
                if (prev.Plan.Count == 0)
                {
                    string n = prev.Skipped.Count > 0 ? " " + string.Join(" ", prev.Skipped.ToArray()) : "";
                    ShowResult(resultText, "The mouse already matches its stock snapshot." + n, TextKind.Muted);
                    return;
                }
                List<string> lines = new List<string>();
                foreach (SettingValue v in prev.Plan) lines.Add("  " + Names.Line(v));
                string body = "These settings will be written back to the stock snapshot:\n\n" + string.Join("\n", lines.ToArray())
                    + (prev.Skipped.Count > 0 ? "\n\nLeft alone: " + string.Join(" ", prev.Skipped.ToArray()) : "")
                    + "\n\nEach one is read back; if one fails the batch is undone. Continue?";
                if (MessageBox.Show(this, body, "Restore stock", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                { ShowResult(resultText, "Restore cancelled. Nothing was written.", TextKind.Muted); return; }
                List<ApplyResult> res = null;
                X.Do(delegate { res = X.C.RestoreStock(); }, delegate
                {
                    TextKind kind;
                    string text = Names.Summarize(res, out kind);
                    ShowResult(resultText, "Restore stock: " + text, kind);
                });
            });
        }

        // ---------- one saved profile

        sealed class ProfileCard : PCard
        {
            readonly ProfilesPage page;
            readonly SettingProfile profile;
            readonly PText problem;
            readonly PButton apply, delete;

            public ProfileCard(ProfilesPage page, SettingProfile p)
            {
                this.page = page;
                profile = p;
                BackColor = Theme.Bg;
                Add(new PText(p.Name, TextKind.Heading));
                if (!string.IsNullOrEmpty(p.Note)) Add(new PText(p.Note, TextKind.Muted));
                List<string> parts = new List<string>();
                foreach (SettingValue v in p.Values) parts.Add(Names.Line(v));
                Add(new PText(parts.Count == 0 ? "No values." : string.Join("  |  ", parts.ToArray()), TextKind.Small));
                problem = Add(new PText("", TextKind.Warn));
                HRow row = new HRow();
                apply = Ui.Button("Apply to the mouse", ButtonKind.Primary, delegate { page.Apply(profile); });
                delete = Ui.Button("Delete", ButtonKind.Soft, delegate { page.Delete(profile); });
                row.Add(apply, -1);
                row.Add(delete, -1);
                Add(row, Theme.S(4));
            }

            public void RefreshCard()
            {
                UiContext x = page.X;
                bool connected = x.C.Current != null;
                List<string> bad = connected ? ProfileStore.Validate(profile, x.C.Current.Role) : new List<string>();
                problem.Visible = bad.Count > 0 || !connected;
                problem.SetText(!connected ? "Connect to a mouse to apply this profile." : "Doesn't fit this connection: " + string.Join("; ", bad.ToArray()));
                apply.Enabled = x.CanAct && connected && bad.Count == 0 && profile.Values.Count > 0;
                delete.Enabled = x.CanAct;
            }
        }
    }
}
