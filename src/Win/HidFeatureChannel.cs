using System;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;
using PawTune.Core;

namespace PawTune.Win
{
    // The CompX feature-report channel on the INCA's vendor config collection (MI_02, 0xFFFF/0x0000).
    // Opened shared, so LAMZU's own software keeps working. Use only through CompxClient, which
    // enforces CommandPolicy; this class itself refuses anything but the 65-byte config collection
    // of a known, non-bootloader INCA product ID.
    public sealed class HidFeatureChannel : IFeatureChannel, IDisposable
    {
        readonly SafeFileHandle handle;

        HidFeatureChannel(SafeFileHandle handle) { this.handle = handle; }

        public static HidFeatureChannel Open(HidInterfaceInfo info)
        {
            if (info == null) throw new ArgumentNullException("info");
            DeviceRole role = IncaIds.RoleOf(info.Vid, info.Pid);
            if (role == DeviceRole.Unknown || IncaIds.IsBootloader(role))
                throw new InvalidOperationException("Refusing to open " + role + " device " + info.Vid.ToString("X4") + ":" + info.Pid.ToString("X4") + ".");
            if (info.FeatureReportLength != Compx.BufferLength || !ProbePlan.IsConfig(info))
                throw new InvalidOperationException("Not the INCA config collection (needs usage page 0xFFFF, usage 0, 65-byte feature report).");
            SafeFileHandle h = Native.Open(info.Path, Native.GENERIC_READ | Native.GENERIC_WRITE);
            if (h.IsInvalid)
            {
                int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                h.Dispose();
                throw new Win32Exception(err, "Could not open the INCA config interface: " + new Win32Exception(err).Message);
            }
            return new HidFeatureChannel(h);
        }

        public bool SetFeature(byte[] buffer65)
        {
            if (buffer65 == null || buffer65.Length != Compx.BufferLength) return false;
            return Native.HidD_SetFeature(handle, buffer65, buffer65.Length);
        }

        public bool GetFeature(byte[] buffer65)
        {
            if (buffer65 == null || buffer65.Length != Compx.BufferLength) return false;
            buffer65[0] = 0; // report ID 0
            return Native.HidD_GetFeature(handle, buffer65, buffer65.Length);
        }

        public void Dispose() { handle.Dispose(); }
    }
}
