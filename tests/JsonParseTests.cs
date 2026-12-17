using System;
using System.Collections.Generic;
using PawTune.Core;

static class JsonParseTests
{
    public static void Run()
    {
        Parse_ObjectArrayScalars();
        Parse_Escapes();
        Parse_Malformed_ReturnsErrorNotThrows();
        Parse_DeepNesting_Rejected();
        SnapshotIo_RoundTrip();
        SnapshotIo_UnknownSetting_Error();
        SnapshotIo_Garbage_Error();
    }

    static void Parse_ObjectArrayScalars()
    {
        object v; string err;
        T.Ok(JsonParse.TryParse("{\"a\":[1,2.5,true,null,\"x\"]}", out v, out err), "json: parses: " + err);
        Dictionary<string, object> o = v as Dictionary<string, object>;
        T.Ok(o != null && o.ContainsKey("a"), "json: object with key a");
        List<object> a = o["a"] as List<object>;
        T.Eq(5, a.Count, "json: five items");
        T.Eq(1.0, a[0], "json: number 1");
        T.Eq(2.5, a[1], "json: number 2.5");
        T.Eq(true, a[2], "json: true");
        T.Ok(a[3] == null, "json: null");
        T.Eq("x", a[4], "json: string");
    }

    static void Parse_Escapes()
    {
        object v; string err;
        T.Ok(JsonParse.TryParse("\"\\\"q\\\" \\\\ \\n \\u00e9\"", out v, out err), "json: escapes parse: " + err);
        T.Eq("\"q\" \\ \n \u00e9", v, "json: escapes decoded");
    }

    static void Parse_Malformed_ReturnsErrorNotThrows()
    {
        string[] bad = new string[] { "", "{", "[1,", "{\"a\":}", "tru", "{}x", "[1 2]", "\"abc", "{\"a\" 1}", "-" };
        foreach (string text in bad)
        {
            object v; string err = null;
            bool ok = true;
            try { ok = JsonParse.TryParse(text, out v, out err); }
            catch (Exception e) { T.Ok(false, "json: threw on <" + text + ">: " + e.Message); continue; }
            T.Ok(!ok && !string.IsNullOrEmpty(err), "json: rejects <" + text + ">");
        }
    }

    static void Parse_DeepNesting_Rejected()
    {
        object v; string err;
        T.Ok(!JsonParse.TryParse(new string('[', 40) + new string(']', 40), out v, out err), "json: 40 levels rejected");
    }

    static IncaSnapshot Read(string fixture)
    {
        ReplayChannel r = ReplayChannel.FromText(IncaReaderTests.Fixture(fixture));
        return IncaReader.ReadAll(new CompxClient(r, CommandPolicy.ReadOnly(false), delegate(int ms) { }), r.Role, false);
    }

    static void SnapshotIo_RoundTrip()
    {
        IncaSnapshot a = Read("inca-8k-receiver-fw18.txt");
        IncaSnapshot b; string err;
        T.Ok(SnapshotIo.TryParse(a.ToJson(), out b, out err), "snapshotio: parses: " + err);
        T.Eq(a.Role, b.Role, "snapshotio: role");
        T.Eq((long)(a.TakenUtc.Ticks / TimeSpan.TicksPerMillisecond), (long)(b.TakenUtc.Ticks / TimeSpan.TicksPerMillisecond), "snapshotio: time to the millisecond");
        T.Eq(a.Fields.Count, b.Fields.Count, "snapshotio: field count");
        for (int i = 0; i < a.Fields.Count; i++)
        {
            T.Eq(a.Fields[i].Setting, b.Fields[i].Setting, "snapshotio: setting " + i);
            T.Eq(a.Fields[i].RawHex, b.Fields[i].RawHex, "snapshotio: raw " + a.Fields[i].Setting);
            T.Eq(a.Fields[i].Value, b.Fields[i].Value, "snapshotio: value " + a.Fields[i].Setting);
            T.Eq(a.Fields[i].Error, b.Fields[i].Error, "snapshotio: error " + a.Fields[i].Setting);
        }
    }

    static void SnapshotIo_UnknownSetting_Error()
    {
        IncaSnapshot s; string err;
        string json = "{\"role\":\"Wired\",\"takenUtc\":\"2026-12-17T10:00:00.000Z\",\"fields\":[{\"setting\":\"Warp\",\"raw\":null,\"value\":null,\"error\":null}]}";
        T.Ok(!SnapshotIo.TryParse(json, out s, out err), "snapshotio: unknown setting rejected");
        T.Ok(err != null && err.Contains("Warp"), "snapshotio: error names the setting: " + err);
    }

    static void SnapshotIo_Garbage_Error()
    {
        string[] bad = new string[] { "", "[]", "{\"role\":\"Nope\",\"fields\":[]}", "{\"role\":\"Wired\"}", "not json" };
        foreach (string text in bad)
        {
            IncaSnapshot s; string err;
            T.Ok(!SnapshotIo.TryParse(text, out s, out err) && !string.IsNullOrEmpty(err), "snapshotio: rejects <" + text + ">");
        }
    }
}
