namespace PawTune.App
{
    internal static class Pages
    {
        public static PageBase Create(string name, UiContext x)
        {
            switch (name)
            {
                case "Device": return new DevicePage(x);
                case "Tune": return new TunePage(x);
                default: return new StubPage(x, name);
            }
        }
    }
}
