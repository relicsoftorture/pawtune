using System;
using System.IO;
using System.Text;

namespace PawTune.Core
{
    // The first complete read of each connection, kept as stock-<Role>-<mouse firmware>.json and never
    // overwritten. Written to a temp file first and then moved into place, so a crash never leaves a
    // truncated stock file behind; write errors are reported, not thrown.
    public static class StockStore
    {
        public static string PathFor(string dir, DeviceRole role, string firmware)
        {
            return Path.Combine(dir, "stock-" + role + "-" + (firmware ?? "unknown") + ".json");
        }

        public static bool TrySave(IncaSnapshot snap, string dir, out string message)
        {
            foreach (FieldReading f in snap.Fields)
            {
                ReadCommand c = IncaCommands.Get(f.Setting);
                if (c != null && c.Extended) continue;
                if (f.RawHex == null || f.Error != null)
                {
                    message = "Stock snapshot not saved: " + f.Setting + " was not read cleanly (" + (f.Error ?? "no reply") + ").";
                    return false;
                }
            }
            FieldReading fw = snap.Get(Setting.MouseFirmware);
            string version = fw == null ? null : IncaDecode.Firmware(Compx.FromHex(fw.RawHex), false).Version;
            string path = null, temp = null;
            try
            {
                path = PathFor(dir, snap.Role, version);
                if (File.Exists(path)) { message = "Stock snapshot already exists (kept, not overwritten): " + path; return false; }
                Directory.CreateDirectory(dir);
                temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(temp, snap.ToJson() + "\n", new UTF8Encoding(false));
                File.Move(temp, path); // fails if another run created it meanwhile
                temp = null;
                message = "Stock snapshot saved: " + path;
                return true;
            }
            catch (Exception e)
            {
                if (path != null && File.Exists(path) && temp != null)
                    message = "Stock snapshot already exists (kept, not overwritten): " + path;
                else
                    message = "Stock snapshot not saved: " + e.Message;
                return false;
            }
            finally
            {
                if (temp != null) { try { File.Delete(temp); } catch (Exception) { } }
            }
        }
    }
}
