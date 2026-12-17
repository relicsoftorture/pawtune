using PawTune.Core;

static class GuardsTests
{
    public static void Run()
    {
        GameGuard_States_2_3_4_Quiet_1_5_6_7_NotQuiet();
        GameGuard_UnknownStates_NotQuiet();
        AuroraGuard_Names();
    }

    static void GameGuard_States_2_3_4_Quiet_1_5_6_7_NotQuiet()
    {
        // SHQueryUserNotificationState: 1 not present, 2 busy, 3 D3D full screen, 4 presentation mode,
        // 5 accepts notifications, 6 quiet time, 7 Windows app in front.
        foreach (int s in new int[] { 2, 3, 4 }) T.Ok(GameGuard.ShouldStayQuiet(s), "game guard: state " + s + " stays quiet");
        foreach (int s in new int[] { 1, 5, 6, 7 }) T.Ok(!GameGuard.ShouldStayQuiet(s), "game guard: state " + s + " does not");
    }

    static void GameGuard_UnknownStates_NotQuiet()
    {
        T.Ok(!GameGuard.ShouldStayQuiet(0), "game guard: 0 is not a documented state");
        T.Ok(!GameGuard.ShouldStayQuiet(-1), "game guard: -1 (a failed query) is not quiet");
        T.Ok(!GameGuard.ShouldStayQuiet(99), "game guard: an undocumented state is not quiet");
    }

    static void AuroraGuard_Names()
    {
        foreach (string n in new string[] { "LAMZU Aurora", "aurora", "lamzu-aurora", "LAMZU", "Aurora.exe" })
            T.Ok(AuroraGuard.IsAuroraName(n), "aurora guard: " + n);
        foreach (string n in new string[] { "chrome", "notepad", "", null, "explorer" })
            T.Ok(!AuroraGuard.IsAuroraName(n), "aurora guard: not " + (n ?? "null"));
    }
}
