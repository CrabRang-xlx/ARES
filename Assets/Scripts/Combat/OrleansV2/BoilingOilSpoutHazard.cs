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
                oilColumnRenderer.color = new Color(1f, 0.56f, 0.16f, 0.45f);

            Vector2 splashCenter = (Vector2)transform.position + new Vector2(2.6f, 1.4f);
            Collider2D[] hits = Physics2D.OverlapCircleAll(splashCenter, 3.6f);
            for (int i = 0; i < hits.Length; i++)
            {
                ModularEnemyActor enemy = hits[i].GetComponentInParent<ModularEnemyActor>();
                if (enemy && enemy.IsAlive)
                    enemy.ApplyDamage(new DamagePayload(34, 24, Vector2.right, 5f, true, 0, 2, instigator, false));
            }
            WaterShockwaveBus.EmitShockwave(splashCenter.x, 4.5f, 0.6f);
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
                    oilColumnRenderer.color = new Color(1f, 0.68f, 0.16f, 0.92f);
                }
                else if (cycleTime >= warnStart)
                {
                    oilColumnRenderer.enabled = true;
                    float blink = 0.25f + 0.25f * Mathf.Sin(Time.time * 28f);
                    oilColumnRenderer.color = new Color(1f, 0.86f, 0.45f, blink);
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
                        DamageRules.ApplyHostileDamage(dmg, Vector2.left, 5.5f, gameObject, poiseDamage: 10, hitstopFrames: 2);
                        nextDamageAt = Time.time + DamageRules.SharedHazardLockoutSec;
                        break;
                    }
                }
            }
        }
    }
}
