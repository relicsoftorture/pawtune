// Offline look at a firmware file the user downloaded: hash, size, format, entropy per 4 KiB block, ARM Cortex-M
// vector tables, short version-like strings, USB id hints, and a plain reading of what that means for patching.
// Pure analysis of bytes: no device, no network, no writing. The report holds no folder names and no file
// content beyond a few short strings, so the user can send it without sending the file.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PawTune.Core
{
    public sealed class FwBlock
    {
        public long Offset;
        public int Length;
        public double Entropy;
        public bool Erased, Zeroed;
    }

    public sealed class FwVectorTable
    {
        public long Offset, Address;
        public uint Sp, Reset, MinPointer, MaxPointer;
        public int Handlers;
    }

    public sealed class FwReport
    {
        public string Name, Sha256, Format;
        public long Size, ImageSpan, OccupiedBytes, BaseAddress;
        public int HexChecksumErrors, HexMalformedLines;
        public double Entropy, HighEntropyShare, ErasedShare;
        public readonly List<FwBlock> Blocks = new List<FwBlock>();
        public readonly List<FwVectorTable> Vectors = new List<FwVectorTable>();
        public readonly List<string> Notes = new List<string>();
        public readonly List<string> Versions = new List<string>();
        public readonly List<string> Keywords = new List<string>();
        public readonly List<string> UsbHints = new List<string>();
        public readonly List<string> Reading = new List<string>();

        public string ToText() { return ToText(false); }

        public string ToText(bool listBlocks)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("FwInspect report");
            sb.AppendLine("================");
            sb.AppendLine("File: " + Name);
            sb.AppendLine("Size: " + Size.ToString("N0", CultureInfo.InvariantCulture) + " bytes");
            sb.AppendLine("SHA-256: " + Sha256);
            sb.AppendLine("Format: " + Format);
            foreach (string n in Notes) sb.AppendLine("  " + n);
            if (Blocks.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Entropy: " + Entropy.ToString("0.00", CultureInfo.InvariantCulture) + " bits per byte over the whole file ("
                    + Blocks.Count + " blocks of " + FwInspector.BlockSize + " bytes). Erased blocks: " + Pct(ErasedShare)
                    + ". Of the other blocks of 256 bytes or more, high-entropy (7.5 or more): " + Pct(HighEntropyShare) + ".");
                sb.AppendLine("Map, one character per block: _ erased (all FF), o all zero, . below 2, : below 4, - below 6, + below 7, * below 7.5, # 7.5 or more");
                StringBuilder row = new StringBuilder();
                int lines = 0;
                for (int i = 0; i < Blocks.Count; i++)
                {
                    row.Append(Glyph(Blocks[i]));
                    if (row.Length == 64 || i == Blocks.Count - 1)
                    {
                        if (lines < 24) sb.AppendLine("  " + row);
                        else if (lines == 24) sb.AppendLine("  ... (map cut after 24 lines)");
                        lines++;
                        row.Length = 0;
                    }
                }
                if (listBlocks)
                    foreach (FwBlock b in Blocks)
                        sb.AppendLine("  block at 0x" + b.Offset.ToString("X") + ": " + b.Entropy.ToString("0.00", CultureInfo.InvariantCulture) + (b.Erased ? " erased" : b.Zeroed ? " zero" : ""));
            }
            sb.AppendLine();
            if (Vectors.Count == 0) sb.AppendLine("Cortex-M vector tables: none found.");
            else
            {
                sb.AppendLine("Cortex-M vector tables found: " + Vectors.Count);
                foreach (FwVectorTable v in Vectors)
                    sb.AppendLine("  offset 0x" + v.Offset.ToString("X") + " (address 0x" + v.Address.ToString("X8") + "): stack pointer 0x" + v.Sp.ToString("X8")
                        + ", reset handler 0x" + v.Reset.ToString("X8") + ", " + v.Handlers + " handlers pointing into 0x" + v.MinPointer.ToString("X8") + " to 0x" + v.MaxPointer.ToString("X8"));
            }
            Section(sb, "USB ids (little-endian, as in a device descriptor)", UsbHints, "none found.");
            Section(sb, "Version-like strings", Versions, "none found.");
            Section(sb, "Strings with a keyword (lamzu, inca, paw3950, compx, bootloader, dfu...)", Keywords, "none found.");
            sb.AppendLine();
            sb.AppendLine("Reading (INFERRED, from the numbers above):");
            foreach (string r in Reading) sb.AppendLine("  - " + r);
            sb.AppendLine();
            sb.AppendLine("Made offline by FwInspect. Nothing was sent anywhere. This report contains no folder names and no file content beyond the short strings above.");
            return sb.ToString();
        }

        static void Section(StringBuilder sb, string title, List<string> items, string none)
        {
            if (items.Count == 0) { sb.AppendLine(title + ": " + none); return; }
            sb.AppendLine(title + ":");
            foreach (string s in items) sb.AppendLine("  " + s);
        }

        static string Pct(double share) { return (share * 100).ToString("0", CultureInfo.InvariantCulture) + "%"; }

        static char Glyph(FwBlock b)
        {
            if (b.Erased) return '_';
            if (b.Zeroed) return 'o';
            if (b.Entropy < 2) return '.';
            if (b.Entropy < 4) return ':';
            if (b.Entropy < 6) return '-';
            if (b.Entropy < 7) return '+';
            if (b.Entropy < 7.5) return '*';
            return '#';
        }
    }

    // A structural comparison of two reports: same bytes or not, and roughly how they differ (size, format, vector
    // table count, entropy). It never diffs bytes against each other and never names an offset to change: that
    // would be the first step toward locating a patch target, which this project does not do.
    public sealed class FwCompareReport
    {
        public string NameA, NameB;
        public bool SameHash;
        public long SizeA, SizeB;
        public string FormatA, FormatB;
        public int VectorsA, VectorsB;
        public double EntropyA, EntropyB;
        public readonly List<string> Notes = new List<string>();

        public string ToText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("FwInspect comparison");
            sb.AppendLine("====================");
            sb.AppendLine("A: " + NameA + " (" + SizeA.ToString("N0", CultureInfo.InvariantCulture) + " bytes, " + FormatA + ")");
            sb.AppendLine("B: " + NameB + " (" + SizeB.ToString("N0", CultureInfo.InvariantCulture) + " bytes, " + FormatB + ")");
            if (SameHash) sb.AppendLine("These two files are identical (same SHA-256).");
            foreach (string n in Notes) sb.AppendLine("  " + n);
            sb.AppendLine();
            sb.AppendLine("This only compares sizes, formats, entropy and vector-table counts. It does not diff bytes or point at anything to patch.");
            return sb.ToString();
        }
    }

    public static class FwInspector
    {
        public const int BlockSize = 4096;
        public const int MaxStrings = 20;
        public const int MaxStringLength = 60;
        public const long MaxFlatImage = 64L * 1024 * 1024;
        const double HighEntropy = 7.5;

        static readonly string[] KeywordList = { "lamzu", "inca", "paw3950", "pixart", "nordic", "nrf52", "compx", "bootloader", "dfu", "softdevice" };
        static readonly Regex VersionRx = new Regex(@"(?<![\d.])\d{1,3}(\.\d{1,3}){2,3}(?![\d.])", RegexOptions.Compiled);
        static readonly ushort[] KnownPids = { IncaIds.PidWired, IncaIds.PidReceiver8K, 0x000F, 0x000A, 0x0002 };

        public static string Sha256Hex(byte[] data)
        {
            using (SHA256 h = SHA256.Create())
            {
                byte[] d = h.ComputeHash(data ?? new byte[0]);
                StringBuilder sb = new StringBuilder();
                foreach (byte b in d) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        // Shannon entropy in bits per byte, rounded to 12 places so exact cases (zeros, uniform bytes) come out exact.
        public static double Entropy(byte[] d, int off, int len)
        {
            if (d == null || len <= 0) return 0.0;
            int[] count = new int[256];
            for (int i = 0; i < len; i++) count[d[off + i]]++;
            double h = 0;
            for (int v = 0; v < 256; v++)
            {
                if (count[v] == 0) continue;
                double p = (double)count[v] / len;
                h -= p * (Math.Log(p) / Math.Log(2));
            }
            return Math.Round(h, 12) + 0.0;
        }

        public static FwReport Analyze(string name, byte[] data)
        {
            if (data == null) data = new byte[0];
            FwReport r = new FwReport();
            r.Name = BaseName(name);
            r.Size = data.Length;
            r.Sha256 = Sha256Hex(data);
            if (data.Length == 0)
            {
                r.Format = "Empty";
                r.Reading.Add("There is nothing to analyse: the file is empty.");
                return r;
            }

            byte[] image = data;
            bool container = false;
            string kind = Container(data, r);
            if (kind != null) { r.Format = kind; container = true; }
            else
            {
                byte[] flat;
                if (TryHex(data, r, out flat)) { r.Format = "Intel HEX"; image = flat; }
                else if (LooksLikeText(data)) r.Format = "Text (not Intel HEX)";
                else r.Format = "Raw binary";
            }

            r.Entropy = Entropy(image, 0, image.Length);
            Blocks(image, r);
            FindVectors(image, r);
            FindUsb(image, r);
            FindStrings(image, r);
            Reason(r, container);
            return r;
        }

        public static FwCompareReport Compare(FwReport a, FwReport b)
        {
            FwCompareReport c = new FwCompareReport();
            c.NameA = a.Name; c.NameB = b.Name;
            c.SizeA = a.Size; c.SizeB = b.Size;
            c.FormatA = a.Format; c.FormatB = b.Format;
            c.VectorsA = a.Vectors.Count; c.VectorsB = b.Vectors.Count;
            c.EntropyA = a.Entropy; c.EntropyB = b.Entropy;
            c.SameHash = a.Sha256 == b.Sha256;
            if (c.SameHash) return c;
            if (a.Format != b.Format) c.Notes.Add("format changed from " + a.Format + " to " + b.Format + ".");
            if (a.Size != b.Size) c.Notes.Add("size changed by " + (b.Size - a.Size) + " bytes (from " + a.Size.ToString("N0", CultureInfo.InvariantCulture) + " to " + b.Size.ToString("N0", CultureInfo.InvariantCulture) + ").");
            if (a.Vectors.Count != b.Vectors.Count)
                c.Notes.Add("vector table count changed from " + a.Vectors.Count + " to " + b.Vectors.Count + ": the entry layout may differ.");
            if (Math.Abs(a.Entropy - b.Entropy) >= 0.3)
                c.Notes.Add("overall entropy changed from " + a.Entropy.ToString("0.00", CultureInfo.InvariantCulture) + " to " + b.Entropy.ToString("0.00", CultureInfo.InvariantCulture) + " bits/byte.");
            if (c.Notes.Count == 0) c.Notes.Add("different bytes, but same size, format, vector-table count and about the same entropy.");
            return c;
        }

        static string BaseName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "(unnamed)";
            string n = name.Replace('\\', '/');
            int i = n.LastIndexOf('/');
            return i >= 0 ? n.Substring(i + 1) : n;
        }

        // ---- format ----

        static string Container(byte[] d, FwReport r)
        {
            if (d.Length >= 4 && d[0] == 0x50 && d[1] == 0x4B && ((d[2] == 3 && d[3] == 4) || (d[2] == 5 && d[3] == 6)))
            {
                ZipEntries(d, r);
                return "ZIP archive";
            }
            if (d.Length >= 2 && d[0] == 0x1F && d[1] == 0x8B) return "gzip";
            if (d.Length >= 6 && d[0] == (byte)'7' && d[1] == (byte)'z' && d[2] == 0xBC && d[3] == 0xAF && d[4] == 0x27 && d[5] == 0x1C) return "7-Zip archive";
            if (d.Length >= 4 && d[0] == (byte)'R' && d[1] == (byte)'a' && d[2] == (byte)'r' && d[3] == (byte)'!') return "RAR archive";
            if (d.Length >= 4 && d[0] == 0x7F && d[1] == (byte)'E' && d[2] == (byte)'L' && d[3] == (byte)'F') return "ELF file";
            if (d.Length >= 0x40 && d[0] == (byte)'M' && d[1] == (byte)'Z')
            {
                long pe = (long)d[0x3C] | ((long)d[0x3D] << 8) | ((long)d[0x3E] << 16) | ((long)d[0x3F] << 24);
                if (pe > 0 && pe + 4 <= d.Length && d[pe] == (byte)'P' && d[pe + 1] == (byte)'E' && d[pe + 2] == 0 && d[pe + 3] == 0) return "Windows program (PE)";
                if (pe > 0 && pe + 2 <= d.Length && d[pe] == (byte)'P' && d[pe + 1] == (byte)'E') return "Windows program (PE)";
            }
            return null;
        }

        // Entry names from the local file headers only; nothing is decompressed.
        static void ZipEntries(byte[] d, FwReport r)
        {
            int pos = 0, shown = 0;
            bool nordic = false;
            while (pos + 30 <= d.Length && d[pos] == 0x50 && d[pos + 1] == 0x4B && d[pos + 2] == 3 && d[pos + 3] == 4)
            {
                int flags = d[pos + 6] | (d[pos + 7] << 8);
                int method = d[pos + 8] | (d[pos + 9] << 8);
                long comp = (long)d[pos + 18] | ((long)d[pos + 19] << 8) | ((long)d[pos + 20] << 16) | ((long)d[pos + 21] << 24);
                int nameLen = d[pos + 26] | (d[pos + 27] << 8), extraLen = d[pos + 28] | (d[pos + 29] << 8);
                if (pos + 30 + nameLen > d.Length) break;
                string name = Encoding.ASCII.GetString(d, pos + 30, nameLen);
                if (name.Length > 0 && shown < 20)
                {
                    r.Notes.Add("archive entry: " + BaseName(name) + " (" + (method == 0 ? "stored" : method == 8 ? "deflated" : "method " + method) + ", " + comp + " bytes)");
                    shown++;
                }
                if (name.EndsWith("manifest.json", StringComparison.OrdinalIgnoreCase)) nordic = true;
                if ((flags & 8) != 0) break;   // sizes follow the data: cannot step over it without decompressing
                long next = pos + 30L + nameLen + extraLen + comp;
                if (next <= pos || next > d.Length) break;
                pos = (int)next;
            }
            if (nordic) r.Notes.Add("A manifest.json is present: this may be a Nordic DFU update package.");
        }

        static bool LooksLikeText(byte[] d)
        {
            int printable = 0;
            int n = Math.Min(d.Length, 4096);
            for (int i = 0; i < n; i++)
                if ((d[i] >= 0x20 && d[i] < 0x7F) || d[i] == 9 || d[i] == 10 || d[i] == 13) printable++;
            return n > 0 && printable >= n * 95 / 100;
        }

        // ---- Intel HEX ----

        static bool TryHex(byte[] data, FwReport r, out byte[] image)
        {
            image = null;
            int first = 0;
            while (first < data.Length && (data[first] == ' ' || data[first] == '\t' || data[first] == '\r' || data[first] == '\n')) first++;
            if (first >= data.Length || data[first] != (byte)':') return false;
            string text = Encoding.ASCII.GetString(data);
            string[] lines = text.Split('\n');
            List<KeyValuePair<long, byte[]>> segs = new List<KeyValuePair<long, byte[]>>();
            long ext = 0;
            bool eof = false, any = false;
            long entry = -1;
            int checksumErrors = 0, malformed = 0;
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                byte[] rec = HexLine(line);
                if (rec == null || rec.Length < 5 || rec.Length != 5 + rec[0]) { malformed++; continue; }
                int sum = 0;
                for (int i = 0; i < rec.Length; i++) sum += rec[i];
                if ((sum & 0xFF) != 0) checksumErrors++;
                any = true;
                int len = rec[0], addr = (rec[1] << 8) | rec[2], type = rec[3];
                byte[] body = new byte[len];
                Array.Copy(rec, 4, body, 0, len);
                if (type == 0) segs.Add(new KeyValuePair<long, byte[]>(ext + addr, body));
                else if (type == 1) eof = true;
                else if (type == 2 && len == 2) ext = (long)((body[0] << 8) | body[1]) << 4;
                else if (type == 4 && len == 2) ext = (long)((body[0] << 8) | body[1]) << 16;
                else if (type == 5 && len == 4) entry = ((long)body[0] << 24) | ((long)body[1] << 16) | ((long)body[2] << 8) | body[3];
            }
            if (!any) return false;
            r.HexChecksumErrors = checksumErrors;
            r.HexMalformedLines = malformed;
            if (segs.Count == 0) { image = new byte[0]; r.Notes.Add("The file holds no data records."); return true; }

            long lo = long.MaxValue, hi = 0, occupied = 0;
            foreach (KeyValuePair<long, byte[]> s in segs)
            {
                lo = Math.Min(lo, s.Key);
                hi = Math.Max(hi, s.Key + s.Value.Length);
                occupied += s.Value.Length;
            }
            r.BaseAddress = lo;
            r.ImageSpan = hi - lo;
            r.OccupiedBytes = occupied;
            r.Notes.Add("Addresses 0x" + lo.ToString("X8") + " to 0x" + (hi - 1).ToString("X8") + ": " + r.ImageSpan + " bytes spanned, " + occupied + " bytes present, "
                + segs.Count + " data records.");
            if (entry >= 0) r.Notes.Add("Entry point record: 0x" + entry.ToString("X8") + ".");
            if (!eof) r.Notes.Add("No end-of-file record: the file may be cut short.");
            if (malformed > 0) r.Notes.Add(malformed + " line(s) could not be read as records.");

            if (r.ImageSpan <= MaxFlatImage)
            {
                image = new byte[r.ImageSpan];
                for (int i = 0; i < image.Length; i++) image[i] = 0xFF;
                foreach (KeyValuePair<long, byte[]> s in segs) Array.Copy(s.Value, 0, image, s.Key - lo, s.Value.Length);
            }
            else
            {
                r.Notes.Add("The address span is larger than " + (MaxFlatImage / (1024 * 1024)) + " MiB, so only the records themselves were analysed, joined in file order.");
                List<byte> joined = new List<byte>();
                foreach (KeyValuePair<long, byte[]> s in segs) joined.AddRange(s.Value);
                image = joined.ToArray();
            }
            return true;
        }

        static byte[] HexLine(string line)
        {
            if (line.Length < 11 || line[0] != ':' || (line.Length - 1) % 2 != 0) return null;
            byte[] b = new byte[(line.Length - 1) / 2];
            for (int i = 0; i < b.Length; i++)
            {
                int hi = Nibble(line[1 + 2 * i]), lo = Nibble(line[2 + 2 * i]);
                if (hi < 0 || lo < 0) return null;
                b[i] = (byte)((hi << 4) | lo);
            }
            return b;
        }

        static int Nibble(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        // ---- entropy blocks ----

        static void Blocks(byte[] image, FwReport r)
        {
            int erased = 0, eligible = 0, eligibleErased = 0, high = 0;
            for (int off = 0; off < image.Length; off += BlockSize)
            {
                int len = Math.Min(BlockSize, image.Length - off);
                FwBlock b = new FwBlock();
                b.Offset = off;
                b.Length = len;
                bool ff = true, zero = true;
                for (int i = 0; i < len; i++)
                {
                    if (image[off + i] != 0xFF) ff = false;
                    if (image[off + i] != 0x00) zero = false;
                }
                b.Erased = ff;
                b.Zeroed = zero;
                b.Entropy = Entropy(image, off, len);
                r.Blocks.Add(b);
                if (ff) erased++;
                if (len >= 256)
                {
                    eligible++;
                    if (ff) eligibleErased++;
                    else if (b.Entropy >= HighEntropy) high++;
                }
            }
            r.ErasedShare = r.Blocks.Count == 0 ? 0 : (double)erased / r.Blocks.Count;
            int denom = eligible - eligibleErased;
            r.HighEntropyShare = denom <= 0 ? 0 : (double)high / denom;
        }

        // ---- ARM Cortex-M vector tables ----

        static uint U32(byte[] d, int o) { return (uint)(d[o] | (d[o + 1] << 8) | (d[o + 2] << 16) | (d[o + 3] << 24)); }

        static bool ThumbPointer(uint v) { return (v & 1) == 1 && v < 0x20000000; }

        static void FindVectors(byte[] d, FwReport r)
        {
            for (int o = 0; o + 64 <= d.Length && r.Vectors.Count < 8; o += 4)
            {
                uint sp = U32(d, o);
                if (sp < 0x20000000 || sp >= 0x40000000 || (sp & 3) != 0) continue;
                uint reset = U32(d, o + 4);
                if (!ThumbPointer(reset) || !ThumbPointer(U32(d, o + 8)) || !ThumbPointer(U32(d, o + 12))) continue;
                int handlers = 0;
                uint min = uint.MaxValue, max = 0;
                bool ok = true;
                for (int i = 1; i <= 15 && ok; i++)
                {
                    uint v = U32(d, o + 4 * i);
                    if (v == 0) continue;
                    if (!ThumbPointer(v)) { ok = false; break; }
                    handlers++;
                    if (v < min) min = v;
                    if (v > max) max = v;
                }
                if (!ok || handlers < 6 || max - min > 0x400000) continue;
                FwVectorTable t = new FwVectorTable();
                t.Offset = o;
                t.Address = r.BaseAddress + o;
                t.Sp = sp;
                t.Reset = reset;
                t.Handlers = handlers;
                t.MinPointer = min;
                t.MaxPointer = max;
                r.Vectors.Add(t);
                o += 60;   // never report overlapping tables
            }
        }

        // ---- USB ids ----

        static void FindUsb(byte[] d, FwReport r)
        {
            for (int i = 0; i + 4 <= d.Length && r.UsbHints.Count < 8; i++)
            {
                if (d[i] != (byte)(IncaIds.Vid & 0xFF) || d[i + 1] != (byte)(IncaIds.Vid >> 8)) continue;
                int pid = d[i + 2] | (d[i + 3] << 8);
                foreach (ushort known in KnownPids)
                    if (pid == known)
                    {
                        long at = r.BaseAddress + i;
                        r.UsbHints.Add("VID 0x" + IncaIds.Vid.ToString("X4") + " with PID 0x" + pid.ToString("X4") + " at offset 0x" + i.ToString("X")
                            + (r.BaseAddress != 0 ? " (address 0x" + at.ToString("X8") + ")" : ""));
                        break;
                    }
            }
        }

        // ---- strings ----

        static void FindStrings(byte[] d, FwReport r)
        {
            int i = 0;
            while (i < d.Length && (r.Versions.Count < MaxStrings || r.Keywords.Count < MaxStrings))
            {
                if (d[i] < 0x20 || d[i] > 0x7E) { i++; continue; }
                int start = i;
                while (i < d.Length && d[i] >= 0x20 && d[i] <= 0x7E) i++;
                if (i - start < 6) continue;
                string run = Encoding.ASCII.GetString(d, start, i - start);
                if (r.Versions.Count < MaxStrings)
                {
                    Match m = VersionRx.Match(run);
                    if (m.Success) AddUnique(r.Versions, Around(run, m.Index, m.Length));
                }
                if (r.Keywords.Count < MaxStrings)
                {
                    string lower = run.ToLowerInvariant();
                    foreach (string k in KeywordList)
                    {
                        int at = lower.IndexOf(k, StringComparison.Ordinal);
                        if (at >= 0) { AddUnique(r.Keywords, Around(run, at, k.Length)); break; }
                    }
                }
            }
        }

        static string Around(string run, int index, int length)
        {
            int start = Math.Max(0, index - 24);
            int len = Math.Min(MaxStringLength, run.Length - start);
            if (index + length - start > len) { start = Math.Max(0, index + length - MaxStringLength); len = Math.Min(MaxStringLength, run.Length - start); }
            return run.Substring(start, len);
        }

        static void AddUnique(List<string> l, string s) { if (!l.Contains(s) && l.Count < MaxStrings) l.Add(s); }

        // ---- reading ----

        static void Reason(FwReport r, bool container)
        {
            switch (r.Format)
            {
                case "ZIP archive":
                case "7-Zip archive":
                case "RAR archive":
                case "gzip":
                    r.Reading.Add("This is an archive, not a firmware image. Extract it, then run this tool on the files inside.");
                    break;
                case "Windows program (PE)":
                    r.Reading.Add("This is a Windows program (an updater, most likely), not a firmware image. This tool never runs it. A firmware image may be embedded in it: a Cortex-M vector table above, at an offset inside the file, would show one.");
                    break;
                case "ELF file":
                    r.Reading.Add("This is an ELF file, not a raw image. ELF files can carry symbol names, which makes them easier to read than a raw image.");
                    break;
            }
            if (r.HexChecksumErrors > 0)
                r.Reading.Add(r.HexChecksumErrors + " record(s) failed their checksum: the file is damaged or was edited, so do not rely on it.");

            if (!container)
            {
                if (r.HighEntropyShare >= 0.6)
                    r.Reading.Add("Most of the file (" + (r.HighEntropyShare * 100).ToString("0", CultureInfo.InvariantCulture)
                        + "% of its blocks) looks encrypted or compressed, so it cannot be patched as it is: a patch needs the vendor's packaging understood first (M6 gate 1).");
                else if (r.Vectors.Count > 0)
                    r.Reading.Add("A Cortex-M vector table is at offset 0x" + r.Vectors[0].Offset.ToString("X") + " and the data around it has ordinary code-like entropy: the image looks plain, not encrypted. That makes the format question (M6 gate 1) answerable for this file.");
                else
                    r.Reading.Add("No Cortex-M vector table was found and the file is not mostly encrypted-looking: it may be wrapped in a header, hold another CPU's code, or be a delta or a data file.");
            }
            r.Reading.Add("Reading a file does not meet the flashing gates by itself. A patch would also need to target the exact image hash (the SHA-256 above), the bootloader protocol learned from LAMZU's own updater, a successful stock re-flash with that updater on your unit, and your explicit acceptance of the brick risk. Nothing here flashes anything.");
        }
    }
}
