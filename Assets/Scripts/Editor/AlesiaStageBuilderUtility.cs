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
    public static class AlesiaStageBuilderUtility
    {
        private const string StageId = "Era1_Alesia";
        private const string Source = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
        private const string Destination = "Assets/Scenes/Era1_Alesia.unity";
        private const string StageArt = "Assets/Art/Era1/StageAlesia";
        private const string EnemyArt = "Assets/Art/Era1/Enemies/Alesia";
        private const string PropsAnim = "Assets/Art/Era1/PropsAnim/";
        private const string PixelArt = "Assets/Art/Era1/StageGate2/FX_Pixel_Particle.png";
        private const string GeneratedRoot = "Alesia Siege";
        private const float BankY = -2.89f;
        private const float TrenchBankY = -2.72f;
        private const float DeckY = 3.25f;
        private const int GroundLayer = 10;
        private const int DeckLayer = 11;

        // Run after DEC-003 visual approval.
        [MenuItem("EpochOfWar/Build & Wire Era 1 Stage 2 Alesia Scene")]
        public static void BuildAndWireAlesiaStage()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogWarning("[Alesia] Save open scene changes before running the builder.");
                    return;
                }
            }

            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(Destination) && !AssetDatabase.CopyAsset(Source, Destination))
                throw new InvalidOperationException($"Could not copy {Source} to {Destination}.");

            Scene scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            GameObject Root(params string[] names)
            {
                GameObject match = scene.GetRootGameObjects().FirstOrDefault(go => names.Contains(go.name));
                if (!match)
                    throw new InvalidOperationException($"Missing {names[0]} in {Destination}.");
                return match;
            }

            GameObject hero = Root("Hero_RomanSpear");
            GameObject camera = Root("Main Camera");
            GameObject atmosphere = Root("Environment_Thermopylae", "Environment_Alesia");
            GameObject trench = Root("KillZone_AegeanAbyss", "KillZone_AlesiaTrench");
            GameObject director = Root("BattlefieldStageDirector");
            GameObject canvas = Root("UI_HD_OverlayCanvas");
            Transform sky = atmosphere.transform.Find("Sky_SunsetOverscan");
            if (!sky)
                sky = atmosphere.transform.Find("BG_Sky_Twilight");
            Transform clouds = atmosphere.transform.Find("Sky_DriftingClouds");

            Material lit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_QuantizedLitSprite.mat");
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_PixelUnlit.mat");
            if (!sky || !clouds || !lit || !unlit || !hero.TryGetComponent(out CombatHudController hud) ||
                !hero.TryGetComponent<HeroWeaponMovesetLibrary>(out _) || !hero.TryGetComponent<FervorSkillVfxBridge>(out _))
                throw new InvalidOperationException("[Alesia] Missing verified Gate 3 foundation.");

            // Preserve the serialized hero movesets, HUD, combat VFX, CC0 audio and the URP camera.
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name is "Play_LevelGrid" or "ArrowQuivers" or "Enemies_Era1_Thermopylae" or GeneratedRoot)
                    Object.DestroyImmediate(root);
            }
            for (int i = atmosphere.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = atmosphere.transform.GetChild(i);
                if (child != sky && child != clouds)
                    Object.DestroyImmediate(child.gameObject);
            }
            atmosphere.name = "Environment_Alesia";
            sky.name = "BG_Sky_Twilight";
            PrepareSkyAndClouds(sky, clouds);

            var layout = new StageLayout(new GameObject(GeneratedRoot).transform, hero.transform, lit, unlit);
            layout.BuildRoutes();
            layout.BuildEnemies();
            EpochStageWireUtility.WireBowWalkAim(hero);
            if (!hero.TryGetComponent(out CombatFeedbackDirector feedback))
                feedback = hero.AddComponent<CombatFeedbackDirector>();
            feedback.warCryAuraFrames = layout.Art("VFX_GaulWarCryAura_12f_Sheet");
            EditorUtility.SetDirty(feedback);
            hero.transform.position = new Vector3(6f, 0.04f, hero.transform.position.z);
            ConfigureCamera(camera);
            ConfigureTelemetry(canvas, hud);
            ConfigureDirector(director, camera.GetComponent<Camera>(), sky, clouds, layout);
            trench.name = "KillZone_AlesiaTrench";
            trench.transform.position = new Vector3(140f, layout.Stage.killZoneWorldY);
            trench.transform.localScale = Vector3.one;
            BoxCollider2D trigger = trench.GetComponent<BoxCollider2D>();
            trigger.offset = Vector2.zero;
            trigger.size = new Vector2(360f, 2f);
            trigger.isTrigger = true;
            if (!trench.TryGetComponent<KillZoneRespawnHandler>(out _))
                trench.AddComponent<KillZoneRespawnHandler>();

            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {Destination}.");
            var scenes = EditorBuildSettings.scenes.ToList();
            int existing = scenes.FindIndex(entry => entry.path == Destination);
            if (existing < 0)
                scenes.Add(new EditorBuildSettingsScene(Destination, true));
            else
                scenes[existing] = new EditorBuildSettingsScene(Destination, true);
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"[Alesia] Built {Destination} with seven screens and {layout.EnemyCount} enemy spawns.");
        }

        [MenuItem("EpochOfWar/Capture Era 1 Alesia 7-Screen GPU Audit")]
        public static void CaptureAlesiaAudit()
        {
            string outDir = Environment.GetEnvironmentVariable("ALESIA_AUDIT_OUT_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = Path.GetFullPath("Docs/Gate3_Alesia_Previews");
            Directory.CreateDirectory(outDir);

            Scene scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            Camera cam = Camera.main;
            if (!cam)
                throw new InvalidOperationException("[Alesia] Missing Main Camera for audit capture.");
            var director = Object.FindAnyObjectByType<BattlefieldStageDirector>();
            GameObject hero = GameObject.Find("Hero_RomanSpear");

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;

            (string file, float hx, float hy, float camX)[] shots =
            {
                ("live_alesia_s1_gatehouse_shrine.png", 17.5f, 0.04f, 20.0f),
                ("live_alesia_s2_testudo_bridge_drummer.png", 54.5f, 0.04f, 60.0f),
                ("live_alesia_s3_trench_parkour.png", 98.2f, 0.04f, 100.0f),
                ("live_alesia_s4_camp_catapult.png", 140.5f, 2.04f, 141.0f),
                ("live_alesia_s5_ramp_wallwalk.png", 171.8f, 3.30f, 178.0f),
                ("live_alesia_s6_longhouse_oak.png", 210.0f, 0.04f, 217.0f),
                ("live_alesia_s7_murus_chieftain_boss.png", 256.5f, 2.04f, 260.0f)
            };

            try
            {
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                cam.targetTexture = rt;
                WaterShockwaveBus.Reset();
                if (director)
                    WaterShockwaveBus.PushToShaders(director.waterLineWorldY, true);

                Vector3 initialCamPos = new Vector3(20f, 3.35f, cam.transform.position.z);
                Vector3[] basePositions = director != null && director.parallaxLayers != null
                    ? director.parallaxLayers.Select(l => l != null && l.layerRoot != null ? l.layerRoot.position : Vector3.zero).ToArray()
                    : Array.Empty<Vector3>();

                // Warm up URP 2D sprite batching so Shot 0 (S1) renders clouds and water identically to S2-S7.
                cam.transform.position = initialCamPos;
                cam.Render();

                foreach (var shot in shots)
                {
                    if (hero)
                        hero.transform.position = new Vector3(shot.hx, shot.hy, hero.transform.position.z);
                    cam.transform.position = new Vector3(shot.camX, 3.35f, cam.transform.position.z);
                    if (director != null && director.parallaxLayers != null)
                    {
                        Vector3 camDelta = cam.transform.position - initialCamPos;
                        for (int i = 0; i < director.parallaxLayers.Length; i++)
                        {
                            var layer = director.parallaxLayers[i];
                            if (layer == null || layer.layerRoot == null) continue;
                            float tx = Mathf.Round((basePositions[i].x + camDelta.x * (1f - layer.parallaxFactorX)) * 16f) / 16f;
                            float ty = Mathf.Round((basePositions[i].y + camDelta.y * (1f - layer.parallaxFactorY)) * 16f) / 16f;
                            layer.layerRoot.position = new Vector3(tx, ty, basePositions[i].z);
                        }
                    }
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    tex.Apply();
                    string path = Path.Combine(outDir, shot.file);
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Debug.Log($"[AlesiaAudit] Saved {shot.file} ({new FileInfo(path).Length} bytes)");
                }
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static void PrepareSkyAndClouds(Transform sky, Transform clouds)
        {
            // Unify sky onto a single seamless starry-twilight strip spanning all 7 screens well above top edge (zero y=34px seam!)
            var allSkySrs = sky.GetComponentsInChildren<SpriteRenderer>(true);
            Sprite primarySky = allSkySrs.Select(s => s.sprite).FirstOrDefault(s => s != null);
            Material skyMat = allSkySrs.Select(s => s.sharedMaterial).FirstOrDefault(m => m != null);
            int skySortLayer = allSkySrs.Length > 0 ? allSkySrs[0].sortingLayerID : SortingLayer.NameToID("Sky");
            int skySortOrder = allSkySrs.Length > 0 ? allSkySrs[0].sortingOrder : -20;

            for (int i = sky.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(sky.GetChild(i).gameObject);

            SpriteRenderer existingRootSkySr = sky.GetComponent<SpriteRenderer>();
            if (existingRootSkySr)
                Object.DestroyImmediate(existingRootSkySr);

            if (primarySky)
            {
                // Exact 1:1 horizontal Zero-Mixel tiling on camera-locked sky (zero star stretching!)
                // Vertical bounds: bottom strictly at -2.85u (above waterline -2.90u so alpha==0 in water), top at +16.00u.
                float spriteW = Mathf.Max(1f, primarySky.bounds.size.x);
                float spriteH = Mathf.Max(1f, primarySky.bounds.size.y);
                const float desiredBottom = -2.85f;
                const float desiredTop = 16.00f;
                float desiredH = desiredTop - desiredBottom;
                float scaleY = desiredH / spriteH;
                float pivotFracY = -primarySky.bounds.min.y / spriteH;
                float pivotOffsetX = -primarySky.bounds.center.x;
                sky.position = new Vector3(20f, desiredBottom + pivotFracY * desiredH, 0f);
                sky.localScale = Vector3.one;

                for (int i = -1; i <= 1; i++)
                {
                    var tileGo = new GameObject($"AlesiaSkyTile_{i + 1}");
                    tileGo.transform.SetParent(sky, false);
                    tileGo.transform.localPosition = new Vector3(i * spriteW + pivotOffsetX, 0f, 0f);
                    tileGo.transform.localScale = new Vector3(1f, scaleY, 1f);
                    var tileSr = tileGo.AddComponent<SpriteRenderer>();
                    tileSr.sprite = primarySky;
                    tileSr.sharedMaterial = skyMat;
                    tileSr.sortingLayerID = skySortLayer;
                    tileSr.sortingOrder = skySortOrder;
                    tileSr.drawMode = SpriteDrawMode.Simple;
                }
            }

            // Ensure twilight clouds span smoothly across all 7 screens with top well above +14.6u (zero y=34px seam on S1!)
            if (clouds)
            {
                SpriteRenderer source = clouds.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(sr => sr.sprite);
                if (source)
                {
                    Sprite primaryCloud = source.sprite;
                    Material cloudMat = source.sharedMaterial;
                    int sortLayer = source.sortingLayerID;
                    int sortOrder = source.sortingOrder;
                    Color tint = source.color;
                    float cloudY = 9.25f;
                    float tileW = primaryCloud.bounds.size.x;
                    if (!clouds.TryGetComponent(out DriftingCloudLayer drift))
                        drift = clouds.gameObject.AddComponent<DriftingCloudLayer>();
                    drift.driftSpeedUnitsPerSec = 0.45f;
                    drift.tileWidthUnits = tileW;
                    drift.pixelsPerUnit = 16;
                    for (int i = clouds.childCount - 1; i >= 0; i--)
                        Object.DestroyImmediate(clouds.GetChild(i).gameObject);
                    clouds.position = Vector3.zero;
                    clouds.localScale = Vector3.one;
                    int idx = 0;
                    // Keep one extra tile on the right to cover the drift before the wrap.
                    for (float cx = -80f; cx < 380f + tileW; cx += tileW)
                    {
                        var tileGo = new GameObject("AlesiaCloud_" + idx++);
                        tileGo.transform.SetParent(clouds, false);
                        tileGo.transform.position = new Vector3(cx - primaryCloud.bounds.min.x, cloudY, 0f);
                        tileGo.transform.localScale = new Vector3(1f, 1.14f, 1f);
                        var sr = tileGo.AddComponent<SpriteRenderer>();
                        sr.sprite = primaryCloud;
                        sr.sharedMaterial = cloudMat;
                        sr.sortingLayerID = sortLayer;
                        sr.sortingOrder = sortOrder;
                        sr.color = tint;
                        sr.flipX = false;
                    }
                }
            }
        }

        private static void ConfigureCamera(GameObject camera)
        {
            var rig = new SerializedObject(camera.GetComponent<PixelSafeCameraRig>());
            SerializedProperty min = rig.FindProperty("minCameraPos");
            SerializedProperty max = rig.FindProperty("maxCameraPos");
            min.vector2Value = new Vector2(20f, min.vector2Value.y);
            max.vector2Value = new Vector2(260f, max.vector2Value.y);
            rig.ApplyModifiedPropertiesWithoutUndo();
            Camera cam = camera.GetComponent<Camera>();
            if (cam)
            {
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                EditorUtility.SetDirty(cam);
            }
            Vector3 position = camera.transform.position;
            camera.transform.position = new Vector3(20f, position.y, position.z);
        }

        private static void ConfigureTelemetry(GameObject canvas, CombatHudController hud)
        {
            Transform strip = canvas.transform.Find("Gate2Badge");
            Text copy = strip.GetComponentsInChildren<Text>(true).First(text => text.name == "TelemetryText");
            copy.text = "ERA 1 ALESIA  |  A/D Move  Space Jump  J/LMB Combo  Shift Dash  Tab Weapon\n" +
                "RMB/U Bow  |  E Siege Volley (3-Wave)  |  Q Heal  R Enchant  C Linebreaker  V Edict  |  F Shrine  |  H Hide";
            var settings = new SerializedObject(hud);
            settings.FindProperty("keybindStrip").objectReferenceValue = strip.gameObject;
            settings.ApplyModifiedPropertiesWithoutUndo();
            strip.gameObject.SetActive(false);
        }

        private static void ConfigureDirector(GameObject go, Camera camera, Transform sky, Transform clouds, StageLayout layout)
        {
            BattlefieldStageDirector director = go.GetComponent<BattlefieldStageDirector>();
            director.trackedCamera = camera;
            director.waterLineWorldY = layout.Stage.waterLineWorldY;
            director.waterReflectionEnabled = true;
            director.autoFireSalvos = false;
            director.warShips = Array.Empty<BuoyantWarShip>();
            director.godRayShafts = Array.Empty<SpriteRenderer>();
            director.enableCatapultSalvos = true;
            director.catapultIntervalSec = 7.5f;
            director.catapultAnchors = layout.CatapultAnchors();
            director.catapultFireFrames = layout.Art("PROP_Alesia_OnagerCatapult_Fire_12f_Sheet");
            director.catapultBoulderFrames = layout.Art("VFX_CatapultFireBoulder_8f_Sheet");
            director.flickeringBraziers = layout.Fires.ToArray();
            director.parallaxLayers = new[]
            {
                Parallax("Sky", sky, 0f, 0f),
                Parallax("Clouds", clouds, 0.06f, 0.45f),
                Parallax("BG3", layout.LivingBackdrop(camera), 0.14f, 0.86f),
                Parallax("BG2", layout.Backdrop("BG2_AlesiaLayer", "BG2_Alesia_CircumvallationPines", "BG2"), 0.38f, 0.96f)
            };
            EditorUtility.SetDirty(director);

            if (!go.TryGetComponent(out AlesiaRampartVolleyRelay relay))
                relay = go.AddComponent<AlesiaRampartVolleyRelay>();
            var settings = new SerializedObject(relay);
            AssignSprites(settings.FindProperty("fireArrowFrames"), LoadSheet(PropsAnim + "VFX_FireArrow_16f_Sheet.png"));
            AssignSprites(settings.FindProperty("trenchArcherFrames"), layout.Art("VFX_Alesia_TrenchArchers_12f_Sheet"));
            AssignTransforms(settings.FindProperty("trenchArcherSquads"), layout.BuildTrenchBattle());
            settings.FindProperty("arrowMaterial").objectReferenceValue = layout.Unlit;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static BattlefieldStageDirector.ParallaxLayerBinding Parallax(string label, Transform root, float x, float y)
        {
            return new BattlefieldStageDirector.ParallaxLayerBinding
            {
                label = label, layerRoot = root, initialPos = root.position, captured = true,
                parallaxFactorX = x, parallaxFactorY = y
            };
        }

        private static Sprite[] LoadSheet(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .OrderBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();

        private static void AssignSprites(SerializedProperty property, Sprite[] sprites)
        {
            property.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static void AssignTransforms(SerializedProperty property, IReadOnlyList<Transform> transforms)
        {
            property.arraySize = transforms.Count;
            for (int i = 0; i < transforms.Count; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = transforms[i];
        }

        private static Transform Place(Transform parent, string name, float x = 0f, float y = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y, 0f);
            return go.transform;
        }
        private sealed class StageLayout
        {
            private const float WesternMoatLeft = 89.5f;
            private const float WesternMoatRight = 97f;
            private const float EasternMoatLeft = 104.5f;
            private const float EasternMoatRight = 112f;
            private const float BreachMoatLeft = 224f;
            private const float BreachMoatRight = 231.5f;
            private const string Road = "TILE_Alesia_RoadStrip";
            private const string Stone = "TILE_Alesia_StoneRampart";
            private const string Bridge = "PROP_Alesia_AssaultBridge";
            private const string Stakes = "PROP_Alesia_Cervi_Stakes";
            private readonly Transform root;
            private readonly Transform hero;
            private readonly Material lit;
            private readonly GameDataLoader data = GameDataLoader.LoadAll();
            private readonly Dictionary<string, string> artPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            private readonly Dictionary<string, Sprite[]> artCache = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
            private readonly Transform[] screens = new Transform[7];

            public List<Light2D> Fires { get; } = new List<Light2D>();
            public Material Unlit { get; }
            public StageData Stage { get; }
            public int EnemyCount { get; private set; }

            public StageLayout(Transform root, Transform hero, Material lit, Material unlit)
            {
                this.root = root;
                this.hero = hero;
                this.lit = lit;
                Unlit = unlit;
                Stage = data.GetStage(StageId);
                for (int i = 0; i < screens.Length; i++)
                    screens[i] = Place(root, $"Screen {i + 1}");

                foreach (string folder in new[] { StageArt, EnemyArt })
                {
                    if (!AssetDatabase.IsValidFolder(folder))
                        continue;

                    foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
                    {
                        string path = AssetDatabase.GUIDToAssetPath(guid);
                        if (path.EndsWith(".png", StringComparison.Ordinal))
                            artPaths.TryAdd(Path.GetFileNameWithoutExtension(path), path);
                    }
                }
            }

            public Sprite[] Art(params string[] names)
            {
                if (artCache.TryGetValue(names[0], out Sprite[] cached))
                    return cached;

                foreach (string name in names)
                {
                    if (!artPaths.TryGetValue(name, out string path))
                        continue;

                    Sprite[] sprites = LoadSheet(path);
                    if (PixelArtAssetPostprocessor.TryGetSheetSpec(path, out int cols, out int rows,
                        out _, out _, out _, out _) && sprites.Length != cols * rows)
                        continue;
                    if (sprites.Length == 0)
                        continue;

                    artCache[names[0]] = sprites;
                    return sprites;
                }

                Debug.LogWarning($"[Alesia] Missing or unsliced art: {names[0]}.png. Import it and rerun the builder.");
                artCache[names[0]] = Array.Empty<Sprite>();
                return artCache[names[0]];
            }

            public void BuildRoutes()
            {
                Transform terrain = Place(root, "Terrain");
                Ground(terrain, Road, "Western Road", -12f, WesternMoatLeft, 0f);
                Ground(terrain, Road, "Trench Island", WesternMoatRight, EasternMoatLeft, 0f);
                Ground(terrain, Road, "Siege Road", EasternMoatRight, BreachMoatLeft, 0f);
                Ground(terrain, Road, "Bastion Approach", BreachMoatRight, 294f, 0f);
                Ground(terrain, Stone, "Bastion Step 1", 240f, 241f, 0.67f);
                Ground(terrain, Stone, "Bastion Step 2", 241f, 242f, 1.34f);
                Ground(terrain, Stone, "Murus Gallicus Bastion", 242f, 294f, 2f);
                Box(Place(terrain, "Right Boundary Wall", 279.5f, 5f), GroundLayer, new Vector2(0.5f, 13f));
                Box(Place(terrain, "Western Boundary", -8f, 5f), GroundLayer, new Vector2(0.5f, 13f));
                Place(root, Stage.bottomBandType, 0f, Stage.waterLineWorldY);

                // Thin 3px dark wet shoreline shadow seam strictly along y = -2.72u .. -2.89u so open moats reveal BG2 pines & far banks above while sealing the 2px gap above waterline -2.90u.
                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (px)
                {
                    Transform trenchBack = Place(terrain, "TrenchMudShadowBacking", 140f, -2.805f);
                    var tbSr = Renderer(trenchBack, px, Unlit, "PlayBack", -1);
                    tbSr.color = new Color32(36, 26, 26, 255);
                    trenchBack.localScale = new Vector3(600f / px.bounds.size.x, 0.2267f / px.bounds.size.y, 1f);
                }

                Transform s1 = screens[0];
                Prop(s1, "LM_Alesia_S1_CampGatehouse", 8f);
                Shrine(s1, "ShrineAres_Alesia_Start", 14f);
                Quiver(s1, 1, 19f, 0f);
                Prop(s1, "PROP_Alesia_Palisade_Wall", 24f, 0f);
                Prop(s1, "PROP_Alesia_Palisade_Wall", 30f, 0f);
                PropFront(s1, Stakes, 32f, TrenchBankY);

                Transform s2 = screens[1];
                FireLightOnly(Prop(s2, "PROP_Alesia_BurningBarricade", 68.5f), 0.3f, 1.1f, 2.0f);
                Prop(s2, "PROP_Alesia_BoarStandard", 74.0f);
                Tower(s2, 50.5f);
                Tower(s2, 78.5f);
                Prop(s2, Bridge, 59.0f);
                Prop(s2, Bridge, 70.5f);
                Platform(s2, "Screen 2 Upper Deck", 48.0f, 81.0f, DeckY);
                Quiver(s2, 2, 60.5f, DeckY);

                Transform s3 = screens[2];
                Prop(s3, "LM_Alesia_S3_WreckedCart", 84.75f);
                const float islandTowerX = 101.625f;
                const float eastTowerX = 115.25f;
                Tower(s3, islandTowerX);
                Tower(s3, eastTowerX);
                Transform span = Prop(s3, Bridge, (islandTowerX + eastTowerX) * 0.5f);
                if (span.TryGetComponent(out SpriteRenderer bridgeArt) && bridgeArt.sprite)
                    span.localScale = new Vector3((eastTowerX - islandTowerX) / bridgeArt.sprite.bounds.size.x, 1f, 1f);
                Platform(s3, "Trench Overpass", 99.75f, 117.75f, DeckY);
                Drawbridge(s3, "Western Moat Drawbridge", WesternMoatLeft, WesternMoatRight, 0f);

                Transform s4 = screens[3];
                FireLightOnly(Prop(s4, "LM_Alesia_S4_CampTentForge", 129f), 1.4f, 1.0f, 2.2f);
                Ground(s4, Stone, "Shrine Bastion Lower Step", 136.5f, 138f, 0.67f);
                Ground(s4, Stone, "Shrine Bastion Upper Step", 138f, 139.5f, 1.34f);
                Ground(s4, Stone, "Shrine Raised Bastion", 139.5f, 146f, 2f);
                Shrine(s4, "ShrineAres_Alesia_Mid", 141.6f, 2f);
                Quiver(s4, 3, 148f, 0f);
                Prop(s4, "LM_Alesia_S2_TestudoRam", 153.8f);

                Transform s5 = screens[4];
                Transform ramp = Prop(s5, "LM_Alesia_S5_AssaultRamp", 166.5f);
                ramp.gameObject.layer = GroundLayer;
                ramp.gameObject.AddComponent<EdgeCollider2D>().points = new[]
                {
                    new Vector2(162.2f - 166.5f, 0f), new Vector2(167.5f - 166.5f, DeckY),
                    new Vector2(170.0f - 166.5f, DeckY)
                };
                FireLightOnly(Prop(s5, "LM_Alesia_S5_PitchCauldron", 174.2f), 0f, 1.15f, 2.1f);
                Transform s5b1 = Prop(s5, Bridge, 176.0f);
                if (s5b1.TryGetComponent(out SpriteRenderer s5b1Sr)) s5b1Sr.sortingOrder = 1;
                Prop(s5, Bridge, 187.5f);
                Tower(s5, 195.8f);
                Platform(s5, "Screen 5 Wall Walk", 170.0f, 198.3f, DeckY);

                Transform s6 = screens[5];
                Transform longhouse = Prop(s6, "LM_Alesia_S6_BurningLonghouse", 208f);
                FireLightOnly(longhouse, 0.8f, 3.0f, 2.4f);
                Loop(longhouse, "VFX_WatchtowerSmoke_16f_Sheet.png", "Longhouse Smoke", 3.3f);
                Prop(s6, "LM_Alesia_S6_OakAndMenhir", 218.5f);
                FireLightOnly(Prop(s6, "PROP_Alesia_BurningBarricade", 213.8f, 0f), 0.2f, 1.35f, 2.0f);
                PropFront(s6, Stakes, 222.25f, TrenchBankY);
                PropFront(s6, Stakes, 233.25f, TrenchBankY);
                Drawbridge(s6, "Breach Moat Drawbridge", BreachMoatLeft, BreachMoatRight, 0f);
                Quiver(s6, 4, 235f, 0f);

                Transform s7 = screens[6];
                Prop(s7, "LM_Alesia_S7_MurusGallicusGate", 264f, 2f);
                FireLightOnly(Prop(s7, "LM_Alesia_S7_WarBonfire", 250f, 2f), 0f, 1.85f, 2.6f);
                FireLightOnly(Prop(s7, "LM_Alesia_S7_WarBonfire", 274f, 2f), 0f, 1.85f, 2.6f);
                Prop(s7, "PROP_Alesia_BoarStandard", 255f, 2f);
            }

            public Transform Backdrop(string label, string art, string sortingLayer)
            {
                Transform layer = Place(root, label, 0f, BankY);
                Sprite sprite = Art(art).FirstOrDefault();
                if (!sprite)
                    return layer;

                float width = sprite.rect.width / sprite.pixelsPerUnit;
                for (float left = -40f; left < 320f; left += width)
                {
                    Transform tile = Place(layer, label + " Tile", left + width * 0.5f, BankY);
                    Renderer(tile, sprite, Unlit, sortingLayer, 0);
                }
                return layer;
            }

            public Transform LivingBackdrop(Camera camera)
            {
                Transform layer = Backdrop("BG3_AlesiaLayer", "BG3_Alesia_BurningOppidum", "BG3");
                Sprite[] smokeFrames = Art("VFX_BG_OppidumSmoke_12f_Sheet");
                Sprite pixel = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                var smokeAnchors = new List<Transform>();
                var fireAnchors = new List<Transform>();
                var launchPairs = new List<Vector2>();
                foreach (Transform tile in layer)
                {
                    Sprite sprite = tile.GetComponent<SpriteRenderer>().sprite;
                    Vector2 AtPixel(float x, float yFromBottom) => (Vector2)tile.position +
                        (new Vector2(x, yFromBottom) - sprite.pivot) / sprite.pixelsPerUnit;

                    // The BG3 tile is 640x220. These sockets line up with the painted roof fires and siege line.
                    foreach (Vector2 roof in new[] { AtPixel(201f, 171f), AtPixel(241f, 154f) })
                    {
                        Transform smoke = Place(tile, "Oppidum Roof Smoke", roof.x, roof.y);
                        smoke.localScale = Vector3.one * 0.48f;
                        Renderer(smoke, smokeFrames.FirstOrDefault(), Unlit, "BG3", 2).color = new Color(0.8f, 0.74f, 0.77f, 0.86f);
                        smokeAnchors.Add(smoke);

                        Transform glow = Place(tile, "Oppidum Roof Firelight", roof.x, roof.y);
                        glow.localScale = Vector3.one * 2.4f;
                        Renderer(glow, pixel, Unlit, "BG3", 1).color = new Color(1f, 0.55f, 0.18f, 0.44f);
                        fireAnchors.Add(glow);
                    }

                    launchPairs.Add(layer.InverseTransformPoint(AtPixel(336f, 98f)));
                    launchPairs.Add(layer.InverseTransformPoint(AtPixel(187f, 150f)));
                }

                var settings = new SerializedObject(layer.gameObject.AddComponent<AlesiaLivingBackdrop>());
                AssignSprites(settings.FindProperty("oppidumSmokeFrames"), smokeFrames);
                AssignSprites(settings.FindProperty("fireBoulderFrames"), Art("VFX_CatapultFireBoulder_8f_Sheet"));
                settings.FindProperty("pixelSprite").objectReferenceValue = pixel;
                settings.FindProperty("unlitMaterial").objectReferenceValue = Unlit;
                settings.FindProperty("trackedCamera").objectReferenceValue = camera;
                AssignTransforms(settings.FindProperty("smokeAnchors"), smokeAnchors);
                AssignTransforms(settings.FindProperty("fireGlowAnchors"), fireAnchors);
                SerializedProperty pairs = settings.FindProperty("distantSiegeLaunchPairs");
                pairs.arraySize = launchPairs.Count;
                for (int i = 0; i < launchPairs.Count; i++)
                    pairs.GetArrayElementAtIndex(i).vector2Value = launchPairs[i];
                settings.ApplyModifiedPropertiesWithoutUndo();
                return layer;
            }

            public Transform[] BuildTrenchBattle()
            {
                Transform trench = Place(root, "Lower Siege Trench");
                Sprite[] clashFrames = Art("VFX_Alesia_TrenchClash_12f_Sheet");
                float[] clashPositions = { 24f, 64f, 115.5f, 150f, 190f, 214f, 264f };
                for (int i = 0; i < clashPositions.Length; i++)
                {
                    Transform clash = Place(trench, "Roman–Gaul Trench Clash", clashPositions[i], TrenchBankY);
                    var loop = clash.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                    loop.targetRenderer = Renderer(clash, clashFrames.FirstOrDefault(), Unlit, "PlayFront", 2);
                    loop.frames = clashFrames;
                    loop.framesPerSecond = 10f + i % 3;
                    loop.initialPhaseOffset = i * 2.5f;
                }

                Sprite archerIdle = Art("VFX_Alesia_TrenchArchers_12f_Sheet").FirstOrDefault();
                return new[] { 16f, 52f, 84.5f, 136f, 178f, 244f }.Select(x =>
                {
                    Transform squad = Place(trench, "Roman Siege Archer Squad", x, TrenchBankY);
                    Renderer(squad, archerIdle, Unlit, "PlayFront", 2);
                    return squad;
                }).ToArray();
            }

            public Transform[] CatapultAnchors()
            {
                Transform onagers = Place(root, "Roman Onagers");
                Sprite idle = Art("PROP_Alesia_OnagerCatapult_Fire_12f_Sheet").FirstOrDefault();
                return new[] { 44.5f, 123.5f, 160.8f, 237.0f }.Select(x =>
                {
                    Transform onager = Place(onagers, "Roman Onager", x, 0f);
                    Renderer(onager, idle, lit, "PlayBack", 0);
                    return onager;
                }).ToArray();
            }

            private void Ground(Transform parent, string art, string name, float left, float right, float y)
            {
                float width = right - left;
                Transform strip = Place(parent, name, (left + right) * 0.5f, y);
                BoxCollider2D collider = Box(strip, GroundLayer, new Vector2(width, 2f));
                collider.offset = Vector2.down;
                Sprite sprite = Art(art).FirstOrDefault();
                if (!sprite)
                    return;

                SpriteRenderer renderer = Renderer(strip, sprite, lit, "Play", 0);
                renderer.drawMode = SpriteDrawMode.Tiled;
                renderer.size = new Vector2(width, sprite.bounds.size.y);
            }

            private static BoxCollider2D Box(Transform transform, int layer, Vector2 size)
            {
                transform.gameObject.layer = layer;
                var box = transform.gameObject.AddComponent<BoxCollider2D>();
                box.size = size;
                return box;
            }

            private static void Platform(Transform parent, string name, float left, float right, float y)
            {
                Transform deck = Place(parent, name, (left + right) * 0.5f, y);
                BoxCollider2D box = Box(deck, DeckLayer, new Vector2(right - left, 0.16f));
                box.offset = new Vector2(0f, -0.08f);
                box.usedByEffector = true;
                var effector = deck.gameObject.AddComponent<PlatformEffector2D>();
                effector.useOneWay = true;
                effector.useOneWayGrouping = true;
                effector.surfaceArc = 120f;
                effector.useSideFriction = false;
                effector.useSideBounce = false;
            }

            private void Tower(Transform parent, float x)
            {
                Transform tower = Prop(parent, "PROP_Alesia_Watchtower_2Tier", x);
                Transform rail = Place(tower, "PROP_Alesia_Watchtower_FrontRail", x, 0f);
                Renderer(rail, Art(rail.name).FirstOrDefault(), lit, "PlayFront", 1);
            }

            private void Drawbridge(Transform parent, string name, float hingeX, float gapRightX, float deckY)
            {
                Transform bridge = Place(parent, name, hingeX, deckY);
                const float raisedAngle = 78f;
                const float leafThickness = 0.35f;
                const float pivotHeight = 0.04f;
                float leafWidth = gapRightX - hingeX + 0.2f;
                Transform pivot = Place(bridge, "BridgeLeafPivot", hingeX - 0.26f, deckY + pivotHeight);
                Sprite leaf = Art("PROP_Alesia_Drawbridge_Leaf").FirstOrDefault();
                if (leaf)
                {
                    Transform art = Place(pivot, "PROP_Alesia_Drawbridge_Leaf", pivot.position.x, pivot.position.y);
                    float stretch = leafWidth / leaf.bounds.size.x;
                    art.localScale = new Vector3(stretch, 1f, 1f);
                    art.localPosition = new Vector3(-leaf.bounds.min.x * stretch, -0.24f, 0f);
                    Renderer(art, leaf, lit, "Play", 3);
                }
                BoxCollider2D walkable = Box(pivot, GroundLayer, new Vector2(leafWidth, leafThickness));
                walkable.offset = new Vector2(leafWidth * 0.5f, -pivotHeight - leafThickness * 0.5f);
                walkable.enabled = false;
                Transform barrier = Place(pivot, "Raised Leaf Barrier", pivot.position.x, pivot.position.y);
                BoxCollider2D raisedLeaf = Box(barrier, GroundLayer, walkable.size);
                raisedLeaf.offset = walkable.offset;
                pivot.localRotation = Quaternion.Euler(0f, 0f, raisedAngle);

                float supportHeight = pivot.TransformPoint(Vector3.right * leafWidth).y - deckY + 0.35f;
                Transform pulley = Place(bridge, "PROP_Alesia_Drawbridge_Pulley", hingeX - 0.92f, deckY);
                Sprite pulleyArt = Art(pulley.name).FirstOrDefault();
                if (pulleyArt)
                {
                    pulley.localScale = new Vector3(1f, supportHeight / pulleyArt.bounds.size.y, 1f);
                    Renderer(pulley, pulleyArt, lit, "PlayBack", 1);
                }
                Vector3 ropeTop = new Vector3(pulley.position.x + 0.42f, deckY + supportHeight - 0.36f);
                Vector3 ropeBottom = pivot.TransformPoint(new Vector3(leafWidth * 0.52f, -0.24f));
                Vector3 center = (ropeTop + ropeBottom) * 0.5f;
                Vector3 ropeSpan = ropeTop - ropeBottom;
                Transform rope = Place(bridge, "Drawbridge Rope", center.x, center.y);
                rope.rotation = Quaternion.FromToRotation(Vector3.up, ropeSpan);
                Sprite ropeArt = Art("PROP_Alesia_Drawbridge_Rope").FirstOrDefault();
                if (ropeArt)
                {
                    Transform visual = Place(rope, "Braided Rope", center.x, center.y);
                    float ropeScaleY = ropeSpan.magnitude / ropeArt.bounds.size.y;
                    visual.localScale = new Vector3(1f, ropeScaleY, 1f);
                    visual.localPosition = new Vector3(0f, -ropeArt.bounds.center.y * ropeScaleY, 0f);
                    Renderer(visual, ropeArt, lit, "Play", 4);
                }
                BoxCollider2D hit = Box(rope, LayerMask.NameToLayer("Default"), new Vector2(1.1f, ropeSpan.magnitude));
                hit.isTrigger = true;
                var settings = new SerializedObject(rope.gameObject.AddComponent<ShootableRopeDrawbridge>());
                settings.FindProperty("bridgeLeafPivot").objectReferenceValue = pivot;
                settings.FindProperty("ropeVisual").objectReferenceValue = rope.childCount > 0 ? rope.GetChild(0).gameObject : null;
                settings.FindProperty("ropeHitCollider").objectReferenceValue = hit;
                settings.FindProperty("walkableBridgeCollider").objectReferenceValue = walkable;
                settings.FindProperty("raisedLeafCollider").objectReferenceValue = raisedLeaf;
                settings.FindProperty("raisedAngleDeg").floatValue = raisedAngle;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private Transform Prop(Transform parent, string art, float x, float y = 0f)
            {
                Transform prop = Place(parent, art, x, y);
                Sprite sprite = Art(art).FirstOrDefault();
                if (sprite)
                    Renderer(prop, sprite, lit, "PlayBack", 0);
                return prop;
            }

            private Transform PropFront(Transform parent, string art, float x, float y = 0f)
            {
                Transform prop = Place(parent, art, x, y);
                Sprite sprite = Art(art).FirstOrDefault();
                if (sprite)
                    Renderer(prop, sprite, lit, "Play", 4);
                return prop;
            }

            private static SpriteRenderer Renderer(Transform location, Sprite sprite, Material material, string layer, int order)
            {
                var renderer = location.gameObject.AddComponent<SpriteRenderer>();
                renderer.sharedMaterial = material;
                renderer.sprite = sprite;
                renderer.sortingLayerName = layer;
                renderer.sortingOrder = order;
                return renderer;
            }

            private Light2D FireLightOnly(Transform prop, float offsetX, float offsetY, float intensity = 2.2f)
            {
                var light = Place(prop, "Warm Fire Light", prop.position.x + offsetX, prop.position.y + offsetY)
                    .gameObject.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, 0.58f, 0.25f);
                light.intensity = intensity;
                light.pointLightInnerRadius = 0.6f;
                light.pointLightOuterRadius = 5.4f;
                var settings = new SerializedObject(light);
                SerializedProperty layers = settings.FindProperty("m_ApplyToSortingLayers");
                if (layers != null)
                {
                    string[] names = { "PlayBack", "Play", "PlayFront" };
                    layers.arraySize = names.Length;
                    for (int i = 0; i < names.Length; i++)
                        layers.GetArrayElementAtIndex(i).intValue = SortingLayer.NameToID(names[i]);
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
                Fires.Add(light);
                return light;
            }

            private (Transform flame, Light2D light) Fire(Transform prop, float offsetY)
            {
                Transform flame = Loop(prop, "VFX_BrazierFire_16f_Sheet.png", "BrazierFire_16f", offsetY);
                var light = Place(prop, "Warm Fire Light", prop.position.x, prop.position.y + offsetY)
                    .gameObject.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, 0.58f, 0.25f);
                light.intensity = 2.2f;
                light.pointLightInnerRadius = 0.5f;
                light.pointLightOuterRadius = 5f;
                var settings = new SerializedObject(light);
                SerializedProperty layers = settings.FindProperty("m_ApplyToSortingLayers");
                if (layers != null)
                {
                    string[] names = { "PlayBack", "Play", "PlayFront" };
                    layers.arraySize = names.Length;
                    for (int i = 0; i < names.Length; i++)
                        layers.GetArrayElementAtIndex(i).intValue = SortingLayer.NameToID(names[i]);
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
                Fires.Add(light);
                return (flame, light);
            }

            private Transform Loop(Transform parent, string file, string name, float offsetY)
            {
                Transform go = Place(parent, name, parent.position.x, parent.position.y + offsetY);
                Sprite[] frames = LoadSheet(PropsAnim + file);
                if (frames.Length == 0)
                {
                    Debug.LogWarning($"[Alesia] Missing animated prop frames at {PropsAnim}{file}.");
                    return go;
                }

                var loop = go.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                loop.targetRenderer = Renderer(go, frames[0], Unlit, "PlayFront", 1);
                loop.frames = frames;
                return go;
            }

            private void Shrine(Transform parent, string name, float x, float y = 0f)
            {
                Transform shrine = Prop(parent, "PROP_Alesia_AresShrine", x, y);
                shrine.name = name;
                shrine.localScale = Vector3.one * 1.32f;
                Transform brazier = Prop(parent, "PROP_Alesia_IronBrazier", x + 2.55f, y);
                var (flame, light) = Fire(brazier, 0.85f);
                flame.gameObject.SetActive(false);
                light.enabled = false;

                var settings = new SerializedObject(shrine.gameObject.AddComponent<AresStatueSavepoint>());
                settings.FindProperty("checkpointId").stringValue = name;
                settings.FindProperty("stageId").stringValue = StageId;
                settings.FindProperty("brazierFireObject").objectReferenceValue = flame.gameObject;
                settings.FindProperty("brazierPointLight").objectReferenceValue = light;
                settings.FindProperty("brazierAnchor").objectReferenceValue = flame;
                settings.FindProperty("interactRadius").floatValue = 3.2f;
                settings.FindProperty("startLit").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private void Quiver(Transform parent, int index, float x, float y)
            {
                const string vfx = "Assets/Art/Era1/VFX/";
                Sprite full = LoadSheet(vfx + "PROP_ArrowQuiver_Full.png").FirstOrDefault();
                Sprite empty = LoadSheet(vfx + "PROP_ArrowQuiver_Empty.png").FirstOrDefault();
                Transform quiver = Place(parent, "ArrowQuiver_" + index, x, y);
                Renderer(quiver, full, lit, "Play", 6);
                var settings = new SerializedObject(quiver.gameObject.AddComponent<ArrowQuiverPickup>());
                settings.FindProperty("fullSprite").objectReferenceValue = full;
                settings.FindProperty("emptySprite").objectReferenceValue = empty;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            public void BuildEnemies()
            {
                Spawn(1, "berserker", 0.04f, 27f, 34f);
                Spawn(1, "heavy_axe", 0.04f, 38f);

                Spawn(2, "heavy_axe", 0.04f, 65.5f);
                Spawn(2, "horn_drummer", 3.3f, 65.0f);
                Spawn(2, "javelin", 3.3f, 55.0f, 73.5f);

                Spawn(3, "berserker", 0.04f, 99.0f, 113.0f);
                Spawn(3, "javelin", 3.3f, 104.5f);

                Spawn(4, "berserker", 0.04f, 124f);
                Spawn(4, "heavy_axe", 0.04f, 150.5f);

                Spawn(5, "horn_drummer", 3.3f, 183f);
                Spawn(5, "javelin", 3.3f, 176f, 192f);
                Spawn(5, "berserker", 0.04f, 178f, 189f);
                Spawn(5, "heavy_axe", 0.04f, 185f);

                Spawn(6, "heavy_axe", 0.04f, 215.5f);
                Spawn(6, "horn_drummer", 0.04f, 221.75f);
                Spawn(6, "berserker", 0.04f, 233f);

                Spawn(7, "elite_chieftain", 2.04f, 263f);
            }

            private void Spawn(int screen, string idSuffix, float y, params float[] positions)
            {
                EnemyData enemy = data.GetEnemy("enm_e1_gaul_" + idSuffix);
                foreach (float x in positions)
                {
                    string label = enemy.isElite ? "E1_Elite_GaulChieftain" : $"{enemy.spriteId}_{x:0}";
                    Transform go = Place(screens[screen - 1], label, x, y);
                    Sprite[] idle = Clip(enemy, "Idle", 12);
                    SpriteRenderer renderer = Renderer(go, idle.FirstOrDefault(), lit, "Play", enemy.isElite ? 11 : 9);
                    renderer.flipX = true;

                    var body = go.gameObject.AddComponent<Rigidbody2D>();
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    body.constraints = RigidbodyConstraints2D.FreezeRotation;
                    var size = enemy.isElite ? new Vector2(1.15f, 3.25f) : new Vector2(0.88f, 2.45f);
                    Box(go, LayerMask.NameToLayer("Enemy"), size).offset = new Vector2(0f, size.y * 0.5f);

                    var unit = new SerializedObject(go.gameObject.AddComponent<EnemyUnitController>());
                    unit.FindProperty("enemyId").stringValue = enemy.id;
                    unit.FindProperty("facingRight").boolValue = false;
                    unit.FindProperty("playerTarget").objectReferenceValue = hero;
                    unit.FindProperty("spriteRenderer").objectReferenceValue = renderer;
                    if (enemy.role == "HighGroundRanged")
                        AssignSprites(unit.FindProperty("hostileArrowFrames"), Art("VFX_GaulJavelin_8f_Sheet"));
                    unit.ApplyModifiedPropertiesWithoutUndo();

                    var anim = new SerializedObject(go.gameObject.AddComponent<EnemySpriteAnimator>());
                    WireEnemyClips(anim, enemy, idle);
                    anim.ApplyModifiedPropertiesWithoutUndo();
                    EnemyCount++;
                }
            }

            private Sprite[] Clip(EnemyData enemy, string clip, int count, params string[] aliases)
            {
                string[] names = new[] { clip }.Concat(aliases)
                    .Select(name => $"{enemy.spriteId}_{name}_{count}f_Sheet").ToArray();
                return Art(names);
            }

            private void WireEnemyClips(SerializedObject anim, EnemyData enemy, Sprite[] idle)
            {
                AssignSprites(anim.FindProperty("idleFrames"), idle);
                AssignSprites(anim.FindProperty("walkFrames"), Clip(enemy, "Walk", 12, "Run"));
                if (!enemy.isElite)
                {
                    Sprite[] attack = enemy.role switch
                    {
                        "SupportBuffer" => Clip(enemy, "WarCry", 12, "HornBlast", "Attack"),
                        "HighGroundRanged" => Clip(enemy, "Attack", 12, "Throw", "JavelinThrow"),
                        _ => Clip(enemy, "Attack", 12)
                    };
                    AssignSprites(anim.FindProperty("attackFrames"), attack);
                    AssignSprites(anim.FindProperty("hurtFrames"), Clip(enemy, "Hurt", 12));
                    AssignSprites(anim.FindProperty("deathFrames"), Clip(enemy, "Death", 12));
                    return;
                }

                Sprite[] guard = Clip(enemy, "Guard", 12);
                Sprite[] bash = Clip(enemy, "ShieldBash", 12, "Bash");
                Sprite[] stagger = Clip(enemy, "Stagger", 12, "Hurt");
                AssignSprites(anim.FindProperty("guardFrames"), guard);
                AssignSprites(anim.FindProperty("shieldBlockFrames"), guard);
                AssignSprites(anim.FindProperty("shieldBashFrames"), bash);
                AssignSprites(anim.FindProperty("attackFrames"), bash);
                AssignSprites(anim.FindProperty("hurtFrames"), stagger);
                AssignSprites(anim.FindProperty("staggerFrames"), stagger);
                AssignSprites(anim.FindProperty("spearTripleThrustFrames"), Clip(enemy, "SpearTripleThrust", 16, "TripleThrust"));
                AssignSprites(anim.FindProperty("overheadCleaveFrames"), Clip(enemy, "OverheadCleave", 16));
                AssignSprites(anim.FindProperty("imperialSweepFrames"), Clip(enemy, "TribalSweep", 16, "ImperialSweep", "FurySweep"));
                AssignSprites(anim.FindProperty("deathFrames"), Clip(enemy, "Death", 16));
            }
        }
    }
}
