using System;
using System.IO;
using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Player;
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
        private const string HeroAnimDir = "Assets/Art/Era1/Hero/Anim";
        private const string EnemyAnimDir = "Assets/Art/Era1/Enemies/Thermopylae";
        private const string LitMatPath = "Assets/Materials/MAT_QuantizedLitSprite.mat";

        [MenuItem("EpochOfWar/Wire Gate 3 Full Combat & Enemies In Thermopylae Scene")]
        public static void WireGate3Foundation()
        {
            ReimportEnemyAndWeaponSheets();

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

            var enchantLight = enchantLightGo.GetComponent<Light2D>() ?? enchantLightGo.AddComponent<Light2D>();
            enchantLight.lightType = Light2D.LightType.Point;
            enchantLight.color = new Color(1f, 0.416f, 0.169f, 1f);
            enchantLight.intensity = 2.4f;
            enchantLight.pointLightInnerRadius = 0.5f;
            enchantLight.pointLightOuterRadius = 4.2f;
            enchantLight.enabled = false;

            var vitals = heroGo.GetComponent<HeroVitalsAndFervor>() ?? heroGo.AddComponent<HeroVitalsAndFervor>();
            var vitalsSo = new SerializedObject(vitals);
            vitalsSo.FindProperty("equippedMeleeWeaponId").stringValue = "wep_e1_pilum";
            vitalsSo.FindProperty("equippedRangedWeaponId").stringValue = "wep_e1_recurve_bow";
            vitalsSo.FindProperty("weaponEnchantLight").objectReferenceValue = enchantLight;
            vitalsSo.ApplyModifiedPropertiesWithoutUndo();

            if (heroGo.GetComponent<FervorSkillVfxBridge>() == null)
                heroGo.AddComponent<FervorSkillVfxBridge>();

            var combatCtrl = heroGo.GetComponent<HeroCombatController>();
            if (combatCtrl != null)
            {
                var combatSo = new SerializedObject(combatCtrl);
                combatSo.FindProperty("dashSpeed").floatValue = 18.5f;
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

                var savepoint = shrineGo.GetComponent<AresStatueSavepoint>() ?? shrineGo.AddComponent<AresStatueSavepoint>();
                var spSo = new SerializedObject(savepoint);
                spSo.FindProperty("checkpointId").stringValue = shrineName;
                spSo.FindProperty("stageId").stringValue = "Era1_Thermopylae";
                spSo.FindProperty("brazierFireObject").objectReferenceValue = fireObj;
                spSo.FindProperty("brazierPointLight").objectReferenceValue = pointLight;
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

            // 5. Update HD Telemetry badge control legend cleanly
            var badgeGo = GameObject.Find("Gate2Badge");
            if (badgeGo != null)
            {
                var rt = badgeGo.GetComponent<RectTransform>();
                if (rt != null) rt.sizeDelta = new Vector2(1320f, 62f);
            }
            var txtGo = GameObject.Find("TelemetryText");
            if (txtGo != null && txtGo.TryGetComponent<Text>(out var txt))
            {
                txt.fontSize = 15;
                txt.text = "EPOCH OF WAR  |  ERA 1 THERMOPYLAE GATE 3 PLAYABLE COMBAT  (640x360 PPU=16 Zero-Mixel | 280u 7-Screen)\n" +
                           "A/D Move | Space Jump | J/LMB Combo | Shift Dash | Tab Swap Weapon | E/RMB Volley | Q Heal | R Enchant | C Cleave | V Edict | F Save";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Failed to save " + ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[EpochStageWireUtility] Gate 3 Combat wired into {ScenePath}: weaponSets={weaponSetsLoaded}, shrines={shrinesWired}, enemies={enemiesSpawned}.");
        }

        private static void ReimportEnemyAndWeaponSheets()
        {
            string[] dirs = { EnemyAnimDir, HeroAnimDir };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;

                // Import normal maps first so secondary texture binding succeeds cleanly on diffuse import
                foreach (string file in Directory.GetFiles(dir, "*_NormalMap.png"))
                {
                    string assetPath = file.Replace('\\', '/');
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                }

                foreach (string file in Directory.GetFiles(dir, "*_Sheet.png"))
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
            var library = heroGo.GetComponent<HeroWeaponMovesetLibrary>() ?? heroGo.AddComponent<HeroWeaponMovesetLibrary>();
            var driver = heroGo.GetComponent<HeroAnimatorDriver>();

            var polearmIdle = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Polearm_Idle_12f_Sheet.png");
            var polearmRun = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Polearm_Run_12f_Sheet.png");
            var polearmJump = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Polearm_Jump_12f_Sheet.png");
            var polearmDash = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Polearm_DashAttack_12f_Sheet.png");
            var polearmJumpAtk = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Polearm_JumpAttack_12f_Sheet.png");
            var polearmCombo = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Polearm_Combo30_Sheet.png");

            var oneHandIdle = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_OneHand_Idle_12f_Sheet.png");
            var oneHandRun = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_OneHand_Run_12f_Sheet.png");
            var oneHandJump = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_OneHand_Jump_12f_Sheet.png");
            var oneHandDash = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_OneHand_DashAttack_12f_Sheet.png");
            var oneHandJumpAtk = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_OneHand_JumpAttack_12f_Sheet.png");
            var oneHandCombo = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_OneHand_Combo24_Sheet.png");

            var heavyIdle = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Heavy_Idle_12f_Sheet.png");
            var heavyRun = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Heavy_Run_12f_Sheet.png");
            var heavyJump = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Heavy_Jump_12f_Sheet.png");
            var heavyDash = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Heavy_DashAttack_12f_Sheet.png");
            var heavyJumpAtk = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Heavy_JumpAttack_12f_Sheet.png");
            var heavyCombo = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Heavy_Combo24_Sheet.png");

            var bowRanged = LoadSheet(HeroAnimDir + "/CHAR_Hero_E1_Bow_RangedShot_12f_Sheet.png");

            if (driver != null && bowRanged.Length > 0)
            {
                driver.rangedShotFrames = bowRanged;
                driver.callVolleyFrames = bowRanged;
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
                elem.FindPropertyRelative("movesetFps").floatValue = s.movesetFps;
                elem.FindPropertyRelative("comboFps").floatValue = s.comboFps;
            }
            libSo.ApplyModifiedPropertiesWithoutUndo();
            return sets.Count;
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
