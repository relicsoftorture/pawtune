using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using PawTune.Core;

namespace PawTune.Win
{
    // Lists HID collections of one vendor. Paths of other vendors are skipped before any handle is
    // opened. Bootloader and unrecognised PIDs are identified from the path alone and never opened.
    // Known INCA collections are opened with access 0 (query only; no reports are exchanged).
    public static class HidEnumerator
    {
        public static List<HidInterfaceInfo> Enumerate(int vid)
        {
            List<HidInterfaceInfo> result = new List<HidInterfaceInfo>();
            Guid hid;
            Native.HidD_GetHidGuid(out hid);
            IntPtr set = Native.SetupDiGetClassDevsW(ref hid, IntPtr.Zero, IntPtr.Zero, Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == Native.InvalidSet) return result;
            try
            {
                Native.SP_DEVICE_INTERFACE_DATA d = new Native.SP_DEVICE_INTERFACE_DATA();
                d.cbSize = (uint)Marshal.SizeOf(typeof(Native.SP_DEVICE_INTERFACE_DATA));
                for (uint i = 0; i < 4096 && Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref d); i++)
                {
                    string path = DevicePath(set, ref d);
                    int pathVid, pathPid;
                    if (path == null || !HidInterfaceInfo.TryParseVidPid(path, out pathVid, out pathPid) || pathVid != vid) continue;
                    HidInterfaceInfo info = new HidInterfaceInfo();
                    info.Path = path;
                    info.Vid = pathVid;
                    info.Pid = pathPid;
                    DeviceRole role = IncaIds.RoleOf(pathVid, pathPid);
                    if (role != DeviceRole.Unknown && !IncaIds.IsBootloader(role)) Query(info);
                    result.Add(info);
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return result;
        }

        static string DevicePath(IntPtr set, ref Native.SP_DEVICE_INTERFACE_DATA d)
        {
            uint size;
            Native.SetupDiGetDeviceInterfaceDetailW(set, ref d, IntPtr.Zero, 0, out size, IntPtr.Zero);
            if (size == 0 || size > 65536) return null;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                // SP_DEVICE_INTERFACE_DETAIL_DATA_W.cbSize: 8 on x64, 6 on x86 (DWORD + one WCHAR, packed).
                Marshal.WriteInt32(buf, IntPtr.Size == 8 ? 8 : 6);
                if (!Native.SetupDiGetDeviceInterfaceDetailW(set, ref d, buf, size, out size, IntPtr.Zero)) return null;
                return Marshal.PtrToStringUni(new IntPtr(buf.ToInt64() + 4));
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static void Query(HidInterfaceInfo info)
        {
            using (SafeFileHandle h = Native.Open(info.Path, 0))
            {
                if (h.IsInvalid) return;
                Native.HIDD_ATTRIBUTES a = new Native.HIDD_ATTRIBUTES();
                a.Size = Marshal.SizeOf(typeof(Native.HIDD_ATTRIBUTES));
                if (Native.HidD_GetAttributes(h, ref a)) { info.Vid = a.VendorID; info.Pid = a.ProductID; }
                IntPtr pre;
                if (Native.HidD_GetPreparsedData(h, out pre))
                {
                    try
                    {
                        Native.HIDP_CAPS caps;
                        if (Native.HidP_GetCaps(pre, out caps) == Native.HIDP_STATUS_SUCCESS)
                        {
                            info.UsagePage = caps.UsagePage;
                            info.Usage = caps.Usage;
                            info.FeatureReportLength = caps.FeatureReportByteLength;
                            info.InputReportLength = caps.InputReportByteLength;
                        }
                    }
                    finally { Native.HidD_FreePreparsedData(pre); }
                }
                byte[] name = new byte[256];
                if (Native.HidD_GetProductString(h, name, name.Length))
                {
                    string s = Encoding.Unicode.GetString(name);
                    int z = s.IndexOf('\0');
                    info.Product = z >= 0 ? s.Substring(0, z) : s;
                }
            }
        }
    }
}
