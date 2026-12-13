#nullable disable

using System;
using UnityEngine;

namespace EpochOfWar.Core
{
    public static class WaterShockwaveBus
    {
        public const int MaxShockwaves = 8;

        private static readonly int ShockwavesId = Shader.PropertyToID("_WaterShockwaves");
        private static readonly int ShockwaveCountId = Shader.PropertyToID("_WaterShockwaveCount");
        private static readonly int WaterNowTimeId = Shader.PropertyToID("_WaterNowTime");
        private static readonly int WaterLineId = Shader.PropertyToID("_WaterLineWorldY");
        private static readonly int ReflectionEnabledId = Shader.PropertyToID("_WaterReflectionEnabled");
        private static readonly int ReflectionConfiguredId = Shader.PropertyToID("_WaterReflectionConfigured");
        private static readonly Vector4[] Slots = new Vector4[MaxShockwaves];

        private static int nextSlot;

        public static int ActiveSlotCount { get; private set; }
        public static event Action<float, Vector2> OnHeavyImpact;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Initialize()
        {
            Reset();
            OnHeavyImpact = null;
        }

        public static void Reset()
        {
            Array.Clear(Slots, 0, MaxShockwaves);
            nextSlot = 0;
            ActiveSlotCount = 0;
        }

        public static void EmitShockwave(float worldX, float maxRadius = 6f, float strength = 1f, float nowTime = -1f)
        {
            float startTime = nowTime < 0f ? Time.time : nowTime;
            Slots[nextSlot] = new Vector4(worldX, startTime, maxRadius, strength);
            nextSlot = (nextSlot + 1) % MaxShockwaves;
            if (ActiveSlotCount < MaxShockwaves)
                ActiveSlotCount++;
        }

        public static Vector4[] GetShockwavesSnapshot()
        {
            var snapshot = new Vector4[MaxShockwaves];
            Array.Copy(Slots, snapshot, MaxShockwaves);
            return snapshot;
        }

        public static void PushToShaders(float waterLineWorldY, bool enabled = true)
        {
            Shader.SetGlobalFloat(WaterNowTimeId, Time.time);
            Shader.SetGlobalVectorArray(ShockwavesId, Slots);
            Shader.SetGlobalInt(ShockwaveCountId, ActiveSlotCount);
            Shader.SetGlobalFloat(WaterLineId, waterLineWorldY);
            Shader.SetGlobalFloat(ReflectionEnabledId, enabled ? 1f : 0f);
            Shader.SetGlobalFloat(ReflectionConfiguredId, 1f);
        }

        public static void RaiseHeavyImpact(float trauma, Vector2 direction)
        {
            OnHeavyImpact?.Invoke(trauma, direction);
        }
    }
}
