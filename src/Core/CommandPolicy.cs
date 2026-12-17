// Gatekeeper for every request PawTune sends. In M1 only exact matches of the read allow-list pass.
namespace PawTune.Core
{
    public sealed class CommandPolicy
    {
        public const int MaxProfile = 5;
        readonly bool allowExtended;
        readonly System.Collections.Generic.List<Setting> confirmedExtended = new System.Collections.Generic.List<Setting>();

        CommandPolicy(bool allowExtended) { this.allowExtended = allowExtended; }

        public static CommandPolicy ReadOnly(bool allowExtended) { return new CommandPolicy(allowExtended); }

        // Read-only, plus only the extended reads the user confirmed one by one.
        public static CommandPolicy ReadOnlyWith(System.Collections.Generic.IEnumerable<Setting> confirmedExtended)
        {
            CommandPolicy p = new CommandPolicy(false);
            if (confirmedExtended != null) p.confirmedExtended.AddRange(confirmedExtended);
            return p;
        }

        public bool Allows(CompxRequest r, out string reason)
        {
            if (r == null) { reason = "no request"; return false; }
            if (r.Command < 0x80) { reason = "write opcode " + r.Describe() + " (PawTune M1 is read-only)"; return false; }
            foreach (ReadCommand c in IncaCommands.All)
            {
                if (c.Target != r.Target || c.Page != r.Page || c.Command != r.Command || c.Length != r.Length) continue;
                if (!ArgsMatch(c, r.Args)) continue;
                if (c.Extended && !allowExtended && !confirmedExtended.Contains(c.Setting)) { reason = "extended read " + c.Setting + " not enabled"; return false; }
                reason = null;
                return true;
            }
            reason = r.Describe() + " is not on the allow-list";
            return false;
        }

        static bool ArgsMatch(ReadCommand c, byte[] args)
        {
            int offset = c.ProfileScoped ? 1 : 0;
            if (args.Length != offset + c.ExtraArgs.Length) return false;
            if (c.ProfileScoped && (args[0] < 1 || args[0] > MaxProfile)) return false;
            for (int i = 0; i < c.ExtraArgs.Length; i++)
                if (args[offset + i] != c.ExtraArgs[i]) return false;
            return true;
        }
    }
}
