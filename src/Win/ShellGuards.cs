using System;
using System.Diagnostics;
using PawTune.Core;

namespace PawTune.Win
{
    public static class ShellGuards
    {
        // True while the shell reports a game, a full-screen app or presentation mode in front. If the
        // query itself fails nothing is known, so this answers false (the app still only sends what the user asked for).
        public static bool GameInFront()
        {
            int state;
            int hr;
            try { hr = Native.SHQueryUserNotificationState(out state); }
            catch (Exception) { return false; }
            return hr == 0 && GameGuard.ShouldStayQuiet(state);
        }

        // Advisory: LAMZU's own app also talks to the mouse. Only process names are read.
        public static bool AuroraRunning()
        {
            try
            {
                foreach (Process p in Process.GetProcesses())
                {
                    try { if (AuroraGuard.IsAuroraName(p.ProcessName)) return true; }
                    catch (Exception) { }
                    finally { p.Dispose(); }
                }
            }
            catch (Exception) { }
            return false;
        }

        public static void EnableDpiAwareness()
        {
            try { Native.SetProcessDPIAware(); }
            catch (Exception) { }
        }
    }
}
