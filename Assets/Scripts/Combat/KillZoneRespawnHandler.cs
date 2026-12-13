#nullable disable

using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    public sealed class KillZoneRespawnHandler : MonoBehaviour
    {
        private int playerLayer = -1;
        private HeroVitalsAndFervor lastHero;
        private double lastRespawnStep;

        private void Awake() => playerLayer = LayerMask.NameToLayer("Player");

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (playerLayer < 0)
                playerLayer = LayerMask.NameToLayer("Player");
            if (other.gameObject.layer != playerLayer)
                return;

            var hero = other.GetComponentInParent<HeroVitalsAndFervor>();
            double now = Time.fixedTimeAsDouble;
            if (!hero || !hero.IsAlive || (hero == lastHero && now == lastRespawnStep))
                return;

            lastHero = hero;
            lastRespawnStep = now;
            hero.KillImmediate();
        }
    }
}
