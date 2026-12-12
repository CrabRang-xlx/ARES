using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Combat
{
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class TriremeArcherCrew : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer crewRenderer;
        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Sprite[] volleyFrames;
        [SerializeField] private Sprite[] fireArrowFrames;
        [SerializeField, Min(1f)] private float fps = 16f;
        [SerializeField, Min(0)] private int releaseFrameIndex = 8;
        [SerializeField, Min(0f)] private float maxSupportRangeX = 36f;
        [SerializeField] private string arrowSortingLayer = "PlayFront";
        [SerializeField] private int arrowSortingOrder = 14;
        [SerializeField] private Material arrowMaterial;
        [SerializeField] private Transform[] archerMuzzleOffsets;

        private const int ArrowPoolSize = 24;
        private const float SpreadRadius = 3.5f;
        private const float MaxReleaseWindow = 0.24f;
        private const float FallbackWaterShockwaveStrength = 0.25f;

        private static readonly int WaterLineId = Shader.PropertyToID("_WaterLineWorldY");
        private static readonly int WaterConfiguredId = Shader.PropertyToID("_WaterReflectionConfigured");
        private static readonly RaycastHit2D[] TerrainHits = new RaycastHit2D[1];

        private static bool terrainFilterInitialized;
        private static ContactFilter2D terrainFilter;

        private static void EnsureTerrainFilterInitialized()
        {
            if (terrainFilterInitialized)
                return;

            terrainFilter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = true,
                layerMask = LayerMask.GetMask("Ground", "OneWayPlatform")
            };
            terrainFilterInitialized = true;
        }

        private readonly FireArrowProjectile[] arrows = new FireArrowProjectile[ArrowPoolSize];
        private GameObject arrowPoolRoot;
        private int nextArrowSlot;
        private float waterShockwaveStrength;
        private NavalVolleyRequest volley;
        private int volleyArrowIndex;
        private int volleyFrameCount;
        private float volleyFps;
        private float releaseTime;
        private float arrowInterval;
        private GameDataLoader data;
        private WeaponData volleyWeapon;
        private double volleyStartedAt;
        private double idleStartedAt;

        public bool IsFiringVolley { get; private set; }
        public int ArrowsFiredCount { get; private set; }

        private void Awake()
        {
            if (!crewRenderer)
                TryGetComponent(out crewRenderer);

            data = GameDataLoader.LoadAll();
            var rangedSkill = data.GetFervorSkill("skill_ranged_shot");
            waterShockwaveStrength = rangedSkill?.waterShockwaveStrength ?? FallbackWaterShockwaveStrength;

            // Detached from the ship so arrows already in flight do not follow its motion or wrap.
            arrowPoolRoot = new GameObject("Trireme Fire Arrows");
            if (arrowPoolRoot.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(arrowPoolRoot, gameObject.scene);

            int sortingLayerId = SortingLayer.NameToID(arrowSortingLayer);
            for (int i = 0; i < arrows.Length; i++)
            {
                var arrow = new GameObject("Fire Arrow");
                arrow.transform.SetParent(arrowPoolRoot.transform, false);
                var renderer = arrow.AddComponent<SpriteRenderer>();
                renderer.sortingLayerID = sortingLayerId;
                renderer.sortingOrder = arrowSortingOrder;
                if (arrowMaterial != null)
                    renderer.sharedMaterial = arrowMaterial;
                arrows[i] = arrow.AddComponent<FireArrowProjectile>();
                arrow.SetActive(false);
            }
        }

        private void OnEnable()
        {
            NavalArcherVolleyBus.OnVolleyRequested += OnVolleyRequested;
            idleStartedAt = Time.timeAsDouble;
            SetFrame(idleFrames, 0);
        }

        private void OnDisable()
        {
            NavalArcherVolleyBus.OnVolleyRequested -= OnVolleyRequested;
            IsFiringVolley = false;
        }

        private void OnDestroy()
        {
            if (arrowPoolRoot)
                Destroy(arrowPoolRoot);
        }

        private void Update()
        {
            double now = Time.timeAsDouble;
            if (IsFiringVolley)
                AdvanceVolley(now);
            else if (idleFrames != null && idleFrames.Length > 0)
                SetFrame(idleFrames, (int)(((now - idleStartedAt) * Mathf.Max(1f, fps)) % idleFrames.Length));
        }

        private void OnVolleyRequested(NavalVolleyRequest request)
        {
            if (request.ArrowsPerShip <= 0 || Mathf.Abs(request.Origin.x - transform.position.x) > maxSupportRangeX)
                return;

            double now = Time.timeAsDouble;
            if (IsFiringVolley)
            {
                if ((now - volleyStartedAt) * volleyFps < volleyFrameCount)
                    return;

                AdvanceVolley(now);
                if (IsFiringVolley)
                    return;
            }

            volley = request;
            volleyWeapon = data.GetWeapon(request.RangedWeaponId) ?? data.GetWeapon("wep_e1_recurve_bow");
            volleyArrowIndex = 0;
            volleyStartedAt = now;
            volleyFps = Mathf.Max(1f, fps);
            // Keep the authored release timing even when sprites have yet to be assigned.
            volleyFrameCount = volleyFrames != null && volleyFrames.Length > 0 ? volleyFrames.Length : 16;
            int releaseFrame = Mathf.Clamp(releaseFrameIndex, 0, volleyFrameCount - 1);
            releaseTime = releaseFrame / volleyFps;
            float releaseWindow = Mathf.Min(MaxReleaseWindow, (volleyFrameCount - 1 - releaseFrame) / volleyFps);
            arrowInterval = releaseWindow / Mathf.Max(1, request.ArrowsPerShip - 1);
            IsFiringVolley = true;
            SetFrame(volleyFrames, 0);
        }

        private void AdvanceVolley(double now)
        {
            float elapsed = (float)(now - volleyStartedAt);
            int frame = Mathf.Min((int)(elapsed * volleyFps), volleyFrameCount - 1);
            SetFrame(volleyFrames, frame);

            while (volleyArrowIndex < volley.ArrowsPerShip && elapsed >= releaseTime + volleyArrowIndex * arrowInterval)
            {
                if (!TryFireArrow())
                    break;

                volleyArrowIndex++;
                ArrowsFiredCount++;
            }

            if (elapsed * volleyFps >= volleyFrameCount && volleyArrowIndex == volley.ArrowsPerShip)
            {
                IsFiringVolley = false;
                idleStartedAt = now;
                SetFrame(idleFrames, 0);
            }
        }

        private bool TryFireArrow()
        {
            // If all projectiles are in flight, hold the final pose and resume launching as slots free up.
            for (int i = 0; i < arrows.Length; i++)
            {
                var arrow = arrows[nextArrowSlot];
                nextArrowSlot = (nextArrowSlot + 1) % arrows.Length;
                if (arrow.gameObject.activeSelf)
                    continue;

                Transform muzzle = null;
                if (archerMuzzleOffsets != null && archerMuzzleOffsets.Length > 0)
                    muzzle = archerMuzzleOffsets[volleyArrowIndex % archerMuzzleOffsets.Length];
                Vector3 origin = muzzle ? muzzle.position : transform.position;
                Vector2 target = volley.TargetGroundPos;
                if (volley.ArrowsPerShip > 1)
                {
                    float spread = Mathf.Lerp(-SpreadRadius, SpreadRadius, (float)volleyArrowIndex / (volley.ArrowsPerShip - 1));
                    target.x += volley.FacingRight ? spread : -spread;
                }
                target.y = ResolveTargetY(target.x);

                float arcHeight = Mathf.Clamp(Mathf.Abs(target.x - origin.x) * 0.32f, 4f, 12f);
                float apexY = Mathf.Max(origin.y, target.y) + arcHeight;
                float gravityMagnitude = -FireArrowProjectile.Gravity;
                float launchY = Mathf.Sqrt(2f * gravityMagnitude * (apexY - origin.y));
                float descentTime = Mathf.Sqrt(2f * (apexY - target.y) / gravityMagnitude);
                float flightTime = Mathf.Max(0.15f, launchY / gravityMagnitude + descentTime);
                var initialVelocity = new Vector2((target.x - origin.x) / flightTime, launchY);
                arrow.Launch(origin, initialVelocity, target.y, fireArrowFrames, waterShockwaveStrength,
                    volleyWeapon, volley.Source);
                return true;
            }

            return false;
        }

        private float ResolveTargetY(float targetX)
        {
            EnsureTerrainFilterInitialized();
            float probeY = Mathf.Max(2f, Mathf.Max(volley.Origin.y, volley.TargetGroundPos.y)) + 12f;
            if (Physics2D.Raycast(new Vector2(targetX, probeY), Vector2.down, terrainFilter, TerrainHits, 32f) > 0)
                return TerrainHits[0].point.y;

            return Shader.GetGlobalFloat(WaterConfiguredId) > 0.5f
                ? Shader.GetGlobalFloat(WaterLineId)
                : volley.TargetGroundPos.y;
        }

        private void SetFrame(Sprite[] frames, int frame)
        {
            if (crewRenderer && frames != null && frame < frames.Length && frames[frame] &&
                crewRenderer.sprite != frames[frame])
                crewRenderer.sprite = frames[frame];
        }
    }
}
