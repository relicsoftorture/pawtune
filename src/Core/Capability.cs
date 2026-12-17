// What the app may do with each setting, and how it labels it.
//   Verified     changed, read back and restored on this mouse; PawTune can also measure the effect.
//   StoredOnly   same, but software cannot measure the effect (read-back only proves it was stored).
//   Experimental coded from sister-device documentation, not yet verified on this mouse.
//   Unsupported  readable, but no write command is known.
// WriteGate is the ladder from the roadmap: nothing is writable until the user accepted the notice, a complete
// stock snapshot exists and the firmware is known; then only angle snapping (the safest toggle) can be
// self-tested; every other setting unlocks only after that passed on the same connection and firmware.
namespace PawTune.Core
{
    public enum Badge { Verified, StoredOnly, Experimental, Unsupported }

    public sealed class WriteContext
    {
        public DeviceRole Role;
        public string Firmware;
        public bool StockSaved;
        public bool Acknowledged;
    }

    public sealed class WriteDecision
    {
        public bool Allowed;
        public string Reason; // null when allowed
    }

    public static class WriteGate
    {
        public static WriteDecision Decide(Setting s, WriteContext ctx, VerifiedStore store)
        {
            if (IncaWrites.Get(s) == null) return No(s + " can be read but PawTune knows no command to change it.");
            if (IncaIds.IsBootloader(ctx.Role) || ctx.Role == DeviceRole.Unknown)
                return No("This device is in bootloader mode or not recognised. PawTune sends nothing to it.");
            if (string.IsNullOrEmpty(ctx.Firmware)) return No("The mouse firmware version could not be read, so writes stay locked.");
            if (!ctx.Acknowledged) return No("Accept the untested-writes notice first.");
            if (!ctx.StockSaved) return No("No complete stock snapshot has been saved yet. It is what lets you always go back.");
            if (s == Setting.AngleSnapping) return new WriteDecision { Allowed = true };
            if (store == null || !store.IsVerified(Setting.AngleSnapping, ctx.Role, ctx.Firmware))
                return No("Run the angle-snapping self-test on this connection first. It proves the write path before anything else is changed.");
            return new WriteDecision { Allowed = true };
        }

        static WriteDecision No(string reason) { return new WriteDecision { Allowed = false, Reason = reason }; }
    }

    public static class Capability
    {
        public static Badge BadgeOf(Setting s, WriteContext ctx, VerifiedStore store)
        {
            if (IncaWrites.Get(s) == null) return Badge.Unsupported;
            if (store != null && store.IsVerified(s, ctx.Role, ctx.Firmware))
                return EffectMeasurable(s) ? Badge.Verified : Badge.StoredOnly;
            return Badge.Experimental;
        }

        // Settings whose effect a PawTune benchmark can show: polling A/B (reports/s), the CPI check, the click test.
        // Angle snapping is not here: nothing in PawTune measures it, so it can be Stored only at best.
        public static bool EffectMeasurable(Setting s)
        {
            return s == Setting.PollingRate || s == Setting.DpiStages || s == Setting.Debounce;
        }

        public static string Explain(Badge b)
        {
            switch (b)
            {
                case Badge.Verified: return "Verified on your mouse: changed, read back and restored. PawTune can also measure its effect.";
                case Badge.StoredOnly: return "Verified on your mouse: changed, read back and restored. Software can prove it was stored, but cannot measure its effect.";
                case Badge.Experimental: return "Not yet verified on your mouse. Run its self-test before relying on it.";
                default: return "PawTune can read this but knows no way to change it.";
            }
        }
    }
}
