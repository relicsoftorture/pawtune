using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    // A wired and a wireless INCA that exist only in memory: for --demo, screenshots and tests.
    public sealed class SimulatedProvider : IDeviceProvider
    {
        readonly Dictionary<DeviceRole, SimulatedInca> sims = new Dictionary<DeviceRole, SimulatedInca>();
        readonly HashSet<DeviceRole> unplugged = new HashSet<DeviceRole>();

        public SimulatedProvider()
        {
            sims[DeviceRole.Wired] = new SimulatedInca(DeviceRole.Wired);
            sims[DeviceRole.Receiver8K] = new SimulatedInca(DeviceRole.Receiver8K);
        }

        public SimulatedInca Sim(DeviceRole role)
        {
            SimulatedInca s;
            if (!sims.TryGetValue(role, out s)) throw new ArgumentException("no simulated " + role);
            return s;
        }

        public void Unplug(DeviceRole role) { unplugged.Add(role); }
        public void Plug(DeviceRole role) { unplugged.Remove(role); }

        public List<DeviceEntry> Detect()
        {
            List<DeviceEntry> list = new List<DeviceEntry>();
            foreach (DeviceRole role in new DeviceRole[] { DeviceRole.Wired, DeviceRole.Receiver8K })
            {
                if (unplugged.Contains(role)) continue;
                DeviceEntry e = new DeviceEntry();
                e.Role = role;
                e.Title = DeviceEntry.TitleFor(role);
                e.Usable = true;
                HidInterfaceInfo h = new HidInterfaceInfo();
                h.Path = "simulated:" + role;
                h.Product = "INCA (simulated)";
                h.Vid = IncaIds.Vid;
                h.Pid = role == DeviceRole.Wired ? IncaIds.PidWired : IncaIds.PidReceiver8K;
                h.UsagePage = 0xFFFF;
                h.FeatureReportLength = 65;
                e.Config = h;
                list.Add(e);
            }
            return list;
        }

        public IFeatureChannel Open(DeviceEntry e, CommandPolicy policy)
        {
            if (unplugged.Contains(e.Role)) throw new InvalidOperationException(e.Role + " is not plugged in");
            return Sim(e.Role);
        }
    }
}
