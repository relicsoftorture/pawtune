namespace PawTune.App
{
    internal static class Pages
    {
        public static PageBase Create(string name, UiContext x)
        {
            switch (name)
            {
                case "Latency": return new LatencyPage(x);
                case "Device": return new DevicePage(x);
                case "Tune": return new TunePage(x);
                case "Profiles": return new ProfilesPage(x);
                case "Benchmark": return new BenchPage(x);
                case "Diagnostics": return new DiagnosticsPage(x);
                case "Safety": return new SafetyPage(x);
                case "Lab": return new LabPage(x);
                default: return new StubPage(x, name);
            }
        }
    }
}
