// Probe of the four "sister-firmware" commands (six reads) that exist on LAMZU's sister CompX mice and have never
// been answered by an INCA. The user authorised exactly these reads, one at a time, each confirmed in the app.
// Each probe reads every setting, sends the one read, reads every setting again and compares: a read that
// changed anything is reported and locks probing for the session. Nothing here can send a write opcode:
// the client it is given carries CommandPolicy.ReadOnlyWith([setting]).
using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    public enum ProbeOutcome
    {
        Answered,          // status A1: the command exists on this firmware
        Unsupported,       // status A2: it does not
        NoAnswer,          // pending, busy (A3) or link down (A4) to the end
        ChangedSomething,  // the read was answered, and a setting PawTune reads is not what it was
        NotConfirmed,      // the read was answered, but the settings could not be read again to check
        Refused            // nothing was sent
    }

    public sealed class ProbeResult
    {
        public Setting Setting;
        public ProbeOutcome Outcome;
        public string Status;    // "A1", "A2", "A3", "A4" or null when nothing was sent
        public string Payload;   // raw reply bytes as hex, or null
        public string Message;   // plain meaning, for the screen
        public readonly List<string> Changed = new List<string>();

        public static ProbeResult Refusal(Setting s, string message)
        {
            ProbeResult r = new ProbeResult();
            r.Setting = s;
            r.Outcome = ProbeOutcome.Refused;
            r.Message = message;
            return r;
        }
    }

    public static class ExtendedProbe
    {
        public static readonly Setting[] Commands =
        {
            Setting.ExtSensorAngle, Setting.ExtLightning, Setting.ExtDebounceLeft,
            Setting.ExtDebounceRight, Setting.ExtDebounceMiddle, Setting.ExtWheelGuard
        };

        public static bool IsProbeable(Setting s) { return Array.IndexOf(Commands, s) >= 0; }

        public static string Name(Setting s)
        {
            switch (s)
            {
                case Setting.ExtSensorAngle: return "Sensor angle tune (0x94)";
                case Setting.ExtLightning: return "Lightning trigger (0x98)";
                case Setting.ExtDebounceLeft: return "Left button debounce (0x92)";
                case Setting.ExtDebounceRight: return "Right button debounce (0x92)";
                case Setting.ExtDebounceMiddle: return "Middle button debounce (0x92)";
                case Setting.ExtWheelGuard: return "Wheel guard (0x99)";
                default: return s.ToString();
            }
        }

        // What the sister firmware's own name suggests. A guess (INFERRED): nothing says the INCA has them.
        public static string Guess(Setting s)
        {
            switch (s)
            {
                case Setting.ExtSensorAngle: return "an angle setting separate from angle snapping";
                case Setting.ExtLightning: return "a click-trigger option";
                case Setting.ExtDebounceLeft:
                case Setting.ExtDebounceRight:
                case Setting.ExtDebounceMiddle: return "debounce per button instead of one value";
                case Setting.ExtWheelGuard: return "a scroll-wheel filter";
                default: return "";
            }
        }

        // `client` must carry a read-only policy that allows `s` (CommandPolicy.ReadOnlyWith). Sends the baseline
        // reads, the one extended read, and the reads again. Never throws for a device problem.
        public static ProbeResult Run(CompxClient client, DeviceRole role, Setting s)
        {
            if (!IsProbeable(s)) return ProbeResult.Refusal(s, ExtendedProbeText.NotOneOfTheSix(s));
            IncaSnapshot before = IncaReader.ReadAll(client, role, false);
            List<string> unread = new List<string>();
            foreach (FieldReading f in before.Fields) if (f.RawHex == null) unread.Add(f.Setting.ToString());
            if (unread.Count > 0)
                return ProbeResult.Refusal(s, "Could not read all settings first (" + string.Join(", ", unread.ToArray())
                    + "), so a change caused by the probe could not be detected. Wake the mouse by moving it and try again. Nothing was sent.");

            byte profile = 1;
            FieldReading prof = before.Get(Setting.ActiveProfile);
            if (prof != null && prof.RawHex != null)
            {
                int decoded = IncaDecode.ActiveProfile(Compx.FromHex(prof.RawHex));
                if (decoded >= 1 && decoded <= CommandPolicy.MaxProfile) profile = (byte)decoded;
            }

            ProbeResult r = new ProbeResult();
            r.Setting = s;
            string name = Name(s);
            try
            {
                byte[] payload = client.Request(IncaCommands.Get(s).ToRequest(profile));
                r.Outcome = ProbeOutcome.Answered;
                r.Status = "A1";
                r.Payload = Compx.Hex(payload);
                r.Message = name + ": the mouse answered (status A1) with " + payload.Length + " byte" + (payload.Length == 1 ? "" : "s")
                    + ": " + r.Payload + ". PawTune does not know what these bytes mean on the INCA yet, so it only shows them.";
            }
            catch (CompxException e)
            {
                switch (e.Kind)
                {
                    case CompxErrorKind.Unsupported:
                        r.Outcome = ProbeOutcome.Unsupported;
                        r.Status = "A2";
                        r.Message = name + ": the mouse answered \"not supported\" (status A2). This firmware does not support this command.";
                        break;
                    case CompxErrorKind.NoAnswer:
                        r.Outcome = ProbeOutcome.NoAnswer;
                        if (e.LastStatus == ReplyKind.LinkDown)
                        {
                            r.Status = "A4";
                            r.Message = name + ": no answer. The receiver reports the link is down (status A4): the mouse is asleep, off or out of range.";
                        }
                        else if (e.LastStatus == ReplyKind.Busy)
                        {
                            r.Status = "A3";
                            r.Message = name + ": no answer. Status A3 on every poll: the mouse is busy, or this firmware does not know the command.";
                        }
                        else r.Message = name + ": no answer (the mouse may be asleep or out of range).";
                        break;
                    default:
                        r.Outcome = ProbeOutcome.NoAnswer;
                        r.Message = name + ": " + e.Message;
                        break;
                }
            }

            IncaSnapshot after = IncaReader.ReadAll(client, role, false);
            foreach (string line in SnapshotDiff.Changed(before, after, false)) r.Changed.Add(line);
            if (r.Changed.Count > 0)
            {
                r.Outcome = ProbeOutcome.ChangedSomething;
                r.Message = name + ": after this read, " + string.Join("; ", r.Changed.ToArray())
                    + ". A read should never change anything. Probing is locked for this run of PawTune. Open Safety and use Restore stock to put the mouse back.";
                return r;
            }
            List<Setting> unverified = SnapshotDiff.Unverified(before, after, false);
            if (unverified.Count > 0)
            {
                string names = JoinSettings(unverified);
                if (r.Outcome == ProbeOutcome.Answered)
                {
                    r.Outcome = ProbeOutcome.NotConfirmed;
                    r.Message += " But " + names + " could not be read afterwards, so \"nothing else changed\" is not confirmed. Probing is locked for this run of PawTune; open Safety and compare with Restore stock.";
                }
                else r.Message += " (" + names + " could not be read afterwards.)";
                return r;
            }
            r.Message += " Every other setting read back unchanged.";
            return r;
        }

        static string JoinSettings(List<Setting> l)
        {
            string[] a = new string[l.Count];
            for (int i = 0; i < a.Length; i++) a[i] = l[i].ToString();
            return string.Join(", ", a);
        }

        // Probing stops for the session after these outcomes.
        public static bool LocksProbing(ProbeOutcome o) { return o == ProbeOutcome.ChangedSomething || o == ProbeOutcome.NotConfirmed; }
    }

    static class ExtendedProbeText
    {
        public static string NotOneOfTheSix(Setting s) { return s + " is not one of the six sister-mouse reads. Nothing was sent."; }
    }
}
