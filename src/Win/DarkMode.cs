using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PawTune.Win
{
    // Dark title bar (Windows 10 1809+) and dark scroll bars / combo and spin buttons (DarkMode_Explorer,
    // Windows 10 1809+) for the app's otherwise-native chrome. Every call is wrapped so a missing DLL (Mono,
    // Wine) or an unsupported Windows version just leaves the control in its normal light style: nothing here
    // can throw out to a caller.
    public static class DarkMode
    {
        const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19; // builds 18985-18999 used this value before it was renumbered

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        // Switches a top-level window's title bar to the dark variant. Call once the window's handle exists
        // (e.g. from Form.OnHandleCreated); harmless to call again after a handle is recreated.
        public static void UseDarkTitleBar(IWin32Window window)
        {
            try
            {
                IntPtr h = window.Handle;
                int on = 1;
                if (DwmSetWindowAttribute(h, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(h, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref on, sizeof(int));
            }
            catch { }
        }

        // Switches a control's own scroll bars / spin buttons / drop-down chrome to the dark Explorer visual
        // style. Hook Control.HandleCreated to call this (the handle does not exist yet in a constructor).
        public static void UseDarkControlTheme(Control c)
        {
            try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); }
            catch { }
        }
    }
}
