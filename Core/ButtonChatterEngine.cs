using System;
using System.Collections.Generic;
using System.Diagnostics;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Core
{
    public sealed class ButtonChatterEngine
    {
        public const int ButtonCount = 23;
        public const double ChatterThresholdMs = 18.0;

        public readonly bool[] Pressed = new bool[ButtonCount];
        public readonly bool[] Tested = new bool[ButtonCount];
        public readonly int[] Clicks = new int[ButtonCount];
        public readonly int[] ChatterCount = new int[ButtonCount];
        public readonly double[] LastBounceMs = new double[ButtonCount];
        private readonly long[] _lastReleaseTick = new long[ButtonCount];

        public static int GetTotalButtonsForKind(ControllerKind kind)
        {
            return (kind == ControllerKind.DualSenseEdge) ? 23
                : (kind == ControllerKind.DualSense) ? 19
                : (kind == ControllerKind.DualShock4 || kind == ControllerKind.SwitchPro) ? 18 : 17;
        }

        public void Reset()
        {
            Array.Clear(Pressed, 0, ButtonCount);
            Array.Clear(Tested, 0, ButtonCount);
            Array.Clear(Clicks, 0, ButtonCount);
            Array.Clear(ChatterCount, 0, ButtonCount);
            Array.Clear(LastBounceMs, 0, ButtonCount);
            Array.Clear(_lastReleaseTick, 0, ButtonCount);
        }

        public void ProcessState(ButtonStates b, byte rawL2, byte rawR2, long nowTicks)
        {
            bool[] vals = {
                b.Cross, b.Circle, b.Square, b.Triangle,
                b.L1, b.R1, (b.L2Digital || rawL2 > 20), (b.R2Digital || rawR2 > 20),
                b.DPadUp, b.DPadDown, b.DPadLeft, b.DPadRight,
                b.L3, b.R3, b.Share, b.Options,
                b.PS, b.TouchpadClick, b.Mute,
                b.FnLeft, b.FnRight, b.PaddleLeft, b.PaddleRight
            };

            for (int i = 0; i < ButtonCount; i++)
            {
                bool cur = vals[i];
                if (cur && !Pressed[i])
                {
                    Clicks[i]++;
                    Tested[i] = true;
                    if (_lastReleaseTick[i] > 0)
                    {
                        double ms = (nowTicks - _lastReleaseTick[i]) * 1000.0 / Stopwatch.Frequency;
                        if (ms < ChatterThresholdMs)
                        {
                            ChatterCount[i]++;
                            LastBounceMs[i] = ms;
                        }
                    }
                }
                else if (!cur && Pressed[i])
                {
                    _lastReleaseTick[i] = nowTicks;
                }
                Pressed[i] = cur;
            }
        }

        public void ApplyFromSnapshot(ControllerSnapshot snap)
        {
            if (snap == null || !snap.HasHidChatter) return;
            for (int i = 0; i < ButtonCount; i++)
            {
                Tested[i] = snap.HidButtonTested[i];
                Clicks[i] = snap.HidButtonClicks[i];
                ChatterCount[i] = snap.HidButtonChatters[i];
                LastBounceMs[i] = snap.HidButtonBounceMs[i];
            }
        }

        public int GetTestedCount(ControllerKind kind)
        {
            int total = GetTotalButtonsForKind(kind);
            int c = 0;
            for (int i = 0; i < total; i++)
                if (Tested[i]) c++;
            return c;
        }

        public int GetTotalChatterCount()
        {
            int c = 0;
            for (int i = 0; i < ButtonCount; i++) c += ChatterCount[i];
            return c;
        }
    }
}
