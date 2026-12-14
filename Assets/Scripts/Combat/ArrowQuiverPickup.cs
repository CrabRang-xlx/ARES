using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ArrowQuiverPickup : MonoBehaviour
    {
        [SerializeField] private Sprite fullSprite;
        [SerializeField] private Sprite emptySprite;
        [SerializeField, Min(0f)] private float pickupRadius = 1.6f;
        [SerializeField, Min(0f)] private float refreshSeconds = 25f;

        private HeroVitalsAndFervor hero;
        private SpriteRenderer art;
        private double availableAt;
        private static Sprite fallbackFull;
        private static Sprite fallbackEmpty;
        public bool IsAvailable { get; private set; } = true;

        private void Awake() => RenderState();

        private void OnEnable()
        {
            CombatEventBus.OnHeroRespawned += HandleRespawn;
            CombatEventBus.OnCheckpointRested += Refresh;
        }

        private void OnDisable()
        {
            CombatEventBus.OnHeroRespawned -= HandleRespawn;
            CombatEventBus.OnCheckpointRested -= Refresh;
        }

        private void Update()
        {
            if (!IsAvailable && Time.timeAsDouble >= availableAt)
                Refresh();

            if (!hero)
                hero = FindAnyObjectByType<HeroVitalsAndFervor>();
            bool interact = Keyboard.current?.fKey.wasPressedThisFrame == true;
            TryRefill(hero, interact);
        }

        public bool TryRefill(HeroVitalsAndFervor target, bool interact = false)
        {
            if (!IsAvailable || !target || !target.IsAlive || target.gameObject.scene != gameObject.scene)
                return false;

            float radius = interact ? pickupRadius + 0.4f : pickupRadius;
            if (((Vector2)(target.transform.position - transform.position)).sqrMagnitude > radius * radius)
                return false;
            int deficit = target.MaxArrows - target.CurrentArrows;
            if (deficit == 0)
                return false;

            IsAvailable = false;
            availableAt = Time.timeAsDouble + refreshSeconds;
            target.RefillArrows();
            RenderState();
            CombatEventBus.RaiseQuiverPickedUp(transform.position + Vector3.up, deficit);
            CombatEventBus.RaiseToast(LocalizationService.Format("combat.popup.arrows_gain", deficit));
            return true;
        }

        private void HandleRespawn(string checkpointId, Vector3 position) => Refresh();

        public void Refresh()
        {
            IsAvailable = true;
            RenderState();
        }

        private void RenderState()
        {
            if (!art)
                art = GetComponent<SpriteRenderer>();
            Sprite sprite = IsAvailable ? fullSprite : emptySprite;
            art.sprite = sprite ? sprite : CreateFallback(IsAvailable);
        }

        private static Sprite CreateFallback(bool full)
        {
            Sprite sprite = full ? fallbackFull : fallbackEmpty;
            if (sprite)
                return sprite;

            const int width = 16;
            const int height = 21;
            var pixels = new Color32[width * height];
            for (int y = 1; y < 14; y++)
            {
                for (int x = 4; x < 12; x++)
                    pixels[y * width + x] = y == 12 || y == 4 ? new Color32(200, 148, 79, 255) :
                        x == 4 || x == 11 ? new Color32(80, 46, 36, 255) : new Color32(134, 77, 47, 255);
            }

            if (full)
            {
                for (int i = 0; i < 3; i++)
                {
                    for (int y = 14; y < 19 + i % 2; y++)
                        pixels[y * width + 5 + i * 2] = new Color32(214, 185, 127, 255);
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0f), 16f);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            if (full)
                fallbackFull = sprite;
            else
                fallbackEmpty = sprite;
            return sprite;
        }
    }
}
