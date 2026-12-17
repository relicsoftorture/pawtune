using System;
using System.Collections.Generic;
using PawTune.Core;

// Scripted channel: returns the queued replies in order (the last one repeats), records calls.
sealed class FakeChannel : IFeatureChannel
{
    public readonly Queue<byte[]> Replies = new Queue<byte[]>();
    public byte[] Repeat;
    public bool SetFails;
    public int SetCalls, GetCalls;
    public readonly List<byte[]> Sent = new List<byte[]>();

    public bool SetFeature(byte[] buffer65) { SetCalls++; Sent.Add((byte[])buffer65.Clone()); return !SetFails; }

    public bool GetFeature(byte[] buffer65)
    {
        GetCalls++;
        byte[] next = Replies.Count > 0 ? Replies.Dequeue() : Repeat;
        if (next == null) return false;
        Array.Copy(next, buffer65, 65);
        return true;
    }
}

static class CompxClientTests
{
    public static void Run()
    {
        Request_OkFirstPoll_ReturnsPayload();
        Request_PendingThenOk_RetriesWith30ms();
        Request_IgnoresReplyForOtherCommand();
        Request_LinkDownIsRetried();
        Request_BusyIsRetried();
        Request_Unsupported_ThrowsUnsupported();
        Request_UnknownStatus_ThrowsBadStatus();
        Request_NeverAnswers_ThrowsNoAnswerAfter12Polls();
        Request_LinkDownToTheEnd_SaysLinkDown();
        Request_RejectedByPolicy_SendsNothing();
        Request_SetFeatureFails_ThrowsTransport();
        Request_GetFeatureFails_ThrowsTransport();
        Request_CountsAndLogsSentRequests();
        Request_BusyEveryPoll_ReportsA3();
        SentLog_RecordsOutcome();
    }

    static readonly CompxRequest Polling = IncaCommands.Get(Setting.PollingRate).ToRequest(1);

    static CompxClient Client(FakeChannel ch, List<int> sleeps)
    {
        return new CompxClient(ch, CommandPolicy.ReadOnly(false), delegate(int ms) { sleeps.Add(ms); });
    }

    static byte[] OkPolling() { return CompxTests.Reply(0xA1, 0x02, 0x01, 0x80, 2, 0x01, 0x40); }
    static byte[] Status(byte s) { return CompxTests.Reply(s, 0x02, 0x01, 0x80, 0); }

    static CompxErrorKind? KindOf(Action a)
    {
        try { a(); return null; }
        catch (CompxException e) { return e.Kind; }
    }

    static void Request_OkFirstPoll_ReturnsPayload()
    {
        FakeChannel ch = new FakeChannel(); ch.Replies.Enqueue(OkPolling());
        List<int> sleeps = new List<int>();
        T.Eq("01 40", Compx.Hex(Client(ch, sleeps).Request(Polling)), "client: payload");
        T.Eq(0, sleeps.Count, "client: no sleeps on immediate answer");
        T.Eq(1, ch.GetCalls, "client: one poll");
        CompxReply sent = Compx.Parse(ch.Sent[0]);
        T.Ok(sent.Target == 0x02 && sent.Page == 0x01 && sent.Command == 0x80 && sent.Length == 0x02, "client: sent encoded request header");
    }

    static void Request_PendingThenOk_RetriesWith30ms()
    {
        FakeChannel ch = new FakeChannel();
        ch.Replies.Enqueue(Status(0xA0)); ch.Replies.Enqueue(Status(0xA0)); ch.Replies.Enqueue(OkPolling());
        List<int> sleeps = new List<int>();
        T.Eq("01 40", Compx.Hex(Client(ch, sleeps).Request(Polling)), "client: payload after pending");
        T.Eq("30,30", string.Join(",", sleeps), "client: 30 ms between quick polls");
    }

    static void Request_IgnoresReplyForOtherCommand()
    {
        FakeChannel ch = new FakeChannel();
        ch.Replies.Enqueue(CompxTests.Reply(0xA1, 0x02, 0x01, 0x81, 2, 0x01, 0x05)); // stale reply for another command
        ch.Replies.Enqueue(OkPolling());
        T.Eq("01 40", Compx.Hex(Client(ch, new List<int>()).Request(Polling)), "client: stale reply skipped");
        T.Eq(2, ch.GetCalls, "client: polled again after mismatch");
    }

    static void Request_LinkDownIsRetried()
    {
        FakeChannel ch = new FakeChannel(); ch.Replies.Enqueue(Status(0xA4)); ch.Replies.Enqueue(OkPolling());
        T.Eq("01 40", Compx.Hex(Client(ch, new List<int>()).Request(Polling)), "client: link down retried");
    }

    static void Request_BusyIsRetried()
    {
        FakeChannel ch = new FakeChannel(); ch.Replies.Enqueue(Status(0xA3)); ch.Replies.Enqueue(OkPolling());
        T.Eq("01 40", Compx.Hex(Client(ch, new List<int>()).Request(Polling)), "client: busy retried");
    }

    static void Request_Unsupported_ThrowsUnsupported()
    {
        FakeChannel ch = new FakeChannel(); ch.Replies.Enqueue(Status(0xA2));
        T.Eq((CompxErrorKind?)CompxErrorKind.Unsupported, KindOf(delegate { Client(ch, new List<int>()).Request(Polling); }), "client: unsupported");
    }

    static void Request_UnknownStatus_ThrowsBadStatus()
    {
        FakeChannel ch = new FakeChannel(); ch.Replies.Enqueue(Status(0x55));
        T.Eq((CompxErrorKind?)CompxErrorKind.BadStatus, KindOf(delegate { Client(ch, new List<int>()).Request(Polling); }), "client: bad status");
    }

    static void Request_NeverAnswers_ThrowsNoAnswerAfter12Polls()
    {
        FakeChannel ch = new FakeChannel(); ch.Repeat = Status(0xA0);
        List<int> sleeps = new List<int>();
        T.Eq((CompxErrorKind?)CompxErrorKind.NoAnswer, KindOf(delegate { Client(ch, sleeps).Request(Polling); }), "client: no answer");
        T.Eq(12, ch.GetCalls, "client: 12 polls");
        T.Eq("30,30,30,300,300,300,300,300,300,300,300", string.Join(",", sleeps), "client: sleep schedule");
    }

    static void Request_LinkDownToTheEnd_SaysLinkDown()
    {
        FakeChannel ch = new FakeChannel(); ch.Repeat = Status(0xA4);
        string msg = null;
        try { Client(ch, new List<int>()).Request(Polling); } catch (CompxException e) { msg = e.Message; }
        T.Ok(msg != null && msg.Contains("link down"), "client: link-down message");
    }

    static void Request_RejectedByPolicy_SendsNothing()
    {
        FakeChannel ch = new FakeChannel(); ch.Repeat = OkPolling();
        CompxRequest write = new CompxRequest(0x02, 0x01, 0x00, 0x02, 0x01, 0x80);
        T.Eq((CompxErrorKind?)CompxErrorKind.Rejected, KindOf(delegate { Client(ch, new List<int>()).Request(write); }), "client: write rejected");
        T.Eq(0, ch.SetCalls, "client: nothing sent for a rejected request");
    }

    static void Request_SetFeatureFails_ThrowsTransport()
    {
        FakeChannel ch = new FakeChannel(); ch.SetFails = true;
        T.Eq((CompxErrorKind?)CompxErrorKind.Transport, KindOf(delegate { Client(ch, new List<int>()).Request(Polling); }), "client: set failure");
    }

    static void Request_GetFeatureFails_ThrowsTransport()
    {
        FakeChannel ch = new FakeChannel(); // no replies: GetFeature returns false
        T.Eq((CompxErrorKind?)CompxErrorKind.Transport, KindOf(delegate { Client(ch, new List<int>()).Request(Polling); }), "client: get failure");
    }

    static void Request_CountsAndLogsSentRequests()
    {
        FakeChannel ch = new FakeChannel(); ch.Repeat = OkPolling();
        CompxClient c = Client(ch, new List<int>());
        c.Request(Polling);
        T.Eq(1, c.RequestsSent, "client: requests counted");
        T.Ok(c.SentLog.Count == 1 && c.SentLog[0].StartsWith("t02 p01 c80"), "client: sent log line");
        T.Ok(c.SentLog[0].StartsWith("t02 p01 c80 len 02 args 01 -> "), "client: sent log has args");
    }

    static void Request_BusyEveryPoll_ReportsA3()
    {
        FakeChannel ch = new FakeChannel();
        ch.Repeat = Status(0xA3);
        CompxClient c = new CompxClient(ch, CommandPolicy.ReadOnly(false), delegate(int ms) { });
        try { c.Request(IncaCommands.Get(Setting.PollingRate).ToRequest(1)); T.Ok(false, "busy: should throw"); }
        catch (CompxException e)
        {
            T.Eq(CompxErrorKind.NoAnswer, e.Kind, "busy: kind");
            T.Eq(ReplyKind.Busy, e.LastStatus, "busy: last status");
            T.Ok(e.Message.Contains("A3"), "busy: message names A3: " + e.Message);
        }
    }

    static void SentLog_RecordsOutcome()
    {
        FakeChannel ch = new FakeChannel();
        ch.Replies.Enqueue(Status(0xA0));
        ch.Replies.Enqueue(OkPolling());
        CompxClient c = new CompxClient(ch, CommandPolicy.ReadOnly(false), delegate(int ms) { });
        c.Request(IncaCommands.Get(Setting.PollingRate).ToRequest(1));
        string line = c.SentLog[0];
        T.Ok(line.StartsWith("t02 p01 c80 len 02 args 01"), "log: request part kept: " + line);
        T.Ok(line.Contains("-> ok after 2 polls") && line.Contains("A0 A1") && line.Contains("reply t02"), "log: outcome recorded: " + line);
        ch.Repeat = CompxTests.Reply(0xA2, 0x02, 0x01, 0x80, 0);
        try { c.Request(IncaCommands.Get(Setting.PollingRate).ToRequest(1)); } catch (CompxException) { }
        T.Ok(c.SentLog[1].Contains("-> unsupported"), "log: failure recorded: " + c.SentLog[1]);
    }
}
