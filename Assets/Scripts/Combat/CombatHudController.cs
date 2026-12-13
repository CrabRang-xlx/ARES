using System.Collections.Generic;
using EpochOfWar.Core;
using EpochOfWar.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace EpochOfWar.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HeroVitalsAndFervor))]
    public sealed class CombatHudController : MonoBehaviour
    {
        private sealed class Bar
        {
            public Image Fill;
            public Image Trail;
            public float Ratio = 1f;
            public float TrailRatio = 1f;
            public float HoldUntil;

            public void UpdateFill(float ratio)
            {
                if (ratio < Ratio)
                    HoldUntil = Time.unscaledTime + 0.22f;
                if (ratio >= TrailRatio)
                    TrailRatio = ratio;
                else if (Time.unscaledTime >= HoldUntil)
                    TrailRatio = Mathf.MoveTowards(TrailRatio, ratio, Time.unscaledDeltaTime * 0.75f);
                Ratio = ratio;
                SetWidth(Fill, ratio);
                if (Trail)
                    SetWidth(Trail, TrailRatio);
            }

            private static void SetWidth(Image image, float ratio) =>
                image.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
        }

        private sealed class MiniBar
        {
            public Transform Root;
            public SpriteRenderer Fill;
        }

        private static readonly Color Obsidian = new Color32(22, 16, 19, 240);
        private static readonly Color Bronze = new Color32(124, 82, 51, 255);
        private static readonly Color Cream = new Color32(250, 226, 181, 255);
        private static readonly Color Gold = new Color32(238, 173, 67, 255);
        private static readonly Color Crimson = new Color32(173, 38, 52, 255);
        private readonly Dictionary<EnemyUnitController, MiniBar> miniBars = new Dictionary<EnemyUnitController, MiniBar>();
        private readonly Image[] fervorPips = new Image[4];
        private static Sprite vignetteSprite;

        private HeroVitalsAndFervor hero;
        private HeroCombatController combat;
        private HeroMovementController movement;
        private EnemyUnitController[] enemies = System.Array.Empty<EnemyUnitController>();
        private EnemyUnitController elite;
        private float nextScan;
        private AresStatueSavepoint sanctuary;
        private GameObject uiRoot;
        private Bar hpBar;
        private Bar bossHpBar;
        private Bar poiseBar;
        private Text hpLabel;
        private Text ammoLabel;
        private Text weaponLabel;
        private Text bossName;
        private Text phaseLabel;
        private Text toast;
        private CanvasGroup bossPanel;
        private Image hurtOverlay;
        private Image deathOverlay;
        private Image skyOverlay;
        private Image warmOverlay;
        private GameObject sanctuaryPanel;
        private float hurtPulse;
        private float deathFade;
        private float skyUntil;
        private float warmPulse;
        private float toastUntil;

        public EnemyUnitController TrackedElite => elite;
        public float BossHealthRatio => elite ? (float)elite.CurrentHp / elite.MaxHp : 0f;
        public bool BossPhaseTwo => elite && elite.IsAlive && elite.ElitePhase == 2;
        public bool IsSanctuaryOpenFor(AresStatueSavepoint statue) => sanctuary && sanctuary == statue;

        private void Awake()
        {
            hero = GetComponent<HeroVitalsAndFervor>();
            movement = GetComponent<HeroMovementController>();
            combat = GetComponent<HeroCombatController>();
        }

        private void OnEnable()
        {
            CombatEventBus.OnHeroHurt += OnHurt;
            CombatEventBus.OnHeroDied += CloseSanctuary;
            CombatEventBus.OnHeroRespawned += OnRespawn;
            CombatEventBus.OnEnemyKilled += OnEnemyKilled;
            CombatEventBus.OnBrazierIgnited += OnBrazier;
            CombatEventBus.OnHealAmount += OnHeal;
            CombatEventBus.OnFervorSkillCast += OnSkill;
            CombatEventBus.OnToast += ShowToast;
        }

        private void OnDisable()
        {
            CombatEventBus.OnHeroHurt -= OnHurt;
            CombatEventBus.OnHeroDied -= CloseSanctuary;
            CombatEventBus.OnHeroRespawned -= OnRespawn;
            CombatEventBus.OnEnemyKilled -= OnEnemyKilled;
            CombatEventBus.OnBrazierIgnited -= OnBrazier;
            CombatEventBus.OnHealAmount -= OnHeal;
            CombatEventBus.OnFervorSkillCast -= OnSkill;
            CombatEventBus.OnToast -= ShowToast;
            CloseSanctuary();
            if (uiRoot)
                uiRoot.SetActive(false);
            foreach (MiniBar bar in miniBars.Values)
                bar.Root.gameObject.SetActive(false);
        }

        private void Start() => BuildHud();

        private void Update()
        {
            if (!uiRoot)
                BuildHud();
            else if (!uiRoot.activeSelf)
                uiRoot.SetActive(true);

            float now = Time.unscaledTime;
            if (now >= nextScan)
            {
                nextScan = now + 0.4f;
                TrackEnemies();
            }

            UpdateHero();
            UpdateBoss();
            UpdateOverlays(now);
            ReadSanctuaryInput();
        }

        private void LateUpdate()
        {
            foreach (EnemyUnitController enemy in enemies)
            {
                if (!enemy || enemy.gameObject.scene != gameObject.scene || enemy.IsElite)
                    continue;

                bool visible = enemy.IsAlive && enemy.CurrentHp < enemy.MaxHp;
                if (!miniBars.TryGetValue(enemy, out MiniBar bar))
                {
                    if (!visible)
                        continue;
                    bar = CreateMiniBar(enemy);
                    miniBars.Add(enemy, bar);
                }
                else if (!bar.Root)
                {
                    continue;
                }

                bar.Root.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                Bounds bounds = enemy.BodyBounds;
                Vector3 anchor = new Vector3(Mathf.Round(bounds.center.x * 16f) / 16f,
                    Mathf.Round((bounds.max.y + 0.32f) * 16f) / 16f, enemy.transform.position.z);
                bar.Root.position = anchor;
                int width = Mathf.Max(1, Mathf.RoundToInt(18f * enemy.CurrentHp / enemy.MaxHp));
                bar.Fill.transform.localPosition = new Vector3((width - 18f) / 32f, 0f, 0f);
                bar.Fill.transform.localScale = new Vector3(width, 2f, 1f);
            }
        }

        public void TrackEnemies()
        {
            enemies = FindObjectsByType<EnemyUnitController>();
            if (elite && elite.IsAlive)
                return;

            if (!hero)
                hero = GetComponent<HeroVitalsAndFervor>();
            float nearest = float.PositiveInfinity;
            foreach (EnemyUnitController candidate in enemies)
            {
                if (!candidate.IsElite || !candidate.IsAlive || candidate.gameObject.scene != gameObject.scene)
                    continue;
                float distance = Mathf.Abs(candidate.transform.position.x - hero.transform.position.x);
                if (distance < nearest)
                {
                    elite = candidate;
                    nearest = distance;
                }
            }
        }

        private void UpdateHero()
        {
            hpBar.UpdateFill((float)hero.CurrentHp / hero.MaxHp);
            hpLabel.text = $"HP  {hero.CurrentHp}/{hero.MaxHp}";
            ammoLabel.text = $"反曲弓箭矢  {hero.CurrentArrows} / {hero.MaxArrows}";
            ammoLabel.color = hero.CurrentArrows > 0 ? Cream :
                Color.Lerp(Crimson, Color.white, (Mathf.Sin(Time.unscaledTime * 14f) + 1f) * 0.32f);
            weaponLabel.text = combat && !string.IsNullOrEmpty(combat.CurrentMeleeWeaponName)
                ? combat.CurrentMeleeWeaponName : "百夫长重矛";
            for (int i = 0; i < fervorPips.Length; i++)
            {
                float charge = Mathf.Clamp01((float)hero.Fervor.Points / hero.Fervor.PointsPerSegment - i);
                fervorPips[i].rectTransform.anchorMax = new Vector2(charge, 1f);
                fervorPips[i].color = charge >= 1f ? Gold : Crimson;
            }
        }

        private void UpdateBoss()
        {
            bool visible = elite && elite.IsAlive &&
                Mathf.Abs(hero.transform.position.x - elite.transform.position.x) <= 24f;
            bossPanel.alpha = Mathf.MoveTowards(bossPanel.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (!elite)
                return;

            string name = elite.EnemyId == "enm_e1_sel_elite_immortal"
                ? "不死军百夫长 · IMMORTAL CENTURION" : elite.DisplayName;
            bossName.text = $"{name}   {elite.CurrentHp}/{elite.MaxHp}";
            phaseLabel.text = BossPhaseTwo ? "二阶段 · 帝王狂怒" : "";
            bossHpBar.UpdateFill(BossHealthRatio);
            poiseBar.UpdateFill((float)elite.CurrentPoise / Mathf.Max(1, elite.MaxPoise));
        }

        private void UpdateOverlays(float now)
        {
            deathFade = Mathf.MoveTowards(deathFade, hero.IsAlive ? 0f : 0.96f,
                Time.unscaledDeltaTime * (hero.IsAlive ? 3f : 1.65f));
            hurtPulse = Mathf.MoveTowards(hurtPulse, 0f, Time.unscaledDeltaTime * 2.4f);
            warmPulse = Mathf.MoveTowards(warmPulse, 0f, Time.unscaledDeltaTime * 0.9f);
            deathOverlay.color = new Color(0.035f, 0.02f, 0.027f, deathFade);
            hurtOverlay.color = new Color(0.85f, 0.025f, 0.1f, hurtPulse);
            warmOverlay.color = new Color(1f, 0.6f, 0.2f, warmPulse);
            skyOverlay.color = new Color(0.2f, 0.025f, 0.075f, Mathf.Clamp01((skyUntil - now) * 5f) * 0.46f);
            toast.transform.parent.gameObject.SetActive(now < toastUntil);
        }

        private void OnHurt(Vector2 direction, int amount) => hurtPulse = 0.82f;
        private void OnRespawn(string id, Vector3 position)
        {
            hurtPulse = 0f;
            CloseSanctuary();
        }
        private void OnBrazier(Vector3 position) => warmPulse = 0.46f;
        private void OnHeal(int amount, Vector3 position) => warmPulse = Mathf.Max(warmPulse, 0.25f);

        private void OnSkill(string id, int spent)
        {
            if (id == "skill_zhanyu")
                skyUntil = Time.unscaledTime + 0.85f;
        }

        private void OnEnemyKilled(string id, bool isElite, int reward)
        {
            if (isElite)
                ShowToast("强敌已斩 · 温泉关通道肃清");
        }

        private void ShowToast(string message)
        {
            if (!toast)
                BuildHud();
            toast.text = message;
            toastUntil = Time.unscaledTime + 2.8f;
            toast.transform.parent.gameObject.SetActive(true);
        }

        public void ToggleSanctuary(AresStatueSavepoint statue)
        {
            if (sanctuary)
            {
                CloseSanctuary();
                return;
            }

            if (!statue || !hero.IsAlive || (movement && movement.MovementLocked))
                return;

            if (!uiRoot)
                BuildHud();
            if (combat)
                combat.InterruptAttack();
            if (movement)
            {
                movement.ApplyImpulseVelocity(new Vector2(0f, movement.Body.linearVelocity.y));
                movement.MovementLocked = true;
            }
            sanctuary = statue;
            sanctuaryPanel.SetActive(true);
        }

        private void CloseSanctuary()
        {
            if (!sanctuary)
                return;
            sanctuary = null;
            if (movement && hero.IsAlive)
                movement.MovementLocked = false;
            if (sanctuaryPanel)
                sanctuaryPanel.SetActive(false);
        }

        private void ReadSanctuaryInput()
        {
            var keyboard = Keyboard.current;
            if (!sanctuary || keyboard == null)
                return;
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.digit4Key.wasPressedThisFrame)
                CloseSanctuary();
            else if (keyboard.digit1Key.wasPressedThisFrame)
                SelectSanctuaryOption(1);
            else if (keyboard.digit2Key.wasPressedThisFrame)
                SelectSanctuaryOption(2);
            else if (keyboard.digit3Key.wasPressedThisFrame)
                SelectSanctuaryOption(3);
        }

        private void SelectSanctuaryOption(int option)
        {
            if (!sanctuary || !hero.IsAlive)
                return;
            switch (option)
            {
                case 1:
                    sanctuary.TryActivate(hero);
                    break;
                case 2:
                    if (combat)
                        combat.CycleMeleeWeapon();
                    break;
                case 3:
                    hero.Fervor.SetPoints(hero.Fervor.MaxPoints);
                    ShowToast("战意试炼 · 战意已补满");
                    break;
                case 4:
                    CloseSanctuary();
                    break;
            }
        }

        private void BuildHud()
        {
            if (uiRoot)
                return;

            uiRoot = new GameObject("Combat HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            uiRoot.transform.SetParent(transform, false);
            var canvas = uiRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            canvas.pixelPerfect = true;
            var scaler = uiRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = (RectTransform)uiRoot.transform;

            skyOverlay = Overlay(root, "Blood Twilight");
            warmOverlay = Overlay(root, "Sanctuary Pulse");
            hurtOverlay = Overlay(root, "Hurt Vignette");
            hurtOverlay.sprite = CreateVignette();
            deathOverlay = Overlay(root, "Death Fade");

            RectTransform vitals = Panel(root, "Hero Vitals", Vector2.up, new Vector2(276f, -138f), new Vector2(512f, 238f));
            hpBar = CreateBar(vitals, new Vector2(0f, 70f), new Vector2(464f, 34f), Crimson, true);
            hpLabel = Label(hpBar.Fill.transform.parent, "HP", "", Vector2.zero, new Vector2(450f, 34f), 22);
            Label(vitals, "Fervor", "战意 · 1 止伤/齐射  2 淬火  3 断阵  4 战谕",
                new Vector2(0f, 28f), new Vector2(480f, 28f), 19);
            for (int i = 0; i < fervorPips.Length; i++)
            {
                var pip = CreateBar(vitals, new Vector2(-174f + i * 116f, -4f), new Vector2(106f, 16f), Gold, false);
                fervorPips[i] = pip.Fill;
            }
            weaponLabel = Label(vitals, "Weapon", "", new Vector2(0f, -42f), new Vector2(470f, 32f), 24);
            ammoLabel = Label(vitals, "Arrows", "", new Vector2(0f, -82f), new Vector2(470f, 34f), 25);

            RectTransform boss = Panel(root, "Elite Status", new Vector2(0.5f, 0f), new Vector2(0f, 94f), new Vector2(890f, 142f));
            bossPanel = boss.gameObject.AddComponent<CanvasGroup>();
            bossPanel.alpha = 0f;
            bossPanel.blocksRaycasts = false;
            bossName = Label(boss, "Elite Name", "", new Vector2(0f, 40f), new Vector2(850f, 34f), 26);
            bossHpBar = CreateBar(boss, new Vector2(0f, 4f), new Vector2(820f, 24f), Crimson, true);
            Label(boss, "Poise", "韧性", new Vector2(-372f, -28f), new Vector2(72f, 24f), 19);
            poiseBar = CreateBar(boss, new Vector2(34f, -28f), new Vector2(746f, 10f), Gold, false);
            phaseLabel = Label(boss, "Phase", "", new Vector2(0f, -52f), new Vector2(680f, 26f), 21);
            phaseLabel.color = Gold;

            RectTransform notification = Panel(root, "Toast", new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(860f, 58f));
            toast = Label(notification, "Message", "", Vector2.zero, new Vector2(830f, 52f), 27);
            notification.gameObject.SetActive(false);

            RectTransform sanctuaryRect = Panel(root, "Ares Sanctuary", Vector2.one * 0.5f, Vector2.zero, new Vector2(680f, 410f));
            sanctuaryPanel = sanctuaryRect.gameObject;
            Label(sanctuaryRect, "Title", "阿瑞斯神龛", new Vector2(0f, 154f), new Vector2(620f, 50f), 38).color = Gold;
            string[] options = { "1  战神休整 · 补给并存档", "2  切换武器", "3  战意试炼补满", "4  离开神龛" };
            for (int i = 0; i < options.Length; i++)
            {
                int option = i + 1;
                RectTransform row = Rect(sanctuaryRect, "Sanctuary Option", Vector2.one * 0.5f,
                    new Vector2(0f, 76f - i * 70f), new Vector2(590f, 54f));
                var image = Graphic(row, new Color32(75, 44, 38, 255));
                image.raycastTarget = true;
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => SelectSanctuaryOption(option));
                Label(row, "Option Label", options[i], Vector2.zero, new Vector2(560f, 48f), 28);
            }
            sanctuaryPanel.SetActive(false);

            if (Application.isPlaying && !FindAnyObjectByType<EventSystem>())
            {
                var events = new GameObject("Combat UI Events", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(uiRoot.transform, false);
            }
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rect = Rect(parent, name, anchor, pos, size);
            Graphic(rect, Bronze);
            Graphic(Rect(rect, "Panel Inset", Vector2.one * 0.5f, Vector2.zero, size - Vector2.one * 6f), Obsidian);
            return rect;
        }

        private static Image Graphic(RectTransform rect, Color color)
        {
            var graphic = rect.gameObject.AddComponent<Image>();
            graphic.color = color;
            graphic.raycastTarget = false;
            return graphic;
        }

        private static Text Label(Transform parent, string name, string value, Vector2 position, Vector2 size, int fontSize)
        {
            RectTransform rect = Rect(parent, name, Vector2.one * 0.5f, position, size);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = CombatFeedbackDirector.CombatFont;
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.color = Cream;
            label.text = value;
            return label;
        }

        private static Image Overlay(Transform root, string name)
        {
            RectTransform rect = Rect(root, name, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchorMax = Vector2.one;
            return Graphic(rect, Color.clear);
        }

        private static Bar CreateBar(Transform parent, Vector2 pos, Vector2 size, Color tint, bool trail)
        {
            RectTransform frame = Rect(parent, "Bar", Vector2.one * 0.5f, pos, size);
            Graphic(frame, new Color32(50, 29, 34, 255));
            Image trailImage = trail ? Overlay(frame, "Damage Trail") : null;
            if (trailImage)
                trailImage.color = Color.white;
            Image fill = Overlay(frame, "Fill");
            fill.color = tint;
            return new Bar { Fill = fill, Trail = trailImage };
        }

        private static MiniBar CreateMiniBar(EnemyUnitController enemy)
        {
            SpriteRenderer Make(string name, Transform parent, Color tint, int order)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var sprite = go.AddComponent<SpriteRenderer>();
                sprite.sprite = CombatFeedbackDirector.Pixel;
                sprite.color = tint;
                sprite.sortingLayerName = "PlayFront";
                sprite.sortingOrder = order;
                return sprite;
            }

            var anchor = new GameObject("Enemy Mini HP");
            anchor.transform.SetParent(enemy.transform, false);
            var background = Make("Frame", anchor.transform, Obsidian, 28);
            background.transform.localScale = new Vector3(20f, 4f, 1f);
            var fill = Make("Fill", anchor.transform, Crimson, 29);
            return new MiniBar { Root = anchor.transform, Fill = fill };
        }

        private static Sprite CreateVignette()
        {
            if (vignetteSprite)
                return vignetteSprite;

            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(2f * x / (size - 1) - 1f);
                    float dy = Mathf.Abs(2f * y / (size - 1) - 1f);
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, Mathf.Max(dx, dy)));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            vignetteSprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 16f);
            vignetteSprite.hideFlags = HideFlags.HideAndDontSave;
            return vignetteSprite;
        }
    }
}
