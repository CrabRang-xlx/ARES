#nullable disable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Combat.AcreV2;
using EpochOfWar.Combat.Modular;
using EpochOfWar.Combat.OrleansV2;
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
    /// <summary>
    /// Idempotent builder & 7-screen 1080p GPU audit tool for Era 2 Stage 2:
    /// "1191 Acre Burning Keep & Harbor Ramparts" — Assets/Scenes/Era2_BurningKeep.unity.
    /// Distinct blazing Mediterranean twilight siege atmosphere: ember-ash FG curtain, fiery harbor reflection,
    /// scorched 2-tier siege towers, elevated timber hoarding galleries, two un-jumpable 7.5u chained drawbridges,
    /// Greek-fire mangonels, Crusader harbor galleys, and the Grand Warden of the Burning Keep Elite.
    /// </summary>
    public static class BurningKeepStageBuilderUtility
    {
        public const string StageId = "Era2_BurningKeep";
        private const string Source = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
        public const string Destination = "Assets/Scenes/Era2_BurningKeep.unity";
        private const string HeroEra2HiResDir = "Assets/Art/Era2/Hero/HiRes32";
        private const string StageArt = "Assets/Art/Era2/StageBurningKeep";
        private const string EnemyArt = "Assets/Art/Era2/Enemies/BurningKeep";
        private const string AlesiaArt = "Assets/Art/Era1/StageAlesia";
        private const string PropsAnim = "Assets/Art/Era1/PropsAnim/";
        private const string PixelArt = "Assets/Art/Era1/StageGate2/FX_Pixel_Particle.png";
        private const string GeneratedRoot = "Acre Burning Keep";
        private const float BankY = -2.89f;
        private const float GalleyWaterY = -2.92f; // Solid hull grounded at yFromBottom=0..1 -> kisses -2.90u fiery harbor reflection
        private const float HarborPilesWaterY = -3.05f;
        private const float DeckY = 3.25f;
        private const int GroundLayer = 10;
        private const int DeckLayer = 11;

        [MenuItem("EpochOfWar/Build & Wire Era 2 Stage 2 Acre Burning Keep")]
        public static void BuildAndWireBurningKeepStage()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogWarning("[BurningKeep] Save open scene changes before running the builder.");
                    return;
                }
            }

            ReimportBurningKeepArt();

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

            GameObject hero = Root("Hero_RomanSpear", "Hero_MedievalKnight");
            GameObject camera = Root("Main Camera");
            GameObject atmosphere = Root("Environment_Thermopylae", "Environment_BurningKeep");
            GameObject harborKillZone = Root("KillZone_AegeanAbyss", "KillZone_AcreHarbor");
            GameObject director = Root("BattlefieldStageDirector");
            GameObject canvas = Root("UI_HD_OverlayCanvas");
            Transform sky = atmosphere.transform.Find("Sky_SunsetOverscan") ?? atmosphere.transform.Find("BG_Sky_AcreInferno");
            Transform clouds = atmosphere.transform.Find("Sky_DriftingClouds") ?? atmosphere.transform.Find("BG_Acre_EmberClouds");

            Material lit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_QuantizedLitSprite.mat");
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_PixelUnlit.mat");
            if (!sky || !clouds || !lit || !unlit || !hero.TryGetComponent(out CombatHudController hud) ||
                !hero.TryGetComponent<HeroWeaponMovesetLibrary>(out _) || !hero.TryGetComponent<FervorSkillVfxBridge>(out _))
                throw new InvalidOperationException("[BurningKeep] Missing verified combat foundation in template scene.");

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

            atmosphere.name = "Environment_BurningKeep";
            sky.name = "BG_Sky_AcreInferno";
            clouds.name = "BG_Acre_EmberClouds";

            var layout = new StageLayout(new GameObject(GeneratedRoot).transform, hero.transform, lit, unlit);
            PrepareAcreSkyAndClouds(sky, clouds, layout);
            layout.BuildRoutes();
            layout.BuildEnemies();

            // Swap Hero visual & 4-weapon moveset library to Era 2 Medieval Siege Knight (HiRes32)
            hero.name = "Hero_MedievalKnight";
            WireEra2HeroMovesets(hero);
            WireEra2HeroDefaults(hero, hud);
            hero.transform.position = new Vector3(6f, 0.04f, hero.transform.position.z);
            hero.transform.localScale = new Vector3(1.12f, 1.12f, 1f);

            ConfigureInfernoGlobalLight(scene);
            ConfigureCamera(camera);
            ConfigureTelemetry(canvas, hud);
            ConfigureDirector(director, camera.GetComponent<Camera>(), sky, clouds, layout);

            harborKillZone.name = "KillZone_AcreHarbor";
            harborKillZone.transform.position = new Vector3(140f, layout.Stage.killZoneWorldY);
            harborKillZone.transform.localScale = Vector3.one;
            BoxCollider2D trigger = harborKillZone.GetComponent<BoxCollider2D>();
            trigger.offset = Vector2.zero;
            trigger.size = new Vector2(360f, 2f);
            trigger.isTrigger = true;
            if (!harborKillZone.TryGetComponent<KillZoneRespawnHandler>(out _))
                harborKillZone.AddComponent<KillZoneRespawnHandler>();

            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Could not save {Destination}.");

            var scenes = EditorBuildSettings.scenes.ToList();
            int existing = scenes.FindIndex(entry => entry.path == Destination);
            if (existing < 0)
                scenes.Add(new EditorBuildSettingsScene(Destination, true));
            else
                scenes[existing] = new EditorBuildSettingsScene(Destination, true);
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();

            Debug.Log($"[BurningKeep] Built {Destination} with 7 screens, Era 2 Medieval Knight 4-weapon rig, and {layout.EnemyCount} enemy spawns.");
        }

        [MenuItem("EpochOfWar/Capture Era 2 Burning Keep 7-Screen GPU Audit")]
        public static void CaptureBurningKeepAudit()
        {
            string outDir = Environment.GetEnvironmentVariable("BURNING_KEEP_AUDIT_OUT_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = @"C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c\qa_burning_keep";
            Directory.CreateDirectory(outDir);

            Scene scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            Camera cam = Camera.main;
            if (!cam)
                throw new InvalidOperationException("[BurningKeep] Missing Main Camera for audit capture.");
            var director = Object.FindAnyObjectByType<BattlefieldStageDirector>();
            GameObject hero = GameObject.Find("Hero_MedievalKnight") ?? GameObject.Find("Hero_RomanSpear");
            HeroAnimatorDriver driver = hero ? hero.GetComponent<HeroAnimatorDriver>() : null;
            SpriteRenderer heroSr = driver && driver.targetRenderer ? driver.targetRenderer : (hero ? hero.GetComponent<SpriteRenderer>() : null);
            Sprite originalHeroSprite = heroSr ? heroSr.sprite : null;
            var livingBackdrop = Object.FindAnyObjectByType<OrleansLivingBackdrop>();

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            (string file, float hx, float hy, float camX, float camY, string heroSheet, int heroFrame)[] shots =
            {
                ("live_keep_s1_portcullis_shrine.png", 12.0f, 0.04f, 20.0f, 3.35f, "CHAR_Hero_E2_OneHand_Idle_12f_Sheet.png", 0),
                ("live_keep_s2_siege_towers_hoarding.png", 44.0f, 0.04f, 48.0f, 4.60f, "CHAR_Hero_E2_Polearm_Idle_12f_Sheet.png", 0),
                ("live_keep_s3_west_harbor_breach.png", 76.0f, 7.64f, 82.0f, 10.60f, "CHAR_Hero_E2_Bow_RangedShot_12f_Sheet.png", 5),
                ("live_keep_s4_keep_bastion_mangonel.png", 122.0f, 10.24f, 128.0f, 14.20f, "CHAR_Hero_E2_Heavy_Idle_12f_Sheet.png", 0),
                ("live_keep_s5_siege_ramp_gallery.png", 180.5f, 19.44f, 184.0f, 20.45f, "CHAR_Hero_E2_Bow_RangedShot_12f_Sheet.png", 5),
                ("live_keep_s6_breached_keep_drawbridge.png", 206.0f, 14.14f, 206.0f, 17.00f, "CHAR_Hero_E2_Polearm_Idle_12f_Sheet.png", 2),
                ("live_keep_s7_inner_court_keep_warden.png", 220.0f, 13.54f, 224.0f, 16.50f, "CHAR_Hero_E2_OneHand_Idle_12f_Sheet.png", 0)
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

                cam.transform.position = initialCamPos;
                if (livingBackdrop)
                    livingBackdrop.SyncRainToCamera(initialCamPos, 0f);
                cam.Render();

                for (int shotIdx = 0; shotIdx < shots.Length; shotIdx++)
                {
                    var shot = shots[shotIdx];
                    if (hero)
                        hero.transform.position = new Vector3(shot.hx, shot.hy, hero.transform.position.z);
                    if (heroSr && !string.IsNullOrEmpty(shot.heroSheet))
                    {
                        Sprite[] frames = LoadSheet($"{HeroEra2HiResDir}/{shot.heroSheet}");
                        if (frames.Length > 0)
                            heroSr.sprite = frames[Mathf.Clamp(shot.heroFrame, 0, frames.Length - 1)];
                    }
                    cam.transform.position = new Vector3(shot.camX, shot.camY, cam.transform.position.z);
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
                    if (livingBackdrop)
                        livingBackdrop.SyncRainToCamera(cam.transform.position, shotIdx * 0.25f);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    tex.Apply();
                    string path = Path.Combine(outDir, shot.file);
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Debug.Log($"[BurningKeepAudit] Saved {shot.file} ({new FileInfo(path).Length} bytes)");
                }
            }
            finally
            {
                if (heroSr && originalHeroSprite)
                    heroSr.sprite = originalHeroSprite;
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static void ReimportBurningKeepArt()
        {
            string[] dirs = { EnemyArt, StageArt };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;

                foreach (string file in Directory.GetFiles(dir, "*_NormalMap.png"))
                    AssetDatabase.ImportAsset(file.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);

                foreach (string file in Directory.GetFiles(dir, "*.png").Where(f => !f.EndsWith("_NormalMap.png", StringComparison.Ordinal)))
                {
                    string assetPath = file.Replace('\\', '/');
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                    PixelArtAssetPostprocessor.EnsureSheetSliced(assetPath);
                    string normalPath = assetPath.Substring(0, assetPath.Length - 4) + "_NormalMap.png";
                    if (File.Exists(normalPath))
                        PixelArtAssetPostprocessor.TryBindSecondaryNormalMap(assetPath, normalPath);
                }
            }
        }

        private static void WireEra2HeroMovesets(GameObject heroGo)
        {
            var library = heroGo.GetComponent<HeroWeaponMovesetLibrary>() ?? heroGo.AddComponent<HeroWeaponMovesetLibrary>();
            var driver = heroGo.GetComponent<HeroAnimatorDriver>();

            Sprite[] LoadHero(string file)
            {
                string path = $"{HeroEra2HiResDir}/{file}";
                PixelArtAssetPostprocessor.EnsureSheetSliced(path);
                return LoadSheet(path);
            }

            Sprite[] oneHandIdle = LoadHero("CHAR_Hero_E2_OneHand_Idle_12f_Sheet.png");
            Sprite[] oneHandRun = LoadHero("CHAR_Hero_E2_OneHand_Run_12f_Sheet.png");
            Sprite[] oneHandJump = LoadHero("CHAR_Hero_E2_OneHand_Jump_12f_Sheet.png");
            Sprite[] oneHandDash = LoadHero("CHAR_Hero_E2_OneHand_DashAttack_12f_Sheet.png");
            Sprite[] oneHandJumpAtk = LoadHero("CHAR_Hero_E2_OneHand_JumpAttack_12f_Sheet.png");
            Sprite[] oneHandCombo = LoadHero("CHAR_Hero_E2_OneHand_Combo24_Sheet.png");

            Sprite[] polearmIdle = LoadHero("CHAR_Hero_E2_Polearm_Idle_12f_Sheet.png");
            Sprite[] polearmRun = LoadHero("CHAR_Hero_E2_Polearm_Run_12f_Sheet.png");
            Sprite[] polearmJump = LoadHero("CHAR_Hero_E2_Polearm_Jump_12f_Sheet.png");
            Sprite[] polearmDash = LoadHero("CHAR_Hero_E2_Polearm_DashAttack_12f_Sheet.png");
            Sprite[] polearmJumpAtk = LoadHero("CHAR_Hero_E2_Polearm_JumpAttack_12f_Sheet.png");
            Sprite[] polearmCombo = LoadHero("CHAR_Hero_E2_Polearm_Combo30_Sheet.png");

            Sprite[] heavyIdle = LoadHero("CHAR_Hero_E2_Heavy_Idle_12f_Sheet.png");
            Sprite[] heavyRun = LoadHero("CHAR_Hero_E2_Heavy_Run_12f_Sheet.png");
            Sprite[] heavyJump = LoadHero("CHAR_Hero_E2_Heavy_Jump_12f_Sheet.png");
            Sprite[] heavyDash = LoadHero("CHAR_Hero_E2_Heavy_DashAttack_12f_Sheet.png");
            Sprite[] heavyJumpAtk = LoadHero("CHAR_Hero_E2_Heavy_JumpAttack_12f_Sheet.png");
            Sprite[] heavyCombo = LoadHero("CHAR_Hero_E2_Heavy_Combo24_Sheet.png");

            Sprite[] bowRanged = LoadHero("CHAR_Hero_E2_Bow_RangedShot_12f_Sheet.png");
            Sprite[] bowWalkAim = LoadHero("HERO_E2_Bow_WalkAim_12f_Sheet.png");

            Sprite[] hurt = LoadHero("CHAR_Hero_E2_Common_Hurt_12f_Sheet.png");
            Sprite[] death = LoadHero("CHAR_Hero_E2_Common_Death_12f_Sheet.png");
            Sprite[] ignite = LoadHero("CHAR_Hero_E2_Common_Ignite_12f_Sheet.png");
            Sprite[] callVolley = LoadHero("CHAR_Hero_E2_Common_CallVolley_12f_Sheet.png");

            if (driver != null)
            {
                driver.pixelSnapVisual = true;
                if (oneHandIdle.Length > 0) driver.idleFrames = oneHandIdle;
                if (oneHandRun.Length > 0) driver.runFrames = oneHandRun;
                if (oneHandJump.Length > 0) driver.jumpFrames = oneHandJump;
                if (oneHandDash.Length > 0) driver.dashAttackFrames = oneHandDash;
                if (oneHandJumpAtk.Length > 0) driver.jumpAttackFrames = oneHandJumpAtk;
                if (oneHandCombo.Length > 0) driver.combo30Frames = oneHandCombo;
                if (bowRanged.Length > 0) driver.rangedShotFrames = bowRanged;
                if (bowWalkAim.Length > 0) driver.bowWalkAimFrames = bowWalkAim;
                if (hurt.Length > 0) driver.hurtFrames = hurt;
                if (death.Length > 0) driver.deathFrames = death;
                if (ignite.Length > 0) driver.igniteFrames = ignite;
                if (callVolley.Length > 0) driver.callVolleyFrames = callVolley;
                driver.movesetFps = 16f;
                driver.comboFps = 20f;
                if (oneHandIdle.Length > 0 && driver.targetRenderer)
                    driver.targetRenderer.sprite = oneHandIdle[0];
                EditorUtility.SetDirty(driver);
            }

            var sets = new List<WeaponAnimationSet>();
            if (oneHandIdle.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "OneHand",
                    idleFrames = oneHandIdle, runFrames = oneHandRun, jumpFrames = oneHandJump,
                    dashAttackFrames = oneHandDash, jumpAttackFrames = oneHandJumpAtk, comboFrames = oneHandCombo,
                    hurtFrames = hurt, deathFrames = death, igniteFrames = ignite,
                    movesetFps = 16f, comboFps = 20f
                });
            }
            if (polearmIdle.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "Polearm",
                    idleFrames = polearmIdle, runFrames = polearmRun, jumpFrames = polearmJump,
                    dashAttackFrames = polearmDash, jumpAttackFrames = polearmJumpAtk, comboFrames = polearmCombo,
                    hurtFrames = hurt, deathFrames = death, igniteFrames = ignite,
                    movesetFps = 16f, comboFps = 20f
                });
            }
            if (heavyIdle.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "Heavy",
                    idleFrames = heavyIdle, runFrames = heavyRun, jumpFrames = heavyJump,
                    dashAttackFrames = heavyDash, jumpAttackFrames = heavyJumpAtk, comboFrames = heavyCombo,
                    hurtFrames = hurt, deathFrames = death, igniteFrames = ignite,
                    movesetFps = 15f, comboFps = 18f
                });
            }
            if (bowRanged.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "BowCrossbow",
                    rangedShotFrames = bowRanged,
                    bowWalkAimFrames = bowWalkAim,
                    movesetFps = 18f
                });
            }

            var libSo = new SerializedObject(library);
            SerializedProperty arr = libSo.FindProperty("animationSets");
            arr.arraySize = sets.Count;
            for (int i = 0; i < sets.Count; i++)
            {
                SerializedProperty el = arr.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("motionFamily").stringValue = sets[i].motionFamily;
                AssignSprites(el.FindPropertyRelative("idleFrames"), sets[i].idleFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("runFrames"), sets[i].runFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("jumpFrames"), sets[i].jumpFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("dashAttackFrames"), sets[i].dashAttackFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("jumpAttackFrames"), sets[i].jumpAttackFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("comboFrames"), sets[i].comboFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("rangedShotFrames"), sets[i].rangedShotFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("bowWalkAimFrames"), sets[i].bowWalkAimFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("hurtFrames"), sets[i].hurtFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("deathFrames"), sets[i].deathFrames ?? Array.Empty<Sprite>());
                AssignSprites(el.FindPropertyRelative("igniteFrames"), sets[i].igniteFrames ?? Array.Empty<Sprite>());
                el.FindPropertyRelative("movesetFps").floatValue = sets[i].movesetFps;
                el.FindPropertyRelative("comboFps").floatValue = sets[i].comboFps;
            }
            libSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
        }

        private static void WireEra2HeroDefaults(GameObject heroGo, CombatHudController hud)
        {
            if (heroGo.TryGetComponent(out HeroVitalsAndFervor vitals))
            {
                var vSo = new SerializedObject(vitals);
                vSo.FindProperty("equippedMeleeWeaponId").stringValue = "wep_e2_longsword";
                vSo.FindProperty("equippedRangedWeaponId").stringValue = "wep_e2_arbalest";
                vSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(vitals);
            }

            Sprite[] allItemIcons = LoadSheet("Assets/Art/UI/WorldMap/UI_ItemIcons_Sheet.png");
            if (hud)
            {
                var hudSo = new SerializedObject(hud);
                if (allItemIcons.Length >= 4)
                    AssignSprites(hudSo.FindProperty("activeItemIcons"), allItemIcons.Take(4).ToArray());
                hudSo.FindProperty("iconLongsword").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_HUD_Icon_Longsword.png");
                hudSo.FindProperty("iconHalberd").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_HUD_Icon_Halberd.png");
                hudSo.FindProperty("iconWarhammer").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_HUD_Icon_Warhammer.png");
                hudSo.FindProperty("iconArbalest").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_HUD_Icon_Arbalest.png");
                hudSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hud);
            }
        }

        private static void PrepareAcreSkyAndClouds(Transform sky, Transform clouds, StageLayout layout)
        {
            Sprite infernoSky = layout.Art("BG_Sky_AcreV5_HarborDusk", "BG_Sky_AcreInferno").FirstOrDefault();
            var allSkySrs = sky.GetComponentsInChildren<SpriteRenderer>(true);
            Material skyMat = allSkySrs.Select(s => s.sharedMaterial).FirstOrDefault(m => m != null) ?? layout.Unlit;
            int skySortLayer = allSkySrs.Length > 0 ? allSkySrs[0].sortingLayerID : SortingLayer.NameToID("Sky");
            int skySortOrder = allSkySrs.Length > 0 ? allSkySrs[0].sortingOrder : -20;

            for (int i = sky.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(sky.GetChild(i).gameObject);
            if (sky.TryGetComponent(out SpriteRenderer existingRoot))
                Object.DestroyImmediate(existingRoot);

            if (infernoSky)
            {
                float spriteW = Mathf.Max(1f, infernoSky.bounds.size.x);
                float spriteH = Mathf.Max(1f, infernoSky.bounds.size.y);
                const float desiredBottom = -2.85f;
                const float desiredTop = 36.0f;
                float desiredH = desiredTop - desiredBottom;
                float scaleY = desiredH / spriteH;
                float pivotFracY = -infernoSky.bounds.min.y / spriteH;
                float pivotOffsetX = -infernoSky.bounds.center.x;
                sky.position = new Vector3(20f, desiredBottom + pivotFracY * desiredH, 0f);
                sky.localScale = Vector3.one;

                for (int i = -1; i <= 1; i++)
                {
                    var tileGo = new GameObject($"AcreInfernoSkyTile_{i + 1}");
                    tileGo.transform.SetParent(sky, false);
                    tileGo.transform.localPosition = new Vector3(i * spriteW + pivotOffsetX, 0f, 0f);
                    tileGo.transform.localScale = new Vector3(1f, scaleY, 1f);
                    var tileSr = tileGo.AddComponent<SpriteRenderer>();
                    tileSr.sprite = infernoSky;
                    tileSr.sharedMaterial = skyMat;
                    tileSr.sortingLayerID = skySortLayer;
                    tileSr.sortingOrder = skySortOrder;
                }
            }

            Sprite emberCloud = layout.Art("BG_Clouds_AcreV5_DuskSmoke", "BG_Acre_EmberClouds").FirstOrDefault();
            if (clouds && emberCloud)
            {
                SpriteRenderer source = clouds.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(sr => sr.sprite);
                Material cloudMat = source ? source.sharedMaterial : layout.Unlit;
                int sortLayer = source ? source.sortingLayerID : SortingLayer.NameToID("Sky");
                int sortOrder = source ? source.sortingOrder : -10;
                float cloudY = 10.6f;
                float tileW = emberCloud.bounds.size.x;
                if (!clouds.TryGetComponent(out DriftingCloudLayer drift))
                    drift = clouds.gameObject.AddComponent<DriftingCloudLayer>();
                drift.driftSpeedUnitsPerSec = 0.48f;
                drift.tileWidthUnits = tileW;
                drift.pixelsPerUnit = 16;

                for (int i = clouds.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(clouds.GetChild(i).gameObject);
                clouds.position = Vector3.zero;
                clouds.localScale = Vector3.one;
                int idx = 0;
                for (float cx = -80f; cx < 340f + tileW; cx += tileW)
                {
                    var tileGo = new GameObject("AcreEmberCloud_" + idx++);
                    tileGo.transform.SetParent(clouds, false);
                    tileGo.transform.position = new Vector3(cx - emberCloud.bounds.min.x, cloudY, 0f);
                    tileGo.transform.localScale = Vector3.one;
                    var sr = tileGo.AddComponent<SpriteRenderer>();
                    sr.sprite = emberCloud;
                    sr.sharedMaterial = cloudMat;
                    sr.sortingLayerID = sortLayer;
                    sr.sortingOrder = sortOrder;
                    sr.color = Color.white;
                }
            }
        }

        private static void ConfigureInfernoGlobalLight(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Light2D light in root.GetComponentsInChildren<Light2D>(true))
                {
                    if (light.lightType != Light2D.LightType.Global)
                        continue;

                    light.gameObject.name = "GlobalLight2D_AcreInferno";
                    light.color = new Color(0.95f, 0.78f, 0.68f, 1f);
                    light.intensity = 0.72f;
                    EditorUtility.SetDirty(light);
                }
            }
        }

        private static void ConfigureCamera(GameObject camera)
        {
            var rig = new SerializedObject(camera.GetComponent<PixelSafeCameraRig>());
            SerializedProperty min = rig.FindProperty("minCameraPos");
            SerializedProperty max = rig.FindProperty("maxCameraPos");
            min.vector2Value = new Vector2(20f, 3.35f);
            max.vector2Value = new Vector2(220f, 20.45f);
            rig.ApplyModifiedPropertiesWithoutUndo();
            Camera cam = camera.GetComponent<Camera>();
            if (cam)
            {
                cam.rect = new Rect(0f, 0f, 1f, 1f);
                EditorUtility.SetDirty(cam);
            }
            Vector3 pos = camera.transform.position;
            camera.transform.position = new Vector3(20f, 3.35f, pos.z);
        }

        private static void ConfigureTelemetry(GameObject canvas, CombatHudController hud)
        {
            Transform strip = canvas.transform.Find("Gate2Badge");
            if (!strip) return;
            Text copy = strip.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "TelemetryText");
            if (copy)
            {
                copy.text = "ERA 2 BURNING KEEP  |  A/D Move  Space Jump  S Drop  J/LMB Combo  Shift Dash  Tab Weapon\n" +
                    "RMB/U Arbalest  |  E Galley Volley (3-Wave)  |  Q Heal  R Enchant  C Linebreaker  V Edict  |  F Shrine  |  H Hide";
            }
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
            director.enableCatapultSalvos = false;
            director.catapultAnchors = Array.Empty<Transform>();
            director.catapultFireFrames = Array.Empty<Sprite>();
            director.catapultBoulderFrames = Array.Empty<Sprite>();
            director.flickeringBraziers = layout.Fires.ToArray();
            director.parallaxLayers = new[]
            {
                Parallax("Sky", sky, 0.02f, 0.0f),
                Parallax("Clouds", clouds, 0.06f, 0.34f),
                Parallax("BG3", layout.LivingBackdrop(camera), 0.14f, 0.34f),
                Parallax("BG2", layout.Backdrop("BG2_AcreLayer", "BG2_AcreV5_LimestoneSeawall", "BG2"), 0.35f, 0.50f)
            };
            EditorUtility.SetDirty(director);

            if (!go.TryGetComponent(out AlesiaRampartVolleyRelay relay))
                relay = go.AddComponent<AlesiaRampartVolleyRelay>();
            var settings = new SerializedObject(relay);
            AssignSprites(settings.FindProperty("fireArrowFrames"), LoadSheet(PropsAnim + "VFX_FireArrow_16f_Sheet.png"));
            AssignSprites(settings.FindProperty("trenchArcherFrames"), Array.Empty<Sprite>());
            AssignTransforms(settings.FindProperty("trenchArcherSquads"), layout.BuildAcreHarborTheater());
            settings.FindProperty("arrowMaterial").objectReferenceValue = layout.Unlit;
            settings.ApplyModifiedPropertiesWithoutUndo();

            if (!go.TryGetComponent(out AcreV2EffectDirector fxDirector))
                fxDirector = go.AddComponent<AcreV2EffectDirector>();
            Sprite[] blastFrames = LoadSheet("Assets/Art/Era2/StageOrleans/VFX_OrleansV2_PowderBlast_12f_Sheet.png");
            fxDirector.Configure(blastFrames, layout.Unlit);
            EditorUtility.SetDirty(fxDirector);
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
            .OrderBy(s => s.name, StringComparer.Ordinal).ToArray();

        private static void AssignSprites(SerializedProperty property, Sprite[] sprites)
        {
            if (property == null) return;
            property.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static void AssignTransforms(SerializedProperty property, IReadOnlyList<Transform> transforms)
        {
            if (property == null) return;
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
            // All 4 limestone seawall spans are exact 10.0u multiples (zero mid-arch cuts!) with 2 un-jumpable 7.5u breaches
            private const float WestBreachLeft = 90.0f;
            private const float WestBreachRight = 97.5f;
            private const float MidBreachLeft = 107.5f;
            private const float MidBreachRight = 115.0f;
            private const float EastBreachLeft = 225.0f;
            private const float EastBreachRight = 232.5f;

            private const string Road = "TILE_AcreV2_LimestoneCliff";
            private const string Bastion = "TILE_AcreV2_LimestoneCliff";
            private const string Hoarding = "PROP_Acre_TimberHoarding";
            private const string Piles = "PROP_Acre_HarborPiles";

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

                foreach (string folder in new[] { StageArt, EnemyArt, AlesiaArt })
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

                Debug.LogWarning($"[BurningKeep] Missing or unsliced art: {names[0]}.png.");
                artCache[names[0]] = Array.Empty<Sprite>();
                return artCache[names[0]];
            }

            public void BuildRoutes()
            {
                Transform terrain = Place(root, "Terrain");
                // === 1191 Acre V2 Rework (L13/L15): Exact 10u Modular Bridges + BridgePierCaps + 9-Slice CorbelLedges (Thin/One-Way!) ===
                // Every sequential climb step <= 2.4u (Hero H_max = 4.25u) with ZERO 2.0u overhanging head-bonk walls!
                Ground(terrain, Road, "S1-Dock", -6.0f, 14.0f, 0.0f);        // 20u = 2x10u exact arch module
                Ground(terrain, Road, "S1-Pier", 14.0f, 34.0f, 0.0f);        // 20u = 2x10u exact arch module
                PierCap(terrain, "S1-Pier_EastCap", 34.0f, 0.0f);
                PierCap(terrain, "S2-A2_WestCap", 38.0f, 0.0f);
                Ground(terrain, Road, "S2-A2", 38.0f, 48.0f, 0.0f);          // 10u = 1x10u exact arch module (4.0u forgiving gap!)
                PierCap(terrain, "S2-A2_EastCap", 48.0f, 0.0f);

                // S2-S3 Smooth Corbeled Limestone Ascent + Optional Heat-Plume Reward Ledge (Δh=5.1u > H_max=4.25u!)
                CorbelLedge(terrain, "S2-PlumeCache", 40.2f, 45.2f, 5.1f, oneWay: true);
                CorbelLedge(terrain, "S2-Step1", 47.5f, 54.5f, 2.4f, oneWay: true);
                CorbelLedge(terrain, "S2-A3",    52.5f, 60.5f, 4.8f, oneWay: true);
                CorbelLedge(terrain, "S2-B1",    44.5f, 52.5f, 6.8f, oneWay: true);
                CorbelLedge(terrain, "S3-A",     53.5f, 68.0f, 7.6f, oneWay: true);
                CorbelLedge(terrain, "S3-B",     70.0f, 108.0f, 7.6f, oneWay: false);

                // S4 Vertical Pendulum Fire-Cage Shaft (S4-L2 solid for safe Ares Shrine, zero overlap with S4-L1!)
                CorbelLedge(terrain, "S4-F0",    108.0f, 118.0f, 7.6f, oneWay: false);
                CorbelLedge(terrain, "S4-L1",    117.5f, 125.0f, 10.0f, oneWay: true);
                CorbelLedge(terrain, "S4-L2",    125.5f, 134.5f, 12.4f, oneWay: false);
                CorbelLedge(terrain, "S4-L3",    133.5f, 142.5f, 14.8f, oneWay: true);
                CorbelLedge(terrain, "S4-L4",    141.5f, 150.5f, 17.2f, oneWay: true);

                // S5 High Gallery (y=19.4) -> Genuine un-jumpable 11.5u Drawbridge Chasm (186.5..198.0 > D_max=9.80u!)
                CorbelLedge(terrain, "S5-F1",    151.0f, 166.0f, 19.4f, oneWay: false);
                CorbelLedge(terrain, "S5-H1",    168.5f, 176.0f, 21.0f, oneWay: true);
                CorbelLedge(terrain, "S5-F2",    176.5f, 186.5f, 19.4f, oneWay: false);
                CorbelLedge(terrain, "S6-D6",    202.5f, 214.0f, 14.0f, oneWay: false);
                CorbelLedge(terrain, "S7-Court", 214.0f, 246.0f, 13.5f, oneWay: false);

                Box(Place(terrain, "Right Boundary Wall", 240.25f, 18.0f), GroundLayer, new Vector2(0.5f, 18f));
                Box(Place(terrain, "Western Boundary", 0.5f, 6.0f), GroundLayer, new Vector2(0.5f, 18f));
                Place(root, Stage.bottomBandType, 0f, Stage.waterLineWorldY);

                // Narrow dark shoreline strip ONLY sealing the y=-2.85..-3.55 arch gap while keeping harbor water reflection 100% unobstructed!
                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (px)
                {
                    float pxFillX = px.bounds.size.x * 0.75f;
                    float pxFillY = px.bounds.size.y * 0.75f;
                    Transform seaBack = Place(terrain, "AcreHarborShadowBacking", 120f, -3.15f);
                    var seaSr = Renderer(seaBack, px, Unlit, "PlayBack", -2);
                    seaSr.color = new Color32(28, 20, 24, 255);
                    seaBack.localScale = new Vector3(520f / pxFillX, 0.90f / pxFillY, 1f);
                }

                // S1: Outer Harbor Burning Pier + New Approved V5 Harbor Landmarks
                Transform s1 = screens[0];
                Transform westGate = Prop(s1, "PROP_AcreV2_SeaWallGate", 5.5f, 0f);
                FireLightOnly(westGate, -1.5f, 2.3f, 2.8f, 6.8f);
                FireLightOnly(westGate, 1.5f, 2.3f, 2.8f, 6.8f);
                Shrine(s1, "ShrineAres_Acre_S1", 8.5f, 0f);
                Prop(s1, "PROP_AcreV2_HarborWinchCapstan", 13.0f, 0f);
                Quiver(s1, 1, 16.5f, 0f);
                Prop(s1, "PROP_AcreV2_CrusaderPaviseRack", 20.0f, 0f);
                AnimatedBonfire(Prop(s1, "LM_AcreV2_PitchVat", 27.5f, 0f), 2.05f, 1.0f, 3.0f, 7.0f, 0.2f, -1);

                // S2: Sea-Cliff Z-Climb + Unobstructed Burning Vent Heat Plume (+1.8u Updraft -> unlocks S2-PlumeCache Quiver!)
                Transform s2 = screens[1];
                Prop(s2, "PROP_AcreV2_SeaBeaconTower", 38.6f, 0f);
                Transform plumeVat = Prop(s2, "LM_AcreV2_PitchVat", 46.2f, 0f);
                AnimatedBonfire(plumeVat, 2.05f, 1.0f, 3.2f, 7.2f, 0.4f, -1);
                Transform plume = Place(s2, "AcreHeatPlume_S2", 46.2f, 2.0f);
                BoxCollider2D plumeCol = Box(plume, GroundLayer, new Vector2(2.6f, 4.0f));
                plumeCol.isTrigger = true;
                plume.gameObject.AddComponent<AcreHeatPlume>().Configure(1.80f);
                Sprite[] plumeFrames = Art("VFX_AcreV2_HeatPlume_12f_Sheet");
                if (plumeFrames.Length > 0)
                {
                    Transform pVis = Place(plume, "HeatPlumeEmbers_12f", 46.2f, 0.45f);
                    var pLoop = pVis.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                    pLoop.targetRenderer = Renderer(pVis, plumeFrames[0], Unlit, "Play", 4);
                    pLoop.frames = plumeFrames;
                    pLoop.framesPerSecond = 12f;
                }
                Quiver(s2, 6, 42.5f, 5.1f);
                Quiver(s2, 2, 65.5f, 7.6f);

                // S3: Cliff Battery + M3 Sea-Fire Bucket Chain (anchored to real timber crane jib with pixel-art iron chain!)
                Transform s3 = screens[2];
                Transform bucketRoot = Place(s3, "AcreSeaFireBucketChain_S3", 69.0f, 13.6f);
                Prop(s3, "PROP_AcreV2_CliffHoistCrane", 67.2f, 7.6f);
                Sprite timberTile = Art("TILE_AcreV2_CharredScaffold").FirstOrDefault();
                if (timberTile)
                {
                    Transform craneJib = Place(s3, "S3_BucketCraneJib", 68.1f, 16.05f);
                    SpriteRenderer jibSr = Renderer(craneJib, timberTile, lit, "PlayBack", 4);
                    jibSr.drawMode = SpriteDrawMode.Sliced;
                    jibSr.size = new Vector2(4.2f, timberTile.bounds.size.y);
                }
                Transform bucketVis = Place(bucketRoot, "HangingGreekFireCask", 69.0f, 12.2f);
                Renderer(bucketVis, Art("LM_AcreV2_PitchVat").FirstOrDefault(), lit, "Play", 5);
                GameObject chainVis = Place(bucketRoot, "BucketChainLink", 69.0f, 14.3f).gameObject;
                Sprite chainArt = Art("PROP_Acre_Drawbridge_Chain").FirstOrDefault();
                if (chainArt)
                {
                    SpriteRenderer chainSr = Renderer(chainVis.transform, chainArt, lit, "PlayBack", 4);
                    chainSr.drawMode = SpriteDrawMode.Tiled;
                    chainSr.size = new Vector2(chainArt.bounds.size.x, 3.6f);
                }
                BoxCollider2D pinCol = Box(bucketRoot, LayerMask.NameToLayer("Enemy"), new Vector2(2.2f, 4.4f));
                pinCol.isTrigger = true;
                bucketRoot.gameObject.AddComponent<AcreSeaFireBucketChain>().Configure(bucketVis, chainVis, -1.35f, 0.10f);
                Prop(s3, "PROP_AcreV2_HarborArchRuin", 76.5f, 7.6f);
                AnimatedBonfire(Prop(s3, "LM_AcreV2_PitchVat", 82.0f, 7.6f), 2.05f, 1.0f, 3.0f, 7.0f, 0.8f, -1);
                Prop(s3, "PROP_AcreV2_CrusaderPaviseRack", 91.5f, 7.6f);
                Prop(s3, "PROP_AcreV2_CliffHoistCrane", 96.5f, 7.6f);
                Shrine(s3, "ShrineAres_Acre_S3B", 72.5f, 7.6f);

                // S4: Vertical Pendulum Fire-Cage Shaft (beam raised to y=22.8 & right cage lowered to 16.4 so pulleys clear beam!)
                Transform s4 = screens[3];
                Shrine(s4, "ShrineAres_Acre_S4", 129.0f, 12.4f);
                AnimatedBonfire(Prop(s4, "LM_AcreV2_PitchVat", 133.4f, 12.4f), 2.05f, 1.0f, 3.0f, 7.0f, 1.4f, -1);
                Quiver(s4, 3, 110.5f, 7.6f);
                Prop(s4, "PROP_AcreV2_CliffHoistCrane", 111.0f, 7.6f);
                Prop(s4, "PROP_AcreV2_CliffHoistCrane", 120.0f, 10.0f);
                Prop(s4, "PROP_AcreV2_CliffHoistCrane", 136.0f, 14.8f);
                s4CageChains = AddOverheadBeamAndChains(s4, "S4_CageGantryBeam", 109.0f, 141.5f, 22.8f, 7.6f, 14.8f,
                    new[] { (114.0f, 10.5f), (123.0f, 12.9f), (139.0f, 16.4f) });

                // S5: High-Altitude Gallery + Charred One-Way Plank + Shattered Ballista + Grounded Gatehouse + Un-Jumpable 11.5u Slam Drawbridge
                Transform s5 = screens[4];
                Shrine(s5, "ShrineAres_Acre_S5", 152.5f, 19.4f);
                Prop(s5, "PROP_AcreV2_ShatteredBallista", 172.0f, 21.0f);
                AnimatedBonfire(Prop(s5, "LM_AcreV2_PitchVat", 164.0f, 19.4f), 2.05f, 1.0f, 3.0f, 7.0f, 2.1f, -1);
                Quiver(s5, 4, 178.5f, 19.4f);
                CharredOneWayPlank(s5, "S5-OW1", 176.0f, 178.5f, 21.0f);
                Prop(s5, "PROP_AcreV2_SeaWallGate", 181.8f, 19.4f);
                BuildSlamDrawbridge(s5, "AcreSlamDrawbridge_S5", 186.5f, 198.0f, 19.4f);

                // S6: Cascading Charred One-Way Drop Planks (5 zigzagging planks + S5-OW1 = 6 total, crisp clearance to S6-D6!)
                Transform s6 = screens[5];
                CharredOneWayPlank(s6, "S6-D1", 197.5f, 200.8f, 19.4f);
                CharredOneWayPlank(s6, "S6-D2", 199.1f, 202.2f, 18.1f);
                CharredOneWayPlank(s6, "S6-D3", 197.4f, 200.6f, 16.8f);
                CharredOneWayPlank(s6, "S6-D4", 199.0f, 202.1f, 15.6f);
                CharredOneWayPlank(s6, "S6-D5", 198.2f, 201.6f, 14.4f);
                Prop(s6, "PROP_AcreV2_ShatteredBallista", 206.0f, 14.0f);
                Prop(s6, "PROP_AcreV2_HarborArchRuin", 209.0f, 14.0f);
                Shrine(s6, "ShrineAres_Acre_S6", 212.0f, 14.0f);
                Quiver(s6, 5, 204.2f, 14.0f);

                // S7: Inner Keep Fire-Court (beam at y=23.4 & cages at y=16.8 so all 3 pulleys hang cleanly below timber beam!)
                Transform s7 = screens[6];
                Prop(s7, "PROP_AcreV2_CliffHoistCrane", 215.5f, 13.5f);
                Prop(s7, "PROP_AcreV2_SeaBeaconTower", 221.5f, 13.5f);
                Transform eastGate = Prop(s7, "PROP_AcreV2_SeaWallGate", 236.5f, 13.5f);
                FireLightOnly(eastGate, -1.6f, 2.3f, 2.8f, 6.8f);
                FireLightOnly(eastGate, 1.6f, 2.3f, 2.8f, 6.8f);
                AnimatedBonfire(Prop(s7, "LM_AcreV2_PitchVat", 228.0f, 13.5f), 2.05f, 1.1f, 3.6f, 8.2f, 0.5f, -1);
                s7CageChains = AddOverheadBeamAndChains(s7, "S7_WardenGantryBeam", 215.5f, 238.5f, 23.4f, 13.5f, 13.5f,
                    new[] { (219.0f, 16.8f), (228.0f, 16.8f), (237.0f, 16.8f) });
            }

            private void PierCap(Transform parent, string name, float x, float y)
            {
                Sprite cap = Art("PROP_AcreV2_BridgePierCap").FirstOrDefault();
                if (!cap) return;
                Transform tf = Place(parent, name, x, y);
                Renderer(tf, cap, lit, "Play", 2);
            }

            private void CorbelLedge(Transform parent, string name, float left, float right, float y, bool oneWay)
            {
                float width = right - left;
                Transform strip = Place(parent, name, (left + right) * 0.5f, y);
                float colH = oneWay ? 0.24f : 0.42f;
                BoxCollider2D collider = Box(strip, GroundLayer, new Vector2(width, colH));
                collider.offset = new Vector2(0f, -colH * 0.5f);
                if (oneWay)
                {
                    collider.usedByEffector = true;
                    var eff = strip.gameObject.AddComponent<PlatformEffector2D>();
                    eff.useOneWay = true;
                    eff.useOneWayGrouping = true;
                    eff.surfaceArc = 120f;
                    eff.useSideFriction = false;
                    eff.useSideBounce = false;
                }
                Sprite sprite = Art("TILE_AcreV2_CorbelLedge").FirstOrDefault();
                if (!sprite) return;
                SpriteRenderer sr = Renderer(strip, sprite, lit, "Play", 1);
                // Tiled + Continuous preserves 9-slice left/right stone corbel end-caps while tiling center masonry crisply (zero stretching!)
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.tileMode = SpriteTileMode.Continuous;
                sr.size = new Vector2(width, sprite.bounds.size.y);
            }

            private Transform[] s4CageChains = Array.Empty<Transform>();
            private Transform[] s7CageChains = Array.Empty<Transform>();

            private Transform[] AddOverheadBeamAndChains(Transform parent, string name, float leftX, float rightX, float beamY,
                float leftDeckY, float rightDeckY, (float cx, float cageY)[] drops)
            {
                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (!px) return Array.Empty<Transform>();
                float fillX = px.bounds.size.x * 0.75f;
                float fillY = px.bounds.size.y * 0.75f;
                float span = rightX - leftX + 0.6f;

                // Use crisp pixel-art timber plank sprite for uniform overhead gantry beam (zero flat-brown step seams!)
                Transform beam = Place(parent, name, (leftX + rightX) * 0.5f, beamY + 0.25f);
                Sprite timberTile = Art("TILE_AcreV2_CharredScaffold").FirstOrDefault();
                if (timberTile)
                {
                    var bSr = Renderer(beam, timberTile, lit, "PlayBack", 3);
                    bSr.drawMode = SpriteDrawMode.Tiled;
                    bSr.tileMode = SpriteTileMode.Continuous;
                    bSr.size = new Vector2(span, timberTile.bounds.size.y);
                }
                else
                {
                    var bSr = Renderer(beam, px, lit, "PlayBack", 3);
                    bSr.color = new Color32(62, 46, 38, 255);
                    beam.localScale = new Vector3(span / fillX, 0.65f / fillY, 1f);
                }

                // Vertical support stanchions strictly behind gatehouse masonry (PlayBack:-2) & grounded squarely onto deck!
                foreach (var (sx, deckY) in new[] { (leftX, leftDeckY), (rightX, rightDeckY) })
                {
                    float topY = beamY;
                    float h = Mathf.Max(1.0f, topY - deckY);
                    Transform post = Place(parent, name + "_Post", sx, deckY + h * 0.5f);
                    var pSr = Renderer(post, px, lit, "PlayBack", -2);
                    pSr.color = new Color32(48, 36, 30, 255);
                    post.localScale = new Vector3(0.42f / fillX, h / fillY, 1f);
                }

                // Iron suspension chains dropping cleanly from beneath beamY straight down into each FireCage!
                var chains = new Transform[drops.Length];
                for (int i = 0; i < drops.Length; i++)
                {
                    float topY = beamY - 0.15f;
                    float botY = drops[i].cageY + 2.2f;
                    float h = Mathf.Max(0.8f, topY - botY);
                    Transform ch = Place(parent, $"{name}_Chain_{i + 1}", drops[i].cx, botY + h * 0.5f);
                    var cSr = Renderer(ch, px, lit, "PlayBack", 2);
                    cSr.color = new Color32(48, 52, 62, 255);
                    ch.localScale = new Vector3(0.20f / fillX, h / fillY, 1f);
                    chains[i] = ch;
                }
                return chains;
            }

            private void CharredOneWayPlank(Transform parent, string name, float left, float right, float y)
            {
                float width = right - left;
                Transform deck = Place(parent, name, (left + right) * 0.5f, y);
                BoxCollider2D box = Box(deck, GroundLayer, new Vector2(width, 0.24f));
                box.offset = new Vector2(0f, -0.12f);
                box.usedByEffector = true;
                var effector = deck.gameObject.AddComponent<PlatformEffector2D>();
                effector.useOneWay = true;
                effector.useOneWayGrouping = true;
                effector.surfaceArc = 120f;
                effector.useSideFriction = false;
                effector.useSideBounce = false;
                Sprite tile = Art("TILE_AcreV2_CharredScaffold").FirstOrDefault();
                Transform vis = Place(deck, "PlankVisual", (left + right) * 0.5f, y);
                vis.localPosition = Vector3.zero;
                SpriteRenderer sr = Renderer(vis, tile, lit, "Play", 2);
                if (tile)
                {
                    sr.drawMode = SpriteDrawMode.Sliced;
                    sr.size = new Vector2(width, tile.bounds.size.y);
                }
                deck.gameObject.AddComponent<AcreCharredDropPlank>().Configure(box, sr, 0.60f, 6.0f);
            }

            private void BuildSlamDrawbridge(Transform parent, string name, float hingeX, float rightX, float y)
            {
                float span = rightX - hingeX;
                Transform bridgeRoot = Place(parent, name, hingeX, y);
                Transform pivot = new GameObject("BridgePivot").transform;
                pivot.SetParent(bridgeRoot, false);
                pivot.localPosition = Vector3.zero;

                Transform leaf = new GameObject("BridgeLeaf").transform;
                leaf.SetParent(pivot, false);
                leaf.localPosition = new Vector3(span * 0.5f, 0f, 0f);
                Sprite tile = Art("PROP_Acre_Drawbridge_Leaf").FirstOrDefault() ?? Art("TILE_AcreV2_CharredScaffold").FirstOrDefault();
                SpriteRenderer sr = Renderer(leaf, tile, lit, "Play", 3);
                if (tile)
                {
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(span, tile.bounds.size.y);
                }
                Transform deckObj = Place(bridgeRoot, "BridgeDeckCollider", hingeX + span * 0.5f, y);
                BoxCollider2D deckCol = Box(deckObj, GroundLayer, new Vector2(span, 0.45f));
                deckCol.offset = new Vector2(0f, -0.225f);
                deckCol.enabled = false;

                // Raised solid barrier blocks crossing until the approach-side chain latch is severed by melee or crossbow!
                Transform barrierObj = Place(bridgeRoot, "RaisedDrawbridgeBarrier", hingeX + 0.45f, y + 2.6f);
                BoxCollider2D barrierCol = Box(barrierObj, GroundLayer, new Vector2(0.7f, 5.2f));
                barrierCol.enabled = true;

                // Pixel-art iron pulley & drawbridge chain anchor on the approach side (zero flat yellow debug box!)
                GameObject chainVis = Place(bridgeRoot, "DrawbridgeChainAnchor", hingeX - 0.15f, y + 2.0f).gameObject;
                Sprite pulleyArt = Art("PROP_Acre_Drawbridge_Pulley").FirstOrDefault();
                Sprite chainArt = Art("PROP_Acre_Drawbridge_Chain").FirstOrDefault();
                if (pulleyArt)
                {
                    Renderer(chainVis.transform, pulleyArt, lit, "PlayFront", 6);
                }
                if (chainArt)
                {
                    Transform chainLink = Place(chainVis.transform, "DrawbridgeChainLink", hingeX - 0.15f, y + 3.1f);
                    chainLink.localPosition = new Vector3(0f, 0.9f, 0f);
                    SpriteRenderer csr = Renderer(chainLink, chainArt, lit, "PlayFront", 5);
                    csr.drawMode = SpriteDrawMode.Tiled;
                    csr.size = new Vector2(chainArt.bounds.size.x, 2.2f);
                }
                BoxCollider2D latchCol = Box(bridgeRoot, LayerMask.NameToLayer("Enemy"), new Vector2(2.4f, 3.2f));
                latchCol.offset = new Vector2(0.15f, 1.8f);
                latchCol.isTrigger = true;
                bridgeRoot.gameObject.AddComponent<AcreSlamDrawbridge>().Configure(pivot, deckCol, chainVis, 0.40f, barrierCol);
            }

            public Transform Backdrop(string label, string art, string sortingLayer)
            {
                Transform layer = Place(root, label, 0f, BankY);
                Sprite sprite = Art(art).FirstOrDefault();
                if (!sprite) return layer;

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
                Transform layer = Backdrop("BG3_AcreLayer", "BG3_AcreV5_BurningHarborVista", "BG3");
                Sprite[] smokeFrames = Art("VFX_BG_OppidumSmoke_12f_Sheet");
                Sprite pixel = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                var smokeAnchors = new List<Transform>();
                var launchPairs = new List<Vector2>();

                foreach (Transform tile in layer)
                {
                    Sprite sprite = tile.GetComponent<SpriteRenderer>().sprite;
                    if (!sprite) continue;
                    Vector2 AtPixel(float x, float yFromBottom) => (Vector2)tile.position +
                        (new Vector2(x, yFromBottom) - sprite.pivot) / sprite.pixelsPerUnit;

                    foreach (Vector2 firePos in new[] { AtPixel(170f, 132f), AtPixel(360f, 122f), AtPixel(520f, 118f) })
                    {
                        Transform smoke = Place(tile, "Acre Citadel Smoke", firePos.x, firePos.y);
                        smoke.localScale = Vector3.one * 0.38f;
                        Renderer(smoke, smokeFrames.FirstOrDefault(), Unlit, "BG3", 2).color = new Color(0.54f, 0.42f, 0.40f, 0.58f);
                        smokeAnchors.Add(smoke);
                    }

                    launchPairs.Add(layer.InverseTransformPoint(AtPixel(450f, 95f)));
                    launchPairs.Add(layer.InverseTransformPoint(AtPixel(200f, 138f)));
                }

                var living = layer.gameObject.AddComponent<OrleansLivingBackdrop>();
                var settings = new SerializedObject(living);
                AssignSprites(settings.FindProperty("smokeFrames"), smokeFrames);
                AssignSprites(settings.FindProperty("fireBoulderFrames"), Art("VFX_Acre_GreekFirePot_8f_Sheet"));
                AssignSprites(settings.FindProperty("rainCurtainFrames"), Art("VFX_Acre_EmberAsh_12f_Sheet"));
                settings.FindProperty("pixelSprite").objectReferenceValue = pixel;
                settings.FindProperty("unlitMaterial").objectReferenceValue = Unlit;
                settings.FindProperty("trackedCamera").objectReferenceValue = camera;
                settings.FindProperty("weatherTint").colorValue = new Color(1f, 0.90f, 0.72f, 0.72f);
                settings.FindProperty("weatherFps").floatValue = 12f;
                AssignTransforms(settings.FindProperty("smokeAnchors"), smokeAnchors);
                AssignTransforms(settings.FindProperty("fireGlowAnchors"), Array.Empty<Transform>());
                SerializedProperty pairs = settings.FindProperty("distantSiegeLaunchPairs");
                pairs.arraySize = launchPairs.Count;
                for (int i = 0; i < launchPairs.Count; i++)
                    pairs.GetArrayElementAtIndex(i).vector2Value = launchPairs[i];
                settings.ApplyModifiedPropertiesWithoutUndo();
                living.SyncRainToCamera(new Vector3(20f, 3.35f, 0f), 0f);
                return layer;
            }

            public Transform[] BuildAcreHarborTheater()
            {
                // ZERO 6-ship row! Only 2 distant landing boats sailing cleanly in open harbor water + 1 shipwreck + 6 sea-fire wall segments
                Transform theaterRoot = Place(root, "AcreHarborTheaterV2");
                Sprite[] boatFrames = Art("VFX_Acre_HarborGalley_12f_Sheet");
                var boats = new Transform[2];
                float[] boatXs = { 66.5f, 78.5f };
                for (int i = 0; i < 2; i++)
                {
                    Transform b = Place(theaterRoot, $"Acre_LandingBoat_{i + 1}", boatXs[i], -1.22f);
                    b.localScale = new Vector3(0.72f, 0.72f, 1f);
                    var bLoop = b.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                    bLoop.targetRenderer = Renderer(b, boatFrames.FirstOrDefault(), Unlit, "PlayBack", 2);
                    bLoop.frames = boatFrames;
                    bLoop.framesPerSecond = 8f;
                    bLoop.initialPhaseOffset = i * 2.4f;
                    boats[i] = b;
                }
                Transform wreck = Place(theaterRoot, "Acre_ShipwreckHulk", 92.0f, -1.28f);
                wreck.localScale = new Vector3(0.70f, 0.70f, 1f);
                Renderer(wreck, boatFrames.FirstOrDefault(), Unlit, "PlayBack", 1).color = new Color(0.55f, 0.45f, 0.42f, 1f);

                Sprite[] flameFrames = LoadSheet(PropsAnim + "VFX_BrazierFire_16f_Sheet.png");
                var fireSegs = new GameObject[6];
                for (int i = 0; i < 6; i++)
                {
                    Transform seg = Place(theaterRoot, $"SeaFireWallSeg_{i + 1}", 60f + i * 4.8f, -1.35f);
                    var loop = seg.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                    loop.targetRenderer = Renderer(seg, flameFrames.FirstOrDefault(), Unlit, "PlayBack", 4);
                    loop.frames = flameFrames;
                    loop.framesPerSecond = 12f;
                    seg.gameObject.SetActive(false);
                    fireSegs[i] = seg.gameObject;
                }
                var theater = theaterRoot.gameObject.AddComponent<AcreHarborTheaterDirector>();
                theater.Configure(boats, fireSegs, 8.0f, 3.2f);
                return boats;
            }

            public void BuildEnemies()
            {
                // S1: Flaming pitch barrel pusher tutorial
                SpawnModular(1, "enm_e2_acre_barrel_roller", AcreV2EnemyArchetype.BarrelRoller, 0.04f, 24.5f);

                // S2-S3: BarrelRoller spaced west of HeatPlume (46.2) so burning vent & embers remain 100% clear!
                SpawnModular(2, "enm_e2_acre_barrel_roller", AcreV2EnemyArchetype.BarrelRoller, 0.04f, 42.2f);
                SpawnModular(3, "enm_e2_acre_cliff_assassin", AcreV2EnemyArchetype.CliffAssassin, 7.64f, 75.0f);
                SpawnModular(3, "enm_e2_acre_siphon_crew", AcreV2EnemyArchetype.SiphonCrew, 7.64f, 86.0f);
                SpawnModular(3, "enm_e2_acre_barrel_roller", AcreV2EnemyArchetype.BarrelRoller, 7.64f, 100.5f);

                // S4: Vertical crane shaft — 3 pendulum FireCages anchored cleanly beneath y=22.8 beam + enemies underneath!
                SpawnModular(4, "enm_e2_acre_cliff_assassin", AcreV2EnemyArchetype.CliffAssassin, 7.64f, 114.2f);
                SpawnModular(4, "enm_e2_acre_barrel_roller", AcreV2EnemyArchetype.BarrelRoller, 10.04f, 122.8f);
                SpawnModular(4, "enm_e2_acre_fire_cage", AcreV2EnemyArchetype.FireCage, 10.5f, 114.0f, ampDeg: 12f, phaseSec: 0f, chainLen: 12.3f, landY: 7.6f, chainVis: s4CageChains.Length > 0 ? s4CageChains[0] : null);
                SpawnModular(4, "enm_e2_acre_fire_cage", AcreV2EnemyArchetype.FireCage, 12.9f, 123.0f, ampDeg: 12f, phaseSec: 0.73f, chainLen: 9.9f, landY: 10.0f, chainVis: s4CageChains.Length > 1 ? s4CageChains[1] : null);
                SpawnModular(4, "enm_e2_acre_fire_cage", AcreV2EnemyArchetype.FireCage, 16.4f, 139.0f, ampDeg: 15f, phaseSec: 1.46f, chainLen: 6.4f, landY: 14.8f, chainVis: s4CageChains.Length > 2 ? s4CageChains[2] : null);

                // S5: High-altitude gallery defenders (grounded solidly on S5-F1 y=19.4!)
                SpawnModular(5, "enm_e2_acre_siphon_crew", AcreV2EnemyArchetype.SiphonCrew, 19.44f, 159.0f);
                SpawnModular(5, "enm_e2_acre_cliff_assassin", AcreV2EnemyArchetype.CliffAssassin, 19.44f, 164.5f);

                // S6: Descent terrace guard (y=14.0)
                SpawnModular(6, "enm_e2_acre_barrel_roller", AcreV2EnemyArchetype.BarrelRoller, 14.04f, 206.5f);

                // S7: Inner Keep Fire-Court — 3 Overhead FireCages (exact 6.6u chain to beamY=23.4, pulleys cleanly below beam!) + Elite ChainWarden!
                SpawnModular(7, "enm_e2_acre_fire_cage", AcreV2EnemyArchetype.FireCage, 16.8f, 219.0f, ampDeg: 20f, phaseSec: 0f, chainLen: 6.6f, landY: 13.5f, chainVis: s7CageChains.Length > 0 ? s7CageChains[0] : null);
                SpawnModular(7, "enm_e2_acre_fire_cage", AcreV2EnemyArchetype.FireCage, 16.8f, 228.0f, ampDeg: 20f, phaseSec: 0.733f, chainLen: 6.6f, landY: 13.5f, chainVis: s7CageChains.Length > 1 ? s7CageChains[1] : null);
                SpawnModular(7, "enm_e2_acre_fire_cage", AcreV2EnemyArchetype.FireCage, 16.8f, 237.0f, ampDeg: 20f, phaseSec: 1.467f, chainLen: 6.6f, landY: 13.5f, chainVis: s7CageChains.Length > 2 ? s7CageChains[2] : null);
                SpawnModular(7, "enm_e2_elite_acre_warden", AcreV2EnemyArchetype.ChainWarden, 13.54f, 228.0f);
            }

            private void SpawnModular(int screen, string enemyId, AcreV2EnemyArchetype archetype, float y, float x,
                float ampDeg = 14f, float phaseSec = 0f, float chainLen = 3.5f, float landY = 7.6f, Transform chainVis = null)
            {
                EnemyData enemy = data.GetEnemy(enemyId);
                if (enemy == null)
                    throw new InvalidOperationException($"[BurningKeep] Missing enemy data '{enemyId}' in enemies.json.");

                string label = enemy.isElite ? "E2_Elite_ChainWarden" : $"{enemy.spriteId}_{x:0}";
                Transform go = Place(screens[screen - 1], label, x, y);
                Sprite[] idle = Clip(enemy, "Idle", 12);
                SpriteRenderer renderer = Renderer(go, idle.FirstOrDefault(), lit, "Play", enemy.isElite ? 11 : 9);
                renderer.flipX = true;

                var body = go.gameObject.AddComponent<Rigidbody2D>();
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.constraints = RigidbodyConstraints2D.FreezeRotation;
                if (archetype is AcreV2EnemyArchetype.CliffAssassin or AcreV2EnemyArchetype.FireCage)
                    body.gravityScale = 0f;

                Vector2 size = archetype switch
                {
                    AcreV2EnemyArchetype.ChainWarden => new Vector2(1.50f, 3.30f),
                    AcreV2EnemyArchetype.SiphonCrew => new Vector2(2.60f, 2.10f),
                    AcreV2EnemyArchetype.BarrelRoller => new Vector2(2.10f, 2.00f),
                    AcreV2EnemyArchetype.FireCage => new Vector2(1.60f, 2.20f),
                    _ => new Vector2(1.05f, 2.20f)
                };
                Box(go, LayerMask.NameToLayer("Enemy"), size).offset = new Vector2(0f, size.y * 0.5f);

                EnemyMotorKind motor = archetype switch
                {
                    AcreV2EnemyArchetype.CliffAssassin => EnemyMotorKind.ClimbWall,
                    AcreV2EnemyArchetype.FireCage => EnemyMotorKind.Stationary,
                    AcreV2EnemyArchetype.BarrelRoller => EnemyMotorKind.RollCart,
                    AcreV2EnemyArchetype.SiphonCrew => EnemyMotorKind.RollCart,
                    _ => EnemyMotorKind.Walk
                };
                WeakPointTag wp = archetype switch
                {
                    AcreV2EnemyArchetype.CliffAssassin => WeakPointTag.ChainAnchor,
                    AcreV2EnemyArchetype.BarrelRoller => WeakPointTag.PowderJar,
                    AcreV2EnemyArchetype.FireCage => WeakPointTag.CagePin,
                    AcreV2EnemyArchetype.SiphonCrew => WeakPointTag.PressureTank,
                    AcreV2EnemyArchetype.ChainWarden => WeakPointTag.FurnaceCore,
                    _ => WeakPointTag.None
                };

                var actor = go.gameObject.AddComponent<ModularEnemyActor>();
                actor.Configure(enemy.id, motor, enemy.maxHp, enemy.goldFirstClear, enemy.isElite, wp, false, hero);
                actor.SinkWorldY = -2.35f;
                var actorSo = new SerializedObject(actor);
                actorSo.FindProperty("spriteRenderer").objectReferenceValue = renderer;
                actorSo.FindProperty("sinkWorldY").floatValue = -2.35f;
                actorSo.ApplyModifiedPropertiesWithoutUndo();

                var anim = go.gameObject.AddComponent<ModularEnemyAnimator>();
                var animSo = new SerializedObject(anim);
                animSo.FindProperty("targetRenderer").objectReferenceValue = renderer;
                AssignSprites(animSo.FindProperty("idleFrames"), idle);
                AssignSprites(animSo.FindProperty("walkFrames"), Clip(enemy, "Walk", 12));
                AssignSprites(animSo.FindProperty("attackFrames"), Clip(enemy, "Attack", enemy.isElite ? 16 : 12));
                AssignSprites(animSo.FindProperty("hurtFrames"), Clip(enemy, "Hurt", 12));
                AssignSprites(animSo.FindProperty("deathFrames"), Clip(enemy, "Death", enemy.isElite ? 16 : 12));
                if (archetype is AcreV2EnemyArchetype.ChainWarden or AcreV2EnemyArchetype.SiphonCrew)
                    AssignSprites(animSo.FindProperty("ventFrames"), Clip(enemy, "Vent", enemy.isElite ? 16 : 12));
                animSo.ApplyModifiedPropertiesWithoutUndo();

                var boot = go.gameObject.AddComponent<AcreV2ArchetypeBootstrap>();
                boot.ConfigureArchetype(archetype, enemy.isElite ? 13.5f : 16f, ampDeg, phaseSec, chainLen, landY, chainVis);
                EnemyCount++;
            }

            private void Spawn(int screen, string enemyId, float y, params float[] positions)
            {
                EnemyData enemy = data.GetEnemy(enemyId);
                if (enemy == null)
                    throw new InvalidOperationException($"[BurningKeep] Missing enemy data '{enemyId}' in enemies.json.");

                foreach (float x in positions)
                {
                    string label = enemy.isElite ? "E2_Elite_KeepWarden" : $"{enemy.spriteId}_{x:0}";
                    Transform go = Place(screens[screen - 1], label, x, y);
                    Sprite[] idle = Clip(enemy, "Idle", 12);
                    SpriteRenderer renderer = Renderer(go, idle.FirstOrDefault(), lit, "Play", enemy.isElite ? 11 : 9);
                    renderer.flipX = true;

                    var body = go.gameObject.AddComponent<Rigidbody2D>();
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    body.constraints = RigidbodyConstraints2D.FreezeRotation;
                    Vector2 size = enemy.isElite ? new Vector2(1.20f, 3.35f) : new Vector2(0.88f, 2.45f);
                    Box(go, LayerMask.NameToLayer("Enemy"), size).offset = new Vector2(0f, size.y * 0.5f);

                    var unit = new SerializedObject(go.gameObject.AddComponent<EnemyUnitController>());
                    unit.FindProperty("enemyId").stringValue = enemy.id;
                    unit.FindProperty("facingRight").boolValue = false;
                    unit.FindProperty("playerTarget").objectReferenceValue = hero;
                    unit.FindProperty("spriteRenderer").objectReferenceValue = renderer;
                    if (enemy.role == "HighGroundRanged")
                        AssignSprites(unit.FindProperty("hostileArrowFrames"), Art("VFX_Acre_CrossbowBolt_8f_Sheet"));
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
                    if (enemy.frontShielded)
                    {
                        Sprite[] guard = Clip(enemy, "Guard", 12);
                        AssignSprites(anim.FindProperty("guardFrames"), guard);
                        AssignSprites(anim.FindProperty("shieldBlockFrames"), guard);
                    }
                    AssignSprites(anim.FindProperty("attackFrames"), Clip(enemy, "Attack", 12));
                    AssignSprites(anim.FindProperty("hurtFrames"), Clip(enemy, "Hurt", 12));
                    AssignSprites(anim.FindProperty("deathFrames"), Clip(enemy, "Death", 12));
                    return;
                }

                Sprite[] eGuard = Clip(enemy, "Guard", 12);
                Sprite[] eBash = Clip(enemy, "ShieldBash", 12);
                Sprite[] eStagger = Clip(enemy, "Stagger", 12, "Hurt");
                AssignSprites(anim.FindProperty("guardFrames"), eGuard);
                AssignSprites(anim.FindProperty("shieldBlockFrames"), eGuard);
                AssignSprites(anim.FindProperty("shieldBashFrames"), eBash);
                AssignSprites(anim.FindProperty("attackFrames"), eBash);
                AssignSprites(anim.FindProperty("hurtFrames"), eStagger);
                AssignSprites(anim.FindProperty("staggerFrames"), eStagger);
                AssignSprites(anim.FindProperty("spearTripleThrustFrames"), Clip(enemy, "SpearTripleThrust", 16));
                AssignSprites(anim.FindProperty("overheadCleaveFrames"), Clip(enemy, "OverheadCleave", 16));
                AssignSprites(anim.FindProperty("imperialSweepFrames"), Clip(enemy, "ImperialSweep", 16));
                AssignSprites(anim.FindProperty("deathFrames"), Clip(enemy, "Death", 16));
            }

            private void Ground(Transform parent, string art, string name, float left, float right, float y)
            {
                float width = right - left;
                Transform strip = Place(parent, name, (left + right) * 0.5f, y);
                BoxCollider2D collider = Box(strip, GroundLayer, new Vector2(width, 2f));
                collider.offset = Vector2.down;
                Sprite sprite = Art(art).FirstOrDefault();
                if (!sprite) return;
                SpriteRenderer sr = Renderer(strip, sprite, lit, "Play", 0);
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(width, sprite.bounds.size.y);
            }

            private void BastionGround(Transform parent, string art, string name, float left, float right, float y)
            {
                float width = right - left;
                float height = Mathf.Max(0.875f, y);
                Transform strip = Place(parent, name, (left + right) * 0.5f, y);
                BoxCollider2D collider = Box(strip, GroundLayer, new Vector2(width, height));
                collider.offset = new Vector2(0f, -height * 0.5f);
                Sprite sprite = Art(art).FirstOrDefault();
                if (!sprite) return;
                SpriteRenderer sr = Renderer(strip, sprite, lit, "Play", 1);
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(width, height);
            }

            private static BoxCollider2D Box(Transform tf, int layer, Vector2 size)
            {
                tf.gameObject.layer = layer;
                var box = tf.gameObject.AddComponent<BoxCollider2D>();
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

            private void SiegeTower(Transform parent, float x)
            {
                Transform tower = Prop(parent, "PROP_Acre_SiegeTower_2Tier", x);
                Transform rail = Place(tower, "PROP_Acre_SiegeTower_FrontRail", x, 0f);
                Renderer(rail, Art(rail.name).FirstOrDefault(), lit, "PlayFront", 1);
            }

            private void ChainedDrawbridge(Transform parent, string name, float hingeX, float gapRightX, float deckY)
            {
                Transform bridge = Place(parent, name, hingeX, deckY);
                const float raisedAngle = 76f;
                const float leafThickness = 0.35f;
                const float pivotHeight = 0.04f;
                float leafWidth = gapRightX - hingeX + 0.2f;
                Transform pivot = Place(bridge, "BridgeLeafPivot", hingeX - 0.24f, deckY + pivotHeight);
                Sprite leaf = Art("PROP_Acre_Drawbridge_Leaf").FirstOrDefault();
                if (leaf)
                {
                    float segLen = leaf.bounds.size.x;
                    float secondStartX = Mathf.Max(0f, leafWidth - segLen);
                    for (int seg = 0; seg < 2; seg++)
                    {
                        Transform art = Place(pivot, $"PROP_Acre_Drawbridge_Leaf_{seg}", pivot.position.x, pivot.position.y);
                        art.localScale = Vector3.one;
                        art.localPosition = new Vector3((seg == 0 ? 0f : secondStartX) - leaf.bounds.min.x, -0.24f, 0f);
                        Renderer(art, leaf, lit, "Play", 3 + seg);
                    }
                }

                BoxCollider2D walkable = Box(pivot, GroundLayer, new Vector2(leafWidth, leafThickness));
                walkable.offset = new Vector2(leafWidth * 0.5f, -pivotHeight - leafThickness * 0.5f);
                walkable.enabled = false;
                Transform barrier = Place(pivot, "Raised Leaf Barrier", pivot.position.x, pivot.position.y);
                BoxCollider2D raisedLeaf = Box(barrier, GroundLayer, walkable.size);
                raisedLeaf.offset = walkable.offset;
                pivot.localRotation = Quaternion.Euler(0f, 0f, raisedAngle);

                Transform pulley = Place(bridge, "PROP_Acre_Drawbridge_Pulley", hingeX - 1.05f, deckY);
                Sprite pulleyArt = Art(pulley.name).FirstOrDefault();
                if (pulleyArt)
                {
                    pulley.localScale = Vector3.one;
                    Renderer(pulley, pulleyArt, lit, "PlayBack", 1);
                }

                Vector3 chainTop = new Vector3(pulley.position.x + 0.14f, deckY + 5.22f, 0f);
                Vector3 chainBottom = pivot.TransformPoint(new Vector3(4.35f, 0.10f, 0f));
                Vector3 center = (chainTop + chainBottom) * 0.5f;
                Vector3 chainSpan = chainTop - chainBottom;
                Transform chain = Place(bridge, "Drawbridge Chain", center.x, center.y);
                chain.rotation = Quaternion.FromToRotation(Vector3.up, chainSpan);
                Sprite chainArt = Art("PROP_Acre_Drawbridge_Chain").FirstOrDefault();
                if (chainArt)
                {
                    Transform visual = Place(chain, "Iron Chain", center.x, center.y);
                    visual.localScale = Vector3.one;
                    visual.localPosition = Vector3.zero;
                    SpriteRenderer chainSr = Renderer(visual, chainArt, lit, "Play", 5);
                    chainSr.drawMode = SpriteDrawMode.Tiled;
                    chainSr.size = new Vector2(chainArt.bounds.size.x, chainSpan.magnitude);
                }

                BoxCollider2D hit = Box(chain, LayerMask.NameToLayer("Default"), new Vector2(1.1f, Mathf.Max(2.2f, chainSpan.magnitude)));
                hit.isTrigger = true;
                var settings = new SerializedObject(chain.gameObject.AddComponent<ShootableRopeDrawbridge>());
                settings.FindProperty("bridgeLeafPivot").objectReferenceValue = pivot;
                settings.FindProperty("ropeVisual").objectReferenceValue = chain.childCount > 0 ? chain.GetChild(0).gameObject : null;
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
                if (sprite) Renderer(prop, sprite, lit, "PlayBack", 0);
                return prop;
            }

            private Transform PropFront(Transform parent, string art, float x, float y = 0f)
            {
                Transform prop = Place(parent, art, x, y);
                Sprite sprite = Art(art).FirstOrDefault();
                if (sprite) Renderer(prop, sprite, lit, "Play", 4);
                return prop;
            }

            private static SpriteRenderer Renderer(Transform tf, Sprite sprite, Material material, string layer, int order)
            {
                var sr = tf.gameObject.AddComponent<SpriteRenderer>();
                sr.sharedMaterial = material;
                sr.sprite = sprite;
                sr.sortingLayerName = layer;
                sr.sortingOrder = order;
                return sr;
            }

            private Light2D AnimatedBonfire(Transform prop, float flameOffsetY, float flameScale, float intensity = 3.2f, float outerRadius = 7.6f, float phaseOffset = 0f, int sortingOrder = -1)
            {
                Transform flame = Loop(prop, "VFX_BrazierFire_16f_Sheet.png", "BonfireFlame_16f", flameOffsetY);
                flame.localScale = new Vector3(flameScale, flameScale, 1f);
                if (flame.TryGetComponent(out AnimatedSpriteLoop2D loop))
                {
                    loop.framesPerSecond = 14f;
                    loop.initialPhaseOffset = phaseOffset;
                    if (loop.targetRenderer)
                    {
                        loop.targetRenderer.sortingLayerName = "PlayBack";
                        loop.targetRenderer.sortingOrder = sortingOrder;
                    }
                }
                return FireLightOnly(prop, 0f, flameOffsetY + 0.45f, intensity, outerRadius);
            }

            private Light2D FireLightOnly(Transform prop, float offsetX, float offsetY, float intensity = 3.0f, float outerRadius = 7.0f)
            {
                var light = Place(prop, "Warm Fire Light", prop.position.x + offsetX, prop.position.y + offsetY)
                    .gameObject.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, 0.56f, 0.20f);
                light.intensity = intensity;
                light.falloffIntensity = 0.56f;
                light.pointLightInnerRadius = 0.85f;
                light.pointLightOuterRadius = outerRadius;
                ConfigureLightLayers(light);
                Fires.Add(light);
                return light;
            }

            private (Transform flame, Light2D light) Fire(Transform prop, float offsetY)
            {
                Transform flame = Loop(prop, "VFX_BrazierFire_16f_Sheet.png", "BrazierFire_16f", offsetY);
                if (flame.TryGetComponent(out AnimatedSpriteLoop2D loop) && loop.targetRenderer)
                {
                    loop.targetRenderer.sortingLayerName = "PlayBack";
                    loop.targetRenderer.sortingOrder = -1;
                }
                var light = Place(prop, "Warm Fire Light", prop.position.x, prop.position.y + offsetY)
                    .gameObject.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, 0.56f, 0.20f);
                light.intensity = 3.0f;
                light.falloffIntensity = 0.56f;
                light.pointLightInnerRadius = 0.7f;
                light.pointLightOuterRadius = 6.8f;
                ConfigureLightLayers(light);
                Fires.Add(light);
                return (flame, light);
            }

            private static void ConfigureLightLayers(Light2D light)
            {
                var settings = new SerializedObject(light);
                SerializedProperty layers = settings.FindProperty("m_ApplyToSortingLayers");
                if (layers != null)
                {
                    string[] names = { "PlayBack", "Play", "PlayFront" };
                    layers.arraySize = names.Length;
                    for (int i = 0; i < names.Length; i++)
                        layers.GetArrayElementAtIndex(i).intValue = SortingLayer.NameToID(names[i]);
                }
                SerializedProperty nmQuality = settings.FindProperty("m_NormalMapQuality");
                if (nmQuality != null) nmQuality.intValue = 2;
                SerializedProperty nmDist = settings.FindProperty("m_NormalMapDistance");
                if (nmDist != null) nmDist.floatValue = 2.2f;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            private Transform Loop(Transform parent, string file, string name, float offsetY)
            {
                Transform go = Place(parent, name, parent.position.x, parent.position.y + offsetY);
                Sprite[] frames = LoadSheet(PropsAnim + file);
                if (frames.Length == 0) return go;
                var loop = go.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                // L14: Environmental flames strictly behind Hero (Play:10) and Enemies (Play:9..11)!
                loop.targetRenderer = Renderer(go, frames[0], Unlit, "PlayBack", 3);
                loop.frames = frames;
                return go;
            }

            private void Shrine(Transform parent, string name, float x, float y = 0f)
            {
                Transform shrine = Prop(parent, "PROP_Alesia_AresShrine", x, y);
                shrine.name = name;
                shrine.localScale = Vector3.one * 1.32f;
                // Warm ember-scorched limestone tint integrates Ares statue seamlessly with Acre sandstone!
                if (shrine.TryGetComponent(out SpriteRenderer shrineSr))
                    shrineSr.color = new Color32(236, 212, 188, 255);
                Transform brazier = Prop(parent, "PROP_Acre_Brazier", x + 2.55f, y);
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
        }
    }
}
