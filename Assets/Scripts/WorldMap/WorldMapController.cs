#nullable disable

using System;
using System.Collections;
using System.Collections.Generic;
using EpochOfWar.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EpochOfWar.WorldMap
{
    public enum WorldMapModalKind
    {
        None = 0,
        Preference = 1,
        Blacksmith = 2,
        Merchant = 3,
        Event = 4,
        Loadout = 5,
        PostBossChoice = 6,
        EraComplete = 7,
        StagePreview = 8
    }

    /// <summary>
    /// Full 1920x1080 Ancient Parchment German Tabletop World Map controller for Epoch of War.
    /// Drives Era Entry Preference, 13-node geographically accurate Mediterranean campaign track,
    /// direct-click 3-tone flat pixel Bone Die (no ROLL button) with 8-frame tumble animation,
    /// Cast-Iron Ares Pawn hop animation, Continuous Bar War Smoke meter, Blacksmith, Merchant,
    /// Random Historical Events, Loadout, Post-Boss Blacksmith/Merchant choice, and live ZH/EN switching.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldMapController : MonoBehaviour
    {
        [Header("Baked World Map Art (DEC-003 Approved)")]
        [SerializeField] private Sprite parchmentBaseMap;
        [SerializeField] private Sprite[] boneDieFrames;      // 0..5 resting 1..6, 6..13 parabolic tumble
        [SerializeField] private Sprite heroPawnSprite;
        [SerializeField] private Sprite heroPawnEra2Sprite;
        [SerializeField] private Sprite romanStandardSprite;
        [SerializeField] private Sprite medievalStandardSprite;
        [SerializeField] private Sprite[] nodeMedallions;     // 0:Start, 1:Battle, 2:Smith, 3:Merch, 4:Event, 5:Cleared
        [SerializeField] private Sprite bossWaxSealSprite;
        [SerializeField] private Sprite bossWaxSealEra2Sprite;
        [SerializeField] private Sprite[] prefWaxSeals;       // 0:Anvil, 1:Scales, 2:Scroll, 3:AresHelmet
        [SerializeField] private Sprite[] itemAndRelicIcons;  // 0..3 Active Items, 4..9 Passive Relics
        [SerializeField] private Sprite warSmokeFrameSprite;
        [SerializeField] private Sprite warSmokeFillSprite;
        [SerializeField] private Sprite bronzePanelSprite;
        [SerializeField] private Sprite parchmentCardSprite;

        [Header("Weapon & HUD Icons")]
        [SerializeField] private Sprite iconPilum;
        [SerializeField] private Sprite iconGladius;
        [SerializeField] private Sprite iconLabrys;
        [SerializeField] private Sprite iconBow;
        [SerializeField] private Sprite iconLongsword;
        [SerializeField] private Sprite iconHalberd;
        [SerializeField] private Sprite iconWarhammer;
        [SerializeField] private Sprite iconArbalest;
        [SerializeField] private Sprite iconGoldCoin;

        private static readonly Color32 Obsidian = new Color32(22, 16, 14, 245);
        private static readonly Color32 ObsidianDim = new Color32(14, 10, 9, 200);
        private static readonly Color32 PanelSlate = new Color32(36, 26, 21, 248);
        private static readonly Color32 BronzeBorder = new Color32(146, 102, 58, 255);
        private static readonly Color32 BronzeBtn = new Color32(96, 64, 38, 255);
        private static readonly Color32 BronzeBtnActive = new Color32(138, 92, 48, 255);
        private static readonly Color32 CrimsonBtn = new Color32(146, 30, 38, 255);
        private static readonly Color32 GoldText = new Color32(244, 212, 142, 255);
        private static readonly Color32 CreamText = new Color32(246, 234, 210, 255);
        private static readonly Color32 MutedText = new Color32(198, 178, 148, 255);
        private static readonly Color32 ParchmentBg = new Color32(216, 188, 142, 255);
        private static readonly Color32 ParchmentInk = new Color32(28, 16, 10, 255);
        private static readonly Color32 ParchmentSubInk = new Color32(44, 26, 16, 255);
        private const float MapTheaterZoom = 1.48f;
        private const float MapFocusX = 0.49f;
        private const float MapFocusY = 0.44f;
        private static readonly Color32 InkPath = new Color32(46, 28, 16, 215);
        private static readonly Color32 InkPathVisited = new Color32(158, 34, 42, 230);

        private RunStateService runService;
        private Canvas rootCanvas;
        private RectTransform canvasRect;
        private Image baseMapImage;
        private RectTransform trackLayer;
        private RectTransform modalLayer;

        // Top HUD elements
        private Text eraTitleLabel;
        private Text eraSubLabel;
        private Image prefSealImage;
        private Text goldLabel;
        private Text loadoutBtnLabel;
        private Text warSmokeLabel;
        private Image warSmokeFill;
        private Text langBtnLabel;

        // Bottom location banner & toast
        private Text locationBannerLabel;
        private Text diceHintLabel;
        private GameObject toastPanel;
        private Text toastLabel;
        private float toastUntil;

        // Track & Pawn & Bone Die
        private readonly List<RectTransform> nodeRects = new List<RectTransform>();
        private readonly List<Image> nodeImages = new List<Image>();
        private readonly List<GameObject> nodeFlags = new List<GameObject>();
        private readonly List<Image> pathSegments = new List<Image>();
        private RectTransform pawnRect;
        private RectTransform dieRect;
        private Image dieImage;
        private Button dieButton;

        // Runtime animation state
        private bool isRollingOrMoving;
        private bool postBossShopActive;
        private float displayedSmokeRatio;
        private int hoveredTileIndex = -1;
        private WorldMapModalKind activeModal = WorldMapModalKind.None;
        private string activeEventId = string.Empty;
        private string previewStageId = string.Empty;
        private bool previewStageIsBoss;
        private int previewStageBonusGold;
        private GameObject activeModalObject;
        private AudioSource sfxSource;
        private AudioClip diceClackClip;
        private AudioClip pawnHopClip;
        private AudioClip forgeClangClip;
        private AudioClip coinChimeClip;

        public WorldMapModalKind ActiveModal => activeModal;
        public RunStateService RunService => runService;
        public bool IsRollingOrMoving => isRollingOrMoving;

        private void Awake()
        {
            runService = RunStateService.EnsureActive();
            BuildAudioClips();
            BuildWorldMapUi();
        }

        private void OnEnable()
        {
            LocalizationService.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            LocalizationService.OnLanguageChanged -= OnLanguageChanged;
        }

        private void Start()
        {
            RefreshAllVisuals();
            OpenInitialModalIfNeeded();
        }

        private void Update()
        {
            // Smooth continuous War Smoke bar fill
            if (warSmokeFill && runService?.State != null)
            {
                float target = Mathf.Clamp01((float)runService.State.warSmoke / Mathf.Max(1, runService.WarSmokeMax));
                displayedSmokeRatio = Mathf.MoveTowards(displayedSmokeRatio, target, Time.unscaledDeltaTime * 1.4f);
                warSmokeFill.fillAmount = displayedSmokeRatio;
            }

            // Gentle breathing lift on clickable Bone Die itself (ZERO opaque yellow square behind die!)
            if (dieImage && dieRect && !isRollingOrMoving)
            {
                bool ready = CanRollDie();
                float s = ready ? 1.0f + 0.03f * Mathf.Sin(Time.unscaledTime * 3.0f) : 0.96f;
                dieRect.localScale = new Vector3(s, s, 1f);
                dieImage.color = ready ? Color.white : new Color(0.72f, 0.68f, 0.62f, 0.9f);
            }

            if (toastPanel && toastPanel.activeSelf && Time.unscaledTime >= toastUntil)
                toastPanel.SetActive(false);

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f8Key.wasPressedThisFrame)
                    LocalizationService.ToggleLanguage();
                else if (kb.spaceKey.wasPressedThisFrame && CanRollDie())
                    TriggerDiceRoll();
                else if (kb.escapeKey.wasPressedThisFrame && activeModal == WorldMapModalKind.Loadout)
                    CloseActiveModal();
            }
        }

        public bool CanRollDie()
        {
            if (isRollingOrMoving || activeModal != WorldMapModalKind.None || runService?.State == null)
                return false;
            return runService.State.preferenceChosen && !runService.State.awaitingPostBossChoice && !runService.State.era1Completed;
        }

        public void TriggerDiceRoll()
        {
            if (!CanRollDie())
                return;

            if (Application.isPlaying)
                StartCoroutine(RollAndAdvanceRoutine());
            else
                ExecuteRollInstantForTests();
        }

        public DiceRollOutcome ExecuteRollInstantForTests(System.Random rng = null)
        {
            DiceRollOutcome outcome = runService.ExecuteDiceRoll(rng);
            RefreshAllVisuals();
            return outcome;
        }

        private IEnumerator RollAndAdvanceRoutine()
        {
            isRollingOrMoving = true;
            if (diceHintLabel)
                diceHintLabel.text = LocalizationService.Get("worldmap.dice.rolling");

            DiceRollOutcome outcome = runService.ExecuteDiceRoll();

            // 1. Crisp 8-frame parabolic tumble & bounce on the Antique Bone Die (NO ROLL button!)
            Vector2 dieBasePos = new Vector2(-134f, 122f);
            float frameSec = 0.065f;
            PlayClip(diceClackClip, 0.7f);
            for (int f = 0; f < 8; f++)
            {
                int sheetIdx = 6 + f;
                if (boneDieFrames != null && sheetIdx < boneDieFrames.Length && boneDieFrames[sheetIdx])
                    dieImage.sprite = boneDieFrames[sheetIdx];

                float t = f / 7f;
                float hop = f < 5 ? Mathf.Sin((f / 4f) * Mathf.PI) * 58f : Mathf.Sin(((f - 4) / 3f) * Mathf.PI) * 18f;
                float driftX = -Mathf.Sin(t * Mathf.PI) * 42f;
                dieRect.anchoredPosition = dieBasePos + new Vector2(driftX, hop);
                if (f == 5)
                    PlayClip(diceClackClip, 0.5f);
                yield return new WaitForSecondsRealtime(frameSec);
            }

            dieRect.anchoredPosition = dieBasePos;
            SetRestingDieFace(outcome.FaceValue);

            string rollMsg = LocalizationService.Format("worldmap.dice.result", outcome.FaceValue);
            if (outcome.PityTag == "battle")
                rollMsg += "  ·  " + LocalizationService.Get("worldmap.pity.battle");
            else if (outcome.PityTag == "blacksmith")
                rollMsg += "  ·  " + LocalizationService.Get("worldmap.pity.blacksmith");
            ShowToast(rollMsg, 2.6f);

            // 2. Hop Cast-Iron Ares Hero Pawn tile-by-tile along the Mediterranean route
            for (int step = outcome.FromTile + 1; step <= outcome.ToTile; step++)
            {
                Vector2 startPos = GetTileCanvasPosition(step - 1) + new Vector2(0f, 26f);
                Vector2 endPos = GetTileCanvasPosition(step) + new Vector2(0f, 26f);
                PlayClip(pawnHopClip, 0.65f);
                float elapsed = 0f;
                const float hopDuration = 0.24f;
                while (elapsed < hopDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / hopDuration);
                    Vector2 p = Vector2.Lerp(startPos, endPos, u);
                    p.y += Mathf.Sin(u * Mathf.PI) * 32f;
                    pawnRect.anchoredPosition = p;
                    yield return null;
                }
                pawnRect.anchoredPosition = endPos;
            }

            RefreshAllVisuals();
            yield return new WaitForSecondsRealtime(0.28f);
            isRollingOrMoving = false;
            ResolveLandedTile(outcome.ToTile);
        }

        private void ResolveLandedTile(int tileIndex)
        {
            if (runService?.State?.nodes == null || tileIndex < 0 || tileIndex >= runService.State.nodes.Length)
                return;

            WorldMapNodeState node = runService.State.nodes[tileIndex];
            UpdateLocationBanner(tileIndex);

            switch (node.nodeType)
            {
                case WorldMapNodeType.Boss:
                    LaunchBattleStage(node.stageId, tileIndex, isBoss: true);
                    break;
                case WorldMapNodeType.Battle:
                    LaunchBattleStage(node.stageId, tileIndex, isBoss: false);
                    break;
                case WorldMapNodeType.Blacksmith:
                    runService.ApplyNodeWarSmoke(WorldMapNodeType.Blacksmith);
                    RefreshTopHud();
                    OpenBlacksmithModal(isPostBossVisit: false);
                    break;
                case WorldMapNodeType.Merchant:
                    runService.ApplyNodeWarSmoke(WorldMapNodeType.Merchant);
                    RefreshTopHud();
                    OpenMerchantModal(isPostBossVisit: false);
                    break;
                case WorldMapNodeType.Event:
                    OpenEventModal(node.eventId);
                    break;
            }
        }

        private void CheckWarSmokeBossTriggerAfterModal()
        {
            if (runService == null || runService.State == null)
                return;
            if (runService.State.awaitingPostBossChoice || runService.State.era1Completed)
                return;

            if (runService.IsWarSmokeFull)
            {
                ShowToast(LocalizationService.Get("worldmap.war_smoke.max_warn"), 2.4f);
                if (Application.isPlaying)
                    StartCoroutine(DelayedBossLaunchRoutine());
            }
        }

        private IEnumerator DelayedBossLaunchRoutine()
        {
            isRollingOrMoving = true;
            yield return new WaitForSecondsRealtime(1.1f);
            isRollingOrMoving = false;
            EraData era = runService.GetCurrentEra();
            string bossStage = era != null && !string.IsNullOrEmpty(era.bossStageId) ? era.bossStageId : "Era1_Boss_Cannae";
            LaunchBattleStage(bossStage, runService.State.nodes.Length - 1, isBoss: true);
        }

        private void LaunchBattleStage(string stageId, int nodeIndex, bool isBoss, int bonusGold = 0)
        {
            runService.PrepareBattleEntry(stageId, nodeIndex, isBoss, bonusGold);
            if (!runService.HasPlayableCombatScene(stageId))
            {
                OpenEra2StagePreviewModal(stageId, isBoss, bonusGold);
                return;
            }
            string sceneName = runService.ResolveSceneNameForStageId(stageId);
            if (Application.isPlaying)
                SceneManager.LoadScene(sceneName);
        }

        public void OpenEra2StagePreviewModal(string stageId, bool isBoss, int bonusGold = 0)
        {
            CloseActiveModal(checkSmokeTrigger: false);
            activeModal = WorldMapModalKind.StagePreview;
            previewStageId = stageId;
            previewStageIsBoss = isBoss;
            previewStageBonusGold = bonusGold;

            RectTransform frame = CreateModalFrame("Era2 Stage Preview", new Vector2(920f, 460f));
            AddHeaderRibbon(frame, LocalizationService.Get("worldmap.era2.stage_preview.title"), 166f, 32);

            WorldMapNodeState cur = runService.State.nodes[Mathf.Clamp(runService.State.currentTileIndex, 0, runService.State.nodes.Length - 1)];
            string locName = LocalizationService.Get($"loc.{cur.locationId}.name", cur.locationId);
            string body = LocalizationService.Format("worldmap.era2.stage_preview.body", locName);
            Text bodyTxt = CreateLabel(frame, "Body", body, new Vector2(0f, 36f), new Vector2(820f, 128f), 22, CreamText);
            bodyTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            GameTypography.StyleEpicTitle(bodyTxt, 22, CreamText, bold: false);

            int reward = (isBoss ? 240 : 85) + bonusGold;
            CreateButton(frame, "ResolveSkirmishBtn",
                LocalizationService.Format("worldmap.era2.stage_preview.btn", reward),
                new Vector2(0f, -130f), new Vector2(460f, 56f), CrimsonBtn, () =>
                {
                    PlayClip(coinChimeClip, 0.75f);
                    runService.RecordBattleVictory(reward, isBoss);
                    CloseActiveModal(checkSmokeTrigger: false);
                    if (isBoss)
                        OpenPostBossChoiceModal();
                    else
                        CheckWarSmokeBossTriggerAfterModal();
                });
        }

        private void OpenInitialModalIfNeeded()
        {
            if (runService?.State == null)
                return;

            if (runService.State.awaitingPostBossChoice)
            {
                OpenPostBossChoiceModal();
            }
            else if (runService.State.era1Completed)
            {
                OpenEraCompleteModal();
            }
            else if (!runService.State.preferenceChosen)
            {
                OpenPreferenceModal();
            }
            else if (runService.IsWarSmokeFull)
            {
                ShowToast(LocalizationService.Get("worldmap.war_smoke.max_warn"), 2.6f);
                if (Application.isPlaying)
                    StartCoroutine(DelayedBossLaunchRoutine());
            }
        }

        // ---------------- PUBLIC MODAL API (GAMEPLAY + QA) ----------------
        public void CloseActiveModal(bool checkSmokeTrigger = true)
        {
            bool wasPostBossShop = postBossShopActive;
            WorldMapModalKind previous = activeModal;
            activeModal = WorldMapModalKind.None;
            postBossShopActive = false;

            if (activeModalObject)
            {
                if (Application.isPlaying)
                    Destroy(activeModalObject);
                else
                    DestroyImmediate(activeModalObject);
                activeModalObject = null;
            }

            RefreshAllVisuals();

            if (wasPostBossShop)
            {
                runService.CompletePostBossShopVisit();
                OpenEraCompleteModal();
                return;
            }

            if (checkSmokeTrigger && (previous == WorldMapModalKind.Blacksmith ||
                previous == WorldMapModalKind.Merchant || previous == WorldMapModalKind.Event))
            {
                CheckWarSmokeBossTriggerAfterModal();
            }
        }

        public void OpenPreferenceModal()
        {
            CloseActiveModal(checkSmokeTrigger: false);
            activeModal = WorldMapModalKind.Preference;
            RectTransform frame = CreateModalFrame("Preference Modal", new Vector2(1140f, 620f));
            string prefTitleKey = runService?.State?.eraOrder == 2 ? "worldmap.pref.era2.title" : "worldmap.pref.title";
            AddHeaderRibbon(frame, LocalizationService.Get(prefTitleKey), 248f, 34);
            Text sub = CreateLabel(frame, "Sub", LocalizationService.Get("worldmap.pref.subtitle"),
                new Vector2(0f, 184f), new Vector2(980f, 36f), 22, MutedText);
            GameTypography.StyleEpicTitle(sub, 22, MutedText, bold: false);

            var options = new[]
            {
                (WorldMapNodeType.Blacksmith, 0, "worldmap.pref.blacksmith.title", "worldmap.pref.blacksmith.desc"),
                (WorldMapNodeType.Merchant,   1, "worldmap.pref.merchant.title",   "worldmap.pref.merchant.desc"),
                (WorldMapNodeType.Event,      2, "worldmap.pref.event.title",      "worldmap.pref.event.desc")
            };

            for (int i = 0; i < options.Length; i++)
            {
                var (nodeType, sealIdx, titleKey, descKey) = options[i];
                float x = (i - 1) * 340f;
                RectTransform card = CreateParchmentSurface(frame, $"PrefCard_{nodeType}", new Vector2(x, -42f), new Vector2(304f, 384f));
                Button btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card.GetComponent<Image>();
                WorldMapNodeType captured = nodeType;
                btn.onClick.AddListener(() =>
                {
                    PlayClip(coinChimeClip, 0.65f);
                    runService.SelectEraPreference(captured);
                    CloseActiveModal(checkSmokeTrigger: false);
                    RebuildTrackNodes();
                    RefreshAllVisuals();
                });

                // Crimson wax seal crest atop card
                Sprite seal = GetIndexedSprite(prefWaxSeals, sealIdx);
                RectTransform sealRect = CreateRect(card, "Seal", Vector2.one * 0.5f, new Vector2(0f, 132f), new Vector2(96f, 96f));
                Image sealImg = AddGraphic(sealRect, Color.white);
                sealImg.sprite = seal;
                sealImg.preserveAspect = true;

                Text title = CreateLabel(card, "Title", LocalizationService.Get(titleKey),
                    new Vector2(0f, 44f), new Vector2(236f, 42f), 25, ParchmentInk);
                GameTypography.StyleParchmentInk(title, 25, ParchmentInk, bold: true);

                Text desc = CreateLabel(card, "Desc", LocalizationService.Get(descKey),
                    new Vector2(0f, -52f), new Vector2(252f, 134f), 19, ParchmentInk);
                desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                desc.verticalOverflow = VerticalWrapMode.Truncate;
                desc.lineSpacing = 1.15f;
                GameTypography.StyleParchmentInk(desc, 19, ParchmentInk, bold: false);

                RectTransform cta = CreateButton(card, "ChooseBtn", LocalizationService.Get("worldmap.btn.confirm"),
                    new Vector2(0f, -148f), new Vector2(204f, 46f), CrimsonBtn, () =>
                    {
                        PlayClip(coinChimeClip, 0.65f);
                        runService.SelectEraPreference(captured);
                        CloseActiveModal(checkSmokeTrigger: false);
                        RebuildTrackNodes();
                        RefreshAllVisuals();
                    });
                cta.SetAsLastSibling();
            }
        }

        public void OpenBlacksmithModal(bool isPostBossVisit = false)
        {
            CloseActiveModal(checkSmokeTrigger: false);
            activeModal = WorldMapModalKind.Blacksmith;
            postBossShopActive = isPostBossVisit;

            RectTransform frame = CreateModalFrame("Blacksmith Modal", new Vector2(1180f, 720f));
            string smithTitleKey = IsEra2 ? "worldmap.blacksmith.era2.title" : "worldmap.blacksmith.title";
            string smithSubKey = IsEra2 ? "worldmap.blacksmith.era2.subtitle" : "worldmap.blacksmith.subtitle";
            AddHeaderRibbon(frame, LocalizationService.Get(smithTitleKey), 296f, 32);
            Text sub = CreateLabel(frame, "Sub", LocalizationService.Get(smithSubKey),
                new Vector2(0f, 232f), new Vector2(1020f, 32f), 20, MutedText);
            GameTypography.StyleEpicTitle(sub, 20, MutedText, bold: false);

            // Show current gold badge in modal top-right
            CreateGoldPill(frame, new Vector2(460f, 296f));

            var eraWeapons = GetEraWeapons(runService.State.eraOrder);
            BlacksmithRules rules = runService.Data?.Weapons?.blacksmithRules;
            for (int i = 0; i < eraWeapons.Count && i < 4; i++)
            {
                WeaponData weapon = eraWeapons[i];
                float y = 148f - i * 112f;
                RectTransform row = CreateDarkSubRow(frame, $"WeaponRow_{weapon.id}", new Vector2(0f, y), new Vector2(1080f, 98f));

                // Weapon Icon box
                RectTransform iconBox = CreateRect(row, "IconBox", new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(72f, 72f));
                AddGraphic(iconBox, Obsidian);
                Image iconImg = AddGraphic(CreateRect(iconBox, "Icon", Vector2.one * 0.5f, Vector2.zero, new Vector2(58f, 58f)), Color.white);
                iconImg.sprite = ResolveWeaponSprite(weapon.id);
                iconImg.preserveAspect = true;

                bool owned = runService.OwnsWeapon(weapon.id);
                int lvl = runService.GetWeaponUpgradeLevel(weapon.id);
                bool equipped = string.Equals(weapon.id, runService.State.equippedMeleeWeaponId, StringComparison.Ordinal) ||
                    string.Equals(weapon.id, runService.State.equippedRangedWeaponId, StringComparison.Ordinal);

                string wName = LocalizationService.Get($"weapon.{weapon.id}.name", weapon.nameZh);
                string titleStr = owned ? $"{wName}  +{lvl}" : wName;
                Text nameTxt = CreateLabel(row, "Name", titleStr, new Vector2(-190f, 22f), new Vector2(460f, 32f), 24, GoldText);
                nameTxt.alignment = TextAnchor.MiddleLeft;
                GameTypography.StyleEpicTitle(nameTxt, 24, GoldText, bold: true);

                int curDmg = rules != null ? WeaponUpgradeCalculator.ComputeScaledDamage(weapon, lvl, rules) : weapon.baseDamage;
                int nextCost = rules != null ? WeaponUpgradeCalculator.GetNextUpgradeCost(lvl, rules) : -1;
                int nextDmg = rules != null && nextCost >= 0 ? WeaponUpgradeCalculator.ComputeScaledDamage(weapon, lvl + 1, rules) : curDmg;
                string statStr = nextCost >= 0
                    ? LocalizationService.Format("worldmap.blacksmith.dmg", curDmg, nextDmg) + "  ·  " + LocalizationService.Get($"weapon.{weapon.id}.desc")
                    : $"{LocalizationService.Get("worldmap.blacksmith.max")} ({curDmg} DMG)";
                Text statTxt = CreateLabel(row, "Stats", statStr, new Vector2(-170f, -18f), new Vector2(500f, 40f), 17, CreamText);
                statTxt.alignment = TextAnchor.MiddleLeft;
                statTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                statTxt.verticalOverflow = VerticalWrapMode.Truncate;
                GameTypography.StyleHudPixel(statTxt, 17, CreamText);

                string capturedId = weapon.id;
                if (!owned)
                {
                    bool canAfford = runService.State.gold >= weapon.priceGold;
                    string label = LocalizationService.Format("worldmap.blacksmith.btn.buy", weapon.priceGold);
                    CreateButton(row, "BuyWeaponBtn", label, new Vector2(380f, 0f), new Vector2(246f, 52f),
                        canAfford ? CrimsonBtn : ObsidianDim, () =>
                        {
                            if (runService.TryBuyWeapon(capturedId))
                            {
                                PlayClip(forgeClangClip, 0.75f);
                                OpenBlacksmithModal(postBossShopActive);
                            }
                            else ShowToast(LocalizationService.Get("worldmap.blacksmith.no_gold"));
                        });
                }
                else
                {
                    if (nextCost >= 0)
                    {
                        bool canAfford = runService.State.gold >= nextCost;
                        string upgLabel = LocalizationService.Format("worldmap.blacksmith.btn.upgrade", nextCost);
                        CreateButton(row, "UpgradeBtn", upgLabel, new Vector2(262f, 0f), new Vector2(230f, 52f),
                            canAfford ? CrimsonBtn : ObsidianDim, () =>
                            {
                                if (runService.TryUpgradeWeapon(capturedId))
                                {
                                    PlayClip(forgeClangClip, 0.8f);
                                    OpenBlacksmithModal(postBossShopActive);
                                }
                                else ShowToast(LocalizationService.Get("worldmap.blacksmith.no_gold"));
                            });
                    }
                    else
                    {
                        CreateButton(row, "MaxBtn", LocalizationService.Get("worldmap.blacksmith.max"),
                            new Vector2(262f, 0f), new Vector2(230f, 52f), ObsidianDim, () => { });
                    }

                    string eqLabel = LocalizationService.Get(equipped ? "worldmap.blacksmith.btn.equipped" : "worldmap.blacksmith.btn.equip");
                    CreateButton(row, "EquipBtn", eqLabel, new Vector2(452f, 0f), new Vector2(126f, 52f),
                        equipped ? BronzeBtnActive : BronzeBtn, () =>
                        {
                            if (!equipped && runService.EquipWeapon(capturedId))
                            {
                                PlayClip(coinChimeClip, 0.6f);
                                OpenBlacksmithModal(postBossShopActive);
                            }
                        });
                }
            }

            CreateButton(frame, "LeaveBtn", LocalizationService.Get("worldmap.btn.leave"),
                new Vector2(0f, -304f), new Vector2(300f, 50f), BronzeBtn, () => CloseActiveModal());
        }

        public void OpenMerchantModal(bool isPostBossVisit = false)
        {
            CloseActiveModal(checkSmokeTrigger: false);
            activeModal = WorldMapModalKind.Merchant;
            postBossShopActive = isPostBossVisit;

            RectTransform frame = CreateModalFrame("Merchant Modal", new Vector2(1280f, 800f));
            AddHeaderRibbon(frame, LocalizationService.Get("worldmap.merchant.title"), 336f, 32);
            Text sub = CreateLabel(frame, "Sub", LocalizationService.Get("worldmap.merchant.subtitle"),
                new Vector2(0f, 278f), new Vector2(1080f, 30f), 19, MutedText);
            GameTypography.StyleEpicTitle(sub, 19, MutedText, bold: false);
            CreateGoldPill(frame, new Vector2(510f, 336f));

            // Section 1: Active Items (4 cards across top row — strict non-overlapping vertical bands!)
            Text sec1 = CreateLabel(frame, "SecActive", LocalizationService.Get("worldmap.merchant.sec.active"),
                new Vector2(-384f, 236f), new Vector2(400f, 28f), 21, GoldText);
            sec1.alignment = TextAnchor.MiddleLeft;
            GameTypography.StyleEpicTitle(sec1, 21, GoldText, bold: true);

            ActiveItemData[] items = runService.Data?.ItemsAndRelics?.activeItems ?? Array.Empty<ActiveItemData>();
            for (int i = 0; i < items.Length && i < 4; i++)
            {
                ActiveItemData item = items[i];
                float x = (i - 1.5f) * 298f;
                RectTransform card = CreateDarkSubRow(frame, $"ItemCard_{item.id}", new Vector2(x, 102f), new Vector2(284f, 234f));

                Image ico = AddGraphic(CreateRect(card, "Icon", Vector2.one * 0.5f, new Vector2(0f, 76f), new Vector2(52f, 52f)), Color.white);
                ico.sprite = GetIndexedSprite(itemAndRelicIcons, i);
                ico.preserveAspect = true;

                Text nm = CreateLabel(card, "Name", LocalizationService.Get($"item.{item.id}.name", item.nameZh),
                    new Vector2(0f, 30f), new Vector2(256f, 28f), 20, GoldText);
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 15; nm.resizeTextMaxSize = 20;
                GameTypography.StyleEpicTitle(nm, 20, GoldText, bold: true);

                Text ds = CreateLabel(card, "Desc", LocalizationService.Get($"item.{item.id}.desc", item.descriptionZh),
                    new Vector2(0f, -22f), new Vector2(250f, 66f), 15, CreamText);
                ds.horizontalOverflow = HorizontalWrapMode.Wrap;
                ds.verticalOverflow = VerticalWrapMode.Truncate;
                ds.lineSpacing = 0.98f;
                GameTypography.StyleHudPixel(ds, 15, CreamText);

                string capturedId = item.id;
                bool canAfford = runService.State.gold >= item.priceGold;
                CreateButton(card, "BuyItemBtn", LocalizationService.Format("worldmap.merchant.btn.buy", item.priceGold),
                    new Vector2(0f, -84f), new Vector2(204f, 38f), canAfford ? CrimsonBtn : ObsidianDim, () =>
                    {
                        if (runService.TryBuyActiveItem(capturedId))
                        {
                            PlayClip(coinChimeClip, 0.75f);
                            OpenMerchantModal(postBossShopActive);
                        }
                        else
                        {
                            ShowToast(LocalizationService.Get(canAfford ? "worldmap.merchant.slots_full" : "worldmap.blacksmith.no_gold"));
                        }
                    });
            }

            // Section 2: Passive Relics (6 cards in 3x2 grid — button strictly below description!)
            int ownedRelicCount = runService.State.ownedRelicIds?.Length ?? 0;
            Text sec2 = CreateLabel(frame, "SecRelics", LocalizationService.Format("worldmap.merchant.sec.relics", ownedRelicCount),
                new Vector2(-384f, -34f), new Vector2(400f, 28f), 21, GoldText);
            sec2.alignment = TextAnchor.MiddleLeft;
            GameTypography.StyleEpicTitle(sec2, 21, GoldText, bold: true);

            PassiveRelicData[] relics = runService.Data?.ItemsAndRelics?.passiveRelics ?? Array.Empty<PassiveRelicData>();
            for (int i = 0; i < relics.Length && i < 6; i++)
            {
                PassiveRelicData relic = relics[i];
                int col = i % 3;
                int rowIdx = i / 3;
                float x = (col - 1) * 400f;
                float y = -114f - rowIdx * 134f;
                RectTransform card = CreateDarkSubRow(frame, $"RelicCard_{relic.id}", new Vector2(x, y), new Vector2(384f, 122f));

                RectTransform iconRim = CreateRect(card, "IconRim", new Vector2(0f, 0.5f), new Vector2(42f, 4f), new Vector2(64f, 64f));
                AddGraphic(iconRim, BronzeBorder);
                RectTransform iconBg = CreateRect(iconRim, "IconBacking", Vector2.one * 0.5f, Vector2.zero, new Vector2(60f, 60f));
                AddGraphic(iconBg, new Color32(158, 132, 96, 255));
                Image ico = AddGraphic(CreateRect(iconBg, "Icon", Vector2.one * 0.5f, Vector2.zero, new Vector2(52f, 52f)), Color.white);
                ico.sprite = GetIndexedSprite(itemAndRelicIcons, 4 + i);
                ico.preserveAspect = true;

                Text nm = CreateLabel(card, "Name", LocalizationService.Get($"relic.{relic.id}.name", relic.nameZh),
                    new Vector2(32f, 38f), new Vector2(284f, 26f), 19, GoldText);
                nm.alignment = TextAnchor.MiddleLeft;
                GameTypography.StyleEpicTitle(nm, 19, GoldText, bold: true);

                Text ds = CreateLabel(card, "Desc", LocalizationService.Get($"relic.{relic.id}.desc", relic.descriptionZh),
                    new Vector2(32f, 4f), new Vector2(284f, 38f), 15, CreamText);
                ds.alignment = TextAnchor.MiddleLeft;
                ds.horizontalOverflow = HorizontalWrapMode.Wrap;
                ds.verticalOverflow = VerticalWrapMode.Truncate;
                GameTypography.StyleHudPixel(ds, 15, CreamText);

                bool owned = runService.HasRelic(relic.id);
                bool canAfford = !owned && runService.State.gold >= relic.priceGold;
                string capturedId = relic.id;
                string btnLabel = owned
                    ? LocalizationService.Get("worldmap.merchant.owned")
                    : LocalizationService.Format("worldmap.merchant.btn.buy", relic.priceGold);
                CreateButton(card, "BuyRelicBtn", btnLabel, new Vector2(104f, -38f), new Vector2(146f, 32f),
                    owned ? BronzeBtnActive : (canAfford ? CrimsonBtn : ObsidianDim), () =>
                    {
                        if (owned)
                            return;
                        if (runService.TryBuyRelic(capturedId))
                        {
                            PlayClip(coinChimeClip, 0.75f);
                            OpenMerchantModal(postBossShopActive);
                        }
                        else ShowToast(LocalizationService.Get("worldmap.blacksmith.no_gold"));
                    });
            }

            CreateButton(frame, "LeaveBtn", LocalizationService.Get("worldmap.btn.leave"),
                new Vector2(0f, -346f), new Vector2(300f, 48f), BronzeBtn, () => CloseActiveModal());
        }

        public void OpenEventModal(string eventId)
        {
            CloseActiveModal(checkSmokeTrigger: false);
            activeModal = WorldMapModalKind.Event;
            EventData evt = runService.GetEventData(eventId);
            activeEventId = evt != null ? evt.id : "evt_e1_arab_caravan";

            RectTransform frame = CreateModalFrame("Event Modal", new Vector2(960f, 600f));
            RectTransform scroll = CreateParchmentSurface(frame, "EventParchment", Vector2.zero, new Vector2(896f, 536f));

            string loc = LocalizationService.Get($"event.{activeEventId}.location", evt?.locationZh ?? string.Empty);
            string title = LocalizationService.Get($"event.{activeEventId}.title", evt?.titleZh ?? string.Empty);
            string body = LocalizationService.Get($"event.{activeEventId}.body", evt?.bodyZh ?? string.Empty);

            Text header = CreateLabel(scroll, "Header", $"{loc}  ·  {title}",
                new Vector2(0f, 204f), new Vector2(780f, 44f), 29, ParchmentInk);
            GameTypography.StyleParchmentInk(header, 29, ParchmentInk, bold: true);

            Text narrative = CreateLabel(scroll, "Body", body,
                new Vector2(0f, 102f), new Vector2(756f, 124f), 22, ParchmentInk);
            narrative.horizontalOverflow = HorizontalWrapMode.Wrap;
            narrative.lineSpacing = 1.18f;
            GameTypography.StyleParchmentInk(narrative, 22, ParchmentInk, bold: false);

            EventChoiceData[] choices = evt?.choices ?? Array.Empty<EventChoiceData>();
            for (int i = 0; i < choices.Length; i++)
            {
                EventChoiceData choice = choices[i];
                float y = -28f - i * 82f;
                string label = LocalizationService.Get($"event.{activeEventId}.choice.{choice.id}", choice.labelZh);
                EventChoiceData captured = choice;
                RectTransform btnRect = CreateButton(scroll, $"EventChoice_{choice.id}", label,
                    new Vector2(0f, y), new Vector2(768f, 66f), BronzeBtn, () =>
                    {
                        if (!runService.TryApplyEventChoice(captured, out string ambushStage))
                        {
                            ShowToast(LocalizationService.Get("worldmap.event.not_enough_gold"));
                            return;
                        }
                        PlayClip(coinChimeClip, 0.7f);
                        if (!string.IsNullOrEmpty(ambushStage))
                        {
                            CloseActiveModal(checkSmokeTrigger: false);
                            LaunchBattleStage(ambushStage, runService.State.currentTileIndex, isBoss: false, bonusGold: captured.goldRewardBonus);
                        }
                        else
                        {
                            ShowToast(LocalizationService.Get("worldmap.event.result.done"));
                            CloseActiveModal(checkSmokeTrigger: true);
                        }
                    });
                Text txt = btnRect.GetComponentInChildren<Text>();
                if (txt)
                {
                    txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                    GameTypography.StyleHudPixel(txt, 21, CreamText);
                }
            }
        }

        public void OpenLoadoutModal()
        {
            CloseActiveModal(checkSmokeTrigger: false);
            activeModal = WorldMapModalKind.Loadout;
            RectTransform frame = CreateModalFrame("Loadout Modal", new Vector2(1120f, 700f));
            AddHeaderRibbon(frame, LocalizationService.Get("worldmap.loadout.title"), 286f, 32);
            CreateGoldPill(frame, new Vector2(430f, 286f));

            // Weapons row
            Text wSec = CreateLabel(frame, "SecWep", LocalizationService.Get("worldmap.loadout.weapons"),
                new Vector2(-310f, 212f), new Vector2(360f, 28f), 22, GoldText);
            wSec.alignment = TextAnchor.MiddleLeft;
            GameTypography.StyleEpicTitle(wSec, 22, GoldText, bold: true);

            string[] owned = runService.State.ownedWeaponIds ?? Array.Empty<string>();
            for (int i = 0; i < owned.Length && i < 4; i++)
            {
                string wid = owned[i];
                WeaponData wd = runService.Data?.GetWeapon(wid);
                if (wd == null) continue;
                int lvl = runService.GetWeaponUpgradeLevel(wid);
                bool eq = string.Equals(wid, runService.State.equippedMeleeWeaponId, StringComparison.Ordinal) ||
                    string.Equals(wid, runService.State.equippedRangedWeaponId, StringComparison.Ordinal);

                float x = (i - 1.5f) * 252f;
                RectTransform card = CreateDarkSubRow(frame, $"LoadoutWep_{wid}", new Vector2(x, 118f), new Vector2(236f, 138f));
                Image ico = AddGraphic(CreateRect(card, "Ico", Vector2.one * 0.5f, new Vector2(0f, 34f), new Vector2(48f, 48f)), Color.white);
                ico.sprite = ResolveWeaponSprite(wid);
                ico.preserveAspect = true;
                Text nm = CreateLabel(card, "Name", $"{LocalizationService.Get($"weapon.{wid}.name", wd.nameZh)} +{lvl}",
                    new Vector2(0f, -8f), new Vector2(218f, 26f), 17, GoldText);
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 13; nm.resizeTextMaxSize = 18;
                GameTypography.StyleHudPixel(nm, 17, GoldText);

                string captured = wid;
                CreateButton(card, "EqBtn", LocalizationService.Get(eq ? "worldmap.blacksmith.btn.equipped" : "worldmap.blacksmith.btn.equip"),
                    new Vector2(0f, -44f), new Vector2(156f, 32f), eq ? BronzeBtnActive : BronzeBtn, () =>
                    {
                        if (!eq && runService.EquipWeapon(captured))
                            OpenLoadoutModal();
                    });
            }

            // Active Items row
            Text iSec = CreateLabel(frame, "SecItems", LocalizationService.Get("worldmap.loadout.items"),
                new Vector2(-310f, 12f), new Vector2(400f, 28f), 22, GoldText);
            iSec.alignment = TextAnchor.MiddleLeft;
            GameTypography.StyleEpicTitle(iSec, 22, GoldText, bold: true);

            for (int s = 0; s < 2; s++)
            {
                ActiveItemSlotState slot = runService.State.activeItems != null && s < runService.State.activeItems.Length
                    ? runService.State.activeItems[s] : null;
                float x = (s == 0 ? -254f : 254f);
                RectTransform box = CreateDarkSubRow(frame, $"LoadoutItem_{s}", new Vector2(x, -56f), new Vector2(484f, 84f));
                bool has = slot != null && !string.IsNullOrEmpty(slot.itemId);
                if (has)
                {
                    int iconIdx = ResolveActiveItemIconIndex(slot.itemId);
                    Image ico = AddGraphic(CreateRect(box, "Ico", new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(52f, 52f)), Color.white);
                    ico.sprite = GetIndexedSprite(itemAndRelicIcons, iconIdx);
                    ico.preserveAspect = true;
                    string label = $"[{s + 1}]  {LocalizationService.Get($"item.{slot.itemId}.name")}  ({slot.charges}/{slot.maxCharges})";
                    Text t = CreateLabel(box, "Text", label, new Vector2(36f, 0f), new Vector2(374f, 34f), 20, CreamText);
                    t.alignment = TextAnchor.MiddleLeft;
                    GameTypography.StyleEpicTitle(t, 20, CreamText, bold: false);
                }
                else
                {
                    Text t = CreateLabel(box, "Empty", $"[{s + 1}]  {LocalizationService.Get("worldmap.loadout.empty")}",
                        Vector2.zero, new Vector2(380f, 34f), 20, MutedText);
                    GameTypography.StyleHudPixel(t, 20, MutedText);
                }
            }

            // Passive Relics row
            Text rSec = CreateLabel(frame, "SecRelics", LocalizationService.Get("worldmap.loadout.relics"),
                new Vector2(-310f, -128f), new Vector2(360f, 28f), 22, GoldText);
            rSec.alignment = TextAnchor.MiddleLeft;
            GameTypography.StyleEpicTitle(rSec, 22, GoldText, bold: true);

            string[] relics = runService.State.ownedRelicIds ?? Array.Empty<string>();
            for (int r = 0; r < 6; r++)
            {
                float x = (r - 2.5f) * 168f;
                RectTransform cell = CreateDarkSubRow(frame, $"RelicSlot_{r}", new Vector2(x, -198f), new Vector2(156f, 86f));
                if (r < relics.Length && !string.IsNullOrEmpty(relics[r]))
                {
                    Image ico = AddGraphic(CreateRect(cell, "Ico", Vector2.one * 0.5f, new Vector2(0f, 16f), new Vector2(36f, 36f)), Color.white);
                    ico.sprite = GetIndexedSprite(itemAndRelicIcons, ResolveRelicIconIndex(relics[r]));
                    ico.preserveAspect = true;
                    Text nm = CreateLabel(cell, "Name", LocalizationService.Get($"relic.{relics[r]}.name"),
                        new Vector2(0f, -20f), new Vector2(142f, 30f), 14, CreamText);
                    nm.horizontalOverflow = HorizontalWrapMode.Wrap;
                    nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 12; nm.resizeTextMaxSize = 15;
                    GameTypography.StyleHudPixel(nm, 14, CreamText);
                }
                else
                {
                    Text emp = CreateLabel(cell, "Empty", LocalizationService.Get("worldmap.loadout.empty"),
                        Vector2.zero, new Vector2(120f, 24f), 16, MutedText);
                    GameTypography.StyleHudPixel(emp, 16, MutedText);
                }
            }

            CreateButton(frame, "CloseBtn", LocalizationService.Get("worldmap.btn.close"),
                new Vector2(0f, -296f), new Vector2(260f, 48f), BronzeBtn, () => CloseActiveModal(checkSmokeTrigger: false));
        }

        public void OpenPostBossChoiceModal()
        {
            CloseActiveModal(checkSmokeTrigger: false);
            activeModal = WorldMapModalKind.PostBossChoice;
            RectTransform frame = CreateModalFrame("PostBoss Choice Modal", new Vector2(1020f, 540f));
            AddHeaderRibbon(frame, LocalizationService.Get("boss.victory.title"), 208f, 32, width: 570f);
            CreateGoldPill(frame, new Vector2(398f, 208f));

            Text sub = CreateLabel(frame, "Sub", LocalizationService.Get("boss.victory.subtitle"),
                new Vector2(0f, 134f), new Vector2(900f, 56f), 23, CreamText);
            sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            GameTypography.StyleEpicTitle(sub, 23, CreamText, bold: false);

            // Choice 1: Blacksmith Forge
            RectTransform smithCard = CreateParchmentSurface(frame, "PostBoss_Blacksmith", new Vector2(-228f, -66f), new Vector2(416f, 296f));
            Image sSeal = AddGraphic(CreateRect(smithCard, "Seal", Vector2.one * 0.5f, new Vector2(0f, 84f), new Vector2(84f, 84f)), Color.white);
            sSeal.sprite = GetIndexedSprite(prefWaxSeals, 0);
            sSeal.preserveAspect = true;
            Text sTxt = CreateLabel(smithCard, "Title", LocalizationService.Get("boss.victory.choose_blacksmith"),
                new Vector2(0f, -8f), new Vector2(332f, 68f), 21, ParchmentInk);
            sTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            sTxt.lineSpacing = 1.12f;
            GameTypography.StyleParchmentInk(sTxt, 21, ParchmentInk, bold: true);
            CreateButton(smithCard, "GoSmithBtn", LocalizationService.Get("worldmap.blacksmith.title"),
                new Vector2(0f, -96f), new Vector2(276f, 46f), CrimsonBtn, () =>
                {
                    PlayClip(forgeClangClip, 0.7f);
                    OpenBlacksmithModal(isPostBossVisit: true);
                });

            // Choice 2: Traveling Merchant
            RectTransform merchCard = CreateParchmentSurface(frame, "PostBoss_Merchant", new Vector2(228f, -66f), new Vector2(416f, 296f));
            Image mSeal = AddGraphic(CreateRect(merchCard, "Seal", Vector2.one * 0.5f, new Vector2(0f, 84f), new Vector2(84f, 84f)), Color.white);
            mSeal.sprite = GetIndexedSprite(prefWaxSeals, 1);
            mSeal.preserveAspect = true;
            Text mTxt = CreateLabel(merchCard, "Title", LocalizationService.Get("boss.victory.choose_merchant"),
                new Vector2(0f, -8f), new Vector2(332f, 68f), 21, ParchmentInk);
            mTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            mTxt.lineSpacing = 1.12f;
            GameTypography.StyleParchmentInk(mTxt, 21, ParchmentInk, bold: true);
            CreateButton(merchCard, "GoMerchBtn", LocalizationService.Get("worldmap.merchant.title"),
                new Vector2(0f, -96f), new Vector2(276f, 46f), CrimsonBtn, () =>
                {
                    PlayClip(coinChimeClip, 0.7f);
                    OpenMerchantModal(isPostBossVisit: true);
                });
        }

        public void OpenEraCompleteModal()
        {
            CloseActiveModal(checkSmokeTrigger: false);
            activeModal = WorldMapModalKind.EraComplete;
            bool canAdvanceEra2 = runService?.State != null && runService.State.eraOrder == 1;
            RectTransform frame = CreateModalFrame("Era Complete Modal", new Vector2(920f, 470f));
            string titleKey = canAdvanceEra2 ? "era1.complete.title" : "era2.complete.title";
            string bodyKey = canAdvanceEra2 ? "era1.complete.body" : "era2.complete.body";
            AddHeaderRibbon(frame, LocalizationService.Get(titleKey), 168f, 34);

            Text body = CreateLabel(frame, "Body", LocalizationService.Get(bodyKey),
                new Vector2(0f, 40f), new Vector2(800f, 128f), 23, CreamText);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            GameTypography.StyleEpicTitle(body, 23, CreamText, bold: false);

            if (canAdvanceEra2)
            {
                CreateButton(frame, "AdvanceEra2Btn", LocalizationService.Get("worldmap.btn.advance_era2"),
                    new Vector2(-180f, -138f), new Vector2(340f, 56f), CrimsonBtn, () =>
                    {
                        PlayClip(forgeClangClip, 0.75f);
                        AdvanceIntoEra2();
                    });
                CreateButton(frame, "NewRunBtn", LocalizationService.Get("worldmap.btn.new_run"),
                    new Vector2(210f, -138f), new Vector2(280f, 56f), BronzeBtn, () =>
                    {
                        runService.StartNewCampaign();
                        RebuildTrackNodes();
                        RefreshAllVisuals();
                        OpenPreferenceModal();
                    });
            }
            else
            {
                CreateButton(frame, "NewRunBtn", LocalizationService.Get("worldmap.btn.new_run"),
                    new Vector2(0f, -138f), new Vector2(320f, 56f), CrimsonBtn, () =>
                    {
                        runService.StartNewCampaign();
                        RebuildTrackNodes();
                        RefreshAllVisuals();
                        OpenPreferenceModal();
                    });
            }
        }

        public void AdvanceIntoEra2()
        {
            if (runService == null || !runService.AdvanceToNextEra())
                return;
            CloseActiveModal(checkSmokeTrigger: false);
            RebuildTrackNodes();
            RefreshAllVisuals();
            OpenPreferenceModal();
        }

        // ---------------- UI CONSTRUCTION ----------------
        private void BuildWorldMapUi()
        {
            var canvasGo = new GameObject("WorldMap_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            rootCanvas = canvasGo.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 10;
            rootCanvas.pixelPerfect = false;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)canvasGo.transform;

            // 1. Antique Parchment World Map Base (framed cleanly at 1.48x strategic theater scale)
            RectTransform mapViewport = CreateStretchRect(canvasRect, "MapViewport");
            mapViewport.gameObject.AddComponent<RectMask2D>();
            RectTransform bgRect = CreateRect(mapViewport, "ParchmentBaseMap", Vector2.one * 0.5f,
                new Vector2((0.5f - MapFocusX) * 1920f * MapTheaterZoom, (MapFocusY - 0.5f) * 1080f * MapTheaterZoom),
                new Vector2(1920f * MapTheaterZoom, 1080f * MapTheaterZoom));
            baseMapImage = AddGraphic(bgRect, Color.white);
            baseMapImage.sprite = parchmentBaseMap;
            baseMapImage.preserveAspect = false;

            // 2. Dynamic Mediterranean / European Track Layer
            trackLayer = CreateStretchRect(canvasRect, "CampaignTrackLayer");

            // 3. Top-Left Era Banner (Classical Era + Preference Seal + Gold + Loadout)
            BuildTopLeftBanner(canvasRect);

            // 4. Top-Right Continuous War Smoke Meter + Bilingual Toggle
            BuildTopRightWarSmokeBar(canvasRect);

            // 5. Bottom-Center Location Ribbon & Toast
            BuildBottomLocationRibbon(canvasRect);

            // 6. Bottom-Right Direct-Click 3-Tone Flat Pixel Bone Die (ZERO ROLL BUTTON!)
            BuildClickableBoneDie(canvasRect);

            // 7. Modal Overlay Layer
            modalLayer = CreateStretchRect(canvasRect, "ModalOverlayLayer");

            RebuildTrackNodes();
            EnsureEventSystem();
        }

        private void BuildTopLeftBanner(RectTransform parent)
        {
            RectTransform panel = CreateBronzeSurface(parent, "TopLeft_EraBanner", new Vector2(0f, 1f), new Vector2(256f, -72f), new Vector2(476f, 108f));

            eraTitleLabel = CreateLabel(panel, "EraTitle", "", new Vector2(4f, 22f), new Vector2(424f, 36f), 26, GoldText);
            eraTitleLabel.alignment = TextAnchor.MiddleLeft;
            eraTitleLabel.resizeTextForBestFit = true; eraTitleLabel.resizeTextMinSize = 18; eraTitleLabel.resizeTextMaxSize = 26;
            GameTypography.StyleEpicTitle(eraTitleLabel, 26, GoldText, bold: true);

            eraSubLabel = CreateLabel(panel, "EraSub", "", new Vector2(-148f, -21f), new Vector2(120f, 28f), 19, MutedText);
            eraSubLabel.alignment = TextAnchor.MiddleLeft;
            GameTypography.StyleHudPixel(eraSubLabel, 19, MutedText);

            // Crimson Preference Wax Seal
            RectTransform sealR = CreateRect(panel, "PrefWaxSeal", Vector2.one * 0.5f, new Vector2(-62f, -21f), new Vector2(40f, 40f));
            prefSealImage = AddGraphic(sealR, Color.white);
            prefSealImage.preserveAspect = true;

            // Gold Coin + Count
            RectTransform coinR = CreateRect(panel, "GoldCoin", Vector2.one * 0.5f, new Vector2(0f, -21f), new Vector2(28f, 28f));
            Image coinImg = AddGraphic(coinR, Color.white);
            coinImg.sprite = iconGoldCoin;
            coinImg.preserveAspect = true;
            goldLabel = CreateLabel(panel, "GoldCount", "90", new Vector2(56f, -21f), new Vector2(80f, 30f), 22, GoldText);
            goldLabel.alignment = TextAnchor.MiddleLeft;
            GameTypography.StyleHudPixel(goldLabel, 22, GoldText);

            // Loadout Button
            RectTransform loadBtn = CreateButton(panel, "LoadoutBtn", "", new Vector2(154f, -21f), new Vector2(124f, 34f), BronzeBtn, () =>
            {
                if (!isRollingOrMoving)
                    OpenLoadoutModal();
            });
            loadoutBtnLabel = loadBtn.GetComponentInChildren<Text>();
            GameTypography.StyleHudPixel(loadoutBtnLabel, 18, CreamText);
        }

        private void BuildTopRightWarSmokeBar(RectTransform parent)
        {
            RectTransform panel = CreateBronzeSurface(parent, "TopRight_WarSmokeBar", Vector2.one, new Vector2(-304f, -54f), new Vector2(572f, 70f));

            warSmokeLabel = CreateLabel(panel, "WarSmokeTitle", "", new Vector2(-150f, 0f), new Vector2(224f, 34f), 22, GoldText);
            warSmokeLabel.alignment = TextAnchor.MiddleLeft;
            warSmokeLabel.resizeTextForBestFit = true; warSmokeLabel.resizeTextMinSize = 16; warSmokeLabel.resizeTextMaxSize = 22;
            GameTypography.StyleEpicTitle(warSmokeLabel, 22, GoldText, bold: true);

            // Continuous horizontal forged-bronze War Smoke progress bar (NO segmented square boxes!)
            RectTransform barFrameRect = CreateRect(panel, "WarSmokeFrame", Vector2.one * 0.5f, new Vector2(88f, 0f), new Vector2(246f, 30f));
            Image frameImg = AddGraphic(barFrameRect, Color.white);
            frameImg.sprite = warSmokeFrameSprite;
            frameImg.type = warSmokeFrameSprite && warSmokeFrameSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;

            RectTransform fillRect = CreateRect(barFrameRect, "WarSmokeContinuousFill", Vector2.one * 0.5f, Vector2.zero, new Vector2(230f, 16f));
            warSmokeFill = AddGraphic(fillRect, Color.white);
            warSmokeFill.sprite = warSmokeFillSprite;
            warSmokeFill.type = Image.Type.Filled;
            warSmokeFill.fillMethod = Image.FillMethod.Horizontal;
            warSmokeFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            warSmokeFill.fillAmount = 0f;

            // Crimson Ares Helmet Wax Seal cap on right end of War Smoke bar
            RectTransform aresCap = CreateRect(panel, "AresSealCap", Vector2.one * 0.5f, new Vector2(244f, 0f), new Vector2(52f, 52f));
            Image capImg = AddGraphic(aresCap, Color.white);
            capImg.sprite = GetIndexedSprite(prefWaxSeals, 3);
            capImg.preserveAspect = true;

            // Bilingual 中/EN toggle directly beneath top-right bar
            RectTransform langBtn = CreateButton(parent, "LanguageToggleBtn", "", new Vector2(0f, 0f), new Vector2(114f, 38f), BronzeBtn,
                () => LocalizationService.ToggleLanguage());
            langBtn.anchorMin = langBtn.anchorMax = Vector2.one;
            langBtn.anchoredPosition = new Vector2(-78f, -118f);
            langBtnLabel = langBtn.GetComponentInChildren<Text>();
            GameTypography.StyleHudPixel(langBtnLabel, 19, CreamText);
        }

        private void BuildBottomLocationRibbon(RectTransform parent)
        {
            RectTransform ribbon = CreateBronzeSurface(parent, "Bottom_LocationRibbon", new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(1140f, 56f));
            locationBannerLabel = CreateLabel(ribbon, "LocationText", "", Vector2.zero, new Vector2(1060f, 40f), 23, CreamText);
            locationBannerLabel.resizeTextForBestFit = true; locationBannerLabel.resizeTextMinSize = 15; locationBannerLabel.resizeTextMaxSize = 23;
            GameTypography.StyleEpicTitle(locationBannerLabel, 23, CreamText, bold: true);

            // Toast notification near top center
            RectTransform toastR = CreateBronzeSurface(parent, "ToastBanner", new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(820f, 54f));
            toastPanel = toastR.gameObject;
            toastLabel = CreateLabel(toastR, "ToastText", "", Vector2.zero, new Vector2(760f, 40f), 22, GoldText);
            toastLabel.resizeTextForBestFit = true; toastLabel.resizeTextMinSize = 15; toastLabel.resizeTextMaxSize = 22;
            GameTypography.StyleEpicTitle(toastLabel, 22, GoldText, bold: true);
            toastPanel.SetActive(false);
        }

        private void BuildClickableBoneDie(RectTransform parent)
        {
            // Direct-click Antique Bone Die in bottom-right corner — ZERO "ROLL" button & ZERO flat square box!
            dieRect = CreateRect(parent, "ClickableBoneDie", new Vector2(1f, 0f), new Vector2(-134f, 122f), new Vector2(124f, 124f));

            RectTransform faceRect = CreateRect(dieRect, "DieFace", Vector2.one * 0.5f, Vector2.zero, new Vector2(120f, 120f));
            dieImage = AddGraphic(faceRect, Color.white);
            dieImage.preserveAspect = true;
            dieImage.raycastTarget = true;

            dieButton = dieRect.gameObject.AddComponent<Button>();
            dieButton.targetGraphic = dieImage;
            dieButton.navigation = new Navigation { mode = Navigation.Mode.None };
            dieButton.onClick.AddListener(TriggerDiceRoll);

            // Clean dark pill hint cleanly inset 22px from screen right & bottom edges
            RectTransform hintPill = CreateRect(parent, "DieHintPill", new Vector2(1f, 0f), new Vector2(-150f, 36f), new Vector2(256f, 32f));
            AddGraphic(hintPill, new Color32(18, 12, 10, 200));
            RectTransform hintR = CreateRect(hintPill, "DieHint", Vector2.one * 0.5f, Vector2.zero, new Vector2(244f, 28f));
            diceHintLabel = hintR.gameObject.AddComponent<Text>();
            diceHintLabel.alignment = TextAnchor.MiddleCenter;
            diceHintLabel.resizeTextForBestFit = true; diceHintLabel.resizeTextMinSize = 13; diceHintLabel.resizeTextMaxSize = 18;
            diceHintLabel.raycastTarget = false;
            GameTypography.StyleHudPixel(diceHintLabel, 18, CreamText);

            SetRestingDieFace(runService?.State?.lastRolledDie ?? 1);
        }

        private void RebuildTrackNodes()
        {
            for (int i = trackLayer.childCount - 1; i >= 0; i--)
            {
                GameObject child = trackLayer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            nodeRects.Clear();
            nodeImages.Clear();
            nodeFlags.Clear();
            pathSegments.Clear();

            WorldMapNodeState[] nodes = runService?.State?.nodes;
            if (nodes == null || nodes.Length == 0)
                return;

            // 1. Dashed antique ink connector segments between consecutive tiles
            for (int i = 0; i < nodes.Length - 1; i++)
            {
                Vector2 a = GetTileCanvasPosition(i);
                Vector2 b = GetTileCanvasPosition(i + 1);
                Vector2 diff = b - a;
                float dist = diff.magnitude;
                float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
                int dashes = Mathf.Max(2, Mathf.RoundToInt(dist / 14f));
                for (int d = 0; d < dashes; d++)
                {
                    float t0 = (d + 0.18f) / dashes;
                    float t1 = (d + 0.72f) / dashes;
                    Vector2 mid = Vector2.Lerp(a, b, (t0 + t1) * 0.5f);
                    float len = dist * (t1 - t0);
                    RectTransform dash = CreateRect(trackLayer, $"Dash_{i}_{d}", Vector2.zero, mid, new Vector2(len, 4f));
                    dash.localRotation = Quaternion.Euler(0f, 0f, angle);
                    Image img = AddGraphic(dash, InkPath);
                    pathSegments.Add(img);
                }
            }

            // 2. Node Medallions + Standard Roman Aquila Banners + Crimson Cannae Boss Wax Seal
            for (int i = 0; i < nodes.Length; i++)
            {
                WorldMapNodeState node = nodes[i];
                bool isBoss = node.nodeType == WorldMapNodeType.Boss;
                float size = isBoss ? 68f : 44f;
                Vector2 pos = GetTileCanvasPosition(i);

                RectTransform rect = CreateRect(trackLayer, $"Tile_{i:D2}_{node.locationId}", Vector2.zero, pos, new Vector2(size, size));
                Image img = AddGraphic(rect, Color.white);
                img.preserveAspect = true;
                img.raycastTarget = true;

                // Pointer hover listener to inspect real historical place name on bottom ribbon
                int capturedIdx = i;
                var trigger = rect.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ =>
                {
                    hoveredTileIndex = capturedIdx;
                    UpdateLocationBanner(capturedIdx);
                });
                var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                exit.callback.AddListener(_ =>
                {
                    hoveredTileIndex = -1;
                    UpdateLocationBanner(runService.State.currentTileIndex);
                });
                trigger.triggers.Add(enter);
                trigger.triggers.Add(exit);

                nodeRects.Add(rect);
                nodeImages.Add(img);

                // Standard Era Banner Flag planted beside Start & cleared Battle nodes
                RectTransform flagRect = CreateRect(rect, "RomanStandardFlag", Vector2.one * 0.5f, new Vector2(20f, 16f), new Vector2(24f, 36f));
                Image flagImg = AddGraphic(flagRect, Color.white);
                flagImg.sprite = IsEra2 ? (medievalStandardSprite ? medievalStandardSprite : romanStandardSprite) : romanStandardSprite;
                flagImg.preserveAspect = true;
                flagRect.gameObject.SetActive(false);
                nodeFlags.Add(flagRect.gameObject);
            }

            // 3. Era-Matched Cast-Iron Hero Pawn standing on current tile
            pawnRect = CreateRect(trackLayer, "HeroPawn", Vector2.zero,
                GetTileCanvasPosition(runService.State.currentTileIndex) + new Vector2(0f, 26f), new Vector2(54f, 72f));
            Image pawnImg = AddGraphic(pawnRect, Color.white);
            pawnImg.sprite = IsEra2 ? (heroPawnEra2Sprite ? heroPawnEra2Sprite : heroPawnSprite) : heroPawnSprite;
            pawnImg.preserveAspect = true;
        }

        private bool IsEra2 => runService?.State != null && runService.State.eraOrder >= 2;

        private Vector2 GetTileCanvasPosition(int tileIndex)
        {
            WorldMapNodeState[] nodes = runService?.State?.nodes;
            if (nodes == null || nodes.Length == 0)
                return new Vector2(960f, 540f);
            int idx = Mathf.Clamp(tileIndex, 0, nodes.Length - 1);
            float sx = ((nodes[idx].mapX - MapFocusX) * MapTheaterZoom + 0.5f) * 1920f;
            float sy = (1f - ((nodes[idx].mapY - MapFocusY) * MapTheaterZoom + 0.5f)) * 1080f;
            return new Vector2(sx, sy);
        }

        public void RefreshAllVisuals()
        {
            if (runService?.State == null)
                return;

            RefreshTopHud();
            RefreshTrackVisuals();
            UpdateLocationBanner(hoveredTileIndex >= 0 ? hoveredTileIndex : runService.State.currentTileIndex);
            SetRestingDieFace(runService.State.lastRolledDie);
            if (diceHintLabel)
                diceHintLabel.text = LocalizationService.Get("worldmap.dice.hint");
            if (langBtnLabel)
                langBtnLabel.text = LocalizationService.Get("ui.lang.toggle");
        }

        private void RefreshTopHud()
        {
            RunStateData st = runService.State;
            if (eraTitleLabel)
            {
                eraTitleLabel.text = LocalizationService.Get($"worldmap.era.{st.eraOrder}.title");
                GameTypography.StyleEpicTitle(eraTitleLabel, 28, GoldText, bold: true);
            }
            if (eraSubLabel)
                eraSubLabel.text = LocalizationService.Format("worldmap.status.tile", st.currentTileIndex, Mathf.Max(12, st.nodes.Length - 1));
            if (goldLabel)
                goldLabel.text = st.gold.ToString();
            if (loadoutBtnLabel)
                loadoutBtnLabel.text = LocalizationService.Get("worldmap.btn.loadout");

            if (prefSealImage)
            {
                int sealIdx = st.preferredNodeType switch
                {
                    WorldMapNodeType.Merchant => 1,
                    WorldMapNodeType.Event => 2,
                    _ => 0
                };
                prefSealImage.sprite = GetIndexedSprite(prefWaxSeals, sealIdx);
                prefSealImage.enabled = st.preferenceChosen;
            }

            if (warSmokeLabel)
            {
                warSmokeLabel.text = LocalizationService.Format("worldmap.war_smoke.label", st.warSmoke, runService.WarSmokeMax);
                GameTypography.StyleEpicTitle(warSmokeLabel, 23, st.warSmoke >= runService.WarSmokeMax ? new Color32(255, 130, 96, 255) : GoldText, bold: true);
            }

            if (!Application.isPlaying && warSmokeFill)
            {
                displayedSmokeRatio = Mathf.Clamp01((float)st.warSmoke / Mathf.Max(1, runService.WarSmokeMax));
                warSmokeFill.fillAmount = displayedSmokeRatio;
            }
        }

        private void RefreshTrackVisuals()
        {
            if (baseMapImage)
                baseMapImage.color = IsEra2 ? new Color32(218, 224, 236, 255) : Color.white;

            WorldMapNodeState[] nodes = runService.State.nodes;
            if (nodes == null || nodeImages.Count != nodes.Length)
                return;

            for (int i = 0; i < nodes.Length; i++)
            {
                WorldMapNodeState node = nodes[i];
                if (node.nodeType == WorldMapNodeType.Boss)
                {
                    nodeImages[i].sprite = IsEra2 && bossWaxSealEra2Sprite ? bossWaxSealEra2Sprite : bossWaxSealSprite;
                    nodeImages[i].color = Color.white;
                }
                else
                {
                    bool showCleared = node.visited && i > 0 && i != runService.State.currentTileIndex;
                    int medIdx = showCleared ? 5 : node.nodeType switch
                    {
                        WorldMapNodeType.Start => 0,
                        WorldMapNodeType.Battle => 1,
                        WorldMapNodeType.Blacksmith => 2,
                        WorldMapNodeType.Merchant => 3,
                        WorldMapNodeType.Event => 4,
                        _ => 0
                    };
                    nodeImages[i].sprite = GetIndexedSprite(nodeMedallions, medIdx);
                    nodeImages[i].color = i == runService.State.currentTileIndex
                        ? new Color32(255, 248, 224, 255)
                        : (showCleared ? new Color32(190, 174, 152, 240) : Color.white);
                }

                // Show authentic Roman Aquila banner on Start and cleared Battle victories
                if (i < nodeFlags.Count && nodeFlags[i])
                    nodeFlags[i].SetActive(i == 0 || (node.visited && node.nodeType == WorldMapNodeType.Battle));
            }

            if (pawnRect && !isRollingOrMoving)
                pawnRect.anchoredPosition = GetTileCanvasPosition(runService.State.currentTileIndex) + new Vector2(0f, 26f);
        }

        private void UpdateLocationBanner(int tileIndex)
        {
            if (!locationBannerLabel || runService?.State?.nodes == null || runService.State.nodes.Length == 0)
                return;
            int idx = Mathf.Clamp(tileIndex, 0, runService.State.nodes.Length - 1);
            WorldMapNodeState node = runService.State.nodes[idx];

            string locName = LocalizationService.Get($"loc.{node.locationId}.name", node.locationId);
            string region = LocalizationService.Get($"loc.{node.locationId}.region", string.Empty);
            string roleKey = node.nodeType switch
            {
                WorldMapNodeType.Start => "worldmap.node.start",
                WorldMapNodeType.Battle => "worldmap.node.battle",
                WorldMapNodeType.Blacksmith => "worldmap.node.blacksmith",
                WorldMapNodeType.Merchant => "worldmap.node.merchant",
                WorldMapNodeType.Event => "worldmap.node.event",
                WorldMapNodeType.Boss => IsEra2 ? "worldmap.node.boss.era2" : "worldmap.node.boss",
                _ => "worldmap.node.start"
            };
            string roleStr = LocalizationService.Get(roleKey);
            locationBannerLabel.text = $"{locName} · {region}   [{roleStr}]";
            GameTypography.StyleEpicTitle(locationBannerLabel, 24, CreamText, bold: true);
        }

        private void SetRestingDieFace(int face)
        {
            if (!dieImage || boneDieFrames == null || boneDieFrames.Length == 0)
                return;
            int idx = Mathf.Clamp(face - 1, 0, Math.Min(5, boneDieFrames.Length - 1));
            dieImage.sprite = boneDieFrames[idx];
        }

        private void ShowToast(string msg, float duration = 2.2f)
        {
            if (!toastPanel || !toastLabel)
                return;
            toastLabel.text = msg;
            toastPanel.SetActive(true);
            toastUntil = Time.unscaledTime + duration;
        }

        private void OnLanguageChanged(GameLanguage _)
        {
            RefreshAllVisuals();
            // Re-render open modal cleanly in the new language
            switch (activeModal)
            {
                case WorldMapModalKind.Preference: OpenPreferenceModal(); break;
                case WorldMapModalKind.Blacksmith: OpenBlacksmithModal(postBossShopActive); break;
                case WorldMapModalKind.Merchant: OpenMerchantModal(postBossShopActive); break;
                case WorldMapModalKind.Event: OpenEventModal(activeEventId); break;
                case WorldMapModalKind.Loadout: OpenLoadoutModal(); break;
                case WorldMapModalKind.PostBossChoice: OpenPostBossChoiceModal(); break;
                case WorldMapModalKind.EraComplete: OpenEraCompleteModal(); break;
                case WorldMapModalKind.StagePreview: OpenEra2StagePreviewModal(previewStageId, previewStageIsBoss, previewStageBonusGold); break;
            }
        }

        // ---------------- UI HELPERS ----------------
        private RectTransform CreateModalFrame(string name, Vector2 size)
        {
            RectTransform scrim = CreateStretchRect(modalLayer, name + "_Scrim");
            Image dim = AddGraphic(scrim, ObsidianDim);
            dim.raycastTarget = true;
            activeModalObject = scrim.gameObject;
            return CreateBronzeSurface(scrim, name, Vector2.one * 0.5f, Vector2.zero, size);
        }

        private void AddHeaderRibbon(RectTransform parent, string title, float y, int sizePx, float width = 680f)
        {
            RectTransform ribbon = CreateRect(parent, "HeaderRibbon", Vector2.one * 0.5f, new Vector2(0f, y), new Vector2(width, 54f));
            AddGraphic(ribbon, BronzeBorder);
            RectTransform inner = CreateRect(ribbon, "HeaderInner", Vector2.one * 0.5f, Vector2.zero, new Vector2(width - 6f, 48f));
            AddGraphic(inner, PanelSlate);
            Text lbl = CreateLabel(ribbon, "HeaderText", title, Vector2.zero, new Vector2(width - 36f, 42f), sizePx, GoldText);
            lbl.resizeTextForBestFit = true; lbl.resizeTextMinSize = 19; lbl.resizeTextMaxSize = sizePx;
            GameTypography.StyleEpicTitle(lbl, sizePx, GoldText, bold: true);
        }

        private void CreateGoldPill(RectTransform parent, Vector2 pos)
        {
            RectTransform pill = CreateRect(parent, "GoldPill", Vector2.one * 0.5f, pos, new Vector2(144f, 42f));
            AddGraphic(pill, Obsidian);
            Image ico = AddGraphic(CreateRect(pill, "Coin", new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(28f, 28f)), Color.white);
            ico.sprite = iconGoldCoin;
            ico.preserveAspect = true;
            Text lbl = CreateLabel(pill, "GoldVal", runService.State.gold.ToString(), new Vector2(18f, 0f), new Vector2(88f, 34f), 23, GoldText);
            lbl.alignment = TextAnchor.MiddleLeft;
            GameTypography.StyleHudPixel(lbl, 23, GoldText);
        }

        private RectTransform CreateBronzeSurface(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            RectTransform rect = CreateRect(parent, name, anchor, pos, size);
            Image img = AddGraphic(rect, bronzePanelSprite ? Color.white : PanelSlate);
            img.sprite = bronzePanelSprite;
            img.type = bronzePanelSprite && bronzePanelSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = true;
            return rect;
        }

        private RectTransform CreateParchmentSurface(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            RectTransform rect = CreateRect(parent, name, Vector2.one * 0.5f, pos, size);
            Image img = AddGraphic(rect, parchmentCardSprite ? Color.white : ParchmentBg);
            img.sprite = parchmentCardSprite;
            img.type = parchmentCardSprite && parchmentCardSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = true;
            return rect;
        }

        private RectTransform CreateDarkSubRow(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            RectTransform rect = CreateRect(parent, name, Vector2.one * 0.5f, pos, size);
            AddGraphic(rect, BronzeBorder);
            RectTransform inner = CreateRect(rect, "Inner", Vector2.one * 0.5f, Vector2.zero, size - new Vector2(4f, 4f));
            AddGraphic(inner, PanelSlate);
            return rect;
        }

        private RectTransform CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color tint, Action onClick)
        {
            RectTransform rect = CreateRect(parent, name, Vector2.one * 0.5f, pos, size);
            AddGraphic(rect, BronzeBorder);
            RectTransform fill = CreateRect(rect, "Fill", Vector2.one * 0.5f, Vector2.zero, size - new Vector2(4f, 4f));
            Image bg = AddGraphic(fill, tint);
            bg.raycastTarget = true;

            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null)
                btn.onClick.AddListener(() => onClick());

            Text txt = CreateLabel(rect, "Label", label, Vector2.zero, size - new Vector2(18f, 6f), 21, CreamText);
            GameTypography.StyleEpicTitle(txt, 21, CreamText, bold: true);
            return rect;
        }

        private static RectTransform CreateRect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        private static RectTransform CreateStretchRect(Transform parent, string name)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            return r;
        }

        private static Image AddGraphic(RectTransform rect, Color tint)
        {
            Image img = rect.gameObject.AddComponent<Image>();
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        private static Text CreateLabel(Transform parent, string name, string value, Vector2 pos, Vector2 size, int fontSize, Color color)
        {
            RectTransform r = CreateRect(parent, name, Vector2.one * 0.5f, pos, size);
            Text txt = r.gameObject.AddComponent<Text>();
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            txt.text = value;
            GameTypography.StyleHudPixel(txt, fontSize, color);
            return txt;
        }

        private List<WeaponData> GetEraWeapons(int eraOrder)
        {
            var list = new List<WeaponData>();
            if (runService?.Data?.Weapons?.weapons == null)
                return list;
            foreach (WeaponData w in runService.Data.Weapons.weapons)
            {
                if (w != null && w.eraOrder == eraOrder)
                    list.Add(w);
            }
            return list;
        }

        private Sprite ResolveWeaponSprite(string weaponId)
        {
            return weaponId switch
            {
                "wep_e1_gladius" => iconGladius,
                "wep_e1_bronze_axe" => iconLabrys,
                "wep_e1_recurve_bow" => iconBow,
                "wep_e2_longsword" => iconLongsword ? iconLongsword : iconGladius,
                "wep_e2_halberd" => iconHalberd ? iconHalberd : iconPilum,
                "wep_e2_warhammer" => iconWarhammer ? iconWarhammer : iconLabrys,
                "wep_e2_arbalest" => iconArbalest ? iconArbalest : iconBow,
                _ => iconPilum
            };
        }

        public static int ResolveActiveItemIconIndex(string itemId) => itemId switch
        {
            "item_war_salve" => 0,
            "item_greek_fire_flask" => 1,
            "item_ares_draught" => 2,
            "item_iron_smoke_pot" => 3,
            _ => 0
        };

        public static int ResolveRelicIconIndex(string relicId) => relicId switch
        {
            "relic_wolf_brooch" => 4,
            "relic_iron_laurel" => 5,
            "relic_ash_medallion" => 6,
            "relic_blood_whetstone" => 7,
            "relic_powder_horn" => 8,
            "relic_phoenix_vow" => 9,
            _ => 4
        };

        private static Sprite GetIndexedSprite(Sprite[] sprites, int index)
        {
            return sprites != null && index >= 0 && index < sprites.Length ? sprites[index] : null;
        }

        private void EnsureEventSystem()
        {
            EventSystem events = EventSystem.current ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (!events)
            {
                var go = new GameObject("WorldMap_EventSystem", typeof(EventSystem));
                if (go.scene != gameObject.scene)
                    SceneManager.MoveGameObjectToScene(go, gameObject.scene);
                events = go.GetComponent<EventSystem>();
            }
            if (!events.TryGetComponent(out InputSystemUIInputModule module))
                module = events.gameObject.AddComponent<InputSystemUIInputModule>();
            if (events.TryGetComponent(out StandaloneInputModule legacy))
                legacy.enabled = false;
            if (!module.actionsAsset)
                module.AssignDefaultActions();
            module.enabled = true;
        }

        // ---------------- PROCEDURAL TABLETOP SFX ----------------
        private void BuildAudioClips()
        {
            if (!Application.isPlaying)
                return;
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            diceClackClip = CreateToneBurst("DiceClack", 0.08f, 640f, 220f, noiseMix: 0.55f);
            pawnHopClip = CreateToneBurst("PawnHop", 0.07f, 210f, 120f, noiseMix: 0.25f);
            forgeClangClip = CreateToneBurst("ForgeClang", 0.24f, 1180f, 820f, noiseMix: 0.15f);
            coinChimeClip = CreateToneBurst("CoinChime", 0.16f, 1620f, 2140f, noiseMix: 0.05f);
        }

        private void PlayClip(AudioClip clip, float volume)
        {
            if (Application.isPlaying && sfxSource && clip)
                sfxSource.PlayOneShot(clip, volume);
        }

        private static AudioClip CreateToneBurst(string name, float duration, float fStart, float fEnd, float noiseMix)
        {
            const int sr = 22050;
            int samples = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            var data = new float[samples];
            uint rng = (uint)(name.GetHashCode() ^ 0x51A7);
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Pow(1f - t, 2.2f);
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += 2f * Mathf.PI * freq / sr;
                rng = rng * 1664525u + 1013904223u;
                float noise = ((rng & 0xFFFF) / 32768f) - 1f;
                data[i] = (Mathf.Sin(phase) * (1f - noiseMix) + noise * noiseMix) * env * 0.45f;
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
