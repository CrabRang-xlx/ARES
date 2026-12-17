using System;
using System.IO;
using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Player;
using EpochOfWar.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace EpochOfWar.Editor
{
    /// <summary>
    /// Idempotent batchmode / menu utility that wires verified Gate 3 runtime components,
    /// multi-weapon Hero animation sets (Polearm / OneHand / Heavy / BowCrossbow),
    /// interactive AresStatueSavepoints, KillZoneRespawnHandler, and the Era 1 Thermopylae
    /// enemy garrison + Stage-End Immortal Centurion Elite into the active Thermopylae scene.
    /// </summary>
    public static class EpochStageWireUtility
    {
        private const string ScenePath = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
        private const string HeroNativeDir = "Assets/Art/Era1/Hero/Native16";
        private const string HeroHiResDir = "Assets/Art/Era1/Hero/HiRes32";
        private const string UiArtDir = "Assets/Art/Era1/UI";
        private const string VfxDir = "Assets/Art/Era1/VFX";
        private const string HeroAnimDir = "Assets/Art/Era1/Hero/Anim";
        private const string EnemyAnimDir = "Assets/Art/Era1/Enemies/Thermopylae";
        private const string LitMatPath = "Assets/Materials/MAT_QuantizedLitSprite.mat";

        [MenuItem("EpochOfWar/Wire Gate 3 Full Combat & Enemies In Thermopylae Scene")]
        public static void WireGate3Foundation()
        {
            ReimportStageArt();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var litMat = AssetDatabase.LoadAssetAtPath<Material>(LitMatPath);
            if (litMat == null)
                throw new InvalidOperationException("Missing material at " + LitMatPath);

            // 1. Ensure clean Dead-Cells style dash-through flanking (no solid Hero/Enemy shoving) while keeping terrain solid
            Physics2D.IgnoreLayerCollision(8, 9, true);
            Physics2D.IgnoreLayerCollision(9, 9, true);
            Physics2D.IgnoreLayerCollision(9, 10, false);
            Physics2D.IgnoreLayerCollision(9, 11, false);
            Physics2D.IgnoreLayerCollision(9, 12, false);

            // 2. Wire Hero_RomanSpear (locked appearance) with Gate 3 Vitals, Fervor, Dash boost & 4-Weapon Moveset Library
            var heroGo = GameObject.Find("Hero_RomanSpear");
            if (heroGo == null)
                throw new InvalidOperationException("Missing Hero_RomanSpear in " + ScenePath);

            var enchantLightTf = heroGo.transform.Find("WeaponEnchantLight2D");
            GameObject enchantLightGo = enchantLightTf != null ? enchantLightTf.gameObject : new GameObject("WeaponEnchantLight2D");
            if (enchantLightTf == null)
                enchantLightGo.transform.SetParent(heroGo.transform, false);
            enchantLightGo.transform.localPosition = new Vector3(0.6f, 1.35f, 0f);

            var enchantLight = GetOrAdd<Light2D>(enchantLightGo);
            enchantLight.lightType = Light2D.LightType.Point;
            enchantLight.color = new Color(1f, 0.416f, 0.169f, 1f);
            enchantLight.intensity = 2.4f;
            enchantLight.pointLightInnerRadius = 0.5f;
            enchantLight.pointLightOuterRadius = 4.2f;
            enchantLight.enabled = false;

            var vitals = GetOrAdd<HeroVitalsAndFervor>(heroGo);
            var vitalsSo = new SerializedObject(vitals);
            vitalsSo.FindProperty("equippedMeleeWeaponId").stringValue = "wep_e1_pilum";
            vitalsSo.FindProperty("equippedRangedWeaponId").stringValue = "wep_e1_recurve_bow";
            vitalsSo.FindProperty("weaponEnchantLight").objectReferenceValue = enchantLight;
            vitalsSo.ApplyModifiedPropertiesWithoutUndo();

            var hud = WireCombatPresentation(heroGo);
            Camera stageCamera = Camera.main;
            if (stageCamera && !UnityEngine.Object.FindAnyObjectByType<AudioListener>())
                stageCamera.gameObject.AddComponent<AudioListener>();
            WireQuivers(litMat);
            FixStageVerticalLayout();

            var combatCtrl = heroGo.GetComponent<HeroCombatController>();
            if (combatCtrl != null)
            {
                var combatSo = new SerializedObject(combatCtrl);
                combatSo.FindProperty("dashSpeed").floatValue = 18.5f;
                combatSo.FindProperty("requireFervorForVolley").boolValue = true;
                AssignSprites(combatSo.FindProperty("heroArrowFrames"), LoadSheet(HeroNativeDir + "/VFX_HeroWarArrow_8f_Sheet.png"));
                combatSo.ApplyModifiedPropertiesWithoutUndo();
            }

            int weaponSetsLoaded = WireHeroWeaponMovesets(heroGo);

            // 2. Wire all 3 approved Statue of Ares Checkpoints with interactive side fire-bowl ignition & JSON save
            string[] shrineNames = { "ShrineAres_StartGate", "ShrineAres_MidPass", "ShrineAres_EastSanctuary" };
            int shrinesWired = 0;
            foreach (string shrineName in shrineNames)
            {
                var shrineGo = GameObject.Find(shrineName);
                var brazierGo = GameObject.Find(shrineName + "_Brazier");
                if (shrineGo == null || brazierGo == null)
                    throw new InvalidOperationException($"Missing {shrineName} or {shrineName}_Brazier in {ScenePath}");

                var fireTf = brazierGo.transform.Find("BrazierFire_16f");
                var lightTf = brazierGo.transform.Find("BrazierPointLight");
                GameObject fireObj = fireTf != null ? fireTf.gameObject : null;
                Light2D pointLight = lightTf != null ? lightTf.GetComponent<Light2D>() : null;

                var savepoint = GetOrAdd<AresStatueSavepoint>(shrineGo);
                var spSo = new SerializedObject(savepoint);
                spSo.FindProperty("checkpointId").stringValue = shrineName;
                spSo.FindProperty("stageId").stringValue = "Era1_Thermopylae";
                spSo.FindProperty("brazierFireObject").objectReferenceValue = fireObj;
                spSo.FindProperty("brazierPointLight").objectReferenceValue = pointLight;
                spSo.FindProperty("brazierAnchor").objectReferenceValue = fireTf != null ? fireTf : brazierGo.transform;
                spSo.FindProperty("interactRadius").floatValue = 3.2f;
                spSo.FindProperty("startLit").boolValue = false;
                spSo.ApplyModifiedPropertiesWithoutUndo();
                shrinesWired++;
            }

            // 3. Wire KillZone_AegeanAbyss respawn handler
            var killZoneGo = GameObject.Find("KillZone_AegeanAbyss");
            if (killZoneGo == null)
                throw new InvalidOperationException("Missing KillZone_AegeanAbyss in " + ScenePath);
            if (killZoneGo.GetComponent<KillZoneRespawnHandler>() == null)
                killZoneGo.AddComponent<KillZoneRespawnHandler>();

            // 4. Deploy Era 1 Thermopylae Seleucid Garrison + Stage-End Immortal Centurion Elite V2
            int enemiesSpawned = DeployThermopylaeEnemies(heroGo.transform, litMat);

            // 5. Anchor HD Telemetry control legend cleanly to Top-Right so Top-Left Hero Vitals HUD has zero overlap
            var badgeGo = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RectTransform>(true))
                .FirstOrDefault(rect => rect.name == "Gate2Badge");
            if (badgeGo)
            {
                badgeGo.anchorMin = badgeGo.anchorMax = Vector2.one;
                badgeGo.pivot = Vector2.one;
                badgeGo.anchoredPosition = new Vector2(-14f, -12f);
                badgeGo.sizeDelta = new Vector2(1180f, 52f);
                var hudSettings = new SerializedObject(hud);
                hudSettings.FindProperty("keybindStrip").objectReferenceValue = badgeGo.gameObject;
                hudSettings.ApplyModifiedPropertiesWithoutUndo();
            }
            Text txt = badgeGo ? badgeGo.GetComponentsInChildren<Text>(true).FirstOrDefault(text => text.name == "TelemetryText") : null;
            if (txt)
            {
                txt.fontSize = 14;
                txt.alignment = TextAnchor.MiddleRight;
                txt.text = "ERA 1 THERMOPYLAE  |  A/D Move  Space Jump  J/LMB Combo  Shift Dash  Tab Weapon\n" +
                           "RMB/U Bow  |  E Naval Volley (3-Wave)  |  Q Heal  R Enchant  C Linebreaker  V Edict  |  F Shrine  |  H Hide";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Failed to save " + ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[EpochStageWireUtility] Gate 3 Combat wired into {ScenePath}: weaponSets={weaponSetsLoaded}, shrines={shrinesWired}, enemies={enemiesSpawned}.");
        }

        private static void ReimportStageArt()
        {
            string arrowPath = HeroNativeDir + "/VFX_HeroWarArrow_8f_Sheet.png";
            if (File.Exists(arrowPath))
                AssetDatabase.ImportAsset(arrowPath, ImportAssetOptions.ForceUpdate);

            if (Directory.Exists(UiArtDir))
            {
                foreach (string file in Directory.GetFiles(UiArtDir, "UI_HUD_*.png"))
                    AssetDatabase.ImportAsset(file.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);
            }

            string[] dirs = { EnemyAnimDir, HeroAnimDir, HeroHiResDir, VfxDir };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;

                // Import normal maps first so secondary texture binding succeeds cleanly on diffuse import
                foreach (string file in Directory.GetFiles(dir, "*_NormalMap.png"))
                {
                    string assetPath = file.Replace('\\', '/');
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                }

                foreach (string file in Directory.GetFiles(dir, "*.png").Where(file =>
                    file.EndsWith("_Sheet.png", StringComparison.Ordinal) ||
                    Path.GetFileName(file).StartsWith("PROP_ArrowQuiver_", StringComparison.Ordinal) &&
                    !file.EndsWith("_NormalMap.png", StringComparison.Ordinal)))
                {
                    string assetPath = file.Replace('\\', '/');
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                    PixelArtAssetPostprocessor.EnsureSheetSliced(assetPath);
                    string normalPath = assetPath.Substring(0, assetPath.Length - 4) + "_NormalMap.png";
                    PixelArtAssetPostprocessor.TryBindSecondaryNormalMap(assetPath, normalPath);
                }
            }
        }

        private static int WireHeroWeaponMovesets(GameObject heroGo)
        {
            var library = GetOrAdd<HeroWeaponMovesetLibrary>(heroGo);
            var driver = heroGo.GetComponent<HeroAnimatorDriver>();

            var polearmIdle = LoadHeroSheet("CHAR_Hero_E1_Polearm_Idle_12f_Sheet.png");
            var polearmRun = LoadHeroSheet("CHAR_Hero_E1_Polearm_Run_12f_Sheet.png");
            var polearmJump = LoadHeroSheet("CHAR_Hero_E1_Polearm_Jump_12f_Sheet.png");
            var polearmDash = LoadHeroSheet("CHAR_Hero_E1_Polearm_DashAttack_12f_Sheet.png");
            var polearmJumpAtk = LoadHeroSheet("CHAR_Hero_E1_Polearm_JumpAttack_12f_Sheet.png");
            var polearmCombo = LoadHeroSheet("CHAR_Hero_E1_Polearm_Combo30_Sheet.png");

            var oneHandIdle = LoadHeroSheet("CHAR_Hero_E1_OneHand_Idle_12f_Sheet.png");
            var oneHandRun = LoadHeroSheet("CHAR_Hero_E1_OneHand_Run_12f_Sheet.png");
            var oneHandJump = LoadHeroSheet("CHAR_Hero_E1_OneHand_Jump_12f_Sheet.png");
            var oneHandDash = LoadHeroSheet("CHAR_Hero_E1_OneHand_DashAttack_12f_Sheet.png");
            var oneHandJumpAtk = LoadHeroSheet("CHAR_Hero_E1_OneHand_JumpAttack_12f_Sheet.png");
            var oneHandCombo = LoadHeroSheet("CHAR_Hero_E1_OneHand_Combo24_Sheet.png");

            var heavyIdle = LoadHeroSheet("CHAR_Hero_E1_Heavy_Idle_12f_Sheet.png");
            var heavyRun = LoadHeroSheet("CHAR_Hero_E1_Heavy_Run_12f_Sheet.png");
            var heavyJump = LoadHeroSheet("CHAR_Hero_E1_Heavy_Jump_12f_Sheet.png");
            var heavyDash = LoadHeroSheet("CHAR_Hero_E1_Heavy_DashAttack_12f_Sheet.png");
            var heavyJumpAtk = LoadHeroSheet("CHAR_Hero_E1_Heavy_JumpAttack_12f_Sheet.png");
            var heavyCombo = LoadHeroSheet("CHAR_Hero_E1_Heavy_Combo24_Sheet.png");

            var bowRanged = LoadHeroSheet("CHAR_Hero_E1_Bow_RangedShot_12f_Sheet.png");

            var hurt = LoadHeroSheet("CHAR_Hero_E1_Common_Hurt_12f_Sheet.png");
            var death = LoadHeroSheet("CHAR_Hero_E1_Common_Death_12f_Sheet.png");
            var ignite = LoadHeroSheet("CHAR_Hero_E1_Common_Ignite_12f_Sheet.png");
            var callVolley = LoadHeroSheet("CHAR_Hero_E1_Common_CallVolley_12f_Sheet.png");
            if (driver != null)
            {
                WireHeroVisual(heroGo, driver);
                driver.pixelSnapVisual = true;
                if (polearmIdle.Length > 0) driver.idleFrames = polearmIdle;
                if (polearmRun.Length > 0) driver.runFrames = polearmRun;
                if (polearmJump.Length > 0) driver.jumpFrames = polearmJump;
                if (polearmDash.Length > 0) driver.dashAttackFrames = polearmDash;
                if (polearmJumpAtk.Length > 0) driver.jumpAttackFrames = polearmJumpAtk;
                if (polearmCombo.Length > 0) driver.combo30Frames = polearmCombo;
                if (bowRanged.Length > 0)
                    driver.rangedShotFrames = bowRanged;
                driver.callVolleyFrames = callVolley;
                driver.hurtFrames = hurt;
                driver.deathFrames = death;
                driver.igniteFrames = ignite;
                if (polearmIdle.Length > 0 && driver.targetRenderer)
                    driver.targetRenderer.sprite = polearmIdle[0];
                EditorUtility.SetDirty(driver);
            }

            var sets = new System.Collections.Generic.List<WeaponAnimationSet>();
            if (polearmIdle.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "Polearm",
                    idleFrames = polearmIdle,
                    runFrames = polearmRun,
                    jumpFrames = polearmJump,
                    dashAttackFrames = polearmDash,
                    jumpAttackFrames = polearmJumpAtk,
                    comboFrames = polearmCombo,
                    rangedShotFrames = bowRanged,
                    movesetFps = 16f,
                    comboFps = 20f
                });
            }
            if (oneHandIdle.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "OneHand",
                    idleFrames = oneHandIdle,
                    runFrames = oneHandRun,
                    jumpFrames = oneHandJump,
                    dashAttackFrames = oneHandDash,
                    jumpAttackFrames = oneHandJumpAtk,
                    comboFrames = oneHandCombo,
                    rangedShotFrames = bowRanged,
                    movesetFps = 16f,
                    comboFps = 20f
                });
            }
            if (heavyIdle.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "Heavy",
                    idleFrames = heavyIdle,
                    runFrames = heavyRun,
                    jumpFrames = heavyJump,
                    dashAttackFrames = heavyDash,
                    jumpAttackFrames = heavyJumpAtk,
                    comboFrames = heavyCombo,
                    rangedShotFrames = bowRanged,
                    movesetFps = 15f,
                    comboFps = 17f
                });
            }
            if (bowRanged.Length > 0)
            {
                sets.Add(new WeaponAnimationSet
                {
                    motionFamily = "BowCrossbow",
                    rangedShotFrames = bowRanged,
                    movesetFps = 16f,
                    comboFps = 16f
                });
            }

            var libSo = new SerializedObject(library);
            var setsProp = libSo.FindProperty("animationSets");
            setsProp.arraySize = sets.Count;
            for (int i = 0; i < sets.Count; i++)
            {
                var elem = setsProp.GetArrayElementAtIndex(i);
                var s = sets[i];
                elem.FindPropertyRelative("motionFamily").stringValue = s.motionFamily;
                AssignSprites(elem.FindPropertyRelative("idleFrames"), s.idleFrames);
                AssignSprites(elem.FindPropertyRelative("runFrames"), s.runFrames);
                AssignSprites(elem.FindPropertyRelative("jumpFrames"), s.jumpFrames);
                AssignSprites(elem.FindPropertyRelative("dashAttackFrames"), s.dashAttackFrames);
                AssignSprites(elem.FindPropertyRelative("jumpAttackFrames"), s.jumpAttackFrames);
                AssignSprites(elem.FindPropertyRelative("comboFrames"), s.comboFrames);
                AssignSprites(elem.FindPropertyRelative("rangedShotFrames"), s.rangedShotFrames);
                AssignSprites(elem.FindPropertyRelative("bowWalkAimFrames"), s.bowWalkAimFrames);
                if (s.motionFamily != "BowCrossbow")
                {
                    AssignSprites(elem.FindPropertyRelative("hurtFrames"), hurt);
                    AssignSprites(elem.FindPropertyRelative("deathFrames"), death);
                    AssignSprites(elem.FindPropertyRelative("igniteFrames"), ignite);
                }
                elem.FindPropertyRelative("movesetFps").floatValue = s.movesetFps;
                elem.FindPropertyRelative("comboFps").floatValue = s.comboFps;
            }
            libSo.ApplyModifiedPropertiesWithoutUndo();
            WireBowWalkAim(heroGo);
            return sets.Count;
        }

        internal static void WireBowWalkAim(GameObject hero)
        {
            if (!hero.TryGetComponent(out HeroAnimatorDriver driver))
                return;

            if (driver.bowWalkAimFrames is not { Length: > 0 } || !driver.bowWalkAimFrames[0])
            {
                const string path = HeroHiResDir + "/HERO_E1_Bow_WalkAim_12f_Sheet.png";
                if (!File.Exists(path))
                    return;
                Sprite[] frames = LoadSheet(path);
                if (!MatchesBowWalkAimSheet(path, frames))
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    frames = LoadSheet(path);
                }
                if (!MatchesBowWalkAimSheet(path, frames))
                    return;
                driver.bowWalkAimFrames = frames;
                EditorUtility.SetDirty(driver);
            }

            if (!hero.TryGetComponent(out HeroWeaponMovesetLibrary library))
                return;
            var settings = new SerializedObject(library);
            SerializedProperty sets = settings.FindProperty("animationSets");
            for (int i = 0; i < sets.arraySize; i++)
            {
                SerializedProperty set = sets.GetArrayElementAtIndex(i);
                if (set.FindPropertyRelative("motionFamily").stringValue != "BowCrossbow")
                    continue;
                SerializedProperty aimFrames = set.FindPropertyRelative("bowWalkAimFrames");
                if (aimFrames.arraySize == 0 || !aimFrames.GetArrayElementAtIndex(0).objectReferenceValue)
                    AssignSprites(aimFrames, driver.bowWalkAimFrames);
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool MatchesBowWalkAimSheet(string path, Sprite[] frames)
        {
            if (!PixelArtAssetPostprocessor.TryGetSheetSpec(path, out int columns, out int rows, out int width,
                    out int height, out Vector2 pivot, out float ppu) || frames.Length != columns * rows)
                return false;

            var size = new Vector2(width, height);
            Vector2 pivotPixels = Vector2.Scale(size, pivot);
            return frames.All(frame => frame && frame.rect.size == size &&
                Vector2.SqrMagnitude(frame.pivot - pivotPixels) < 0.0001f && Mathf.Approximately(frame.pixelsPerUnit, ppu));
        }

        private static int DeployThermopylaeEnemies(Transform heroTarget, Material litMat)
        {
            var existingRoot = GameObject.Find("Enemies_Era1_Thermopylae");
            if (existingRoot != null)
                UnityEngine.Object.DestroyImmediate(existingRoot);

            var root = new GameObject("Enemies_Era1_Thermopylae");

            // Disciplined 7-screen Thermopylae gauntlet (keeps Screen 1 spawn vista clean, showcases verticality & Stage-End Immortal Elite!)
            (string label, string enemyId, string prefix, float x, float y, bool isElite)[] spawns =
            {
                // Screen 1-2 Coastal Approach (after first Ares Statue at x=17.5)
                ("E1_Phalanx_01",     "enm_e1_sel_phalanx",       "ENM_E1_Sel_Spear",          27.5f, 0.04f, false),
                ("E1_TowerShield_01", "enm_e1_sel_tower_shield",  "ENM_E1_Sel_Shield",         34.0f, 0.04f, false),
                // Screen 2 Timber Scaffold & Stone Battlement (+2u)
                ("E1_Skirmisher_01",  "enm_e1_sel_twin_blade",    "ENM_E1_Sel_Skirmisher",     42.5f, 3.60f, false),
                ("E1_TowerShield_02", "enm_e1_sel_tower_shield",  "ENM_E1_Sel_Shield",         51.5f, 2.04f, false),
                ("E1_FireArcher_01",  "enm_e1_sel_fire_archer",   "ENM_E1_Sel_Archer",         58.5f, 2.04f, false),
                // Screen 3 Olive Grove Vanguard
                ("E1_Phalanx_02",     "enm_e1_sel_phalanx",       "ENM_E1_Sel_Spear",          92.0f, 0.04f, false),
                ("E1_Skirmisher_02",  "enm_e1_sel_twin_blade",    "ENM_E1_Sel_Skirmisher",    104.0f, 0.04f, false),
                ("E1_TowerShield_03", "enm_e1_sel_tower_shield",  "ENM_E1_Sel_Shield",        114.0f, 0.04f, false),
                // Screen 4 Mid-Pass Rampart (after second Ares Statue at x=130.0)
                ("E1_Skirmisher_03",  "enm_e1_sel_twin_blade",    "ENM_E1_Sel_Skirmisher",    143.5f, 3.60f, false),
                ("E1_Phalanx_03",     "enm_e1_sel_phalanx",       "ENM_E1_Sel_Spear",         152.0f, 2.04f, false),
                ("E1_FireArcher_02",  "enm_e1_sel_fire_archer",   "ENM_E1_Sel_Archer",        160.5f, 2.04f, false),
                // Screen 5-6 Final Approach
                ("E1_TowerShield_04", "enm_e1_sel_tower_shield",  "ENM_E1_Sel_Shield",        192.0f, 0.04f, false),
                ("E1_Phalanx_04",     "enm_e1_sel_phalanx",       "ENM_E1_Sel_Spear",         201.0f, 0.04f, false),
                ("E1_FireArcher_03",  "enm_e1_sel_fire_archer",   "ENM_E1_Sel_Archer",        214.0f, 0.04f, false),
                ("E1_Skirmisher_04",  "enm_e1_sel_twin_blade",    "ENM_E1_Sel_Skirmisher",    231.5f, 3.60f, false),
                // Screen 7 Eastern Sanctuary Bastion — Stage-End Elite Immortal Centurion V2!
                ("E1_Elite_Immortal", "enm_e1_sel_elite_immortal","ENM_E1_Sel_Elite_Immortal",260.0f, 2.04f, true)
            };

            int count = 0;
            Sprite[] archerArrows = LoadSheet(EnemyAnimDir + "/VFX_HostileFireArrow_8f_Sheet.png");
            foreach (var sp in spawns)
            {
                var idle = LoadSheet($"{EnemyAnimDir}/{sp.prefix}_Idle_12f_Sheet.png");
                if (idle.Length == 0)
                    continue;

                var go = new GameObject(sp.label);
                go.layer = 9; // Enemy
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(sp.x, sp.y, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = idle[0];
                sr.sharedMaterial = litMat;
                sr.sortingLayerName = "Play";
                sr.sortingOrder = sp.isElite ? 11 : 9;
                sr.flipX = true; // Faces left toward approaching hero

                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.gravityScale = 1f;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                rb.constraints = RigidbodyConstraints2D.FreezeRotation;

                var col = go.AddComponent<BoxCollider2D>();
                if (sp.isElite)
                {
                    col.size = new Vector2(1.15f, 3.25f);
                    col.offset = new Vector2(0f, 1.625f);
                }
                else
                {
                    col.size = new Vector2(0.88f, 2.45f);
                    col.offset = new Vector2(0f, 1.225f);
                }

                var ctrl = go.AddComponent<EnemyUnitController>();
                var ctrlSo = new SerializedObject(ctrl);
                ctrlSo.FindProperty("enemyId").stringValue = sp.enemyId;
                ctrlSo.FindProperty("facingRight").boolValue = false;
                ctrlSo.FindProperty("playerTarget").objectReferenceValue = heroTarget;
                ctrlSo.FindProperty("spriteRenderer").objectReferenceValue = sr;
                if (sp.enemyId == "enm_e1_sel_fire_archer")
                    AssignSprites(ctrlSo.FindProperty("hostileArrowFrames"), archerArrows);
                ctrlSo.ApplyModifiedPropertiesWithoutUndo();

                var anim = go.AddComponent<EnemySpriteAnimator>();
                var animSo = new SerializedObject(anim);
                AssignSprites(animSo.FindProperty("idleFrames"), idle);
                AssignSprites(animSo.FindProperty("walkFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_Walk_12f_Sheet.png"));
                if (!sp.isElite)
                {
                    AssignSprites(animSo.FindProperty("attackFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_Attack_12f_Sheet.png"));
                    AssignSprites(animSo.FindProperty("hurtFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_Hurt_12f_Sheet.png"));
                    AssignSprites(animSo.FindProperty("deathFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_Death_12f_Sheet.png"));
                    AssignSprites(animSo.FindProperty("shieldBlockFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_ShieldBlock_12f_Sheet.png"));
                }
                else
                {
                    var bash = LoadSheet($"{EnemyAnimDir}/{sp.prefix}_ShieldBash_12f_Sheet.png");
                    var guard = LoadSheet($"{EnemyAnimDir}/{sp.prefix}_Guard_12f_Sheet.png");
                    var stagger = LoadSheet($"{EnemyAnimDir}/{sp.prefix}_Stagger_12f_Sheet.png");
                    AssignSprites(animSo.FindProperty("attackFrames"), bash);
                    AssignSprites(animSo.FindProperty("hurtFrames"), stagger);
                    AssignSprites(animSo.FindProperty("staggerFrames"), stagger);
                    AssignSprites(animSo.FindProperty("guardFrames"), guard);
                    AssignSprites(animSo.FindProperty("shieldBlockFrames"), guard);
                    AssignSprites(animSo.FindProperty("shieldBashFrames"), bash);
                    AssignSprites(animSo.FindProperty("spearTripleThrustFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_SpearTripleThrust_16f_Sheet.png"));
                    AssignSprites(animSo.FindProperty("overheadCleaveFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_OverheadCleave_16f_Sheet.png"));
                    AssignSprites(animSo.FindProperty("imperialSweepFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_ImperialSweep_16f_Sheet.png"));
                    AssignSprites(animSo.FindProperty("deathFrames"), LoadSheet($"{EnemyAnimDir}/{sp.prefix}_Death_16f_Sheet.png"));
                }
                animSo.ApplyModifiedPropertiesWithoutUndo();

                count++;
            }

            return count;
        }

        private static Sprite[] LoadHeroSheet(string name)
        {
            Sprite[] frames = LoadSheet(HeroHiResDir + "/" + name);
            return frames.Length > 0 ? frames : LoadSheet(HeroAnimDir + "/" + name);
        }

        private static void WireHeroVisual(GameObject hero, HeroAnimatorDriver driver)
        {
            Transform visual = hero.transform.Find("Visual");
            if (!visual)
            {
                visual = new GameObject("Visual").transform;
                visual.SetParent(hero.transform, false);
            }

            SpriteRenderer root = hero.GetComponent<SpriteRenderer>();
            var renderer = visual.GetComponent<SpriteRenderer>();
            if (!renderer)
            {
                renderer = visual.gameObject.AddComponent<SpriteRenderer>();
                if (root)
                    EditorUtility.CopySerialized(root, renderer);
            }
            renderer.enabled = true;
            if (root)
                root.enabled = false;
            driver.targetRenderer = renderer;
        }

        private static CombatHudController WireCombatPresentation(GameObject hero)
        {
            GetOrAdd<CombatFeedbackDirector>(hero);
            var hud = GetOrAdd<CombatHudController>(hero);
            var hudSettings = new SerializedObject(hud);
            (string field, string asset)[] hudSprites =
            {
                ("portraitMedallion", "HeroPortraitMedallion"),
                ("hpBarFrame", "HpBarFrame"),
                ("hpBarFill", "HpBarFill"),
                ("fervorBarFrame", "FervorBarFrame"),
                ("fervorSegmentFill", "FervorSegmentFill"),
                ("roundSlotFrame", "RoundSlotFrame"),
                ("squareItemSlot", "SquareItemSlot"),
                ("iconPilum", "Icon_Pilum"),
                ("iconGladius", "Icon_Gladius"),
                ("iconLabrys", "Icon_Labrys"),
                ("iconBow", "Icon_Bow"),
                ("iconGoldCoin", "Icon_GoldCoin"),
                ("bossBarFrame", "BossBarFrame"),
                ("bossPoiseFrame", "BossPoiseFrame"),
                ("sanctuaryTablet", "SanctuaryTablet"),
                ("toastRibbon", "ToastRibbon")
            };

            // Artwork filenames may capitalize HP; match stems independently of filesystem casing.
            if (Directory.Exists(UiArtDir))
            {
                var artPaths = Directory.EnumerateFiles(UiArtDir, "UI_HUD_*.png")
                    .ToDictionary(Path.GetFileNameWithoutExtension, StringComparer.OrdinalIgnoreCase);
                foreach (var (field, asset) in hudSprites)
                {
                    if (!artPaths.TryGetValue("UI_HUD_" + asset, out string path))
                        continue;

                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path.Replace('\\', '/'));
                    if (sprite)
                        hudSettings.FindProperty(field).objectReferenceValue = sprite;
                }
            }
            hudSettings.ApplyModifiedPropertiesWithoutUndo();

            var bridge = GetOrAdd<FervorSkillVfxBridge>(hero);
            var settings = new SerializedObject(bridge);
            AssignSprites(settings.FindProperty("healStaunchFrames"), LoadSheet(VfxDir + "/VFX_Skill_HealStaunch_12f_Sheet.png"));
            AssignSprites(settings.FindProperty("temperFlameFrames"), LoadSheet(VfxDir + "/VFX_Skill_TemperFlame_12f_Sheet.png"));
            AssignSprites(settings.FindProperty("linebreakerFrames"), LoadSheet(VfxDir + "/VFX_Skill_Linebreaker_12f_Sheet.png"));
            AssignSprites(settings.FindProperty("aresEdictFrames"), LoadSheet(VfxDir + "/VFX_Skill_AresEdict_16f_Sheet.png"));
            AssignSprites(settings.FindProperty("brazierIgniteFrames"), LoadSheet(VfxDir + "/VFX_BrazierIgniteBurst_12f_Sheet.png"));
            AssignSprites(settings.FindProperty("hitSparkFrames"), LoadSheet(VfxDir + "/VFX_HitSlashSpark_8f_Sheet.png"));
            AssignSprites(settings.FindProperty("shieldClangFrames"), LoadSheet(VfxDir + "/VFX_ShieldClangSpark_8f_Sheet.png"));
            settings.ApplyModifiedPropertiesWithoutUndo();
            return hud;
        }

        private static void WireQuivers(Material material)
        {
            var root = GameObject.Find("ArrowQuivers");
            if (!root) root = new GameObject("ArrowQuivers");
            Sprite full = LoadSheet(VfxDir + "/PROP_ArrowQuiver_Full.png").FirstOrDefault();
            Sprite empty = LoadSheet(VfxDir + "/PROP_ArrowQuiver_Empty.png").FirstOrDefault();
            Vector2[] positions = { new Vector2(22.8f, -0.02f), new Vector2(53.5f, 1.98f),
                new Vector2(154f, 1.98f), new Vector2(240f, 1.98f) };

            for (int i = 0; i < positions.Length; i++)
            {
                string name = $"ArrowQuiver_{i + 1}";
                Transform existing = root.transform.Find(name);
                var go = existing ? existing.gameObject : new GameObject(name);
                go.transform.SetParent(root.transform, false);
                go.transform.position = positions[i];
                var renderer = GetOrAdd<SpriteRenderer>(go);
                renderer.sharedMaterial = material;
                renderer.sortingLayerName = "Play";
                renderer.sortingOrder = 6;
                renderer.sprite = full;
                var quiver = GetOrAdd<ArrowQuiverPickup>(go);
                var settings = new SerializedObject(quiver);
                settings.FindProperty("fullSprite").objectReferenceValue = full;
                settings.FindProperty("emptySprite").objectReferenceValue = empty;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void FixStageVerticalLayout()
        {
            var director = UnityEngine.Object.FindAnyObjectByType<BattlefieldStageDirector>();
            if (director)
            {
                foreach (var layer in director.parallaxLayers)
                {
                    layer.parallaxFactorY = layer.label switch
                    {
                        "Sky" => 0f,
                        "Clouds" => 0.45f,
                        "BG3" => 0.86f,
                        "BG2" => 0.96f,
                        _ => layer.parallaxFactorY
                    };
                    // Never extend opaque sprites below y = -1.95 (KingdomMirrorWater2D uses alpha=0 below waterline for reflections!)
                    if (layer.layerRoot)
                    {
                        Transform oldSkirt = layer.layerRoot.Find(layer.label == "BG3" ? "BG3_MountainSkirt" : "BG2_HillsideEarthSkirt");
                        if (oldSkirt)
                            UnityEngine.Object.DestroyImmediate(oldSkirt.gameObject);
                    }
                }
                EditorUtility.SetDirty(director);
            }

            foreach (var renderer in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(UnityEngine.FindObjectsSortMode.None))
            {
                if (!renderer.name.StartsWith("TimberScaffold_", StringComparison.Ordinal) || !renderer.sprite)
                    continue;

                // Align solid deck tops with the art's rows measured from the top of the centered sprite.
                float ppu = renderer.sprite.pixelsPerUnit;
                SetDeck(renderer.transform.Find("Deck_Tier1"), renderer.sprite.bounds.max.y - 69f / ppu);
                SetDeck(renderer.transform.Find("Deck_Tier2"), renderer.sprite.bounds.max.y - 19f / ppu);
            }
        }

        private static void SetDeck(Transform deck, float plankTop)
        {
            if (!deck || !deck.TryGetComponent(out BoxCollider2D collider))
                return;

            collider.size = new Vector2(6.2f, 0.36f);
            collider.offset = Vector2.zero;
            deck.localPosition = new Vector3(0f, plankTop - collider.size.y * 0.5f, 0f);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            return go.TryGetComponent(out T existing) ? existing : go.AddComponent<T>();
        }

        private static Sprite[] LoadSheet(string path)
        {
            if (!File.Exists(path))
                return Array.Empty<Sprite>();
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
        }

        private static void AssignSprites(SerializedProperty prop, Sprite[] sprites)
        {
            if (prop == null) return;
            prop.arraySize = sprites != null ? sprites.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
