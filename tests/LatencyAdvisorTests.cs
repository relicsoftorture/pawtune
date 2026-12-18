using System;
using System.Collections.Generic;
using PawTune.Core;

// LatencyAdvisor: what it reports from an already-read snapshot, not what it sends (it reads nothing and
// sends nothing itself). Every Suggest must be a value the row's own Apply already knows how to send.
static class LatencyAdvisorTests
{
    public static void Run()
    {
        Evaluate_NullSnapshot_ReturnsEmptyList();
        Evaluate_OneAdvicePerConsideredSetting();
        Debounce_AboveZero_IsTest_SuggestsZero();
        Debounce_Zero_IsGood();
        Debounce_Unread_IsInfo_NoSuggestion();
        Polling_BelowMax_IsTest_SuggestsMax();
        Polling_AtMax_IsGood();
        MotionSync_OnBelow8K_IsTest_SuggestsOff();
        MotionSync_OnAt8K_IsInfo_NoSuggestion();
        MotionSync_Off_IsGood();
        Competitive_WiredBelow2000_Off_IsTest_SuggestsOn();
        Competitive_WiredAtOrAbove2000_IsInfo();
        Competitive_Wireless_IsAlwaysInfo();
        RippleControl_On_IsTest_SuggestsOff();
        RippleControl_Off_IsGood();
        AngleSnapping_On_IsTest_SuggestsOff();
        AngleSnapping_Off_IsGood();
        DpiDownshift_StageAbove5000_IsTest_NoSuggestion();
        DpiDownshift_AllStagesAtOrBelow5000_IsGood();
        DpiDownshift_StageExactly5000_IsGood();
        HyperMode_IsAlwaysInfo_NeverSuggests();
        SleepTimeout_IsInfo_NeverSuggests_NotTestable();
        UnreadSettings_NeverSuggestAValue();
    }

    static IncaSnapshot Snap(DeviceRole role, params object[] pairs)
    {
        IncaSnapshot s = new IncaSnapshot();
        s.Role = role;
        for (int i = 0; i + 1 < pairs.Length; i += 2)
        {
            FieldReading f = new FieldReading();
            f.Setting = (Setting)pairs[i];
            f.RawHex = (string)pairs[i + 1];
            s.Fields.Add(f);
        }
        return s;
    }

    static Advice Find(List<Advice> list, Setting s)
    {
        foreach (Advice a in list) if (a.Setting == s) return a;
        return null;
    }

    static void Evaluate_NullSnapshot_ReturnsEmptyList()
    {
        T.Eq(0, LatencyAdvisor.Evaluate(null, DeviceRole.Wired).Count, "null snapshot: no rows");
    }

    static void Evaluate_OneAdvicePerConsideredSetting()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired);   // nothing read
        List<Advice> list = LatencyAdvisor.Evaluate(s, DeviceRole.Wired);
        T.Eq(9, list.Count, "one row per considered setting, even unread (got " + list.Count + ")");
        Setting[] expect = { Setting.Debounce, Setting.PollingRate, Setting.MotionSync, Setting.CompetitiveMode,
            Setting.RippleControl, Setting.AngleSnapping, Setting.DpiStages, Setting.HyperMode, Setting.SleepTimeout };
        foreach (Setting e in expect) T.Ok(Find(list, e) != null, "row present: " + e);
    }

    static void Debounce_AboveZero_IsTest_SuggestsZero()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.Debounce, "01 05");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.Debounce);
        T.Eq(AdviceVerdict.Test, a.Verdict, "debounce 5ms: Test");
        T.Ok(a.Now.Contains("5"), "debounce: Now mentions 5: " + a.Now);
        T.Ok(a.Suggest != null && a.Suggest.Data.Length == 1 && a.Suggest.Data[0] == 0, "debounce: suggests 0 ms");
    }

    static void Debounce_Zero_IsGood()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.Debounce, "01 00");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.Debounce);
        T.Eq(AdviceVerdict.Good, a.Verdict, "debounce 0ms: Good");
        T.Eq(null, a.Suggest, "debounce 0ms: no suggestion");
    }

    static void Debounce_Unread_IsInfo_NoSuggestion()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired);
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.Debounce);
        T.Eq(AdviceVerdict.Info, a.Verdict, "debounce unread: Info");
        T.Eq(null, a.Suggest, "debounce unread: no suggestion");
    }

    static void Polling_BelowMax_IsTest_SuggestsMax()
    {
        IncaSnapshot s = Snap(DeviceRole.Receiver8K, Setting.PollingRate, "01 40");   // 4000 Hz
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Receiver8K), Setting.PollingRate);
        T.Eq(AdviceVerdict.Test, a.Verdict, "polling below max: Test");
        byte code;
        RateTable.TryCode(DeviceRole.Receiver8K, 8000, out code);
        T.Ok(a.Suggest != null && a.Suggest.Data[0] == code, "polling: suggests this connection's max (8000 Hz)");
    }

    static void Polling_AtMax_IsGood()
    {
        IncaSnapshot s = Snap(DeviceRole.Receiver8K, Setting.PollingRate, "01 80");   // 8000 Hz
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Receiver8K), Setting.PollingRate);
        T.Eq(AdviceVerdict.Good, a.Verdict, "polling at max: Good");
        T.Eq(null, a.Suggest, "polling at max: no suggestion");
    }

    static void MotionSync_OnBelow8K_IsTest_SuggestsOff()
    {
        IncaSnapshot s = Snap(DeviceRole.Receiver8K, Setting.PollingRate, "01 40", Setting.MotionSync, "01 01");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Receiver8K), Setting.MotionSync);
        T.Eq(AdviceVerdict.Test, a.Verdict, "motion sync on below 8K: Test");
        T.Ok(a.Suggest != null && a.Suggest.Data[0] == 0, "motion sync: suggests off");
    }

    static void MotionSync_OnAt8K_IsInfo_NoSuggestion()
    {
        IncaSnapshot s = Snap(DeviceRole.Receiver8K, Setting.PollingRate, "01 80", Setting.MotionSync, "01 01");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Receiver8K), Setting.MotionSync);
        T.Eq(AdviceVerdict.Info, a.Verdict, "motion sync on at 8K: Info, not Test");
        T.Eq(null, a.Suggest, "motion sync on at 8K: no suggestion");
    }

    static void MotionSync_Off_IsGood()
    {
        IncaSnapshot s = Snap(DeviceRole.Receiver8K, Setting.PollingRate, "01 40", Setting.MotionSync, "01 00");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Receiver8K), Setting.MotionSync);
        T.Eq(AdviceVerdict.Good, a.Verdict, "motion sync off: Good");
    }

    static void Competitive_WiredBelow2000_Off_IsTest_SuggestsOn()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.PollingRate, "01 01", Setting.CompetitiveMode, "01 00");   // wired 1000 Hz
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.CompetitiveMode);
        T.Eq(AdviceVerdict.Test, a.Verdict, "competitive off, wired below 2000 Hz: Test");
        T.Ok(a.Suggest != null && a.Suggest.Data[0] == 1, "competitive: suggests on");
    }

    static void Competitive_WiredAtOrAbove2000_IsInfo()
    {
        // The wired table tops out at 1000 Hz, but the rule must not fire past 2000 Hz regardless of role;
        // simulate a code the decoder reads as 2000 Hz to pin the boundary itself, independent of the wired table.
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.PollingRate, "01 20", Setting.CompetitiveMode, "01 00");   // decodes 2000 Hz
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.CompetitiveMode);
        T.Eq(AdviceVerdict.Info, a.Verdict, "competitive off, wired at 2000 Hz: Info, not Test");
        T.Eq(null, a.Suggest, "competitive at 2000 Hz: no suggestion");
    }

    static void Competitive_Wireless_IsAlwaysInfo()
    {
        IncaSnapshot s = Snap(DeviceRole.Receiver8K, Setting.PollingRate, "01 02", Setting.CompetitiveMode, "01 00");   // 500 Hz, off
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Receiver8K), Setting.CompetitiveMode);
        T.Eq(AdviceVerdict.Info, a.Verdict, "competitive over the wireless receiver: always Info, never Test");
        T.Eq(null, a.Suggest, "competitive wireless: no suggestion even though off and below 2000 Hz");
    }

    static void RippleControl_On_IsTest_SuggestsOff()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.RippleControl, "01 01");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.RippleControl);
        T.Eq(AdviceVerdict.Test, a.Verdict, "ripple on: Test");
        T.Ok(a.Suggest != null && a.Suggest.Data[0] == 0, "ripple: suggests off");
    }

    static void RippleControl_Off_IsGood()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.RippleControl, "01 00");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.RippleControl);
        T.Eq(AdviceVerdict.Good, a.Verdict, "ripple off: Good");
    }

    static void AngleSnapping_On_IsTest_SuggestsOff()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.AngleSnapping, "01 01");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.AngleSnapping);
        T.Eq(AdviceVerdict.Test, a.Verdict, "angle snapping on: Test");
        T.Ok(a.Suggest != null && a.Suggest.Data[0] == 0, "angle snapping: suggests off");
    }

    static void AngleSnapping_Off_IsGood()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.AngleSnapping, "01 00");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.AngleSnapping);
        T.Eq(AdviceVerdict.Good, a.Verdict, "angle snapping off: Good");
    }

    static void DpiDownshift_StageAbove5000_IsTest_NoSuggestion()
    {
        // one stage of 6400 DPI: profile 01, count 01, X=6400 (0x1900), Y=6400 (0x1900)
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.DpiStages, "01 01 19 00 19 00");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.DpiStages);
        T.Eq(AdviceVerdict.Test, a.Verdict, "a DPI stage above 5000: Test");
        T.Eq(null, a.Suggest, "DPI downshift: never suggests a DPI value (sensitivity is not latency)");
        T.Ok(a.CanTest, "DPI downshift: Benchmark's Speed consistency test covers this, so CanTest is true");
    }

    static void DpiDownshift_AllStagesAtOrBelow5000_IsGood()
    {
        // one stage of 1600 DPI: X=1600 (0x0640), Y same
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.DpiStages, "01 01 06 40 06 40");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.DpiStages);
        T.Eq(AdviceVerdict.Good, a.Verdict, "every stage at or below 5000: Good");
    }

    static void DpiDownshift_StageExactly5000_IsGood()
    {
        // X=5000 (0x1388), Y same: the rule is "above 5000", so exactly 5000 is still Good.
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.DpiStages, "01 01 13 88 13 88");
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.DpiStages);
        T.Eq(AdviceVerdict.Good, a.Verdict, "exactly 5000 DPI: Good, not Test (the line is \"above\" 5000)");
    }

    static void HyperMode_IsAlwaysInfo_NeverSuggests()
    {
        IncaSnapshot on = Snap(DeviceRole.Wired, Setting.HyperMode, "01 01");
        IncaSnapshot off = Snap(DeviceRole.Wired, Setting.HyperMode, "01 00");
        T.Eq(AdviceVerdict.Info, Find(LatencyAdvisor.Evaluate(on, DeviceRole.Wired), Setting.HyperMode).Verdict, "hyper on: Info");
        T.Eq(AdviceVerdict.Info, Find(LatencyAdvisor.Evaluate(off, DeviceRole.Wired), Setting.HyperMode).Verdict, "hyper off: Info");
        T.Eq(null, Find(LatencyAdvisor.Evaluate(on, DeviceRole.Wired), Setting.HyperMode).Suggest, "hyper: never suggests a value");
    }

    static void SleepTimeout_IsInfo_NeverSuggests_NotTestable()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired, Setting.SleepTimeout, "01 00 3C");   // 60 s
        Advice a = Find(LatencyAdvisor.Evaluate(s, DeviceRole.Wired), Setting.SleepTimeout);
        T.Eq(AdviceVerdict.Info, a.Verdict, "sleep: Info");
        T.Eq(null, a.Suggest, "sleep: never suggests a value");
        T.Ok(!a.CanTest, "sleep: no related benchmark test exists, so CanTest is false");
    }

    static void UnreadSettings_NeverSuggestAValue()
    {
        IncaSnapshot s = Snap(DeviceRole.Wired);   // nothing read at all
        foreach (Advice a in LatencyAdvisor.Evaluate(s, DeviceRole.Wired))
        {
            T.Eq(null, a.Suggest, "unread " + a.Setting + ": no suggestion");
            T.Eq(AdviceVerdict.Info, a.Verdict, "unread " + a.Setting + ": Info, not a claim either way");
        }
    }
}
