namespace PawTune.Core
{
    // Decides from the Windows shell's notification state whether PawTune must send nothing to the mouse.
    // The state comes from SHQueryUserNotificationState, which says what is in front of the user without
    // looking at any other process.
    public static class GameGuard
    {
        public const int Busy = 2, D3DFullScreen = 3, PresentationMode = 4;

        public static bool ShouldStayQuiet(int qunsState)
        {
            return qunsState == Busy || qunsState == D3DFullScreen || qunsState == PresentationMode;
        }
    }

    // LAMZU's own app (Aurora) also talks to the mouse. PawTune only warns about it, never touches it.
    public static class AuroraGuard
    {
        public static bool IsAuroraName(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return false;
            string n = processName.ToLowerInvariant();
            return n.Contains("aurora") || n.Contains("lamzu");
        }
    }
}
