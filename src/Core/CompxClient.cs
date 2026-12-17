// Sends one CompX request and polls for its reply. Every request passes the CommandPolicy first;
// rejected requests never reach the channel.
using System;
using System.Collections.Generic;

namespace PawTune.Core
{
    public interface IFeatureChannel
    {
        bool SetFeature(byte[] buffer65);
        bool GetFeature(byte[] buffer65);
    }

    public enum CompxErrorKind { Rejected, Transport, Unsupported, NoAnswer, BadStatus }

    public sealed class CompxException : Exception
    {
        public readonly CompxErrorKind Kind;
        public readonly ReplyKind LastStatus; // last reply status seen while polling (Pending if none)
        public CompxException(CompxErrorKind kind, string message) : this(kind, message, ReplyKind.Pending) { }
        public CompxException(CompxErrorKind kind, string message, ReplyKind lastStatus) : base(message) { Kind = kind; LastStatus = lastStatus; }
    }

    public sealed class CompxClient
    {
        public const int MaxPolls = 12;
        public const int QuickPolls = 3;
        public const int QuickDelayMs = 30;
        public const int WakeDelayMs = 300;

        readonly IFeatureChannel channel;
        readonly CommandPolicy policy;
        readonly Action<int> sleepMs;
        readonly List<string> sentLog = new List<string>();
        int requestsSent;

        public CompxClient(IFeatureChannel channel, CommandPolicy policy, Action<int> sleepMs)
        {
            if (channel == null) throw new ArgumentNullException("channel");
            if (policy == null) throw new ArgumentNullException("policy");
            this.channel = channel;
            this.policy = policy;
            this.sleepMs = sleepMs ?? delegate(int ms) { System.Threading.Thread.Sleep(ms); };
        }

        // Would the policy let this request through? (Lets callers refuse early, before journaling a write.)
        public bool WouldAllow(CompxRequest r, out string reason) { return policy.Allows(r, out reason); }

        public int RequestsSent { get { return requestsSent; } }
        public List<string> SentLog { get { return sentLog; } }

        // Sends one allow-listed request and polls for its reply. Each SentLog line records the request
        // and, when it finishes, the outcome: statuses seen, poll count, elapsed time and the reply's
        // target byte (whether the INCA echoes the target is not yet known; this records it).
        public byte[] Request(CompxRequest r)
        {
            string reason;
            if (!policy.Allows(r, out reason)) throw new CompxException(CompxErrorKind.Rejected, "Refused to send: " + reason + ".");

            requestsSent++;
            int logIndex = sentLog.Count;
            sentLog.Add(r.Describe() + " len " + r.Length.ToString("x2") + (r.Args.Length > 0 ? " args " + Compx.Hex(r.Args) : ""));
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            List<string> statuses = new List<string>();
            string outcome = "transport error";
            try
            {
                if (!channel.SetFeature(Compx.Encode(r)))
                    throw new CompxException(CompxErrorKind.Transport, r.Describe() + ": the device did not accept the request (HidD_SetFeature failed).");

                byte[] buffer = new byte[Compx.BufferLength];
                ReplyKind last = ReplyKind.Pending;
                for (int poll = 0; poll < MaxPolls; poll++)
                {
                    Array.Clear(buffer, 0, buffer.Length);
                    if (!channel.GetFeature(buffer))
                        throw new CompxException(CompxErrorKind.Transport, r.Describe() + ": reading the reply failed (HidD_GetFeature failed).", last);
                    CompxReply reply = Compx.Parse(buffer);
                    last = reply.Kind;
                    statuses.Add(reply.Status.ToString("X2"));
                    if (Compx.Answers(reply, r))
                    {
                        outcome = "ok after " + (poll + 1) + " poll" + (poll == 0 ? "" : "s") + ", reply t" + reply.Target.ToString("x2");
                        return reply.Payload;
                    }
                    if (reply.Kind == ReplyKind.Unsupported)
                    {
                        outcome = "unsupported";
                        throw new CompxException(CompxErrorKind.Unsupported, r.Describe() + " is not supported by this firmware.", last);
                    }
                    if (reply.Kind == ReplyKind.Other)
                    {
                        outcome = "bad status";
                        throw new CompxException(CompxErrorKind.BadStatus, r.Describe() + " returned unexpected status 0x" + reply.Status.ToString("x2") + ".", last);
                    }
                    if (poll < MaxPolls - 1) sleepMs(poll < QuickPolls ? QuickDelayMs : WakeDelayMs);
                }
                outcome = "no answer";
                string why;
                if (last == ReplyKind.LinkDown) why = " (receiver reports link down: the mouse is asleep, off or out of range).";
                else if (last == ReplyKind.Busy) why = " (status A3 on every poll: busy, or a command this firmware does not know).";
                else why = " (the mouse may be asleep or out of range).";
                throw new CompxException(CompxErrorKind.NoAnswer, r.Describe() + " got no answer" + why, last);
            }
            finally
            {
                sentLog[logIndex] += " -> " + outcome + " [" + string.Join(" ", statuses.ToArray()) + "] " + clock.ElapsedMilliseconds + " ms";
            }
        }
    }
}
