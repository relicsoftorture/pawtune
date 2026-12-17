using System;
using System.IO;
using PawTune.Core;

static class StockStoreTests
{
    public static void Run()
    {
        TrySave_WritesOnceNeverOverwrites();
        TrySave_IncompleteOrNotedSnapshot_NotSaved();
        TrySave_UnwritableDirectory_ReportsNotThrows();
    }

    static string TempDir()
    {
        string d = Path.Combine(Path.GetTempPath(), "pawtune-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    static IncaSnapshot Read(string fixtureText)
    {
        ReplayChannel r = ReplayChannel.FromText(fixtureText);
        return IncaReader.ReadAll(new CompxClient(r, CommandPolicy.ReadOnly(false), delegate(int ms) { }), r.Role, false);
    }

    static void TrySave_WritesOnceNeverOverwrites()
    {
        string dir = TempDir();
        try
        {
            string text = IncaReaderTests.Fixture("inca-8k-receiver-fw18.txt");
            string msg;
            T.Ok(StockStore.TrySave(Read(text), dir, out msg), "stock: first save: " + msg);
            string path = Path.Combine(dir, "stock-Receiver8K-0.0.0.18.json");
            T.Ok(File.Exists(path), "stock: file named by role and firmware");
            string first = File.ReadAllText(path);
            T.Ok(!StockStore.TrySave(Read(text.Replace("02 01 89 = 01 00", "02 01 89 = 01 01")), dir, out msg), "stock: second save refused");
            T.Ok(msg.Contains("kept"), "stock: message says kept: " + msg);
            T.Eq(first, File.ReadAllText(path), "stock: content unchanged");
            T.Eq(1, Directory.GetFiles(dir).Length, "stock: no temp files left");
        }
        finally { Directory.Delete(dir, true); }
    }

    static void TrySave_IncompleteOrNotedSnapshot_NotSaved()
    {
        string dir = TempDir();
        try
        {
            string msg;
            T.Ok(!StockStore.TrySave(Read(IncaReaderTests.Fixture("inca-wired-fw18.txt")), dir, out msg), "stock: incomplete not saved");
            IncaSnapshot noted = Read(IncaReaderTests.Fixture("inca-8k-receiver-fw18.txt").Replace("02 00 85 = 01", "02 00 85 = 07"));
            T.Ok(!StockStore.TrySave(noted, dir, out msg), "stock: assumed profile not saved: " + msg);
            T.Eq(0, Directory.GetFiles(dir).Length, "stock: nothing written");
        }
        finally { Directory.Delete(dir, true); }
    }

    static void TrySave_UnwritableDirectory_ReportsNotThrows()
    {
        string dir = TempDir();
        try
        {
            string blocker = Path.Combine(dir, "file");
            File.WriteAllText(blocker, "x");
            string msg;
            bool saved = StockStore.TrySave(Read(IncaReaderTests.Fixture("inca-8k-receiver-fw18.txt")), Path.Combine(blocker, "sub"), out msg);
            T.Ok(!saved && msg != null && msg.Contains("not saved"), "stock: unwritable reported: " + msg);
        }
        finally { Directory.Delete(dir, true); }
    }
}
