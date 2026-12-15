#nullable disable

using EpochOfWar.Core;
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
        private AgincourtWindPhase lastBroadcastPhase = (AgincourtWindPhase)(-1);
        private float clock;

        public static AgincourtWindDirector ActiveDirector { get; private set; }
        public float Clock => clock;

        private void Awake()
        {
            rules = AgincourtV2RulesData.Load();
            ActiveDirector = this;
        }

        private void OnEnable() => ActiveDirector = this;

        private void OnDisable()
        {
            if (ActiveDirector == this)
                ActiveDirector = null;
        }

        public void Configure(HeroMovementController targetHero)
        {
            hero = targetHero;
            rules = AgincourtV2RulesData.Load();
            ActiveDirector = this;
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

                // Broadcast wind phase changes cleanly via EncounterSignalBus so OrleansLivingBackdrop slants rain visibly!
                if (s.Phase != lastBroadcastPhase)
                {
                    lastBroadcastPhase = s.Phase;
                    float fpsMul = s.Phase == AgincourtWindPhase.Lull ? 0.90f : 1.45f;
                    float slant = s.WindDir > 0f ? -14f : (s.WindDir < 0f ? 14f : 0f);
                    EncounterSignalBus.Publish(new EncounterSignal("weather.wind_state", new Vector2(fpsMul, slant), 0f, gameObject));
                }
            }
        }

        public AgincourtWindSample Sample(float worldX, float baseMoveSpeed = 7f)
        {
            // Never leak S1-S6 wind drift into the untouched Boss Arena (x >= 235)!
            if (worldX >= 235f)
                return new AgincourtWindSample(AgincourtWindPhase.Lull, 0f, 0f, 1f);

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
