using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Core;
using EpochOfWar.Player;
using EpochOfWar.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EpochOfWar.Editor
{
    public static class CannaeStageBuilderUtility
    {
        private const string StageId = "Era1_Boss_Cannae";
        private const string Source = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
        private const string Destination = "Assets/Scenes/Era1_Boss_Cannae.unity";
        private const string StageArt = "Assets/Art/Era1/StageCannae/";
        private const string AlesiaArt = "Assets/Art/Era1/StageAlesia/";
        private const string CannaeArt = "Assets/Art/Era1/Cannae/";
        private const string EnemyArt = CannaeArt + "Enemies/";
        private const string PropsAnim = "Assets/Art/Era1/PropsAnim/";
        private const string PixelArt = "Assets/Art/Era1/StageGate2/FX_Pixel_Particle.png";
        private const string SolidSprite = "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Square.png";
        private const string BossRoot = "E1_Boss_Cannae_HannibalElephant";
        private const string IntroRoot = "Cannae Boss Intro";
        private const string GeneratedRoot = "Cannae Siege";
        private const float BackdropLeft = -40f;
        private const float BackdropRight = 380f;
        private const float Tier1 = 3.25f;
        private const float Tier2 = 6.50f;
        private const int GroundLayer = 10;
        private const int DeckLayer = 11;
        private static readonly Vector2 CameraMin = new Vector2(20f, 3.35f);
        private static readonly Vector2 CameraMax = new Vector2(298f, 9.5f);

        [MenuItem("EpochOfWar/Build & Wire Era 1 Boss Cannae Scene")]
        public static void BuildAndWireCannaeStage()
        {
            if (!CanOpenScene())
                return;

            Material lit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_QuantizedLitSprite.mat");
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_PixelUnlit.mat");
            if (!lit || !unlit)
                throw new InvalidOperationException("[Cannae] Missing the Gate 2 sprite materials.");
            var layout = new StageLayout(lit, unlit);
            layout.LoadArt();

            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Destination) && !AssetDatabase.CopyAsset(Source, Destination))
                throw new InvalidOperationException($"Could not copy {Source} to {Destination}.");

            Scene scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            GameObject hero = FindRoot(scene, "Hero_RomanSpear");
            Camera camera = FindRoot(scene, "Main Camera").GetComponent<Camera>();
            GameObject environment = FindRoot(scene, "Environment_Thermopylae", "Environment_Cannae");
            GameObject killZone = FindRoot(scene, "KillZone_AegeanAbyss", "KillZone_Cannae");
            GameObject directorRoot = FindRoot(scene, "BattlefieldStageDirector");
            GameObject canvas = FindRoot(scene, "UI_HD_OverlayCanvas");
            if (!camera || !hero.TryGetComponent(out CombatHudController hud) ||
                !hero.TryGetComponent<HeroWeaponMovesetLibrary>(out _) || !hero.TryGetComponent<FervorSkillVfxBridge>(out _))
                throw new InvalidOperationException("[Cannae] Missing the Gate 2 hero combat setup or camera.");

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name is "Play_LevelGrid" or "ArrowQuivers" or "Enemies_Era1_Thermopylae" or "Alesia Siege" or
                    GeneratedRoot or BossRoot or IntroRoot)
                    Object.DestroyImmediate(root);
            }
            for (int i = environment.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(environment.transform.GetChild(i).gameObject);
            environment.name = "Environment_Cannae";

            layout.BuildRoutes();
            layout.BuildEnemies(hero.transform);
            layout.BuildBoss(hero.transform, camera);
            EpochStageWireUtility.WireBowWalkAim(hero);
            if (!hero.TryGetComponent(out CombatFeedbackDirector feedback))
                feedback = hero.AddComponent<CombatFeedbackDirector>();
            feedback.warCryAuraFrames = layout.Frames("Assets/Art/Era1/Enemies/Alesia/VFX_GaulWarCryAura_12f_Sheet.png");
            EditorUtility.SetDirty(feedback);
            hero.transform.position = new Vector3(6f, 0.04f, hero.transform.position.z);
            ConfigureCamera(camera, hero.transform);
            ConfigureTelemetry(canvas, hud);
            layout.ConfigureDirector(directorRoot, environment.transform, camera);
            killZone.name = "KillZone_Cannae";
            killZone.transform.position = new Vector3(160f, layout.Stage.killZoneWorldY);
            killZone.transform.localScale = Vector3.one;
            BoxCollider2D killTrigger = killZone.GetComponent<BoxCollider2D>();
            killTrigger.offset = Vector2.zero;
            killTrigger.size = new Vector2(420f, 2f);
            killTrigger.isTrigger = true;
            if (!killZone.TryGetComponent<KillZoneRespawnHandler>(out _))
                killZone.AddComponent<KillZoneRespawnHandler>();

            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {Destination}.");
            var scenes = EditorBuildSettings.scenes.ToList();
            int existing = scenes.FindIndex(entry => entry.path == Destination);
            var buildEntry = new EditorBuildSettingsScene(Destination, true);
            if (existing < 0)
                scenes.Add(buildEntry);
            else
                scenes[existing] = buildEntry;
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"[Cannae] Built {Destination} with {layout.Stage.lengthScreens:0} screens and {layout.EnemyCount} enemy spawns.");
        }

        [MenuItem("EpochOfWar/Capture Era 1 Cannae 8-Screen GPU Audit")]
        public static void CaptureCannaeAudit()
        {
            if (!CanOpenScene())
                return;
            string outDir = Environment.GetEnvironmentVariable("CANNAE_AUDIT_OUT_DIR");
            if (string.IsNullOrWhiteSpace(outDir))
                outDir = Path.GetFullPath("Docs/Gate4_Cannae_Previews");

            Scene scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            Camera camera = FindRoot(scene, "Main Camera").GetComponent<Camera>();
            Transform hero = FindRoot(scene, "Hero_RomanSpear").transform;
            var director = FindRoot(scene, "BattlefieldStageDirector").GetComponent<BattlefieldStageDirector>();
            var backdrop = FindRoot(scene, "Environment_Cannae").GetComponentInChildren<CannaeLivingBackdrop>();
            if (!camera || !director || !backdrop)
                throw new InvalidOperationException("[Cannae] Build the Cannae scene before capturing the audit.");

            Directory.CreateDirectory(outDir);
            const int width = 1920;
            const int height = 1080;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture previousTarget = camera.targetTexture;
            RenderTexture previousActive = RenderTexture.active;
            Vector3 cameraStart = camera.transform.position;
            Vector3 heroStart = hero.position;
            var layers = director.parallaxLayers;
            Vector3[] layerStarts = layers.Select(layer => layer.layerRoot.position).ToArray();
            var loops = FindRoot(scene, GeneratedRoot).GetComponentsInChildren<AnimatedSpriteLoop2D>();
            Sprite[] loopStarts = loops.Select(loop => loop.targetRenderer.sprite).ToArray();

            (string file, float heroX, float heroY, float cameraX, float cameraY)[] shots =
            {
                ("live_cannae_s1_beachhead.png", 15f, 0.04f, 20f, 4.35f),
                ("live_cannae_s2_punic_aqueduct.png", 49f, 6.54f, 58f, 5.45f),
                ("live_cannae_s3_dry_aufidus.png", 93.8f, -1.41f, 100f, 4.35f),
                ("live_cannae_s4_punic_war_camp.png", 132f, 6.54f, 140f, 4.85f),
                ("live_cannae_s5_scorched_siegeworks.png", 174f, 3.29f, 180f, 4.85f),
                ("live_cannae_s6_punic_encirclement.png", 218f, 0.04f, 221f, 4.35f),
                ("live_cannae_s7_boss_arena_approach.png", 246f, 6.54f, 255f, 5.45f),
                ("live_cannae_s8_boss_arena_elephant.png", 285f, 3.29f, 280.2f, 5.45f)
            };

            try
            {
                camera.rect = new Rect(0f, 0f, 1f, 1f);
                camera.targetTexture = rt;
                WaterShockwaveBus.PushToShaders(director.waterLineWorldY, false);
                camera.transform.position = new Vector3(shots[0].cameraX, shots[0].cameraY, cameraStart.z);
                camera.Render();
                for (int shotIndex = 0; shotIndex < shots.Length; shotIndex++)
                {
                    var shot = shots[shotIndex];
                    hero.position = new Vector3(shot.heroX, shot.heroY, heroStart.z);
                    camera.transform.position = new Vector3(shot.cameraX, shot.cameraY, cameraStart.z);
                    Vector2 delta = (Vector2)camera.transform.position - CameraMin;
                    for (int i = 0; i < layers.Length; i++)
                    {
                        var layer = layers[i];
                        float x = layer.initialPos.x + delta.x * (1f - layer.parallaxFactorX);
                        float y = layer.initialPos.y + delta.y * (1f - layer.parallaxFactorY);
                        layer.layerRoot.position = new Vector3(Mathf.Round(x * 16f) / 16f, Mathf.Round(y * 16f) / 16f, layer.initialPos.z);
                    }
                    foreach (AnimatedSpriteLoop2D loop in loops)
                    {
                        int frame = (Mathf.FloorToInt(loop.initialPhaseOffset) + shotIndex * 2) % loop.frames.Length;
                        loop.targetRenderer.sprite = loop.frames[frame];
                    }
                    backdrop.Advance(shotIndex == 0 ? 0.36f : 0.58f);
                    camera.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    string path = Path.Combine(outDir, shot.file);
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Debug.Log($"[CannaeAudit] Saved {shot.file} ({new FileInfo(path).Length} bytes)");
                }
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                camera.transform.position = cameraStart;
                hero.position = heroStart;
                for (int i = 0; i < layers.Length; i++)
                    layers[i].layerRoot.position = layerStarts[i];
                for (int i = 0; i < loops.Length; i++)
                    loops[i].targetRenderer.sprite = loopStarts[i];
                backdrop.enabled = false;
                backdrop.enabled = true;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static bool CanOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Cannae] Exit Play Mode before running this menu command.");
                return false;
            }
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (!SceneManager.GetSceneAt(i).isDirty)
                    continue;
                Debug.LogWarning("[Cannae] Save open scene changes before running this menu command.");
                return false;
            }
            return true;
        }

        private static GameObject FindRoot(Scene scene, params string[] names)
        {
            GameObject root = scene.GetRootGameObjects().FirstOrDefault(go => names.Contains(go.name));
            if (!root)
                throw new InvalidOperationException($"[Cannae] Missing {names[0]} in {scene.path}.");
            return root;
        }

        private static void ConfigureCamera(Camera camera, Transform hero)
        {
            var rig = camera.GetComponent<PixelSafeCameraRig>();
            rig.followTarget = hero;
            rig.minCameraPos = CameraMin;
            rig.maxCameraPos = CameraMax;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            camera.transform.position = new Vector3(CameraMin.x, CameraMin.y, camera.transform.position.z);
            EditorUtility.SetDirty(camera);
            EditorUtility.SetDirty(rig);
        }

        private static void ConfigureTelemetry(GameObject canvas, CombatHudController hud)
        {
            Transform strip = canvas.transform.Find("Gate2Badge");
            Text copy = strip.GetComponentsInChildren<Text>(true).First(text => text.name == "TelemetryText");
            copy.text = "ERA 1 CANNAE  |  A/D Move  Space Jump  J/LMB Combo  Shift Dash  Tab Weapon\n" +
                "RMB/U Bow  |  E Siege Volley (3-Wave)  |  Q Heal  R Enchant  C Linebreaker  V Edict  |  F Shrine  |  H Hide";
            var settings = new SerializedObject(hud);
            settings.FindProperty("keybindStrip").objectReferenceValue = strip.gameObject;
            settings.ApplyModifiedPropertiesWithoutUndo();
            strip.gameObject.SetActive(false);
        }

        private static void AssignArray<T>(SerializedObject settings, string field, IReadOnlyList<T> items) where T : Object
        {
            SerializedProperty property = settings.FindProperty(field);
            property.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static Transform Place(Transform parent, string name, float x, float y)
        {
            Transform item = new GameObject(name).transform;
            item.SetParent(parent, false);
            item.position = new Vector3(x, y, 0f);
            return item;
        }

        private static BoxCollider2D Box(Transform location, int layer, Vector2 size, Vector2 offset)
        {
            location.gameObject.layer = layer;
            var box = location.gameObject.AddComponent<BoxCollider2D>();
            box.size = size;
            box.offset = offset;
            return box;
        }

        private static BoxCollider2D OneWayDeck(Transform location, float width, float offsetX)
        {
            BoxCollider2D box = Box(location, DeckLayer, new Vector2(width, 0.16f), new Vector2(offsetX, -0.08f));
            box.usedByEffector = true;
            var effector = location.gameObject.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.useOneWayGrouping = true;
            effector.surfaceArc = 120f;
            effector.useSideFriction = false;
            effector.useSideBounce = false;
            return box;
        }

        private static void Platform(Transform parent, string name, float left, float right, float y) =>
            OneWayDeck(Place(parent, name, (left + right) * 0.5f, y), right - left, 0f);

        private static SpriteRenderer Render(Transform location, Sprite sprite, Material material, string layer, int order)
        {
            var renderer = location.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingLayerName = layer;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void Tile(SpriteRenderer renderer, float width)
        {
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.size = new Vector2(width, renderer.sprite.bounds.size.y);
        }

        private sealed class StageLayout
        {
            private const string Road = StageArt + "TILE_Cannae_ScorchedEarth.png";
            private const string AqueductStone = StageArt + "TILE_Cannae_AqueductStone.png";
            private const string SkyArt = StageArt + "BG_Sky_CannaeBloodDusk.png";
            private const string SunArt = StageArt + "BG_Cannae_SingleSun.png";
            private const string CloudArt = StageArt + "BG_Cannae_HighClouds.png";
            private const string HillsArt = StageArt + "BG3_Cannae_EncirclementHills.png";
            private const string CavalryArt = StageArt + "BG2_Cannae_CavalryDustEncirclement.png";
            private const string PunicTowerArt = StageArt + "PROP_Cannae_PunicArcherTower_Fire_8f_Sheet.png";
            private const string Clash = StageArt + "VFX_Cannae_LowerBattleClash_12f_Sheet.png";
            private const string Dust = StageArt + "VFX_Cannae_VolturnusDust_12f_Sheet.png";
            private const string Archers = AlesiaArt + "VFX_Alesia_TrenchArchers_12f_Sheet.png";
            private const string Smoke = AlesiaArt + "VFX_BG_OppidumSmoke_12f_Sheet.png";
            private const string Rope = AlesiaArt + "PROP_Alesia_Drawbridge_Rope.png";
            private const string SlingStone = EnemyArt + "VFX_Cannae_SlingStone_8f_Sheet.png";
            private const string Javelin = EnemyArt + "VFX_Cannae_PunicJavelin_8f_Sheet.png";
            private const string TowerArrow = "Assets/Art/Era1/Hero/Native16/VFX_HeroWarArrow_8f_Sheet.png";
            private const string QuiverFull = "Assets/Art/Era1/VFX/PROP_ArrowQuiver_Full.png";
            private const string QuiverEmpty = "Assets/Art/Era1/VFX/PROP_ArrowQuiver_Empty.png";

            private static readonly string[] EnemyClips = { "Idle", "Walk", "Attack", "Hurt", "Death" };
            private static readonly string[] ElephantClips = { "Idle", "Walk", "Roar", "TrunkSlam", "TuskCharge", "Stomp", "Hurt", "Death" };
            private static readonly string[] HannibalClips = { "Idle", "Attack", "Command" };
            private static readonly (string field, string sheet)[] BossEffects =
            {
                ("numidianCavalryFrames", "VFX_Cannae_NumidianCavalry_12f_Sheet.png"),
                ("groundShockwaveFrames", "VFX_Cannae_GroundShockwave_12f_Sheet.png"),
                ("warBannerDropFrames", "VFX_Cannae_WarBannerDrop_8f_Sheet.png")
            };

            private readonly Material lit;
            private readonly Material unlit;
            private readonly GameDataLoader data = GameDataLoader.LoadAll();
            private readonly Dictionary<string, Sprite[]> art = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
            private readonly List<Light2D> fires = new List<Light2D>();
            private readonly Transform[] screens = new Transform[8];
            private Transform root;

            public StageData Stage { get; }
            public int EnemyCount { get; private set; }

            public StageLayout(Material lit, Material unlit)
            {
                this.lit = lit;
                this.unlit = unlit;
                Stage = data.GetStage(StageId);
                if (Stage == null || Stage.lengthScreens != screens.Length)
                    throw new InvalidOperationException("[Cannae] The eight-screen stage definition is missing.");
            }

            public void LoadArt()
            {
                foreach (string path in new[]
                {
                    Road, AqueductStone, Clash, Dust, Archers, Smoke, PixelArt, SolidSprite,
                    Rope, SlingStone, Javelin, TowerArrow, QuiverFull, QuiverEmpty,
                    AlesiaArt + "PROP_Alesia_AresShrine.png", AlesiaArt + "PROP_Alesia_IronBrazier.png",
                    AlesiaArt + "PROP_Alesia_Drawbridge_Leaf.png", AlesiaArt + "PROP_Alesia_Drawbridge_Pulley.png",
                    PropsAnim + "VFX_BrazierFire_16f_Sheet.png", PropsAnim + "VFX_FireArrow_16f_Sheet.png",
                    "Assets/Art/Era1/Enemies/Alesia/VFX_GaulWarCryAura_12f_Sheet.png"
                })
                    Frames(path);

                foreach (string prop in new[]
                {
                    "AqueductArch", "TimberCatwalk", "RomanSiegeTower_2Tier", "RomanSiegeTower_FrontRail",
                    "PunicBanner", "PunicWarTent", "ChariotWreck", "FallenAquila",
                    "CauldronGantry", "HangingCauldron"
                })
                    Frames(PropPath(prop));

                foreach (string id in Stage.enemyPool)
                {
                    EnemyData enemy = data.GetEnemy(id);
                    if (enemy == null)
                        throw new InvalidOperationException($"[Cannae] Missing enemy data for {id}.");
                    foreach (string clip in EnemyClips)
                        Frames(EnemyPath(enemy, clip));
                }
                foreach (string clip in ElephantClips)
                    Frames(BossPath("WarElephant", clip));
                foreach (string clip in HannibalClips)
                    Frames(BossPath("Hannibal", clip));
                foreach (var effect in BossEffects)
                    Frames(CannaeArt + "VFX/" + effect.sheet);
            }

            public Sprite[] Frames(string path, bool required = true)
            {
                if (art.TryGetValue(path, out Sprite[] cached))
                    return cached;

                Sprite[] sprites = ReadSprites(path);
                if (!ArtMatches(path, sprites) && File.Exists(path))
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    sprites = ReadSprites(path);
                }
                if (!ArtMatches(path, sprites))
                {
                    if (required)
                        throw new InvalidOperationException($"[Cannae] Missing or incorrectly imported sprite art: {path}.");
                    return Array.Empty<Sprite>();
                }

                art.Add(path, sprites);
                return sprites;
            }

            private static Sprite[] ReadSprites(string path) => AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>().OrderBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();

            private static bool ArtMatches(string path, Sprite[] sprites)
            {
                if (PixelArtAssetPostprocessor.TryGetSheetSpec(path, out int columns, out int rows,
                    out int width, out int height, out Vector2 pivot, out float ppu))
                    return sprites.Length == columns * rows &&
                        sprites.All(sprite => sprite.rect.size == new Vector2(width, height) &&
                            Vector2.Distance(sprite.pivot, new Vector2(width * pivot.x, height * pivot.y)) < 0.01f &&
                            Mathf.Approximately(sprite.pixelsPerUnit, ppu));

                if (sprites.Length != 1)
                    return false;
                return !PixelArtAssetPostprocessor.TryGetCannaeStagePivot(path, out pivot) ||
                    (Mathf.Approximately(sprites[0].pixelsPerUnit, 16f) &&
                    Vector2.Distance(sprites[0].pivot, Vector2.Scale(sprites[0].rect.size, pivot)) < 0.01f);
            }

            private static string PropPath(string prop) => StageArt + $"PROP_Cannae_{prop}.png";

            private static string EnemyPath(EnemyData enemy, string clip) => EnemyArt + $"{enemy.spriteId}_{clip}_12f_Sheet.png";

            private static string BossPath(string figure, string clip) => CannaeArt + $"Boss/BOSS_E1_{figure}_{clip}_12f_Sheet.png";

            public void BuildRoutes()
            {
                root = Place(null, GeneratedRoot, 0f, 0f);
                for (int i = 0; i < screens.Length; i++)
                    screens[i] = Place(root, "Screen " + (i + 1), 0f, 0f);

                Transform terrain = Place(root, "Terrain", 0f, 0f);
                Ground(terrain, "Western Scorched Road", -20f, 90f, 0f);
                Ground(terrain, "Eastern Scorched Road", 97.5f, 320f, 0f);
                // Keep Dry Aufidus Bed visual cleanly clipped flush to road bottom (-3.45f) so no dark rectangle pokes into lower strata.
                {
                    float bedLeft = 87.5f, bedRight = 100f, bedY = -1.45f;
                    float bedW = bedRight - bedLeft;
                    Transform bed = Place(terrain, "Dry Aufidus Bed", (bedLeft + bedRight) * 0.5f, bedY);
                    Box(bed, GroundLayer, new Vector2(bedW, 2f), Vector2.down);
                    Transform bedArt = Place(bed, "Dry Aufidus Bed Visual", (bedLeft + bedRight) * 0.5f, bedY);
                    Sprite roadSprite = Frames(Road)[0];
                    SpriteRenderer bedSr = Render(bedArt, roadSprite, lit, "Play", 0);
                    Tile(bedSr, bedW);
                    bedArt.localScale = new Vector3(1f, 2.0f / roadSprite.bounds.size.y, 1f);
                }
                // Continuous dark Apulian earth cliff sub-strata seamlessly matching the shadowed base of TILE_Cannae_ScorchedEarth.
                (float y, Color tint)[] subStrata =
                {
                    (-3.30f, new Color(0.28f, 0.17f, 0.16f, 1f)),
                    (-6.70f, new Color(0.20f, 0.12f, 0.12f, 1f)),
                    (-10.10f, new Color(0.14f, 0.08f, 0.08f, 1f))
                };
                for (int i = 0; i < subStrata.Length; i++)
                {
                    Transform skirt = Place(terrain, "Scorched Earth SubStrata " + (i + 1), (BackdropLeft + BackdropRight) * 0.5f, subStrata[i].y);
                    SpriteRenderer sr = Render(skirt, Frames(Road)[0], unlit, "Play", -1);
                    sr.color = subStrata[i].tint;
                    Tile(sr, BackdropRight - BackdropLeft);
                }

                Transform s1 = screens[0];
                Prop(s1, "FallenAquila", 7.5f);
                Campfire(s1, 20f);
                Prop(s1, "ChariotWreck", 22.8f);
                Prop(s1, "PunicBanner", 37.5f);
                Catwalk(s1, "Beachhead Timber Deck", 25.5f, 35.5f, Tier1);

                Transform s2 = screens[1];
                Catwalk(s2, "Aqueduct West Step", 39.5f, 44.0f, Tier1);
                Aqueduct(s2, "West Aqueduct Deck", 44.0f, 51.5f);
                Drawbridge(s2, "Upper Aqueduct Drawbridge", 51.5f, 59.0f, Tier2);
                Aqueduct(s2, "East Aqueduct Deck", 59.0f, 67.0f);
                Tower(s2, 71.0f);

                Transform s3 = screens[2];
                Prop(s3, "ChariotWreck", 101.8f);
                Prop(s3, "FallenAquila", 105.5f);
                Drawbridge(s3, "Dry Gorge Drawbridge", 90.0f, 97.5f, 0f);
                Catwalk(s3, "West Gorge Lookout", 80.5f, 87.8f, Tier1);
                Catwalk(s3, "East Gorge Lookout", 111.5f, 119.0f, Tier1);
                HangingTrap(s3, 108.0f, 6.4f);

                Transform s4 = screens[3];
                Prop(s4, "PunicWarTent", 122.0f);
                Aqueduct(s4, "Camp Upper Aqueduct", 128.0f, 137.0f);
                HangingTrap(s4, 141.5f, 6.4f);
                Campfire(s4, 144.5f);
                Prop(s4, "PunicBanner", 146.5f);
                Catwalk(s4, "Ares Shrine Elevated Deck", 149f, 159.5f, Tier1);
                Shrine(s4, 154.8f, Tier1, "ShrineAres_Cannae_Mid", "ShrineAres_Cannae_156");

                Transform s5 = screens[4];
                Campfire(s5, 161.2f);
                Prop(s5, "ChariotWreck", 163.8f);
                Catwalk(s5, "Scorched Patrol Deck", 166.5f, 178.0f, Tier1);
                HangingTrap(s5, 181.5f, 6.4f);
                Tower(s5, 190.0f);

                Transform s6 = screens[5];
                Prop(s6, "PunicWarTent", 200.5f);
                Aqueduct(s6, "Encirclement Upper Deck", 205.5f, 213.5f);
                Campfire(s6, 211.5f);
                Prop(s6, "PunicBanner", 220.4f);
                Prop(s6, "FallenAquila", 229.0f);

                // S7-S8 Boss Arena: 100% grounded 2-tier escape wings + dedicated clean bays for flanking Punic Archer Watchtowers (250.8 & 291.2) leaving pure sky behind Hannibal & Surus!
                Transform s7 = screens[6];
                Prop(s7, "PunicBanner", 229.0f);
                Catwalk(s7, "West Arena Escape Deck", 230.0f, 239.0f, Tier1);
                Aqueduct(s7, "Arena Aqueduct Escape Deck", 239.0f, 247.5f);
                HangingTrap(s7, 256.0f, 6.4f);
                Prop(s7, "FallenAquila", 258.8f);

                Transform s8 = screens[7];
                HangingTrap(s8, 277.5f, 6.4f);
                Catwalk(s8, "East Arena Inner Escape Deck", 280.5f, 288.0f, Tier1);
                Tower(s8, 297.5f);
                Campfire(s8, 304.5f);
                Prop(s8, "PunicBanner", 308.0f);
                Prop(s8, "ChariotWreck", 312.5f);

                foreach (float x in new[] { 10f, 76f, 216f })
                    Shrine(ScreenAt(x), x);

                (float x, float y)[] quivers =
                {
                    (16f, 0f), (48f, Tier2), (85.5f, 0f), (130f, Tier2),
                    (174f, Tier1), (219.5f, 0f), (236f, Tier1), (296.0f, Tier2)
                };
                for (int i = 0; i < quivers.Length; i++)
                    Quiver(ScreenAt(quivers[i].x), i + 1, quivers[i].x, quivers[i].y);
            }

            private Transform ScreenAt(float x) => screens[Mathf.Clamp((int)(x / 40f), 0, screens.Length - 1)];

            private void Ground(Transform parent, string name, float left, float right, float y)
            {
                float width = right - left;
                Transform strip = Place(parent, name, (left + right) * 0.5f, y);
                Box(strip, GroundLayer, new Vector2(width, 2f), Vector2.down);
                Tile(Render(strip, Frames(Road)[0], lit, "Play", 0), width);
            }

            private Transform Prop(Transform parent, string propName, float x, float y = 0f,
                string layer = "PlayBack", int order = 0)
            {
                Transform prop = Place(parent, "PROP_Cannae_" + propName, x, y);
                Render(prop, Frames(PropPath(propName))[0], lit, layer, order);
                return prop;
            }

            private void Tower(Transform parent, float x)
            {
                Transform tower = Prop(parent, "RomanSiegeTower_2Tier", x);
                Prop(tower, "RomanSiegeTower_FrontRail", x, tower.position.y, "PlayFront", 1);
                Platform(tower, "Tower Lower Deck", x - 3.0f, x + 3.0f, Tier1);
                Platform(tower, "Tower Upper Deck", x - 3.0f, x + 3.0f, Tier2);
            }

            private void Catwalk(Transform parent, string name, float left, float right, float y)
            {
                Platform(parent, name, left, right, y);
                // Fit exact span without SpriteDrawMode.Tiled overspill into neighboring Siege Towers or Aqueducts.
                Sprite catwalkArt = Frames(PropPath("TimberCatwalk"))[0];
                float width = right - left;
                int count = Mathf.Max(1, Mathf.RoundToInt(width / catwalkArt.bounds.size.x));
                float span = width / count;
                for (int i = 0; i < count; i++)
                {
                    Transform timber = Prop(parent, "TimberCatwalk", left + (i + 0.5f) * span, y - Tier1);
                    timber.localScale = new Vector3(span / catwalkArt.bounds.size.x, 1f, 1f);
                }
            }

            private void Aqueduct(Transform parent, string name, float left, float right)
            {
                Platform(parent, name, left, right, Tier2);
                Sprite archArt = Frames(PropPath("AqueductArch"))[0];
                float width = right - left;
                int count = Mathf.CeilToInt(width / archArt.bounds.size.x);
                float span = width / count;
                for (int i = 0; i < count; i++)
                {
                    Transform arch = Prop(parent, "AqueductArch", left + (i + 0.5f) * span);
                    arch.localScale = new Vector3(span / archArt.bounds.size.x, 1f, 1f);
                }
                Transform deckTrim = Place(parent, "Aqueduct Stone Deck", (left + right) * 0.5f, Tier2);
                Tile(Render(deckTrim, Frames(AqueductStone)[0], lit, "PlayBack", 1), width);
                deckTrim.localScale = new Vector3(1f, 0.22f, 1f);
            }

            private void Drawbridge(Transform parent, string name, float left, float right, float y)
            {
                Transform bridge = Place(parent, name, left, y);
                Transform pulley = Place(bridge, "Drawbridge Pulley", left - 0.65f, y);
                Render(pulley, Frames(AlesiaArt + "PROP_Alesia_Drawbridge_Pulley.png")[0], lit, "PlayBack", 1);

                const float raisedAngle = 78f;
                float leafWidth = right - left + 0.2f;
                Transform pivot = Place(bridge, "BridgeLeafPivot", left - 0.1f, y + 0.04f);
                Sprite leafArt = Frames(AlesiaArt + "PROP_Alesia_Drawbridge_Leaf.png")[0];
                Transform leaf = Place(pivot, "Drawbridge Leaf", pivot.position.x, pivot.position.y);
                Render(leaf, leafArt, lit, "Play", 3);
                float scaleX = leafWidth / leafArt.bounds.size.x;
                leaf.localScale = new Vector3(scaleX, 1f, 1f);
                leaf.localPosition = new Vector3(-leafArt.bounds.min.x * scaleX, -0.22f, 0f);
                float halfWidth = leafWidth * 0.5f;
                BoxCollider2D deck = OneWayDeck(pivot, leafWidth, halfWidth);
                deck.offset = new Vector2(halfWidth, -0.12f);
                deck.enabled = false;
                Transform barrier = Place(pivot, "Raised Leaf Barrier", pivot.position.x, pivot.position.y);
                BoxCollider2D raisedLeaf = Box(barrier, GroundLayer, new Vector2(leafWidth, 0.35f),
                    new Vector2(halfWidth, -0.215f));
                pivot.localRotation = Quaternion.Euler(0f, 0f, raisedAngle);

                Sprite pulleySprite = Frames(AlesiaArt + "PROP_Alesia_Drawbridge_Pulley.png")[0];
                float pulleyTopY = y + pulleySprite.bounds.size.y - 0.35f;
                Vector3 ropeTop = new Vector3(pulley.position.x + 0.42f, pulleyTopY);
                Vector3 ropeBottom = pivot.TransformPoint(new Vector3(leafWidth * 0.55f, -0.22f));
                Vector3 ropeCenter = (ropeTop + ropeBottom) * 0.5f;
                Vector3 ropeSpan = ropeTop - ropeBottom;
                Transform rope = Place(bridge, "Drawbridge Rope", ropeCenter.x, ropeCenter.y);
                rope.rotation = Quaternion.FromToRotation(Vector3.up, ropeSpan);
                Sprite ropeSprite = Frames(Rope)[0];
                float ropeScaleY = ropeSpan.magnitude / ropeSprite.bounds.size.y;
                Transform ropeVisual = Place(rope, "Braided Rope", ropeCenter.x, ropeCenter.y);
                ropeVisual.localScale = new Vector3(1f, ropeScaleY, 1f);
                ropeVisual.localPosition = new Vector3(0f, -ropeSprite.bounds.center.y * ropeScaleY, 0f);
                Render(ropeVisual, ropeSprite, lit, "Play", 4);
                BoxCollider2D ropeHit = Box(rope, 0, new Vector2(1.25f, Mathf.Max(1.85f, ropeSpan.magnitude)), Vector2.zero);
                ropeHit.isTrigger = true;
                var settings = new SerializedObject(rope.gameObject.AddComponent<ShootableRopeDrawbridge>());
                settings.FindProperty("bridgeLeafPivot").objectReferenceValue = pivot;
                settings.FindProperty("ropeVisual").objectReferenceValue = ropeVisual.gameObject;
                settings.FindProperty("ropeHitCollider").objectReferenceValue = ropeHit;
                settings.FindProperty("walkableBridgeCollider").objectReferenceValue = deck;
                settings.FindProperty("raisedLeafCollider").objectReferenceValue = raisedLeaf;
                settings.FindProperty("raisedAngleDeg").floatValue = raisedAngle;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private void HangingTrap(Transform parent, float x, float y)
            {
                Transform trap = Place(parent, "Burning Pitch Cauldron", x, y);
                Transform gantry = Prop(trap, "CauldronGantry", x - 0.62f);
                Sprite gantryArt = gantry.GetComponent<SpriteRenderer>().sprite;
                gantry.localScale = new Vector3(1f, (y + 2.65f) / gantryArt.bounds.size.y, 1f);
                Transform cauldron = Prop(trap, "HangingCauldron", x, y, "Play", 5);
                float top = cauldron.GetComponent<SpriteRenderer>().sprite.bounds.max.y;
                // Keep braided rope cleanly underneath the gantry crossbeam (zero sky protrusion above beam).
                Transform rope = Place(trap, "Cauldron Rope", x, y + top + 0.30f);
                rope.localScale = new Vector3(1f, 0.24f, 1f);
                SpriteRenderer ropeArt = Render(rope, Frames(Rope)[0], lit, "Play", 4);
                BoxCollider2D ropeHit = Box(rope, 0, new Vector2(1.0f, 3.4f), Vector2.zero);
                ropeHit.isTrigger = true;

                var settings = new SerializedObject(rope.gameObject.AddComponent<ShootableHangingTrap>());
                settings.FindProperty("cauldron").objectReferenceValue = cauldron;
                settings.FindProperty("ropeVisual").objectReferenceValue = ropeArt;
                settings.FindProperty("ropeHitCollider").objectReferenceValue = ropeHit;
                settings.ApplyModifiedPropertiesWithoutUndo();
                WarmLight(cauldron, x, y + 0.25f, 1.55f);
            }

            private AnimatedSpriteLoop2D Loop(Transform parent, string name, Sprite[] frames,
                float x, float y, int order, int phase)
            {
                Transform location = Place(parent, name, x, y);
                var loop = location.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                loop.targetRenderer = Render(location, frames[phase % frames.Length], unlit, "PlayFront", order);
                loop.frames = frames;
                loop.framesPerSecond = 12f;
                loop.initialPhaseOffset = phase;
                return loop;
            }

            private Light2D WarmLight(Transform parent, float x, float y, float intensity)
            {
                var light = Place(parent, "Warm Fire Light", x, y).gameObject.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, 0.55f, 0.24f);
                light.intensity = intensity;
                light.pointLightInnerRadius = 0.5f;
                light.pointLightOuterRadius = 5.2f;
                var settings = new SerializedObject(light);
                SerializedProperty layers = settings.FindProperty("m_ApplyToSortingLayers");
                string[] names = { "PlayBack", "Play", "PlayFront" };
                layers.arraySize = names.Length;
                for (int i = 0; i < names.Length; i++)
                    layers.GetArrayElementAtIndex(i).intValue = SortingLayer.NameToID(names[i]);
                settings.ApplyModifiedPropertiesWithoutUndo();
                fires.Add(light);
                return light;
            }

            private (GameObject flame, Light2D light) Campfire(Transform parent, float x, float y = 0f)
            {
                Transform brazier = Place(parent, "Iron Brazier", x, y);
                Render(brazier, Frames(AlesiaArt + "PROP_Alesia_IronBrazier.png")[0], lit, "PlayBack", 0);
                var flame = Loop(brazier, "Brazier Fire", Frames(PropsAnim + "VFX_BrazierFire_16f_Sheet.png"), x, y + 0.85f, 1, 0);
                return (flame.gameObject, WarmLight(brazier, x, y + 0.85f, 2.2f));
            }

            private void Shrine(Transform parent, float x, float y = 0f, string name = null, string checkpointId = null)
            {
                checkpointId ??= $"ShrineAres_Cannae_{x:0}";
                Transform shrine = Place(parent, name ?? checkpointId, x, y);
                shrine.localScale = Vector3.one * 1.32f;
                Render(shrine, Frames(AlesiaArt + "PROP_Alesia_AresShrine.png")[0], lit, "PlayBack", 0);
                var (flame, light) = Campfire(parent, x + 2.55f, y);
                flame.SetActive(false);
                light.enabled = false;
                var settings = new SerializedObject(shrine.gameObject.AddComponent<AresStatueSavepoint>());
                settings.FindProperty("checkpointId").stringValue = checkpointId;
                settings.FindProperty("stageId").stringValue = StageId;
                settings.FindProperty("brazierFireObject").objectReferenceValue = flame;
                settings.FindProperty("brazierPointLight").objectReferenceValue = light;
                settings.FindProperty("brazierAnchor").objectReferenceValue = flame.transform;
                settings.FindProperty("interactRadius").floatValue = 3.2f;
                settings.FindProperty("startLit").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private void Quiver(Transform parent, int index, float x, float y)
            {
                Transform quiver = Place(parent, "ArrowQuiver_" + index, x, y);
                Sprite full = Frames(QuiverFull)[0];
                Render(quiver, full, lit, "Play", 6);
                var settings = new SerializedObject(quiver.gameObject.AddComponent<ArrowQuiverPickup>());
                settings.FindProperty("fullSprite").objectReferenceValue = full;
                settings.FindProperty("emptySprite").objectReferenceValue = Frames(QuiverEmpty)[0];
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            public void BuildEnemies(Transform hero)
            {
                Spawn(hero, "libyan_shieldwall", 0f, 25f, 34f, 46f, 101f, 136f, 171f, 221.5f);
                Spawn(hero, "balearic_slinger", Tier1, 31f, 115f, 175f);
                Spawn(hero, "balearic_slinger", Tier2, 63f, 133f, 209.5f);
                Spawn(hero, "iberian_falcata", 0f, 36f, 59f, 105f, 142f, 178f, 224.2f);
                Spawn(hero, "numidian_rider", 0f, 71f, 116f, 151f, 196f, 226.8f);
                Spawn(hero, "elephant_warden", 0f, 77f, 110f, 148f, 188f, 213f);
            }

            private void Spawn(Transform hero, string suffix, float y, params float[] positions)
            {
                EnemyData enemy = data.GetEnemy("enm_e1_cannae_" + suffix);
                Sprite[] idle = Frames(EnemyPath(enemy, "Idle"));
                foreach (float x in positions)
                {
                    Transform location = Place(ScreenAt(x), $"{enemy.spriteId}_{x:0}", x, y + 0.04f);
                    SpriteRenderer renderer = Render(location, idle[0], lit, "Play", 9);
                    renderer.flipX = true;

                    var body = location.gameObject.AddComponent<Rigidbody2D>();
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    body.constraints = RigidbodyConstraints2D.FreezeRotation;
                    Vector2 size = enemy.role == "CavalryFlanker" ? new Vector2(1.65f, 2.8f) : new Vector2(0.88f, 2.45f);
                    Box(location, LayerMask.NameToLayer("Enemy"), size, Vector2.up * (size.y * 0.5f));

                    var unit = new SerializedObject(location.gameObject.AddComponent<EnemyUnitController>());
                    unit.FindProperty("enemyId").stringValue = enemy.id;
                    unit.FindProperty("facingRight").boolValue = false;
                    unit.FindProperty("playerTarget").objectReferenceValue = hero;
                    unit.FindProperty("spriteRenderer").objectReferenceValue = renderer;
                    if (enemy.role == "HighGroundRanged")
                        AssignArray(unit, "hostileArrowFrames", Frames(SlingStone));
                    else if (enemy.role is "CavalryFlanker" or "BeastSupport")
                        AssignArray(unit, "hostileArrowFrames", Frames(Javelin));
                    unit.ApplyModifiedPropertiesWithoutUndo();

                    var animator = new SerializedObject(location.gameObject.AddComponent<EnemySpriteAnimator>());
                    foreach (string clip in EnemyClips)
                        AssignArray(animator, FrameField(string.Empty, clip), Frames(EnemyPath(enemy, clip)));
                    animator.ApplyModifiedPropertiesWithoutUndo();
                    EnemyCount++;
                }
            }

            private static string FrameField(string prefix, string clip) => prefix.Length > 0
                ? prefix + clip + "Frames"
                : char.ToLowerInvariant(clip[0]) + clip.Substring(1) + "Frames";

            public void BuildBoss(Transform hero, Camera camera)
            {
                Transform boss = Place(null, BossRoot, 266f, 0f);
                BoxCollider2D collider = Box(boss, LayerMask.NameToLayer("Enemy"),
                    new Vector2(7.2f, 7.6f), new Vector2(0f, 3.8f));
                collider.isTrigger = true;
                Transform elephant = Place(boss, "BOSS_E1_WarElephant", 266f, 0f);
                Transform howdah = Place(boss, "Hannibal_Howdah", 267.625f, 5.25f);
                SpriteRenderer elephantArt = Render(elephant, Frames(BossPath("WarElephant", "Idle"))[0], lit, "Play", 11);
                SpriteRenderer hannibalArt = Render(howdah, Frames(BossPath("Hannibal", "Idle"))[0], lit, "Play", 12);
                elephantArt.flipX = hannibalArt.flipX = true;

                var controller = boss.gameObject.AddComponent<CannaeBossController>();
                var settings = new SerializedObject(controller);
                settings.FindProperty("bossId").stringValue = Stage.bossId;
                settings.FindProperty("playerTarget").objectReferenceValue = hero;
                settings.FindProperty("elephantRenderer").objectReferenceValue = elephantArt;
                settings.FindProperty("hannibalRenderer").objectReferenceValue = hannibalArt;
                settings.FindProperty("howdahAnchor").objectReferenceValue = howdah;
                settings.FindProperty("arenaMinX").floatValue = 220f;
                settings.FindProperty("arenaMaxX").floatValue = 318f;
                settings.FindProperty("groundY").floatValue = 0f;
                settings.FindProperty("vfxMaterial").objectReferenceValue = unlit;
                foreach (string clip in ElephantClips)
                    AssignArray(settings, FrameField("elephant", clip), Frames(BossPath("WarElephant", clip)));
                foreach (string clip in HannibalClips)
                    AssignArray(settings, FrameField("hannibal", clip), Frames(BossPath("Hannibal", clip)));
                foreach (var effect in BossEffects)
                    AssignArray(settings, effect.field, Frames(CannaeArt + "VFX/" + effect.sheet));
                AssignArray(settings, "javelinFrames", Frames(Javelin));
                AssignArray(settings, "towerArrowFrames", Frames(TowerArrow));
                AssignArray(settings, "bannerDustFrames", Frames(Dust));
                Sprite[] towerFrames = Frames(PunicTowerArt, required: false);
                AssignArray(settings, "punicArcherTowerFrames", towerFrames);
                if (towerFrames.Length > 0)
                {
                    Transform towers = Place(root, "Punic Archer Watchtowers", 0f, 0f);
                    SpriteRenderer leftTower = Render(Place(towers, "Punic Archer Tower West", 250.8f, 0f),
                        towerFrames[0], lit, "PlayBack", 0);
                    SpriteRenderer rightTower = Render(Place(towers, "Punic Archer Tower East", 291.2f, 0f),
                        towerFrames[0], lit, "PlayBack", 0);
                    rightTower.flipX = true;
                    AssignArray(settings, "flankingArcherTowers", new[] { leftTower, rightTower });
                }
                settings.ApplyModifiedPropertiesWithoutUndo();

                var intro = Place(null, IntroRoot, 228f, 0f).gameObject.AddComponent<BossIntroDirector>();
                var introSettings = new SerializedObject(intro);
                introSettings.FindProperty("heroTransform").objectReferenceValue = hero;
                introSettings.FindProperty("mainCamera").objectReferenceValue = camera;
                introSettings.FindProperty("boss").objectReferenceValue = controller;
                introSettings.FindProperty("triggerX").floatValue = 228f;
                introSettings.FindProperty("panTargetPos").vector2Value = new Vector2(262f, 4.6f);
                introSettings.ApplyModifiedPropertiesWithoutUndo();
            }

            public void ConfigureDirector(GameObject directorRoot, Transform environment, Camera camera)
            {
                var parallax = BuildVista(environment, out Transform hills);
                var smokeAnchors = new List<Transform>();
                for (float x = BackdropLeft + 6f; x < BackdropRight; x += 10f)
                {
                    Transform anchor = Place(hills, "Smoke Anchor " + smokeAnchors.Count, x, 1.9f + smokeAnchors.Count % 3 * 0.65f);
                    anchor.localScale = Vector3.one * (0.65f + smokeAnchors.Count % 4 * 0.09f);
                    smokeAnchors.Add(anchor);
                }
                var backdrop = new SerializedObject(hills.gameObject.AddComponent<CannaeLivingBackdrop>());
                backdrop.FindProperty("trackedCamera").objectReferenceValue = camera;
                backdrop.FindProperty("pixelSprite").objectReferenceValue = Frames(PixelArt)[0];
                backdrop.FindProperty("unlitMaterial").objectReferenceValue = unlit;
                AssignArray(backdrop, "oppidumSmokeFrames", Frames(Smoke));
                AssignArray(backdrop, "volturnusDustFrames", Frames(Dust));
                AssignArray(backdrop, "smokeAnchors", smokeAnchors);
                backdrop.ApplyModifiedPropertiesWithoutUndo();

                var director = directorRoot.GetComponent<BattlefieldStageDirector>();
                director.trackedCamera = camera;
                director.waterReflectionEnabled = false;
                director.waterLineWorldY = -99f;
                director.autoFireSalvos = false;
                director.enableCatapultSalvos = false;
                director.warShips = Array.Empty<BuoyantWarShip>();
                director.godRayShafts = Array.Empty<SpriteRenderer>();
                director.catapultAnchors = Array.Empty<Transform>();
                director.catapultFireFrames = Array.Empty<Sprite>();
                director.catapultBoulderFrames = Array.Empty<Sprite>();
                director.flickeringBraziers = fires.ToArray();
                director.parallaxLayers = parallax;
                EditorUtility.SetDirty(director);

                Transform battle = Place(root, "Below-Road Battle", 0f, -2.55f);
                float[] clashXs = { 20f, 60f, 104f, 140f, 180f, 224f, 260f, 296f };
                Sprite[] clash = Frames(Clash);
                for (int i = 0; i < clashXs.Length; i++)
                    Loop(battle, "Roman-Punic Clash " + (i + 1), clash, clashXs[i], -2.55f, 2, i * 3);

                Sprite[] archerFrames = Frames(Archers);
                float[] archerXs = { 14f, 70f, 134f, 194f, 240f };
                var squads = new Transform[archerXs.Length];
                for (int i = 0; i < archerXs.Length; i++)
                {
                    squads[i] = Place(battle, "Roman Siege Archers " + (i + 1), archerXs[i], -2.55f);
                    // The volley relay owns each archer sprite while the squad fires.
                    Render(squads[i], archerFrames[0], unlit, "PlayFront", 2);
                }

                if (!directorRoot.TryGetComponent(out AlesiaRampartVolleyRelay relay))
                    relay = directorRoot.AddComponent<AlesiaRampartVolleyRelay>();
                var volley = new SerializedObject(relay);
                volley.FindProperty("arrowMaterial").objectReferenceValue = unlit;
                AssignArray(volley, "fireArrowFrames", Frames(PropsAnim + "VFX_FireArrow_16f_Sheet.png"));
                AssignArray(volley, "trenchArcherFrames", archerFrames);
                AssignArray(volley, "trenchArcherSquads", squads);
                volley.ApplyModifiedPropertiesWithoutUndo();
            }

            public BattlefieldStageDirector.ParallaxLayerBinding[] BuildVista(Transform environment, out Transform hills)
            {
                const float skyBottom = -2.85f;
                const float skyTop = 16f;
                float skyCenter = (skyBottom + skyTop) * 0.5f;
                Transform sky = Place(environment, "BG_Sky_CannaeBloodDusk", CameraMin.x, skyCenter);
                Sprite skySprite = Frames(SkyArt, required: false).FirstOrDefault();
                if (skySprite)
                    BuildSkyStrip(sky, skySprite, 3, (skyTop - skyBottom) / skySprite.bounds.size.y, -20);

                Transform sun = Place(environment, "BG_Cannae_SingleSun", 25.5f, 6.2f);
                Sprite sunSprite = Frames(SunArt, required: false).FirstOrDefault();
                if (sunSprite)
                    Render(sun, sunSprite, unlit, "Sky", -15);

                Transform clouds = Place(environment, "BG_Cannae_HighClouds", CameraMin.x, 12.2f);
                Sprite cloudSprite = Frames(CloudArt, required: false).FirstOrDefault();
                if (cloudSprite)
                {
                    BuildSkyStrip(clouds, cloudSprite, 4, 0.75f, -10);
                    var drift = clouds.gameObject.AddComponent<DriftingCloudLayer>();
                    drift.tileWidthUnits = cloudSprite.bounds.size.x;
                    drift.driftSpeedUnitsPerSec = 0.45f;
                }

                hills = Backdrop(environment, HillsArt, "BG3", -2.9f);
                Transform cavalry = Backdrop(environment, CavalryArt, "BG2", -2.9f);
                if (cavalry.TryGetComponent(out SpriteRenderer plain))
                    plain.color = new Color(0.90f, 0.87f, 0.85f, 1f);

                return new[]
                {
                    Parallax("Sky", sky, 0f, 0f),
                    Parallax("Sun", sun, 0.02f, 0f),
                    Parallax("High Clouds", clouds, 0.06f, 0f),
                    Parallax("BG3", hills, 0.12f, 0.72f),
                    Parallax("BG2", cavalry, 0.30f, 0.88f)
                };
            }

            private void BuildSkyStrip(Transform root, Sprite sprite, int count, float scaleY, int order)
            {
                for (int i = 0; i < count; i++)
                {
                    float localX = (i - 1) * sprite.bounds.size.x - sprite.bounds.center.x;
                    Transform panel = Place(root, "Panel " + (i + 1), root.position.x + localX,
                        root.position.y - sprite.bounds.center.y * scaleY);
                    panel.localScale = new Vector3(1f, scaleY, 1f);
                    Render(panel, sprite, unlit, "Sky", order);
                }
            }

            private Transform Backdrop(Transform parent, string path, string layer, float y)
            {
                Transform location = Place(parent, Path.GetFileNameWithoutExtension(path), (BackdropLeft + BackdropRight) * 0.5f, y);
                Sprite sprite = Frames(path, required: false).FirstOrDefault();
                if (sprite)
                    Tile(Render(location, sprite, unlit, layer, 0), BackdropRight - BackdropLeft);
                return location;
            }

            private static BattlefieldStageDirector.ParallaxLayerBinding Parallax(string label, Transform layer, float x, float y) =>
                new BattlefieldStageDirector.ParallaxLayerBinding
                {
                    label = label,
                    layerRoot = layer,
                    initialPos = layer.position,
                    captured = true,
                    parallaxFactorX = x,
                    parallaxFactorY = y
                };
        }
    }
}
