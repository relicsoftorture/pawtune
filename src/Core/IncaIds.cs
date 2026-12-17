// USB identities of the LAMZU INCA family (vendor id 0x37B0).
// 0x0009 / 0x0010 confirmed on hardware; 0x000F and the bootloader ids come from LAMZU's Aurora device table.
namespace PawTune.Core
{
    public enum DeviceRole { Wired, Receiver8K, Receiver1K, MouseBootloader, ReceiverBootloader, Unknown }

    public static class IncaIds
    {
        public const int Vid = 0x37B0;
        public const int PidWired = 0x0009;
        public const int PidReceiver8K = 0x0010;
        public const int PidReceiver1K = 0x000F;
        public const int PidMouseBootloader = 0x000A;
        public const int PidReceiverBootloader = 0x0002;

        public static DeviceRole RoleOf(int vid, int pid)
        {
            if (vid != Vid) return DeviceRole.Unknown;
            switch (pid)
            {
                case PidWired: return DeviceRole.Wired;
                case PidReceiver8K: return DeviceRole.Receiver8K;
                case PidReceiver1K: return DeviceRole.Receiver1K;
                case PidMouseBootloader: return DeviceRole.MouseBootloader;
                case PidReceiverBootloader: return DeviceRole.ReceiverBootloader;
                default: return DeviceRole.Unknown;
            }
        }

        public static bool IsBootloader(DeviceRole r)
        {
            return r == DeviceRole.MouseBootloader || r == DeviceRole.ReceiverBootloader;
        }

        public static bool IsReceiver(DeviceRole r)
        {
            return r == DeviceRole.Receiver8K || r == DeviceRole.Receiver1K;
        }
    }
}
