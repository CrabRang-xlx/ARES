using EpochOfWar.Core;
using UnityEngine;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class FireArrowProjectile : MonoBehaviour
    {
        internal const float Gravity = -22f;

        [SerializeField] private Color glowTint = new Color(1f, 0.77f, 0.49f);

        private const float AnimationFps = 16f;
        private const float MaxLifetime = 4f;
        private const float ImpactRadius = 0.13f;
        private const float FlashSeconds = 0.10f;
        private const float NearWaterDistance = 0.4f;

        private static readonly int WaterLineId = Shader.PropertyToID("_WaterLineWorldY");
        private static readonly int WaterConfiguredId = Shader.PropertyToID("_WaterReflectionConfigured");
        private static readonly Collider2D[] OverlapHits = new Collider2D[1];
        private static readonly RaycastHit2D[] SweepHits = new RaycastHit2D[1];

        private SpriteRenderer arrowRenderer;
        private ContactFilter2D enemyFilter;
        private ContactFilter2D descendingFilter;
        private Sprite defaultSprite;
        private Sprite[] arrowFrames;
        private Vector3 origin;
        private Vector3 baseScale;
        private Vector2 initialVelocity;
        private float flightTime;
        private float waterShockwaveStrength;
        private double launchedAt;
        private double impactedAt;
        private bool inFlight;
        private bool flashing;

        private void Awake()
        {
            arrowRenderer = GetComponent<SpriteRenderer>();
            defaultSprite = arrowRenderer.sprite;
            baseScale = transform.localScale;
            enemyFilter = new ContactFilter2D { useTriggers = true };
            enemyFilter.SetLayerMask(LayerMask.GetMask("Enemy"));
            descendingFilter = new ContactFilter2D { useTriggers = true };
            descendingFilter.SetLayerMask(LayerMask.GetMask("Ground", "Enemy"));
        }

        public void Launch(Vector3 origin, Vector2 initialVelocity, float targetY, Sprite[] arrowFrames,
            float waterShockwaveStrength = 0f)
        {
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            this.origin = origin;
            this.initialVelocity = initialVelocity;
            this.arrowFrames = arrowFrames;
            this.waterShockwaveStrength = waterShockwaveStrength;
            float discriminant = initialVelocity.y * initialVelocity.y - 2f * Gravity * (origin.y - targetY);
            flightTime = discriminant >= 0f
                ? (-initialVelocity.y - Mathf.Sqrt(discriminant)) / Gravity
                : float.PositiveInfinity;
            if (flightTime <= 0f)
                flightTime = float.PositiveInfinity;

            launchedAt = Time.timeAsDouble;
            inFlight = true;
            flashing = false;
            transform.localScale = baseScale;
            arrowRenderer.color = glowTint;
            arrowRenderer.sprite = defaultSprite;
            SetFrame(0f);
            SetPose(origin, initialVelocity.y);
        }

        private void Update()
        {
            if (!inFlight && !flashing)
                return;

            double now = Time.timeAsDouble;
            float age = (float)(now - launchedAt);
            if (age >= MaxLifetime)
            {
                gameObject.SetActive(false);
                return;
            }

            if (flashing)
            {
                float flashAge = (float)(now - impactedAt);
                if (flashAge >= FlashSeconds)
                    gameObject.SetActive(false);
                else
                    arrowRenderer.color = new Color(1f, 0.84f, 0.48f, 1f - flashAge / FlashSeconds);
                return;
            }

            float t = Mathf.Min(age, flightTime);
            var point = new Vector3(
                origin.x + initialVelocity.x * t,
                origin.y + initialVelocity.y * t + 0.5f * Gravity * t * t,
                origin.z);
            float vy = initialVelocity.y + Gravity * t;
            bool hitCollider = TryGetImpactPoint(transform.position, ref point, vy <= 0f);
            SetPose(point, vy);
            SetFrame(t);

            if (hitCollider || age >= flightTime)
                Impact(now);
        }

        private void OnDisable()
        {
            inFlight = false;
            flashing = false;
        }

        private bool TryGetImpactPoint(Vector2 previous, ref Vector3 point, bool isDescending)
        {
            // While climbing from the foreground Aegean ship deck, only check Enemy hits so arrows clear the stone causeway cleanly.
            ContactFilter2D filter = isDescending ? descendingFilter : enemyFilter;
            Vector2 travel = (Vector2)point - previous;
            float distance = travel.magnitude;
            // Sweep between samples so a long frame cannot skip through a thin collider.
            if (distance > 0f && Physics2D.CircleCast(previous, ImpactRadius, travel / distance, filter,
                    SweepHits, distance) > 0)
            {
                Vector2 hit = SweepHits[0].centroid;
                point.x = hit.x;
                point.y = hit.y;
                return true;
            }

            return Physics2D.OverlapCircle(point, ImpactRadius, filter, OverlapHits) > 0;
        }

        private void Impact(double now)
        {
            inFlight = false;
            Vector3 point = transform.position;
            if (waterShockwaveStrength > 0f && Shader.GetGlobalFloat(WaterConfiguredId) > 0f &&
                Mathf.Abs(point.y - Shader.GetGlobalFloat(WaterLineId)) <= NearWaterDistance)
                WaterShockwaveBus.EmitShockwave(point.x, 2f, waterShockwaveStrength);

            impactedAt = now;
            flashing = true;
            transform.localScale = baseScale * 1.45f;
            arrowRenderer.color = new Color(1f, 0.93f, 0.69f);
        }

        private void SetFrame(float time)
        {
            if (arrowFrames == null || arrowFrames.Length == 0)
                return;

            var sprite = arrowFrames[(int)(time * AnimationFps) % arrowFrames.Length];
            if (sprite && arrowRenderer.sprite != sprite)
                arrowRenderer.sprite = sprite;
        }

        private void SetPose(Vector3 position, float verticalSpeed)
        {
            float angle = Mathf.Atan2(verticalSpeed, initialVelocity.x) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
        }
    }
}
