#nullable disable

using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat.AcreV2
{
    /// <summary>
    /// M1 Acre Heat Plume thermal updraft: adds +1.8u apex height ONCE per ascending jump (non-stacking),
    /// enabling the S2 cliff climb (A2 -> A3, Δh=4.2u) without altering base jump physics elsewhere.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class AcreHeatPlume : MonoBehaviour
    {
        [SerializeField] private float apexBonusHeight = 1.80f;
        [SerializeField] private float rearmDelaySec = 0.25f;

        private float cooldown;
        public float ApexBonusHeight => apexBonusHeight;

        public void Configure(float bonusHeight)
        {
            apexBonusHeight = Mathf.Max(0.2f, bonusHeight);
        }

        private void Update()
        {
            if (cooldown > 0f)
                cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
        }

        public bool TryBoostHero(HeroMovementController hero)
        {
            if (!hero || cooldown > 0f)
                return false;
            if (hero.ApplyApexBonusOnce(apexBonusHeight))
            {
                cooldown = rearmDelaySec;
                EncounterSignalBus.Publish(new EncounterSignal("acre.heat_plume", transform.position, 2.5f, gameObject));
                return true;
            }
            return false;
        }

        public void ResetCooldownForTests() => cooldown = 0f;

        private void OnTriggerStay2D(Collider2D other)
        {
            if (other && other.TryGetComponent(out HeroMovementController hero))
                TryBoostHero(hero);
        }
    }
}
