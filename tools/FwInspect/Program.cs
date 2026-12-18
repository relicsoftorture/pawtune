// FwInspect: an offline look at a firmware file you downloaded. It reads the one file you name, prints a text
// report (hash, size, format, entropy, Cortex-M vector tables, short strings, a reading of what that means for
// patching) and exits. It has no device access, no network, and writes nothing: redirect the output yourself if
// you want it in a file. It is built from FwInspector.cs and IncaIds.cs only, so it cannot reach the write code.
using System;
using System.Collections.Generic;
using System.IO;
using PawTune.Core;

static class FwInspectProgram
{
    const long MaxBytes = 256L * 1024 * 1024;

    static int Main(string[] args)
    {
        bool blocks = false, help = false, compare = false;
        List<string> paths = new List<string>();
        foreach (string a in args)
        {
            if (a == "--blocks") blocks = true;
            else if (a == "--compare") compare = true;
            else if (a == "--help" || a == "-h" || a == "/?") help = true;
            else paths.Add(a);
        }
        if (compare && paths.Count != 2) { Console.Error.WriteLine("--compare needs exactly two files."); return 2; }
        if (!compare && paths.Count > 1) { Console.Error.WriteLine("Only one file at a time (use --compare for two)."); return 2; }
        if (help || paths.Count == 0)
        {
            Console.WriteLine("FwInspect <file> [--blocks]");
            Console.WriteLine("  Reads one firmware file (never runs it, never changes it) and prints a text report.");
            Console.WriteLine("  --blocks   also list the entropy of every 4 KiB block");
            Console.WriteLine("FwInspect --compare <fileA> <fileB>");
            Console.WriteLine("  Compares two firmware files structurally: same bytes, size, format, vector-table count, entropy.");
            Console.WriteLine("  It never diffs bytes against each other and never names an offset to change.");
            Console.WriteLine("  To keep the report: FwInspect.exe file.bin > report.txt   (in PowerShell: | Out-File -Encoding utf8 report.txt)");
            Console.WriteLine("  The report holds the file name (not the folder), the SHA-256 and a few short strings; send that, not the file.");
            return help ? 0 : 2;
        }
        List<FwReport> reports = new List<FwReport>();
        foreach (string path in paths)
        {
            byte[] data;
            try
            {
                FileInfo fi = new FileInfo(path);
                if (!fi.Exists) { Console.Error.WriteLine("No such file: " + Path.GetFileName(path)); return 2; }
                if (fi.Length > MaxBytes) { Console.Error.WriteLine("That file is larger than 256 MiB: not a mouse firmware image."); return 2; }
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    data = new byte[fs.Length];
                    int got = 0;
                    while (got < data.Length)
                    {
                        int n = fs.Read(data, got, data.Length - got);
                        if (n <= 0) break;
                        got += n;
                    }
                    if (got != data.Length) { Console.Error.WriteLine("Could not read the whole file."); return 2; }
                }
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("Could not read the file: " + e.Message);
                return 2;
            }
            reports.Add(FwInspector.Analyze(Path.GetFileName(path), data));
        }
        if (compare) Console.Write(FwInspector.Compare(reports[0], reports[1]).ToText());
        else Console.Write(reports[0].ToText(blocks));
        return 0;
    }
}
