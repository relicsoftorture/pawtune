// Write-then-move so a crash never leaves a half-written settings file. Throws on I/O errors; callers
// that must not throw wrap it.
using System;
using System.IO;
using System.Text;

namespace PawTune.Core
{
    public static class AtomicFile
    {
        public static void WriteAll(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                temp = null;
            }
            finally
            {
                if (temp != null) { try { File.Delete(temp); } catch (Exception) { } }
            }
        }
    }
}
