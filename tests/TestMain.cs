// PawTune Core tests: a tiny harness (no test framework; C# 5, builds with csc and mcs).
using System;
using System.Collections.Generic;

static class T
{
    public static int Failures;
    public static int Passed;
    public static string FixtureDir = "tests/fixtures";
    public static bool Quiet;   // used only by the harness self-test

    public static void Ok(bool condition, string name)
    {
        if (condition) { Passed++; return; }
        Failures++;
        Console.WriteLine("FAIL: " + name);
    }

    public static void Eq(object expected, object actual, string name)
    {
        bool same = expected == null ? actual == null : expected.Equals(actual);
        if (same) { Passed++; return; }
        Failures++;
        if (!Quiet) Console.WriteLine("FAIL: " + name + " expected <" + Show(expected) + "> got <" + Show(actual) + ">");
    }

    public static void Throws<TEx>(Action a, string name) where TEx : Exception
    {
        try { a(); }
        catch (TEx) { Passed++; return; }
        catch (Exception e) { Failures++; Console.WriteLine("FAIL: " + name + " threw " + e.GetType().Name + ": " + e.Message); return; }
        Failures++;
        Console.WriteLine("FAIL: " + name + " did not throw " + typeof(TEx).Name);
    }

    static string Show(object o) { return o == null ? "null" : o.ToString(); }
}

static class HarnessTests
{
    public static void Run()
    {
        Harness_EqComparesBoxedInts();
    }

    static void Harness_EqComparesBoxedInts()
    {
        int before = T.Failures;
        T.Eq(5, 5, "boxed ints equal");
        T.Quiet = true; T.Eq(5, 6, "deliberate mismatch"); T.Quiet = false;
        bool counted = T.Failures == before + 1;
        T.Failures = before;
        T.Ok(counted, "Eq counts a mismatch as a failure");
    }
}

static class TestMain
{
    static int Main(string[] args)
    {
        if (args.Length > 0) T.FixtureDir = args[0];
        HarnessTests.Run();
        CompxTests.Run();
        IncaCommandsTests.Run();
        CompxClientTests.Run();
        IncaDecodeTests.Run();
        IncaReaderTests.Run();
        PollingStatsTests.Run();
        StockStoreTests.Run();
        ProbePlanTests.Run();
        JsonParseTests.Run();
        IncaWritesTests.Run();
        WritePolicyTests.Run();
        SimulatedIncaTests.Run();
        ApplyPipelineTests.Run();
        CapabilityTests.Run();
        StockRestoreTests.Run();
        TrackingStatsTests.Run();
        AbRunnerTests.Run();
        AppControllerTests.Run();
        ExtendedProbeTests.Run();
        FwInspectTests.Run();
        LatencyAdvisorTests.Run();
        SpeedConsistencyTests.Run();
        GuardsTests.Run();
        BackupTests.Run();
        BenchTests.Run();
        SettingsTests.Run();
        Console.WriteLine(T.Passed + " passed, " + T.Failures + " failed");
        return T.Failures == 0 ? 0 : 1;
    }
}
