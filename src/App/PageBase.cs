using System;
using System.Drawing;
using System.Windows.Forms;

namespace PawTune.App
{
    // A scrolling page: a title block followed by cards, re-arranged whenever the width or a text changes.
    internal abstract class PageBase : Panel
    {
        protected readonly UiContext X;
        protected readonly VStack Stack = new VStack();
        readonly PText titleText, subText;

        protected PageBase(UiContext x, string title, string subtitle)
        {
            X = x;
            AutoScroll = true;
            HorizontalScroll.Enabled = false;
            HorizontalScroll.Visible = false;
            BackColor = Theme.Bg;
            HandleCreated += delegate { PawTune.Win.DarkMode.UseDarkControlTheme(this); };
            Stack.Pad = new Padding(Theme.S(28), Theme.S(24), Theme.S(28), Theme.S(28));
            Stack.Gap = Theme.S(16);
            Controls.Add(Stack);
            titleText = Stack.Add(new PText(title, TextKind.Title));
            titleText.BackColor = Theme.Bg;
            subText = Stack.Add(new PText(subtitle, TextKind.Muted), -Theme.S(8));
            subText.BackColor = Theme.Bg;
        }

        protected T AddCard<T>(T card) where T : Control { return Stack.Add(card); }

        // Arranges at the full width; if the content is taller than the window, again without the scrollbar's
        // share, so the page never needs a horizontal scrollbar.
        public void ArrangeAll()
        {
            int sb = SystemInformation.VerticalScrollBarWidth;
            int full = ClientSize.Width + (VerticalScroll.Visible ? sb : 0);
            full = Math.Max(Theme.S(300), full);
            Stack.Arrange(full);
            if (Stack.Height > ClientSize.Height) Stack.Arrange(full - sb);
            AutoScrollMinSize = new Size(0, Stack.Height);
        }

        // Called after every state change; pages update their text and enable/disable their buttons here.
        public virtual void RefreshView() { }

        // Called when the page becomes visible.
        public virtual void OnShown() { RefreshView(); }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            ArrangeAll();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) ArrangeAll();
        }
    }

    // Placeholder for a page that is not built yet.
    internal sealed class StubPage : PageBase
    {
        public StubPage(UiContext x, string name) : base(x, name, "This page is not built yet.")
        {
            PCard c = AddCard(new PCard());
            c.AddHeading(name);
            c.Add(new PText("Coming soon.", TextKind.Body));
        }
    }
}
