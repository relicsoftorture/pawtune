using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // One card per connection Windows reports: the wired mouse, each receiver, and anything PawTune must not touch.
    internal sealed class DevicePage : PageBase
    {
        readonly VStack list = new VStack();
        readonly PCard noticeCard = new PCard();
        readonly PText noticeText;
        readonly PText auroraText;
        readonly PCard emptyCard = new PCard();
        readonly PButton detect, readAgain;
        readonly List<EntryCard> cards = new List<EntryCard>();
        string signature = "";

        public DevicePage(UiContext x)
            : base(x, "Device", "Your INCA, wired and wireless, shown separately. Reading is always safe; nothing is changed from this page.")
        {
            noticeCard.AddHeading("Needs your attention");
            noticeText = noticeCard.Add(new PText("", TextKind.Warn));
            auroraText = noticeCard.Add(new PText("LAMZU Aurora is running. Both apps can talk to the mouse; close Aurora before changing settings here so they don't fight over it.", TextKind.Warn));
            AddCard(noticeCard);

            emptyCard.AddHeading("No INCA found");
            emptyCard.Add(new PText("Plug in the receiver or the cable and wait a moment; this list refreshes by itself. If nothing appears: close LAMZU Aurora, try another USB port (a port on the PC itself, not a hub), and check that the receiver is the original LAMZU one.", TextKind.Body));
            AddCard(emptyCard);

            list.BackColor = Theme.Bg;
            list.Gap = Theme.S(16);
            AddCard(list);

            PCard bar = new PCard();
            HRow row = new HRow();
            detect = Ui.Button("Detect again", ButtonKind.Soft, delegate { if (X.CanAct) X.Do(delegate { X.DetectAndConnect(); }); });
            readAgain = Ui.Button("Read the mouse again", ButtonKind.Soft, delegate { if (X.CanAct) X.Do(delegate { X.C.Refresh(); X.ReadOthers(); }); });
            row.Add(detect, -1);
            row.Add(readAgain, -1);
            row.Add(new PText("PawTune connects to the wireless receiver first. Settings are only ever sent to the connection marked Connected.", TextKind.Small), 0);
            bar.Add(row);
            AddCard(bar);
        }

        public override void RefreshView()
        {
            string n = X.C.UnfinishedNotice;
            bool aurora = X.AuroraRunning();
            noticeText.Visible = n != null;
            if (n != null) noticeText.SetText(n);
            auroraText.Visible = aurora;
            noticeCard.Visible = n != null || aurora;
            emptyCard.Visible = X.C.Devices.Count == 0;

            string sig = Signature();
            if (sig != signature) Rebuild(sig);
            foreach (EntryCard c in cards) c.RefreshCard();
            detect.Enabled = X.CanAct;
            readAgain.Enabled = X.CanAct && X.C.Devices.Count > 0;
            ArrangeAll();
        }

        string Signature()
        {
            List<string> parts = new List<string>();
            foreach (DeviceEntry e in X.C.Devices)
                parts.Add(e.Role + ":" + e.Usable + ":" + (X.C.Current != null && X.C.Current.Role == e.Role));
            return string.Join("|", parts.ToArray());
        }

        void Rebuild(string sig)
        {
            signature = sig;
            Control[] old = new Control[list.Controls.Count];
            list.Controls.CopyTo(old, 0);
            foreach (Control c in old) { list.Controls.Remove(c); c.Dispose(); }
            cards.Clear();
            HRow row = null;
            // wireless first: it is the priority
            List<DeviceEntry> ordered = new List<DeviceEntry>();
            foreach (DeviceEntry e in X.C.Devices) if (IncaIds.IsReceiver(e.Role)) ordered.Add(e);
            foreach (DeviceEntry e in X.C.Devices) if (!IncaIds.IsReceiver(e.Role)) ordered.Add(e);
            for (int i = 0; i < ordered.Count; i++)
            {
                if (i % 2 == 0)
                {
                    row = new HRow();
                    row.BackColor = Theme.Bg;
                    row.Gap = Theme.S(16);
                    row.TopAlign = true;
                    list.Add(row);
                }
                EntryCard card = new EntryCard(X, ordered[i]);
                cards.Add(card);
                row.Add(card, 0);
            }
        }

        sealed class EntryCard : PCard
        {
            readonly UiContext x;
            readonly DeviceEntry entry;
            readonly PBadge state = new PBadge();
            readonly PText problem;
            readonly Dictionary<string, PText> values = new Dictionary<string, PText>();
            readonly List<HRow> valueRows = new List<HRow>();
            readonly PButton connect;
            readonly PButton read;

            public EntryCard(UiContext x, DeviceEntry entry)
            {
                this.x = x;
                this.entry = entry;
                HRow head = new HRow();
                head.Add(new PText(entry.Title, TextKind.Heading), 0);
                head.AddRight(state, -1);
                Add(head);
                problem = Add(new PText("", TextKind.Warn));
                foreach (string key in new string[] { "Mouse firmware", "Receiver firmware", "Battery", "Polling rate", "Active profile", "DPI stages", "Stock snapshot" })
                {
                    if (key == "Receiver firmware" && !IncaIds.IsReceiver(entry.Role)) continue;
                    PText v;
                    HRow r = Ui.KeyValue(key, "", out v);
                    values[key] = v;
                    valueRows.Add(r);
                    Add(r);
                }
                HRow buttons = new HRow();
                connect = Ui.Button("Connect", ButtonKind.Primary, delegate { if (x.CanAct) x.Do(delegate { x.C.Connect(entry); x.ReadOthers(); }); });
                read = Ui.Button("Read again", ButtonKind.Soft, delegate { if (x.CanAct) x.Do(delegate { if (IsCurrent) x.C.Refresh(); x.ReadOthers(); }); });
                buttons.Add(connect, -1);
                buttons.Add(read, -1);
                Add(buttons, Theme.S(4));
                foreach (HRow r in valueRows) ((PText)r.Controls[0]).Width = Theme.S(130);
            }

            bool IsCurrent { get { return x.C.Current != null && x.C.Current.Role == entry.Role; } }

            public void RefreshCard()
            {
                bool usable = entry.Usable;
                bool current = IsCurrent;
                IncaSnapshot snap = current ? x.C.Latest : x.InfoFor(entry.Role);
                if (!usable) state.Set("Not touched", Theme.AmberFg, Theme.AmberBg);
                else if (current) state.Set("Connected", Theme.MintFg, Theme.MintBg);
                else state.Set("Read-only view", Theme.GreyFg, Theme.GreyBg);

                string pr = entry.Problem;
                if (IncaIds.IsBootloader(entry.Role)) pr = (pr ?? "") + " Recovery: finish or retry the update with LAMZU's official updater. PawTune never flashes firmware.";
                problem.Visible = !string.IsNullOrEmpty(pr);
                if (problem.Visible) problem.SetText(pr.Trim());

                foreach (HRow r in valueRows) r.Visible = usable;
                if (usable)
                {
                    bool answered = Snap.Payload(snap, Setting.MouseFirmware) != null;
                    string silent = snap == null ? "not read yet" : "no answer: the mouse may be asleep or out of range";
                    Set("Mouse firmware", answered ? Snap.Text(snap, Setting.MouseFirmware, silent) : silent);
                    if (IncaIds.IsReceiver(entry.Role)) Set("Receiver firmware", Snap.TextOrWhy(snap, Setting.ReceiverFirmware));
                    Set("Battery", answered ? Snap.Text(snap, Setting.Battery, "unknown") : "unknown while the mouse is silent");
                    Set("Polling rate", answered ? Snap.Text(snap, Setting.PollingRate, "unknown") : "unknown while the mouse is silent");
                    Set("Active profile", answered ? Snap.Text(snap, Setting.ActiveProfile, "unknown") : "unknown while the mouse is silent");
                    Set("DPI stages", answered ? Snap.Text(snap, Setting.DpiStages, "unknown") : "unknown while the mouse is silent");
                    Set("Stock snapshot", current ? (x.C.StockSaved ? "saved (the way back)" : (x.C.StockMessage ?? "not saved")) : "saved when you connect");
                }
                connect.Visible = usable && !current;
                connect.Enabled = x.CanAct;
                read.Visible = usable;
                read.Enabled = x.CanAct;
            }

            void Set(string key, string value)
            {
                PText t;
                if (values.TryGetValue(key, out t)) t.SetText(value);
            }
        }
    }
}
