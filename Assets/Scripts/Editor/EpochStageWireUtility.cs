using System;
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
    /// Idempotent batchmode / menu utility that wires verified Gate 3 runtime components
    /// (AresStatueSavepoint, HeroVitalsAndFervor, FervorSkillVfxBridge, WeaponEnchantLight2D,
    /// KillZoneRespawnHandler) onto the existing Gate 2 v10 approved Thermopylae scene
    /// without touching any visual/art placement.
    /// </summary>
    public static class EpochStageWireUtility
    {
        private const string ScenePath = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";

        [MenuItem("EpochOfWar/Wire Gate 3 Foundation In Thermopylae Scene")]
        public static void WireGate3Foundation()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            int shrinesWired = 0;

            // 1. Wire Hero_RomanSpear with HeroVitalsAndFervor, WeaponEnchantLight2D, and FervorSkillVfxBridge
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

            // 2. Wire all 3 approved Statue of Ares Checkpoints with interactive side fire-bowl ignition & JSON save
            string[] shrineNames = { "ShrineAres_StartGate", "ShrineAres_MidPass", "ShrineAres_EastSanctuary" };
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

            // 4. Update HD Telemetry badge control legend cleanly
            var badgeGo = GameObject.Find("Gate2Badge");
            if (badgeGo != null)
            {
                var rt = badgeGo.GetComponent<RectTransform>();
                if (rt != null) rt.sizeDelta = new Vector2(1180f, 62f);
            }
            var txtGo = GameObject.Find("TelemetryText");
            if (txtGo != null && txtGo.TryGetComponent<Text>(out var txt))
            {
                txt.fontSize = 16;
                txt.text = "EPOCH OF WAR  |  ERA 1 THERMOPYLAE GATE 3 FOUNDATION  (640x360 PPU=16 Zero-Mixel | 280u 7-Screen)\n" +
                           "A/D Move | Space Jump | J/LMB Combo | Shift Dash | E/RMB Volley | Q Heal(1) | R Enchant(2) | C Cleave(3) | V Edict(4) | F Save Statue";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Failed to save " + ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[EpochStageWireUtility] Gate 3 Foundation wired cleanly into {ScenePath}: hero=Hero_RomanSpear, shrines={shrinesWired}, killZone=KillZone_AegeanAbyss.");
        }
    }
}
