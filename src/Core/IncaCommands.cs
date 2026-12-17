// The complete list of commands PawTune may send in M1: reads only (command bit 7 set).
// Core reads were all answered by a real INCA (fw 0.0.0.18); "Ext*" reads exist on sister CompX firmware
// (LunaFury) and are untested on the INCA, so they need an explicit opt-in.
// Source: docs/research/notes/lamzu-protocol-openmouse.md §2.
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PawTune.Core
{
    // Declaration order is the read order (after the firmware/profile reads) and the JSON order.
    public enum Setting
    {
        ReceiverFirmware, MouseFirmware, Battery, ActiveProfile,
        SleepTimeout, Debounce, PollingRate, DpiStages, ActiveStage, AngleSnapping, LiftOff,
        MotionSync, RippleControl, HyperMode, SeparateAxes, CompetitiveMode,
        ExtSensorAngle, ExtLightning, ExtDebounceLeft, ExtDebounceRight, ExtDebounceMiddle, ExtWheelGuard
    }

    public sealed class ReadCommand
    {
        public readonly Setting Setting;
        public readonly byte Target, Page, Command, Length;
        public readonly bool ProfileScoped, Extended;
        public readonly byte[] ExtraArgs;

        public ReadCommand(Setting setting, byte target, byte page, byte command, byte length, bool profileScoped, bool extended, params byte[] extraArgs)
        {
            Setting = setting; Target = target; Page = page; Command = command; Length = length;
            ProfileScoped = profileScoped; Extended = extended;
            ExtraArgs = extraArgs ?? new byte[0];
        }

        public CompxRequest ToRequest(byte profile)
        {
            List<byte> args = new List<byte>();
            if (ProfileScoped) args.Add(profile);
            args.AddRange(ExtraArgs);
            return new CompxRequest(Target, Page, Command, Length, args.ToArray());
        }
    }

    public static class IncaCommands
    {
        public const byte TargetReceiver = 0x00;
        public const byte TargetMouse = 0x02;
        public const byte PageDevice = 0x00;
        public const byte PageProfile = 0x01;
        public const int MaxDpiStages = 5;

        public static readonly ReadOnlyCollection<ReadCommand> All = new ReadOnlyCollection<ReadCommand>(new ReadCommand[]
        {
            new ReadCommand(Setting.ReceiverFirmware, TargetReceiver, PageDevice, 0x81, 0x10, false, false),
            new ReadCommand(Setting.MouseFirmware, TargetMouse, PageDevice, 0x81, 0x10, false, false),
            new ReadCommand(Setting.Battery, TargetMouse, PageDevice, 0x83, 0x02, false, false),
            new ReadCommand(Setting.ActiveProfile, TargetMouse, PageDevice, 0x85, 0x01, false, false),
            new ReadCommand(Setting.SleepTimeout, TargetMouse, PageDevice, 0x87, 0x03, true, false),
            new ReadCommand(Setting.Debounce, TargetMouse, PageDevice, 0x88, 0x02, true, false),
            new ReadCommand(Setting.PollingRate, TargetMouse, PageProfile, 0x80, 0x02, true, false),
            new ReadCommand(Setting.DpiStages, TargetMouse, PageProfile, 0x81, 0x0a, true, false, (byte)MaxDpiStages),
            new ReadCommand(Setting.ActiveStage, TargetMouse, PageProfile, 0x82, 0x02, true, false),
            new ReadCommand(Setting.AngleSnapping, TargetMouse, PageProfile, 0x84, 0x02, true, false),
            new ReadCommand(Setting.LiftOff, TargetMouse, PageProfile, 0x88, 0x02, true, false),
            new ReadCommand(Setting.MotionSync, TargetMouse, PageProfile, 0x89, 0x02, true, false),
            new ReadCommand(Setting.RippleControl, TargetMouse, PageProfile, 0x8a, 0x02, true, false),
            new ReadCommand(Setting.HyperMode, TargetMouse, PageProfile, 0x8b, 0x02, true, false),
            new ReadCommand(Setting.SeparateAxes, TargetMouse, PageProfile, 0x8d, 0x02, true, false),
            new ReadCommand(Setting.CompetitiveMode, TargetMouse, PageProfile, 0x93, 0x02, true, false),
            new ReadCommand(Setting.ExtSensorAngle, TargetMouse, PageProfile, 0x94, 0x02, true, true),
            new ReadCommand(Setting.ExtLightning, TargetMouse, PageDevice, 0x98, 0x04, true, true),
            new ReadCommand(Setting.ExtDebounceLeft, TargetMouse, PageDevice, 0x92, 0x13, true, true, 0x00, 0x01),
            new ReadCommand(Setting.ExtDebounceRight, TargetMouse, PageDevice, 0x92, 0x13, true, true, 0x00, 0x02),
            new ReadCommand(Setting.ExtDebounceMiddle, TargetMouse, PageDevice, 0x92, 0x13, true, true, 0x00, 0x03),
            new ReadCommand(Setting.ExtWheelGuard, TargetMouse, PageDevice, 0x99, 0x04, true, true),
        });

        public static ReadCommand Get(Setting s)
        {
            foreach (ReadCommand c in All) if (c.Setting == s) return c;
            return null;
        }
    }
}
