#nullable disable

using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class HostileArrowProjectile : MonoBehaviour
    {
        private int hitDamage;

        [SerializeField] private Sprite[] flightFrames = null;

        private static readonly RaycastHit2D[] SweepHits = new RaycastHit2D[32];
        private static ContactFilter2D sweepFilter;
        private static bool filtersInitialized;
        private static int playerLayer;
        private static Sprite fallbackSprite;

        private SpriteRenderer arrowRenderer;
        private HostileProjectileRules rules;
        private GameObject source;
        private Vector3 origin;
        private Vector2 initialVelocity;
        private float flightAge;
        private float flashRemaining;
        private Color flightTint;
        private bool inFlight;

        public bool IsActive => inFlight || flashRemaining > 0f;

        private static void EnsureFiltersInitialized()
        {
            if (filtersInitialized)
                return;

            playerLayer = LayerMask.NameToLayer("Player");
            sweepFilter = new ContactFilter2D { useTriggers = true };
            sweepFilter.SetLayerMask(LayerMask.GetMask("Player", "Ground"));
            filtersInitialized = true;
        }

        internal static HostileArrowProjectile Create(HostileArrowProjectile prefab, SpriteRenderer shooter, Scene scene)
        {
            HostileArrowProjectile arrow;
            if (prefab)
            {
                arrow = Instantiate(prefab);
            }
            else
            {
                var go = new GameObject(nameof(HostileArrowProjectile));
                arrow = go.AddComponent<HostileArrowProjectile>();
                var renderer = go.GetComponent<SpriteRenderer>();
                if (shooter)
                {
                    renderer.sortingLayerID = shooter.sortingLayerID;
                    renderer.sortingOrder = shooter.sortingOrder;
                }
            }

            if (scene.IsValid() && arrow.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(arrow.gameObject, scene);

            arrow.Prepare();
            arrow.gameObject.SetActive(false);
            return arrow;
        }

        public void Launch(Vector3 position, Vector2 velocity, GameObject attackSource, HostileProjectileRules settings, int damage = 1)
        {
            Prepare();
            origin = position;
            initialVelocity = velocity;
            source = attackSource;
            hitDamage = GameDataLoader.BalancePreview ? Mathf.Max(1, damage) : 1;
            rules = settings;
            flightAge = 0f;
            flashRemaining = 0f;
            inFlight = true;
            arrowRenderer.color = flightTint;
            SetPose(position, velocity);
            gameObject.SetActive(true);
        }

        public void ConfigureFrames(Sprite[] frames)
        {
            flightFrames = frames;
            Prepare();
            arrowRenderer.sprite = flightFrames is { Length: > 0 } && flightFrames[0]
                ? flightFrames[0] : GetFallbackSprite();
        }

        private void Prepare()
        {
            EnsureFiltersInitialized();
            if (arrowRenderer)
                return;

            arrowRenderer = GetComponent<SpriteRenderer>();
            flightTint = arrowRenderer.color;
            if (flightFrames != null && flightFrames.Length > 0 && flightFrames[0])
                arrowRenderer.sprite = flightFrames[0];
            if (!arrowRenderer.sprite)
                arrowRenderer.sprite = GetFallbackSprite();
        }

        private void FixedUpdate()
        {
            if (inFlight)
            {
                StepFlight(Time.fixedDeltaTime);
                return;
            }

            if (flashRemaining > 0f)
            {
                flashRemaining -= Time.fixedDeltaTime;
                if (flashRemaining <= 0f)
                    gameObject.SetActive(false);
                else
                    arrowRenderer.color = new Color(1f, 0.86f, 0.54f, flashRemaining / rules.impactFlashSeconds);
            }
        }

        private void StepFlight(float deltaTime)
        {
            if (!inFlight || deltaTime <= 0f)
                return;

            flightAge = Mathf.Min(flightAge + deltaTime, rules.maxLifetimeSeconds);
            float drop = rules.gravity * flightAge;
            Vector3 next = origin + new Vector3(initialVelocity.x * flightAge,
                (initialVelocity.y - 0.5f * drop) * flightAge, 0f);
            var velocity = new Vector2(initialVelocity.x, initialVelocity.y - drop);
            Vector2 previous = transform.position;
            Vector2 travel = (Vector2)next - previous;
            float distance = travel.magnitude;
            if (distance > 0f)
            {
                int count = Physics2D.CircleCast(previous, rules.impactRadius, travel / distance, sweepFilter, SweepHits, distance);
                // Hits are ordered nearest-first, so a wall can intercept a shot before the hero.
                for (int i = 0; i < count; i++)
                {
                    RaycastHit2D hit = SweepHits[i];
                    Collider2D collider = hit.collider;
                    if (!collider)
                        continue;

                    bool hitsPlayer = collider.gameObject.layer == playerLayer;
                    if (!hitsPlayer && collider.isTrigger)
                        continue;
                    // Allow hostile arrows fired from elevated perches/ridges to pass cleanly through one-way decks.
                    if (!hitsPlayer && collider.usedByEffector &&
                        collider.TryGetComponent(out PlatformEffector2D effector) && effector.useOneWay)
                        continue;

                    IDamageable target = hitsPlayer ? collider.GetComponentInParent<IDamageable>() : null;
                    if (hitsPlayer && (target == null || !target.IsAlive))
                        continue;

                    SetPose(new Vector3(hit.point.x, hit.point.y, origin.z), velocity);
                    inFlight = false;
                    flashRemaining = rules.impactFlashSeconds;
                    arrowRenderer.color = new Color(1f, 0.93f, 0.69f);
                    if (hitsPlayer)
                        target.ApplyDamage(new DamagePayload(hitDamage, 0, velocity.normalized, 0f,
                            false, 0, 0, source, false, DamageRules.NewAttackId()));
                    if (flashRemaining <= 0f)
                        gameObject.SetActive(false);
                    return;
                }
            }

            if (flightAge >= rules.maxLifetimeSeconds)
            {
                inFlight = false;
                gameObject.SetActive(false);
            }
            else
            {
                SetPose(next, velocity);
            }
        }

        private void SetPose(Vector3 position, Vector2 velocity)
        {
            float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
            if (flightFrames == null || flightFrames.Length == 0)
                return;

            Sprite frame = flightFrames[(int)(flightAge * rules.animationFps) % flightFrames.Length];
            if (frame && arrowRenderer.sprite != frame)
                arrowRenderer.sprite = frame;
        }

        private void OnDisable()
        {
            inFlight = false;
            flashRemaining = 0f;
            source = null;
        }

        private static Sprite GetFallbackSprite()
        {
            if (fallbackSprite)
                return fallbackSprite;

            const int width = 24;
            const int height = 9;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var colors = new Color32[width * height];
            for (int i = 0; i < colors.Length; i++)
            {
                int x = i % width;
                int y = Mathf.Abs(i / width - height / 2);
                char pixel = x >= 14 && y <= (23 - x) / 2 ? (y < 2 ? 'k' : 'o') :
                    y == 0 && x > 0 ? 's' : x < 5 && y <= 2 ? 'o' : ' ';
                colors[i] = pixel switch
                {
                    's' => new Color32(182, 119, 71, 255),
                    'o' => new Color32(241, 106, 44, 255),
                    'k' => new Color32(255, 227, 147, 255),
                    _ => default
                };
            }
            texture.SetPixels32(colors);
            texture.Apply(false, true);
            fallbackSprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f),
                EnemyUnitController.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            fallbackSprite.hideFlags = HideFlags.HideAndDontSave;
            return fallbackSprite;
        }
    }
}
