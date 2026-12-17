// CompX page/command framing used by the LAMZU INCA configuration channel (interface MI_02,
// usage page 0xFFFF, feature report id 0). Wire facts: docs/research/notes/lamzu-protocol-openmouse.md §2.
//
// Windows feature buffer (65 bytes):
//   [0]      report id (0)
//   [1]      status (0x00 in requests)
//   [2]      reserved (0)
//   [3]      target  (0x00 receiver, 0x02 mouse)
//   [4]      length
//   [5]      page
//   [6]      command (reads have bit 7 set)
//   [7..64]  arguments / payload (max 58 bytes). No checksum.
using System;
using System.Text;

namespace PawTune.Core
{
    public sealed class CompxRequest
    {
        public readonly byte Target, Page, Command, Length;
        public readonly byte[] Args;

        public CompxRequest(byte target, byte page, byte command, byte length, params byte[] args)
        {
            Target = target; Page = page; Command = command; Length = length;
            Args = args == null ? new byte[0] : (byte[])args.Clone();
        }

        public string Describe()
        {
            return string.Format("t{0:x2} p{1:x2} c{2:x2}", Target, Page, Command);
        }
    }

    public enum ReplyKind { Ok, Pending, Busy, Unsupported, LinkDown, Other }

    public sealed class CompxReply
    {
        public ReplyKind Kind;
        public byte Status, Target, Length, Page, Command;
        public byte[] Payload;
    }

    public static class Compx
    {
        public const int BufferLength = 65;
        public const int MaxPayload = 58;
        public const byte StatusRequest = 0x00;
        public const byte StatusPending = 0xA0;
        public const byte StatusOk = 0xA1;
        public const byte StatusUnsupported = 0xA2;
        public const byte StatusBusy = 0xA3;      // "busy" (OpenMouse) / "unknown command" (Glorious RE): retried
        public const byte StatusLinkDown = 0xA4;  // receiver lost the mouse; transient

        public static byte[] Encode(CompxRequest r)
        {
            if (r == null) throw new ArgumentNullException("r");
            byte[] b = new byte[BufferLength];
            b[1] = StatusRequest;
            b[3] = r.Target;
            b[4] = r.Length;
            b[5] = r.Page;
            b[6] = r.Command;
            Array.Copy(r.Args, 0, b, 7, Math.Min(r.Args.Length, MaxPayload));
            return b;
        }

        public static CompxReply Parse(byte[] buffer)
        {
            if (buffer == null || buffer.Length != BufferLength)
                throw new ArgumentException("A CompX feature buffer must be exactly " + BufferLength + " bytes.", "buffer");
            CompxReply r = new CompxReply();
            r.Status = buffer[1];
            r.Target = buffer[3];
            r.Length = buffer[4];
            r.Page = buffer[5];
            r.Command = buffer[6];
            r.Kind = KindOf(r.Status);
            int n = Math.Min((int)r.Length, MaxPayload);
            r.Payload = new byte[n];
            Array.Copy(buffer, 7, r.Payload, 0, n);
            return r;
        }

        public static bool Answers(CompxReply reply, CompxRequest r)
        {
            return reply != null && r != null && reply.Kind == ReplyKind.Ok && reply.Page == r.Page && reply.Command == r.Command;
        }

        public static string Hex(byte[] b)
        {
            if (b == null) return "";
            StringBuilder sb = new StringBuilder(b.Length * 3);
            for (int i = 0; i < b.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(b[i].ToString("x2"));
            }
            return sb.ToString();
        }

        // Inverse of Hex: "01 40" -> { 0x01, 0x40 }. Throws FormatException on a bad byte.
        public static byte[] FromHex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return new byte[0];
            string[] parts = hex.Split(new char[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            byte[] b = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 2 || !byte.TryParse(parts[i], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out b[i]))
                    throw new System.FormatException("bad hex byte '" + parts[i] + "'");
            }
            return b;
        }

        static ReplyKind KindOf(byte status)
        {
            switch (status)
            {
                case StatusOk: return ReplyKind.Ok;
                case StatusPending: return ReplyKind.Pending;
                case StatusUnsupported: return ReplyKind.Unsupported;
                case StatusBusy: return ReplyKind.Busy;
                case StatusLinkDown: return ReplyKind.LinkDown;
                default: return ReplyKind.Other;
            }
        }
    }
}
