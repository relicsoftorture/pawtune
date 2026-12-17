using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Text;
using Microsoft.Win32;

namespace PawTune.Win
{
    // Facts recorded with every probe run, because they change 8K results. Read-only; every key fails
    // soft to "unavailable: <reason>".
    public static class EnvironmentInfo
    {
        public static List<KeyValuePair<string, string>> Collect(string configPath)
        {
            List<KeyValuePair<string, string>> r = new List<KeyValuePair<string, string>>();
            List<string> chain = null;
            Add(r, "windows.build", delegate { return WindowsBuild(); });
            Add(r, "cuteos.imodLog", delegate { return ImodLauncherLog(); });
            Add(r, "cuteos.imodToolLast", delegate { return ImodToolLast(); });
            Add(r, "rawaccel.driver", delegate
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\rawaccel.sys");
                return File.Exists(p) ? "present" : "absent";
            });
            Add(r, "usb.parentChain", delegate
            {
                chain = ParentChain(configPath, 5);
                return string.Join(" <- ", chain.ToArray());
            });
            Add(r, "usb.allowPowerOff", delegate { return AllowPowerOff(chain); });
            return r;
        }

        delegate string Fact();

        static void Add(List<KeyValuePair<string, string>> r, string key, Fact f)
        {
            string v;
            try { v = f(); }
            catch (Exception e) { v = "unavailable: " + e.Message; }
            r.Add(new KeyValuePair<string, string>(key, v));
        }

        static string WindowsBuild()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                if (k == null) return "unavailable: registry key missing";
                object build = k.GetValue("CurrentBuild"), ubr = k.GetValue("UBR"), disp = k.GetValue("DisplayVersion");
                return build + "." + ubr + (disp != null ? " (" + disp + ")" : "");
            }
        }

        static string ImodLauncherLog()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"PUPPYOS\imod.log");
            if (!File.Exists(p)) return "absent";
            return "present, last written " + File.GetLastWriteTimeUtc(p).ToString("yyyy-MM-dd HH:mm") + " UTC";
        }

        // The IMOD tool's own per-user log; Check-CuteOS.ps1 reads its last "run complete" line the same way.
        static string ImodToolLast()
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"xHCI IMOD\Log.txt");
            if (!File.Exists(p)) return "absent";
            string last = null;
            foreach (string line in File.ReadAllLines(p)) if (line.IndexOf("run complete", StringComparison.OrdinalIgnoreCase) >= 0) last = line.Trim();
            return last ?? "present, no completed run logged";
        }

        static List<string> ParentChain(string interfacePath, int levels)
        {
            List<string> chain = new List<string>();
            if (string.IsNullOrEmpty(interfacePath)) throw new InvalidOperationException("no config interface");
            Native.DEVPROPKEY key = Native.DEVPKEY_Device_InstanceId;
            uint type, size = 1024;
            byte[] buf = new byte[size];
            int cr = Native.CM_Get_Device_Interface_PropertyW(interfacePath, ref key, out type, buf, ref size, 0);
            if (cr != Native.CR_SUCCESS) throw new InvalidOperationException("CM_Get_Device_Interface_Property failed (" + cr + ")");
            string id = Encoding.Unicode.GetString(buf, 0, (int)Math.Min(size, (uint)buf.Length)).TrimEnd('\0');
            chain.Add(id);
            uint node;
            if (Native.CM_Locate_DevNodeW(out node, id, 0) != Native.CR_SUCCESS) return chain;
            for (int i = 0; i < levels; i++)
            {
                uint parent;
                if (Native.CM_Get_Parent(out parent, node, 0) != Native.CR_SUCCESS) break;
                StringBuilder sb = new StringBuilder(512);
                if (Native.CM_Get_Device_IDW(parent, sb, sb.Capacity, 0) != Native.CR_SUCCESS) break;
                chain.Add(sb.ToString());
                node = parent;
            }
            return chain;
        }

        static string AllowPowerOff(List<string> chain)
        {
            if (chain == null || chain.Count == 0) return "unknown";
            Dictionary<string, string> enable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (ManagementObjectSearcher s = new ManagementObjectSearcher(@"\\.\root\WMI", "SELECT InstanceName, Enable FROM MSPower_DeviceEnable"))
            {
                foreach (ManagementBaseObject o in s.Get())
                {
                    string inst = Convert.ToString(o["InstanceName"]);
                    int us = inst.LastIndexOf('_');
                    if (us > 0) inst = inst.Substring(0, us);
                    enable[inst] = Convert.ToString(o["Enable"]);
                }
            }
            foreach (string id in chain)
            {
                if (!id.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)) continue;
                string v;
                if (enable.TryGetValue(id, out v))
                    return (v.Equals("True", StringComparison.OrdinalIgnoreCase) ? "yes (Windows may turn it off)" : "no (always on)") + " for " + id;
            }
            return "unknown";
        }
    }
}
