#nullable disable

using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.OrleansV2
{
    [DisallowMultipleComponent]
    public sealed class PushableBatteringRam : MonoBehaviour
    {
        [SerializeField] private Transform heroTransform;
        [SerializeField] private float minX = 18f;
        [SerializeField] private float lockX = 83.2f;
        [SerializeField] private float pushSpeed = 2.85f;
        [SerializeField] private GameObject breachBridgeColliderObject;

        private bool lockedInBreach;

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

            float dx = transform.position.x - heroTransform.position.x;
            float dy = Mathf.Abs(heroTransform.position.y - transform.position.y);
            if (dx >= 1.6f && dx <= 5.4f && dy <= 1.8f)
            {
                Vector3 p = transform.position;
                p.x = Mathf.Clamp(p.x + pushSpeed * dt, minX, lockX);
                transform.position = p;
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
