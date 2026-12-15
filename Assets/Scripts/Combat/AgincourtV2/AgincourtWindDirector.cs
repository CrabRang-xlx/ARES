#nullable disable

using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    public enum AgincourtWindPhase
    {
        TailwindGust,
        Lull,
        HeadwindGust
    }

    public readonly struct AgincourtWindSample
    {
        public readonly AgincourtWindPhase Phase;
        public readonly float WindDir;
        public readonly float AirDriftX;
        public readonly float WestArrowSpeedMul;

        public AgincourtWindSample(AgincourtWindPhase phase, float windDir, float airDriftX, float westArrowSpeedMul)
        {
            Phase = phase;
            WindDir = windDir;
            AirDriftX = airDriftX;
            WestArrowSpeedMul = westArrowSpeedMul;
        }
    }

    /// <summary>
    /// 7s storm wind cycle (4s TailwindGust -> 3s Lull -> 4s HeadwindGust -> 3s Lull = 14s full alternation).
    /// Applies +/-20% baseMoveSpeed airborne drift and 0.80x headwind arrow speed, while LeeZone (124..159)
    /// suppresses HeadwindGust so mandatory S4 jumps J1-J3 always remain fair!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AgincourtWindDirector : MonoBehaviour
    {
        [SerializeField] private HeroMovementController hero;
        private AgincourtV2RulesData rules;
        private float clock;

        public float Clock => clock;

        private void Awake() => rules = AgincourtV2RulesData.Load();

        public void Configure(HeroMovementController targetHero)
        {
            hero = targetHero;
            rules = AgincourtV2RulesData.Load();
        }

        private void Update() => StepWind(Time.deltaTime);

        public void StepWind(float dt)
        {
            if (dt <= 0f) return;
            clock += dt;
            if (hero)
            {
                AgincourtWindSample s = Sample(hero.transform.position.x, hero.BaseMoveSpeed);
                hero.AirWindDriftX = s.AirDriftX;
                AgincourtMudZone.ResolveTerrainMultiplier(hero);
            }
        }

        public AgincourtWindSample Sample(float worldX, float baseMoveSpeed = 7f)
        {
            rules ??= AgincourtV2RulesData.Load();
            float halfCycle = Mathf.Max(1f, rules.windCycleSec);
            float fullCycle = halfCycle * 2f;
            float t = Mathf.Repeat(clock, fullCycle);

            AgincourtWindPhase phase;
            float dir;
            if (t < rules.windGustSec)
            {
                phase = AgincourtWindPhase.TailwindGust;
                dir = 1f;
            }
            else if (t < halfCycle)
            {
                phase = AgincourtWindPhase.Lull;
                dir = 0f;
            }
            else if (t < halfCycle + rules.windGustSec)
            {
                phase = AgincourtWindPhase.HeadwindGust;
                dir = -1f;
            }
            else
            {
                phase = AgincourtWindPhase.Lull;
                dir = 0f;
            }

            // LeeZone (124..159) shields S4 mandatory jumps J1-J3 from headwind while keeping tailwind intact!
            if (phase == AgincourtWindPhase.HeadwindGust && worldX >= rules.leeZoneMinX && worldX <= rules.leeZoneMaxX)
            {
                phase = AgincourtWindPhase.Lull;
                dir = 0f;
            }

            float airDrift = dir * baseMoveSpeed * rules.windAirBiasFraction;
            // Westward ridge arrow (-1) flying against Eastward TailwindGust (+1) slows to 0.80x
            float westArrowMul = dir > 0f ? rules.windHeadArrowSpeedMul : 1f;
            return new AgincourtWindSample(phase, dir, airDrift, westArrowMul);
        }
    }
}
