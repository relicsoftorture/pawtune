using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    internal sealed class MainForm : Form
    {
        public static readonly string[] PageNames = new string[] { "Latency", "Device", "Tune", "Benchmark", "Profiles", "Diagnostics", "Safety", "Lab" };
        // Everything from this index on renders in PNav's dimmer "More" group.
        const int MoreGroupStart = 5;

        readonly UiContext x;
        readonly PNav nav = new PNav();
        readonly Panel host = new Panel();
        readonly PageBase[] pages = new PageBase[PageNames.Length];
        readonly PText connText = new PText("Not connected", TextKind.Body);
        readonly PText guardText = new PText("", TextKind.Warn);
        readonly PText busyText = new PText("", TextKind.Muted);
        readonly Spinner spinner = new Spinner();
        readonly HRow strip = new HRow();
        readonly QuietBanner quietBar = new QuietBanner();
        NotifyIcon tray;
        bool exiting;
        bool closeDeferred;
        int current = -1;

        public MainForm(UiContext x)
        {
            this.x = x;
            x.Form = this;
            Text = "PawTune";
            Icon = Paw.MakeIcon(32);
            BackColor = Theme.Bg;
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(Theme.S(980), Theme.S(640));
            ClientSize = new Size(Theme.S(1160), Theme.S(760));
            StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.Body;
            DoubleBuffered = true;

            Panel rail = new Panel();
            rail.Dock = DockStyle.Left;
            rail.Width = Theme.S(220);
            rail.BackColor = Theme.Rail;
            rail.Paint += PaintRail;

            nav.SetItems(PageNames);
            nav.SetGroupBreak(MoreGroupStart, "More");
            nav.Location = new Point(Theme.S(10), Theme.S(92));
            nav.Width = rail.Width - Theme.S(20);
            nav.ItemSelected += delegate(int i) { ShowPage(i); };
            rail.Controls.Add(nav);

            PBadge exp = new PBadge();
            exp.BackColor = Theme.Rail;
            exp.Set("Experimental build", Theme.AmberFg, Theme.AmberBg);
            exp.Location = new Point(Theme.S(16), 0);
            PText expNote = new PText("Settings stay Experimental until your own INCA verifies them.", TextKind.Small);
            expNote.BackColor = Theme.Rail;
            expNote.Width = rail.Width - Theme.S(32);
            expNote.Arrange(expNote.Width);
            expNote.Location = new Point(Theme.S(16), 0);
            rail.Controls.Add(exp);
            rail.Controls.Add(expNote);
            rail.Resize += delegate
            {
                expNote.Location = new Point(Theme.S(16), rail.Height - expNote.Height - Theme.S(16));
                exp.Location = new Point(Theme.S(16), expNote.Top - exp.Height - Theme.S(8));
            };

            strip.BackColor = Theme.Card;
            strip.Gap = Theme.S(14);
            connText.BackColor = Theme.Card; guardText.BackColor = Theme.Card; busyText.BackColor = Theme.Card;
            strip.Add(connText, 0);
            strip.Add(guardText, -1);
            strip.Add(spinner, -1);
            strip.Add(busyText, -1);
            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = Theme.S(40);
            bottom.BackColor = Theme.Card;
            bottom.Padding = new Padding(Theme.S(24), 0, Theme.S(24), 0);
            bottom.Paint += delegate(object s, PaintEventArgs e) { using (Pen p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, bottom.Width, 0); };
            bottom.Controls.Add(strip);
            bottom.Resize += delegate { LayoutStrip(bottom); };

            host.Dock = DockStyle.Fill;
            host.BackColor = Theme.Bg;

            Controls.Add(host);
            Controls.Add(bottom);
            Controls.Add(rail);
            Controls.Add(quietBar);
            Controls.SetChildIndex(quietBar, 1);   // docked after the rail and the status strip, before the page area
            // dock order: fill first in the list is laid out last
            host.BringToFront();

            x.WindowActive = delegate { return Form.ActiveForm == this; };
            x.Runner.StateChanged += delegate
            {
                RefreshStrip();
                if (closeDeferred && !x.Working && !IsDisposed)
                {
                    closeDeferred = false;
                    BeginInvoke((MethodInvoker)delegate { if (!IsDisposed) Close(); });
                }
            };
            x.C.Changed += delegate { x.Runner.Post(RefreshAll); };
            Activated += delegate { OnActivated2(); };
        }

        public int StatusBarHeight { get { return strip.Parent == null ? 0 : strip.Parent.Height; } }
        // The user asked to close while a job was running; the window closes by itself when the job is done.
        public bool CloseDeferred { get { return closeDeferred; } }
        public bool QuietBannerVisible { get { return quietBar.Visible; } }

        public PageBase CurrentPage { get { return current >= 0 ? pages[current] : null; } }
        public PageBase PageAt(int i) { return EnsurePage(i); }

        void LayoutStrip(Panel bottom)
        {
            int w = Math.Max(Theme.S(200), bottom.ClientSize.Width - bottom.Padding.Horizontal);
            FitStripText(guardText, w * 2 / 5);
            FitStripText(busyText, w / 3);
            strip.Arrange(w);
            int want = Math.Max(Theme.S(40), strip.Height + Theme.S(16));   // a long message grows the bar instead of spilling out of it
            if (bottom.Height != want) bottom.Height = want;
            strip.Location = new Point(bottom.Padding.Left, (bottom.ClientSize.Height - strip.Height) / 2);
        }

        // The right-hand texts of the status strip take the width of their words (up to max); an empty one is hidden.
        // A PText starts 0 wide, so without this a non-empty text wrapped one letter per line.
        static void FitStripText(PText t, int max)
        {
            t.Visible = !string.IsNullOrEmpty(t.Text);
            if (!t.Visible) return;
            Size s = TextRenderer.MeasureText(t.Text, t.Font, new Size(100000, 1000),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            t.Width = Math.Max(Theme.S(20), Math.Min(max, s.Width + Theme.S(6)));
        }

        void PaintRail(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Panel rail = (Panel)sender;
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, rail.Width - 1, 0, rail.Width - 1, rail.Height);
            Rectangle logo = new Rectangle(Theme.S(18), Theme.S(22), Theme.S(44), Theme.S(44));
            using (System.Drawing.Drawing2D.GraphicsPath path = Theme.Round(logo, Theme.S(14)))
            using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillPath(b, path);
            Paw.Draw(g, new RectangleF(logo.X + logo.Width * 0.18f, logo.Y + logo.Height * 0.18f, logo.Width * 0.64f, logo.Height * 0.64f), Color.White);
            TextRenderer.DrawText(g, "PawTune", Theme.Heading, new Point(Theme.S(72), Theme.S(24)), Theme.Ink, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "for LAMZU INCA", Theme.Small, new Point(Theme.S(73), Theme.S(46)), Theme.Muted, TextFormatFlags.NoPadding);
        }

        PageBase EnsurePage(int i)
        {
            if (pages[i] != null) return pages[i];
            PageBase p = Pages.Create(PageNames[i], x);
            p.Dock = DockStyle.Fill;
            p.Visible = false;
            host.Controls.Add(p);
            pages[i] = p;
            return p;
        }

        public void ShowPage(int i)
        {
            if (i < 0 || i >= PageNames.Length) return;
            PageBase next = EnsurePage(i);
            if (current >= 0 && pages[current] != null) pages[current].Visible = false;
            current = i;
            nav.SelectedIndex = i;
            next.Visible = true;
            next.ArrangeAll();
            next.OnShown();
            RefreshStrip();
        }

        public void ShowPage(string name)
        {
            for (int i = 0; i < PageNames.Length; i++)
                if (string.Equals(PageNames[i], name, StringComparison.OrdinalIgnoreCase)) { ShowPage(i); return; }
            ShowPage(0);
        }

        public void RefreshAll()
        {
            if (IsDisposed) return;
            RefreshStrip();
            PageBase p = CurrentPage;
            if (p != null) { p.RefreshView(); p.ArrangeAll(); }
        }

        void RefreshStrip()
        {
            AppController c = x.C;
            if (c.Current != null)
            {
                string fw = c.Firmware == null ? "firmware unknown" : "firmware " + c.Firmware;
                connText.SetText("Connected: " + c.Current.Title + "  |  " + fw);
            }
            else connText.SetText(c.Devices.Count == 0 ? "No INCA found. Plug in the receiver or the cable." : "Not connected");
            List<string> guards = new List<string>();
            if (x.Demo) guards.Add("Demo: simulated INCA");
            bool quiet = c.StayQuiet != null && SafeQuiet(c);
            if (quiet) guards.Add("Quiet mode");
            quietBar.Visible = quiet;
            if (quiet) quietBar.Say("A game or full-screen app is in front, so PawTune is staying quiet: nothing is sent to the mouse and changes and tests are paused until it is gone.");
            if (x.AuroraRunning()) guards.Add("LAMZU Aurora is running");
            guardText.SetText(string.Join("  |  ", guards.ToArray()));
            bool busy = x.Runner.Running || c.Busy;
            spinner.Active = busy;
            busyText.SetText(closeDeferred && busy ? "Finishing, then closing..." : (busy ? "Working..." : (!string.IsNullOrEmpty(x.LastError) ? x.LastError : "")));
            Control bottom = strip.Parent;
            if (bottom != null) LayoutStrip((Panel)bottom);
        }

        static bool SafeQuiet(AppController c)
        {
            try { return c.StayQuiet(); } catch (Exception) { return false; }
        }

        void OnActivated2()
        {
            // Window came to the front: retry connecting if nothing is connected (for example after a game closed).
            if (!x.Demo && x.CanAct && Visible && (x.TakePendingDeviceChange() || x.C.Current == null)) x.Do(delegate { x.DetectAndConnect(); });
            else RefreshStrip();
        }

        // ---- tray: only when the user turned on "keep in the tray"; the icon exists only while the window is hidden

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // A job in flight (an A/B test has changed the mouse and must put it back) is never abandoned by closing:
            // ask it to stop and close when it is done. A second attempt may force it, after an explicit warning.
            if (e.CloseReason != CloseReason.WindowsShutDown && x.Working)
            {
                bool force = closeDeferred && !x.Demo && MessageBox.Show(this,
                    "PawTune is still finishing a test and putting your mouse's settings back. Closing now can leave the mouse on the test settings.\r\n\r\nClose anyway?",
                    "PawTune", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
                if (!force)
                {
                    e.Cancel = true;
                    closeDeferred = true;
                    x.StopWork();
                    RefreshStrip();
                    return;
                }
            }
            if (!exiting && e.CloseReason == CloseReason.UserClosing && x.C.CloseToTray && !x.Demo)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            DisposeTray();
            base.OnFormClosing(e);
        }

        void HideToTray()
        {
            if (tray == null)
            {
                tray = new NotifyIcon();
                tray.Icon = Icon;
                tray.Text = "PawTune";
                ContextMenuStrip menu = new ContextMenuStrip();
                menu.Items.Add("Open PawTune", null, delegate { RestoreFromTray(); });
                menu.Items.Add("Exit", null, delegate { ExitApp(); });
                tray.ContextMenuStrip = menu;
                tray.DoubleClick += delegate { RestoreFromTray(); };
            }
            tray.Visible = true;
            Hide();
        }

        void RestoreFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            if (tray != null) tray.Visible = false;
        }

        void ExitApp()
        {
            exiting = true;
            DisposeTray();
            Close();
        }

        void DisposeTray()
        {
            if (tray == null) return;
            tray.Visible = false;
            tray.Dispose();
            tray = null;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (current < 0) ShowPage(0);
            x.Do(delegate { x.DetectAndConnect(); });
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PawTune.Win.DarkMode.UseDarkTitleBar(this);
        }
    }

    // A thin strip above the pages, shown only while PawTune is staying quiet.
    internal sealed class QuietBanner : Panel
    {
        readonly PText text = new PText("", TextKind.Warn);

        public QuietBanner()
        {
            Dock = DockStyle.Top;
            BackColor = Theme.AmberBg;
            Visible = false;
            text.BackColor = Theme.AmberBg;
            Controls.Add(text);
            Height = Theme.S(40);
        }

        public void Say(string message)
        {
            text.SetText(message);
            Fit();
        }

        void Fit()
        {
            int pad = Theme.S(24);
            text.Location = new Point(pad, Theme.S(10));
            int w = Math.Max(Theme.S(120), Width - 2 * pad);
            text.Arrange(w);
            text.Width = w;
            Height = text.Height + 2 * Theme.S(10);
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            Fit();
        }
    }
}
