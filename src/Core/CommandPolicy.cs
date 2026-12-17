// Gatekeeper for every request PawTune sends. Reads pass only on an exact match of the read allow-list.
// Writes pass only through a ReadWrite policy, and only for settings its IWriteGrants grants *at the moment
// of the request*, to the mouse (never the receiver), on an opcode in IncaWrites, with validated arguments.
// ReadOnly policies (the Probe, info reads) refuse every write.
namespace PawTune.Core
{
    // Decides, per request, whether writes to a setting are currently unlocked (see WriteGate).
    public interface IWriteGrants { bool IsGranted(Setting s); }

    public sealed class CommandPolicy
    {
        public const int MaxProfile = 5;
        readonly bool allowExtended;
        readonly System.Collections.Generic.List<Setting> confirmedExtended = new System.Collections.Generic.List<Setting>();
        DeviceRole role = DeviceRole.Unknown;
        IWriteGrants grants;

        CommandPolicy(bool allowExtended) { this.allowExtended = allowExtended; }

        public static CommandPolicy ReadOnly(bool allowExtended) { return new CommandPolicy(allowExtended); }

        // Reads as ReadOnly(allowExtended); writes only for settings `grants` grants when the request is checked.
        public static CommandPolicy ReadWrite(DeviceRole role, IWriteGrants grants, bool allowExtended)
        {
            if (grants == null) throw new System.ArgumentNullException("grants");
            CommandPolicy p = new CommandPolicy(allowExtended);
            p.role = role;
            p.grants = grants;
            return p;
        }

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
            if (r.Command < 0x80) return AllowsWrite(r.Target, r.Page, r.Command, r.Length, r.Args, r.Describe(), out reason);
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

        // Transport-level gate (spec section 3): checks the exact 65-byte buffer about to go on the wire.
        // Report ID 0, request status 0, an allow-listed target/page/command/length, the entry's exact
        // arguments (profile 1..5 where scoped), and zeros after them.
        public bool AllowsEncoded(byte[] buffer65, out string reason)
        {
            if (buffer65 == null || buffer65.Length != Compx.BufferLength) { reason = "buffer is not 65 bytes"; return false; }
            if (buffer65[0] != 0) { reason = "report ID is not 0"; return false; }
            if (buffer65[1] != Compx.StatusRequest || buffer65[2] != 0) { reason = "not a request header"; return false; }
            byte target = buffer65[3], length = buffer65[4], page = buffer65[5], command = buffer65[6];
            if (command < 0x80)
            {
                string desc = "t" + target.ToString("x2") + " p" + page.ToString("x2") + " c" + command.ToString("x2");
                if (length > Compx.MaxPayload) { reason = desc + " has an impossible length " + length; return false; }
                byte[] wargs = new byte[length];
                System.Array.Copy(buffer65, 7, wargs, 0, length);
                for (int i = 7 + length; i < buffer65.Length; i++)
                    if (buffer65[i] != 0) { reason = desc + " has data after its arguments"; return false; }
                return AllowsWrite(target, page, command, length, wargs, desc, out reason);
            }
            foreach (ReadCommand c in IncaCommands.All)
            {
                if (c.Target != target || c.Page != page || c.Command != command || c.Length != length) continue;
                int n = (c.ProfileScoped ? 1 : 0) + c.ExtraArgs.Length;
                byte[] args = new byte[n];
                System.Array.Copy(buffer65, 7, args, 0, n);
                if (!ArgsMatch(c, args)) continue;
                bool tailZero = true;
                for (int i = 7 + n; i < buffer65.Length; i++) if (buffer65[i] != 0) { tailZero = false; break; }
                if (!tailZero) continue;
                if (c.Extended && !allowExtended && !confirmedExtended.Contains(c.Setting)) { reason = "extended read " + c.Setting + " not enabled"; return false; }
                reason = null;
                return true;
            }
            reason = "buffer t" + target.ToString("x2") + " p" + page.ToString("x2") + " c" + command.ToString("x2") + " is not on the allow-list";
            return false;
        }

        bool AllowsWrite(byte target, byte page, byte command, byte length, byte[] args, string desc, out string reason)
        {
            if (grants == null) { reason = "write opcode " + desc + " (this policy is read-only)"; return false; }
            if (target != IncaCommands.TargetMouse) { reason = "write " + desc + " refused: writes only go to the mouse, never the receiver"; return false; }
            WriteCommand w = IncaWrites.Find(page, command);
            if (w == null) { reason = "write " + desc + " is not on the write allow-list"; return false; }
            if (!grants.IsGranted(w.Setting)) { reason = "writes to " + w.Setting + " are not unlocked"; return false; }
            if (length != args.Length) { reason = "write " + desc + " declares length " + length + " but carries " + args.Length + " bytes"; return false; }
            string why;
            if (!IncaWrites.Validate(role, w.Setting, args, out why)) { reason = "write " + desc + " refused: " + why; return false; }
            reason = null;
            return true;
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
