using System;
using System.Collections.Generic;
using System.Text;
using PawTune.Core;

// FwInspect's analysis, on synthetic inputs only. No LAMZU file is ever used in a test.
static class FwInspectTests
{
    public static void Run()
    {
        Sha256_KnownAnswer();
        Entropy_Extremes();
        Empty_File_IsSaidToBeEmpty();
        Blocks_AreFourKiB_AndErasedBlocksAreCounted();
        RandomData_ReadsAsEncryptedOrCompressed_NotPatchable();
        VectorTable_InARawBinary_IsFound_WithItsOffset();
        VectorTable_NotFoundInRandomOrZeroData();
        VectorTable_RejectsEvenPointersAndWildPointers();
        IntelHex_IsParsed_WithBaseAddressAndGaps();
        IntelHex_BadChecksum_IsCounted();
        IntelHex_VectorTableOffsetsAreAbsoluteAddresses();
        Containers_AreNamed_AndNotTreatedAsFirmware();
        Zip_EntryNamesAreListed_WithoutDecompressing();
        Strings_VersionsAndKeywords_AreReported_ShortAndFew();
        UsbHint_VidFollowedByAKnownPid();
        Report_HoldsNoPathAndStaysSmall();
        Reading_PlainImage_StillNamesTheUnmetGates();
        Compare_IdenticalFiles_SaysSo();
        Compare_DifferentVersions_NamesSizeAndVectorChanges();
        Compare_FormatChange_IsNamed();
    }

    static byte[] Bytes(params byte[] b) { return b; }

    static byte[] Filler(int n, byte seed)
    {
        // low-entropy, code-like: a short repeating pattern
        byte[] d = new byte[n];
        for (int i = 0; i < n; i++) d[i] = (byte)(seed + (i % 7) * 3);
        return d;
    }

    static void PutU32(byte[] d, int off, uint v)
    {
        d[off] = (byte)v; d[off + 1] = (byte)(v >> 8); d[off + 2] = (byte)(v >> 16); d[off + 3] = (byte)(v >> 24);
    }

    // A Cortex-M vector table: stack pointer, then handlers (odd = Thumb), reserved slots zero.
    static byte[] Table(uint sp, uint baseAddr)
    {
        byte[] t = new byte[16 * 4];
        PutU32(t, 0, sp);
        uint[] h = { 0x101, 0x201, 0x301, 0x401, 0x501, 0x601, 0, 0, 0, 0, 0x701, 0x801, 0, 0x901, 0xA01 };
        for (int i = 0; i < h.Length; i++) PutU32(t, 4 + 4 * i, h[i] == 0 ? 0 : baseAddr + h[i]);
        return t;
    }

    static string HexRecord(int type, int addr, byte[] data)
    {
        int sum = data.Length + (addr >> 8) + (addr & 0xFF) + type;
        StringBuilder sb = new StringBuilder(":");
        sb.Append(data.Length.ToString("X2")).Append(addr.ToString("X4")).Append(type.ToString("X2"));
        foreach (byte b in data) { sb.Append(b.ToString("X2")); sum += b; }
        sb.Append(((-sum) & 0xFF).ToString("X2"));
        return sb.ToString();
    }

    static byte[] HexFile(int baseHigh, byte[] image, bool breakChecksum, int gapAt)
    {
        List<string> lines = new List<string>();
        lines.Add(HexRecord(4, 0, Bytes((byte)(baseHigh >> 8), (byte)baseHigh)));
        for (int off = 0; off < image.Length; off += 16)
        {
            if (gapAt >= 0 && off == gapAt) continue;   // leave a hole
            int n = Math.Min(16, image.Length - off);
            byte[] chunk = new byte[n];
            Array.Copy(image, off, chunk, 0, n);
            lines.Add(HexRecord(0, off, chunk));
        }
        lines.Add(HexRecord(1, 0, new byte[0]));
        if (breakChecksum) lines[2] = lines[2].Substring(0, lines[2].Length - 2) + (lines[2].EndsWith("00") ? "01" : "00");
        return Encoding.ASCII.GetBytes(string.Join("\r\n", lines.ToArray()) + "\r\n");
    }

    static bool Has(List<string> l, string part)
    {
        foreach (string s in l) if (s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    static void Sha256_KnownAnswer()
    {
        T.Eq("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", FwInspector.Sha256Hex(Encoding.ASCII.GetBytes("abc")), "sha256 of abc");
        T.Eq("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", FwInspector.Sha256Hex(new byte[0]), "sha256 of nothing");
    }

    static void Entropy_Extremes()
    {
        T.Eq(0.0, FwInspector.Entropy(new byte[100], 0, 100), "entropy of zeros");
        byte[] all = new byte[256];
        for (int i = 0; i < 256; i++) all[i] = (byte)i;
        T.Eq(8.0, FwInspector.Entropy(all, 0, 256), "entropy of every byte once");
        byte[] two = new byte[64];
        for (int i = 0; i < 64; i++) two[i] = (byte)(i % 2);
        T.Eq(1.0, FwInspector.Entropy(two, 0, 64), "entropy of two equally likely values");
    }

    static void Empty_File_IsSaidToBeEmpty()
    {
        FwReport r = FwInspector.Analyze("none.bin", new byte[0]);
        T.Eq("Empty", r.Format, "empty: format");
        T.Ok(Has(r.Reading, "nothing to analyse"), "empty: says so");
        T.Eq(0, r.Blocks.Count, "empty: no blocks");
    }

    static void Blocks_AreFourKiB_AndErasedBlocksAreCounted()
    {
        byte[] d = new byte[4096 * 3 + 100];
        for (int i = 0; i < d.Length; i++) d[i] = 0xFF;
        byte[] code = Filler(4096, 9);
        Array.Copy(code, 0, d, 4096, 4096);   // block 1 is not erased
        FwReport r = FwInspector.Analyze("a.bin", d);
        T.Eq(4, r.Blocks.Count, "blocks: ceil(size / 4096)");
        T.Eq(4096, r.Blocks[0].Length, "blocks: first is 4 KiB");
        T.Eq(100, r.Blocks[3].Length, "blocks: the tail is short");
        T.Ok(r.Blocks[0].Erased && !r.Blocks[1].Erased && r.Blocks[2].Erased, "blocks: erased flags");
        T.Ok(Math.Abs(r.ErasedShare - 3.0 / 4.0) < 0.01, "blocks: erased share is 3 of 4 (got " + r.ErasedShare + ")");
    }

    static void RandomData_ReadsAsEncryptedOrCompressed_NotPatchable()
    {
        byte[] d = new byte[64 * 1024];
        new Random(1234).NextBytes(d);
        FwReport r = FwInspector.Analyze("blob.bin", d);
        T.Ok(r.Entropy > 7.9, "random: overall entropy near 8 (got " + r.Entropy + ")");
        T.Ok(r.HighEntropyShare > 0.95, "random: nearly every block is high-entropy");
        T.Eq(0, r.Vectors.Count, "random: no vector table");
        T.Ok(Has(r.Reading, "encrypted or compressed"), "random: reading says encrypted or compressed");
        T.Ok(Has(r.Reading, "cannot be patched"), "random: and that it cannot be patched as it is");
    }

    static void VectorTable_InARawBinary_IsFound_WithItsOffset()
    {
        byte[] d = Filler(16 * 1024, 5);
        byte[] t = Table(0x20040000, 0);
        Array.Copy(t, 0, d, 0x400, t.Length);
        FwReport r = FwInspector.Analyze("app.bin", d);
        T.Eq("Raw binary", r.Format, "vectors: raw binary");
        T.Eq(1, r.Vectors.Count, "vectors: one table");
        T.Eq(0x400L, r.Vectors[0].Offset, "vectors: at file offset 0x400");
        T.Eq(0x20040000u, r.Vectors[0].Sp, "vectors: stack pointer");
        T.Eq(0x101u, r.Vectors[0].Reset, "vectors: reset handler");
        T.Ok(Has(r.Reading, "Cortex-M"), "vectors: reading names Cortex-M");
        T.Ok(Has(r.Reading, "plain"), "vectors: reading says the image looks plain, not encrypted");
    }

    static void VectorTable_NotFoundInRandomOrZeroData()
    {
        FwReport z = FwInspector.Analyze("z.bin", new byte[8192]);
        T.Eq(0, z.Vectors.Count, "zeros: no vector table");
        FwReport f = FwInspector.Analyze("f.bin", Filler(8192, 3));
        T.Eq(0, f.Vectors.Count, "pattern: no vector table");
        T.Ok(Has(f.Reading, "No Cortex-M vector table"), "pattern: reading says none was found");
    }

    static void VectorTable_RejectsEvenPointersAndWildPointers()
    {
        byte[] d = Filler(4096, 5);
        byte[] even = Table(0x20040000, 0);
        PutU32(even, 4, 0x100);   // reset handler without the Thumb bit
        Array.Copy(even, 0, d, 0, even.Length);
        T.Eq(0, FwInspector.Analyze("e.bin", d).Vectors.Count, "vectors: an even reset pointer is not a Cortex-M table");
        byte[] wild = Table(0x20040000, 0);
        PutU32(wild, 8, 0xF0000001);   // pointer far outside the code region
        d = Filler(4096, 5);
        Array.Copy(wild, 0, d, 0, wild.Length);
        T.Eq(0, FwInspector.Analyze("w.bin", d).Vectors.Count, "vectors: a wild pointer is not a Cortex-M table");
        byte[] sp = Table(0x00040000, 0);   // stack pointer outside SRAM
        d = Filler(4096, 5);
        Array.Copy(sp, 0, d, 0, sp.Length);
        T.Eq(0, FwInspector.Analyze("s.bin", d).Vectors.Count, "vectors: a stack pointer outside SRAM is rejected");
    }

    static void IntelHex_IsParsed_WithBaseAddressAndGaps()
    {
        byte[] image = Filler(512, 7);
        byte[] hex = HexFile(0x0002, image, false, 256);
        FwReport r = FwInspector.Analyze("app.hex", hex);
        T.Eq("Intel HEX", r.Format, "hex: format");
        T.Eq(0x20000L, r.BaseAddress, "hex: base address from the extended linear record");
        T.Eq(512L - 16, r.OccupiedBytes, "hex: occupied bytes exclude the hole");
        T.Eq(0, r.HexChecksumErrors, "hex: no checksum errors");
        T.Eq(512L, r.ImageSpan, "hex: span covers the hole too");
        T.Ok(Has(r.Notes, "0x00020000"), "hex: the address range is stated: " + string.Join(" | ", r.Notes.ToArray()));
    }

    static void IntelHex_BadChecksum_IsCounted()
    {
        byte[] hex = HexFile(0, Filler(256, 7), true, -1);
        FwReport r = FwInspector.Analyze("bad.hex", hex);
        T.Eq(1, r.HexChecksumErrors, "hex: one bad checksum counted");
        T.Ok(Has(r.Reading, "checksum"), "hex: reading mentions the checksum problem");
    }

    static void IntelHex_VectorTableOffsetsAreAbsoluteAddresses()
    {
        byte[] image = Filler(4096, 5);
        byte[] t = Table(0x20040000, 0x26000);
        Array.Copy(t, 0, image, 0, t.Length);
        FwReport r = FwInspector.Analyze("app.hex", HexFile(0x0002, image, false, -1));
        // base 0x20000 here, so the table sits at address 0x20000 and its offset in the image is 0
        T.Eq(1, r.Vectors.Count, "hex vectors: found");
        T.Eq(0x20000L, r.Vectors[0].Address, "hex vectors: absolute address = base + offset");
        T.Eq(0L, r.Vectors[0].Offset, "hex vectors: offset inside the image");
    }

    static void Containers_AreNamed_AndNotTreatedAsFirmware()
    {
        byte[] zip = new byte[300];
        zip[0] = 0x50; zip[1] = 0x4B; zip[2] = 3; zip[3] = 4;
        FwReport z = FwInspector.Analyze("pack.zip", zip);
        T.Eq("ZIP archive", z.Format, "container: zip");
        T.Ok(Has(z.Reading, "extract"), "container: zip reading says to extract it first");
        byte[] pe = new byte[0x200];
        pe[0] = (byte)'M'; pe[1] = (byte)'Z'; pe[0x3C] = 0x80;
        pe[0x80] = (byte)'P'; pe[0x81] = (byte)'E';
        FwReport p = FwInspector.Analyze("updater.exe", pe);
        T.Eq("Windows program (PE)", p.Format, "container: exe");
        T.Ok(Has(p.Reading, "not a firmware image"), "container: exe reading says it is a program, not a firmware image");
        T.Ok(Has(p.Reading, "never run"), "container: and that this tool never runs it");
        byte[] gz = new byte[100]; gz[0] = 0x1F; gz[1] = 0x8B;
        T.Eq("gzip", FwInspector.Analyze("x.gz", gz).Format, "container: gzip");
        byte[] sz = new byte[100]; sz[0] = (byte)'7'; sz[1] = (byte)'z'; sz[2] = 0xBC; sz[3] = 0xAF; sz[4] = 0x27; sz[5] = 0x1C;
        T.Eq("7-Zip archive", FwInspector.Analyze("x.7z", sz).Format, "container: 7z");
    }

    static byte[] ZipEntry(string name, byte[] payload)
    {
        List<byte> e = new List<byte>();
        e.AddRange(new byte[] { 0x50, 0x4B, 3, 4, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });   // signature .. crc (zeros)
        e.AddRange(BitConverter.GetBytes((uint)payload.Length));   // compressed size
        e.AddRange(BitConverter.GetBytes((uint)payload.Length));   // uncompressed size
        e.AddRange(BitConverter.GetBytes((ushort)name.Length));
        e.AddRange(new byte[] { 0, 0 });
        e.AddRange(Encoding.ASCII.GetBytes(name));
        e.AddRange(payload);
        return e.ToArray();
    }

    static void Zip_EntryNamesAreListed_WithoutDecompressing()
    {
        List<byte> z = new List<byte>();
        z.AddRange(ZipEntry("dfu/manifest.json", Encoding.ASCII.GetBytes("{}")));
        z.AddRange(ZipEntry("app.bin", new byte[40]));
        FwReport r = FwInspector.Analyze("pkg.zip", z.ToArray());
        T.Eq("ZIP archive", r.Format, "zip: format");
        T.Ok(Has(r.Notes, "manifest.json (stored, 2 bytes)"), "zip: first entry listed by name only: " + string.Join(" | ", r.Notes.ToArray()));
        T.Ok(Has(r.Notes, "app.bin (stored, 40 bytes)"), "zip: second entry listed");
        T.Ok(Has(r.Notes, "Nordic DFU"), "zip: a manifest.json is flagged as a possible Nordic DFU package");
        T.Eq(0, r.Vectors.Count, "zip: no vector table in these synthetic entries");
    }

    static void Strings_VersionsAndKeywords_AreReported_ShortAndFew()
    {
        List<byte> d = new List<byte>(Filler(1024, 2));
        d.AddRange(Encoding.ASCII.GetBytes("LAMZU INCA fw 0.0.0.19\0"));
        d.AddRange(Filler(64, 4));
        d.AddRange(Encoding.ASCII.GetBytes("PAW3950 init\0"));
        d.AddRange(Encoding.ASCII.GetBytes(new string('x', 300) + " 1.2.3\0"));   // very long: never echoed whole
        for (int i = 0; i < 200; i++) d.AddRange(Encoding.ASCII.GetBytes("version " + i + ".1.0 string\0"));
        FwReport r = FwInspector.Analyze("s.bin", d.ToArray());
        T.Ok(Has(r.Versions, "0.0.0.19"), "strings: the firmware version is found");
        T.Ok(Has(r.Keywords, "PAW3950"), "strings: a sensor keyword is found");
        T.Ok(r.Versions.Count <= FwInspector.MaxStrings && r.Keywords.Count <= FwInspector.MaxStrings, "strings: capped (" + r.Versions.Count + ", " + r.Keywords.Count + ")");
        foreach (string s in r.Versions) T.Ok(s.Length <= FwInspector.MaxStringLength, "strings: each at most " + FwInspector.MaxStringLength + " characters");
        foreach (string s in r.Keywords) T.Ok(s.Length <= FwInspector.MaxStringLength, "strings: keyword line short enough");
    }

    static void UsbHint_VidFollowedByAKnownPid()
    {
        byte[] d = Filler(2048, 1);
        d[100] = 0xB0; d[101] = 0x37; d[102] = 0x09; d[103] = 0x00;   // VID 0x37B0, PID 0x0009 (little-endian)
        FwReport r = FwInspector.Analyze("d.bin", d);
        T.Ok(Has(r.UsbHints, "0x37B0") && Has(r.UsbHints, "0x0009"), "usb: VID and PID found: " + string.Join(" | ", r.UsbHints.ToArray()));
        T.Ok(Has(r.UsbHints, "0x64"), "usb: with the offset");
        byte[] other = Filler(2048, 1);
        other[200] = 0xB0; other[201] = 0x37; other[202] = 0x34; other[203] = 0x12;   // VID followed by a PID that is not an INCA's
        T.Eq(0, FwInspector.Analyze("o.bin", other).UsbHints.Count, "usb: the VID alone, with an unknown PID, is not reported");
        FwReport none = FwInspector.Analyze("n.bin", Filler(2048, 1));
        T.Eq(0, none.UsbHints.Count, "usb: nothing found in a plain pattern");
    }

    static void Report_HoldsNoPathAndStaysSmall()
    {
        byte[] d = Filler(1024 * 1024, 5);
        byte[] t = Table(0x20040000, 0);
        Array.Copy(t, 0, d, 0, t.Length);
        FwReport r = FwInspector.Analyze("C:\\Users\\someone\\Downloads\\fw.bin", d);
        string text = r.ToText();
        T.Eq("fw.bin", r.Name, "report: only the file name is kept");
        T.Ok(text.IndexOf("someone") < 0 && text.IndexOf("Downloads") < 0 && text.IndexOf("Users") < 0, "report: no folder names");
        r = FwInspector.Analyze("/home/someone/fw.bin", d);
        T.Eq("fw.bin", r.Name, "report: a Unix path is reduced too");
        T.Ok(text.Length < 12000, "report: stays small for a 1 MiB file (" + text.Length + " chars)");
        T.Ok(text.Contains("sha256") || text.Contains("SHA-256"), "report: carries the hash");
        T.Ok(text.Contains("Nothing was sent anywhere"), "report: says it sent nothing");
    }

    static void Reading_PlainImage_StillNamesTheUnmetGates()
    {
        byte[] d = Filler(16 * 1024, 5);
        byte[] t = Table(0x20040000, 0);
        Array.Copy(t, 0, d, 0, t.Length);
        FwReport r = FwInspector.Analyze("app.bin", d);
        T.Ok(Has(r.Reading, "does not meet"), "gates: a readable image still does not meet the flashing gates by itself");
        T.Ok(Has(r.Reading, "bootloader"), "gates: names the bootloader protocol");
        T.Ok(Has(r.Reading, "hash"), "gates: names the exact-hash condition");
    }

    // ---- --compare: structural (hash/size/format/vector-table count/entropy) differences between two files.
    // This never diffs bytes or points at an offset to patch: it answers "are these the same" and "roughly how do
    // they differ", nothing more specific.

    static void Compare_IdenticalFiles_SaysSo()
    {
        byte[] d = Filler(8192, 5);
        FwReport a = FwInspector.Analyze("v1.bin", d);
        FwReport b = FwInspector.Analyze("v1-copy.bin", d);
        FwCompareReport c = FwInspector.Compare(a, b);
        T.Ok(c.SameHash, "compare: identical bytes have the same hash");
        string text = c.ToText();
        T.Ok(Has(SplitLines(text), "identical") || text.ToLowerInvariant().Contains("identical"), "compare: says the files are identical: " + text);
    }

    static void Compare_DifferentVersions_NamesSizeAndVectorChanges()
    {
        byte[] d1 = Filler(8192, 5);
        Array.Copy(Table(0x20040000, 0), 0, d1, 0, 64);
        byte[] d2 = Filler(12288, 5);   // bigger, and no vector table this time
        FwReport a = FwInspector.Analyze("old.hex", d1);
        FwReport b = FwInspector.Analyze("new.hex", d2);
        FwCompareReport c = FwInspector.Compare(a, b);
        T.Ok(!c.SameHash, "compare: different bytes have different hashes");
        string text = c.ToText();
        T.Ok(text.Contains("8,192") && text.Contains("12,288"), "compare: names both sizes: " + text);
        T.Ok(Has(c.Notes, "vector table"), "compare: names the vector-table-count change: " + string.Join(" | ", c.Notes.ToArray()));
    }

    static void Compare_FormatChange_IsNamed()
    {
        byte[] zip = new byte[300];
        zip[0] = 0x50; zip[1] = 0x4B; zip[2] = 3; zip[3] = 4;
        FwReport a = FwInspector.Analyze("pack.zip", zip);
        FwReport b = FwInspector.Analyze("app.bin", Filler(300, 5));
        FwCompareReport c = FwInspector.Compare(a, b);
        T.Ok(Has(c.Notes, "format"), "compare: names the format change: " + string.Join(" | ", c.Notes.ToArray()));
    }

    static List<string> SplitLines(string text)
    {
        List<string> l = new List<string>(text.Split('\n'));
        return l;
    }
}
