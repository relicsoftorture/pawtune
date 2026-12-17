using System.Collections.Generic;
using PawTune.Core;

namespace PawTune.Win
{
    // Finds the INCA's vendor config interfaces through Windows and opens them. Detection only enumerates:
    // nothing is opened or sent until the app connects or reads info.
    public sealed class WinDeviceProvider : IDeviceProvider
    {
        public List<DeviceEntry> Detect()
        {
            List<DeviceEntry> list = new List<DeviceEntry>();
            foreach (ProbeTarget t in ProbePlan.Select(HidEnumerator.Enumerate(IncaIds.Vid)))
            {
                DeviceEntry e = new DeviceEntry();
                e.Role = t.Role;
                e.Title = DeviceEntry.TitleFor(t.Role);
                e.Config = t.Config;
                e.Problem = t.Problem;
                e.Usable = t.Problem == null && t.Config != null;
                list.Add(e);
            }
            return list;
        }

        public IFeatureChannel Open(DeviceEntry e, CommandPolicy policy)
        {
            return HidFeatureChannel.Open(e.Config, policy);
        }
    }
}
