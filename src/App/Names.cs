using System;
using System.Collections.Generic;
using System.Text;
using PawTune.Core;

namespace PawTune.App
{
    // Words the pages share: setting names and one-line summaries of apply results.
    internal static class Names
    {
        public static string Of(Setting s)
        {
            switch (s)
            {
                case Setting.PollingRate: return "Polling rate";
                case Setting.Debounce: return "Click debounce";
                case Setting.SleepTimeout: return "Sleep timeout";
                case Setting.DpiStages: return "DPI stages";
                case Setting.LiftOff: return "Lift-off distance";
                case Setting.AngleSnapping: return "Angle snapping";
                case Setting.MotionSync: return "Motion Sync";
                case Setting.RippleControl: return "Ripple control";
                case Setting.HyperMode: return "Hyper mode";
                case Setting.CompetitiveMode: return "Competitive mode";
                case Setting.ActiveProfile: return "Active profile";
                case Setting.ActiveStage: return "Active DPI stage";
                case Setting.SeparateAxes: return "Separate X/Y";
                default: return s.ToString();
            }
        }

        public static string Line(SettingValue v) { return Of(v.Setting) + ": " + v.Describe(); }

        public static string Status(ApplyStatus s)
        {
            switch (s)
            {
                case ApplyStatus.Applied: return "applied";
                case ApplyStatus.NotApplied: return "not applied";
                case ApplyStatus.RolledBack: return "rolled back";
                case ApplyStatus.RollbackFailed: return "ROLLBACK FAILED";
                case ApplyStatus.Unreadable: return "nothing written";
                case ApplyStatus.BatchRolledBack: return "undone with the batch";
                default: return "refused";
            }
        }

        // "3 applied" / "2 applied, 1 not applied: <message>" - and a colour kind for the text.
        public static string Summarize(List<ApplyResult> results, out TextKind kind)
        {
            kind = TextKind.Good;
            if (results == null || results.Count == 0) { kind = TextKind.Muted; return "Nothing to change: the mouse already matches."; }
            int ok = 0;
            StringBuilder bad = new StringBuilder();
            foreach (ApplyResult r in results)
            {
                if (r.Ok) { ok++; continue; }
                kind = r.Status == ApplyStatus.RollbackFailed ? TextKind.Danger : TextKind.Warn;
                if (bad.Length > 0) bad.Append(' ');
                bad.Append(Of(r.Setting)).Append(" - ").Append(Status(r.Status)).Append(": ").Append(r.Message ?? "").Append('.');
            }
            string head = ok + " of " + results.Count + " setting(s) applied and read back.";
            return bad.Length == 0 ? head : head + " " + bad.ToString().Replace("..", ".");
        }
    }
}
