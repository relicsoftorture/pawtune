using System;
using System.Globalization;
using PawTune.Core;

static class IncaDecodeTests
{
    // Golden vectors: OpenMouse docs/lamzu-inca-testing.md @69cc6b9 (real INCA 8K, fw 0.0.0.18).
    public static void Run()
    {
        Firmware_Mouse();
        Firmware_Receiver();
        Firmware_UserVersion19();
        Firmware_ShortPayload_Unavailable();
        Battery_WirelessAndWired();
        SleepSeconds();
        Debounce();
        PollingHz_KnownCodes();
        PollingHz_UnknownCode_IsNull();
        FamilyOf();
        DpiStages_Capture();
        ActiveDpi_StageNumbersAreOneBased();
        DpiStages_TruncatedPayload_ReturnsCompleteStagesOnly();
        ActiveStageAndProfile();
        Flag();
        LiftOff();
        ShortPayloads_DoNotThrow();
    }

    internal static byte[] H(string hex)
    {
        string[] parts = hex.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        byte[] b = new byte[parts.Length];
        for (int i = 0; i < parts.Length; i++) b[i] = byte.Parse(parts[i], NumberStyles.HexNumber);
        return b;
    }

    static void Firmware_Mouse()
    {
        FirmwareInfo f = IncaDecode.Firmware(H("00 00 00 12 00 09"), false);
        T.Eq("0.0.0.18", f.Version, "fw mouse version");
        T.Eq(0x0009, f.Pid, "fw mouse pid");
        T.Eq(-1, f.Vid, "fw mouse vid absent");
    }

    static void Firmware_Receiver()
    {
        FirmwareInfo f = IncaDecode.Firmware(H("00 00 00 12 00 37 b0 00 10 00 00 00 00 00 00 00"), true);
        T.Eq("0.0.0.18", f.Version, "fw receiver version");
        T.Eq(0x37B0, f.Vid, "fw receiver vid");
        T.Eq(0x0010, f.Pid, "fw receiver pid");
    }

    static void Firmware_UserVersion19()
    {
        T.Eq("0.0.0.19", IncaDecode.Firmware(H("00 00 00 13 00 09"), false).Version, "fw 0.0.0.19");
    }

    static void Firmware_ShortPayload_Unavailable()
    {
        FirmwareInfo f = IncaDecode.Firmware(H("00 00"), false);
        T.Eq(null, f.Version, "fw short payload has no version");
        T.Eq(-1, f.Pid, "fw short payload pid");
    }

    static void Battery_WirelessAndWired()
    {
        BatteryInfo w = IncaDecode.Battery(H("00 64"));
        T.Ok(!w.Charging && w.Percent == 100, "battery wireless 100%");
        BatteryInfo c = IncaDecode.Battery(H("01 64"));
        T.Ok(c.Charging && c.Percent == 100, "battery wired charging");
    }

    static void SleepSeconds()
    {
        T.Eq((int?)60, IncaDecode.SleepSeconds(H("01 00 3c")), "sleep 60 s");
        T.Eq((int?)1800, IncaDecode.SleepSeconds(H("01 07 08")), "sleep 30 min");
        T.Eq(null, IncaDecode.SleepSeconds(H("01 ff 00")), "sleep disabled 0xff00");
        T.Eq(null, IncaDecode.SleepSeconds(H("01 00 00")), "sleep zero = disabled");
    }

    static void Debounce()
    {
        T.Eq(0, IncaDecode.DebounceMs(H("01 00")), "debounce 0 ms");
        T.Eq(4, IncaDecode.DebounceMs(H("01 04")), "debounce 4 ms");
    }

    static void PollingHz_KnownCodes()
    {
        T.Eq((int?)4000, IncaDecode.PollingHz(0x40), "poll 0x40");
        T.Eq((int?)1000, IncaDecode.PollingHz(0x01), "poll 0x01");
        T.Eq((int?)1000, IncaDecode.PollingHz(0x10), "poll 0x10");
        T.Eq((int?)500, IncaDecode.PollingHz(0x02), "poll 0x02");
        T.Eq((int?)8000, IncaDecode.PollingHz(0x80), "poll 0x80");
        T.Eq((int?)125, IncaDecode.PollingHz(0x08), "poll 0x08");
        T.Eq((int?)250, IncaDecode.PollingHz(0x04), "poll 0x04");
        T.Eq((int?)2000, IncaDecode.PollingHz(0x20), "poll 0x20");
    }

    static void PollingHz_UnknownCode_IsNull()
    {
        T.Eq(null, IncaDecode.PollingHz(0x03), "poll unknown");
    }

    static void FamilyOf()
    {
        T.Eq(RateFamily.OneK, IncaDecode.FamilyOf(0x01), "family 0x01");
        T.Eq(RateFamily.EightK, IncaDecode.FamilyOf(0x10), "family 0x10");
        T.Eq(RateFamily.Shared, IncaDecode.FamilyOf(0x02), "family 0x02");
        T.Eq(RateFamily.EightK, IncaDecode.FamilyOf(0x80), "family 0x80");
        T.Eq(RateFamily.OneK, IncaDecode.FamilyOf(0x08), "family 0x08");
    }

    static void DpiStages_Capture()
    {
        DpiStage[] s = IncaDecode.DpiStages(H("01 05 01 90 01 90 07 d0 07 d0 06 40 06 40 0c 80 0c 80 19 00 19 00"));
        T.Eq(5, s.Length, "dpi stage count");
        int[] expect = { 400, 2000, 1600, 3200, 6400 };
        for (int i = 0; i < expect.Length && i < s.Length; i++)
        {
            T.Eq(expect[i], s[i].X, "dpi x " + i);
            T.Eq(expect[i], s[i].Y, "dpi y " + i);
        }
    }

    static void DpiStages_TruncatedPayload_ReturnsCompleteStagesOnly()
    {
        T.Eq(2, IncaDecode.DpiStages(H("01 05 01 90 01 90 07 d0 07 d0 06")).Length, "dpi truncated");
        T.Eq(0, IncaDecode.DpiStages(H("01")).Length, "dpi no count");
    }

    static void ActiveStageAndProfile()
    {
        T.Eq(2, IncaDecode.ActiveStage(H("01 02")), "active stage");
        T.Eq(1, IncaDecode.ActiveProfile(H("01")), "active profile");
    }

    static void Flag()
    {
        T.Eq((bool?)false, IncaDecode.Flag(H("01 00")), "flag off");
        T.Eq((bool?)true, IncaDecode.Flag(H("01 01")), "flag on");
        T.Eq(null, IncaDecode.Flag(H("01 07")), "flag unknown");
    }

    static void LiftOff()
    {
        T.Eq((double?)0.7, IncaDecode.LiftOffMm(0x87), "lod 0x87");
        T.Eq((double?)1.0, IncaDecode.LiftOffMm(0x01), "lod 0x01");
        T.Eq((double?)2.0, IncaDecode.LiftOffMm(0x02), "lod 0x02");
        T.Eq(null, IncaDecode.LiftOffMm(0x00), "lod 0x00");
    }

    static void ShortPayloads_DoNotThrow()
    {
        byte[] empty = new byte[0];
        T.Eq(-1, IncaDecode.DebounceMs(empty), "debounce empty");
        T.Eq(-1, IncaDecode.ActiveStage(empty), "stage empty");
        T.Eq(-1, IncaDecode.ActiveProfile(empty), "profile empty");
        T.Eq(null, IncaDecode.Flag(empty), "flag empty");
        T.Eq(null, IncaDecode.SleepSeconds(H("01 00")), "sleep short");
        T.Eq(-1, IncaDecode.Battery(H("00")).Percent, "battery short");
    }

    // docs/research/notes/lamzu-protocol-openmouse.md section 2: the active stage is 1-based, "01 02" = stage 2.
    static void ActiveDpi_StageNumbersAreOneBased()
    {
        byte[] stages = Compx.FromHex("01 05 01 90 01 90 07 d0 07 d0 06 40 06 40 0c 80 0c 80 19 00 19 00"); // 400, 2000, 1600, 3200, 6400
        T.Eq(2000, IncaDecode.ActiveDpi(stages, Compx.FromHex("01 02")) ?? -1, "active dpi: stage 2 is the second value");
        T.Eq(400, IncaDecode.ActiveDpi(stages, Compx.FromHex("01 01")) ?? -1, "active dpi: stage 1 is the first value");
        T.Eq(6400, IncaDecode.ActiveDpi(stages, Compx.FromHex("01 05")) ?? -1, "active dpi: stage 5 is the last value, not a fallback to stage 1");
        T.Ok(IncaDecode.ActiveDpi(stages, Compx.FromHex("01 00")) == null, "active dpi: stage 0 does not exist");
        T.Ok(IncaDecode.ActiveDpi(stages, Compx.FromHex("01 06")) == null, "active dpi: stage 6 of 5 does not exist");
        T.Ok(IncaDecode.ActiveDpi(null, Compx.FromHex("01 02")) == null && IncaDecode.ActiveDpi(stages, null) == null, "active dpi: missing replies give null");
    }
}
