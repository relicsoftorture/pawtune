using System;
using System.Collections.Generic;
using System.Threading;
using PawTune.Core;
using PawTune.Win;

namespace PawTune.App
{
    // The capture side of a benchmark. Live mode opens PawTune's own capture window (it runs on its own
    // thread, so the main window stays responsive); demo mode returns synthetic data from the real analyzers' point of view.
    internal sealed class BenchHost : IBenchHost
    {
        readonly UiContext x;
        readonly Action<string> progress;
        int seed = 1;
        public volatile bool Stop;

        public BenchHost(UiContext x, Action<string> progress) { this.x = x; this.progress = progress; }

        public bool Cancelled { get { return Stop; } }

        public void Progress(string text) { x.Runner.Post(delegate { progress(text); }); }

        public void Settle(int ms) { Thread.Sleep(x.Demo ? Math.Min(ms, 150) : ms); }

        public RawCapture Capture(int seconds)
        {
            if (x.Demo)
            {
                Thread.Sleep(250);
                return SyntheticCapture.Polling(x.DemoHz(), Math.Min(seconds, 2), 0.04, seed++);
            }
            return RawInputCapture.Run(seconds, "VID_37B0", "PawTune: polling test",
                "Click here, then keep moving the INCA in circles. Keep this window in front.");
        }
    }

    // One-off captures for the single-purpose tests.
    internal static class Captures
    {
        public static RawCapture Noise(UiContext x, int seconds)
        {
            if (x.Demo) { Thread.Sleep(300); return SyntheticCapture.Still(seconds); }
            return RawInputCapture.Run(seconds, "VID_37B0", "PawTune: stationary noise",
                "Take your hand off the INCA and don't touch the desk. Keep this window in front.");
        }

        public static RawCapture Swipe(UiContext x, double mm, int dpi, int seconds)
        {
            if (x.Demo) { Thread.Sleep(300); return SyntheticCapture.Swipe(mm, dpi, 0.8); }
            return RawInputCapture.Run(seconds, "VID_37B0", "PawTune: CPI check",
                "Click here, then swipe the INCA " + mm.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                + " mm in a straight line sideways and stop. Once only.");
        }

        public static RawCapture Flicks(UiContext x, int seconds)
        {
            if (x.Demo) { Thread.Sleep(300); return SyntheticCapture.Flicks(6, 8); }
            return RawInputCapture.Run(seconds, "VID_37B0", "PawTune: flick tail",
                "Click here, then flick the INCA left and right, stopping hard each time, with a pause between flicks.");
        }

        // Two phases of the Speed consistency test: several swipes at one speed each, 300 ms apart (well over
        // the 50 ms gap SpeedConsistency splits swipes on).
        public static RawCapture SpeedSlow(UiContext x, int seconds)
        {
            if (x.Demo) { Thread.Sleep(300); return SyntheticCapture.Swipes(5, 1000, 50, 300); }
            return RawInputCapture.Run(seconds, "VID_37B0", "PawTune: speed consistency (slow)",
                "Click here, then swipe the INCA slowly, at least 5 times, pausing briefly between each swipe.");
        }

        public static RawCapture SpeedFast(UiContext x, int seconds)
        {
            if (x.Demo) { Thread.Sleep(300); return SyntheticCapture.Swipes(5, 1000, 200, 300); }
            return RawInputCapture.Run(seconds, "VID_37B0", "PawTune: speed consistency (fast)",
                "Click here, then swipe the INCA quickly, at least 5 times, the same way as before.");
        }

        public static RawCapture Clicks(UiContext x, int seconds)
        {
            if (x.Demo) { Thread.Sleep(300); return SyntheticCapture.Clicks(16, 55, 90); }
            return RawInputCapture.Run(seconds, "VID_37B0", "PawTune: click test",
                "Click here, then tap each button about 20 times, quickly and evenly.");
        }
    }

    // Environment facts shown on Diagnostics and stored with every run, because they change 8K results.
    internal static class EnvFacts
    {
        // Worker-thread call: may take a second (registry and WMI reads).
        public static List<KeyValuePair<string, string>> Collect(UiContext x)
        {
            List<KeyValuePair<string, string>> facts;
            if (x.Demo)
            {
                facts = new List<KeyValuePair<string, string>>();
                facts.Add(new KeyValuePair<string, string>("windows.build", "demo: not collected"));
                facts.Add(new KeyValuePair<string, string>("cuteos.imodLog", "demo: not collected"));
                facts.Add(new KeyValuePair<string, string>("cuteos.imodToolLast", "demo: not collected"));
                facts.Add(new KeyValuePair<string, string>("rawaccel.driver", "demo: not collected"));
                facts.Add(new KeyValuePair<string, string>("usb.parentChain", "demo: not collected"));
                facts.Add(new KeyValuePair<string, string>("usb.allowPowerOff", "demo: not collected"));
            }
            else
            {
                string path = x.C.Current != null && x.C.Current.Config != null ? x.C.Current.Config.Path : null;
                facts = EnvironmentInfo.Collect(path);
            }
            x.Facts = facts;
            return facts;
        }

        public static string Label(string key)
        {
            switch (key)
            {
                case "windows.build": return "Windows build";
                case "cuteos.imodLog": return "CuteOS IMOD launcher log";
                case "cuteos.imodToolLast": return "xHCI IMOD tool, last run";
                case "rawaccel.driver": return "Raw Accel driver";
                case "usb.parentChain": return "USB path (device, then its hubs)";
                case "usb.allowPowerOff": return "Windows may power the port off";
                default: return key;
            }
        }
    }
}
