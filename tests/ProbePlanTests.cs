using System.Collections.Generic;
using PawTune.Core;

static class ProbePlanTests
{
    public static void Run()
    {
        InterfaceNumber_ParsesMiAndCol();
        TryParseVidPid_FromPath();
        Select_ReceiverPicksMi02();
        Select_RejectsMi01VendorCollection();
        Select_CableAndReceiver_ReturnsTwoTargets();
        Select_BootloaderOnly_ReportsProblemAndNoConfig();
        Select_IgnoresOtherVendors();
        Select_UnknownLamzuPid_ReportedNotProbed();
        RoleOfDevicePath_RawInputName();
        PreferredForMouse_SkipsReceiverWhoseMouseIsSilent();
        PreferredForMouse_PrefersReceiverWhenBothAnswer();
        InterfaceToJson_HasUsageAndLengths();
    }

    static HidInterfaceInfo Iface(int vid, int pid, string suffix, int page, int usage, int featLen)
    {
        HidInterfaceInfo h = new HidInterfaceInfo();
        h.Vid = vid;
        h.Pid = pid;
        h.UsagePage = page;
        h.Usage = usage;
        h.FeatureReportLength = featLen;
        h.Path = @"\\?\hid#vid_" + vid.ToString("x4") + "&pid_" + pid.ToString("x4") + suffix + @"#8&1a2b&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";
        return h;
    }

    // The seven HID collections of the INCA (published capture, receiver and cable alike).
    static List<HidInterfaceInfo> IncaCollections(int pid)
    {
        List<HidInterfaceInfo> l = new List<HidInterfaceInfo>();
        l.Add(Iface(0x37B0, pid, "&mi_00", 0x0001, 0x0002, 0));
        l.Add(Iface(0x37B0, pid, "&mi_01&col01", 0x000C, 0x0001, 0));
        l.Add(Iface(0x37B0, pid, "&mi_01&col02", 0x0001, 0x0080, 0));
        l.Add(Iface(0x37B0, pid, "&mi_01&col03", 0x0001, 0x0006, 0));
        l.Add(Iface(0x37B0, pid, "&mi_01&col04", 0xFFA0, 0x0001, 0));
        l.Add(Iface(0x37B0, pid, "&mi_01&col05", 0xFFFF, 0x0001, 0));
        l.Add(Iface(0x37B0, pid, "&mi_02", 0xFFFF, 0x0000, 65));
        return l;
    }

    static void InterfaceNumber_ParsesMiAndCol()
    {
        string mi2 = @"\\?\hid#vid_37b0&pid_0010&mi_02#8&1a2b&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";
        T.Eq(2, HidInterfaceInfo.InterfaceNumber(mi2), "mi_02");
        T.Eq(-1, HidInterfaceInfo.CollectionNumber(mi2), "mi_02 has no col");
        string col = @"\\?\HID#VID_37B0&PID_0010&MI_01&Col04#8&2c3d&0&0003#{4d1e55b2-f16f-11cf-88cb-001111000030}";
        T.Eq(1, HidInterfaceInfo.InterfaceNumber(col), "MI_01 upper case");
        T.Eq(4, HidInterfaceInfo.CollectionNumber(col), "Col04");
        T.Eq(-1, HidInterfaceInfo.InterfaceNumber(@"\\?\hid#vid_37b0&pid_0009#7&abc"), "no mi");
        T.Eq(-1, HidInterfaceInfo.InterfaceNumber(null), "null path");
        T.Eq(-1, HidInterfaceInfo.InterfaceNumber("x&mi_"), "truncated mi");
    }

    static void TryParseVidPid_FromPath()
    {
        int vid, pid;
        T.Ok(HidInterfaceInfo.TryParseVidPid(@"\\?\HID#VID_37B0&PID_000A#7&abc&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}", out vid, out pid), "vidpid: parsed");
        T.Eq(0x37B0, vid, "vidpid: vid");
        T.Eq(0x000A, pid, "vidpid: pid");
        T.Ok(!HidInterfaceInfo.TryParseVidPid(@"\\?\hid#{abc}", out vid, out pid), "vidpid: absent");
        T.Ok(!HidInterfaceInfo.TryParseVidPid(null, out vid, out pid), "vidpid: null");
        T.Ok(!HidInterfaceInfo.TryParseVidPid("vid_37b0&pid_00", out vid, out pid), "vidpid: truncated");
    }

    static void Select_ReceiverPicksMi02()
    {
        List<ProbeTarget> t = ProbePlan.Select(IncaCollections(0x0010));
        T.Eq(1, t.Count, "rx: one target");
        if (t.Count != 1) return;
        T.Eq(DeviceRole.Receiver8K, t[0].Role, "rx: role");
        T.Ok(t[0].Config != null, "rx: config found");
        if (t[0].Config == null) return;
        T.Eq(0xFFFF, t[0].Config.UsagePage, "rx: usage page");
        T.Eq(0, t[0].Config.Usage, "rx: usage");
        T.Eq(2, HidInterfaceInfo.InterfaceNumber(t[0].Config.Path), "rx: MI_02 path");
        T.Eq(null, t[0].Problem, "rx: no problem");
    }

    static void Select_RejectsMi01VendorCollection()
    {
        List<HidInterfaceInfo> only = new List<HidInterfaceInfo>();
        only.Add(Iface(0x37B0, 0x0010, "&mi_01&col05", 0xFFFF, 0x0001, 0));
        only.Add(Iface(0x37B0, 0x0010, "&mi_01&col04", 0xFFA0, 0x0001, 0));
        only.Add(Iface(0x37B0, 0x0010, "&mi_02", 0xFFFF, 0x0000, 0)); // right usage, no 65-byte feature report
        List<ProbeTarget> t = ProbePlan.Select(only);
        T.Eq(1, t.Count, "mi01: one target");
        if (t.Count != 1) return;
        T.Eq(null, t[0].Config, "mi01: never chosen");
        T.Ok(t[0].Problem != null && t[0].Problem.Contains("not found"), "mi01: problem says not found");
    }

    static void Select_CableAndReceiver_ReturnsTwoTargets()
    {
        List<HidInterfaceInfo> all = IncaCollections(0x0010);
        all.AddRange(IncaCollections(0x0009));
        List<ProbeTarget> t = ProbePlan.Select(all);
        T.Eq(2, t.Count, "both: two targets");
        if (t.Count != 2) return;
        T.Eq(DeviceRole.Wired, t[0].Role, "both: wired first");
        T.Eq(DeviceRole.Receiver8K, t[1].Role, "both: receiver second");
        T.Ok(t[0].Config != null && t[0].Config.Path.Contains("pid_0009"), "both: wired path is the cable's");
        T.Ok(t[1].Config != null && t[1].Config.Path.Contains("pid_0010"), "both: receiver path is the receiver's");
    }

    static void Select_BootloaderOnly_ReportsProblemAndNoConfig()
    {
        List<HidInterfaceInfo> bl = new List<HidInterfaceInfo>();
        bl.Add(Iface(0x37B0, 0x000A, "", 0xFFFF, 0x0000, 65));
        List<ProbeTarget> t = ProbePlan.Select(bl);
        T.Eq(1, t.Count, "bootloader: one target");
        if (t.Count != 1) return;
        T.Eq(DeviceRole.MouseBootloader, t[0].Role, "bootloader: role");
        T.Eq(null, t[0].Config, "bootloader: no config, nothing sent");
        T.Ok(t[0].Problem != null && t[0].Problem.Contains("official updater"), "bootloader: problem text");

        List<HidInterfaceInfo> rbl = new List<HidInterfaceInfo>();
        rbl.Add(Iface(0x37B0, 0x0002, "", 0xFFFF, 0x0000, 65));
        List<ProbeTarget> t2 = ProbePlan.Select(rbl);
        T.Ok(t2.Count == 1 && t2[0].Config == null && t2[0].Role == DeviceRole.ReceiverBootloader, "receiver bootloader: no config");
    }

    static void Select_IgnoresOtherVendors()
    {
        List<HidInterfaceInfo> other = new List<HidInterfaceInfo>();
        other.Add(Iface(0x046D, 0x0010, "&mi_02", 0xFFFF, 0x0000, 65));
        T.Eq(0, ProbePlan.Select(other).Count, "other vendor ignored");
        T.Eq(0, ProbePlan.Select(new List<HidInterfaceInfo>()).Count, "empty input");
    }

    static void Select_UnknownLamzuPid_ReportedNotProbed()
    {
        List<HidInterfaceInfo> unk = new List<HidInterfaceInfo>();
        unk.Add(Iface(0x37B0, 0x0042, "&mi_02", 0xFFFF, 0x0000, 65));
        List<ProbeTarget> t = ProbePlan.Select(unk);
        T.Eq(1, t.Count, "unknown pid: listed");
        if (t.Count != 1) return;
        T.Eq(DeviceRole.Unknown, t[0].Role, "unknown pid: role");
        T.Eq(null, t[0].Config, "unknown pid: not probed");
        T.Ok(t[0].Problem != null && t[0].Problem.Contains("sends nothing"), "unknown pid: problem text");
    }

    static void RoleOfDevicePath_RawInputName()
    {
        T.Eq(DeviceRole.Wired, ProbePlan.RoleOfDevicePath(@"\\?\HID#VID_37B0&PID_0009&MI_00#7&1b2c&0&0000#{378de44c-56ef-11d1-bc8c-00a0c91405dd}"), "rawinput: wired");
        T.Eq(DeviceRole.Receiver8K, ProbePlan.RoleOfDevicePath(@"\\?\HID#VID_37B0&PID_0010&MI_00#8&aa&0&0000#{378de44c-56ef-11d1-bc8c-00a0c91405dd}"), "rawinput: receiver");
        T.Eq(DeviceRole.Unknown, ProbePlan.RoleOfDevicePath(null), "rawinput: null");
        T.Eq(DeviceRole.Unknown, ProbePlan.RoleOfDevicePath(@"\\?\HID#VID_046D&PID_C539#x"), "rawinput: other vendor");
    }

    static IncaSnapshot Snap(DeviceRole role, bool mouseRead)
    {
        IncaSnapshot s = new IncaSnapshot();
        s.Role = role;
        FieldReading f = new FieldReading();
        f.Setting = Setting.MouseFirmware;
        if (mouseRead) { f.RawHex = "00 00 00 13 00 09"; f.Value = "0.0.0.19 (PID 0x0009)"; }
        else f.Error = "mouse not answering";
        s.Fields.Add(f);
        return s;
    }

    static void PreferredForMouse_SkipsReceiverWhoseMouseIsSilent()
    {
        List<IncaSnapshot> l = new List<IncaSnapshot>();
        l.Add(Snap(DeviceRole.Wired, true));
        l.Add(Snap(DeviceRole.Receiver8K, false));
        T.Eq(DeviceRole.Wired, ProbePlan.PreferredForMouse(l).Role, "preferred: cable when receiver's mouse is silent");
        List<IncaSnapshot> none = new List<IncaSnapshot>();
        none.Add(Snap(DeviceRole.Wired, false));
        none.Add(Snap(DeviceRole.Receiver8K, false));
        T.Eq(DeviceRole.Receiver8K, ProbePlan.PreferredForMouse(none).Role, "preferred: receiver when nobody answers");
        T.Eq(null, ProbePlan.PreferredForMouse(new List<IncaSnapshot>()), "preferred: empty");
    }

    static void PreferredForMouse_PrefersReceiverWhenBothAnswer()
    {
        List<IncaSnapshot> l = new List<IncaSnapshot>();
        l.Add(Snap(DeviceRole.Wired, true));
        l.Add(Snap(DeviceRole.Receiver8K, true));
        T.Eq(DeviceRole.Receiver8K, ProbePlan.PreferredForMouse(l).Role, "preferred: receiver (wireless priority)");
    }

    static void InterfaceToJson_HasUsageAndLengths()
    {
        string j = Iface(0x37B0, 0x0010, "&mi_02", 0xFFFF, 0x0000, 65).ToJson();
        T.Ok(j.Contains("\"usagePage\":\"0xffff\"") && j.Contains("\"featureReportLength\":65") && j.Contains("\"pid\":\"0x0010\""), "iface json: " + j);
    }
}
