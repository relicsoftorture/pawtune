namespace PawTune.App
{
    internal static class Pages
    {
        public static PageBase Create(string name, UiContext x)
        {
            switch (name)
            {
                default: return new StubPage(x, name);
            }
        }
    }
}
