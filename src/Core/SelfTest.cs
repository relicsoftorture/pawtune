// Proves one write path on the user's own mouse: change to a nearby safe value, read it back, put the original
// back, read that back, and check nothing else moved. Only then is the setting recorded as verified.
using System.Collections.Generic;

namespace PawTune.Core
{
    public sealed class SelfTestResult
    {
        public bool Passed;
        public string Message;
        public List<ApplyResult> Steps = new List<ApplyResult>();
    }

    public static class SelfTest
    {
        // A different, valid, minimal-change value for `s`; null when there is none.
        public static SettingValue PickTestValue(Setting s, DeviceRole role, byte[] currentPayload)
        {
            if (currentPayload == null || currentPayload.Length < 2 || IncaWrites.Get(s) == null) return null;
            try
            {
                if (IncaWrites.IsFlag(s)) return SettingValue.Flag(s, currentPayload[1] == 0);
                switch (s)
                {
                    case Setting.Debounce:
                        return SettingValue.DebounceMs(currentPayload[1] < 15 ? currentPayload[1] + 1 : 14);
                    case Setting.SleepTimeout:
                        {
                            if (currentPayload.Length < 3) return null;
                            int secs = (currentPayload[1] << 8) | currentPayload[2];
                            return SettingValue.SleepSeconds(secs + 10 <= 1800 ? secs + 10 : secs - 10);
                        }
                    case Setting.PollingRate:
                        {
                            int? hz = IncaDecode.PollingHz(currentPayload[1]);
                            int[] table = RateTable.HzFor(role);
                            int idx = hz.HasValue ? System.Array.IndexOf(table, hz.Value) : -1;
                            if (idx < 0 || table.Length < 2) return null;
                            if (currentPayload[1] != RateCode(role, hz.Value)) return null;
                            return SettingValue.PollingHz(role, idx > 0 ? table[idx - 1] : table[idx + 1]);
                        }
                    case Setting.LiftOff:
                        return SettingValue.LiftOffMm(currentPayload[1] == 0x01 ? 2.0 : 1.0);
                    case Setting.DpiStages:
                        {
                            DpiStage[] stages = IncaDecode.DpiStages(SettingValue.NormalizeReply(s, currentPayload));
                            if (stages.Length < 1) return null;
                            int[] dpi = new int[stages.Length];
                            for (int i = 0; i < stages.Length; i++) dpi[i] = stages[i].X;
                            dpi[0] = dpi[0] + 50 <= 30000 ? dpi[0] + 50 : dpi[0] - 50;
                            return SettingValue.Dpi(dpi);
                        }
                }
            }
            catch (System.ArgumentException) { return null; }
            return null;
        }

        static int RateCode(DeviceRole role, int hz)
        {
            byte code;
            return RateTable.TryCode(role, hz, out code) ? code : -1;
        }

        public static SelfTestResult Run(ApplyPipeline pipe, CompxClient client, DeviceRole role, Setting s, VerifiedStore store, string firmware)
        {
            SelfTestResult r = new SelfTestResult();
            IncaSnapshot pre = IncaReader.ReadAll(client, role, false);
            FieldReading cur = pre.Get(s);
            if (cur == null || cur.RawHex == null || cur.Error != null)
                return Fail(r, "Self-test of " + s + " could not start: the current value can't be read (" + (cur == null ? "no reply" : cur.Error ?? "no reply") + ").");
            byte[] original = SettingValue.NormalizeReply(s, Compx.FromHex(cur.RawHex));
            SettingValue test = PickTestValue(s, role, original);
            SettingValue back = SettingValue.FromRaw(s, original);
            if (test == null || back == null) return Fail(r, "Self-test of " + s + " could not start: no safe test value for the current setting.");

            ApplyResult one = pipe.Apply(test);
            r.Steps.Add(one);
            if (!one.Ok) return Fail(r, "Self-test of " + s + " failed when changing it: " + one.Message);

            ApplyResult two = pipe.Apply(back, true);
            r.Steps.Add(two);
            if (!two.Ok)
                return Fail(r, "Self-test of " + s + " changed the value but could not put the original back: " + two.Message + " The mouse may still hold the test value. Open Safety and use Restore stock.");

            IncaSnapshot post = IncaReader.ReadAll(client, role, false);
            List<string> moved = SnapshotDiff.Changed(pre, post, false);
            if (moved.Count > 0)
                return Fail(r, "Self-test of " + s + " finished but other settings differ from before: " + string.Join("; ", moved.ToArray()) + ". Open Safety and use Restore stock.");

            string msg;
            if (!store.Record(s, role, firmware, out msg))
            {
                r.Passed = true;
                r.Message = s + " passed its self-test, but " + msg;
                return r;
            }
            r.Passed = true;
            r.Message = s + " verified: changed to " + test.Describe() + ", read back, restored to " + back.Describe() + ", nothing else moved.";
            return r;
        }

        static SelfTestResult Fail(SelfTestResult r, string message)
        {
            r.Passed = false;
            r.Message = message;
            return r;
        }
    }
}
