#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    [DisallowMultipleComponent]
    public sealed class PushableBatteringRam : MonoBehaviour
    {
        [SerializeField] private Transform heroTransform;
        [SerializeField] private float minX = 18f;
        [SerializeField] private float lockX = 83.2f;
        [SerializeField] private float pushSpeed = 3.8f;
        [SerializeField] private GameObject breachBridgeColliderObject;

        private bool lockedInBreach;
        private float nextRamHitAt;

        public bool IsLockedInBreach => lockedInBreach;
        public Bounds RoofShieldBounds => new Bounds(transform.position + new Vector3(0f, 2.25f, 0f), new Vector3(7.6f, 2.8f, 1f));

        public void Configure(Transform hero, float minPosX, float lockPosX, GameObject breachBridgeCollider = null)
        {
            heroTransform = hero;
            minX = minPosX;
            lockX = lockPosX;
            breachBridgeColliderObject = breachBridgeCollider;
        }

        private void Update() => StepPush(Time.deltaTime);

        public void StepPush(float dt)
        {
            if (lockedInBreach || dt <= 0f || !heroTransform)
                return;

            // In real play, only roll forward when the Hero actively pushes east; synthetic Transform tests still work.
            if (heroTransform.TryGetComponent(out HeroMovementController heroMove) && heroMove.HorizontalInput <= 0.05f)
                return;

            float dx = transform.position.x - heroTransform.position.x;
            float dy = Mathf.Abs(heroTransform.position.y - transform.position.y);
            if (dx >= 1.2f && dx <= 5.4f && dy <= 1.8f)
            {
                Vector3 p = transform.position;
                p.x = Mathf.Clamp(p.x + pushSpeed * dt, minX, lockX);
                transform.position = p;

                if (Time.time >= nextRamHitAt)
                {
                    Collider2D[] hits = Physics2D.OverlapBoxAll(new Vector2(p.x + 3.2f, p.y + 1.1f), new Vector2(1.8f, 2.2f), 0f);
                    for (int i = 0; i < hits.Length; i++)
                    {
                        ModularEnemyActor enemy = hits[i].GetComponentInParent<ModularEnemyActor>();
                        if (enemy && enemy.IsAlive)
                        {
                            enemy.ApplyDamage(new DamagePayload(32, 30, Vector2.right, 7.5f, true, 0, 2, gameObject, false));
                            nextRamHitAt = Time.time + 0.35f;
                        }
                    }
                }

                if (p.x >= lockX - 0.05f)
                    LockIntoBreach();
            }
        }

        public void LockIntoBreach()
        {
            if (lockedInBreach)
                return;
            lockedInBreach = true;
            Vector3 p = transform.position;
            p.x = lockX;
            transform.position = p;
            if (breachBridgeColliderObject)
                breachBridgeColliderObject.SetActive(true);
            WaterShockwaveBus.EmitShockwave(lockX + 2f, 5.5f, 0.72f);
            EncounterSignalBus.Publish(new EncounterSignal("theater.milestone", p, 0f, gameObject, "orleans_ram_breach"));
        }
    }
}
