#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    [DisallowMultipleComponent]
    public sealed class BoilingOilSpoutHazard : MonoBehaviour
    {
        [SerializeField] private float cyclePeriod = 4.6f;
        [SerializeField] private float warnSec = 0.85f;
        [SerializeField] private float pourSec = 1.30f;
        [SerializeField] private float columnWidth = 1.65f;
        [SerializeField] private float columnHeight = 5.2f;
        [SerializeField] private SpriteRenderer oilColumnRenderer;

        private float cycleTime;
        private float nextDamageAt;
        private int oilDamage;
        private float oilInterval;
        private bool diverted;

        public bool IsDiverted => diverted;
        public bool IsPouring => !diverted && cycleTime >= (cyclePeriod - pourSec);

        public void Configure(SpriteRenderer columnVisual, float period = 4.6f)
        {
            oilColumnRenderer = columnVisual;
            cyclePeriod = Mathf.Max(2.5f, period);
        }

        public void DivertOntoDefenders(GameObject instigator)
        {
            if (diverted)
                return;
            diverted = true;
            if (oilColumnRenderer)
                oilColumnRenderer.enabled = false; // Completely shut off front boiling-oil stream!

            Vector2 splashCenter = (Vector2)transform.position + new Vector2(3.6f, 0.25f);
            Collider2D[] hits = Physics2D.OverlapCircleAll(splashCenter + new Vector2(0f, 1.15f), 4.8f);
            for (int i = 0; i < hits.Length; i++)
            {
                ModularEnemyActor enemy = hits[i].GetComponentInParent<ModularEnemyActor>();
                if (enemy && enemy.IsAlive)
                    enemy.ApplyDamage(new DamagePayload(38, 24, Vector2.right, 5f, true, 0, 2, instigator, false));
            }
            WaterShockwaveBus.EmitShockwave(splashCenter.x, 4.8f, 0.65f);
            EncounterSignalBus.Publish(new EncounterSignal("orleans.oil_valve_divert", splashCenter, 4.8f, instigator, "gatehouse"));
        }

        private void Update() => StepHazard(Time.deltaTime);

        public void StepHazard(float dt)
        {
            if (diverted || dt <= 0f)
                return;

            cycleTime = (cycleTime + dt) % cyclePeriod;
            float pourStart = cyclePeriod - pourSec;
            float warnStart = pourStart - warnSec;

            if (oilColumnRenderer)
            {
                if (cycleTime >= pourStart)
                {
                    oilColumnRenderer.enabled = true;
                    oilColumnRenderer.color = Color.white;
                }
                else if (cycleTime >= warnStart)
                {
                    oilColumnRenderer.enabled = true;
                    float blink = 0.24f + 0.20f * Mathf.Sin(Time.time * 24f);
                    oilColumnRenderer.color = new Color(1f, 0.84f, 0.52f, blink);
                }
                else
                {
                    oilColumnRenderer.enabled = false;
                }
            }

            if (cycleTime >= pourStart && Time.time >= nextDamageAt)
            {
                Vector2 boxCenter = (Vector2)transform.position + new Vector2(0f, columnHeight * 0.5f);
                Collider2D[] hits = Physics2D.OverlapBoxAll(boxCenter, new Vector2(columnWidth, columnHeight), 0f);
                for (int i = 0; i < hits.Length; i++)
                {
                    if (!hits[i].CompareTag("Player"))
                        continue;
                    if (hits[i].TryGetComponent(out IDamageable dmg))
                    {
                        if (oilDamage == 0)
                        {
                            var data = GameDataLoader.LoadAll();
                            oilDamage = data.GetEnemy("enm_e2_orl_oil_cart").attackDamage;
                            oilInterval = GameDataLoader.BalancePreview
                                ? data.Stages.heroCombatRules.previewAreaIntervalSeconds : DamageRules.SharedHazardLockoutSec;
                        }
                        DamageRules.ApplyHostileDamage(dmg, Vector2.left, 5.5f, gameObject,
                            poiseDamage: 10, hitstopFrames: 2, damage: oilDamage);
                        nextDamageAt = Time.time + oilInterval;
                        break;
                    }
                }
            }
        }
    }
}
