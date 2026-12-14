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
    /// Idempotent builder & 7-screen 1080p GPU audit tool for Era 2 Stage 1:
    /// "Orléans Rain Siege Bridge (1429)" — Assets/Scenes/Era2_RainSiegeBridge.unity.
    /// Clones the verified combat foundation, swaps in the Era 2 Medieval Siege Knight 4-weapon HiRes32 rig,
    /// builds a 280u 7-screen multi-tier rain-lashed Gothic bridge with 2 un-jumpable 7.5u chained drawbridges,
    /// Loire river siege barges, burning trebuchets, diagonal pixel rain, and the horned Siege Knight Captain Elite.
    /// </summary>
    public static class OrleansStageBuilderUtility
    {
        public const string StageId = "Era2_RainSiegeBridge";
        private const string Source = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
        public const string Destination = "Assets/Scenes/Era2_RainSiegeBridge.unity";
        private const string HeroEra2HiResDir = "Assets/Art/Era2/Hero/HiRes32";
        private const string StageArt = "Assets/Art/Era2/StageOrleans";
        private const string EnemyArt = "Assets/Art/Era2/Enemies/Orleans";
        private const string AlesiaArt = "Assets/Art/Era1/StageAlesia";
        private const string PropsAnim = "Assets/Art/Era1/PropsAnim/";
        private const string PixelArt = "Assets/Art/Era1/StageGate2/FX_Pixel_Particle.png";
        private const string GeneratedRoot = "Orleans Rain Siege";
        private const float BankY = -2.89f;
        private const float MoatBargeWaterY = -3.40f; // Barge hull bottom is +8px (+0.50u) -> kisses -2.90u Loire waterline cleanly
        private const float MoatStakesWaterY = -3.05f; // Stake base submerged -0.15u into -2.90u river surface
        private const float DeckY = 3.25f;
        private const int GroundLayer = 10;
        private const int DeckLayer = 11;

        [MenuItem("EpochOfWar/Build & Wire Era 2 Stage 1 Orléans Rain Siege Bridge")]
        public static void BuildAndWireOrleansStage()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogWarning("[Orleans] Save open scene changes before running the builder.");
                    return;
                }
            }

            ReimportEra2Art();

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
            GameObject atmosphere = Root("Environment_Thermopylae", "Environment_Orleans");
            GameObject moatKillZone = Root("KillZone_AegeanAbyss", "KillZone_OrleansMoat");
            GameObject director = Root("BattlefieldStageDirector");
            GameObject canvas = Root("UI_HD_OverlayCanvas");
            Transform sky = atmosphere.transform.Find("Sky_SunsetOverscan") ?? atmosphere.transform.Find("BG_Sky_OrleansStorm");
            Transform clouds = atmosphere.transform.Find("Sky_DriftingClouds") ?? atmosphere.transform.Find("BG_Orleans_StormClouds");

            Material lit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_QuantizedLitSprite.mat");
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_PixelUnlit.mat");
            if (!sky || !clouds || !lit || !unlit || !hero.TryGetComponent(out CombatHudController hud) ||
                !hero.TryGetComponent<HeroWeaponMovesetLibrary>(out _) || !hero.TryGetComponent<FervorSkillVfxBridge>(out _))
                throw new InvalidOperationException("[Orleans] Missing verified combat foundation in template scene.");

            // Clean old Thermopylae level geometry while preserving Hero combat/HUD/VFX/audio & URP 2D Camera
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

            atmosphere.name = "Environment_Orleans";
            sky.name = "BG_Sky_OrleansStorm";
            clouds.name = "BG_Orleans_StormClouds";

            var layout = new StageLayout(new GameObject(GeneratedRoot).transform, hero.transform, lit, unlit);
            PrepareOrleansSkyAndClouds(sky, clouds, layout);
            layout.BuildRoutes();
            layout.BuildEnemies();

            // Swap Hero visual & 4-weapon moveset library to Era 2 Medieval Siege Knight (HiRes32)
            hero.name = "Hero_MedievalKnight";
            WireEra2HeroMovesets(hero);
            WireEra2HeroDefaults(hero, hud);
            hero.transform.position = new Vector3(6f, 0.04f, hero.transform.position.z);
            hero.transform.localScale = new Vector3(1.12f, 1.12f, 1f);

            ConfigureStormGlobalLight(scene);
            ConfigureCamera(camera);
            ConfigureTelemetry(canvas, hud);
            ConfigureDirector(director, camera.GetComponent<Camera>(), sky, clouds, layout);

            moatKillZone.name = "KillZone_OrleansMoat";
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

            // Ensure Era2_RainSiegeBridge is registered & enabled in EditorBuildSettings
            var scenes = EditorBuildSettings.scenes.ToList();
            int existing = scenes.FindIndex(entry => entry.path == Destination);
            if (existing < 0)
                scenes.Add(new EditorBuildSettingsScene(Destination, true));
            else
                scenes[existing] = new EditorBuildSettingsScene(Destination, true);
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();

            Debug.Log($"[Orleans] Built {Destination} with 7 screens, Era 2 Medieval Knight 4-weapon rig, and {layout.EnemyCount} enemy spawns.");
        }

        [MenuItem("EpochOfWar/Capture Era 2 Orléans 7-Screen GPU Audit")]
        public static void CaptureOrleansAudit()
        {
            string outDir = Environment.GetEnvironmentVariable("ORLEANS_AUDIT_OUT_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = @"C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c\qa_orleans";
            Directory.CreateDirectory(outDir);

            Scene scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            Camera cam = Camera.main;
            if (!cam)
                throw new InvalidOperationException("[Orleans] Missing Main Camera for audit capture.");
            var director = Object.FindAnyObjectByType<BattlefieldStageDirector>();
            GameObject hero = GameObject.Find("Hero_MedievalKnight") ?? GameObject.Find("Hero_RomanSpear");

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            (string file, float hx, float hy, float camX, string heroPreviewSheet, int heroFrame)[] shots =
            {
                ("live_orleans_s1_barbican_shrine.png", 17.5f, 0.04f, 20.0f, "CHAR_Hero_E2_OneHand_Idle_12f_Sheet.png", 0),
                ("live_orleans_s2_scaffolds_longbow.png", 55.5f, 0.04f, 60.0f, "CHAR_Hero_E2_Polearm_Idle_12f_Sheet.png", 0),
                ("live_orleans_s3_chained_drawbridge.png", 86.2f, 0.04f, 99.5f, "CHAR_Hero_E2_Bow_RangedShot_12f_Sheet.png", 5),
                ("live_orleans_s4_bastion_shrine_trebuchet.png", 140.5f, 2.04f, 141.0f, "CHAR_Hero_E2_Heavy_Idle_12f_Sheet.png", 0),
                ("live_orleans_s5_assault_ramp_walk.png", 172.5f, 3.30f, 178.0f, "CHAR_Hero_E2_Polearm_Idle_12f_Sheet.png", 2),
                ("live_orleans_s6_chapel_breach_bridge.png", 210.2f, 0.04f, 219.5f, "CHAR_Hero_E2_Bow_RangedShot_12f_Sheet.png", 5),
                ("live_orleans_s7_barbican_siege_captain.png", 254.0f, 2.04f, 260.0f, "CHAR_Hero_E2_OneHand_Idle_12f_Sheet.png", 0)
            };

            SpriteRenderer heroSr = hero ? hero.GetComponent<SpriteRenderer>() : null;
            Sprite originalHeroSprite = heroSr ? heroSr.sprite : null;
            var livingBackdrop = Object.FindAnyObjectByType<OrleansLivingBackdrop>();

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
                    if (heroSr && !string.IsNullOrEmpty(shot.heroPreviewSheet))
                    {
                        Sprite[] previewFrames = LoadSheet($"{HeroEra2HiResDir}/{shot.heroPreviewSheet}");
                        if (previewFrames.Length > 0)
                            heroSr.sprite = previewFrames[Mathf.Clamp(shot.heroFrame, 0, previewFrames.Length - 1)];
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
                        livingBackdrop.SyncRainToCamera(cam.transform.position, shotIdx * 0.22f);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    tex.Apply();
                    string path = Path.Combine(outDir, shot.file);
                    File.WriteAllBytes(path, tex.EncodeToPNG());
                    Debug.Log($"[OrleansAudit] Saved {shot.file} ({new FileInfo(path).Length} bytes)");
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

        private static void ReimportEra2Art()
        {
            string[] dirs = { HeroEra2HiResDir, EnemyArt, StageArt };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;

                // Import normal maps first so secondary texture binding attaches cleanly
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
                // Era 2 Knight starts with Bastard Sword (OneHand) as default visual!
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

            // Wire active item icons & Era 2 HUD weapon icons into CombatHudController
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

        private static void PrepareOrleansSkyAndClouds(Transform sky, Transform clouds, StageLayout layout)
        {
            Sprite stormSky = layout.Art("BG_Sky_OrleansStorm").FirstOrDefault();
            var allSkySrs = sky.GetComponentsInChildren<SpriteRenderer>(true);
            Material skyMat = allSkySrs.Select(s => s.sharedMaterial).FirstOrDefault(m => m != null) ?? layout.Unlit;
            int skySortLayer = allSkySrs.Length > 0 ? allSkySrs[0].sortingLayerID : SortingLayer.NameToID("Sky");
            int skySortOrder = allSkySrs.Length > 0 ? allSkySrs[0].sortingOrder : -20;

            for (int i = sky.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(sky.GetChild(i).gameObject);
            if (sky.TryGetComponent(out SpriteRenderer existingRoot))
                Object.DestroyImmediate(existingRoot);

            if (stormSky)
            {
                float spriteW = Mathf.Max(1f, stormSky.bounds.size.x);
                float spriteH = Mathf.Max(1f, stormSky.bounds.size.y);
                const float desiredBottom = -2.85f;
                const float desiredTop = 16.20f;
                float desiredH = desiredTop - desiredBottom;
                float scaleY = desiredH / spriteH;
                float pivotFracY = -stormSky.bounds.min.y / spriteH;
                float pivotOffsetX = -stormSky.bounds.center.x;
                sky.position = new Vector3(20f, desiredBottom + pivotFracY * desiredH, 0f);
                sky.localScale = Vector3.one;

                for (int i = -1; i <= 1; i++)
                {
                    var tileGo = new GameObject($"OrleansStormSkyTile_{i + 1}");
                    tileGo.transform.SetParent(sky, false);
                    tileGo.transform.localPosition = new Vector3(i * spriteW + pivotOffsetX, 0f, 0f);
                    tileGo.transform.localScale = new Vector3(1f, scaleY, 1f);
                    var tileSr = tileGo.AddComponent<SpriteRenderer>();
                    tileSr.sprite = stormSky;
                    tileSr.sharedMaterial = skyMat;
                    tileSr.sortingLayerID = skySortLayer;
                    tileSr.sortingOrder = skySortOrder;
                }
            }

            Sprite stormCloud = layout.Art("BG_Orleans_StormClouds").FirstOrDefault();
            if (clouds && stormCloud)
            {
                SpriteRenderer source = clouds.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(sr => sr.sprite);
                Material cloudMat = source ? source.sharedMaterial : layout.Unlit;
                int sortLayer = source ? source.sortingLayerID : SortingLayer.NameToID("Sky");
                int sortOrder = source ? source.sortingOrder : -10;
                float cloudY = 9.4f;
                float tileW = stormCloud.bounds.size.x;
                if (!clouds.TryGetComponent(out DriftingCloudLayer drift))
                    drift = clouds.gameObject.AddComponent<DriftingCloudLayer>();
                drift.driftSpeedUnitsPerSec = 0.72f; // Brisk storm-wind clouds!
                drift.tileWidthUnits = tileW;
                drift.pixelsPerUnit = 16;

                for (int i = clouds.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(clouds.GetChild(i).gameObject);
                clouds.position = Vector3.zero;
                clouds.localScale = Vector3.one;
                int idx = 0;
                for (float cx = -80f; cx < 380f + tileW; cx += tileW)
                {
                    var tileGo = new GameObject("OrleansStormCloud_" + idx++);
                    tileGo.transform.SetParent(clouds, false);
                    tileGo.transform.position = new Vector3(cx - stormCloud.bounds.min.x, cloudY, 0f);
                    tileGo.transform.localScale = new Vector3(1f, 1.15f, 1f);
                    var sr = tileGo.AddComponent<SpriteRenderer>();
                    sr.sprite = stormCloud;
                    sr.sharedMaterial = cloudMat;
                    sr.sortingLayerID = sortLayer;
                    sr.sortingOrder = sortOrder;
                    sr.color = new Color(0.92f, 0.95f, 1f, 0.92f);
                }
            }
        }

        private static void ConfigureStormGlobalLight(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Light2D light in root.GetComponentsInChildren<Light2D>(true))
                {
                    if (light.lightType != Light2D.LightType.Global)
                        continue;

                    light.gameObject.name = "GlobalLight2D_OrleansStorm";
                    light.color = new Color(0.66f, 0.74f, 0.92f, 1f);
                    light.intensity = 0.62f;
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
                copy.text = "ERA 2 ORLEANS  |  A/D Move  Space Jump  S Drop  J/LMB Combo  Shift Dash  Tab Weapon\n" +
                    "RMB/U Arbalest  |  E Barge Volley (3-Wave)  |  Q Heal  R Enchant  C Linebreaker  V Edict  |  F Shrine  |  H Hide";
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
                Parallax("Sky", sky, 0f, 0f),
                Parallax("Clouds", clouds, 0.06f, 0.45f),
                Parallax("BG3", layout.LivingBackdrop(camera), 0.14f, 0.86f),
                Parallax("BG2", layout.Backdrop("BG2_OrleansLayer", "BG2_Orleans_RiverBridgeTowers", "BG2"), 0.36f, 0.96f)
            };
            EditorUtility.SetDirty(director);

            if (!go.TryGetComponent(out AlesiaRampartVolleyRelay relay))
                relay = go.AddComponent<AlesiaRampartVolleyRelay>();
            var settings = new SerializedObject(relay);
            AssignSprites(settings.FindProperty("fireArrowFrames"), LoadSheet(PropsAnim + "VFX_FireArrow_16f_Sheet.png"));
            AssignSprites(settings.FindProperty("trenchArcherFrames"), layout.Art("VFX_Orleans_MoatBargeClash_12f_Sheet"));
            AssignTransforms(settings.FindProperty("trenchArcherSquads"), layout.BuildLoireMoatBarges());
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
            // Exact 10.0u-aligned stone bridge spans (zero mid-arch slicing!) with two un-jumpable 7.5u flooded breaches
            private const float WestBreachLeft = 90.0f;
            private const float WestBreachRight = 97.5f;
            private const float MidBreachLeft = 107.5f;
            private const float MidBreachRight = 115.0f;
            private const float EastBreachLeft = 225.0f;
            private const float EastBreachRight = 232.5f;

            private const string Road = "TILE_Orleans_StoneBridge";
            private const string Bastion = "TILE_Orleans_TimberDeck";
            private const string TimberSpan = "PROP_Orleans_TimberBridge";
            private const string Stakes = "PROP_Orleans_MoatStakes";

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

                Debug.LogWarning($"[Orleans] Missing or unsliced art: {names[0]}.png.");
                artCache[names[0]] = Array.Empty<Sprite>();
                return artCache[names[0]];
            }

            public void BuildRoutes()
            {
                Transform terrain = Place(root, "Terrain");
                // All 4 Road spans are exact 10.0u multiples (100u, 10u, 110u, 60u) so every breach terminates on a full stone cutwater pier!
                Ground(terrain, Road, "West Bridgehead", -10.0f, WestBreachLeft, 0f);
                Ground(terrain, Road, "Broken Pier Island", WestBreachRight, MidBreachLeft, 0f);
                Ground(terrain, Road, "Central Bridge Span", MidBreachRight, EastBreachLeft, 0f);
                Ground(terrain, Road, "East Barbican Approach", EastBreachRight, 292.5f, 0f);
                BastionGround(terrain, Bastion, "Barbican Step 1", 240.0f, 241.0f, 0.875f);
                BastionGround(terrain, Bastion, "Barbican Step 2", 241.0f, 242.0f, 1.4375f);
                BastionGround(terrain, Bastion, "Barbican Courtyard", 242.0f, 292.5f, 2.0f);
                Box(Place(terrain, "Right Boundary Wall", 279.5f, 5f), GroundLayer, new Vector2(0.5f, 13f));
                Box(Place(terrain, "Western Boundary", -8f, 5f), GroundLayer, new Vector2(0.5f, 13f));
                Place(root, Stage.bottomBandType, 0f, Stage.waterLineWorldY);

                // Seal narrow wet shoreline shadow seam right above the -2.90u Loire river mirror line
                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (px)
                {
                    Transform shore = Place(terrain, "LoireShoreShadowBacking", 140f, -2.805f);
                    var sr = Renderer(shore, px, Unlit, "PlayBack", -1);
                    sr.color = new Color32(20, 24, 34, 255);
                    shore.localScale = new Vector3(600f / px.bounds.size.x, 0.2267f / px.bounds.size.y, 1f);
                }

                // Screen 1: West Barbican Gatehouse + Start Ares Shrine + Quiver + Barricade
                Transform s1 = screens[0];
                Transform westGate = Prop(s1, "PROP_Orleans_BarbicanGate", 8.5f);
                FireLightOnly(westGate, -1.6f, 2.2f, 2.6f, 6.4f);
                FireLightOnly(westGate, 1.6f, 2.2f, 2.6f, 6.4f);
                Shrine(s1, "ShrineAres_Orleans_Start", 16.5f);
                Quiver(s1, 1, 21.5f, 0f);
                FireLightOnly(Prop(s1, "LM_Orleans_SiegeBarricade", 29.0f), 0.2f, 1.2f, 2.8f, 6.4f);
                Prop(s1, "PROP_Orleans_Banners", 24.5f);

                // Screen 2: Twin 2-Tier Siege Scaffolds + Upper Timber Assault Deck + Quiver
                Transform s2 = screens[1];
                FireLightOnly(Prop(s2, "LM_Orleans_SiegeBarricade", 68.0f), 0.2f, 1.2f, 2.8f, 6.6f);
                Prop(s2, "PROP_Orleans_Banners", 74.0f);
                ScaffoldTower(s2, 50.5f);
                ScaffoldTower(s2, 78.5f);
                Prop(s2, TimberSpan, 59.0f);
                Prop(s2, TimberSpan, 70.5f);
                Platform(s2, "Screen 2 Siege Deck", 48.0f, 81.0f, DeckY);
                Quiver(s2, 2, 61.0f, DeckY);

                // Screen 3: 7.5u Chained Drawbridge Puzzle + Pier Island Overpass (aligned cleanly to 10u stone piers!)
                Transform s3 = screens[2];
                FireLightOnly(Prop(s3, "LM_Orleans_SiegeBarricade", 83.5f), 0.2f, 1.15f, 2.6f, 6.2f);
                PropFront(s3, Stakes, 88.6f, MoatStakesWaterY);
                PropFront(s3, Stakes, 98.9f, MoatStakesWaterY);
                const float islandTowerX = 102.5f;
                const float eastTowerX = 117.5f;
                ScaffoldTower(s3, islandTowerX);
                ScaffoldTower(s3, eastTowerX);
                Transform span = Prop(s3, TimberSpan, (islandTowerX + eastTowerX) * 0.5f);
                if (span.TryGetComponent(out SpriteRenderer bridgeArt) && bridgeArt.sprite)
                    span.localScale = new Vector3((eastTowerX - islandTowerX) / bridgeArt.sprite.bounds.size.x, 1f, 1f);
                Platform(s3, "Pier Island Overpass", 100.0f, 120.0f, DeckY);
                ChainedDrawbridge(s3, "West Bridge Drawbridge", WestBreachLeft, WestBreachRight, 0f);

                // Screen 4: Raised Stone Shrine Bastion (y=2.0u, zero arch overlap!) + Mid Ares Shrine + Quiver
                Transform s4 = screens[3];
                Prop(s4, "PROP_Orleans_Banners", 128.5f);
                BastionGround(s4, Bastion, "Shrine Bastion Lower Step", 136.5f, 138.0f, 0.875f);
                BastionGround(s4, Bastion, "Shrine Bastion Upper Step", 138.0f, 139.5f, 1.4375f);
                BastionGround(s4, Bastion, "Shrine Raised Bastion", 139.5f, 146.5f, 2.0f);
                Shrine(s4, "ShrineAres_Orleans_Mid", 141.6f, 2.0f);
                Quiver(s4, 3, 148.5f, 0f);
                AnimatedBonfire(Prop(s4, "LM_Orleans_PitchCauldron", 154.0f), 1.05f, 1.35f, 3.2f, 7.2f, 0.4f);

                // Screen 5: Timber Siege Assault Ramp + Long Elevated Battlement Walk
                Transform s5 = screens[4];
                Transform ramp = Prop(s5, "LM_Orleans_AssaultRamp", 166.5f);
                ramp.gameObject.layer = GroundLayer;
                ramp.gameObject.AddComponent<EdgeCollider2D>().points = new[]
                {
                    new Vector2(162.2f - 166.5f, 0f), new Vector2(167.5f - 166.5f, DeckY),
                    new Vector2(170.0f - 166.5f, DeckY)
                };
                AnimatedBonfire(Prop(s5, "LM_Orleans_PitchCauldron", 174.2f), 1.05f, 1.35f, 3.2f, 7.2f, 1.6f);
                Transform s5b1 = Prop(s5, TimberSpan, 176.0f);
                if (s5b1.TryGetComponent(out SpriteRenderer s5b1Sr)) s5b1Sr.sortingOrder = 1;
                Prop(s5, TimberSpan, 187.5f);
                ScaffoldTower(s5, 195.8f);
                Platform(s5, "Screen 5 Battlement Walk", 170.0f, 198.3f, DeckY);

                // Screen 6: Burning Gothic Bridge Chapel + Second 7.5u Chained Drawbridge + Quiver
                Transform s6 = screens[5];
                Transform chapel = Prop(s6, "LM_Orleans_RuinedChapel", 208.5f);
                FireLightOnly(chapel, 0.4f, 2.8f, 3.4f, 8.0f);
                Loop(chapel, "VFX_WatchtowerSmoke_16f_Sheet.png", "Chapel Smoke", 3.4f);
                FireLightOnly(Prop(s6, "LM_Orleans_SiegeBarricade", 218.2f), 0.2f, 1.25f, 2.8f, 6.4f);
                PropFront(s6, Stakes, 223.6f, MoatStakesWaterY);
                PropFront(s6, Stakes, 233.9f, MoatStakesWaterY);
                ChainedDrawbridge(s6, "East Breach Drawbridge", EastBreachLeft, EastBreachRight, 0f);
                Quiver(s6, 4, 236.0f, 0f);

                // Screen 7: East Fortified Barbican Arena + Blazing War Bonfires + Siege Knight Captain Elite
                Transform s7 = screens[6];
                Transform eastGate = Prop(s7, "PROP_Orleans_BarbicanGate", 268.0f, 2.0f);
                FireLightOnly(eastGate, -1.6f, 2.2f, 2.6f, 6.4f);
                FireLightOnly(eastGate, 1.6f, 2.2f, 2.6f, 6.4f);
                AnimatedBonfire(Prop(s7, "LM_Orleans_WarBonfire", 249.0f, 2.0f), 1.45f, 1.65f, 4.0f, 9.0f, 0.7f);
                AnimatedBonfire(Prop(s7, "LM_Orleans_WarBonfire", 274.5f, 2.0f), 1.45f, 1.65f, 4.0f, 9.0f, 2.1f);
                Prop(s7, "PROP_Orleans_Banners", 254.5f, 2.0f);
                Prop(s7, "PROP_Orleans_Banners", 272.0f, 2.0f);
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
                Transform layer = Backdrop("BG3_OrleansLayer", "BG3_Orleans_BurningCathedral", "BG3");
                Sprite[] smokeFrames = Art("VFX_BG_OppidumSmoke_12f_Sheet");
                Sprite pixel = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                var smokeAnchors = new List<Transform>();
                var fireAnchors = new List<Transform>();
                var launchPairs = new List<Vector2>();

                foreach (Transform tile in layer)
                {
                    Sprite sprite = tile.GetComponent<SpriteRenderer>().sprite;
                    if (!sprite) continue;
                    Vector2 AtPixel(float x, float yFromBottom) => (Vector2)tile.position +
                        (new Vector2(x, yFromBottom) - sprite.pivot) / sprite.pixelsPerUnit;

                    foreach (Vector2 firePos in new[] { AtPixel(188f, 128f), AtPixel(364f, 118f), AtPixel(510f, 112f) })
                    {
                        Transform smoke = Place(tile, "Orleans Cathedral Smoke", firePos.x, firePos.y);
                        smoke.localScale = Vector3.one * 0.38f;
                        Renderer(smoke, smokeFrames.FirstOrDefault(), Unlit, "BG3", 2).color = new Color(0.58f, 0.62f, 0.72f, 0.62f);
                        smokeAnchors.Add(smoke);
                    }

                    launchPairs.Add(layer.InverseTransformPoint(AtPixel(440f, 92f)));
                    launchPairs.Add(layer.InverseTransformPoint(AtPixel(210f, 134f)));
                }

                var living = layer.gameObject.AddComponent<OrleansLivingBackdrop>();
                var settings = new SerializedObject(living);
                AssignSprites(settings.FindProperty("smokeFrames"), smokeFrames);
                AssignSprites(settings.FindProperty("fireBoulderFrames"), Art("VFX_Orleans_FireBoulder_8f_Sheet"));
                AssignSprites(settings.FindProperty("rainCurtainFrames"), Art("VFX_Orleans_RainCurtain_12f_Sheet"));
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
                living.SyncRainToCamera(new Vector3(20f, 3.35f, 0f), 0f);
                return layer;
            }

            public Transform[] BuildLoireMoatBarges()
            {
                Transform moat = Place(root, "Loire Siege Barges");
                Sprite[] bargeFrames = Art("VFX_Orleans_MoatBargeClash_12f_Sheet");
                // Placed flush on Loire waterline (-3.40u -> hull bottom meets -2.90u river mirror seamlessly!),
                // including two open-river barges beneath the 7.5u flooded breaches (93.75 & 228.75) and clear of s7 boss wall!
                float[] xs = { 26f, 66f, 93.75f, 134f, 178f, 228.75f };
                var squads = new List<Transform>(xs.Length);
                for (int i = 0; i < xs.Length; i++)
                {
                    Transform barge = Place(moat, $"Loire_SiegeBarge_{i + 1}", xs[i], MoatBargeWaterY);
                    var loop = barge.gameObject.AddComponent<AnimatedSpriteLoop2D>();
                    loop.targetRenderer = Renderer(barge, bargeFrames.FirstOrDefault(), Unlit, "PlayFront", 2);
                    loop.frames = bargeFrames;
                    loop.framesPerSecond = 8f + (i % 3);
                    loop.initialPhaseOffset = i * 2.1f;
                    FireLightOnly(barge, 0f, 1.55f, 2.1f, 5.2f);
                    squads.Add(barge);
                }
                return squads.ToArray();
            }

            public Transform[] TrebuchetAnchors()
            {
                Transform group = Place(root, "Orleans Trebuchets");
                Sprite idle = Art("PROP_Orleans_Trebuchet_Fire_12f_Sheet").FirstOrDefault();
                return new[] { 43.5f, 124.5f, 160.0f, 237.5f }.Select(x =>
                {
                    Transform treb = Place(group, "Orleans Trebuchet", x, 0f);
                    Renderer(treb, idle, lit, "PlayBack", 0);
                    return treb;
                }).ToArray();
            }

            public void BuildEnemies()
            {
                // Screen 1: Opening skirmish
                Spawn(1, "enm_e2_orl_billman", 0.04f, 27.5f, 35.0f);
                Spawn(1, "enm_e2_orl_pavise", 0.04f, 38.5f);

                // Screen 2: Twin scaffolds — Longbowmen on upper deck, Pavise + Billman below
                Spawn(2, "enm_e2_orl_pavise", 0.04f, 64.0f);
                Spawn(2, "enm_e2_orl_billman", 0.04f, 71.5f);
                Spawn(2, "enm_e2_orl_longbow", 3.30f, 55.0f, 74.0f);

                // Screen 3: Pier island defenders & overpass archer
                Spawn(3, "enm_e2_orl_billman", 0.04f, 100.5f, 117.0f);
                Spawn(3, "enm_e2_orl_longbow", 3.30f, 108.5f);

                // Screen 4: Shrine bastion guards
                Spawn(4, "enm_e2_orl_billman", 0.04f, 126.0f);
                Spawn(4, "enm_e2_orl_pavise", 0.04f, 151.0f);

                // Screen 5: Heavy two-tier assault push
                Spawn(5, "enm_e2_orl_longbow", 3.30f, 176.5f, 192.0f);
                Spawn(5, "enm_e2_orl_billman", 3.30f, 184.0f);
                Spawn(5, "enm_e2_orl_pavise", 0.04f, 179.0f, 189.0f);

                // Screen 6: Chapel & East Breach defense
                Spawn(6, "enm_e2_orl_pavise", 0.04f, 215.5f);
                Spawn(6, "enm_e2_orl_billman", 0.04f, 221.5f, 234.5f);

                // Screen 7: Stage-End Elite — Horned Gothic Siege Knight Captain
                Spawn(7, "enm_e2_elite_siege_captain", 2.04f, 262.0f);
            }

            private void Spawn(int screen, string enemyId, float y, params float[] positions)
            {
                EnemyData enemy = data.GetEnemy(enemyId);
                if (enemy == null)
                    throw new InvalidOperationException($"[Orleans] Missing enemy data '{enemyId}' in enemies.json.");

                foreach (float x in positions)
                {
                    string label = enemy.isElite ? "E2_Elite_SiegeCaptain" : $"{enemy.spriteId}_{x:0}";
                    Transform go = Place(screens[screen - 1], label, x, y);
                    // Normalize foot soldiers eye-to-eye with Hero_MedievalKnight (~2.6-2.8u) while Siege Knight Captain towers at 3.69u!
                    if (!enemy.isElite)
                        go.localScale = new Vector3(0.86f, 0.86f, 1f);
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
                        AssignSprites(unit.FindProperty("hostileArrowFrames"), Art("VFX_Orleans_BodkinArrow_8f_Sheet"));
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
                // Uses 14px top 9-slice border on TILE_Orleans_TimberDeck so crisp top paving terminates dead-flush at y=0.0u!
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
                Transform tower = Prop(parent, "PROP_Orleans_SiegeScaffold_2Tier", x);
                Transform rail = Place(tower, "PROP_Orleans_SiegeScaffold_FrontRail", x, 0f);
                Renderer(rail, Art(rail.name).FirstOrDefault(), lit, "PlayFront", 1);
            }

            private void ChainedDrawbridge(Transform parent, string name, float hingeX, float gapRightX, float deckY)
            {
                Transform bridge = Place(parent, name, hingeX, deckY);
                const float raisedAngle = 76f;
                const float leafThickness = 0.35f;
                const float pivotHeight = 0.04f;
                float leafWidth = gapRightX - hingeX + 0.2f; // 7.7u un-jumpable span
                Transform pivot = Place(bridge, "BridgeLeafPivot", hingeX - 0.24f, deckY + pivotHeight);
                Sprite leaf = Art("PROP_Orleans_Drawbridge_Leaf").FirstOrDefault();
                if (leaf)
                {
                    // Two unstretched native 1.0x (16 PPU, zero-mixel!) oak leaves bolted end-to-end across the 7.7u breach!
                    float segLen = leaf.bounds.size.x; // 4.5u
                    float secondStartX = Mathf.Max(0f, leafWidth - segLen); // 3.2u (clean bolted overlap)
                    for (int seg = 0; seg < 2; seg++)
                    {
                        Transform art = Place(pivot, $"PROP_Orleans_Drawbridge_Leaf_{seg}", pivot.position.x, pivot.position.y);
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

                // Native 1.0x (16 PPU, zero-mixel!) pulley tower (32x88 => 2.0u x 5.5u)
                Transform pulley = Place(bridge, "PROP_Orleans_Drawbridge_Pulley", hingeX - 1.05f, deckY);
                Sprite pulleyArt = Art(pulley.name).FirstOrDefault();
                if (pulleyArt)
                {
                    pulley.localScale = Vector3.one;
                    Renderer(pulley, pulleyArt, lit, "PlayBack", 1);
                }

                // Taut native-scale tiled iron chain from upper pulley wheel top-right tangent to outer leaf tie-ring
                Vector3 chainTop = new Vector3(pulley.position.x + 0.14f, deckY + 5.22f, 0f);
                Vector3 chainBottom = pivot.TransformPoint(new Vector3(4.35f, 0.10f, 0f));
                Vector3 center = (chainTop + chainBottom) * 0.5f;
                Vector3 chainSpan = chainTop - chainBottom;
                Transform chain = Place(bridge, "Drawbridge Chain", center.x, center.y);
                chain.rotation = Quaternion.FromToRotation(Vector3.up, chainSpan);
                Sprite chainArt = Art("PROP_Orleans_Drawbridge_Chain").FirstOrDefault();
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

            private Light2D AnimatedBonfire(Transform prop, float flameOffsetY, float flameScale, float intensity = 3.2f, float outerRadius = 7.6f, float phaseOffset = 0f)
            {
                Transform flame = Loop(prop, "VFX_BrazierFire_16f_Sheet.png", "BonfireFlame_16f", flameOffsetY);
                flame.localScale = new Vector3(flameScale, flameScale, 1f);
                if (flame.TryGetComponent(out AnimatedSpriteLoop2D loop))
                {
                    loop.framesPerSecond = 14f;
                    loop.initialPhaseOffset = phaseOffset;
                    if (loop.targetRenderer)
                        loop.targetRenderer.sortingOrder = 3;
                }
                return FireLightOnly(prop, 0f, flameOffsetY + 0.45f, intensity, outerRadius);
            }

            private Light2D FireLightOnly(Transform prop, float offsetX, float offsetY, float intensity = 2.8f, float outerRadius = 6.8f)
            {
                var light = Place(prop, "Warm Fire Light", prop.position.x + offsetX, prop.position.y + offsetY)
                    .gameObject.AddComponent<Light2D>();
                light.lightType = Light2D.LightType.Point;
                light.color = new Color(1f, 0.54f, 0.18f);
                light.intensity = intensity;
                light.falloffIntensity = 0.58f;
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
                light.color = new Color(1f, 0.54f, 0.18f);
                light.intensity = 3.0f;
                light.falloffIntensity = 0.58f;
                light.pointLightInnerRadius = 0.7f;
                light.pointLightOuterRadius = 6.6f;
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
                if (nmQuality != null) nmQuality.intValue = 2; // Accurate Sobel normal-map lighting!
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
                // Cool rain-wet slate tint integrates the stone Ares statue harmoniously with wet Gothic masonry
                if (shrine.TryGetComponent(out SpriteRenderer shrineSr))
                    shrineSr.color = new Color32(196, 206, 224, 255);
                Transform brazier = Prop(parent, "PROP_Orleans_Brazier", x + 2.55f, y);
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
