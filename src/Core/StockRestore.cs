// Puts the mouse back to the stock snapshot PawTune saved the first time it read every setting of a
// connection. "Stock" means what the mouse held then (not necessarily factory defaults: if Aurora had changed
// things before PawTune's first read, those changes are part of "stock"). Restoring goes through the same
// ApplyPipeline as any change: each value is written, read back and journaled, one setting at a time.
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace PawTune.Core
{
    public static class StockRestore
    {
        static readonly Regex SafeFirmware = new Regex(@"^[0-9A-Za-z.]{1,20}\z");

        public static bool TryLoad(string dir, DeviceRole role, string firmware, out IncaSnapshot stock, out string error)
        {
            stock = null;
            if (string.IsNullOrEmpty(firmware) || !SafeFirmware.IsMatch(firmware)) { error = "The mouse firmware version is unknown, so no stock snapshot can be matched."; return false; }
            string path = StockStore.PathFor(dir, role, firmware);
            if (!File.Exists(path))
            {
                error = "No stock snapshot found for " + role + " firmware " + firmware + " (" + path + "). PawTune saves one the first time it reads every setting of a connection.";
                return false;
            }
            string text;
            try { text = File.ReadAllText(path); }
            catch (System.Exception e) { error = "The stock snapshot could not be read: " + e.Message; return false; }
            string why;
            if (!SnapshotIo.TryParse(text, out stock, out why)) { stock = null; error = "The stock snapshot is not valid (" + why + "): " + path; return false; }
            if (stock.Role != role)
            {
                string other = stock.Role.ToString();
                stock = null;
                error = "The stock snapshot is not valid (it is a snapshot of " + other + ", not " + role + "): " + path;
                return false;
            }
            error = null;
            return true;
        }

        // The writes that bring `current` back to `stock`, in table order. `skipped` explains anything left out.
        public static List<SettingValue> Plan(IncaSnapshot stock, IncaSnapshot current, out List<string> skipped)
        {
            skipped = new List<string>();
            List<SettingValue> plan = new List<SettingValue>();
            FieldReading sp = stock.Get(Setting.ActiveProfile), cp = current.Get(Setting.ActiveProfile);
            if (sp == null || sp.RawHex == null || sp.Error != null || cp == null || cp.RawHex == null || cp.Error != null)
            {
                skipped.Add("The active profile could not be compared, so nothing is restored.");
                return plan;
            }
            if (sp.RawHex != cp.RawHex)
            {
                skipped.Add("The mouse is on profile " + Compx.FromHex(cp.RawHex)[0] + " but the stock snapshot was read on profile " + Compx.FromHex(sp.RawHex)[0]
                    + ". Switch the mouse to profile " + Compx.FromHex(sp.RawHex)[0] + ", then try again.");
                return plan;
            }
            byte profile = Compx.FromHex(sp.RawHex)[0];
            foreach (WriteCommand w in IncaWrites.All)
            {
                FieldReading sf = stock.Get(w.Setting), cf = current.Get(w.Setting);
                if (sf == null || sf.RawHex == null || sf.Error != null) { skipped.Add(w.Setting + ": not read cleanly in the stock snapshot."); continue; }
                if (cf == null || cf.RawHex == null || cf.Error != null) { skipped.Add(w.Setting + ": cannot be read now."); continue; }
                byte[] a = SettingValue.NormalizeReply(w.Setting, Compx.FromHex(sf.RawHex));
                byte[] b = SettingValue.NormalizeReply(w.Setting, Compx.FromHex(cf.RawHex));
                if (Compx.Hex(a) == Compx.Hex(b)) continue;
                SettingValue v = SettingValue.FromRaw(w.Setting, a);
                if (v == null) { skipped.Add(w.Setting + ": the stock value is too short to restore."); continue; }
                string why;
                if (!IncaWrites.Validate(current.Role, w.Setting, v.ToArgs(profile), out why)) { skipped.Add(w.Setting + ": " + why); continue; }
                plan.Add(v);
            }
            return plan;
        }

        // Each setting on its own (read, write, read back, undo that one if it did not hold). A setting that will not
        // go back neither stops the others nor undoes them: a partly restored mouse is closer to stock than a mouse
        // that was put back to where it started, and every extra write is one more thing that can fail.
        public static List<ApplyResult> Run(ApplyPipeline pipe, List<SettingValue> plan)
        {
            List<ApplyResult> results = new List<ApplyResult>();
            foreach (SettingValue v in plan) results.Add(pipe.Apply(v, true));
            return results;
        }
    }
}
