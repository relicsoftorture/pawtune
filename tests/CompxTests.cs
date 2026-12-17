using System;
using PawTune.Core;

static class CompxTests
{
    public static void Run()
    {
        Encode_FirmwareRead_LaysOutHeader();
        Encode_PlacesArgsAtIndex7();
        Parse_OkReply_SlicesPayloadByLength();
        Parse_LengthAboveMax_ClampsTo58();
        Parse_StatusMapping();
        Parse_WrongBufferSize_Throws();
        Answers_RequiresOkAndEchoedPageAndCommand();
        Describe_FormatsTargetPageCommand();
        Hex_IsLowercaseSpaceSeparated();
        FromHex_RoundTripsHex();
    }

    // Builds a 65-byte reply buffer: [report id 0][status, 0, target, len, page, cmd][payload...]
    internal static byte[] Reply(byte status, byte target, byte page, byte cmd, byte len, params byte[] payload)
    {
        byte[] b = new byte[65];
        b[1] = status; b[3] = target; b[4] = len; b[5] = page; b[6] = cmd;
        Array.Copy(payload, 0, b, 7, Math.Min(payload.Length, 58));
        return b;
    }

    static void Encode_FirmwareRead_LaysOutHeader()
    {
        byte[] b = Compx.Encode(new CompxRequest(0x02, 0x00, 0x81, 0x10));
        T.Eq(65, b.Length, "encode: buffer length");
        T.Eq((byte)0, b[0], "encode: report id");
        T.Eq((byte)0, b[1], "encode: status byte");
        T.Eq((byte)0, b[2], "encode: reserved byte");
        T.Eq((byte)0x02, b[3], "encode: target");
        T.Eq((byte)0x10, b[4], "encode: length");
        T.Eq((byte)0x00, b[5], "encode: page");
        T.Eq((byte)0x81, b[6], "encode: command");
    }

    static void Encode_PlacesArgsAtIndex7()
    {
        byte[] d = Compx.Encode(new CompxRequest(0x02, 0x01, 0x81, 0x0a, 0x01, 0x05));
        T.Eq((byte)1, d[7], "encode: arg0 at index 7");
        T.Eq((byte)5, d[8], "encode: arg1 at index 8");
        T.Eq((byte)0, d[9], "encode: rest zero");
    }

    static void Parse_OkReply_SlicesPayloadByLength()
    {
        CompxReply r = Compx.Parse(Reply(0xA1, 0x02, 0x01, 0x80, 2, 0x01, 0x40, 0xff));
        T.Eq(ReplyKind.Ok, r.Kind, "parse: ok kind");
        T.Eq((byte)0x01, r.Page, "parse: page");
        T.Eq((byte)0x80, r.Command, "parse: command");
        T.Eq((byte)0x02, r.Target, "parse: target");
        T.Eq("01 40", Compx.Hex(r.Payload), "parse: payload sliced by length byte");
    }

    static void Parse_LengthAboveMax_ClampsTo58()
    {
        CompxReply r = Compx.Parse(Reply(0xA1, 0x02, 0x00, 0x81, 0xff));
        T.Eq(58, r.Payload.Length, "parse: payload clamped to 58");
    }

    static void Parse_StatusMapping()
    {
        T.Eq(ReplyKind.Pending, Compx.Parse(Reply(0xA0, 2, 0, 0x81, 0)).Kind, "status A0");
        T.Eq(ReplyKind.Unsupported, Compx.Parse(Reply(0xA2, 2, 0, 0x81, 0)).Kind, "status A2");
        T.Eq(ReplyKind.Busy, Compx.Parse(Reply(0xA3, 2, 0, 0x81, 0)).Kind, "status A3");
        T.Eq(ReplyKind.LinkDown, Compx.Parse(Reply(0xA4, 2, 0, 0x81, 0)).Kind, "status A4");
        T.Eq(ReplyKind.Other, Compx.Parse(Reply(0x55, 2, 0, 0x81, 0)).Kind, "status 55");
        T.Eq((byte)0x55, Compx.Parse(Reply(0x55, 2, 0, 0x81, 0)).Status, "raw status kept");
    }

    static void Parse_WrongBufferSize_Throws()
    {
        T.Throws<ArgumentException>(delegate { Compx.Parse(new byte[64]); }, "parse: 64-byte buffer rejected");
        T.Throws<ArgumentException>(delegate { Compx.Parse(null); }, "parse: null rejected");
    }

    static void Answers_RequiresOkAndEchoedPageAndCommand()
    {
        CompxRequest req = new CompxRequest(0x02, 0x01, 0x80, 0x02, 0x01);
        T.Ok(Compx.Answers(Compx.Parse(Reply(0xA1, 2, 0x01, 0x80, 2, 1, 0x40)), req), "answers: matching ok");
        T.Ok(!Compx.Answers(Compx.Parse(Reply(0xA1, 2, 0x01, 0x81, 2, 1, 0x40)), req), "answers: other command");
        T.Ok(!Compx.Answers(Compx.Parse(Reply(0xA1, 2, 0x00, 0x80, 2, 1, 0x40)), req), "answers: other page");
        T.Ok(!Compx.Answers(Compx.Parse(Reply(0xA0, 2, 0x01, 0x80, 2, 1, 0x40)), req), "answers: pending");
    }

    static void Describe_FormatsTargetPageCommand()
    {
        T.Eq("t02 p01 c80", new CompxRequest(0x02, 0x01, 0x80, 0x02, 0x01).Describe(), "describe");
    }

    static void Hex_IsLowercaseSpaceSeparated()
    {
        T.Eq("00 37 b0", Compx.Hex(new byte[] { 0x00, 0x37, 0xB0 }), "hex");
        T.Eq("", Compx.Hex(new byte[0]), "hex empty");
    }

    static void FromHex_RoundTripsHex()
    {
        byte[] b = Compx.FromHex("01 40 ff");
        T.Eq(3, b.Length, "fromhex: length");
        T.Eq((byte)0xff, b.Length == 3 ? b[2] : (byte)0, "fromhex: value");
        T.Eq("00 37 b0", Compx.Hex(Compx.FromHex(Compx.Hex(new byte[] { 0x00, 0x37, 0xb0 }))), "fromhex: round trip");
        T.Eq(0, Compx.FromHex("").Length, "fromhex: empty");
        T.Eq(0, Compx.FromHex(null).Length, "fromhex: null");
        T.Throws<System.FormatException>(delegate { Compx.FromHex("zz"); }, "fromhex: bad byte throws");
    }
}
