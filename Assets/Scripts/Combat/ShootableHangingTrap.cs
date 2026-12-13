using System.Collections.Generic;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    public sealed class ShootableHangingTrap : MonoBehaviour, IShootableTarget
    {
        [SerializeField] private Transform cauldron;
        [SerializeField] private SpriteRenderer ropeVisual;
        [SerializeField] private Collider2D ropeHitCollider;
        [SerializeField] private Transform impactProbe;
        [SerializeField, Min(0.1f)] private float maxFallDistance = 18f;
        [SerializeField, Min(0.1f)] private float fallAcceleration = 30f;
        [SerializeField, Min(0.1f)] private float blastRadius = 3.8f;
        [SerializeField, Min(1)] private int blastDamage = 45;
        [SerializeField, Min(0)] private int blastPoiseDamage = 60;

        private readonly List<Collider2D> blastHits = new List<Collider2D>(16);
        private readonly HashSet<IDamageable> damaged = new HashSet<IDamageable>();
        private ContactFilter2D groundFilter;
        private ContactFilter2D enemyFilter;
        private SpriteRenderer cauldronArt;
        private GameObject shooter;
        private float fallSpeed;
        private float fallen;
        private bool ropeCut;

        public bool IsShootableActive => isActiveAndEnabled && cauldron && !ropeCut;
        public bool HasExploded { get; private set; }

        private void Awake()
        {
            if (!ropeHitCollider)
                TryGetComponent(out ropeHitCollider);
            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetLayerMask(LayerMask.GetMask("Ground", "OneWayPlatform"));
            enemyFilter = new ContactFilter2D { useTriggers = true };
            enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
        }

        public bool OnShotByHeroArrow(Vector2 hitPoint, Vector2 arrowDirection, GameObject shooter)
        {
            if (!IsShootableActive)
                return false;

            ropeCut = true;
            this.shooter = shooter;
            cauldronArt = cauldron.GetComponentInChildren<SpriteRenderer>();
            if (ropeHitCollider)
                ropeHitCollider.enabled = false;
            if (ropeVisual)
                ropeVisual.enabled = false;
            CombatEventBus.RaiseCombatSound(CombatSound.RopeSnap);
            return true;
        }

        private void FixedUpdate()
        {
            if (ropeCut && !HasExploded && cauldron)
                AdvanceFall(Time.fixedDeltaTime);
        }

        private void AdvanceFall(float deltaTime)
        {
            float distance = Mathf.Min(fallSpeed * deltaTime + 0.5f * fallAcceleration * deltaTime * deltaTime,
                maxFallDistance - fallen);
            fallSpeed += fallAcceleration * deltaTime;
            Vector3 probe = impactProbe ? impactProbe.position : cauldron.position;
            if (!impactProbe && cauldronArt)
                probe.y = cauldronArt.bounds.min.y;
            RaycastHit2D hit = gameObject.scene.GetPhysicsScene2D().Raycast(probe, Vector2.down, distance, groundFilter);
            float travelled = hit.collider ? hit.distance : distance;
            cauldron.position += Vector3.down * travelled;
            fallen += travelled;
            if (hit.collider || fallen >= maxFallDistance)
                Explode(probe + Vector3.down * travelled);
        }

        private void Explode(Vector3 position)
        {
            HasExploded = true;
            gameObject.scene.GetPhysicsScene2D().OverlapCircle(position, blastRadius, enemyFilter, blastHits);
            foreach (Collider2D hit in blastHits)
            {
                if (!hit)
                    continue;

                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (target == null || target is HeroVitalsAndFervor || !target.IsAlive || !damaged.Add(target))
                    continue;

                Vector2 direction = (hit.bounds.center - position).normalized;
                target.ApplyDamage(new DamagePayload(blastDamage, blastPoiseDamage, direction, 0f,
                    true, 0, 0, shooter, true));
            }
            damaged.Clear();
            blastHits.Clear();

            if (shooter && shooter.TryGetComponent(out CombatFeedbackDirector feedback))
                feedback.ShowPitchFire(position, blastRadius);
            CombatEventBus.RaiseCombatSound(CombatSound.BoulderImpact);
            WaterShockwaveBus.RaiseHeavyImpact(0.55f, Vector2.down);
            cauldron.gameObject.SetActive(false);
        }
    }
}
