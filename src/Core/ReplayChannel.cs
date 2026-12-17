using System;
using System.Collections.Generic;
using System.Globalization;

namespace PawTune.Core
{
    // A fake device fed with captured reply payloads, so the reader and the probe run without hardware.
    // Fixture lines: "TT PP CC = payload hex" (target, page, command). "# role: <DeviceRole>" sets Role.
    // A known key replies A1 with the header echoed and len = payload length; an unknown key replies A2.
    public sealed class ReplayChannel : IFeatureChannel
    {
        readonly Dictionary<int, byte[]> replies = new Dictionary<int, byte[]>();
        readonly List<string> sent = new List<string>();
        byte[] pending;

        public DeviceRole Role = DeviceRole.Unknown;
        public List<string> Sent { get { return sent; } }

        public static ReplayChannel FromText(string text)
        {
            ReplayChannel r = new ReplayChannel();
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int n = 0; n < lines.Length; n++)
            {
                string line = lines[n].Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("#"))
                {
                    string body = line.Substring(1).Trim();
                    if (body.StartsWith("role:"))
                        r.Role = (DeviceRole)Enum.Parse(typeof(DeviceRole), body.Substring(5).Trim());
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq < 0) throw new FormatException("replay line " + (n + 1) + ": expected 'TT PP CC = payload'");
                byte[] key = ParseHex(line.Substring(0, eq), n);
                byte[] payload = ParseHex(line.Substring(eq + 1), n);
                if (key.Length != 3) throw new FormatException("replay line " + (n + 1) + ": key must be 3 bytes");
                if (payload.Length > Compx.MaxPayload) throw new FormatException("replay line " + (n + 1) + ": payload over 58 bytes");
                r.replies[Key(key[0], key[1], key[2])] = payload;
            }
            return r;
        }

        public bool SetFeature(byte[] buffer65)
        {
            if (buffer65 == null || buffer65.Length != Compx.BufferLength || buffer65[0] != 0) return false;
            pending = (byte[])buffer65.Clone();
            sent.Add(Compx.Hex(new byte[] { pending[3], pending[5], pending[6] }) + " len " + pending[4].ToString("x2"));
            return true;
        }

        public bool GetFeature(byte[] buffer65)
        {
            if (buffer65 == null || buffer65.Length != Compx.BufferLength) return false;
            if (pending == null) { buffer65[1] = Compx.StatusPending; return true; }
            buffer65[3] = pending[3];
            buffer65[5] = pending[5];
            buffer65[6] = pending[6];
            byte[] payload;
            if (replies.TryGetValue(Key(pending[3], pending[5], pending[6]), out payload))
            {
                buffer65[1] = Compx.StatusOk;
                buffer65[4] = (byte)payload.Length;
                Array.Copy(payload, 0, buffer65, 7, payload.Length);
            }
            else buffer65[1] = Compx.StatusUnsupported;
            return true;
        }

        static int Key(byte target, byte page, byte command) { return (target << 16) | (page << 8) | command; }

        static byte[] ParseHex(string s, int lineIndex)
        {
            string[] parts = s.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            byte[] b = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!byte.TryParse(parts[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b[i]))
                    throw new FormatException("replay line " + (lineIndex + 1) + ": bad hex byte '" + parts[i] + "'");
            }
            return b;
        }
    }
}
