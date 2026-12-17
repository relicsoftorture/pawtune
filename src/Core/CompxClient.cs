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
        public CompxException(CompxErrorKind kind, string message) : base(message) { Kind = kind; }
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

        public int RequestsSent { get { return requestsSent; } }
        public List<string> SentLog { get { return sentLog; } }

        public byte[] Request(CompxRequest r)
        {
            string reason;
            if (!policy.Allows(r, out reason)) throw new CompxException(CompxErrorKind.Rejected, "Refused to send: " + reason + ".");

            requestsSent++;
            sentLog.Add(r.Describe() + " len " + r.Length.ToString("x2") + (r.Args.Length > 0 ? " args " + Compx.Hex(r.Args) : ""));
            if (!channel.SetFeature(Compx.Encode(r)))
                throw new CompxException(CompxErrorKind.Transport, r.Describe() + ": the device did not accept the request (HidD_SetFeature failed).");

            byte[] buffer = new byte[Compx.BufferLength];
            ReplyKind last = ReplyKind.Pending;
            for (int poll = 0; poll < MaxPolls; poll++)
            {
                Array.Clear(buffer, 0, buffer.Length);
                if (!channel.GetFeature(buffer))
                    throw new CompxException(CompxErrorKind.Transport, r.Describe() + ": reading the reply failed (HidD_GetFeature failed).");
                CompxReply reply = Compx.Parse(buffer);
                last = reply.Kind;
                if (Compx.Answers(reply, r)) return reply.Payload;
                if (reply.Kind == ReplyKind.Unsupported)
                    throw new CompxException(CompxErrorKind.Unsupported, r.Describe() + " is not supported by this firmware.");
                if (reply.Kind == ReplyKind.Other)
                    throw new CompxException(CompxErrorKind.BadStatus, r.Describe() + " returned unexpected status 0x" + reply.Status.ToString("x2") + ".");
                // Ok for another command (stale reply), pending, busy or link down: poll again.
                if (poll < MaxPolls - 1) sleepMs(poll < QuickPolls ? QuickDelayMs : WakeDelayMs);
            }
            throw new CompxException(CompxErrorKind.NoAnswer, r.Describe() + " got no answer"
                + (last == ReplyKind.LinkDown ? " (receiver reports link down: the mouse is asleep, off or out of range)." : " (the mouse may be asleep or out of range)."));
        }
    }
}
