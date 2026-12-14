#nullable disable

using System;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Rendering
{
    /// <summary>
    /// 《河下安魂》 Orléans V2 Signature Bottom Theater (replacing copy-pasted ships!).
    /// Coordinates half-submerged Drowned Cathedral Bells in the glassy black Loire mirror:
    /// - Emits rhythmic low-amplitude rain-current ripples
    /// - Tolls with bronze shimmer & expanding concentric water shockwaves when foes splash down,
    ///   milestones trigger, or the Hero calls E Fervor Volley!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OrleansDrownedBellTheater : MonoBehaviour
    {
        [SerializeField] private Transform[] drownedBells = Array.Empty<Transform>();
        [SerializeField] private float ambientRippleIntervalSec = 2.8f;

        private float nextAmbientRippleAt;
        private float tollFlashUntil;
        private Transform tollingBell;

        public int BellCount => drownedBells != null ? drownedBells.Length : 0;

        public void ConfigureBells(Transform[] bells)
        {
            drownedBells = bells ?? Array.Empty<Transform>();
        }

        private void OnEnable()
        {
            EncounterSignalBus.OnSignalPublished += HandleSignal;
            NavalArcherVolleyBus.OnVolleyRequested += HandleVolley;
        }

        private void OnDisable()
        {
            EncounterSignalBus.OnSignalPublished -= HandleSignal;
            NavalArcherVolleyBus.OnVolleyRequested -= HandleVolley;
        }

        private void Update()
        {
            if (drownedBells == null || drownedBells.Length == 0)
                return;

            if (Application.isPlaying && Time.time >= nextAmbientRippleAt)
            {
                nextAmbientRippleAt = Time.time + Mathf.Max(1.0f, ambientRippleIntervalSec);
                int idx = Mathf.FloorToInt(Time.time) % drownedBells.Length;
                if (drownedBells[idx])
                    WaterShockwaveBus.EmitShockwave(drownedBells[idx].position.x, 3.0f, 0.28f);
            }

            if (tollingBell && tollingBell.TryGetComponent(out SpriteRenderer sr))
            {
                bool active = Time.time < tollFlashUntil;
                sr.color = active
                    ? Color.Lerp(Color.white, new Color(1f, 0.88f, 0.56f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 22f))
                    : Color.white;
                if (!active)
                    tollingBell = null;
            }
        }

        public void TollNearestBell(float worldX, float shockRadius = 6.2f, float strength = 0.82f)
        {
            if (drownedBells == null || drownedBells.Length == 0)
                return;

            Transform best = null;
            float bestDist = float.PositiveInfinity;
            for (int i = 0; i < drownedBells.Length; i++)
            {
                if (!drownedBells[i]) continue;
                float d = Mathf.Abs(drownedBells[i].position.x - worldX);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = drownedBells[i];
                }
            }
            if (!best)
                return;

            tollingBell = best;
            tollFlashUntil = Time.time + 1.35f;
            WaterShockwaveBus.EmitShockwave(best.position.x, shockRadius, strength);
        }

        private void HandleSignal(EncounterSignal signal)
        {
            if (signal.Kind is "theater.splashdown" or "theater.milestone")
                TollNearestBell(signal.Position.x, 6.8f, 0.88f);
        }

        private void HandleVolley(NavalVolleyRequest request)
        {
            TollNearestBell(request.Origin.x, 5.4f, 0.68f);
        }
    }
}
