using System;
using PawTune.Core;

static class IncaCommandsTests
{
    public static void Run()
    {
        RoleOf_KnownPids();
        Table_HasOnlyReadOpcodes();
        Table_CoversEverySetting();
        Policy_RejectsEveryWriteOpcode();
        Policy_RejectsBootloaderEntry();
        Policy_RejectsUnlistedRead();
        Policy_ReceiverTargetOnlyForFirmware();
        Policy_AllowsEveryCoreRead();
        Policy_ExtendedNeedsOptIn();
        Policy_ReadOnlyWith_AllowsOnlyConfirmedExtended();
        Policy_AllowsEncoded_TransportGate();
        Policy_ProfileOutOfRange();
        Policy_RejectsWrongLengthOrArgs();
        DpiStagesRequest_HasMaxStagesArg();
        ExtendedDebounce_CarriesButtonId();
    }

    static void RoleOf_KnownPids()
    {
        T.Eq(DeviceRole.Wired, IncaIds.RoleOf(0x37B0, 0x0009), "role wired");
        T.Eq(DeviceRole.Receiver8K, IncaIds.RoleOf(0x37B0, 0x0010), "role 8k receiver");
        T.Eq(DeviceRole.Receiver1K, IncaIds.RoleOf(0x37B0, 0x000F), "role 1k receiver");
        T.Eq(DeviceRole.MouseBootloader, IncaIds.RoleOf(0x37B0, 0x000A), "role mouse bootloader");
        T.Eq(DeviceRole.ReceiverBootloader, IncaIds.RoleOf(0x37B0, 0x0002), "role receiver bootloader");
        T.Eq(DeviceRole.Unknown, IncaIds.RoleOf(0x373E, 0x0009), "role other vid");
        T.Eq(DeviceRole.Unknown, IncaIds.RoleOf(0x37B0, 0x1234), "role unknown pid");
        T.Ok(IncaIds.IsBootloader(DeviceRole.MouseBootloader) && IncaIds.IsBootloader(DeviceRole.ReceiverBootloader), "bootloader roles");
        T.Ok(!IncaIds.IsBootloader(DeviceRole.Receiver8K), "receiver is not a bootloader");
    }

    static void Table_HasOnlyReadOpcodes()
    {
        foreach (ReadCommand c in IncaCommands.All)
            T.Ok(c.Command >= 0x80, "read opcode for " + c.Setting);
    }

    static void Table_CoversEverySetting()
    {
        foreach (Setting s in Enum.GetValues(typeof(Setting)))
            T.Ok(IncaCommands.Get(s) != null && IncaCommands.Get(s).Setting == s, "table has " + s);
        T.Eq(Enum.GetValues(typeof(Setting)).Length, IncaCommands.All.Count, "one entry per setting");
    }

    static void Policy_RejectsEveryWriteOpcode()
    {
        CommandPolicy p = CommandPolicy.ReadOnly(true);
        int allowed = 0;
        string reason;
        foreach (byte target in new byte[] { 0x00, 0x01, 0x02 })
            for (int page = 0; page <= 2; page++)
                for (int cmd = 0x00; cmd <= 0x7F; cmd++)
                    for (int len = 0; len <= 19; len++)
                        if (p.Allows(new CompxRequest(target, (byte)page, (byte)cmd, (byte)len, 0x01), out reason)) allowed++;
        T.Eq(0, allowed, "no write opcode allowed on any target/page/length");
        p.Allows(new CompxRequest(0x02, 0x01, 0x04, 0x02, 0x01, 0x01), out reason);
        T.Ok(reason != null && reason.Contains("write opcode"), "write rejection names the reason");
    }

    static void Policy_RejectsBootloaderEntry()
    {
        string reason;
        T.Ok(!CommandPolicy.ReadOnly(true).Allows(new CompxRequest(0x02, 0x00, 0x00, 0x01, 0xB0), out reason), "bootloader entry to mouse");
        T.Ok(!CommandPolicy.ReadOnly(true).Allows(new CompxRequest(0x00, 0x00, 0x00, 0x01, 0xB0), out reason), "bootloader entry to receiver");
    }

    static void Policy_RejectsUnlistedRead()
    {
        string reason;
        // On Glorious CompX firmware this "read" (group 2, 0x82) actually wrote. Unlisted reads are never sent.
        T.Ok(!CommandPolicy.ReadOnly(true).Allows(new CompxRequest(0x00, 0x02, 0x82, 0x02, 0x01), out reason), "unlisted read rejected");
        T.Ok(reason != null && reason.Contains("allow-list"), "unlisted read reason");
        T.Ok(!CommandPolicy.ReadOnly(true).Allows(new CompxRequest(0x02, 0x00, 0x8a, 0x01), out reason), "RF-id read rejected");
    }

    static void Policy_ReceiverTargetOnlyForFirmware()
    {
        string reason;
        CommandPolicy p = CommandPolicy.ReadOnly(false);
        T.Ok(!p.Allows(new CompxRequest(0x00, 0x01, 0x80, 0x02, 0x01), out reason), "polling read to receiver target rejected");
        T.Ok(p.Allows(IncaCommands.Get(Setting.ReceiverFirmware).ToRequest(1), out reason), "receiver firmware allowed");
        T.Ok(!p.Allows(new CompxRequest(0x01, 0x00, 0x8b, 0x06, 0x02), out reason), "pairing target rejected");
    }

    static void Policy_AllowsEveryCoreRead()
    {
        CommandPolicy p = CommandPolicy.ReadOnly(false);
        string reason;
        foreach (ReadCommand c in IncaCommands.All)
            if (!c.Extended) T.Ok(p.Allows(c.ToRequest(1), out reason), "core read allowed: " + c.Setting);
    }

    static void Policy_ExtendedNeedsOptIn()
    {
        string reason;
        CompxRequest r = IncaCommands.Get(Setting.ExtWheelGuard).ToRequest(1);
        T.Ok(!CommandPolicy.ReadOnly(false).Allows(r, out reason), "extended rejected without opt-in");
        T.Ok(reason != null && reason.Contains("extended"), "extended reason");
        T.Ok(CommandPolicy.ReadOnly(true).Allows(r, out reason), "extended allowed with opt-in");
    }

    static void Policy_ReadOnlyWith_AllowsOnlyConfirmedExtended()
    {
        string why;
        CommandPolicy p = CommandPolicy.ReadOnlyWith(new Setting[] { Setting.ExtSensorAngle });
        T.Ok(p.Allows(IncaCommands.Get(Setting.ExtSensorAngle).ToRequest(1), out why), "with: confirmed ext allowed");
        T.Ok(!p.Allows(IncaCommands.Get(Setting.ExtLightning).ToRequest(1), out why), "with: unconfirmed ext refused");
        T.Ok(why != null && why.Contains("not enabled"), "with: reason");
        T.Ok(p.Allows(IncaCommands.Get(Setting.PollingRate).ToRequest(1), out why), "with: core reads still allowed");
        T.Ok(!p.Allows(new CompxRequest(2, 1, 0x00, 2, 1), out why), "with: writes still refused");
        T.Ok(!CommandPolicy.ReadOnlyWith(new Setting[0]).Allows(IncaCommands.Get(Setting.ExtSensorAngle).ToRequest(1), out why), "with: empty set allows no ext");
        T.Ok(!CommandPolicy.ReadOnlyWith(null).Allows(IncaCommands.Get(Setting.ExtWheelGuard).ToRequest(1), out why), "with: null set allows no ext");
    }

    static void Policy_AllowsEncoded_TransportGate()
    {
        string why;
        CommandPolicy p = CommandPolicy.ReadOnly(false);
        T.Ok(p.AllowsEncoded(Compx.Encode(IncaCommands.Get(Setting.DpiStages).ToRequest(3)), out why), "enc: dpi read allowed");
        T.Ok(p.AllowsEncoded(Compx.Encode(IncaCommands.Get(Setting.ReceiverFirmware).ToRequest(1)), out why), "enc: receiver fw allowed");
        T.Ok(!p.AllowsEncoded(Compx.Encode(new CompxRequest(2, 1, 0x00, 2, 1)), out why), "enc: write refused");
        T.Ok(!p.AllowsEncoded(Compx.Encode(new CompxRequest(0, 0, 0x00, 1, 0xB0)), out why), "enc: bootloader entry refused");
        T.Ok(!p.AllowsEncoded(Compx.Encode(new CompxRequest(2, 1, 0x95, 2, 1)), out why), "enc: unlisted read refused");
        T.Ok(!p.AllowsEncoded(Compx.Encode(new CompxRequest(0, 1, 0x80, 2, 1)), out why), "enc: receiver target only for firmware");
        T.Ok(!p.AllowsEncoded(Compx.Encode(new CompxRequest(2, 1, 0x80, 2, 9)), out why), "enc: profile out of range refused");
        byte[] extra = Compx.Encode(IncaCommands.Get(Setting.PollingRate).ToRequest(1));
        extra[20] = 0x55;
        T.Ok(!p.AllowsEncoded(extra, out why), "enc: trailing bytes refused");
        byte[] status = Compx.Encode(IncaCommands.Get(Setting.PollingRate).ToRequest(1));
        status[1] = 0xA1;
        T.Ok(!p.AllowsEncoded(status, out why), "enc: non-request status refused");
        byte[] rid = Compx.Encode(IncaCommands.Get(Setting.PollingRate).ToRequest(1));
        rid[0] = 1;
        T.Ok(!p.AllowsEncoded(rid, out why), "enc: report id must be 0");
        T.Ok(!p.AllowsEncoded(new byte[64], out why), "enc: wrong size refused");
        T.Ok(!p.AllowsEncoded(null, out why), "enc: null refused");
        T.Ok(!p.AllowsEncoded(Compx.Encode(IncaCommands.Get(Setting.ExtLightning).ToRequest(1)), out why), "enc: ext needs opt-in");
        T.Ok(CommandPolicy.ReadOnlyWith(new Setting[] { Setting.ExtDebounceRight }).AllowsEncoded(
            Compx.Encode(IncaCommands.Get(Setting.ExtDebounceRight).ToRequest(2)), out why), "enc: confirmed ext allowed");
        T.Ok(!CommandPolicy.ReadOnlyWith(new Setting[] { Setting.ExtDebounceRight }).AllowsEncoded(
            Compx.Encode(IncaCommands.Get(Setting.ExtDebounceLeft).ToRequest(2)), out why), "enc: other button not allowed");
    }

    static void Policy_ProfileOutOfRange()
    {
        string reason;
        CommandPolicy p = CommandPolicy.ReadOnly(false);
        T.Ok(!p.Allows(IncaCommands.Get(Setting.PollingRate).ToRequest(0), out reason), "profile 0 rejected");
        T.Ok(!p.Allows(IncaCommands.Get(Setting.PollingRate).ToRequest(6), out reason), "profile 6 rejected");
        T.Ok(p.Allows(IncaCommands.Get(Setting.PollingRate).ToRequest(5), out reason), "profile 5 allowed");
    }

    static void Policy_RejectsWrongLengthOrArgs()
    {
        string reason;
        CommandPolicy p = CommandPolicy.ReadOnly(false);
        T.Ok(!p.Allows(new CompxRequest(0x02, 0x01, 0x80, 0x03, 0x01), out reason), "wrong length rejected");
        T.Ok(!p.Allows(new CompxRequest(0x02, 0x01, 0x81, 0x0a, 0x01, 0x06), out reason), "wrong DPI stage arg rejected");
        T.Ok(!p.Allows(new CompxRequest(0x02, 0x01, 0x80, 0x02, 0x01, 0x40), out reason), "extra arg rejected");
        T.Ok(!p.Allows(new CompxRequest(0x02, 0x00, 0x81, 0x10, 0x01), out reason), "firmware read with arg rejected");
    }

    static void DpiStagesRequest_HasMaxStagesArg()
    {
        CompxRequest r = IncaCommands.Get(Setting.DpiStages).ToRequest(1);
        T.Eq("01 05", Compx.Hex(r.Args), "dpi stages args");
        T.Eq((byte)0x0a, r.Length, "dpi stages length");
        T.Eq("t02 p01 c81", r.Describe(), "dpi stages describe");
    }

    static void ExtendedDebounce_CarriesButtonId()
    {
        T.Eq("02 00 03", Compx.Hex(IncaCommands.Get(Setting.ExtDebounceMiddle).ToRequest(2).Args), "middle debounce args");
        T.Eq((byte)0x13, IncaCommands.Get(Setting.ExtDebounceLeft).Length, "per-button debounce length 19");
    }
}
