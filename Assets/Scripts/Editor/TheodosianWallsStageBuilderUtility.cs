#nullable disable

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
    /// <summary>
    /// Idempotent builder & 7-screen 1080p GPU audit tool for Era 3 Stage 1:
    /// "1453 Theodosian Triple Walls" — Assets/Scenes/Era3_TheodosianWalls.unity.
    /// Features Era 3 Renaissance Half-Plate Condottiere Hero (Sabre/Partisan/Zweihander/Arquebus),
    /// banded Roman brick & limestone Theodosian walls beneath Hagia Sophia's silhouette, Urban Super-Cannons,
    /// Golden Horn siege barges, two un-jumpable 7.5u chained drawbridges, gunpowder ash FG curtain,
    /// and the towering Janissary Bombardier Captain Elite.
    /// </summary>
    public static class TheodosianWallsStageBuilderUtility
    {
        public const string StageId = "Era3_TheodosianWalls";
        private const string Source = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
        public const string Destination = "Assets/Scenes/Era3_TheodosianWalls.unity";
        private const string HeroEra3HiResDir = "Assets/Art/Era3/Hero/HiRes32";
        private const string StageArt = "Assets/Art/Era3/StageTheodosian";
        private const string EnemyArt = "Assets/Art/Era3/Enemies/Constantinople";
        private const string AlesiaArt = "Assets/Art/Era1/StageAlesia";
        private const string PropsAnim = "Assets/Art/Era1/PropsAnim/";
        private const string PixelArt = "Assets/Art/Era1/StageGate2/FX_Pixel_Particle.png";
        private const string GeneratedRoot = "Constantinople 1453 Theodosian Walls";
        private const float BankY = -2.89f;
        private const float BargeWaterY = -2.92f; // Solid hull keel at yFromBottom=0..1 -> kisses -2.90u waterline seamlessly!
        private const float StakesWaterY = -3.05f;
        private const float DeckY = 3.25f;
        private const int GroundLayer = 10;
        private const int DeckLayer = 11;

        [MenuItem("EpochOfWar/Build & Wire Era 3 Stage 1 Theodosian Triple Walls")]
        public static void BuildAndWireTheodosianStage()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogWarning("[Theodosian] Save open scene changes before running the builder.");
                    return;
                }
            }

            ReimportEra3Art();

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

            GameObject hero = Root("Hero_RomanSpear", "Hero_MedievalKnight", "Hero_RenaissanceCondottiere");
            GameObject camera = Root("Main Camera");
            GameObject atmosphere = Root("Environment_Thermopylae", "Environment_Theodosian");
            GameObject moatKillZone = Root("KillZone_AegeanAbyss", "KillZone_GoldenHornMoat");
            GameObject director = Root("BattlefieldStageDirector");
            GameObject canvas = Root("UI_HD_OverlayCanvas");
            Transform sky = atmosphere.transform.Find("Sky_SunsetOverscan") ?? atmosphere.transform.Find("BG_Sky_ConstDusk");
            Transform clouds = atmosphere.transform.Find("Sky_DriftingClouds") ?? atmosphere.transform.Find("BG_Const_SmokeClouds");

            Material lit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_QuantizedLitSprite.mat");
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_PixelUnlit.mat");
            if (!sky || !clouds || !lit || !unlit || !hero.TryGetComponent(out CombatHudController hud) ||
                !hero.TryGetComponent<HeroWeaponMovesetLibrary>(out _) || !hero.TryGetComponent<FervorSkillVfxBridge>(out _))
                throw new InvalidOperationException("[Theodosian] Missing verified combat foundation in template scene.");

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

            atmosphere.name = "Environment_Theodosian";
            sky.name = "BG_Sky_ConstDusk";
            clouds.name = "BG_Const_SmokeClouds";

            var layout = new StageLayout(new GameObject(GeneratedRoot).transform, hero.transform, lit, unlit);
            PrepareConstSkyAndClouds(sky, clouds, layout);
            layout.BuildRoutes();
            layout.BuildEnemies();

            // Swap Hero visual & 4-weapon moveset library to Era 3 Renaissance Condottiere (HiRes32)
            hero.name = "Hero_RenaissanceCondottiere";
            WireEra3HeroMovesets(hero);
            WireEra3HeroDefaults(hero, hud);
            hero.transform.position = new Vector3(6f, 0.04f, hero.transform.position.z);
            hero.transform.localScale = new Vector3(1.08f, 1.08f, 1f);

            ConfigureGunpowderDuskLight(scene);
            ConfigureCamera(camera);
            ConfigureTelemetry(canvas, hud);
            ConfigureDirector(director, camera.GetComponent<Camera>(), sky, clouds, layout);

            moatKillZone.name = "KillZone_GoldenHornMoat";
            moatKillZone.transform.position = new Vector3(140f, layout.Stage.killZoneWorldY);
            moatKillZone.transform.localScale = Vector3.one;
            BoxCollider2D trigger = moatKillZone.GetComponent<BoxCollider2D>();
            trigger.offset = Vector2.zero;
            trigger.size = new Vector2(360f, 2f);
            trigger.isTrigger = true;
            if (!moatKillZone.TryGetComponent<KillZoneRespawnHandler>(out _))
                moatKillZone.AddComponent<KillZoneRespawnHandler>();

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

            Debug.Log($"[Theodosian] Built {Destination} with 7 screens, Era 3 Half-Plate Hero 4-weapon rig, and {layout.EnemyCount} enemy spawns.");
        }

        [MenuItem("EpochOfWar/Capture Era 3 Theodosian Walls 7-Screen GPU Audit")]
        public static void CaptureTheodosianAudit()
        {
            string outDir = Environment.GetEnvironmentVariable("THEODOSIAN_AUDIT_OUT_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = @"C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c\qa_theodosian";
            Directory.CreateDirectory(outDir);

            Scene scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            Camera cam = Camera.main;
            if (!cam)
                throw new InvalidOperationException("[Theodosian] Missing Main Camera for audit capture.");
            var director = Object.FindAnyObjectByType<BattlefieldStageDirector>();
            GameObject hero = GameObject.Find("Hero_RenaissanceCondottiere") ?? GameObject.Find("Hero_RomanSpear");
            HeroAnimatorDriver driver = hero ? hero.GetComponent<HeroAnimatorDriver>() : null;
            SpriteRenderer heroSr = driver && driver.targetRenderer ? driver.targetRenderer : (hero ? hero.GetComponent<SpriteRenderer>() : null);
            Sprite originalHeroSprite = heroSr ? heroSr.sprite : null;
            var livingBackdrop = Object.FindAnyObjectByType<OrleansLivingBackdrop>();

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            (string file, float hx, float hy, float camX, string heroSheet, int heroFrame)[] shots =
            {
                ("live_const_s1_triple_gate_shrine.png", 17.5f, 0.04f, 20.0f, "CHAR_Hero_E3_OneHand_Idle_12f_Sheet.png", 0),
                ("live_const_s2_scaffolds_gunners.png", 55.5f, 0.04f, 60.0f, "CHAR_Hero_E3_Polearm_Idle_12f_Sheet.png", 0),
                ("live_const_s3_west_breach_drawbridge.png", 86.2f, 0.04f, 99.5f, "CHAR_Hero_E3_Firearm_RangedShot_12f_Sheet.png", 6),
                ("live_const_s4_bastion_urban_cannon.png", 140.5f, 2.04f, 141.0f, "CHAR_Hero_E3_Heavy_Idle_12f_Sheet.png", 0),
                ("live_const_s5_siege_ramp_walkway.png", 172.5f, 3.30f, 178.0f, "CHAR_Hero_E3_Polearm_Idle_12f_Sheet.png", 2),
                ("live_const_s6_breached_tower_bridge.png", 212.2f, 0.04f, 219.5f, "CHAR_Hero_E3_Firearm_RangedShot_12f_Sheet.png", 6),
                ("live_const_s7_gate_janissary_elite.png", 254.0f, 2.04f, 260.0f, "CHAR_Hero_E3_OneHand_Idle_12f_Sheet.png", 0)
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
                        Sprite[] frames = LoadSheet($"{HeroEra3HiResDir}/{shot.heroSheet}");
                        if (frames.Length > 0)
                            heroSr.sprite = frames[Mathf.Clamp(shot.heroFrame, 0, frames.Length - 1)];
                    }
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
                    if (livingBackdrop)
                        livingBackdrop.SyncRainToCamera(cam.transform.position, shotIdx * 0.25f);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    tex.Apply();
                    string path = Path.Combine(outDir, shot.file);
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Debug.Log($"[TheodosianAudit] Saved {shot.file} ({new FileInfo(path).Length} bytes)");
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

        private static void ReimportEra3Art()
        {
            string[] dirs = { HeroEra3HiResDir, EnemyArt, StageArt };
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

        private static void WireEra3HeroMovesets(GameObject heroGo)
        {
            var library = heroGo.GetComponent<HeroWeaponMovesetLibrary>() ?? heroGo.AddComponent<HeroWeaponMovesetLibrary>();
            var driver = heroGo.GetComponent<HeroAnimatorDriver>();

            Sprite[] LoadHero(string file)
            {
                string path = $"{HeroEra3HiResDir}/{file}";
                PixelArtAssetPostprocessor.EnsureSheetSliced(path);
                return LoadSheet(path);
            }

            Sprite[] oneHandIdle = LoadHero("CHAR_Hero_E3_OneHand_Idle_12f_Sheet.png");
            Sprite[] oneHandRun = LoadHero("CHAR_Hero_E3_OneHand_Run_12f_Sheet.png");
            Sprite[] oneHandJump = LoadHero("CHAR_Hero_E3_OneHand_Jump_12f_Sheet.png");
            Sprite[] oneHandDash = LoadHero("CHAR_Hero_E3_OneHand_DashAttack_12f_Sheet.png");
            Sprite[] oneHandJumpAtk = LoadHero("CHAR_Hero_E3_OneHand_JumpAttack_12f_Sheet.png");
            Sprite[] oneHandCombo = LoadHero("CHAR_Hero_E3_OneHand_Combo24_Sheet.png");

            Sprite[] polearmIdle = LoadHero("CHAR_Hero_E3_Polearm_Idle_12f_Sheet.png");
            Sprite[] polearmRun = LoadHero("CHAR_Hero_E3_Polearm_Run_12f_Sheet.png");
            Sprite[] polearmJump = LoadHero("CHAR_Hero_E3_Polearm_Jump_12f_Sheet.png");
            Sprite[] polearmDash = LoadHero("CHAR_Hero_E3_Polearm_DashAttack_12f_Sheet.png");
            Sprite[] polearmJumpAtk = LoadHero("CHAR_Hero_E3_Polearm_JumpAttack_12f_Sheet.png");
            Sprite[] polearmCombo = LoadHero("CHAR_Hero_E3_Polearm_Combo30_Sheet.png");

            Sprite[] heavyIdle = LoadHero("CHAR_Hero_E3_Heavy_Idle_12f_Sheet.png");
            Sprite[] heavyRun = LoadHero("CHAR_Hero_E3_Heavy_Run_12f_Sheet.png");
            Sprite[] heavyJump = LoadHero("CHAR_Hero_E3_Heavy_Jump_12f_Sheet.png");
            Sprite[] heavyDash = LoadHero("CHAR_Hero_E3_Heavy_DashAttack_12f_Sheet.png");
            Sprite[] heavyJumpAtk = LoadHero("CHAR_Hero_E3_Heavy_JumpAttack_12f_Sheet.png");
            Sprite[] heavyCombo = LoadHero("CHAR_Hero_E3_Heavy_Combo24_Sheet.png");

            Sprite[] firearmRanged = LoadHero("CHAR_Hero_E3_Firearm_RangedShot_12f_Sheet.png");
            Sprite[] firearmWalkAim = LoadHero("HERO_E3_Firearm_WalkAim_12f_Sheet.png");

            Sprite[] hurt = LoadHero("CHAR_Hero_E3_Common_Hurt_12f_Sheet.png");
            Sprite[] death = LoadHero("CHAR_Hero_E3_Common_Death_12f_Sheet.png");
            Sprite[] ignite = LoadHero("CHAR_Hero_E3_Common_Ignite_12f_Sheet.png");
            Sprite[] callVolley = LoadHero("CHAR_Hero_E3_Common_CallVolley_12f_Sheet.png");

            if (driver != null)
            {
                driver.pixelSnapVisual = true;
                if (oneHandIdle.Length > 0) driver.idleFrames = oneHandIdle;
                if (oneHandRun.Length > 0) driver.runFrames = oneHandRun;
                if (oneHandJump.Length > 0) driver.jumpFrames = oneHandJump;
                if (oneHandDash.Length > 0) driver.dashAttackFrames = oneHandDash;
                if (oneHandJumpAtk.Length > 0) driver.jumpAttackFrames = oneHandJumpAtk;
                if (oneHandCombo.Length > 0) driver.combo30Frames = oneHandCombo;
                if (firearmRanged.Length > 0) driver.rangedShotFrames = firearmRanged;
                if (firearmWalkAim.Length > 0) driver.bowWalkAimFrames = firearmWalkAim;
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
            if (firearmRanged.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "Firearm",
                    rangedShotFrames = firearmRanged,
                    bowWalkAimFrames = firearmWalkAim,
                    movesetFps = 18f
                });
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "BowCrossbow",
                    rangedShotFrames = firearmRanged,
                    bowWalkAimFrames = firearmWalkAim,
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

        private static void WireEra3HeroDefaults(GameObject heroGo, CombatHudController hud)
        {
            if (heroGo.TryGetComponent(out HeroVitalsAndFervor vitals))
            {
                var vSo = new SerializedObject(vitals);
                vSo.FindProperty("equippedMeleeWeaponId").stringValue = "wep_e3_kilij";
                vSo.FindProperty("equippedRangedWeaponId").stringValue = "wep_e3_arquebus";
                vSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(vitals);
            }

            Sprite[] allItemIcons = LoadSheet("Assets/Art/UI/WorldMap/UI_ItemIcons_Sheet.png");
            if (hud)
            {
                var hudSo = new SerializedObject(hud);
                if (allItemIcons.Length >= 4)
                    AssignSprites(hudSo.FindProperty("activeItemIcons"), allItemIcons.Take(4).ToArray());
                hudSo.FindProperty("iconKilij").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_HUD_Icon_Kilij.png");
                hudSo.FindProperty("iconPartisan").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_HUD_Icon_Partisan.png");
                hudSo.FindProperty("iconZweihander").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_HUD_Icon_Zweihander.png");
                hudSo.FindProperty("iconArquebus").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/UI_HUD_Icon_Arquebus.png");
                hudSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(hud);
            }
        }

        private static void PrepareConstSkyAndClouds(Transform sky, Transform clouds, StageLayout layout)
        {
            Sprite duskSky = layout.Art("BG_Sky_ConstDusk").FirstOrDefault();
            var allSkySrs = sky.GetComponentsInChildren<SpriteRenderer>(true);
            Material skyMat = allSkySrs.Select(s => s.sharedMaterial).FirstOrDefault(m => m != null) ?? layout.Unlit;
            int skySortLayer = allSkySrs.Length > 0 ? allSkySrs[0].sortingLayerID : SortingLayer.NameToID("Sky");
            int skySortOrder = allSkySrs.Length > 0 ? allSkySrs[0].sortingOrder : -20;

            for (int i = sky.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(sky.GetChild(i).gameObject);
            if (sky.TryGetComponent(out SpriteRenderer existingRoot))
                Object.DestroyImmediate(existingRoot);

            if (duskSky)
            {
                float spriteW = Mathf.Max(1f, duskSky.bounds.size.x);
                float spriteH = Mathf.Max(1f, duskSky.bounds.size.y);
                const float desiredBottom = -2.85f;
                const float desiredTop = 16.20f;
                float desiredH = desiredTop - desiredBottom;
                float scaleY = desiredH / spriteH;
                float pivotFracY = -duskSky.bounds.min.y / spriteH;
                float pivotOffsetX = -duskSky.bounds.center.x;
                sky.position = new Vector3(20f, desiredBottom + pivotFracY * desiredH, 0f);
                sky.localScale = Vector3.one;

                for (int i = -1; i <= 1; i++)
                {
                    var tileGo = new GameObject($"ConstDuskSkyTile_{i + 1}");
                    tileGo.transform.SetParent(sky, false);
                    tileGo.transform.localPosition = new Vector3(i * spriteW + pivotOffsetX, 0f, 0f);
                    tileGo.transform.localScale = new Vector3(1f, scaleY, 1f);
                    var tileSr = tileGo.AddComponent<SpriteRenderer>();
                    tileSr.sprite = duskSky;
                    tileSr.sharedMaterial = skyMat;
                    tileSr.sortingLayerID = skySortLayer;
                    tileSr.sortingOrder = skySortOrder;
                }
            }

            Sprite smokeCloud = layout.Art("BG_Const_SmokeClouds").FirstOrDefault();
            if (clouds && smokeCloud)
            {
                SpriteRenderer source = clouds.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(sr => sr.sprite);
                Material cloudMat = source ? source.sharedMaterial : layout.Unlit;
                int sortLayer = source ? source.sortingLayerID : SortingLayer.NameToID("Sky");
                int sortOrder = source ? source.sortingOrder : -10;
                float cloudY = 11.0f;
                float tileW = smokeCloud.bounds.size.x;
                if (!clouds.TryGetComponent(out DriftingCloudLayer drift))
                    drift = clouds.gameObject.AddComponent<DriftingCloudLayer>();
                drift.driftSpeedUnitsPerSec = 0.52f;
                drift.tileWidthUnits = tileW;
                drift.pixelsPerUnit = 16;

                for (int i = clouds.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(clouds.GetChild(i).gameObject);
                clouds.position = Vector3.zero;
                clouds.localScale = Vector3.one;
                int idx = 0;
                for (float cx = -80f; cx < 380f + tileW; cx += tileW)
                {
                    var tileGo = new GameObject("ConstSmokeCloud_" + idx++);
                    tileGo.transform.SetParent(clouds, false);
                    tileGo.transform.position = new Vector3(cx - smokeCloud.bounds.min.x, cloudY, 0f);
                    tileGo.transform.localScale = Vector3.one;
                    var sr = tileGo.AddComponent<SpriteRenderer>();
                    sr.sprite = smokeCloud;
                    sr.sharedMaterial = cloudMat;
                    sr.sortingLayerID = sortLayer;
                    sr.sortingOrder = sortOrder;
                    sr.color = new Color(0.96f, 0.90f, 0.86f, 0.88f);
                }
            }
        }

        private static void ConfigureGunpowderDuskLight(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Light2D light in root.GetComponentsInChildren<Light2D>(true))
                {
                    if (light.lightType != Light2D.LightType.Global)
                        continue;

                    light.gameObject.name = "GlobalLight2D_ConstantinopleDusk";
                    light.color = new Color(0.92f, 0.80f, 0.78f, 1f);
                    light.intensity = 0.70f;
                    EditorUtility.SetDirty(light);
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
            Vector3 pos = camera.transform.position;
            camera.transform.position = new Vector3(20f, pos.y, pos.z);
        }

        private static void ConfigureTelemetry(GameObject canvas, CombatHudController hud)
        {
            Transform strip = canvas.transform.Find("Gate2Badge");
            if (!strip) return;
            Text copy = strip.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "TelemetryText");
            if (copy)
            {
                copy.text = "ERA 3 THEODOSIAN WALLS 1453  |  A/D Move  Space Jump  S Drop  J/LMB Combo  Shift Dash  Tab Weapon\n" +
                    "RMB/U Arquebus  |  E Harbor Volley (3-Wave)  |  Q Heal  R Enchant  C Linebreaker  V Edict  |  F Shrine  |  H Hide";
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
            director.enableCatapultSalvos = true;
            director.catapultIntervalSec = 6.8f;
            director.catapultAnchors = layout.UrbanCannonAnchors();
            director.catapultFireFrames = layout.Art("PROP_Const_UrbanCannon_Fire_12f_Sheet");
            director.catapultBoulderFrames = layout.Art("VFX_Const_Cannonball_8f_Sheet");
            director.flickeringBraziers = layout.Fires.ToArray();
            director.parallaxLayers = new[]
            {
                Parallax("Sky", sky, 0f, 0f),
                Parallax("Clouds", clouds, 0.05f, 0.42f),
                Parallax("BG3", layout.LivingBackdrop(camera), 0.14f, 0.86f),
                Parallax("BG2", layout.Backdrop("BG2_ConstLayer", "BG2_Const_TripleWalls", "BG2"), 0.36f, 0.96f)
            };
            EditorUtility.SetDirty(director);

            if (!go.TryGetComponent(out AlesiaRampartVolleyRelay relay))
                relay = go.AddComponent<AlesiaRampartVolleyRelay>();
            var settings = new SerializedObject(relay);
            AssignSprites(settings.FindProperty("fireArrowFrames"), LoadSheet(PropsAnim + "VFX_FireArrow_16f_Sheet.png"));
            AssignSprites(settings.FindProperty("trenchArcherFrames"), layout.Art("VFX_Const_HarborBarge_12f_Sheet"));
            AssignTransforms(settings.FindProperty("trenchArcherSquads"), layout.BuildHarborBarges());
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
            // Exact 10.0u-aligned banded Theodosian wall spans (zero mid-arch cuts!) with 2 un-jumpable 7.5u breaches
            private const float WestBreachLeft = 90.0f;
            private const float WestBreachRight = 97.5f;
            private const float MidBreachLeft = 107.5f;
            private const float MidBreachRight = 115.0f;
            private const float EastBreachLeft = 225.0f;
            private const float EastBreachRight = 232.5f;

            private const string Road = "TILE_Const_TheodosianWall";
            private const string Bastion = "TILE_Const_InnerBastion";
            private const string BridgeSpan = "PROP_Const_RampartBridge";
            private const string Stakes = "PROP_Const_MoatStakes";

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

                Debug.LogWarning($"[Theodosian] Missing or unsliced art: {names[0]}.png.");
                artCache[names[0]] = Array.Empty<Sprite>();
                return artCache[names[0]];
            }

            public void BuildRoutes()
            {
                Transform terrain = Place(root, "Terrain");
                Ground(terrain, Road, "Outer Wall West", -10.0f, WestBreachLeft, 0f);
                Ground(terrain, Road, "Middle Wall Bastion", WestBreachRight, MidBreachLeft, 0f);
                Ground(terrain, Road, "Central Theodosian Span", MidBreachRight, EastBreachLeft, 0f);
                Ground(terrain, Road, "Inner Gate Approach", EastBreachRight, 292.5f, 0f);
                BastionGround(terrain, Bastion, "Inner Gate Step 1", 240.0f, 241.0f, 0.875f);
                BastionGround(terrain, Bastion, "Inner Gate Step 2", 241.0f, 242.0f, 1.4375f);
                BastionGround(terrain, Bastion, "Imperial Gate Courtyard", 242.0f, 292.5f, 2.0f);
                Box(Place(terrain, "Right Boundary Wall", 279.5f, 5f), GroundLayer, new Vector2(0.5f, 13f));
                Box(Place(terrain, "Western Boundary", -8f, 5f), GroundLayer, new Vector2(0.5f, 13f));
                Place(root, Stage.bottomBandType, 0f, Stage.waterLineWorldY);

                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (px)
                {
                    Transform shore = Place(terrain, "GoldenHornShadowBacking", 140f, -2.805f);
                    var sr = Renderer(shore, px, Unlit, "PlayBack", -1);
                    sr.color = new Color32(24, 20, 28, 255);
                    shore.localScale = new Vector3(600f / px.bounds.size.x, 0.2267f / px.bounds.size.y, 1f);
                }

                // Screen 1: Shattered Triple Gatehouse + Start Ares Shrine + Gabions
                Transform s1 = screens[0];
                Transform westGate = Prop(s1, "PROP_Const_TripleGate", 8.5f);
                FireLightOnly(westGate, -1.6f, 2.3f, 2.8f, 6.8f);
                FireLightOnly(westGate, 1.6f, 2.3f, 2.8f, 6.8f);
                Shrine(s1, "ShrineAres_Const_Start", 16.5f);
                Quiver(s1, 1, 21.5f, 0f);
                Prop(s1, "PROP_Const_ByzantineBanners", 24.5f);
                FireLightOnly(Prop(s1, "LM_Const_PowderKegBrazier", 28.8f), 0f, 1.2f, 3.0f, 7.2f);
                FireLightOnly(Prop(s1, "LM_Const_GabionBarricade", 34.5f), 0.2f, 1.2f, 2.6f, 6.4f);

                // Screen 2: Twin 2-Tier Defensive Scaffolds + Elevated Rampart Bridge
                Transform s2 = screens[1];
                FireLightOnly(Prop(s2, "LM_Const_GabionBarricade", 66.5f), 0.2f, 1.2f, 2.8f, 6.6f);
                Prop(s2, "PROP_Const_ByzantineBanners", 46.8f);
                ScaffoldTower(s2, 50.5f);
                ScaffoldTower(s2, 78.5f);
                Prop(s2, BridgeSpan, 59.0f);
                Prop(s2, BridgeSpan, 70.5f);
                Platform(s2, "Screen 2 Rampart Bridge", 48.0f, 81.0f, DeckY);
                Quiver(s2, 2, 62.0f, DeckY);

                // Screen 3: West 7.5u Flooded Breach + Chained Drawbridge + Middle Wall Overpass (solid right footing!)
                Transform s3 = screens[2];
                FireLightOnly(Prop(s3, "LM_Const_GabionBarricade", 83.2f), 0.2f, 1.15f, 2.6f, 6.2f);
                PropFront(s3, Stakes, 88.6f, StakesWaterY);
                PropFront(s3, Stakes, 98.9f, StakesWaterY);
                PropFront(s3, Stakes, 106.4f, StakesWaterY);
                PropFront(s3, Stakes, 116.1f, StakesWaterY);
                const float islandTowerX = 102.5f;
                const float eastTowerX = 119.5f;
                ScaffoldTower(s3, islandTowerX);
                ScaffoldTower(s3, eastTowerX);
                Transform span = Prop(s3, BridgeSpan, (islandTowerX + eastTowerX) * 0.5f);
                if (span.TryGetComponent(out SpriteRenderer bridgeArt) && bridgeArt.sprite)
                    span.localScale = new Vector3((eastTowerX - islandTowerX) / bridgeArt.sprite.bounds.size.x, 1f, 1f);
                Platform(s3, "Middle Wall Overpass", 100.0f, 122.0f, DeckY);
                ChainedDrawbridge(s3, "West Wall Drawbridge", WestBreachLeft, WestBreachRight, 0f);

                // Screen 4: Raised Banded-Brick Bastion + Mid Ares Shrine + Powder Keg Brazier
                Transform s4 = screens[3];
                Prop(s4, "PROP_Const_ByzantineBanners", 129.0f);
                BastionGround(s4, Bastion, "Bastion Step 1", 136.5f, 138.0f, 0.875f);
                BastionGround(s4, Bastion, "Bastion Step 2", 138.0f, 139.5f, 1.4375f);
                BastionGround(s4, Bastion, "Inner Wall Bastion", 139.5f, 146.5f, 2.0f);
                Shrine(s4, "ShrineAres_Const_Mid", 141.6f, 2.0f);
                Quiver(s4, 3, 148.5f, 0f);
                FireLightOnly(Prop(s4, "LM_Const_PowderKegBrazier", 154.0f), 0f, 1.2f, 3.2f, 7.2f);

                // Screen 5: Timber-Gabion Siege Ramp + Long High Gunpowder Battlement
                Transform s5 = screens[4];
                Transform ramp = Prop(s5, "LM_Const_SiegeRamp", 166.5f);
                ramp.gameObject.layer = GroundLayer;
                ramp.gameObject.AddComponent<EdgeCollider2D>().points = new[]
                {
                    new Vector2(162.2f - 166.5f, 0f), new Vector2(167.5f - 166.5f, DeckY),
                    new Vector2(170.0f - 166.5f, DeckY)
                };
                FireLightOnly(Prop(s5, "LM_Const_PowderKegBrazier", 174.5f), 0f, 1.2f, 3.2f, 7.2f);
                Transform s5b1 = Prop(s5, BridgeSpan, 176.0f);
                if (s5b1.TryGetComponent(out SpriteRenderer s5b1Sr)) s5b1Sr.sortingOrder = 1;
                Prop(s5, BridgeSpan, 187.5f);
                ScaffoldTower(s5, 195.8f);
                Platform(s5, "Screen 5 Battlement Walk", 170.0f, 198.3f, DeckY);

                // Screen 6: Cannon-Blasted Theodosian Tower + Second 7.5u Chained Drawbridge + Quiver
                Transform s6 = screens[5];
                Transform tower = Prop(s6, "LM_Const_BreachedTower", 208.5f);
                FireLightOnly(tower, 0.4f, 3.0f, 3.8f, 8.6f);
                Loop(tower, "VFX_WatchtowerSmoke_16f_Sheet.png", "Breached Tower Smoke", 3.6f);
                FireLightOnly(Prop(s6, "LM_Const_GabionBarricade", 218.2f), 0.2f, 1.25f, 2.8f, 6.6f);
                PropFront(s6, Stakes, 223.6f, StakesWaterY);
                PropFront(s6, Stakes, 233.9f, StakesWaterY);
                ChainedDrawbridge(s6, "Inner Wall Drawbridge", EastBreachLeft, EastBreachRight, 0f);
                Quiver(s6, 4, 202.8f, 0f);

                // Screen 7: Imperial Triple Gate Arena + Cannon Bonfires + Janissary Bombardier Captain Elite
                Transform s7 = screens[6];
                Transform eastGate = Prop(s7, "PROP_Const_TripleGate", 264.0f, 2.0f);
                FireLightOnly(eastGate, -1.6f, 2.3f, 2.8f, 6.8f);
                FireLightOnly(eastGate, 1.6f, 2.3f, 2.8f, 6.8f);
                FireLightOnly(Prop(s7, "LM_Const_CannonBonfire", 248.5f, 2.0f), 0f, 1.9f, 4.0f, 9.0f);
                FireLightOnly(Prop(s7, "LM_Const_CannonBonfire", 276.0f, 2.0f), 0f, 1.9f, 4.0f, 9.0f);
                Prop(s7, "PROP_Const_ByzantineBanners", 251.5f, 2.0f);
                Prop(s7, "PROP_Const_ByzantineBanners", 272.8f, 2.0f);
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
                Transform layer = Backdrop("BG3_ConstLayer", "BG3_Const_HagiaSophia", "BG3");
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

                    foreach (Vector2 firePos in new[] { AtPixel(165f, 124f), AtPixel(435f, 118f) })
                    {
                        Transform smoke = Place(tile, "Constantinople Smoke", firePos.x, firePos.y);
                        smoke.localScale = Vector3.one * 0.36f;
                        Renderer(smoke, smokeFrames.FirstOrDefault(), Unlit, "BG3", 2).color = new Color(0.56f, 0.50f, 0.56f, 0.54f);
                        smokeAnchors.Add(smoke);
                    }

                    launchPairs.Add(layer.InverseTransformPoint(AtPixel(460f, 92f)));
                    launchPairs.Add(layer.InverseTransformPoint(AtPixel(200f, 132f)));
                }

                var living = layer.gameObject.AddComponent<OrleansLivingBackdrop>();
                var settings = new SerializedObject(living);
                AssignSprites(settings.FindProperty("smokeFrames"), smokeFrames);
                AssignSprites(settings.FindProperty("fireBoulderFrames"), Art("VFX_Const_Cannonball_8f_Sheet"));
                AssignSprites(settings.FindProperty("rainCurtainFrames"), Art("VFX_Const_GunpowderSmoke_12f_Sheet"));
                settings.FindProperty("pixelSprite").objectReferenceValue = pixel;
                settings.FindProperty("unlitMaterial").objectReferenceValue = Unlit;
                settings.FindProperty("trackedCamera").objectReferenceValue = camera;
                settings.FindProperty("weatherTint").colorValue = new Color(0.95f, 0.86f, 0.76f, 0.62f);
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

            public Transform[] BuildHarborBarges()
            {
                Transform harbor = Place(root, "Golden Horn Siege Barges");
                Sprite[] bargeFrames = Art("VFX_Const_HarborBarge_12f_Sheet");
                float[] xs = { 26f, 66f, 93.75f, 134f, 178f, 228.75f };
                var squads = new List<Transform>(xs.Length);
                for (int i = 0; i < xs.Length; i++)
                {
                    Transform barge = Place(harbor, $"Const_HarborBarge_{i + 1}", xs[i], BargeWaterY);
                    var loop = barge.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                    loop.targetRenderer = Renderer(barge, bargeFrames.FirstOrDefault(), Unlit, "PlayFront", 2);
                    loop.frames = bargeFrames;
                    loop.framesPerSecond = 8f + (i % 3);
                    loop.initialPhaseOffset = i * 1.8f;
                    FireLightOnly(barge, 0f, 1.55f, 2.3f, 5.6f);
                    squads.Add(barge);
                }
                return squads.ToArray();
            }

            public Transform[] UrbanCannonAnchors()
            {
                Transform group = Place(root, "Ottoman Urban Cannons");
                Sprite idle = Art("PROP_Const_UrbanCannon_Fire_12f_Sheet").FirstOrDefault();
                return new[] { 42.5f, 124.5f, 160.0f, 237.5f }.Select(x =>
                {
                    Transform cannon = Place(group, "Urban Super Cannon", x, 0f);
                    Renderer(cannon, idle, lit, "PlayBack", 0);
                    return cannon;
                }).ToArray();
            }

            public void BuildEnemies()
            {
                // Screen 1: Outer breach skirmish
                Spawn(1, "enm_e3_ott_azab_spear", 0.04f, 26.2f, 36.8f);
                Spawn(1, "enm_e3_ott_kalkan_shield", 0.04f, 39.2f);

                // Screen 2: Twin scaffolds + Janissary Arquebusiers on upper bridge
                Spawn(2, "enm_e3_ott_kalkan_shield", 0.04f, 63.5f);
                Spawn(2, "enm_e3_ott_azab_spear", 0.04f, 71.5f);
                Spawn(2, "enm_e3_ott_arquebusier", 3.30f, 54.5f, 74.5f);

                // Screen 3: Middle wall bastion defenders
                Spawn(3, "enm_e3_ott_azab_spear", 0.04f, 101.0f, 119.0f);
                Spawn(3, "enm_e3_ott_arquebusier", 3.30f, 109.5f);

                // Screen 4: Inner wall bastion guards (cleanly clear of Urban Cannon at 124.5f & Banner at 129.0f!)
                Spawn(4, "enm_e3_ott_azab_spear", 0.04f, 132.8f);
                Spawn(4, "enm_e3_ott_kalkan_shield", 0.04f, 151.0f);

                // Screen 5: Heavy two-tier gunpowder assault
                Spawn(5, "enm_e3_ott_arquebusier", 3.30f, 177.0f, 192.0f);
                Spawn(5, "enm_e3_ott_azab_spear", 3.30f, 184.5f);
                Spawn(5, "enm_e3_ott_kalkan_shield", 0.04f, 179.0f, 189.5f);

                // Screen 6: Breached watchtower & drawbridge defense
                Spawn(6, "enm_e3_ott_kalkan_shield", 0.04f, 215.5f);
                Spawn(6, "enm_e3_ott_azab_spear", 0.04f, 221.5f, 234.5f);

                // Screen 7: Stage-End Elite — Janissary Bombardier Captain
                Spawn(7, "enm_e3_elite_janissary_gunner", 2.04f, 262.0f);
            }

            private void Spawn(int screen, string enemyId, float y, params float[] positions)
            {
                EnemyData enemy = data.GetEnemy(enemyId);
                if (enemy == null)
                    throw new InvalidOperationException($"[Theodosian] Missing enemy data '{enemyId}' in enemies.json.");

                foreach (float x in positions)
                {
                    string label = enemy.isElite ? "E3_Elite_JanissaryCaptain" : $"{enemy.spriteId}_{x:0}";
                    Transform go = Place(screens[screen - 1], label, x, y);
                    Sprite[] idle = Clip(enemy, "Idle", 12);
                    SpriteRenderer renderer = Renderer(go, idle.FirstOrDefault(), lit, "Play", enemy.isElite ? 11 : 9);
                    renderer.flipX = true;

                    var body = go.gameObject.AddComponent<Rigidbody2D>();
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    body.constraints = RigidbodyConstraints2D.FreezeRotation;
                    Vector2 size = enemy.isElite ? new Vector2(1.20f, 3.45f) : new Vector2(0.88f, 2.45f);
                    Box(go, LayerMask.NameToLayer("Enemy"), size).offset = new Vector2(0f, size.y * 0.5f);

                    var unit = new SerializedObject(go.gameObject.AddComponent<EnemyUnitController>());
                    unit.FindProperty("enemyId").stringValue = enemy.id;
                    unit.FindProperty("facingRight").boolValue = false;
                    unit.FindProperty("playerTarget").objectReferenceValue = hero;
                    unit.FindProperty("spriteRenderer").objectReferenceValue = renderer;
                    if (enemy.role == "HighGroundRanged")
                        AssignSprites(unit.FindProperty("hostileArrowFrames"), Art("VFX_Const_MusketBall_8f_Sheet"));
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

            private void ScaffoldTower(Transform parent, float x)
            {
                Transform tower = Prop(parent, "PROP_Const_TimberScaffold_2Tier", x);
                Transform rail = Place(tower, "PROP_Const_TimberScaffold_FrontRail", x, 0f);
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
                Sprite leaf = Art("PROP_Const_Drawbridge_Leaf").FirstOrDefault();
                if (leaf)
                {
                    float segLen = leaf.bounds.size.x;
                    float secondStartX = Mathf.Max(0f, leafWidth - segLen);
                    for (int seg = 0; seg < 2; seg++)
                    {
                        Transform art = Place(pivot, $"PROP_Const_Drawbridge_Leaf_{seg}", pivot.position.x, pivot.position.y);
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

                Transform pulley = Place(bridge, "PROP_Const_Drawbridge_Pulley", hingeX - 1.05f, deckY);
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
                Sprite chainArt = Art("PROP_Const_Drawbridge_Chain").FirstOrDefault();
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

            private Light2D FireLightOnly(Transform prop, float offsetX, float offsetY, float intensity = 3.0f, float outerRadius = 7.0f)
            {
                var light = Place(prop, "Warm Fire Light", prop.position.x + offsetX, prop.position.y + offsetY)
                    .gameObject.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, 0.56f, 0.22f);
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
                var light = Place(prop, "Warm Fire Light", prop.position.x, prop.position.y + offsetY)
                    .gameObject.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, 0.56f, 0.22f);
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
                loop.targetRenderer = Renderer(go, frames[0], Unlit, "PlayFront", 1);
                loop.frames = frames;
                return go;
            }

            private void Shrine(Transform parent, string name, float x, float y = 0f)
            {
                Transform shrine = Prop(parent, "PROP_Alesia_AresShrine", x, y);
                shrine.name = name;
                shrine.localScale = Vector3.one * 1.32f;
                if (shrine.TryGetComponent(out SpriteRenderer shrineSr))
                    shrineSr.color = new Color32(228, 212, 200, 255);
                Transform brazier = Prop(parent, "PROP_Const_Brazier", x + 2.55f, y);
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
