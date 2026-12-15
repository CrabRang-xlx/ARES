#nullable disable

using EpochOfWar.Combat.Modular;
using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat.AcreV2
{
    /// <summary>
    /// M3 Acre Sea-Fire Bucket Chain: shooting ChainAnchor severs the iron latch, dropping the Greek-fire cask
    /// into the harbor (-1.35u) to ignite the SeaFireWall and force the 2 landing boats into Retreat!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AcreSeaFireBucketChain : MonoBehaviour, IInteractiveMechanism
    {
        [SerializeField] private Transform bucketVisual;
        [SerializeField] private GameObject chainVisual;
        [SerializeField] private float seaSurfaceY = -1.35f;
        [SerializeField] private float severDelaySec = 0.10f;

        private int state; // 0=Armed, 1=Severed, 2=Falling, 3=Spent
        private float timer;
        private float fallSpeed;

        public WeakPointTag MechanismTag => WeakPointTag.ChainAnchor;
        public int State => state;
        public bool IsSpent => state == 3;

        public void Configure(Transform bucket, GameObject chain, float seaY = -1.35f, float severSec = 0.10f)
        {
            bucketVisual = bucket;
            chainVisual = chain;
            seaSurfaceY = seaY;
            severDelaySec = severSec;
        }

        public bool CanTrigger(MechanismTriggerKind trigger)
        {
            return state == 0 && trigger is MechanismTriggerKind.CrossbowShot or MechanismTriggerKind.WarhammerSlam
                or MechanismTriggerKind.HeavyMelee or MechanismTriggerKind.ExplosionBlast;
        }

        public bool TriggerMechanism(MechanismTriggerKind trigger, Vector2 hitPoint, Vector2 direction, GameObject instigator)
        {
            if (!CanTrigger(trigger))
                return false;
            state = 1;
            timer = severDelaySec;
            if (chainVisual) chainVisual.SetActive(false);
            EncounterSignalBus.Publish(new EncounterSignal("acre.drawbridge_latch", transform.position, 4f, instigator));
            return true;
        }

        private void Update() => StepBucket(Time.deltaTime);

        public void StepBucket(float dt)
        {
            if (dt <= 0f || state == 0 || state == 3)
                return;

            if (state == 1)
            {
                timer -= dt;
                if (timer <= 0f)
                {
                    state = 2;
                    fallSpeed = 3.0f;
                }
                return;
            }

            if (state == 2)
            {
                fallSpeed = Mathf.Min(22f, fallSpeed + 26f * dt);
                Transform target = bucketVisual ? bucketVisual : transform;
                Vector3 p = target.position;
                p.y -= fallSpeed * dt;
                target.position = p;
                if (p.y <= seaSurfaceY)
                {
                    state = 3;
                    WaterShockwaveBus.EmitShockwave(p.x, 6.4f, 0.85f);
                    // Tactical Greek-fire splash scorches cliff battery enemies near the drop zone!
                    Collider2D[] hits = Physics2D.OverlapCircleAll(new Vector2(p.x + 4.5f, 8.2f), 7.5f);
                    for (int i = 0; i < hits.Length; i++)
                    {
                        ModularEnemyActor enemy = hits[i].GetComponentInParent<ModularEnemyActor>();
                        if (enemy && enemy.IsAlive)
                            enemy.ApplyDamage(new DamagePayload(44, 30, Vector2.right, 5.5f, true, 0, 2, gameObject, false));
                    }
                    EncounterSignalBus.Publish(new EncounterSignal("acre.bucket_impact", new Vector2(p.x, seaSurfaceY), 10f, gameObject));
                    if (bucketVisual) bucketVisual.gameObject.SetActive(false);
                }
            }
        }
    }
}
