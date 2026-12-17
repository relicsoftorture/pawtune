using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PawTune.Core;

namespace PawTune.App
{
    // Layout contract: a flow item sets its own width, lays out its children for that width and returns its
    // height. Pages are re-arranged from the top (Flow.Relayout), so a changed text never leaves stale heights.
    internal interface IFlow { int Arrange(int width); }

    internal static class Flow
    {
        public static void Relayout(Control c)
        {
            Control top = null;
            for (Control p = c; p != null; p = p.Parent) if (p is IFlow) top = p;
            if (top != null && top.Parent != null) ((IFlow)top).Arrange(top.Width);
        }
    }

    internal enum TextKind { Body, Muted, Small, Bold, Heading, Title, Mono, Accent, Danger, Good, Warn }

    // Wrapped text that reports its own height for a given width.
    internal sealed class PText : Control, IFlow
    {
        TextKind kind;
        const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;

        public PText(string text, TextKind kind)
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            this.kind = kind;
            Text = text ?? "";
            BackColor = Theme.Card;
            Font = FontFor(kind);
            Height = Theme.S(20);
        }

        public Color? Override { get; set; }
        public TextKind Kind { get { return kind; } set { kind = value; Font = FontFor(value); Invalidate(); } }
        public Color Ink
        {
            get
            {
                if (Override.HasValue) return Override.Value;
                switch (kind)
                {
                    case TextKind.Muted: case TextKind.Small: return Theme.Muted;
                    case TextKind.Accent: return Theme.AccentDeep;
                    case TextKind.Danger: return Theme.Danger;
                    case TextKind.Good: return Theme.MintFg;
                    case TextKind.Warn: return Theme.AmberFg;
                    default: return Theme.Ink;
                }
            }
        }

        static Font FontFor(TextKind k)
        {
            switch (k)
            {
                case TextKind.Small: return Theme.Small;
                case TextKind.Bold: case TextKind.Accent: case TextKind.Danger: case TextKind.Good: case TextKind.Warn: return Theme.Bold;
                case TextKind.Heading: return Theme.Heading;
                case TextKind.Title: return Theme.Title;
                case TextKind.Mono: return Theme.Mono;
                default: return Theme.Body;
            }
        }

        public void SetText(string text)
        {
            text = text ?? "";
            if (Text == text) return;
            Text = text;
            Flow.Relayout(this);
            Invalidate();
        }

        public int Arrange(int width)
        {
            if (width < 1) width = 1;
            Size s = TextRenderer.MeasureText(string.IsNullOrEmpty(Text) ? " " : Text, Font, new Size(width, 100000), Flags);
            SetBounds(Left, Top, width, Math.Max(s.Height, Font.Height) + 1);
            return Height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            // one pixel in from the left: some glyphs ("0") otherwise lose their left edge under GDI+ on Mono
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(1, 0, Math.Max(1, Width - 1), Height), Ink, Flags);
        }
    }

    // Vertical stack: children are placed top to bottom at the inner width.
    internal class VStack : Panel, IFlow
    {
        readonly Dictionary<Control, int> before = new Dictionary<Control, int>();
        bool arranging;
        public int Gap = Theme.S(10);
        public Padding Pad = new Padding(0);

        public VStack()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        public T Add<T>(T c, int spaceBefore) where T : Control
        {
            before[c] = spaceBefore;
            Controls.Add(c);
            return c;
        }

        public T Add<T>(T c) where T : Control { return Add(c, 0); }

        public virtual int Arrange(int width)
        {
            if (arranging) return Height;
            arranging = true;
            try
            {
                int inner = Math.Max(1, width - Pad.Left - Pad.Right);
                int y = Pad.Top;
                bool any = false;
                foreach (Control c in Controls)
                {
                    if (!c.Visible) continue;
                    int extra;
                    before.TryGetValue(c, out extra);
                    if (any) y += Gap + extra; else y += extra;
                    IFlow f = c as IFlow;
                    c.Location = new Point(Pad.Left, y);
                    int h;
                    if (f != null) h = f.Arrange(inner);
                    else h = c.Height;
                    y += h;
                    any = true;
                }
                y += Pad.Bottom;
                SetBounds(Left, Top, width, y);
            }
            finally { arranging = false; }
            return Height;
        }

        // Children are laid out by Arrange, never by WinForms.
        protected override void OnLayout(LayoutEventArgs levent) { }
    }

    // Horizontal row: fixed-width children from the left, fill children sharing what is left, optional right-aligned group.
    internal sealed class HRow : Panel, IFlow
    {
        sealed class Slot { public Control C; public int W; public bool Right; }
        readonly List<Slot> slots = new List<Slot>();
        bool arranging;
        public int Gap = Theme.S(10);
        public int MinHeight = 0;
        public bool TopAlign;

        public HRow()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        // width > 0 fixed, 0 fills what is left, < 0 keeps the control's own width
        public T Add<T>(T c, int width) where T : Control
        {
            Slot s = new Slot(); s.C = c; s.W = width;
            slots.Add(s);
            Controls.Add(c);
            return c;
        }

        public void ClearSlots() { slots.Clear(); }

        public T AddRight<T>(T c, int width) where T : Control
        {
            Slot s = new Slot(); s.C = c; s.W = width; s.Right = true;
            slots.Add(s);
            Controls.Add(c);
            return c;
        }

        public int Arrange(int width)
        {
            if (arranging) return Height;
            arranging = true;
            try
            {
                int used = 0, visible = 0, fills = 0;
                foreach (Slot s in slots)
                {
                    if (!s.C.Visible) continue;
                    visible++;
                    if (s.W == 0) { fills++; continue; }
                    used += s.W > 0 ? s.W : s.C.Width;
                }
                int gaps = Math.Max(0, visible - 1) * Gap;
                int fillW = Math.Max(Theme.S(40), (width - used - gaps) / Math.Max(1, fills));
                int rowH = MinHeight;
                foreach (Slot s in slots)
                {
                    if (!s.C.Visible) continue;
                    int w = s.W == 0 ? fillW : (s.W > 0 ? s.W : s.C.Width);
                    IFlow f = s.C as IFlow;
                    int h;
                    if (f != null) { s.C.Width = w; h = f.Arrange(w); }
                    else { s.C.Width = w; h = s.C.Height; }
                    rowH = Math.Max(rowH, h);
                }
                int x = 0, xr = width;
                foreach (Slot s in slots)
                {
                    if (!s.C.Visible) continue;
                    int y = TopAlign ? 0 : (rowH - s.C.Height) / 2;
                    if (s.Right) { xr -= s.C.Width; s.C.Location = new Point(xr, y); xr -= Gap; }
                    else { s.C.Location = new Point(x, y); x += s.C.Width + Gap; }
                }
                SetBounds(Left, Top, width, rowH);
            }
            finally { arranging = false; }
            return Height;
        }

        protected override void OnLayout(LayoutEventArgs levent) { }
    }

    // A white rounded card with a faint shadow.
    internal class PCard : VStack
    {
        public PCard()
        {
            BackColor = Theme.Bg;
            Pad = new Padding(Theme.S(20), Theme.S(16), Theme.S(20), Theme.S(20));
            Gap = Theme.S(10);
        }

        public PText AddHeading(string text) { return Add(new PText(text, TextKind.Heading)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle body = new Rectangle(1, 1, Width - 3, Height - Theme.S(5));
            for (int i = 3; i >= 1; i--)
            {
                Rectangle sh = new Rectangle(body.X, body.Y + i, body.Width, body.Height);
                using (GraphicsPath p = Theme.Round(sh, Theme.S(14)))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(10 + (4 - i) * 3, 90, 60, 140)))
                    g.FillPath(b, p);
            }
            using (GraphicsPath p = Theme.Round(body, Theme.S(14)))
            {
                using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (Pen pen = new Pen(Theme.Line)) g.DrawPath(pen, p);
            }
        }
    }

    internal enum ButtonKind { Primary, Soft, Danger, Ghost }

    internal sealed class PButton : Control
    {
        ButtonKind kind;
        bool hover, down;

        public PButton(string text, ButtonKind kind)
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.UserPaint, true);
            this.kind = kind;
            Font = Theme.Bold;
            Cursor = Cursors.Hand;
            BackColor = Theme.Card;
            Text = text;
            Fit();
        }

        public int MinWidth = Theme.S(72);

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Fit(); Invalidate(); }

        void Fit()
        {
            Size s = TextRenderer.MeasureText(Text ?? "", Font ?? Theme.Bold);
            Size = new Size(Math.Max(MinWidth, s.Width + Theme.S(32)), Theme.S(34));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Focus(); Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { OnClick(EventArgs.Empty); e.Handled = true; }
            base.OnKeyDown(e);
        }
        protected override void OnClick(EventArgs e) { if (Enabled) base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill, ink, border = Color.Empty;
            switch (kind)
            {
                case ButtonKind.Primary: fill = down ? Theme.AccentDeep : (hover ? Theme.AccentHover : Theme.Accent); ink = Color.White; break;
                case ButtonKind.Danger: fill = hover ? Color.FromArgb(250, 214, 224) : Theme.DangerSoft; ink = Theme.Danger; break;
                case ButtonKind.Ghost: fill = hover ? Theme.AccentSoft : Theme.Card; ink = Theme.AccentDeep; border = Theme.Line; break;
                default: fill = down ? Color.FromArgb(236, 212, 244) : (hover ? Color.FromArgb(240, 220, 247) : Theme.AccentSoft); ink = Theme.AccentDeep; break;
            }
            if (!Enabled) { fill = Theme.GreyBg; ink = Color.FromArgb(150, 146, 168); border = Color.Empty; }
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = Theme.Round(r, Theme.S(10)))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                if (border != Color.Empty) using (Pen pen = new Pen(border)) g.DrawPath(pen, p);
                if (Focused && Enabled) using (Pen pen = new Pen(Theme.Accent)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // A small pill: Verified / Stored only / Experimental / Unsupported, or any custom text and colours.
    internal sealed class PBadge : Control
    {
        Color fg = Theme.GreyFg, bg = Theme.GreyBg;

        public PBadge()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Font = Theme.Small;
            BackColor = Theme.Card;
            TabStop = false;
            Fit();
        }

        public static string NameOf(Badge b)
        {
            switch (b)
            {
                case Badge.Verified: return "Verified";
                case Badge.StoredOnly: return "Stored only";
                case Badge.Experimental: return "Experimental";
                default: return "Unsupported";
            }
        }

        public void SetBadge(Badge b)
        {
            switch (b)
            {
                case Badge.Verified: Set(NameOf(b), Theme.MintFg, Theme.MintBg); break;
                case Badge.StoredOnly: Set(NameOf(b), Theme.SkyFg, Theme.SkyBg); break;
                case Badge.Experimental: Set(NameOf(b), Theme.AmberFg, Theme.AmberBg); break;
                default: Set(NameOf(b), Theme.GreyFg, Theme.GreyBg); break;
            }
        }

        public void Set(string text, Color fg, Color bg)
        {
            this.fg = fg; this.bg = bg;
            Text = text;
            Fit();
            Invalidate();
        }

        void Fit()
        {
            Size s = TextRenderer.MeasureText(Text ?? "", Font);
            Size = new Size(s.Width + Theme.S(20), Theme.S(22));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2))
            using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, p);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class PToggle : Control
    {
        bool on;
        public event EventHandler CheckedChanged;

        public PToggle()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.Selectable, true);
            Size = new Size(Theme.S(44), Theme.S(24));
            Cursor = Cursors.Hand;
            BackColor = Theme.Card;
        }

        public bool Checked
        {
            get { return on; }
            set { if (on == value) return; on = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }

        // Set the visual state without raising CheckedChanged (used when showing the mouse's current value).
        public void SetSilently(bool value) { on = value; Invalidate(); }

        protected override void OnClick(EventArgs e) { if (Enabled) Checked = !on; base.OnClick(e); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color track = !Enabled ? Theme.GreyBg : (on ? Theme.Accent : Color.FromArgb(214, 208, 228));
            using (GraphicsPath p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2))
            using (SolidBrush b = new SolidBrush(track)) g.FillPath(b, p);
            int d = Height - Theme.S(6);
            int x = on ? Width - d - Theme.S(3) : Theme.S(3);
            using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, x, Theme.S(3), d, d);
            if (Focused && Enabled) using (Pen pen = new Pen(Theme.AccentDeep)) g.DrawEllipse(pen, x, Theme.S(3), d, d);
        }
    }

    // Left navigation rail.
    internal sealed class PNav : Control
    {
        readonly List<string> items = new List<string>();
        int selected, hover = -1;
        public event Action<int> ItemSelected;

        public PNav()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            BackColor = Theme.Rail;
            Font = Theme.Body;
            Cursor = Cursors.Hand;
        }

        public int ItemHeight { get { return Theme.S(42); } }
        public void SetItems(IEnumerable<string> names) { items.Clear(); items.AddRange(names); Height = items.Count * ItemHeight; Invalidate(); }
        public int SelectedIndex
        {
            get { return selected; }
            set { if (value < 0 || value >= items.Count) return; selected = value; Invalidate(); }
        }

        int IndexAt(int y) { int i = y / ItemHeight; return i >= 0 && i < items.Count ? i : -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int i = IndexAt(e.Y); if (i != hover) { hover = i; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = IndexAt(e.Y);
            if (i >= 0) { SelectedIndex = i; if (ItemSelected != null) ItemSelected(i); }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < items.Count; i++)
            {
                Rectangle r = new Rectangle(Theme.S(2), i * ItemHeight + Theme.S(3), Width - Theme.S(4), ItemHeight - Theme.S(6));
                bool sel = i == selected;
                if (sel || i == hover)
                    using (GraphicsPath p = Theme.Round(r, Theme.S(12)))
                    using (SolidBrush b = new SolidBrush(sel ? Theme.AccentSoft : Color.FromArgb(246, 241, 250))) g.FillPath(b, p);
                int gs = Theme.S(18);
                RectangleF glyph = new RectangleF(r.X + Theme.S(12), r.Y + (r.Height - gs) / 2f, gs, gs);
                if (sel) Paw.Draw(g, glyph, Theme.Accent);
                else using (SolidBrush b = new SolidBrush(Color.FromArgb(205, 196, 222))) g.FillEllipse(b, glyph.X + gs * 0.3f, glyph.Y + gs * 0.3f, gs * 0.4f, gs * 0.4f);
                Rectangle tr = new Rectangle(r.X + Theme.S(40), r.Y, r.Width - Theme.S(44), r.Height);
                TextRenderer.DrawText(g, items[i], sel ? Theme.Bold : Theme.Body, tr, sel ? Theme.AccentDeep : Theme.Ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    // Busy indicator: a ring that turns only while something runs.
    internal sealed class Spinner : Control
    {
        readonly Timer timer = new Timer();
        int angle;
        bool active;

        public Spinner()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
            Size = new Size(Theme.S(18), Theme.S(18));
            BackColor = Theme.Card;
            timer.Interval = 80;
            timer.Tick += delegate { angle = (angle + 40) % 360; Invalidate(); };
        }

        public bool Active
        {
            get { return active; }
            set { if (active == value) return; active = value; if (value) timer.Start(); else timer.Stop(); Invalidate(); }
        }

        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(2, 2, Width - 5, Height - 5);
            using (Pen back = new Pen(Theme.Line, Theme.S(2))) g.DrawEllipse(back, r);
            if (active) using (Pen arc = new Pen(Theme.Accent, Theme.S(2))) g.DrawArc(arc, r, angle, 100);
        }
    }

    // Small construction helpers so pages stay short.
    internal static class Ui
    {
        public static PText Text(string text, TextKind kind) { return new PText(text, kind); }

        public static PButton Button(string text, ButtonKind kind, EventHandler onClick)
        {
            PButton b = new PButton(text, kind);
            if (onClick != null) b.Click += onClick;
            return b;
        }

        // "Label    value" row; returns the row, the value text is out.
        public static HRow KeyValue(string key, string value, out PText valueText)
        {
            HRow row = new HRow();
            PText k = new PText(key, TextKind.Muted);
            valueText = new PText(value, TextKind.Body);
            row.Add(k, Theme.S(150));
            row.Add(valueText, 0);
            row.TopAlign = true;
            return row;
        }

        public static ComboBox Combo(int width, params string[] items)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.Font = Theme.Body;
            c.ForeColor = Theme.Ink;
            c.BackColor = Color.White;
            c.Width = width;
            c.Items.AddRange(items);
            if (items.Length > 0) c.SelectedIndex = 0;
            return c;
        }

        public static NumericUpDown Number(int min, int max, int value, int width)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min; n.Maximum = max; n.Value = Math.Max(min, Math.Min(max, value));
            n.Font = Theme.Body;
            n.ForeColor = Theme.Ink;
            n.BackColor = Color.White;
            n.Width = Math.Max(width, Theme.S(72));      // room for two digits beside the spin buttons at any scaling
            n.BorderStyle = BorderStyle.FixedSingle;
            return n;
        }

        public static TextBox Edit(int width, int maxLength)
        {
            TextBox t = new TextBox();
            t.Font = Theme.Body;
            t.ForeColor = Theme.Ink;
            t.BackColor = Color.White;
            t.Width = width;
            t.MaxLength = maxLength;
            t.BorderStyle = BorderStyle.FixedSingle;
            return t;
        }

        public static Panel Spacer(int height) { Panel p = new Panel(); p.Height = height; p.BackColor = Theme.Card; return p; }

        public static Color ColorOf(TextKind k)
        {
            switch (k) { case TextKind.Danger: return Theme.Danger; case TextKind.Good: return Theme.MintFg; case TextKind.Warn: return Theme.AmberFg; default: return Theme.Ink; }
        }
    }
}
