#nullable disable

using System;
using UnityEngine;

namespace EpochOfWar.Player
{
    internal static class HeroCombatTime
    {
        private const float HitstopFramesPerSecond = 60f;

        private static MonoBehaviour hitstopOwner;
        private static MonoBehaviour slowOwner;
        private static double hitstopUntil;
        private static double slowUntil;
        private static float previousScale;
        private static float slowScale;

        internal static bool IsInHitstop => hitstopOwner;

        internal static void HitstopFrames(MonoBehaviour owner, int frames) =>
            Hitstop(owner, frames / HitstopFramesPerSecond);

        internal static void Hitstop(MonoBehaviour owner, float seconds)
        {
            if (seconds <= 0f)
                return;

            Tick();
            double now = Time.unscaledTimeAsDouble;
            double end = now + seconds;
            if (hitstopOwner)
            {
                if (slowOwner)
                    slowUntil += Math.Max(0d, end - hitstopUntil);
                hitstopUntil = Math.Max(hitstopUntil, end);
                return;
            }

            if (Time.timeScale <= 0f)
                return;

            previousScale = Time.timeScale;
            if (slowOwner)
                slowUntil += seconds;
            hitstopOwner = owner;
            hitstopUntil = end;
            Time.timeScale = 0f;
        }

        internal static void Slow(MonoBehaviour owner, float scale, float seconds)
        {
            if (seconds <= 0f)
                return;

            Tick();
            slowOwner = owner;
            slowScale = scale;
            slowUntil = (hitstopOwner ? hitstopUntil : Time.unscaledTimeAsDouble) + seconds;
            if (!hitstopOwner)
                Time.timeScale = slowScale;
        }

        internal static void Tick()
        {
            double now = Time.unscaledTimeAsDouble;
            if (slowOwner && now >= slowUntil)
            {
                slowOwner = null;
                previousScale = 1f;
                if (!hitstopOwner)
                    Time.timeScale = 1f;
            }

            if (hitstopOwner && now >= hitstopUntil)
                EndHitstop();
        }

        internal static void Release(MonoBehaviour owner)
        {
            if (owner == slowOwner)
            {
                slowOwner = null;
                previousScale = 1f;
                if (!hitstopOwner)
                    Time.timeScale = 1f;
            }

            if (owner == hitstopOwner)
            {
                if (slowOwner)
                    slowUntil -= Math.Max(0d, hitstopUntil - Time.unscaledTimeAsDouble);
                EndHitstop();
            }
        }

        private static void EndHitstop()
        {
            if (Time.timeScale == 0f)
                Time.timeScale = slowOwner ? slowScale : previousScale;
            hitstopOwner = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            hitstopOwner = null;
            slowOwner = null;
            hitstopUntil = 0d;
            slowUntil = 0d;
            previousScale = 1f;
            slowScale = 1f;
            Time.timeScale = 1f;
        }
    }
}
