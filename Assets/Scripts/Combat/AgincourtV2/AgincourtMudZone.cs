#nullable disable

using System.Collections.Generic;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    /// <summary>
    /// Marks a deep-mud slowdown zone (0.55x grounded TerrainSpeedMultiplier) OR dry-deck override (DryDeck > MudZone).
    /// Airborne heroes always run at 1.0x and jumpSpeed is NEVER modified; MoveSpeedMultiplier (bow aim) stays independent.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class AgincourtMudZone : MonoBehaviour
    {
        private static readonly List<AgincourtMudZone> ActiveZones = new List<AgincourtMudZone>(16);

        [SerializeField] private bool isDryDeckOverride;
        [SerializeField] private float mudMultiplier = 0.55f;

        private BoxCollider2D zoneCollider;
        public bool IsDryDeckOverride => isDryDeckOverride;
        public float MudMultiplier => EpochOfWar.Core.GameDataLoader.BalancePreview
            ? AgincourtV2RulesData.Load().trialMud : mudMultiplier;

        private void Awake() => zoneCollider = GetComponent<BoxCollider2D>();

        private void OnEnable()
        {
            if (!zoneCollider) zoneCollider = GetComponent<BoxCollider2D>();
            if (!ActiveZones.Contains(this)) ActiveZones.Add(this);
        }

        private void OnDisable() => ActiveZones.Remove(this);

        public void Configure(bool dryOverride, float multiplier = 0.55f)
        {
            isDryDeckOverride = dryOverride;
            mudMultiplier = Mathf.Clamp(multiplier, 0.3f, 1.0f);
            if (!zoneCollider) zoneCollider = GetComponent<BoxCollider2D>();
            if (zoneCollider) zoneCollider.isTrigger = true;
        }

        public static bool IsPointInMud(Vector2 worldPos)
        {
            bool inMud = false;
            for (int i = 0; i < ActiveZones.Count; i++)
            {
                AgincourtMudZone z = ActiveZones[i];
                if (!z || !z.zoneCollider || !z.zoneCollider.enabled) continue;
                if (!z.zoneCollider.bounds.Contains(new Vector3(worldPos.x, worldPos.y, z.transform.position.z))) continue;
                if (z.isDryDeckOverride) return false;
                inMud = true;
            }
            return inMud;
        }

        public static float ResolveTerrainMultiplier(HeroMovementController hero)
        {
            if (!hero) return 1f;
            if (!hero.IsGrounded)
            {
                hero.TerrainSpeedMultiplier = 1f;
                return 1f;
            }
            float mul = ResolvePointMultiplier(hero.transform.position);
            hero.TerrainSpeedMultiplier = mul;
            return mul;
        }

        public static float ResolvePointMultiplier(Vector2 worldPos)
        {
            float slowest = 1f;
            bool inMud = false;
            for (int i = 0; i < ActiveZones.Count; i++)
            {
                AgincourtMudZone z = ActiveZones[i];
                if (!z || !z.zoneCollider || !z.zoneCollider.enabled) continue;
                if (!z.zoneCollider.bounds.Contains(new Vector3(worldPos.x, worldPos.y, z.transform.position.z))) continue;
                if (z.isDryDeckOverride) return 1f;
                inMud = true;
                slowest = Mathf.Min(slowest, Mathf.Clamp(z.MudMultiplier, 0.3f, 1.0f));
            }
            return inMud ? slowest : 1f;
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (other && other.TryGetComponent(out HeroMovementController hero))
                ResolveTerrainMultiplier(hero);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other && other.TryGetComponent(out HeroMovementController hero))
                ResolveTerrainMultiplier(hero);
        }
    }
}
