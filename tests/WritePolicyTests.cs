using System;
using System.Collections.Generic;
using PawTune.Core;

// The write gate is the safety core of M2: these tests pin what can and cannot reach the wire.
static class WritePolicyTests
{
    sealed class Grants : IWriteGrants
    {
        public bool All;
        public readonly HashSet<Setting> On = new HashSet<Setting>();
        public bool IsGranted(Setting s) { return All || On.Contains(s); }
    }

    public static void Run()
    {
        ReadOnlyPolicy_RefusesEveryTableWrite();
        ReadWrite_Ungranted_Refused();
        ReadWrite_Granted_AllowsRequestAndEncoded();
        ReadWrite_Page0Cmd00_And_Cmd0A_RefusedEvenWhenAllGranted();
        ReadWrite_ReceiverTargetWrite_Refused();
        ReadWrite_LengthMismatch_Refused();
        ReadWrite_BadValues_Refused();
        ReadWrite_UnlistedLowOpcodes_Refused();
        ReadWrite_NonZeroTail_Refused();
        ReadWrite_RevokedGrant_Refused();
        ReadWrite_BootloaderAndUnknownRole_RefuseAllWrites();
        ReadWrite_ReadsStillWork();
        ReadWrite_ExtendedReadsStillNeedOptIn();
    }

    static byte[] ValidArgs(Setting s)
    {
        switch (s)
        {
            case Setting.SleepTimeout: return new byte[] { 1, 0, 60 };
            case Setting.Debounce: return new byte[] { 1, 5 };
            case Setting.PollingRate: return new byte[] { 1, 0x01 };
            case Setting.DpiStages: return new byte[] { 1, 1, 0, 0x32, 0, 0x32 };
            case Setting.LiftOff: return new byte[] { 1, 0x01 };
            default: return new byte[] { 1, 1 };
        }
    }

    static CompxRequest Write(Setting s, byte[] args)
    {
        WriteCommand w = IncaWrites.Get(s);
        return new CompxRequest(IncaCommands.TargetMouse, w.Page, w.Command, (byte)args.Length, args);
    }

    static CommandPolicy Policy(DeviceRole role, Grants g) { return CommandPolicy.ReadWrite(role, g, false); }

    static void ReadOnlyPolicy_RefusesEveryTableWrite()
    {
        CommandPolicy p = CommandPolicy.ReadOnly(true);
        foreach (WriteCommand w in IncaWrites.All)
        {
            CompxRequest r = Write(w.Setting, ValidArgs(w.Setting));
            string why;
            T.Ok(!p.Allows(r, out why), "policy: read-only refuses write " + w.Setting);
            T.Ok(why != null && why.Contains("read-only"), "policy: read-only reason for " + w.Setting + ": " + why);
            T.Ok(!p.AllowsEncoded(Compx.Encode(r), out why), "policy: read-only refuses encoded write " + w.Setting);
        }
    }

    static void ReadWrite_Ungranted_Refused()
    {
        Grants g = new Grants();
        CommandPolicy p = Policy(DeviceRole.Wired, g);
        foreach (WriteCommand w in IncaWrites.All)
        {
            CompxRequest r = Write(w.Setting, ValidArgs(w.Setting));
            string why;
            T.Ok(!p.Allows(r, out why), "policy: ungranted " + w.Setting + " refused");
            T.Ok(!p.AllowsEncoded(Compx.Encode(r), out why), "policy: ungranted encoded " + w.Setting + " refused");
        }
    }

    static void ReadWrite_Granted_AllowsRequestAndEncoded()
    {
        Grants g = new Grants();
        CommandPolicy p = Policy(DeviceRole.Wired, g);
        foreach (WriteCommand w in IncaWrites.All)
        {
            g.On.Clear();
            g.On.Add(w.Setting);
            CompxRequest r = Write(w.Setting, ValidArgs(w.Setting));
            string why;
            T.Ok(p.Allows(r, out why) && why == null, "policy: granted " + w.Setting + " allowed: " + why);
            T.Ok(p.AllowsEncoded(Compx.Encode(r), out why) && why == null, "policy: granted encoded " + w.Setting + " allowed: " + why);
            // a grant for one setting does not leak to another
            foreach (WriteCommand other in IncaWrites.All)
            {
                if (other.Setting == w.Setting) continue;
                T.Ok(!p.Allows(Write(other.Setting, ValidArgs(other.Setting)), out why), "policy: grant for " + w.Setting + " does not allow " + other.Setting);
            }
        }
    }

    static void ReadWrite_Page0Cmd00_And_Cmd0A_RefusedEvenWhenAllGranted()
    {
        Grants g = new Grants(); g.All = true;
        CommandPolicy p = Policy(DeviceRole.Wired, g);
        CompxRequest[] forbidden = new CompxRequest[]
        {
            new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x00, 1, 0xB0),       // bootloader entry
            new CompxRequest(IncaCommands.TargetReceiver, 0x00, 0x00, 1, 0xB0),    // receiver into its bootloader
            new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x0A, 2, 0x01, 0x00), // RF-ID rewrite
            new CompxRequest(IncaCommands.TargetReceiver, 0x00, 0x0A, 2, 0x01, 0x00),
            new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x0A, 6, 1, 2, 3, 4, 5, 6),
        };
        foreach (CompxRequest r in forbidden)
        {
            string why;
            T.Ok(!p.Allows(r, out why), "policy: forbidden " + r.Describe() + " refused");
            T.Ok(!p.AllowsEncoded(Compx.Encode(r), out why), "policy: forbidden encoded " + r.Describe() + " refused");
        }
    }

    static void ReadWrite_ReceiverTargetWrite_Refused()
    {
        Grants g = new Grants(); g.All = true;
        CommandPolicy p = Policy(DeviceRole.Receiver8K, g);
        foreach (WriteCommand w in IncaWrites.All)
        {
            byte[] args = ValidArgs(w.Setting);
            if (w.Setting == Setting.PollingRate) args = new byte[] { 1, 0x40 };
            CompxRequest r = new CompxRequest(IncaCommands.TargetReceiver, w.Page, w.Command, (byte)args.Length, args);
            string why;
            T.Ok(!p.Allows(r, out why), "policy: receiver-target write of " + w.Setting + " refused");
            T.Ok(why != null && why.Contains("mouse"), "policy: receiver-target reason names the mouse: " + why);
            T.Ok(!p.AllowsEncoded(Compx.Encode(r), out why), "policy: receiver-target encoded write of " + w.Setting + " refused");
        }
    }

    static void ReadWrite_LengthMismatch_Refused()
    {
        Grants g = new Grants(); g.All = true;
        CommandPolicy p = Policy(DeviceRole.Wired, g);
        WriteCommand w = IncaWrites.Get(Setting.Debounce);
        string why;
        T.Ok(!p.Allows(new CompxRequest(IncaCommands.TargetMouse, w.Page, w.Command, 3, 1, 5), out why), "policy: length 3 with 2 args refused");
        T.Ok(!p.Allows(new CompxRequest(IncaCommands.TargetMouse, w.Page, w.Command, 1, 1, 5), out why), "policy: length 1 with 2 args refused");
    }

    static void ReadWrite_BadValues_Refused()
    {
        Grants g = new Grants(); g.All = true;
        string why;
        T.Ok(!Policy(DeviceRole.Wired, g).Allows(Write(Setting.Debounce, new byte[] { 1, 16 }), out why), "policy: debounce 16 refused");
        T.Ok(!Policy(DeviceRole.Wired, g).Allows(Write(Setting.PollingRate, new byte[] { 1, 0x80 }), out why), "policy: 8K code on the cable refused");
        T.Ok(why != null && why.Contains("Wired"), "policy: reason names the role: " + why);
        T.Ok(!Policy(DeviceRole.Receiver8K, g).Allows(Write(Setting.PollingRate, new byte[] { 1, 0x08 }), out why), "policy: 125 Hz code on the 8K receiver refused");
        T.Ok(!Policy(DeviceRole.Wired, g).Allows(Write(Setting.DpiStages, new byte[] { 1, 1, 0x01, 0xA9, 0x01, 0xA9 }), out why), "policy: dpi 425 refused");
        T.Ok(!Policy(DeviceRole.Wired, g).Allows(Write(Setting.Debounce, new byte[] { 0, 5 }), out why), "policy: profile 0 refused");
        T.Ok(!Policy(DeviceRole.Wired, g).Allows(Write(Setting.Debounce, new byte[] { 6, 5 }), out why), "policy: profile 6 refused");
    }

    static void ReadWrite_UnlistedLowOpcodes_Refused()
    {
        Grants g = new Grants(); g.All = true;
        CommandPolicy p = Policy(DeviceRole.Wired, g);
        CompxRequest[] unlisted = new CompxRequest[]
        {
            new CompxRequest(IncaCommands.TargetMouse, 0x01, 0x05, 2, 1, 0),   // page 1, command 05: not on the list
            new CompxRequest(IncaCommands.TargetMouse, 0x02, 0x07, 3, 1, 0, 60), // sleep opcode on the wrong page
            new CompxRequest(IncaCommands.TargetMouse, 0x02, 0x04, 2, 1, 1),   // receiver page (LED) opcode
            new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x01, 2, 1, 1),
            new CompxRequest(IncaCommands.TargetMouse, 0x01, 0x14, 2, 1, 5),   // sensor angle write (sister firmware only)
            new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x12, 2, 1, 5),   // per-button debounce (sister firmware only)
            new CompxRequest(IncaCommands.TargetMouse, 0x00, 0x7F, 1, 1),
        };
        foreach (CompxRequest r in unlisted)
        {
            string why;
            T.Ok(!p.Allows(r, out why), "policy: unlisted " + r.Describe() + " refused");
            T.Ok(!p.AllowsEncoded(Compx.Encode(r), out why), "policy: unlisted encoded " + r.Describe() + " refused");
        }
    }

    static void ReadWrite_NonZeroTail_Refused()
    {
        Grants g = new Grants(); g.All = true;
        CommandPolicy p = Policy(DeviceRole.Wired, g);
        byte[] buf = Compx.Encode(Write(Setting.Debounce, new byte[] { 1, 5 }));
        string why;
        T.Ok(p.AllowsEncoded(buf, out why), "policy: clean buffer allowed: " + why);
        buf[40] = 0x01;
        T.Ok(!p.AllowsEncoded(buf, out why), "policy: non-zero byte after the arguments refused");
        buf = Compx.Encode(Write(Setting.Debounce, new byte[] { 1, 5 }));
        buf[1] = 0xA1;
        T.Ok(!p.AllowsEncoded(buf, out why), "policy: non-request status byte refused");
        buf = Compx.Encode(Write(Setting.Debounce, new byte[] { 1, 5 }));
        buf[4] = 60;
        T.Ok(!p.AllowsEncoded(buf, out why), "policy: absurd length byte refused");
    }

    static void ReadWrite_RevokedGrant_Refused()
    {
        Grants g = new Grants();
        g.On.Add(Setting.Debounce);
        CommandPolicy p = Policy(DeviceRole.Wired, g);
        CompxRequest r = Write(Setting.Debounce, new byte[] { 1, 5 });
        string why;
        T.Ok(p.Allows(r, out why), "policy: allowed while granted");
        g.On.Clear();
        T.Ok(!p.Allows(r, out why), "policy: refused after the grant is revoked (checked live)");
        T.Ok(!p.AllowsEncoded(Compx.Encode(r), out why), "policy: encoded refused after revoke");
    }

    static void ReadWrite_BootloaderAndUnknownRole_RefuseAllWrites()
    {
        Grants g = new Grants(); g.All = true;
        foreach (DeviceRole role in new DeviceRole[] { DeviceRole.MouseBootloader, DeviceRole.ReceiverBootloader, DeviceRole.Unknown })
        {
            CommandPolicy p = Policy(role, g);
            foreach (WriteCommand w in IncaWrites.All)
            {
                string why;
                T.Ok(!p.Allows(Write(w.Setting, ValidArgs(w.Setting)), out why), "policy: " + role + " refuses " + w.Setting);
            }
        }
    }

    static void ReadWrite_ReadsStillWork()
    {
        Grants g = new Grants();
        CommandPolicy p = Policy(DeviceRole.Wired, g);
        foreach (ReadCommand c in IncaCommands.All)
        {
            if (c.Extended) continue;
            string why;
            T.Ok(p.Allows(c.ToRequest(1), out why), "policy: read " + c.Setting + " still allowed: " + why);
            T.Ok(p.AllowsEncoded(Compx.Encode(c.ToRequest(1)), out why), "policy: encoded read " + c.Setting + " still allowed: " + why);
        }
    }

    static void ReadWrite_ExtendedReadsStillNeedOptIn()
    {
        Grants g = new Grants(); g.All = true;
        string why;
        ReadCommand ext = IncaCommands.Get(Setting.ExtSensorAngle);
        T.Ok(!Policy(DeviceRole.Wired, g).Allows(ext.ToRequest(1), out why), "policy: extended read refused without opt-in");
        T.Ok(CommandPolicy.ReadWrite(DeviceRole.Wired, g, true).Allows(ext.ToRequest(1), out why), "policy: extended read allowed with opt-in");
    }
}
