// A typed, already range-checked value for one writable setting. Data is the value bytes without the
// profile byte (a read reply and a write argument list have the same layout: [profile, value...]).
using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    public sealed class SettingValue
    {
        public readonly Setting Setting;
        public readonly byte[] Data;

        SettingValue(Setting setting, byte[] data) { Setting = setting; Data = data; }

        public static SettingValue Flag(Setting s, bool on)
        {
            if (!IncaWrites.IsFlag(s)) throw new ArgumentException(s + " is not an on/off setting that PawTune can write");
            return new SettingValue(s, new byte[] { on ? (byte)1 : (byte)0 });
        }

        public static SettingValue DebounceMs(int ms)
        {
            if (ms < 0 || ms > 15) throw new ArgumentException("debounce must be 0..15 ms");
            return new SettingValue(Setting.Debounce, new byte[] { (byte)ms });
        }

        public static SettingValue SleepSeconds(int seconds)
        {
            if (seconds < 10 || seconds > 1800) throw new ArgumentException("sleep timeout must be 10..1800 s");
            return new SettingValue(Setting.SleepTimeout, new byte[] { (byte)(seconds >> 8), (byte)(seconds & 0xFF) });
        }

        public static SettingValue PollingHz(DeviceRole role, int hz)
        {
            byte code;
            if (!RateTable.TryCode(role, hz, out code)) throw new ArgumentException(hz + " Hz is not available on " + role);
            return new SettingValue(Setting.PollingRate, new byte[] { code });
        }

        public static SettingValue LiftOffMm(double mm)
        {
            if (mm == 0.7) return new SettingValue(Setting.LiftOff, new byte[] { 0x87 });
            if (mm == 1.0) return new SettingValue(Setting.LiftOff, new byte[] { 0x01 });
            if (mm == 2.0) return new SettingValue(Setting.LiftOff, new byte[] { 0x02 });
            throw new ArgumentException("lift-off must be 0.7, 1 or 2 mm");
        }

        // X = Y for every stage; 50..30000 in steps of 50; 1..5 stages.
        public static SettingValue Dpi(int[] dpi)
        {
            if (dpi == null || dpi.Length < 1 || dpi.Length > IncaCommands.MaxDpiStages)
                throw new ArgumentException("DPI needs 1.." + IncaCommands.MaxDpiStages + " stages");
            List<byte> d = new List<byte>();
            d.Add((byte)dpi.Length);
            foreach (int v in dpi)
            {
                if (v < 50 || v > 30000 || v % 50 != 0) throw new ArgumentException("DPI " + v + " must be 50..30000 in steps of 50");
                byte hi = (byte)(v >> 8), lo = (byte)(v & 0xFF);
                d.Add(hi); d.Add(lo); d.Add(hi); d.Add(lo);
            }
            return new SettingValue(Setting.DpiStages, d.ToArray());
        }

        // The DPI reply can be longer than the table it describes; keep exactly 2 + 4 * count bytes.
        public static byte[] NormalizeReply(Setting s, byte[] payload)
        {
            if (payload == null || s != Setting.DpiStages || payload.Length < 2) return payload;
            int want = 2 + 4 * payload[1];
            if (payload.Length <= want) return payload;
            byte[] cut = new byte[want];
            Array.Copy(payload, 0, cut, 0, want);
            return cut;
        }

        // A read reply is [profile, value...]; null when there is no value byte.
        public static SettingValue FromRaw(Setting s, byte[] readPayload)
        {
            readPayload = NormalizeReply(s, readPayload);
            if (readPayload == null || readPayload.Length < 2) return null;
            byte[] data = new byte[readPayload.Length - 1];
            Array.Copy(readPayload, 1, data, 0, data.Length);
            return new SettingValue(s, data);
        }

        public byte[] ToArgs(byte profile)
        {
            byte[] args = new byte[Data.Length + 1];
            args[0] = profile;
            Array.Copy(Data, 0, args, 1, Data.Length);
            return args;
        }

        public string Describe() { return IncaReader.Format(Setting, ToArgs(1)); }

        public string ToJson()
        {
            return Json.Obj("setting", Json.Str(Setting.ToString()), "data", Json.Str(Compx.Hex(Data)));
        }

        public static bool TryFromJson(object parsed, out SettingValue value)
        {
            value = null;
            Dictionary<string, object> o = parsed as Dictionary<string, object>;
            if (o == null) return false;
            object name, data;
            if (!o.TryGetValue("setting", out name) || !o.TryGetValue("data", out data)) return false;
            Setting s;
            string nameText = name as string, dataText = data as string;
            if (nameText == null || dataText == null || !Enum.TryParse(nameText, out s) || !Enum.IsDefined(typeof(Setting), s)) return false;
            if (IncaWrites.Get(s) == null) return false;
            byte[] bytes;
            try { bytes = Compx.FromHex(dataText); }
            catch (FormatException) { return false; }
            if (bytes.Length < 1) return false;
            value = new SettingValue(s, bytes);
            return true;
        }
    }
}
