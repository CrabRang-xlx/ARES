#nullable disable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Combat.AgincourtV2;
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
    /// Idempotent builder & 8-screen 1080p GPU audit tool for Era 2 Final Boss Stage:
    /// "1415 Battle of Agincourt" — Assets/Scenes/Era2_Boss_Agincourt.unity.
    /// Features a 320u 8-screen storm-lashed French mudfield campaign with sharpened oak anti-cavalry stakes,
    /// mired baggage wagons, 2-tier archer scaffolds, a 7.5u flooded ravine chained drawbridge, 2 Ares Shrines,
    /// cinematic BossIntroDirector camera pan, two flanking animated English Longbow Stake Towers, and the
    /// monumental 2-phase Mounted -> Dismounted Iron Commander of Agincourt Boss.
    /// </summary>
    public static class AgincourtStageBuilderUtility
    {
        public const string StageId = "Era2_Boss_Agincourt";
        private const string Source = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
        public const string Destination = "Assets/Scenes/Era2_Boss_Agincourt.unity";
        private const string HeroEra2HiResDir = "Assets/Art/Era2/Hero/HiRes32";
        private const string StageArt = "Assets/Art/Era2/StageAgincourt";
        private const string BossArt = "Assets/Art/Era2/BossAgincourt";
        private const string AgincourtEnemyArt = "Assets/Art/Era2/Enemies/Agincourt";
        private const string OrleansStageArt = "Assets/Art/Era2/StageOrleans";
        private const string OrleansEnemyArt = "Assets/Art/Era2/Enemies/Orleans";
        private const string KeepEnemyArt = "Assets/Art/Era2/Enemies/BurningKeep";
        private const string AlesiaArt = "Assets/Art/Era1/StageAlesia";
        private const string PropsAnim = "Assets/Art/Era1/PropsAnim/";
        private const string PixelArt = "Assets/Art/Era1/StageGate2/FX_Pixel_Particle.png";
        private const string GeneratedRoot = "Agincourt 1415 Mudfield";
        private const float BankY = -2.89f;
        private const float MudStakesWaterY = -3.05f;
        private const float DeckY = 3.25f;
        private const int GroundLayer = 10;
        private const int DeckLayer = 11;

        [MenuItem("EpochOfWar/Build & Wire Era 2 Boss 1415 Agincourt")]
        public static void BuildAndWireAgincourtStage()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogWarning("[Agincourt] Save open scene changes before running the builder.");
                    return;
                }
            }

            ReimportAgincourtArt();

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
            GameObject atmosphere = Root("Environment_Thermopylae", "Environment_Agincourt");
            GameObject mudKillZone = Root("KillZone_AegeanAbyss", "KillZone_AgincourtMire");
            GameObject director = Root("BattlefieldStageDirector");
            GameObject canvas = Root("UI_HD_OverlayCanvas");
            Transform sky = atmosphere.transform.Find("Sky_SunsetOverscan") ?? atmosphere.transform.Find("BG_Sky_AgincourtStorm");
            Transform clouds = atmosphere.transform.Find("Sky_DriftingClouds") ?? atmosphere.transform.Find("BG_Agincourt_HighStormClouds");

            Material lit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_QuantizedLitSprite.mat");
            Material unlit = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/MAT_PixelUnlit.mat");
            if (!sky || !clouds || !lit || !unlit || !hero.TryGetComponent(out CombatHudController hud) ||
                !hero.TryGetComponent<HeroWeaponMovesetLibrary>(out _) || !hero.TryGetComponent<FervorSkillVfxBridge>(out _))
                throw new InvalidOperationException("[Agincourt] Missing verified combat foundation in template scene.");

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

            atmosphere.name = "Environment_Agincourt";
            sky.name = "BG_Sky_AgincourtStorm";
            clouds.name = "BG_Agincourt_HighStormClouds";

            var layout = new StageLayout(new GameObject(GeneratedRoot).transform, hero.transform, lit, unlit);
            PrepareAgincourtSkyAndClouds(sky, clouds, layout);
            layout.BuildRoutes();
            layout.BuildEnemies();
            AgincourtBossController boss = layout.BuildBossArena(camera.GetComponent<Camera>());

            // Swap Hero visual & 4-weapon moveset library to Era 2 Medieval Siege Knight (HiRes32)
            hero.name = "Hero_MedievalKnight";
            WireEra2HeroMovesets(hero);
            WireEra2HeroDefaults(hero, hud);
            hero.transform.position = new Vector3(6f, 0.04f, hero.transform.position.z);
            hero.transform.localScale = new Vector3(1.12f, 1.12f, 1f);

            ConfigureAgincourtStormLight(scene);
            ConfigureCamera(camera);
            ConfigureTelemetry(canvas, hud);
            ConfigureDirector(director, camera.GetComponent<Camera>(), sky, clouds, layout);

            mudKillZone.name = "KillZone_AgincourtMire";
            mudKillZone.transform.position = new Vector3(160f, layout.Stage.killZoneWorldY);
            mudKillZone.transform.localScale = Vector3.one;
            BoxCollider2D trigger = mudKillZone.GetComponent<BoxCollider2D>();
            trigger.offset = Vector2.zero;
            trigger.size = new Vector2(400f, 2f);
            trigger.isTrigger = true;
            if (!mudKillZone.TryGetComponent<KillZoneRespawnHandler>(out _))
                mudKillZone.AddComponent<KillZoneRespawnHandler>();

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

            Debug.Log($"[Agincourt] Built {Destination} with 8 screens, {layout.EnemyCount} vanguard spawns, and 2-Phase Boss '{boss.BossId}'.");
        }

        [MenuItem("EpochOfWar/Capture Era 2 Agincourt 8-Screen GPU Audit")]
        public static void CaptureAgincourtAudit()
        {
            string outDir = Environment.GetEnvironmentVariable("AGINCOURT_AUDIT_OUT_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = @"C:\Users\Administrator\.gemini\antigravity\brain\17cb991d-b1ca-42be-b577-9acc0d77719c\qa_agincourt";
            Directory.CreateDirectory(outDir);

            Scene scene = EditorSceneManager.OpenScene(Destination, OpenSceneMode.Single);
            Camera cam = Camera.main;
            if (!cam)
                throw new InvalidOperationException("[Agincourt] Missing Main Camera for audit capture.");
            var director = Object.FindAnyObjectByType<BattlefieldStageDirector>();
            GameObject hero = GameObject.Find("Hero_MedievalKnight") ?? GameObject.Find("Hero_RomanSpear");
            HeroAnimatorDriver driver = hero ? hero.GetComponent<HeroAnimatorDriver>() : null;
            SpriteRenderer heroSr = driver && driver.targetRenderer ? driver.targetRenderer : (hero ? hero.GetComponent<SpriteRenderer>() : null);
            Sprite originalHeroSprite = heroSr ? heroSr.sprite : null;
            var livingBackdrop = Object.FindAnyObjectByType<OrleansLivingBackdrop>();
            var boss = Object.FindAnyObjectByType<AgincourtBossController>();
            SpriteRenderer bossSr = boss ? boss.GetComponent<SpriteRenderer>() : null;
            Sprite originalBossSprite = bossSr ? bossSr.sprite : null;

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            (string file, float hx, float hy, float camX, string heroSheet, int heroFrame, string bossSheet, int bossFrame)[] shots =
            {
                ("live_agincourt_s1_mudroad_shrine.png", 14.0f, 0.04f, 20.0f, "CHAR_Hero_E2_OneHand_Idle_12f_Sheet.png", 0, null, 0),
                ("live_agincourt_s2_scaffolds_stakes.png", 56.0f, 0.04f, 60.0f, "CHAR_Hero_E2_Polearm_Idle_12f_Sheet.png", 0, null, 0),
                ("live_agincourt_s3_ravine_drawbridge.png", 86.5f, 0.04f, 94.0f, "CHAR_Hero_E2_Bow_RangedShot_12f_Sheet.png", 5, null, 0),
                ("live_agincourt_s4_timber_bastion_shrine.png", 134.0f, 0.04f, 140.0f, "CHAR_Hero_E2_Heavy_Idle_12f_Sheet.png", 0, null, 0),
                ("live_agincourt_s5_assault_walk_wagon.png", 180.0f, 0.04f, 182.0f, "CHAR_Hero_E2_Polearm_Idle_12f_Sheet.png", 2, null, 0),
                ("live_agincourt_s6_arena_approach.png", 214.0f, 0.94f, 218.0f, "CHAR_Hero_E2_OneHand_Idle_12f_Sheet.png", 0, null, 0),
                ("live_agincourt_s7_boss_phase1_mounted.png", 257.2f, 0.04f, 266.0f, "CHAR_Hero_E2_Polearm_Idle_12f_Sheet.png", 0, "BOSS_E2_Agincourt_Mounted_RearCommand_12f_Sheet.png", 6),
                ("live_agincourt_s8_boss_phase2_dismounted.png", 257.2f, 0.04f, 266.0f, "CHAR_Hero_E2_OneHand_Idle_12f_Sheet.png", 0, "BOSS_E2_Agincourt_Foot_GreatswordFury_16f_Sheet.png", 7)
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
                    if (bossSr && !string.IsNullOrEmpty(shot.bossSheet))
                    {
                        Sprite[] bFrames = LoadSheet($"{BossArt}/{shot.bossSheet}");
                        if (bFrames.Length > 0)
                            bossSr.sprite = bFrames[Mathf.Clamp(shot.bossFrame, 0, bFrames.Length - 1)];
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
                    Debug.Log($"[AgincourtAudit] Saved {shot.file} ({new FileInfo(path).Length} bytes)");
                }
            }
            finally
            {
                if (heroSr && originalHeroSprite)
                    heroSr.sprite = originalHeroSprite;
                if (bossSr && originalBossSprite)
                    bossSr.sprite = originalBossSprite;
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static void ReimportAgincourtArt()
        {
            string[] dirs = { StageArt, BossArt, AgincourtEnemyArt };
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

        private static void PrepareAgincourtSkyAndClouds(Transform sky, Transform clouds, StageLayout layout)
        {
            Sprite stormSky = layout.Art("BG_Sky_AgincourtV5_StormOvercast", "BG_Sky_AgincourtStorm").FirstOrDefault();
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
                    var tileGo = new GameObject($"AgincourtStormSkyTile_{i + 1}");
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

            // High thin storm clouds placed high at y=11.0u so distant Tramecourt woods & castles are NEVER occluded!
            Sprite highClouds = layout.Art("BG_Clouds_AgincourtV5_StormBanks", "BG_Agincourt_HighStormClouds").FirstOrDefault();
            if (clouds && highClouds)
            {
                SpriteRenderer source = clouds.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(sr => sr.sprite);
                Material cloudMat = source ? source.sharedMaterial : layout.Unlit;
                int sortLayer = source ? source.sortingLayerID : SortingLayer.NameToID("Sky");
                int sortOrder = source ? source.sortingOrder : -10;
                float cloudY = 8.8f;
                float tileW = highClouds.bounds.size.x;
                if (!clouds.TryGetComponent(out DriftingCloudLayer drift))
                    drift = clouds.gameObject.AddComponent<DriftingCloudLayer>();
                drift.driftSpeedUnitsPerSec = 0.85f;
                drift.tileWidthUnits = tileW;
                drift.pixelsPerUnit = 16;

                for (int i = clouds.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(clouds.GetChild(i).gameObject);
                clouds.position = Vector3.zero;
                clouds.localScale = Vector3.one;
                int idx = 0;
                for (float cx = -80f; cx < 420f + tileW; cx += tileW)
                {
                    var tileGo = new GameObject("AgincourtCloud_" + idx++);
                    tileGo.transform.SetParent(clouds, false);
                    tileGo.transform.position = new Vector3(cx - highClouds.bounds.min.x, cloudY, 0f);
                    tileGo.transform.localScale = Vector3.one;
                    var sr = tileGo.AddComponent<SpriteRenderer>();
                    sr.sprite = highClouds;
                    sr.sharedMaterial = cloudMat;
                    sr.sortingLayerID = sortLayer;
                    sr.sortingOrder = sortOrder;
                    sr.color = new Color(0.90f, 0.94f, 1f, 0.88f);
                }
            }
        }

        private static void ConfigureAgincourtStormLight(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Light2D light in root.GetComponentsInChildren<Light2D>(true))
                {
                    if (light.lightType != Light2D.LightType.Global)
                        continue;

                    light.gameObject.name = "GlobalLight2D_AgincourtStorm";
                    light.color = new Color(0.68f, 0.77f, 0.92f, 1f);
                    light.intensity = 0.66f;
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
            max.vector2Value = new Vector2(296f, max.vector2Value.y);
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
                copy.text = "ERA 2 AGINCOURT 1415  |  A/D Move  Space Jump  S Drop  J/LMB Combo  Shift Dash  Tab Weapon\n" +
                    "RMB/U Arbalest  |  E Volley (3-Wave)  |  Q Heal  R Enchant  C Linebreaker  V Edict  |  F Shrine  |  H Hide";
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
            director.flickeringBraziers = layout.Fires.ToArray();
            director.parallaxLayers = new[]
            {
                Parallax("Sky", sky, 0f, 0f),
                Parallax("Clouds", clouds, 0.05f, 0.40f),
                Parallax("BG3", layout.LivingBackdrop(camera), 0.14f, 0.86f),
                Parallax("BG2", layout.Backdrop("BG2_AgincourtLayer", "BG2_AgincourtV5_TramecourtWoods", "BG2"), 0.34f, 0.95f)
            };
            EditorUtility.SetDirty(director);

            if (!go.TryGetComponent(out AgincourtWindDirector windDirector))
                windDirector = go.AddComponent<AgincourtWindDirector>();
            windDirector.Configure(layout.HeroTransform ? layout.HeroTransform.GetComponent<HeroMovementController>() : null);
            if (!go.TryGetComponent(out AgincourtStormTheater stormTheater))
                stormTheater = go.AddComponent<AgincourtStormTheater>();
            stormTheater.Configure(layout.StormSilhouettes, new Vector2(191.0f, 0f), 5.0f);

            if (!go.TryGetComponent(out AgincourtV2EffectDirector fxDirector))
                fxDirector = go.AddComponent<AgincourtV2EffectDirector>();
            fxDirector.Configure(
                LoadSheet("Assets/Art/Era2/StageOrleans/VFX_Orleans_BodkinArrow_8f_Sheet.png"),
                LoadSheet(BossArt + "/VFX_Agincourt_LightningBolt_8f_Sheet.png"),
                layout.Unlit,
                layout.BossArenaWestLock,
                layout.BuiltBoss,
                layout.BuiltBossIntro);
            EditorUtility.SetDirty(fxDirector);

            if (!go.TryGetComponent(out AlesiaRampartVolleyRelay relay))
                relay = go.AddComponent<AlesiaRampartVolleyRelay>();
            var settings = new SerializedObject(relay);
            AssignSprites(settings.FindProperty("fireArrowFrames"), LoadSheet(PropsAnim + "VFX_FireArrow_16f_Sheet.png"));
            AssignSprites(settings.FindProperty("trenchArcherFrames"), Array.Empty<Sprite>());
            AssignTransforms(settings.FindProperty("trenchArcherSquads"), Array.Empty<Transform>());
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
            // Exact 10.0u-aligned mud road spans (110u + 220u, zero sliced culverts!) with 7.5u muddy ravine breach
            private const float RavineLeft = 100.0f;
            private const float RavineRight = 107.5f;

            private const string Road = "TILE_AgincourtV2_MudTrenchRoad";
            private const string Bastion = "TILE_AgincourtV2_MudTrenchRoad";
            private const string Catwalk = "PROP_Agincourt_TimberCatwalk";
            private const string MudStakes = "PROP_Agincourt_MudStakes";

            private readonly Transform root;
            private readonly Transform hero;
            private readonly Material lit;
            private readonly GameDataLoader data = GameDataLoader.LoadAll();
            private readonly Dictionary<string, string> artPaths = new Dictionary<string, string>(StringComparer.Ordinal);
            private readonly Dictionary<string, Sprite[]> artCache = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);
            private readonly Transform[] screens = new Transform[8];

            public List<Light2D> Fires { get; } = new List<Light2D>();
            public Material Unlit { get; }
            public StageData Stage { get; }
            public Transform HeroTransform => hero;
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

                foreach (string folder in new[] { StageArt, BossArt, AgincourtEnemyArt, OrleansStageArt, OrleansEnemyArt, KeepEnemyArt, AlesiaArt })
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

                Debug.LogWarning($"[Agincourt] Missing or unsliced art: {names[0]}.png.");
                artCache[names[0]] = Array.Empty<Sprite>();
                return artCache[names[0]];
            }

            public void BuildRoutes()
            {
                Transform terrain = Place(root, "Terrain");
                // === 1415 Agincourt V2 Open Mudfield + Lower Mud-Trench (0..236); Existing Boss Floor 236..327.5 UNTOUCHED! ===
                Ground(terrain, Road, "U1_WestMudField", -8.0f, 46.0f, 0.0f);
                TrenchCap(terrain, "U1_EastCap", 46.0f, 0.0f);

                // S2 Upper One-Way Dry Duckboard Planks (Layer 10, supports S+Space into Trench — ZERO sliced mud walls!)
                OneWayMudDeck(terrain, "U2-A", 46.0f, 54.0f, 0.0f);
                OneWayMudDeck(terrain, "U2-B", 54.0f, 60.0f, 0.0f);
                OneWayMudDeck(terrain, "U2-C", 60.0f, 66.5f, 0.0f);
                OneWayMudDeck(terrain, "U2-D", 66.5f, 72.0f, 0.0f);
                OneWayMudDeck(terrain, "U2-E", 72.0f, 76.0f, 0.0f);

                // S3 Approach + Binary Cheval-de-Frise Stake Gate (88.5..99.1) — thin OneWay decks keep LowerMudTrench continuously passable!
                OneWayMudDeck(terrain, "U3-A", 80.0f, 86.0f, 0.0f);
                OneWayMudDeck(terrain, "U3-B", 86.0f, 88.5f, 0.0f);
                OneWayMudDeck(terrain, "U3-C", 99.1f, 106.0f, 0.0f);
                OneWayMudDeck(terrain, "U3-D", 106.0f, 110.0f, 0.0f);
                OneWayMudDeck(terrain, "U3-E", 114.0f, 120.0f, 0.0f);

                // S4 LeeZone Wind-Sheltered Jump Chain (ALL spans over x=46..184 use thin OneWay decks so LowerMudTrench has full 3.0u headroom!)
                OneWayMudDeck(terrain, "U4-A", 120.0f, 126.0f, 0.0f);
                OneWayMudDeck(terrain, "U4-B", 131.0f, 137.0f, 0.0f);
                OneWayMudDeck(terrain, "U4-C", 142.0f, 148.0f, 0.0f);
                OneWayMudDeck(terrain, "U4-D_HighMud", 152.5f, 158.0f, 0.80f);
                SmoothMudSlope(terrain, "U4-Ramp", 158.0f, 0.80f, 164.0f, 0.0f);

                // S5 Tailwind Shortcut Gap (168..176) + Puddle Field (188..204)
                OneWayMudDeck(terrain, "U5-A", 164.0f, 165.5f, 0.0f);
                OneWayMudDeck(terrain, "U5-B", 165.5f, 168.0f, 0.0f);
                OneWayMudDeck(terrain, "U5-C", 176.0f, 180.0f, 0.0f);
                OneWayMudDeck(terrain, "U5-D", 180.0f, 184.0f, 0.0f);
                TrenchCap(terrain, "U5E_WestCap", 188.0f, 0.0f);
                Ground(terrain, Road, "U5-E_PuddleField", 188.0f, 204.0f, 0.0f);
                TrenchCap(terrain, "U5E_EastCap", 204.0f, 0.0f);

                // S6 Ridge Arena (204..236) with smooth walkable slopes & TrenchEndCaps -> Existing Untouched Boss Arena Floor (236..327.5)
                SmoothMudSlope(terrain, "U6-RampUp", 204.0f, 0.0f, 212.0f, 0.90f);
                TrenchCap(terrain, "U6Ridge_WestCap", 212.0f, 0.90f);
                Ground(terrain, Road, "U6-Ridge", 212.0f, 224.0f, 0.90f);
                TrenchCap(terrain, "U6Ridge_EastCap", 224.0f, 0.90f);
                SmoothMudSlope(terrain, "U6-RampDown", 224.0f, 0.90f, 229.5f, 0.0f);
                TrenchCap(terrain, "U6Flat_WestCap", 229.5f, 0.0f);
                Ground(terrain, Road, "U6-Flat", 229.5f, 236.0f, 0.0f);
                Ground(terrain, Road, "BossArenaFloor_ReadOnly", 236.0f, 327.5f, 0.0f);

                // Continuous Lower Mud Trench Floor (x=46..184, y=-3.00 -> 3.00u headroom for 2.74u Hero!) + Visible Smooth Exit Ramp (178..188.35)
                Ground(terrain, Road, "LowerMudTrench_Floor", 46.0f, 184.0f, -3.00f);
                TrenchCap(terrain, "LowerMudTrench_EastCap", 184.0f, -3.00f);
                SmoothMudSlope(terrain, "LowerMudTrench_ExitRamp", 178.0f, -3.00f, 188.35f, 0.0f);

                // Deep Mud Zones (0.55x grounded, with visible dark mud-mire overlays!) & Dry Deck Override (visible duckboard!)
                MudZone(terrain, "MudZone_S1", 18.0f, 27.0f, 0.0f, dryOverride: false);
                MudZone(terrain, "DryDeck_S1", 20.4f, 22.8f, 0.0f, dryOverride: true);
                MudZone(terrain, "MudZone_Trench", 46.0f, 184.0f, -3.00f, dryOverride: false);
                MudZone(terrain, "MudZone_S6Slope", 205.5f, 209.5f, 0.0f, dryOverride: false);

                Box(Place(terrain, "Right Arena Boundary", 314.0f, 6f), GroundLayer, new Vector2(0.5f, 16f));
                Box(Place(terrain, "Western Boundary", 0.5f, 6f), GroundLayer, new Vector2(0.5f, 16f));
                // Dynamic Boss Arena west lock (enabled ONLY once Boss intro/fight begins -> zero L17 pre-entry wall, zero 232..235.5 cheese!)
                Transform westLockGo = Place(terrain, "BossArenaWestLock", 236.0f, 6f);
                BossArenaWestLock = Box(westLockGo, GroundLayer, new Vector2(0.5f, 16f));
                BossArenaWestLock.enabled = false;
                Place(root, Stage.bottomBandType, 0f, Stage.waterLineWorldY);

                // Screen 1: Open Mudfield + Shattered Wagon + Archer Camp Tent + Supply Cart
                Transform s1 = screens[0];
                Prop(s1, "PROP_AgincourtV2_ShatteredWagon", 6.5f, 0f);
                Shrine(s1, "ShrineAres_Agincourt_Start", 10.5f, 0f);
                Prop(s1, "PROP_AgincourtV2_MuddyWarCampTent", 14.0f, 0f);
                Quiver(s1, 1, 18.2f, 0f);
                AnimatedBonfire(Prop(s1, "PROP_Agincourt_MudBonfire", 24.5f, 0f), 1.78f, 1.05f, 3.2f, 7.2f, 0.3f, -1);
                Prop(s1, "PROP_AgincourtV2_ChevalDeFrise", 30.5f, 0f);
                Prop(s1, "PROP_AgincourtV2_ArrowSupplyCart", 36.5f, 0f);

                // Screen 2: Dual-Route Mudfield + Real Oak Canopy Bough at x=64 + Bogged French Knight Banner deeply embedded in Trench
                Transform s2 = screens[1];
                Prop(s2, "PROP_AgincourtV2_ShatteredWagon", 56.5f, 0f);
                Prop(s2, "PROP_AgincourtV2_OakCanopyBough", 64.0f, 0f);
                Prop(s2, "PROP_AgincourtV2_BoggedKnightBanner", 65.5f, -3.15f);
                Quiver(s2, 2, 62.5f, 0f);

                // Screen 3: Binary Cheval-de-Frise Stake Gate (88.5..99.1) + Arrow Supply Cart + Mid Quiver
                Transform s3 = screens[2];
                BuildStakeGate(s3, "AgincourtStakeGate_S3", 88.5f, 99.1f, 0f);
                Quiver(s3, 3, 102.5f, 0f);
                AnimatedBonfire(Prop(s3, "PROP_Agincourt_MudBonfire", 100.2f, 0f), 1.78f, 1.05f, 3.2f, 7.2f, 1.1f, -1);
                Prop(s3, "PROP_AgincourtV2_ArrowSupplyCart", 104.2f, 0f);

                // Screen 4: Tramecourt Woods LeeZone + Grounded Watch Post in Trench Bay + Bogged Banner + Oak Boughs seated cleanly on decks
                Transform s4 = screens[3];
                Shrine(s4, "ShrineAres_Agincourt_Mid", 120.5f, 0f);
                Prop(s4, "PROP_AgincourtV2_MuddyWatchPost", 128.5f, -3.00f);
                Prop(s4, "PROP_AgincourtV2_OakCanopyBough", 133.5f, 0f);
                Prop(s4, "PROP_AgincourtV2_BoggedKnightBanner", 139.0f, -3.00f);
                Prop(s4, "PROP_AgincourtV2_OakCanopyBough", 153.5f, 0.80f);
                Quiver(s4, 4, 156.5f, 0.80f);

                // Screen 5: Tailwind Shortcut + Visible Puddle Lightning Field (188.5..193.5) + Spaced Shrine/Bonfire/Quiver
                Transform s5 = screens[4];
                Prop(s5, "PROP_AgincourtV2_ShatteredWagon", 181.5f, 0f);
                BuildConductivePuddle(s5, 191.0f, 0f, 5.2f);
                Prop(s5, "PROP_AgincourtV2_MuddyWarCampTent", 194.2f, 0f);
                AnimatedBonfire(Prop(s5, "PROP_Agincourt_MudBonfire", 196.2f, 0f), 1.78f, 1.05f, 3.2f, 7.2f, 2.0f, -1);
                Shrine(s5, "ShrineAres_Agincourt_S5", 199.5f, 0f);
                Quiver(s5, 5, 189.2f, 0f);

                // Screen 6: Ridge Commander Arena + Flat-Seated WatchPost + Non-Blocking S6 Visual Passage Marker at x=230.4!
                Transform s6 = screens[5];
                Prop(s6, "PROP_AgincourtV2_MuddyWatchPost", 215.2f, 0.90f);
                Prop(s6, "PROP_AgincourtV2_OakCanopyBough", 214.0f, 0.90f);
                Transform s6Gate = Place(s6, "AgincourtStageGate_S6", 230.4f, 0f);
                SpriteRenderer gateSr = Renderer(s6Gate, Art("PROP_AgincourtV2_ChevalDeFrise").FirstOrDefault(), lit, "PlayBack", 2);
                BoxCollider2D gateCol = Box(s6Gate, GroundLayer, new Vector2(1.2f, 4.8f));
                gateCol.offset = new Vector2(0f, 2.4f);
                s6Gate.gameObject.AddComponent<AgincourtStageGate>().Configure(gateCol, gateSr, hero);
                StormSilhouettes = BuildStormSilhouettes(terrain);
            }

            public GameObject[] StormSilhouettes { get; private set; } = Array.Empty<GameObject>();
            public BoxCollider2D BossArenaWestLock { get; private set; }
            public AgincourtBossController BuiltBoss { get; private set; }
            public BossIntroDirector BuiltBossIntro { get; private set; }

            private void GroundedOakTree(Transform parent, float x, float canopyY, float floorY)
            {
                Prop(parent, "PROP_AgincourtV2_OakCanopyBough", x, canopyY);
                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (px && canopyY > floorY + 0.2f)
                {
                    float h = canopyY - floorY + 0.4f;
                    Transform trunk = Place(parent, $"OakTrunkSupport_{x:0}", x, floorY + h * 0.5f);
                    var sr = Renderer(trunk, px, lit, "PlayBack", -1);
                    sr.color = new Color32(46, 36, 28, 255);
                    trunk.localScale = new Vector3(1.15f / (px.bounds.size.x * 0.75f), h / (px.bounds.size.y * 0.75f), 1f);
                }
            }

            private void BuildConductivePuddle(Transform parent, float centerX, float y, float width)
            {
                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (!px) return;
                Transform puddle = Place(parent, "S5_ConductivePuddleVisual", centerX, y + 0.04f);
                var sr = Renderer(puddle, px, Unlit, "Play", 3);
                sr.color = new Color32(68, 92, 118, 210);
                puddle.localScale = new Vector3(width / (px.bounds.size.x * 0.75f), 0.16f / (px.bounds.size.y * 0.75f), 1f);
            }

            private GameObject[] BuildStormSilhouettes(Transform parent)
            {
                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (!px) return Array.Empty<GameObject>();
                var list = new List<GameObject>(3);
                foreach (float sx in new[] { 96f, 156f, 191f })
                {
                    Transform flash = Place(parent, $"StormSkyFlash_{sx:0}", sx, 8.5f);
                    var sr = Renderer(flash, px, Unlit, "BG3", 4);
                    sr.color = new Color32(190, 218, 255, 48);
                    flash.localScale = new Vector3(44f / (px.bounds.size.x * 0.75f), 18f / (px.bounds.size.y * 0.75f), 1f);
                    flash.gameObject.SetActive(false);
                    list.Add(flash.gameObject);
                }
                return list.ToArray();
            }

            private void TrenchCap(Transform parent, string name, float x, float y)
            {
                Sprite cap = Art("PROP_AgincourtV2_TrenchEndCap").FirstOrDefault();
                if (!cap) return;
                Transform tf = Place(parent, name, x, y);
                Renderer(tf, cap, lit, "Play", 2);
            }

            private void SmoothMudSlope(Transform parent, string name, float x0, float y0, float x1, float y1)
            {
                float midX = (x0 + x1) * 0.5f;
                float midY = (y0 + y1) * 0.5f;
                float halfW = (x1 - x0) * 0.5f;
                float halfH = (y1 - y0) * 0.5f;
                Transform slope = Place(parent, name, midX, midY);
                slope.gameObject.layer = GroundLayer;
                slope.gameObject.AddComponent<EdgeCollider2D>().points = new[]
                {
                    new Vector2(-halfW, -halfH), new Vector2(halfW, halfH)
                };
                // Visual duckboard ramp bridging smoothly between heights
                Sprite plank = Art("TILE_AgincourtV2_DuckboardPlank").FirstOrDefault();
                if (plank)
                {
                    float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
                    float angle = Mathf.Atan2(y1 - y0, x1 - x0) * Mathf.Rad2Deg;
                    Transform vis = Place(slope, name + "_Visual", midX, midY);
                    vis.localRotation = Quaternion.Euler(0f, 0f, angle);
                    SpriteRenderer sr = Renderer(vis, plank, lit, "Play", 1);
                    sr.drawMode = SpriteDrawMode.Sliced;
                    sr.size = new Vector2(len, plank.bounds.size.y);
                }
            }

            private void OneWayMudDeck(Transform parent, string name, float left, float right, float y)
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
                // L13: Bespoke 9-slice V5 Rain-Slick Duckboard Plank (ZERO sliced mud trench walls!)
                Sprite tile = Art("TILE_AgincourtV2_DuckboardPlank").FirstOrDefault();
                SpriteRenderer sr = Renderer(deck, tile, lit, "Play", 1);
                if (tile)
                {
                    sr.drawMode = SpriteDrawMode.Sliced;
                    sr.size = new Vector2(width, tile.bounds.size.y);
                }
                // Grounded oak support posts connecting upper trench duckboard cleanly down to trench floor (y=-3.00)
                Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                if (px)
                {
                    float postH = Mathf.Max(0.8f, y - (-3.00f));
                    foreach (float pxX in new[] { left + 0.35f, right - 0.35f })
                    {
                        Transform post = Place(parent, name + "_TimberPost", pxX, y - postH * 0.5f);
                        var pSr = Renderer(post, px, lit, "PlayBack", 0);
                        pSr.color = new Color32(58, 42, 32, 255);
                        post.localScale = new Vector3(0.32f / px.bounds.size.x, postH / px.bounds.size.y, 1f);
                    }
                }
            }

            private void MudZone(Transform parent, string name, float left, float right, float y, bool dryOverride)
            {
                float width = right - left;
                Transform z = Place(parent, name, (left + right) * 0.5f, y + 0.7f);
                BoxCollider2D col = Box(z, GroundLayer, new Vector2(width, 1.8f));
                col.isTrigger = true;
                z.gameObject.AddComponent<AgincourtMudZone>().Configure(dryOverride, 0.55f);

                if (dryOverride)
                {
                    // Render visible dry wooden duckboard plank over DryDeck_S1 so players clearly see the safe footing!
                    Sprite plank = Art("TILE_AgincourtV2_DuckboardPlank").FirstOrDefault();
                    if (plank)
                    {
                        Transform vis = Place(z, name + "_DryPlank", (left + right) * 0.5f, y + 0.04f);
                        SpriteRenderer sr = Renderer(vis, plank, lit, "Play", 3);
                        sr.drawMode = SpriteDrawMode.Sliced;
                        sr.size = new Vector2(width, plank.bounds.size.y);
                    }
                }
                else
                {
                    // Render visible dark wet mud-mire slick across mud zones so slowdown areas read immediately!
                    Sprite px = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);
                    if (px)
                    {
                        Transform mire = Place(z, name + "_MireVisual", (left + right) * 0.5f, y + 0.03f);
                        var sr = Renderer(mire, px, lit, "Play", 2);
                        sr.color = new Color32(42, 30, 22, 215);
                        mire.localScale = new Vector3(width / (px.bounds.size.x * 0.75f), 0.16f / (px.bounds.size.y * 0.75f), 1f);
                    }
                }
            }

            private void BuildStakeGate(Transform parent, string name, float leftX, float rightX, float y)
            {
                float span = rightX - leftX;
                Transform gateRoot = Place(parent, name, leftX, y);
                Transform pivot = Place(gateRoot, "StakeGatePivot", leftX, y);
                Transform vis = Place(pivot, "StakeGateVisual", leftX + 0.4f, y);
                Renderer(vis, Art("PROP_AgincourtV2_ChevalDeFrise").FirstOrDefault(), lit, "Play", 5);

                // Full-span lowered duckboard-stake bridge visual (eliminates 7.6u invisible air bridge!)
                Transform bridgeVis = Place(gateRoot, "StakeLaidBridgeVisual", leftX + span * 0.5f, y);
                Sprite plank = Art("TILE_AgincourtV2_DuckboardPlank").FirstOrDefault();
                if (plank)
                {
                    SpriteRenderer bsr = Renderer(bridgeVis, plank, lit, "Play", 3);
                    bsr.drawMode = SpriteDrawMode.Sliced;
                    bsr.size = new Vector2(span, plank.bounds.size.y);
                }
                bridgeVis.gameObject.SetActive(false);

                // Pixel-art hemp rope & pulley anchor on the approach side (zero flat yellow debug primitive!)
                GameObject knotVis = Place(gateRoot, "StakeRopeKnotVisual", leftX - 0.65f, y + 0.85f).gameObject;
                Sprite ropePulley = Art("PROP_Alesia_Drawbridge_Pulley").FirstOrDefault();
                Sprite ropeArt = Art("PROP_Alesia_Drawbridge_Rope").FirstOrDefault();
                if (ropePulley)
                    Renderer(knotVis.transform, ropePulley, lit, "PlayFront", 6);
                if (ropeArt)
                {
                    Transform ropeStrand = Place(knotVis.transform, "StakeRopeStrand", leftX - 0.30f, y + 0.85f);
                    ropeStrand.localPosition = new Vector3(0.35f, 0f, 0f);
                    ropeStrand.localRotation = Quaternion.Euler(0f, 0f, 76f);
                    Renderer(ropeStrand, ropeArt, lit, "PlayFront", 5);
                }

                Transform coverObj = Place(gateRoot, "StakeCoverCollider", leftX + 0.2f, y + 0.65f);
                BoxCollider2D coverCol = Box(coverObj, GroundLayer, new Vector2(1.0f, 1.3f));
                Transform bridgeObj = Place(gateRoot, "StakeBridgeCollider", leftX + span * 0.5f, y);
                BoxCollider2D bridgeCol = Box(bridgeObj, GroundLayer, new Vector2(span, 0.45f));
                bridgeCol.offset = new Vector2(0f, -0.225f);
                bridgeCol.enabled = false;

                BoxCollider2D ropeKnot = Box(gateRoot, LayerMask.NameToLayer("Enemy"), new Vector2(2.2f, 2.0f));
                ropeKnot.offset = new Vector2(-0.85f, 0.9f);
                ropeKnot.isTrigger = true;
                gateRoot.gameObject.AddComponent<AgincourtStakeGate>().Configure(pivot, coverCol, bridgeCol, 0.65f, bridgeVis.gameObject, knotVis);
            }

            public AgincourtBossController BuildBossArena(Camera camera)
            {
                Transform arena = screens[6];
                // Symmetrical 40u Boss Arena centered at x=266 (viewport 246..286):
                // Both Flanking Longbow Stake Towers (250 & 282), both Bonfires (254 & 278),
                // Pavilion recessed cleanly between Hero (257.2) and Boss (273.5) with ZERO silhouette collision!
                Transform pavilion = Prop(arena, "PROP_Agincourt_RoyalPavilion", 264.0f);
                if (pavilion.TryGetComponent(out SpriteRenderer pavSr))
                    pavSr.color = new Color32(198, 204, 220, 255);
                AnimatedBonfire(Prop(arena, "PROP_Agincourt_MudBonfire", 254.0f), 1.82f, 1.25f, 4.2f, 9.4f, 0.9f, -1);
                AnimatedBonfire(Prop(arena, "PROP_Agincourt_MudBonfire", 278.0f), 1.82f, 1.25f, 4.2f, 9.4f, 2.4f, -1);
                Prop(arena, "PROP_Agincourt_Banners", 247.5f);
                Prop(arena, "PROP_Agincourt_Banners", 284.5f);
                Prop(arena, "PROP_Agincourt_StakePalisade", 293.0f);

                // Two visible flanking animated English Longbow Stake Towers framed cleanly inside the 40u Boss Arena!
                Sprite[] towerFrames = Art("PROP_Agincourt_LongbowTower_12f_Sheet");
                Transform leftTowerGo = Place(arena, "Agincourt_LongbowTower_West", 250.0f, 0f);
                SpriteRenderer leftTowerSr = Renderer(leftTowerGo, towerFrames.FirstOrDefault(), lit, "PlayBack", 2);
                leftTowerSr.flipX = false; // Faces right into arena

                Transform rightTowerGo = Place(arena, "Agincourt_LongbowTower_East", 282.0f, 0f);
                SpriteRenderer rightTowerSr = Renderer(rightTowerGo, towerFrames.FirstOrDefault(), lit, "PlayBack", 2);
                rightTowerSr.flipX = true; // Faces left into arena

                // Monumental 2-Phase Iron Commander of Agincourt Boss cleanly to the right of Pavilion (zero overlap!)
                Transform bossGo = Place(arena, "Boss_E2_Agincourt_IronCommander", 273.5f, 0.04f);
                Sprite[] mountedIdle = Art("BOSS_E2_Agincourt_Mounted_Idle_12f_Sheet");
                SpriteRenderer bossSr = Renderer(bossGo, mountedIdle.FirstOrDefault(), lit, "Play", 12);
                bossSr.flipX = true; // Faces left toward player!

                BoxCollider2D bossCol = Box(bossGo, LayerMask.NameToLayer("Enemy"), new Vector2(3.6f, 5.2f));
                bossCol.offset = new Vector2(0f, 2.6f);

                var boss = bossGo.gameObject.AddComponent<AgincourtBossController>();
                var so = new SerializedObject(boss);
                so.FindProperty("bossId").stringValue = "boss_e2_agincourt";
                so.FindProperty("playerTarget").objectReferenceValue = hero;
                so.FindProperty("bodyRenderer").objectReferenceValue = bossSr;
                so.FindProperty("arenaMinX").floatValue = 236.0f;
                so.FindProperty("arenaMaxX").floatValue = 296.0f;
                so.FindProperty("groundY").floatValue = 0.04f;
                AssignSprites(so.FindProperty("mountedIdleFrames"), mountedIdle);
                AssignSprites(so.FindProperty("mountedChargeFrames"), Art("BOSS_E2_Agincourt_Mounted_Charge_12f_Sheet"));
                AssignSprites(so.FindProperty("mountedRearCommandFrames"), Art("BOSS_E2_Agincourt_Mounted_RearCommand_12f_Sheet"));
                AssignSprites(so.FindProperty("mountedTrampleSlamFrames"), Art("BOSS_E2_Agincourt_Mounted_TrampleSlam_12f_Sheet"));
                AssignSprites(so.FindProperty("footIdleFrames"), Art("BOSS_E2_Agincourt_Foot_Idle_12f_Sheet"));
                AssignSprites(so.FindProperty("footWalkFrames"), Art("BOSS_E2_Agincourt_Foot_Walk_12f_Sheet"));
                AssignSprites(so.FindProperty("footGreatswordFuryFrames"), Art("BOSS_E2_Agincourt_Foot_GreatswordFury_16f_Sheet"));
                AssignSprites(so.FindProperty("footMudSlamFrames"), Art("BOSS_E2_Agincourt_Foot_MudSlam_16f_Sheet"));
                AssignSprites(so.FindProperty("footHurtFrames"), Art("BOSS_E2_Agincourt_Foot_Hurt_12f_Sheet"));
                AssignSprites(so.FindProperty("footDeathFrames"), Art("BOSS_E2_Agincourt_Foot_Death_16f_Sheet"));
                SerializedProperty towersProp = so.FindProperty("flankingLongbowTowers");
                towersProp.arraySize = 2;
                towersProp.GetArrayElementAtIndex(0).objectReferenceValue = leftTowerSr;
                towersProp.GetArrayElementAtIndex(1).objectReferenceValue = rightTowerSr;
                AssignSprites(so.FindProperty("longbowTowerFrames"), towerFrames);
                AssignSprites(so.FindProperty("bodkinArrowFrames"), Art("VFX_Orleans_BodkinArrow_8f_Sheet"));
                AssignSprites(so.FindProperty("mudShockwaveFrames"), Art("VFX_Agincourt_MudShockwave_12f_Sheet"));
                AssignSprites(so.FindProperty("mudGeyserFrames"), Art("VFX_Agincourt_MudGeyser_12f_Sheet"));
                AssignSprites(so.FindProperty("lightningBoltFrames"), Art("VFX_Agincourt_LightningBolt_8f_Sheet"));
                so.FindProperty("vfxMaterial").objectReferenceValue = Unlit;
                so.ApplyModifiedPropertiesWithoutUndo();

                // Cinematic Boss Intro Director (triggers cleanly inside arena at x=238 so Hero is never trapped outside!)
                Transform introGo = Place(arena, "Agincourt_BossIntroDirector", 238.0f, 0f);
                var intro = introGo.gameObject.AddComponent<BossIntroDirector>();
                var introSo = new SerializedObject(intro);
                introSo.FindProperty("triggerX").floatValue = 238.0f;
                introSo.FindProperty("heroTransform").objectReferenceValue = hero;
                introSo.FindProperty("mainCamera").objectReferenceValue = camera;
                introSo.FindProperty("agincourtBoss").objectReferenceValue = boss;
                introSo.FindProperty("introLocPrefix").stringValue = "boss.boss_e2_agincourt.intro.";
                introSo.FindProperty("panTargetPos").vector2Value = new Vector2(266.0f, 3.8f);
                introSo.FindProperty("introDurationSec").floatValue = 5.8f;
                introSo.FindProperty("extendedMultiBeatIntro").boolValue = true;
                introSo.FindProperty("battleSubtitle").stringValue = "1415 年 10 月 25 日 · 法兰西北部 · 阿金库尔泥地";
                introSo.FindProperty("bossTitlePrimary").stringValue = "阿金库尔铁甲统帅";
                introSo.FindProperty("bossTitleSecondary").stringValue = "重铠铁骑 · 英格兰长弓阵列之主";
                introSo.FindProperty("quoteText").stringValue = "“暴雨与泥泞之中，唯有紫杉长弓与钢铁意志不倒。”";
                introSo.ApplyModifiedPropertiesWithoutUndo();

                BuiltBoss = boss;
                BuiltBossIntro = intro;
                return boss;
            }

            public Transform Backdrop(string label, string art, string sortingLayer)
            {
                Transform layer = Place(root, label, 0f, BankY);
                Sprite sprite = Art(art).FirstOrDefault();
                if (!sprite) return layer;

                float width = sprite.rect.width / sprite.pixelsPerUnit;
                for (float left = -40f; left < 360f; left += width)
                {
                    Transform tile = Place(layer, label + " Tile", left + width * 0.5f, BankY);
                    Renderer(tile, sprite, Unlit, sortingLayer, 0);
                }
                return layer;
            }

            public Transform LivingBackdrop(Camera camera)
            {
                Transform layer = Backdrop("BG3_AgincourtLayer", "BG3_AgincourtV5_EnglishRidge", "BG3");
                Sprite pixel = AssetDatabase.LoadAssetAtPath<Sprite>(PixelArt);

                var living = layer.gameObject.AddComponent<OrleansLivingBackdrop>();
                var settings = new SerializedObject(living);
                AssignSprites(settings.FindProperty("smokeFrames"), Array.Empty<Sprite>());
                AssignSprites(settings.FindProperty("fireBoulderFrames"), Array.Empty<Sprite>());
                AssignSprites(settings.FindProperty("rainCurtainFrames"), Art("VFX_Orleans_RainCurtain_12f_Sheet"));
                settings.FindProperty("pixelSprite").objectReferenceValue = pixel;
                settings.FindProperty("unlitMaterial").objectReferenceValue = Unlit;
                settings.FindProperty("trackedCamera").objectReferenceValue = camera;
                settings.FindProperty("weatherTint").colorValue = new Color(0.84f, 0.91f, 1f, 0.36f);
                settings.FindProperty("weatherFps").floatValue = 20f;
                AssignTransforms(settings.FindProperty("smokeAnchors"), Array.Empty<Transform>());
                AssignTransforms(settings.FindProperty("fireGlowAnchors"), Array.Empty<Transform>());
                settings.FindProperty("distantSiegeLaunchPairs").arraySize = 0;
                settings.ApplyModifiedPropertiesWithoutUndo();
                living.SyncRainToCamera(new Vector3(20f, 3.35f, 0f), 0f);
                return layer;
            }

            public void BuildEnemies()
            {
                // S1: Mudfield hound & stake ambusher tutorial
                SpawnModular(1, "enm_e2_ag_mud_hound", AgincourtV2EnemyArchetype.MudHound, 0.04f, 28.0f);
                SpawnModular(1, "enm_e2_ag_stake_ambusher", AgincourtV2EnemyArchetype.StakeAmbusher, 0.04f, 36.0f);

                // S2: Dual-route mudfield + canopy scout perched on oak bough + trench billhooker (y=-2.96 on -3.00 floor!)
                SpawnModular(2, "enm_e2_ag_mud_hound", AgincourtV2EnemyArchetype.MudHound, 0.04f, 58.0f);
                SpawnModular(2, "enm_e2_ag_canopy_scout", AgincourtV2EnemyArchetype.CanopyScout, 4.9f, 64.0f);
                SpawnModular(2, "enm_e2_ag_stake_ambusher", AgincourtV2EnemyArchetype.StakeAmbusher, -2.96f, 70.0f);

                // S3: Stake gate & signal bannerman volley + trench billhooker
                SpawnModular(3, "enm_e2_ag_stake_ambusher", AgincourtV2EnemyArchetype.StakeAmbusher, -2.96f, 91.0f);
                SpawnModular(3, "enm_e2_ag_longbow_bearer", AgincourtV2EnemyArchetype.SignalBannerman, 0.04f, 101.5f);

                // S4: Tramecourt Woods LeeZone canopy scouts (aligned with grounded Oak Boughs at 133.5 & 153.5!) + trench billhooker + bannerman
                SpawnModular(4, "enm_e2_ag_canopy_scout", AgincourtV2EnemyArchetype.CanopyScout, 4.9f, 133.5f);
                SpawnModular(4, "enm_e2_ag_stake_ambusher", AgincourtV2EnemyArchetype.StakeAmbusher, -2.96f, 145.0f);
                SpawnModular(4, "enm_e2_ag_canopy_scout", AgincourtV2EnemyArchetype.CanopyScout, 5.7f, 153.5f);
                SpawnModular(4, "enm_e2_ag_longbow_bearer", AgincourtV2EnemyArchetype.SignalBannerman, 0.84f, 156.2f);

                // S5: Puddle lightning bannermen + trench billhooker
                SpawnModular(5, "enm_e2_ag_longbow_bearer", AgincourtV2EnemyArchetype.SignalBannerman, 0.04f, 166.2f);
                SpawnModular(5, "enm_e2_ag_stake_ambusher", AgincourtV2EnemyArchetype.StakeAmbusher, -2.96f, 175.0f);
                SpawnModular(5, "enm_e2_ag_longbow_bearer", AgincourtV2EnemyArchetype.SignalBannerman, 0.04f, 190.5f);

                // S6: Rain Commander Elite + Leashed Squad (strictly <= 224.5, ZERO overlap with Boss arena x>=236!)
                SpawnModular(6, "enm_e2_ag_stake_ambusher", AgincourtV2EnemyArchetype.StakeAmbusher, 0.94f, 213.5f, leashS6: true);
                SpawnModular(6, "enm_e2_ag_canopy_scout", AgincourtV2EnemyArchetype.CanopyScout, 5.8f, 214.0f, leashS6: true);
                SpawnModular(6, "enm_e2_ag_mud_hound", AgincourtV2EnemyArchetype.MudHound, 0.94f, 216.5f, leashS6: true);
                SpawnModular(6, "enm_e2_ag_mud_hound", AgincourtV2EnemyArchetype.MudHound, 0.94f, 219.0f, leashS6: true);
                SpawnModular(6, "enm_e2_ag_elite_rain_commander", AgincourtV2EnemyArchetype.RainCommander, 0.94f, 221.0f, leashS6: true);
                SpawnModular(6, "enm_e2_ag_longbow_bearer", AgincourtV2EnemyArchetype.SignalBannerman, 0.94f, 222.5f, leashS6: true);
            }

            private void SpawnModular(int screen, string enemyId, AgincourtV2EnemyArchetype archetype, float y, float x, bool leashS6 = false)
            {
                EnemyData enemy = data.GetEnemy(enemyId);
                if (enemy == null)
                    throw new InvalidOperationException($"[Agincourt] Missing enemy data '{enemyId}' in enemies.json.");

                string label = enemy.isElite ? "E2_Elite_RainCommander" : $"{enemy.spriteId}_{x:0}";
                Transform go = Place(screens[screen - 1], label, x, y);
                Sprite[] idle = Clip(enemy, "Idle", 12);
                SpriteRenderer renderer = Renderer(go, idle.FirstOrDefault(), lit, "Play", enemy.isElite ? 11 : 9);
                renderer.flipX = true;

                var body = go.gameObject.AddComponent<Rigidbody2D>();
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.constraints = RigidbodyConstraints2D.FreezeRotation;
                if (archetype == AgincourtV2EnemyArchetype.CanopyScout)
                    body.gravityScale = 0f;

                Vector2 size = archetype switch
                {
                    AgincourtV2EnemyArchetype.RainCommander => new Vector2(1.50f, 3.30f),
                    AgincourtV2EnemyArchetype.MudHound => new Vector2(1.65f, 1.30f),
                    AgincourtV2EnemyArchetype.SignalBannerman => new Vector2(1.20f, 3.20f),
                    AgincourtV2EnemyArchetype.StakeAmbusher => new Vector2(1.50f, 1.90f),
                    _ => new Vector2(1.10f, 2.10f)
                };
                Box(go, LayerMask.NameToLayer("Enemy"), size).offset = new Vector2(0f, size.y * 0.5f);

                EnemyMotorKind motor = archetype switch
                {
                    AgincourtV2EnemyArchetype.MudHound => EnemyMotorKind.Walk,
                    AgincourtV2EnemyArchetype.CanopyScout => EnemyMotorKind.CanopyAnchor,
                    _ => EnemyMotorKind.Stationary
                };
                WeakPointTag wp = archetype switch
                {
                    AgincourtV2EnemyArchetype.SignalBannerman => WeakPointTag.SignalBanner,
                    _ => WeakPointTag.None
                };

                var actor = go.gameObject.AddComponent<ModularEnemyActor>();
                actor.Configure(enemy.id, motor, enemy.maxHp, enemy.goldFirstClear, enemy.isElite, wp, false, hero);
                var actorSo = new SerializedObject(actor);
                actorSo.FindProperty("spriteRenderer").objectReferenceValue = renderer;
                actorSo.ApplyModifiedPropertiesWithoutUndo();

                var anim = go.gameObject.AddComponent<ModularEnemyAnimator>();
                var animSo = new SerializedObject(anim);
                animSo.FindProperty("targetRenderer").objectReferenceValue = renderer;
                AssignSprites(animSo.FindProperty("idleFrames"), idle);
                AssignSprites(animSo.FindProperty("walkFrames"), Clip(enemy, "Walk", 12));
                AssignSprites(animSo.FindProperty("attackFrames"), Clip(enemy, "Attack", enemy.isElite ? 16 : 12));
                AssignSprites(animSo.FindProperty("hurtFrames"), Clip(enemy, "Hurt", 12));
                AssignSprites(animSo.FindProperty("deathFrames"), Clip(enemy, "Death", enemy.isElite ? 16 : 12));
                if (archetype == AgincourtV2EnemyArchetype.RainCommander)
                    AssignSprites(animSo.FindProperty("ventFrames"), Clip(enemy, "Vent", 16));
                animSo.ApplyModifiedPropertiesWithoutUndo();

                var boot = go.gameObject.AddComponent<AgincourtV2ArchetypeBootstrap>();
                Sprite[] scoutArrows = archetype == AgincourtV2EnemyArchetype.CanopyScout ? Art("VFX_Orleans_BodkinArrow_8f_Sheet") : null;
                boot.ConfigureArchetype(archetype, enemy.isElite ? 22f : 16f, leashS6, scoutArrows);
                EnemyCount++;
            }

            private void Spawn(int screen, string enemyId, float y, params float[] positions)
            {
                EnemyData enemy = data.GetEnemy(enemyId);
                if (enemy == null)
                    throw new InvalidOperationException($"[Agincourt] Missing enemy data '{enemyId}' in enemies.json.");

                foreach (float x in positions)
                {
                    string label = $"{enemy.spriteId}_{x:0}";
                    Transform go = Place(screens[screen - 1], label, x, y);
                    // Normalize taller Orléans foot soldiers eye-to-eye with Hero; Burning Keep soldiers are already 38-41px native!
                    if (enemy.faction == "Era2_Orleans")
                        go.localScale = new Vector3(0.86f, 0.86f, 1f);
                    Sprite[] idle = Clip(enemy, "Idle", 12);
                    SpriteRenderer renderer = Renderer(go, idle.FirstOrDefault(), lit, "Play", 9);
                    renderer.flipX = true;

                    var body = go.gameObject.AddComponent<Rigidbody2D>();
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    body.constraints = RigidbodyConstraints2D.FreezeRotation;
                    var size = new Vector2(0.88f, 2.45f);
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
                    AssignSprites(anim.FindProperty("idleFrames"), idle);
                    AssignSprites(anim.FindProperty("walkFrames"), Clip(enemy, "Walk", 12, "Run"));
                    if (enemy.frontShielded)
                    {
                        Sprite[] guard = Clip(enemy, "Guard", 12);
                        AssignSprites(anim.FindProperty("guardFrames"), guard);
                        AssignSprites(anim.FindProperty("shieldBlockFrames"), guard);
                    }
                    AssignSprites(anim.FindProperty("attackFrames"), Clip(enemy, "Attack", 12));
                    AssignSprites(anim.FindProperty("hurtFrames"), Clip(enemy, "Hurt", 12));
                    AssignSprites(anim.FindProperty("deathFrames"), Clip(enemy, "Death", 12));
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
                Transform tower = Prop(parent, "PROP_Agincourt_ArcherScaffold", x);
                Transform rail = Place(tower, "PROP_Agincourt_ArcherScaffold_FrontRail", x, 0f);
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
                Sprite leaf = Art("PROP_Orleans_Drawbridge_Leaf").FirstOrDefault();
                if (leaf)
                {
                    float segLen = leaf.bounds.size.x;
                    float secondStartX = Mathf.Max(0f, leafWidth - segLen);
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

                Transform pulley = Place(bridge, "PROP_Orleans_Drawbridge_Pulley", hingeX - 1.05f, deckY);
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

            private Light2D AnimatedBonfire(Transform prop, float flameOffsetY, float flameScale, float intensity = 3.4f, float outerRadius = 8.0f, float phaseOffset = 0f, int sortingOrder = -1)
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

            private Light2D FireLightOnly(Transform prop, float offsetX, float offsetY, float intensity = 3.2f, float outerRadius = 7.6f)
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
                if (shrine.TryGetComponent(out SpriteRenderer shrineSr))
                    shrineSr.color = new Color32(194, 206, 224, 255);
                Transform brazier = Prop(parent, "PROP_Orleans_Brazier", x + 2.55f, y);
                var (flame, light) = Fire(brazier, 0.96f);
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
