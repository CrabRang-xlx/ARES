#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat.AgincourtV2
{
    public enum AgincourtStormPhase
    {
        Calm,
        Flash,
        Afterglow
    }

    /// <summary>
    /// 6.0s natural storm lightning silhouette theater (NO magic/summons):
    /// Calm (0..5.55s) -> Flash (5.55..5.77s reveals trench silhouettes, ZERO damage by default) -> Afterglow.
    /// If a downed iron-shod flagpole lands in the puddle (188.5..193.5), the next natural Flash conducts
    /// through the puddle (5.0u radius: profile damage to Hero via DamageRules, 40 enemy friendly-fire)!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AgincourtStormTheater : MonoBehaviour
    {
        [SerializeField] private GameObject[] silhouetteObjects = new GameObject[0];
        [SerializeField] private Vector2 puddleCenter = new Vector2(191.0f, 0f);
        [SerializeField] private float puddleRadius = 5.0f;

        private AgincourtV2RulesData rules;
        private float clock;
        private AgincourtStormPhase phase = AgincourtStormPhase.Calm;
        private bool poleConducting;
        private int remainingConductStrikes;
        private bool crackleWarned;
        private Vector2 polePoint;
        private bool struckThisFlash;
        private bool subscribed;

        public AgincourtStormPhase CurrentPhase => phase;
        public bool SilhouettesVisible => phase == AgincourtStormPhase.Flash;
        public bool HasConductingPole => poleConducting;
        public int ConductedStrikeCount { get; private set; }

        private void Awake() => rules = AgincourtV2RulesData.Load();
        private void OnEnable() => EnsureSubscribed();
        private void OnDisable() => Unsubscribe();
        private void OnDestroy() => Unsubscribe();

        private void EnsureSubscribed()
        {
            if (subscribed) return;
            subscribed = true;
            EncounterSignalBus.OnSignalPublished += OnSignal;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            EncounterSignalBus.OnSignalPublished -= OnSignal;
        }

        public void Configure(GameObject[] silhouettes, Vector2 puddlePos, float radius = 5.0f)
        {
            silhouetteObjects = silhouettes ?? new GameObject[0];
            puddleCenter = puddlePos;
            puddleRadius = Mathf.Max(1f, radius);
            SetSilhouettes(false);
            EnsureSubscribed();
        }

        public void RegisterConductingPole(Vector2 worldPos)
        {
            if (Vector2.Distance(worldPos, puddleCenter) <= puddleRadius)
            {
                poleConducting = true;
                remainingConductStrikes = 2;
                crackleWarned = false;
                polePoint = worldPos;
            }
        }

        private void OnSignal(EncounterSignal signal)
        {
            if (signal.Kind == "agincourt.pole_fallen")
                RegisterConductingPole(signal.Position);
        }

        private void Update() => StepStorm(Time.deltaTime);

        public void StepStorm(float dt, HeroVitalsAndFervor overrideHero = null)
        {
            if (dt <= 0f) return;
            rules ??= AgincourtV2RulesData.Load();
            float cycle = Mathf.Max(1f, rules.stormCycleSec);
            clock = Mathf.Repeat(clock + dt, cycle);

            AgincourtStormPhase next;
            if (clock < rules.stormFlashStartSec) next = AgincourtStormPhase.Calm;
            else if (clock <= rules.stormFlashEndSec) next = AgincourtStormPhase.Flash;
            else next = AgincourtStormPhase.Afterglow;

            if (poleConducting && !crackleWarned && clock >= rules.stormFlashStartSec - 0.85f && clock < rules.stormFlashStartSec)
            {
                crackleWarned = true;
                EncounterSignalBus.Publish(new EncounterSignal("agincourt.puddle_crackling", polePoint, puddleRadius, gameObject));
            }

            if (next != phase)
            {
                phase = next;
                SetSilhouettes(phase == AgincourtStormPhase.Flash);
                if (phase == AgincourtStormPhase.Flash)
                {
                    struckThisFlash = false;
                    crackleWarned = false;
                    if (poleConducting)
                        ExecutePuddleConduction(overrideHero);
                }
            }
        }

        private void ExecutePuddleConduction(HeroVitalsAndFervor overrideHero)
        {
            if (struckThisFlash) return;
            struckThisFlash = true;
            ConductedStrikeCount++;
            if (remainingConductStrikes > 0)
            {
                remainingConductStrikes--;
                if (remainingConductStrikes <= 0)
                    poleConducting = false;
            }

            WaterShockwaveBus.RaiseHeavyImpact(0.42f, Vector2.down);
            EncounterSignalBus.Publish(new EncounterSignal("agincourt.puddle_lightning", polePoint, puddleRadius, gameObject));

            HeroVitalsAndFervor hero = overrideHero ? overrideHero : FindAnyObjectByType<HeroVitalsAndFervor>();
            if (hero && hero.IsAlive && Vector2.Distance(hero.transform.position, polePoint) <= puddleRadius)
            {
                DamageRules.ApplyHostileDamage(hero, Vector2.up, 4.5f, gameObject, damage: rules.previewLightning);
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(polePoint, puddleRadius);
            for (int i = 0; i < hits.Length; i++)
            {
                ModularEnemyActor enemy = hits[i].GetComponentInParent<ModularEnemyActor>();
                if (!enemy || !enemy.IsAlive) continue;
                enemy.ApplyDamage(new DamagePayload(rules.puddleEnemyLightningDamage, 28, Vector2.up, 4f, true, 0, 2, gameObject, false));
            }
        }

        private void SetSilhouettes(bool visible)
        {
            if (silhouetteObjects == null) return;
            for (int i = 0; i < silhouetteObjects.Length; i++)
            {
                if (silhouetteObjects[i])
                    silhouetteObjects[i].SetActive(visible);
            }
        }
    }
}
