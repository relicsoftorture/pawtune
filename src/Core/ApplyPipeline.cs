// The only way PawTune changes a setting: snapshot -> journal intent -> write -> read back -> compare ->
// (match: check nothing else moved) or (mismatch: write the old value back and verify that too).
// Never assumes a write worked and never assumes it didn't: the read-back decides.
using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    public enum ApplyStatus { Applied, NotApplied, RolledBack, RollbackFailed, Refused, Unreadable, BatchRolledBack }

    public sealed class ApplyResult
    {
        public ApplyStatus Status;
        public Setting Setting;
        public byte[] Before, Requested, After;
        public List<Setting> SideEffects = new List<Setting>();
        public string Message;
        public bool Ok { get { return Status == ApplyStatus.Applied; } }
    }

    public sealed class ApplyPipeline
    {
        readonly CompxClient client;
        readonly DeviceRole role;
        readonly Journal journal;

        public ApplyPipeline(CompxClient client, DeviceRole role, Journal journal)
        {
            if (client == null) throw new ArgumentNullException("client");
            if (journal == null) throw new ArgumentNullException("journal");
            this.client = client; this.role = role; this.journal = journal;
        }

        public ApplyResult Apply(SettingValue v) { return Apply(v, false); }

        public ApplyResult Apply(SettingValue v, bool allowDpiCountChange)
        {
            ApplyResult res = new ApplyResult();
            res.Setting = v.Setting;
            WriteCommand wc = IncaWrites.Get(v.Setting);
            if (wc == null) return Done(res, ApplyStatus.Refused, v.Setting + " has no write command.");

            // 1. Read everything first: the active profile, the current value (must be readable) and a baseline.
            IncaSnapshot pre = IncaReader.ReadAll(client, role, false);
            FieldReading prof = pre.Get(Setting.ActiveProfile);
            int profile = prof != null && prof.RawHex != null && prof.Error == null ? IncaDecode.ActiveProfile(Compx.FromHex(prof.RawHex)) : -1;
            if (profile < 1 || profile > CommandPolicy.MaxProfile)
                return Done(res, ApplyStatus.Unreadable, "Could not read the active profile" + (prof != null && prof.Error != null ? " (" + prof.Error + ")" : "") + ". Nothing was written.");
            FieldReading cur = pre.Get(v.Setting);
            if (cur == null || cur.RawHex == null || cur.Error != null)
                return Done(res, ApplyStatus.Unreadable, "Could not read the current " + v.Setting + " (" + (cur == null ? "no reply" : cur.Error ?? "no reply") + "). A value that can't be read back is never written.");
            byte[] before = Normalize(v.Setting, Compx.FromHex(cur.RawHex));
            res.Before = before;

            if (v.Setting == Setting.DpiStages && !allowDpiCountChange && before.Length >= 2 && v.Data.Length >= 1 && v.Data[0] != before[1])
                return Done(res, ApplyStatus.Refused, "Changing the DPI stage count is not supported yet (the mouse has " + before[1] + ", the request has " + v.Data[0] + "). Edit the stage values instead.");

            byte[] args = v.ToArgs((byte)profile);
            res.Requested = args;
            CompxRequest write = new CompxRequest(IncaCommands.TargetMouse, wc.Page, wc.Command, (byte)args.Length, args);
            string why;
            if (!client.WouldAllow(write, out why)) return Done(res, ApplyStatus.Refused, "Refused before sending: " + why + ".");

            // 2. Record the intent. No record, no write.
            string id;
            try { id = journal.BeginWrite(role, v.Setting, before, args); }
            catch (Exception e) { return Done(res, ApplyStatus.Refused, "Could not write the journal (" + e.Message + "). Nothing was sent: PawTune never changes the mouse without a record."); }

            // 3. Write. A transport/no-answer failure is not proof the write failed, so read back regardless.
            string writeProblem = null;
            try { client.Request(write); }
            catch (CompxException e)
            {
                if (e.Kind == CompxErrorKind.Rejected) { journal.EndWrite(id, "refused", null, e.Message); return Done(res, ApplyStatus.Refused, e.Message); }
                writeProblem = e.Message;
            }

            // 4. Read back and compare.
            byte[] after = ReadBack(v.Setting, (byte)profile);
            res.After = after;
            if (Matches(after, args))
            {
                IncaSnapshot post = IncaReader.ReadAll(client, role, false);
                foreach (string name in SnapshotDiff.Changed(pre, post, false))
                {
                    Setting s;
                    string key = name.Contains(":") ? name.Substring(0, name.IndexOf(':')) : name;
                    if (Enum.TryParse(key.Trim(), out s) && s != v.Setting && !res.SideEffects.Contains(s)) res.SideEffects.Add(s);
                }
                string msg = "Applied and read back: " + SettingValue.FromRaw(v.Setting, args).Describe() + ".";
                if (writeProblem != null) msg = "Applied (the write was not acknowledged, but the read-back matches): " + SettingValue.FromRaw(v.Setting, args).Describe() + ".";
                if (res.SideEffects.Count > 0) msg += " Also changed: " + Join(res.SideEffects) + " (a side effect of this setting).";
                journal.EndWrite(id, "applied", after, res.SideEffects.Count > 0 ? "side effects: " + Join(res.SideEffects) : writeProblem);
                return Done(res, ApplyStatus.Applied, msg);
            }

            string held = after == null ? "(could not be read)" : Describe(v.Setting, after);
            if (after != null && Matches(after, before))
            {
                string m = writeProblem == null
                    ? "The mouse acknowledged the write but kept the old value (" + Describe(v.Setting, before) + ")."
                    : "The write did not take effect (" + writeProblem + "). The mouse still holds " + Describe(v.Setting, before) + ".";
                journal.EndWrite(id, "not-applied", after, m);
                return Done(res, ApplyStatus.NotApplied, m);
            }

            // 5. The device holds something else (or we can't tell): put the old value back and verify.
            CompxRequest undo = new CompxRequest(IncaCommands.TargetMouse, wc.Page, wc.Command, (byte)before.Length, before);
            try { client.Request(undo); } catch (CompxException) { }
            byte[] restored = ReadBack(v.Setting, (byte)profile);
            res.After = restored;
            if (Matches(restored, before))
            {
                string m = "Asked for " + SettingValue.FromRaw(v.Setting, args).Describe() + " but the mouse held " + held + "; restored to " + Describe(v.Setting, before) + ".";
                journal.EndWrite(id, "rolled-back", restored, m);
                return Done(res, ApplyStatus.RolledBack, m);
            }
            string bad = "The mouse now holds " + (restored == null ? "a value PawTune can't read" : Describe(v.Setting, restored))
                + ", which is neither what was asked (" + SettingValue.FromRaw(v.Setting, args).Describe() + ") nor the original (" + Describe(v.Setting, before)
                + "). Open Safety and use Restore stock.";
            journal.EndWrite(id, "rollback-failed", restored, bad);
            return Done(res, ApplyStatus.RollbackFailed, bad);
        }

        // All or nothing: stops at the first value that isn't applied and puts the earlier ones back.
        public List<ApplyResult> ApplyBatch(IList<SettingValue> values)
        {
            List<ApplyResult> results = new List<ApplyResult>();
            foreach (SettingValue v in values)
            {
                ApplyResult r = Apply(v, true);
                results.Add(r);
                if (r.Ok) continue;
                for (int i = results.Count - 2; i >= 0; i--)
                {
                    ApplyResult done = results[i];
                    if (done.Status != ApplyStatus.Applied) continue;
                    SettingValue old = SettingValue.FromRaw(done.Setting, done.Before);
                    ApplyResult back = old == null ? null : Apply(old, true);
                    if (back != null && back.Ok)
                    {
                        done.Status = ApplyStatus.BatchRolledBack;
                        done.Message = "Applied, then undone because a later setting in the same batch failed.";
                    }
                    else
                    {
                        done.Status = ApplyStatus.RollbackFailed;
                        done.Message = "Applied, but undoing it after a later failure did not verify" + (back != null ? " (" + back.Message + ")" : "") + ". Open Safety and use Restore stock.";
                    }
                }
                break;
            }
            return results;
        }

        byte[] ReadBack(Setting s, byte profile)
        {
            try { return Normalize(s, client.Request(IncaCommands.Get(s).ToRequest(profile))); }
            catch (CompxException) { return null; }
        }

        // The DPI reply can be longer than the table it describes; keep exactly 2 + 4 * count bytes.
        static byte[] Normalize(Setting s, byte[] payload)
        {
            if (s != Setting.DpiStages || payload.Length < 2) return payload;
            int want = 2 + 4 * payload[1];
            if (payload.Length <= want) return payload;
            byte[] cut = new byte[want];
            Array.Copy(payload, 0, cut, 0, want);
            return cut;
        }

        static bool Matches(byte[] actual, byte[] expected)
        {
            if (actual == null || expected == null || actual.Length < expected.Length) return false;
            for (int i = 0; i < expected.Length; i++) if (actual[i] != expected[i]) return false;
            return true;
        }

        static string Describe(Setting s, byte[] payload) { return IncaReader.Format(s, payload); }

        static string Join(List<Setting> list)
        {
            List<string> names = new List<string>();
            foreach (Setting s in list) names.Add(s.ToString());
            return string.Join(", ", names.ToArray());
        }

        static ApplyResult Done(ApplyResult r, ApplyStatus status, string message)
        {
            r.Status = status;
            r.Message = message;
            return r;
        }
    }
}
