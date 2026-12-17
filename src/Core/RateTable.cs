// Polling-rate codes per connection. The same rate has different codes in the two families
// (1000 Hz is 0x01 in the 1K family and 0x10 in the 8K family), so writes must use the family of the
// connection they go through. 500 Hz (0x02) is shared.
// Source: docs/research/notes/lamzu-protocol-openmouse.md §2; the 8K receiver list (500-8000) follows
// LAMZU's Aurora table (CONFIRMED read; writes REPORTED on a sister 8K device, not yet on an INCA).
namespace PawTune.Core
{
    public static class RateTable
    {
        static readonly int[] OneK = new int[] { 125, 250, 500, 1000 };
        static readonly int[] EightK = new int[] { 500, 1000, 2000, 4000, 8000 };

        public static int[] HzFor(DeviceRole role)
        {
            switch (role)
            {
                case DeviceRole.Wired:
                case DeviceRole.Receiver1K: return (int[])OneK.Clone();
                case DeviceRole.Receiver8K: return (int[])EightK.Clone();
                default: return new int[0];
            }
        }

        public static bool TryCode(DeviceRole role, int hz, out byte code)
        {
            code = 0;
            if (System.Array.IndexOf(HzFor(role), hz) < 0) return false;
            bool eightK = role == DeviceRole.Receiver8K;
            switch (hz)
            {
                case 125: code = 0x08; return true;
                case 250: code = 0x04; return true;
                case 500: code = 0x02; return true;
                case 1000: code = eightK ? (byte)0x10 : (byte)0x01; return true;
                case 2000: code = 0x20; return true;
                case 4000: code = 0x40; return true;
                case 8000: code = 0x80; return true;
                default: return false;
            }
        }

        public static bool IsCode(DeviceRole role, byte code)
        {
            foreach (int hz in HzFor(role))
            {
                byte c;
                if (TryCode(role, hz, out c) && c == code) return true;
            }
            return false;
        }
    }
}
