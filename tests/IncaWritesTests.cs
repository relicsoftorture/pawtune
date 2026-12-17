using System;
using PawTune.Core;

static class IncaWritesTests
{
    public static void Run()
    {
        Table_Has10Entries_WriteOpcodeIsReadOpcodeWithBit7Cleared();
        Table_NeverContainsPage0Cmd00Or0A();
        Table_PageZeroWritesAreOnlySleepAndDebounce();
        Rates_Wired_1KCodes();
        Rates_8K_500IsCode02_8000Is80();
        Rates_FamiliesAreNotMixed();
        Encode_Debounce_Range();
        Encode_Sleep_Range();
        Encode_Dpi_Golden();
        Encode_Dpi_RejectsBadInput();
        Encode_Flag_OnlyFlagSettings();
        Encode_LiftOff_And_Polling();
        FromRaw_StripsProfileByte();
        Validate_Rejections();
        Json_RoundTrip();
    }

    static string Hex(byte[] b) { return Compx.Hex(b); }

    static void Table_Has10Entries_WriteOpcodeIsReadOpcodeWithBit7Cleared()
    {
        T.Eq(10, IncaWrites.All.Count, "writes: ten writable settings");
        foreach (WriteCommand w in IncaWrites.All)
        {
            ReadCommand r = IncaCommands.Get(w.Setting);
            T.Ok(r != null, "writes: " + w.Setting + " has a read command");
            if (r == null) continue;
            T.Eq(r.Page, w.Page, "writes: " + w.Setting + " same page as its read");
            T.Eq((int)(r.Command & 0x7F), (int)w.Command, "writes: " + w.Setting + " opcode = read opcode with bit 7 cleared");
            T.Ok(w.Command < 0x80, "writes: " + w.Setting + " is a write opcode");
        }
    }

    static void Table_NeverContainsPage0Cmd00Or0A()
    {
        foreach (WriteCommand w in IncaWrites.All)
            T.Ok(!(w.Page == 0 && (w.Command == 0x00 || w.Command == 0x0A)), "writes: " + w.Setting + " is not bootloader / RF-ID rewrite");
    }

    static void Table_PageZeroWritesAreOnlySleepAndDebounce()
    {
        foreach (WriteCommand w in IncaWrites.All)
            if (w.Page == 0) T.Ok(w.Setting == Setting.SleepTimeout || w.Setting == Setting.Debounce, "writes: page 0 limited to sleep and debounce, saw " + w.Setting);
        T.Eq((int)0x07, (int)IncaWrites.Get(Setting.SleepTimeout).Command, "writes: sleep is 0x07");
        T.Eq((int)0x08, (int)IncaWrites.Get(Setting.Debounce).Command, "writes: debounce is 0x08");
        T.Ok(IncaWrites.Get(Setting.SeparateAxes) == null, "writes: separate X/Y has no write");
        T.Ok(IncaWrites.Get(Setting.ActiveStage) == null, "writes: active stage has no write");
        T.Ok(IncaWrites.Get(Setting.MouseFirmware) == null, "writes: firmware has no write");
    }

    static void Rates_Wired_1KCodes()
    {
        byte code;
        T.Ok(RateTable.TryCode(DeviceRole.Wired, 125, out code) && code == 0x08, "rates: wired 125 = 08");
        T.Ok(RateTable.TryCode(DeviceRole.Wired, 250, out code) && code == 0x04, "rates: wired 250 = 04");
        T.Ok(RateTable.TryCode(DeviceRole.Wired, 500, out code) && code == 0x02, "rates: wired 500 = 02");
        T.Ok(RateTable.TryCode(DeviceRole.Wired, 1000, out code) && code == 0x01, "rates: wired 1000 = 01");
        T.Ok(!RateTable.TryCode(DeviceRole.Wired, 2000, out code), "rates: wired has no 2000");
        T.Eq("125,250,500,1000", string.Join(",", Array.ConvertAll(RateTable.HzFor(DeviceRole.Wired), delegate(int i) { return i.ToString(); })), "rates: wired list");
        T.Eq(4, RateTable.HzFor(DeviceRole.Receiver1K).Length, "rates: 1K receiver list");
        T.Eq(0, RateTable.HzFor(DeviceRole.MouseBootloader).Length, "rates: bootloader has none");
        T.Eq(0, RateTable.HzFor(DeviceRole.Unknown).Length, "rates: unknown has none");
    }

    static void Rates_8K_500IsCode02_8000Is80()
    {
        byte code;
        T.Ok(RateTable.TryCode(DeviceRole.Receiver8K, 500, out code) && code == 0x02, "rates: 8K receiver 500 = 02");
        T.Ok(RateTable.TryCode(DeviceRole.Receiver8K, 1000, out code) && code == 0x10, "rates: 8K receiver 1000 = 10");
        T.Ok(RateTable.TryCode(DeviceRole.Receiver8K, 2000, out code) && code == 0x20, "rates: 8K receiver 2000 = 20");
        T.Ok(RateTable.TryCode(DeviceRole.Receiver8K, 4000, out code) && code == 0x40, "rates: 8K receiver 4000 = 40");
        T.Ok(RateTable.TryCode(DeviceRole.Receiver8K, 8000, out code) && code == 0x80, "rates: 8K receiver 8000 = 80");
        T.Ok(!RateTable.TryCode(DeviceRole.Receiver8K, 125, out code), "rates: 8K receiver has no 125");
        T.Ok(!RateTable.TryCode(DeviceRole.Receiver1K, 8000, out code), "rates: 1K receiver has no 8000");
    }

    static void Rates_FamiliesAreNotMixed()
    {
        T.Ok(!RateTable.IsCode(DeviceRole.Receiver8K, 0x01), "rates: 8K receiver rejects 1K code 0x01");
        T.Ok(!RateTable.IsCode(DeviceRole.Wired, 0x10), "rates: wired rejects 8K code 0x10");
        T.Ok(RateTable.IsCode(DeviceRole.Wired, 0x02) && RateTable.IsCode(DeviceRole.Receiver8K, 0x02), "rates: 500 Hz code 0x02 valid in both");
    }

    static void Encode_Debounce_Range()
    {
        T.Eq("01 0f", Hex(SettingValue.DebounceMs(15).ToArgs(1)), "encode: debounce 15");
        T.Eq("01 00", Hex(SettingValue.DebounceMs(0).ToArgs(1)), "encode: debounce 0");
        T.Throws<ArgumentException>(delegate { SettingValue.DebounceMs(16); }, "encode: debounce 16 rejected");
        T.Throws<ArgumentException>(delegate { SettingValue.DebounceMs(-1); }, "encode: debounce -1 rejected");
    }

    static void Encode_Sleep_Range()
    {
        T.Eq("01 00 0a", Hex(SettingValue.SleepSeconds(10).ToArgs(1)), "encode: sleep 10 s");
        T.Eq("02 07 08", Hex(SettingValue.SleepSeconds(1800).ToArgs(2)), "encode: sleep 1800 s, profile 2");
        T.Throws<ArgumentException>(delegate { SettingValue.SleepSeconds(9); }, "encode: sleep 9 rejected");
        T.Throws<ArgumentException>(delegate { SettingValue.SleepSeconds(1801); }, "encode: sleep 1801 rejected");
    }

    static void Encode_Dpi_Golden()
    {
        T.Eq("01 05 01 90 01 90 07 d0 07 d0 06 40 06 40 0c 80 0c 80 19 00 19 00",
            Hex(SettingValue.Dpi(new int[] { 400, 2000, 1600, 3200, 6400 }).ToArgs(1)), "encode: dpi golden");
        T.Eq("01 01 00 32 00 32", Hex(SettingValue.Dpi(new int[] { 50 }).ToArgs(1)), "encode: dpi single stage 50");
        T.Eq("01 01 75 30 75 30", Hex(SettingValue.Dpi(new int[] { 30000 }).ToArgs(1)), "encode: dpi 30000");
    }

    static void Encode_Dpi_RejectsBadInput()
    {
        T.Throws<ArgumentException>(delegate { SettingValue.Dpi(new int[] { 425 }); }, "encode: dpi 425 not a multiple of 50");
        T.Throws<ArgumentException>(delegate { SettingValue.Dpi(new int[] { 30050 }); }, "encode: dpi 30050 too high");
        T.Throws<ArgumentException>(delegate { SettingValue.Dpi(new int[] { 0 }); }, "encode: dpi 0 rejected");
        T.Throws<ArgumentException>(delegate { SettingValue.Dpi(new int[] { 400, 800, 1600, 3200, 6400, 12800 }); }, "encode: six stages rejected");
        T.Throws<ArgumentException>(delegate { SettingValue.Dpi(new int[0]); }, "encode: zero stages rejected");
        T.Throws<ArgumentException>(delegate { SettingValue.Dpi(null); }, "encode: null stages rejected");
    }

    static void Encode_Flag_OnlyFlagSettings()
    {
        T.Eq("01 01", Hex(SettingValue.Flag(Setting.MotionSync, true).ToArgs(1)), "encode: motion sync on");
        T.Eq("01 00", Hex(SettingValue.Flag(Setting.AngleSnapping, false).ToArgs(1)), "encode: angle snapping off");
        T.Throws<ArgumentException>(delegate { SettingValue.Flag(Setting.PollingRate, true); }, "encode: polling is not a flag");
        T.Throws<ArgumentException>(delegate { SettingValue.Flag(Setting.SeparateAxes, true); }, "encode: separate axes is not writable");
    }

    static void Encode_LiftOff_And_Polling()
    {
        T.Eq("01 87", Hex(SettingValue.LiftOffMm(0.7).ToArgs(1)), "encode: lift-off 0.7 mm");
        T.Eq("01 01", Hex(SettingValue.LiftOffMm(1).ToArgs(1)), "encode: lift-off 1 mm");
        T.Eq("01 02", Hex(SettingValue.LiftOffMm(2).ToArgs(1)), "encode: lift-off 2 mm");
        T.Throws<ArgumentException>(delegate { SettingValue.LiftOffMm(1.5); }, "encode: lift-off 1.5 rejected");
        T.Eq("01 80", Hex(SettingValue.PollingHz(DeviceRole.Receiver8K, 8000).ToArgs(1)), "encode: 8000 Hz on the 8K receiver");
        T.Eq("01 01", Hex(SettingValue.PollingHz(DeviceRole.Wired, 1000).ToArgs(1)), "encode: 1000 Hz on the cable");
        T.Throws<ArgumentException>(delegate { SettingValue.PollingHz(DeviceRole.Wired, 8000); }, "encode: 8000 Hz on the cable rejected");
    }

    static void FromRaw_StripsProfileByte()
    {
        SettingValue v = SettingValue.FromRaw(Setting.Debounce, Compx.FromHex("01 00"));
        T.Ok(v != null, "fromraw: debounce parsed");
        T.Eq("00", Hex(v.Data), "fromraw: data is the value byte only");
        T.Eq("03 00", Hex(v.ToArgs(3)), "fromraw: re-targeted to profile 3");
        T.Ok(SettingValue.FromRaw(Setting.Debounce, Compx.FromHex("01")) == null, "fromraw: too short gives null");
        T.Ok(SettingValue.FromRaw(Setting.Debounce, null) == null, "fromraw: null gives null");
        T.Eq("0 ms", SettingValue.DebounceMs(0).Describe(), "describe: debounce");
    }

    static void Validate_Rejections()
    {
        string why;
        T.Ok(IncaWrites.Validate(DeviceRole.Wired, Setting.Debounce, Compx.FromHex("01 05"), out why) && why == null, "validate: debounce 5 ok");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.Debounce, Compx.FromHex("00 05"), out why), "validate: profile 0 rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.Debounce, Compx.FromHex("06 05"), out why), "validate: profile 6 rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.Debounce, Compx.FromHex("01 10"), out why), "validate: debounce 16 rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.Debounce, Compx.FromHex("01 05 00"), out why), "validate: debounce wrong length rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.PollingRate, Compx.FromHex("01 80"), out why), "validate: 8K code on the cable rejected");
        T.Ok(IncaWrites.Validate(DeviceRole.Receiver8K, Setting.PollingRate, Compx.FromHex("01 80"), out why), "validate: 8K code on the 8K receiver ok");
        T.Ok(!IncaWrites.Validate(DeviceRole.MouseBootloader, Setting.Debounce, Compx.FromHex("01 05"), out why), "validate: bootloader role rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Unknown, Setting.Debounce, Compx.FromHex("01 05"), out why), "validate: unknown role rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.SeparateAxes, Compx.FromHex("01 01"), out why), "validate: not-writable setting rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.DpiStages, Compx.FromHex("01 01 01 90 03 20"), out why), "validate: separate X/Y dpi rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.DpiStages, Compx.FromHex("01 02 01 90 01 90"), out why), "validate: dpi count/length mismatch rejected");
        T.Ok(IncaWrites.Validate(DeviceRole.Wired, Setting.LiftOff, Compx.FromHex("01 87"), out why), "validate: lift-off 0x87 ok");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.LiftOff, Compx.FromHex("01 03"), out why), "validate: lift-off 0x03 rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.MotionSync, Compx.FromHex("01 02"), out why), "validate: flag value 2 rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.SleepTimeout, Compx.FromHex("01 00 05"), out why), "validate: sleep 5 s rejected");
        T.Ok(!IncaWrites.Validate(DeviceRole.Wired, Setting.Debounce, null, out why), "validate: null args rejected");
    }

    static void Json_RoundTrip()
    {
        SettingValue[] all = new SettingValue[]
        {
            SettingValue.Flag(Setting.HyperMode, true), SettingValue.DebounceMs(3), SettingValue.SleepSeconds(120),
            SettingValue.PollingHz(DeviceRole.Receiver8K, 4000), SettingValue.LiftOffMm(0.7), SettingValue.Dpi(new int[] { 800, 1600 })
        };
        foreach (SettingValue v in all)
        {
            object parsed; string err;
            T.Ok(JsonParse.TryParse(v.ToJson(), out parsed, out err), "json: valid for " + v.Setting + ": " + err);
            SettingValue back;
            T.Ok(SettingValue.TryFromJson(parsed, out back), "json: reads back " + v.Setting);
            if (back == null) continue;
            T.Eq(v.Setting, back.Setting, "json: setting " + v.Setting);
            T.Eq(Hex(v.Data), Hex(back.Data), "json: data " + v.Setting);
        }
        SettingValue none;
        T.Ok(!SettingValue.TryFromJson("nope", out none), "json: non-object rejected");
        object bad; string e2;
        JsonParse.TryParse("{\"setting\":\"SeparateAxes\",\"data\":\"01\"}", out bad, out e2);
        T.Ok(!SettingValue.TryFromJson(bad, out none), "json: not-writable setting rejected");
    }
}
