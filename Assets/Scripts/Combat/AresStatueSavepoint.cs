#nullable disable

using System;
using System.IO;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    public sealed class AresStatueSavepoint : MonoBehaviour
    {
        [SerializeField] private string checkpointId;
        [SerializeField] private string stageId = "Era1_Thermopylae";
        [SerializeField] private GameObject brazierFireObject;
        [SerializeField] private Light2D brazierPointLight;
        [SerializeField] private Transform brazierAnchor;
        [SerializeField, Min(0f)] private float interactRadius = 2.6f;
        [SerializeField] private bool startLit = false;

        private HeroVitalsAndFervor hero;
        private CheckpointSaveService defaultSaveService;
        private const float PromptRadius = 8.5f;
        private static readonly Color GlowGold = new Color(1f, 0.64f, 0.24f, 0.40f);
        private static readonly Color BeamGold = new Color(1f, 0.86f, 0.46f, 0.68f);
        private static Sprite glowSprite;
        private static Sprite pillSprite;
        private GameObject guidance;
        private SpriteRenderer shimmer;
        private SpriteRenderer amberAura;
        private readonly SpriteRenderer[] embers = new SpriteRenderer[4];
        private GameObject prompt;
        private TextMesh promptText;
        private SpriteRenderer promptCard;
        private bool promptLayoutDirty;

        public string CheckpointId => string.IsNullOrWhiteSpace(checkpointId) ? gameObject.name : checkpointId;
        public string StageId => stageId;
        public bool IsLit { get; private set; }

        private void Awake() => SetLit(startLit);

        private void OnEnable()
        {
            CombatEventBus.OnHeroReady += OnHeroReady;
            LocalizationService.OnLanguageChanged += OnLanguageChanged;
            if (guidance)
                guidance.SetActive(!IsLit);
            RefreshPromptText();
        }

        private void OnDisable()
        {
            CombatEventBus.OnHeroReady -= OnHeroReady;
            LocalizationService.OnLanguageChanged -= OnLanguageChanged;
            if (guidance)
                guidance.SetActive(false);
            if (prompt)
                prompt.SetActive(false);
        }

        private void Start()
        {
            FindStageHero();
            var service = GetDefaultService();
            if (service.TryLoad(out CheckpointSaveData save))
            {
                SetLit(startLit || service.IsCheckpointLit(save, CheckpointId));
                if (hero && save.stageId == stageId && save.lastCheckpointId == CheckpointId)
                    hero.ApplySaveData(save);
            }
            BuildPresentation();
        }

        private void Update()
        {
            UpdatePresentation();
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.fKey.wasPressedThisFrame)
                return;

            if (!hero)
                FindStageHero();
            CombatHudController hud = hero ? hero.GetComponent<CombatHudController>() : null;
            if (hud && hud.IsSanctuaryOpenFor(this))
            {
                hud.ToggleSanctuary(this);
                return;
            }
            if (!CanInteract(hero))
                return;
            if (IsLit)
            {
                if (hud)
                    hud.ToggleSanctuary(this);
            }
            else
            {
                TryActivate(hero);
            }
        }

        private void OnHeroReady(GameObject target)
        {
            if (target.scene == gameObject.scene)
                target.TryGetComponent(out hero);
        }

        private void FindStageHero()
        {
            if (hero)
                return;
            foreach (HeroVitalsAndFervor candidate in FindObjectsByType<HeroVitalsAndFervor>())
            {
                if (candidate.gameObject.scene != gameObject.scene)
                    continue;
                hero = candidate;
                break;
            }
        }

        private void BuildPresentation()
        {
            if (prompt)
                return;
            float top = TryGetComponent(out SpriteRenderer sculpture) && sculpture.sprite
                ? sculpture.sprite.bounds.max.y : 2.8f;
            if (!glowSprite)
                glowSprite = MakeGuidanceSprite();
            if (!pillSprite)
                pillSprite = MakePillSprite();

            guidance = Child(transform, "Unlit Shrine Guidance");
            shimmer = DrawSprite(guidance.transform, "Divine Shimmer", glowSprite, "PlayBack", 3);
            shimmer.transform.localPosition = Vector3.up * (top * 0.66f);
            shimmer.transform.localScale = new Vector3(0.30f, Mathf.Max(1.1f, top * 0.85f), 1f);
            amberAura = DrawSprite(guidance.transform, "Amber Glow", glowSprite, "PlayBack", 2);
            amberAura.transform.localPosition = Vector3.up * 0.55f;
            amberAura.transform.localScale = new Vector3(1.05f, 0.7f, 1f);
            for (int i = 0; i < embers.Length; i++)
                embers[i] = DrawSprite(guidance.transform, "Rising Ember", CombatFeedbackDirector.Pixel, "PlayBack", 4);

            prompt = Child(transform, "Ares Interaction Prompt");
            prompt.transform.localPosition = Vector3.up * (top + 0.55f);
            promptCard = DrawSprite(prompt.transform, "Dark Pill", pillSprite, "PlayFront", 34);
            promptCard.drawMode = SpriteDrawMode.Sliced;
            promptText = Child(prompt.transform, "Prompt Label").AddComponent<TextMesh>();
            promptText.anchor = TextAnchor.MiddleCenter;
            promptText.alignment = TextAlignment.Center;
            promptText.characterSize = 0.145f;
            GameTypography.StyleHudPixel(promptText, 24, GameTypography.WarmIvory);
            MeshRenderer textRenderer = promptText.GetComponent<MeshRenderer>();
            textRenderer.sortingLayerName = "PlayFront";
            textRenderer.sortingOrder = 35;
            guidance.SetActive(!IsLit);
            RefreshPromptText();
            UpdatePresentation();
        }

        private void UpdatePresentation()
        {
            if (!prompt)
                return;
            if (!IsLit)
            {
                float time = Time.time;
                Color tint = BeamGold;
                tint.a *= 0.79f + Mathf.Sin(time * 2.3f) * 0.21f;
                shimmer.color = tint;
                tint = GlowGold;
                tint.a *= 0.87f + Mathf.Sin(time * 1.7f) * 0.13f;
                amberAura.color = tint;
                for (int i = 0; i < embers.Length; i++)
                {
                    float ride = Mathf.Repeat(time * 0.49f + i / (float)embers.Length, 1f);
                    Vector2 offset = new Vector2((i - 1.5f) * 0.25f + Mathf.Sin(ride * 4f + i) * 0.13f,
                        0.5f + ride * 2.35f);
                    embers[i].transform.localPosition = new Vector3(Mathf.Round(offset.x * 16f),
                        Mathf.Round(offset.y * 16f)) / 16f;
                    embers[i].transform.localScale = Vector3.one * (i % 2 == 0 ? 2f : 1f);
                    tint = BeamGold;
                    tint.a = Mathf.Sin(ride * Mathf.PI) * 0.95f;
                    embers[i].color = tint;
                }
            }

            bool nearby = hero && hero.IsAlive && ((Vector2)(hero.transform.position - transform.position)).sqrMagnitude
                <= PromptRadius * PromptRadius;
            if (prompt.activeSelf != nearby)
                prompt.SetActive(nearby);
            if (nearby && promptLayoutDirty)
                FitPromptCard();
        }

        private void OnLanguageChanged(GameLanguage language) => RefreshPromptText();

        private void RefreshPromptText()
        {
            if (!promptText)
                return;
            promptText.text = LocalizationService.Get(IsLit ? "prompt.ares.open" : "prompt.ares.ignite");
            promptLayoutDirty = true;
            if (prompt.activeInHierarchy)
                FitPromptCard();
        }

        private void FitPromptCard()
        {
            float worldWidth = promptText.GetComponent<MeshRenderer>().bounds.size.x;
            float localWidth = worldWidth / Mathf.Max(0.01f, Mathf.Abs(prompt.transform.lossyScale.x));
            promptCard.size = new Vector2(Mathf.Max(2.75f, Mathf.Ceil(localWidth * 16f) / 16f + 0.5f), 0.625f);
            promptLayoutDirty = worldWidth <= 0f;
        }

        private static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static SpriteRenderer DrawSprite(Transform parent, string name, Sprite sprite, string layer, int order)
        {
            var renderer = Child(parent, name).AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = layer;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static Sprite MakeGuidanceSprite()
        {
            const int size = 32;
            return MakeSprite(size, size, Vector4.zero, (x, y) =>
            {
                var position = (new Vector2(x, y) + Vector2.one * 0.5f) / size * 2f - Vector2.one;
                float fade = Mathf.Clamp01(1f - position.magnitude);
                return new Color(1f, 1f, 1f, fade * fade);
            });
        }

        private static Sprite MakePillSprite() => MakeSprite(20, 12, Vector4.one * 4f, (x, y) =>
        {
            int edgeX = Mathf.Min(x, 19 - x);
            int edgeY = Mathf.Min(y, 11 - y);
            if (edgeX + edgeY < 3)
                return Color.clear;
            return edgeX == 0 || edgeY == 0 || edgeX + edgeY == 3
                ? new Color32(143, 101, 60, 235) : new Color32(23, 15, 21, 241);
        });

        private static Sprite MakeSprite(int width, int height, Vector4 border, Func<int, int, Color> colorAt)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = colorAt(x, y);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f, 16f,
                0, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private bool CanInteract(HeroVitalsAndFervor target) => target && target.IsAlive && !target.IsIgniting &&
            ((Vector2)(target.transform.position - transform.position)).sqrMagnitude <= interactRadius * interactRadius;

        public bool TryActivate(HeroVitalsAndFervor hero, CheckpointSaveService saveService = null)
        {
            if (!CanInteract(hero))
                return false;

            bool firstIgnition = !IsLit;

            var service = saveService ?? GetDefaultService();
            service.TryLoad(out CheckpointSaveData previousSave);
            var save = hero.ExportSaveData(stageId, previousSave?.litCheckpointIds);
            Vector3 position = transform.position;
            service.MarkCheckpointLit(save, CheckpointId, stageId, position);
            save.heroHp = save.heroMaxHp;
            save.heroArrows = hero.MaxArrows;

            try
            {
                service.Save(save);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                exception is NotSupportedException || exception is System.Security.SecurityException)
            {
                Debug.LogError($"Could not save checkpoint '{CheckpointId}': {exception.Message}", this);
                return false;
            }

            SetLit(true);
            hero.SetRespawnAnchor(CheckpointId, position);
            hero.HealToFull();
            hero.RefillArrows();
            CombatEventBus.RaiseCheckpointRested();
            if (firstIgnition)
            {
                Vector3 brazierPosition = brazierAnchor ? brazierAnchor.position : position;
                if (Application.isPlaying)
                    hero.BeginIgnite(brazierPosition);
                CombatEventBus.RaiseBrazierIgnited(brazierPosition);
                CombatEventBus.RaiseCheckpointLit(CheckpointId, position);
                CombatEventBus.RaiseToast(LocalizationService.Get("hud.toast.checkpoint_lit"));
            }
            else
            {
                CombatEventBus.RaiseToast(LocalizationService.Get("hud.toast.checkpoint_rest"));
            }
            return true;
        }

        private CheckpointSaveService GetDefaultService() => defaultSaveService ??= new CheckpointSaveService();

        private void SetLit(bool lit)
        {
            IsLit = lit;
            if (brazierFireObject)
                brazierFireObject.SetActive(lit);
            if (brazierPointLight)
                brazierPointLight.enabled = lit;
            if (guidance)
                guidance.SetActive(!lit && isActiveAndEnabled);
            RefreshPromptText();
        }
    }
}
