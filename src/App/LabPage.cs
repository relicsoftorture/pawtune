using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // One honest card per technology other makers advertise: what it is, how well that is known, why PawTune
    // doesn't ship it, and what PawTune does about the same goal. The cards change nothing. The one card with
    // buttons sends read-only requests for the six sister-mouse commands, one at a time, each confirmed.
    internal sealed class LabPage : PageBase
    {
        // Asks before a probe goes out. The self-test swaps this for a counter; on screen it is a message box.
        public Func<string, string, bool> Confirm;

        readonly Dictionary<Setting, PButton> readButtons = new Dictionary<Setting, PButton>();
        readonly Dictionary<Setting, PText> results = new Dictionary<Setting, PText>();
        PText gateText;

        sealed class Item
        {
            public string Title, Status, Evidence, What, Why, Instead;
            public Item(string title, string status, string evidence, string what, string why, string instead)
            { Title = title; Status = status; Evidence = evidence; What = what; Why = why; Instead = instead; }
        }

        static readonly Item[] Items = new Item[]
        {
            new Item("XBAB SensorLock", "Unsupported", "REPORTED",
                "A firmware technique on the PAW3950: it times the sensor's frame capture to land just before a USB poll, which is different from Motion Sync (that only reshapes how data is reported). The makers quote about 37 microseconds from frame to poll on their wired mouse and about 80 on their wireless one.",
                "The method is unpublished and the figures are the vendors' own, unchecked by anyone else. It lives in the mouse's firmware (and for wireless, the receiver's), and PawTune doesn't flash firmware. Nothing from another maker's firmware can simply be moved onto the INCA.",
                "Measures what you can see from the PC: the Polling A/B test and the health check show how evenly reports arrive, and the Motion Sync on/off comparison shows what that existing setting changes. It claims no frame-timing gain."),
            new Item("Finalmouse", "Research", "CONFIRMED",
                "Finalmouse's useful contribution is XLAT, an open-source hardware tester that times the electrical click signal against the USB packet, plus a public latency database. Its mice use ordinary PixArt and Nordic parts; no Finalmouse frame-lock technology was found.",
                "XLAT needs a circuit board and a wire soldered to the mouse's switch. That is hardware PawTune doesn't ask you to buy or modify, and nothing in software can see the switch close.",
                "A software-only click test measures the shortest press the mouse reports and flags doubled clicks. It gives no click-latency number. If you ever want one, XLAT is the cheap route."),
            new Item("WLMouse \"PureSync\"", "Unsupported", "CONFIRMED",
                "Not a WLMouse technology: a small third-party project with binary-only firmware for a different mouse (another vendor ID). Its README warns against flashing other models. It claims to shorten the sensor's post-landing smoothing and to switch off slow-speed DPI downshift.",
                "It is for a different mouse, ships no source and no measurements, and PawTune never flashes firmware. Running it on an INCA could damage the mouse.",
                "The Flick tail test shows whether reports keep trailing after a hard stop, and the Speed consistency test shows whether the sensor reports fewer counts for a slow swipe than a fast one, no ruler needed. Both are measurements, not fixes."),
            new Item("ATK HUB features", "Partly implemented", "CONFIRMED",
                "ATK's software offers Motion Sync, ripple control, angle snapping, polling rate, debounce, lift-off, sleep timers and sensor modes. Community work has decoded these on ATK mice, with one contributor validating them by hand.",
                "That validation is on ATK hardware. The INCA has its own command table; the sensor modes and some ATK extras aren't known to exist on it, and PawTune never tries commands it doesn't know.",
                "The Tune page covers the equivalents the INCA does expose: polling, debounce, sleep, DPI stages, lift-off, angle snapping, Motion Sync, ripple, Hyper and Competitive. All stay Experimental until read back on your INCA."),
            new Item("Receiver pacing", "Unsupported", "INFERRED",
                "Part of the extra delay at 8K may come from how the receiver schedules reports to the PC. The receiver's chip is unknown and its firmware updater is separate.",
                "Highest risk of all the ideas here: a bad receiver flash can leave the wireless link unusable, and there is no way to inspect what is inside. PawTune only reads from the receiver; it never writes to it or flashes it.",
                "Diagnostics checks the environment around the receiver (port, power, USB path) and the health check shows how evenly its reports reach Windows."),
            new Item("PAW3950 smoothing and DPI-downshift patches", "Unsupported", "REPORTED",
                "Reportedly the stock PAW3950 smooths 2 frames above 5000 DPI and 16 frames for about 450 ms after the mouse is set down, and drops to a lower DPI during very slow movement. XBAB says both can be switched off, and Endgame Gear shipped toggles for them. TechPowerUp saw no smoothing on the INCA, which conflicts, so whether the INCA does this is not established.",
                "The register values are not public, and no command that reaches the sensor's registers was found on the INCA (INFERRED). Changing them would need a firmware patch.",
                "Detects instead of changes: the Flick tail and Speed consistency tests, and the Latency page flags any DPI stage above 5000. Staying at or below 5000 DPI avoids the above-5000 smoothing reported for the stock sensor."),
            new Item("Stationary and smoothing filters", "Unsupported", "INFERRED",
                "A filter that removes idle jitter, or smooths motion, either in the mouse or on the PC.",
                "On the PC it would need a kernel filter driver, which carries anti-cheat risk and conflicts with PawTune's no-driver rule. In the mouse it needs firmware. A smoothing filter also adds delay, which is the opposite of the goal. PawTune does not filter or alter your input in any way.",
                "The Stationary noise test measures how much a still mouse reports, so you can see whether there is anything for a filter to remove before anyone builds one.")
        };

        public LabPage(UiContext x)
            : base(x, "Lab", "Technologies other makers advertise and why each isn't in PawTune yet; every card changes nothing, and the sister-mouse card only reads, one request at a time, when you confirm.")
        {
            Confirm = delegate(string body, string title) { return MessageBox.Show(this, body, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes; };

            PCard how = new PCard();
            how.AddHeading("How to read this page");
            HRow r1 = new HRow();
            PBadge un = new PBadge(); un.Set("Unsupported", Theme.GreyFg, Theme.GreyBg);
            r1.Add(un, -1);
            r1.Add(new PText("Not built, and the card says why.", TextKind.Body), 0);
            how.Add(r1);
            HRow r2 = new HRow();
            PBadge re = new PBadge(); re.Set("Research", Theme.SkyFg, Theme.SkyBg);
            r2.Add(re, -1);
            r2.Add(new PText("Studied; may become possible, or may live outside software.", TextKind.Body), 0);
            how.Add(r2);
            HRow r3 = new HRow();
            PBadge pa = new PBadge(); pa.Set("Partly implemented", Theme.AmberFg, Theme.AmberBg);
            r3.Add(pa, -1);
            r3.Add(new PText("Some of it exists in PawTune, labelled Experimental.", TextKind.Body), 0);
            how.Add(r3);
            how.Add(new PText("The second badge says how well the claim is known: CONFIRMED (read in a primary source, or inspected), REPORTED (a vendor or a secondary source says so), INFERRED (reasoning, not checked). Ideas are not transplanted from other makers' mice onto the INCA, and firmware changes wait for their own safety gates.", TextKind.Muted));
            AddCard(how);

            AddCard(ProbeCard());
            foreach (Item it in Items) AddCard(Card(it));
        }

        // ---------- sister-mouse commands

        PCard ProbeCard()
        {
            PCard c = new PCard();
            HRow head = new HRow();
            head.Add(new PText("Sister-mouse commands (read-only)", TextKind.Heading), 0);
            PBadge ev = new PBadge(); ev.Set("INFERRED", Theme.GreyFg, Theme.GreyBg);
            PBadge st = new PBadge(); st.Set("Experimental", Theme.AmberFg, Theme.AmberBg);
            head.AddRight(ev, -1);
            head.AddRight(st, -1);
            c.Add(head);
            c.Add(new PText("LAMZU's sister mice (other mice on the same CompX firmware) have four settings the INCA's known command list lacks: sensor angle tune, lightning trigger, per-button debounce and wheel guard. Nobody has checked whether the INCA has them. Each button sends one read-only request and shows the mouse's answer: status A1 means the command exists, A2 means this firmware does not support it. A reply is only shown, never interpreted: what the bytes mean on the INCA is not known, and the one-line descriptions below are guesses from the sister firmware's names.", TextKind.Body));
            c.Add(new PText("The risk, plainly: on a different CompX mouse a \"read\" of this kind once changed a setting. So PawTune reads every setting it knows before and after each request, and if anything moved it says what, locks further probes until you restart PawTune, and points you to Restore stock. It cannot see changes to settings it does not read. It sends nothing that writes, and it never sends the matching write commands.", TextKind.Muted));
            gateText = c.Add(new PText("", TextKind.Warn));
            foreach (Setting s in ExtendedProbe.Commands)
            {
                Setting captured = s;
                HRow row = new HRow();
                row.TopAlign = true;
                PButton b = Ui.Button("Read", ButtonKind.Soft, delegate { Probe(captured); });
                readButtons[s] = b;
                row.Add(b, -1);
                row.Add(new PText(ExtendedProbe.Name(s) + ": " + ExtendedProbe.Guess(s), TextKind.Body), 0);
                c.Add(row, Theme.S(4));
                PText res = new PText("", TextKind.Muted);
                res.Visible = false;
                results[s] = res;
                c.Add(res);
            }
            return c;
        }

        // Why the Read buttons are off right now, or null when they are on.
        string WhyOff()
        {
            AppController k = X.C;
            if (k.Current == null) return "Connect to a mouse on the Device page first.";
            if (!k.Acknowledged) return "Accept the safety notice on the Tune page first.";
            if (!k.StockSaved) return "No stock snapshot is saved for this mouse yet, so there would be nothing to restore to.";
            if (k.ProbeLocked) return "Probing is locked for this run of PawTune: " + k.ProbeLockReason;
            return null;
        }

        public override void RefreshView()
        {
            string why = WhyOff();
            if (gateText != null)
            {
                gateText.Visible = why != null;
                gateText.SetText(why ?? "");
            }
            bool on = why == null && X.CanAct;
            foreach (KeyValuePair<Setting, PButton> kv in readButtons) kv.Value.Enabled = on;
            ArrangeAll();
        }

        // What the card shows for this command right now (null if nothing has been read yet). For the self-test.
        public string ResultText(Setting s)
        {
            PText t;
            return results.TryGetValue(s, out t) && t.Visible ? t.Text : null;
        }

        // Confirm, then send one read. Declining sends nothing.
        public void Probe(Setting s)
        {
            if (!X.CanAct) return;
            string name = ExtendedProbe.Name(s);
            string body = "Send one read-only request to the mouse?\n\n  " + name
                + "\n\nPawTune reads every setting it knows, sends this request, then reads them all again to check that nothing changed. "
                + "It sends nothing that writes. A request like this once changed a setting on a different CompX mouse; if that happens here, PawTune shows what changed, locks further probes and points you to Restore stock.";
            if (!Confirm(body, "Sister-mouse command")) { Show(s, "Cancelled. Nothing was sent.", TextKind.Muted); return; }
            ProbeResult res = null;
            X.Do(delegate { res = X.C.ProbeExtended(s); }, delegate
            {
                if (res == null) return;
                TextKind kind = TextKind.Muted;
                switch (res.Outcome)
                {
                    case ProbeOutcome.Answered: kind = TextKind.Good; break;
                    case ProbeOutcome.ChangedSomething:
                    case ProbeOutcome.NotConfirmed: kind = TextKind.Danger; break;
                    case ProbeOutcome.Refused:
                    case ProbeOutcome.NoAnswer: kind = TextKind.Warn; break;
                }
                Show(s, res.Message, kind);
            });
        }

        void Show(Setting s, string text, TextKind kind)
        {
            PText t = results[s];
            t.Kind = kind;
            t.SetText(text);
            t.Visible = !string.IsNullOrEmpty(text);
            ArrangeAll();
        }

        static PCard Card(Item it)
        {
            PCard c = new PCard();
            HRow head = new HRow();
            head.Add(new PText(it.Title, TextKind.Heading), 0);
            PBadge ev = new PBadge();
            switch (it.Evidence)
            {
                case "CONFIRMED": ev.Set(it.Evidence, Theme.MintFg, Theme.MintBg); break;
                case "REPORTED": ev.Set(it.Evidence, Theme.SkyFg, Theme.SkyBg); break;
                default: ev.Set(it.Evidence, Theme.GreyFg, Theme.GreyBg); break;
            }
            PBadge st = new PBadge();
            switch (it.Status)
            {
                case "Research": st.Set(it.Status, Theme.SkyFg, Theme.SkyBg); break;
                case "Partly implemented": st.Set(it.Status, Theme.AmberFg, Theme.AmberBg); break;
                default: st.Set(it.Status, Theme.GreyFg, Theme.GreyBg); break;
            }
            head.AddRight(ev, -1);
            head.AddRight(st, -1);
            c.Add(head);
            c.Add(new PText(it.What, TextKind.Body));
            c.Add(new PText("Why it isn't here: " + it.Why, TextKind.Muted));
            c.Add(new PText("What PawTune does instead: " + it.Instead, TextKind.Body));
            return c;
        }
    }
}
