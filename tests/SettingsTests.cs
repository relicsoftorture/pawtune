using System;
using System.IO;
using PawTune.Core;

// The few app preferences that persist: the write notice acknowledgement and close-to-tray.
static class SettingsTests
{
    public static void Run()
    {
        CloseToTray_DefaultsOff();
        CloseToTray_PersistsAcrossControllers();
        CloseToTray_AndAcknowledge_KeepEachOther();
        CloseToTray_CorruptFile_Defaults();
        CloseToTray_SaveFailure_StillAppliesAndSaysSo();
    }

    static AppController New(AppPaths p)
    {
        return new AppController(new SimulatedProvider(), p, delegate(int ms) { });
    }

    static void CloseToTray_DefaultsOff()
    {
        AppController c = New(new AppPaths(SimTest.TempDir(), SimTest.TempDir()));
        T.Ok(!c.CloseToTray, "tray: off by default");
    }

    static void CloseToTray_PersistsAcrossControllers()
    {
        AppPaths p = new AppPaths(SimTest.TempDir(), SimTest.TempDir());
        AppController c = New(p);
        string msg = c.SetCloseToTray(true);
        T.Ok(msg == null, "tray: saved without a message: " + msg);
        T.Ok(c.CloseToTray, "tray: on now");
        T.Ok(New(p).CloseToTray, "tray: survives a restart");
        c.SetCloseToTray(false);
        T.Ok(!New(p).CloseToTray, "tray: turning it off survives a restart too");
    }

    static void CloseToTray_AndAcknowledge_KeepEachOther()
    {
        AppPaths p = new AppPaths(SimTest.TempDir(), SimTest.TempDir());
        AppController a = New(p);
        a.SetCloseToTray(true);
        a.AcknowledgeWrites();
        AppController b = New(p);
        T.Ok(b.CloseToTray && b.Acknowledged, "tray: acknowledging after setting keeps both");
        AppPaths q = new AppPaths(SimTest.TempDir(), SimTest.TempDir());
        AppController c = New(q);
        c.AcknowledgeWrites();
        c.SetCloseToTray(true);
        AppController d = New(q);
        T.Ok(d.CloseToTray && d.Acknowledged, "tray: setting after acknowledging keeps both");
    }

    static void CloseToTray_CorruptFile_Defaults()
    {
        AppPaths p = new AppPaths(SimTest.TempDir(), SimTest.TempDir());
        Directory.CreateDirectory(p.DataDir);
        File.WriteAllText(p.Settings, "{ \"closeToTray\": \"yes please\", ");
        AppController c = New(p);
        T.Ok(!c.CloseToTray && !c.Acknowledged, "tray: a corrupt settings file reads as defaults");
        File.WriteAllText(p.Settings, "{\"acknowledged\": true, \"closeToTray\": 1}");
        AppController d = New(p);
        T.Ok(d.Acknowledged && !d.CloseToTray, "tray: a value of the wrong type is ignored, the rest is kept");
    }

    static void CloseToTray_SaveFailure_StillAppliesAndSaysSo()
    {
        string data = SimTest.TempDir();
        AppPaths p = new AppPaths(SimTest.TempDir(), data);
        Directory.CreateDirectory(p.Settings);   // a folder where the file should be: the save must fail
        AppController c = New(p);
        string msg = c.SetCloseToTray(true);
        T.Ok(msg != null && msg.Contains("Could not save"), "tray: says it could not save: " + msg);
        T.Ok(c.CloseToTray, "tray: still applies for this run");
    }
}
