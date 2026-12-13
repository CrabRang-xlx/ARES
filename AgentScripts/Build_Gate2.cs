using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EpochOfWar.Combat;
using EpochOfWar.Core;
using EpochOfWar.Player;
using EpochOfWar.Rendering;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

/// <summary>
/// Ephemeral Unity Pipeline scene & project builder (lives OUTSIDE Assets/ — zero domain reload).
/// Concept-Art-Faithful 280u (7-Screen) Living Thermopylae Stage at native 640x360 (PPU=16, Zero-Mixel):
/// - Screen-locked 640x512 (32u tall) Starry Coral-Sunset Overscan Sky (IMPOSSIBLE to clip on any jump!)
/// - Truly Asymmetric Seamless Warm-Sunset Drifting Clouds (ZERO mirror symmetry, ZERO wrap seam!)
/// - Seamless Kallidromos Mountains (Acropolis landmark + seamless ridges + 64px dark foothill skirt!)
/// - Continuous Lush Mediterranean Hillside Understory (64px earth skirt -> ZERO black void under trees!)
/// - Organic Kingdom Weathered Earth & Cobblestone Causeway + disciplined uncluttered architecture
///   (MAX 1 timber scaffold per 2+ screens, ALWAYS rooted on solid ground beside battlements — ZERO floating towers!)
/// - Calm Glassy Kingdom Mirror Water (85% fewer sparkles, organic ripples, ships composited ON TOP of sparkles!)
/// - 4 Enlarged 1.4x (212x112 native 1:1) Crewed Trireme War Galleys with 128x48 deck archers & ivory-core fire arrows!
/// - Restores Director's preferred Roman Spear Knight (`Polearm`) in Unity until refined `SpearKnight16` preview is approved!
/// </summary>
public static class Build_Gate2
{
    private const string ScenePath = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
    private const string ArtDir = "Assets/Art/Era1/Thermopylae";
    private const string PropsAnimDir = "Assets/Art/Era1/PropsAnim";
    private const string PolearmHeroDir = "Assets/Art/Era1/Hero/Anim";
    private const string LegacyFxDir = "Assets/Art/Era1/StageGate2";
    private const string MatDir = "Assets/Materials";
    private const string TileDir = "Assets/Art/Era1/Thermopylae/Tiles";

    private const int VirtualResX = 640;
    private const int VirtualResY = 360;
    private const int AssetsPpu = 16;
    private const float WaterLineWorldY = -2.00f;

    public static string All()
    {
        ConfigureTagAndLayerManager();
        ConfigureQualityAndPhysics();
        ReimportFormalArtAndSheets();

        var materials = CreateOrUpdateMaterials();
        WireUrpAndRenderer2D(materials.waterMat);

        var scene = BuildLivingThermopylaeScene(materials);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EnsureSceneInBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();

        return "Gate 2 Overhauled Living Thermopylae build complete: Concept-art-faithful sunset sky, seamless hillside & mountains, uncluttered 280u pass, calm glassy water, 1.4x larger crewed Triremes, and restored half-pillar Roman Spear Hero.";
    }

    public static string RebuildSceneOnly()
    {
        ConfigureTagAndLayerManager();
        ConfigureQualityAndPhysics();

        var materials = CreateOrUpdateMaterials();
        WireUrpAndRenderer2D(materials.waterMat);

        var scene = BuildLivingThermopylaeScene(materials);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EnsureSceneInBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();

        return "Gate 3 Foundation scene saved cleanly: interactive AresStatueSavepoints (unlit until F), HeroVitalsAndFervor, FervorSkillVfxBridge, WeaponEnchantLight2D, and KillZoneRespawnHandler wired.";
    }

    private sealed class StageMaterials
    {
        public Material quantizedLitMat;
        public Material quantizedTreeSwayMat;
        public Material waterMat;
        public Material unlitSpriteMat;
    }

    private static void ConfigureTagAndLayerManager()
    {
        var tagManagerAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
        var so = new SerializedObject(tagManagerAsset);

        string[] desiredSortingLayers =
        {
            "Default", "Sky", "BG3", "BG2", "BG1",
            "PlayBack", "Play", "PlayFront", "WaterBand", "FG", "UI"
        };

        var sortingLayersProp = so.FindProperty("m_SortingLayers");
        var existingNames = new HashSet<string>();
        uint maxId = 1000;
        for (int i = 0; i < sortingLayersProp.arraySize; i++)
        {
            var elem = sortingLayersProp.GetArrayElementAtIndex(i);
            existingNames.Add(elem.FindPropertyRelative("name").stringValue);
            uint id = (uint)elem.FindPropertyRelative("uniqueID").intValue;
            if (id > maxId) maxId = id;
        }

        foreach (string layerName in desiredSortingLayers)
        {
            if (existingNames.Contains(layerName)) continue;
            int idx = sortingLayersProp.arraySize;
            sortingLayersProp.InsertArrayElementAtIndex(idx);
            var elem = sortingLayersProp.GetArrayElementAtIndex(idx);
            elem.FindPropertyRelative("name").stringValue = layerName;
            elem.FindPropertyRelative("uniqueID").intValue = (int)(++maxId);
            elem.FindPropertyRelative("locked").boolValue = false;
        }

        var layersProp = so.FindProperty("layers");
        SetUserLayer(layersProp, 8, "Player");
        SetUserLayer(layersProp, 9, "Enemy");
        SetUserLayer(layersProp, 10, "Ground");
        SetUserLayer(layersProp, 11, "OneWayPlatform");
        SetUserLayer(layersProp, 12, "KillZone");
        SetUserLayer(layersProp, 13, "Hazard");

        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    private static void SetUserLayer(SerializedProperty layersProp, int index, string name)
    {
        if (index < layersProp.arraySize)
            layersProp.GetArrayElementAtIndex(index).stringValue = name;
    }

    private static void ConfigureQualityAndPhysics()
    {
        QualitySettings.antiAliasing = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        Time.fixedDeltaTime = 1f / 60f;
        Physics2D.gravity = new Vector2(0f, -32f);

        Physics2D.IgnoreLayerCollision(8, 10, false);
        Physics2D.IgnoreLayerCollision(8, 11, false);
        Physics2D.IgnoreLayerCollision(8, 12, false);
    }

    private static void ReimportFormalArtAndSheets()
    {
        string[] dirs = { ArtDir, PropsAnimDir };
        foreach (string dir in dirs)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (string file in Directory.GetFiles(dir, "*_NormalMap.png"))
                AssetDatabase.ImportAsset(file.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);

            foreach (string file in Directory.GetFiles(dir, "*.png"))
            {
                if (file.EndsWith("_NormalMap.png", StringComparison.OrdinalIgnoreCase)) continue;
                AssetDatabase.ImportAsset(file.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);
            }
        }

        // Reimport restored Roman Spear Hero sheets at updated PPU=32 (exact half-pillar height at 640x360!)
        string[] spearSheets =
        {
            "CHAR_Hero_E1_Polearm_Idle_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Run_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_DashAttack_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Jump_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_JumpAttack_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Combo30_Sheet.png"
        };
        foreach (string sheet in spearSheets)
        {
            string p = PolearmHeroDir + "/" + sheet;
            string n = PolearmHeroDir + "/" + Path.GetFileNameWithoutExtension(sheet) + "_NormalMap.png";
            if (File.Exists(n)) AssetDatabase.ImportAsset(n, ImportAssetOptions.ForceUpdate);
            if (File.Exists(p)) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
        }
    }

    private static StageMaterials CreateOrUpdateMaterials()
    {
        Directory.CreateDirectory(MatDir);

        Shader quantShader = Shader.Find("EpochOfWar/2D/QuantizedLitSprite");
        if (quantShader == null) throw new InvalidOperationException("Missing shader EpochOfWar/2D/QuantizedLitSprite");

        Shader waterShader = Shader.Find("EpochOfWar/2D/KingdomMirrorWater");
        if (waterShader == null) throw new InvalidOperationException("Missing shader EpochOfWar/2D/KingdomMirrorWater");

        Shader unlitShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");

        var litMat = LoadOrCreateMaterial(MatDir + "/MAT_QuantizedLitSprite.mat", quantShader);
        litMat.SetFloat("_LightSteps", 4f);
        litMat.SetFloat("_AmbientFloor", 0.44f);
        litMat.SetFloat("_RimStrength", 0.30f);
        litMat.SetFloat("_WindSway", 0f);
        litMat.SetFloat("_WindAnchorTop", 0f);
        EditorUtility.SetDirty(litMat);

        // Intermittent gust-coupled foliage sway (trunk anchored at bottom: _WindAnchorTop = 0)
        var treeSwayMat = LoadOrCreateMaterial(MatDir + "/MAT_QuantizedTreeSway.mat", quantShader);
        treeSwayMat.SetFloat("_LightSteps", 4f);
        treeSwayMat.SetFloat("_AmbientFloor", 0.62f);
        treeSwayMat.SetFloat("_RimStrength", 0.20f);
        treeSwayMat.SetFloat("_WindSway", 2.2f);
        treeSwayMat.SetFloat("_WindSpeed", 2.4f);
        treeSwayMat.SetFloat("_WindAnchorTop", 0f);
        EditorUtility.SetDirty(treeSwayMat);

        // Calm, glassy Kingdom Two Crowns mirror water (85% fewer sparkles, velvety dusk reflection, zero confetti!)
        var waterMat = LoadOrCreateMaterial(MatDir + "/MAT_KingdomMirrorWater.mat", waterShader);
        waterMat.SetColor("_WaterShallowColor", new Color(0.17f, 0.12f, 0.15f, 1f));
        waterMat.SetColor("_WaterDeepColor", new Color(0.095f, 0.075f, 0.105f, 1f));
        waterMat.SetColor("_ShoreFoamColor", new Color(0.43f, 0.36f, 0.40f, 1f));
        waterMat.SetColor("_SparkleColor", new Color(0.88f, 0.72f, 0.66f, 1f));
        waterMat.SetFloat("_ReflectionScale", 1.0f);
        waterMat.SetFloat("_ReflectionStrength", 0.80f);
        waterMat.SetFloat("_RippleAmplitudePx", 2.0f);
        waterMat.SetFloat("_RippleSpeed", 1.85f);
        waterMat.SetFloat("_FireShimmerStrength", 0.82f);
        waterMat.SetFloat("_RainIntensity", 0.06f);
        waterMat.SetFloat("_ShockwaveDistortPx", 4.5f);
        EditorUtility.SetDirty(waterMat);

        var unlitMat = LoadOrCreateMaterial(MatDir + "/MAT_PixelUnlit.mat", unlitShader);
        EditorUtility.SetDirty(unlitMat);

        AssetDatabase.SaveAssets();

        return new StageMaterials
        {
            quantizedLitMat = litMat,
            quantizedTreeSwayMat = treeSwayMat,
            waterMat = waterMat,
            unlitSpriteMat = unlitMat
        };
    }

    private static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        return mat;
    }

    private static void WireUrpAndRenderer2D(Material waterMat)
    {
        var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
        if (urpAsset != null)
        {
            var urpSo = new SerializedObject(urpAsset);
            var hdrProp = urpSo.FindProperty("m_SupportsHDR");
            if (hdrProp != null) hdrProp.boolValue = false;
            var msaaProp = urpSo.FindProperty("m_MSAA");
            if (msaaProp != null) msaaProp.intValue = 1;
            urpSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);
        }

        var renderer2D = AssetDatabase.LoadAssetAtPath<Renderer2DData>("Assets/Settings/Renderer2D.asset");
        if (renderer2D == null)
            throw new InvalidOperationException("Missing Assets/Settings/Renderer2D.asset");

        WaterReflectionRendererFeature2D existingFeature = null;
        var subAssets = AssetDatabase.LoadAllAssetsAtPath("Assets/Settings/Renderer2D.asset");
        foreach (var sub in subAssets)
        {
            if (sub is WaterReflectionRendererFeature2D feat)
            {
                existingFeature = feat;
                break;
            }
        }

        if (existingFeature == null)
        {
            existingFeature = ScriptableObject.CreateInstance<WaterReflectionRendererFeature2D>();
            existingFeature.name = "WaterReflectionRendererFeature2D";
            AssetDatabase.AddObjectToAsset(existingFeature, renderer2D);
        }

        existingFeature.SetActive(true);
        existingFeature.injectionPoint2D = RenderPassEvent2D.BeforeRenderingPostProcessing;
        existingFeature.settings.waterShader = waterMat.shader;
        existingFeature.settings.overrideMaterial = waterMat;
        existingFeature.settings.virtualResolution = new Vector2Int(VirtualResX, VirtualResY);
        existingFeature.settings.fallbackWaterLineWorldY = WaterLineWorldY;
        existingFeature.settings.renderInSceneView = true;
        EditorUtility.SetDirty(existingFeature);

        var rSo = new SerializedObject(renderer2D);
        var featuresProp = rSo.FindProperty("m_RendererFeatures");
        var mapProp = rSo.FindProperty("m_RendererFeatureMap");

        bool alreadyInList = false;
        for (int i = 0; i < featuresProp.arraySize; i++)
        {
            if (featuresProp.GetArrayElementAtIndex(i).objectReferenceValue == existingFeature)
            {
                alreadyInList = true;
                break;
            }
        }

        if (!alreadyInList)
        {
            int idx = featuresProp.arraySize;
            featuresProp.InsertArrayElementAtIndex(idx);
            featuresProp.GetArrayElementAtIndex(idx).objectReferenceValue = existingFeature;

            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existingFeature, out _, out long localId))
            {
                int mapIdx = mapProp.arraySize;
                mapProp.InsertArrayElementAtIndex(mapIdx);
                mapProp.GetArrayElementAtIndex(mapIdx).longValue = localId;
            }
        }

        rSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(renderer2D);
        AssetDatabase.SaveAssets();
        renderer2D.SetDirty();
    }

    private static Scene BuildLivingThermopylaeScene(StageMaterials mats)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Load formal v2 concept-art-faithful Kingdom Two Crowns Era 1 assets
        Sprite skyOverscanSprite = LoadSprite(ArtDir + "/BG_Sky_SunsetOverscan.png");
        Sprite cloudsSprite = LoadSprite(ArtDir + "/BG_Clouds_Drifting_Seamless.png");
        Sprite bg3Acropolis = LoadSprite(ArtDir + "/BG3_Acropolis_Crest.png");
        Sprite bg3Ridges = LoadSprite(ArtDir + "/BG3_Kallidromos_Ridges.png");
        Sprite bg2Hillside = LoadSprite(ArtDir + "/BG2_Hillside_Understory_Seamless.png");

        Sprite cypressSingle = LoadSprite(ArtDir + "/BG2_Cypress_Single.png");
        Sprite cypressCluster = LoadSprite(ArtDir + "/BG2_Cypress_Cluster.png");
        Sprite oliveTree = LoadSprite(ArtDir + "/BG2_Olive_Tree.png");
        Sprite watchtowerSprite = LoadSprite(ArtDir + "/BG2_Watchtower.png");
        Sprite ruinedWall = LoadSprite(ArtDir + "/BG2_Ruined_Wall.png");

        Sprite archSprite = LoadSprite(ArtDir + "/PROP_Doric_Arch.png");
        Sprite scaffoldSprite = LoadSprite(ArtDir + "/PROP_Timber_Scaffold_2Tier.png");
        Sprite statueAres = LoadSprite(ArtDir + "/PROP_Statue_Ares.png");
        Sprite brazierBowl = LoadSprite(ArtDir + "/PROP_Brazier_Bowl.png");
        Sprite triremeSprite = LoadSprite(ArtDir + "/PROP_Trireme_Galley.png");

        // Organic mossy earth & weathered cobblestone road tiles (directly from concept art!)
        Sprite[] roadTopSprites =
        {
            LoadSprite(ArtDir + "/TILE_KingdomRoad_Top_01.png"),
            LoadSprite(ArtDir + "/TILE_KingdomRoad_Top_02.png"),
            LoadSprite(ArtDir + "/TILE_KingdomRoad_Top_03.png"),
            LoadSprite(ArtDir + "/TILE_KingdomRoad_Top_04.png")
        };
        Sprite[] roadFillSprites =
        {
            LoadSprite(ArtDir + "/TILE_KingdomRoad_Fill_01.png"),
            LoadSprite(ArtDir + "/TILE_KingdomRoad_Fill_02.png"),
            LoadSprite(ArtDir + "/TILE_KingdomRoad_Fill_03.png"),
            LoadSprite(ArtDir + "/TILE_KingdomRoad_Fill_04.png")
        };
        Sprite roadDeepSprite = LoadSprite(ArtDir + "/TILE_KingdomRoad_Deep.png");

        // Carved Greek masonry tiles reserved strictly for elevated fortress battlements
        Sprite[] fortTopSprites =
        {
            LoadSprite(ArtDir + "/TILE_Causeway_Top_01.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Top_02.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Top_03.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Top_04.png")
        };
        Sprite[] fortFillSprites =
        {
            LoadSprite(ArtDir + "/TILE_Causeway_Fill_01.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Fill_02.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Fill_03.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Fill_04.png")
        };

        // Load live 16-frame animated prop & VFX sheets
        Sprite[] brazierFireFrames = LoadOrderedSheetSprites(PropsAnimDir + "/VFX_BrazierFire_16f_Sheet.png");
        Sprite[] watchtowerFlameFrames = LoadOrderedSheetSprites(PropsAnimDir + "/VFX_WatchtowerFlame_16f_Sheet.png");
        if (watchtowerFlameFrames.Length == 0) watchtowerFlameFrames = brazierFireFrames;
        Sprite[] watchtowerSmokeFrames = LoadOrderedSheetSprites(PropsAnimDir + "/VFX_WatchtowerSmoke_16f_Sheet.png");
        Sprite[] shipArcherIdleFrames = LoadOrderedSheetSprites(PropsAnimDir + "/PROP_ShipArcherCrew_Idle_16f_Sheet.png");
        Sprite[] shipArcherVolleyFrames = LoadOrderedSheetSprites(PropsAnimDir + "/PROP_ShipArcherCrew_Volley_16f_Sheet.png");
        Sprite[] fireArrowFrames = LoadOrderedSheetSprites(PropsAnimDir + "/VFX_FireArrow_16f_Sheet.png");

        Sprite particleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LegacyFxDir + "/FX_Pixel_Particle.png");
        Sprite wakeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LegacyFxDir + "/PROP_Ship_Wake.png");

        // 1. Main Camera: Native 640x360 PixelPerfectCamera with rock-steady vertical jump deadzone!
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(11.0f, 3.35f, -10f);

        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = (VirtualResY * 0.5f) / AssetsPpu; // 11.25u (40u x 22.5u)
        cam.backgroundColor = new Color(0.05f, 0.05f, 0.11f, 0f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.allowDynamicResolution = false;

        var urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
        urpCamData.renderPostProcessing = true;

        var ppc = camGo.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = AssetsPpu;
        ppc.refResolutionX = VirtualResX;
        ppc.refResolutionY = VirtualResY;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
        ppc.cropFrame = PixelPerfectCamera.CropFrame.StretchFill;

        var impulseSource = camGo.AddComponent<CinemachineImpulseSource>();
        var camRig = camGo.AddComponent<PixelSafeCameraRig>();
        camRig.refResolutionX = VirtualResX;
        camRig.refResolutionY = VirtualResY;
        camRig.assetsPPU = AssetsPpu;
        camRig.followOffset = new Vector2(4.0f, 3.35f);
        camRig.baseGroundCameraY = 3.35f;
        camRig.verticalJumpDeadzoneUp = 4.4f;
        camRig.minCameraPos = new Vector2(9.0f, 3.35f);
        camRig.maxCameraPos = new Vector2(248.0f, 8.5f);
        camRig.impulseSource = impulseSource;

        // 2. Global 2D Warm Sunset-Twilight Ambient Light
        var globalLightGo = new GameObject("GlobalLight2D_Twilight");
        var globalLight = globalLightGo.AddComponent<Light2D>();
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.color = new Color(0.88f, 0.74f, 0.86f, 1f);
        globalLight.intensity = 0.74f;

        // 3. Living 7-Layer Depth Stack (Zero Jump-Void Overscan on EVERY background layer!)
        var envRoot = new GameObject("Environment_Thermopylae");

        var windGo = new GameObject("KingdomWindGustController");
        windGo.transform.SetParent(envRoot.transform, false);
        var windCtrl = windGo.AddComponent<KingdomWindGustController>();
        windCtrl.gustIntervalSec = 4.5f;
        windCtrl.gustDurationSec = 2.6f;
        windCtrl.waveSweepMinX = -24f;
        windCtrl.waveSweepMaxX = 270f;
        windCtrl.waveSpeed = 22f;

        // 3a. Screen-Locked Full-Overscan Sunset Twilight Sky (640x512 = 40u x 32u)
        //     CRITICAL: Bottom edge rests at y = -1.75 (strictly ABOVE WaterLineWorldY = -1.85 so camera clear alpha=0 below waterline
        //     yields 100% real mirror water reflections while top reaches y = +30.25 -> IMPOSSIBLE to clip on any jump!)
        var skyRoot = new GameObject("Sky_SunsetOverscan");
        skyRoot.transform.SetParent(envRoot.transform, false);
        skyRoot.transform.position = new Vector3(11f, 14.05f, 0f);
        PlaceTiledLayer(skyRoot.transform, "SkyTile", skyOverscanSprite, mats.unlitSpriteMat, "Sky", 0, 3, 40f, 0f);

        // 3b. Truly Asymmetric Seamless Warm-Sunset Drifting Clouds (640x176 = 40u x 11u; ZERO mirror symmetry!)
        var cloudsRoot = new GameObject("Sky_DriftingClouds");
        cloudsRoot.transform.SetParent(envRoot.transform, false);
        cloudsRoot.transform.position = new Vector3(11f, 8.35f, 0f);
        for (int i = -1; i <= 3; i++)
        {
            CreateSpriteObj("CloudTile_" + (i + 1), cloudsSprite, mats.unlitSpriteMat, "Sky", 2, new Vector3(i * 40f, 0f, 0f), cloudsRoot.transform);
        }
        var cloudDrifter = cloudsRoot.AddComponent<DriftingCloudLayer>();
        cloudDrifter.driftSpeedUnitsPerSec = 0.45f;
        cloudDrifter.tileWidthUnits = 40f;
        cloudDrifter.pixelsPerUnit = AssetsPpu;

        // 3c. BG3 Seamless Kallidromos Mountains + 100% Intact Razor-Sharp Marble Acropolis Parthenon Landmark!
        var bg3Root = new GameObject("BG3_KallidromosMountains");
        bg3Root.transform.SetParent(envRoot.transform, false);
        bg3Root.transform.position = new Vector3(11f, 3.55f, 0f);
        CreateSpriteObj("Mountains_West", bg3Ridges, mats.unlitSpriteMat, "BG3", 0, new Vector3(-40f, 0f, 0f), bg3Root.transform);
        CreateSpriteObj("Mountains_Center", bg3Ridges, mats.unlitSpriteMat, "BG3", 0, new Vector3(0f, 0f, 0f), bg3Root.transform);
        CreateSpriteObj("Mountains_EastA", bg3Ridges, mats.unlitSpriteMat, "BG3", 0, new Vector3(40f, 0f, 0f), bg3Root.transform);
        CreateSpriteObj("Mountains_EastB", bg3Ridges, mats.unlitSpriteMat, "BG3", 0, new Vector3(80f, 0f, 0f), bg3Root.transform);
        // Mount the 100% solid dark-slate-extracted marble Acropolis Parthenon crest squarely onto the central-right ridge peak!
        CreateSpriteObj("Acropolis_Parthenon_Landmark", bg3Acropolis, mats.unlitSpriteMat, "BG3", 2, new Vector3(4.6f, 2.35f, 0f), bg3Root.transform);

        // 3d. BG2 Continuous Lush Mediterranean Hillside Understory (640x160 = 40u x 10u; bottom rests cleanly at y = -1.95, bushes FLUSH with road!)
        var bg2Root = new GameObject("BG2_LivingHillside");
        bg2Root.transform.SetParent(envRoot.transform, false);
        bg2Root.transform.position = new Vector3(11f, 0f, 0f);

        for (int i = -1; i <= 4; i++)
        {
            CreateSpriteObj("HillsideUnderstory_" + (i + 1), bg2Hillside, mats.unlitSpriteMat, "BG2", 0,
                new Vector3(i * 40f, 3.05f, 0f), bg2Root.transform);
        }

        var brazierLights = new List<Light2D>();
        BuildTastefulBg2FoliageAndWatchtowers(
            bg2Root.transform,
            cypressSingle, cypressCluster, oliveTree, watchtowerSprite, ruinedWall,
            watchtowerFlameFrames, watchtowerSmokeFrames,
            mats.quantizedTreeSwayMat, mats.quantizedLitMat, mats.unlitSpriteMat,
            brazierLights);

        // 4. Organic Kingdom Weathered Earth & Cobblestone Causeway (Continuous 280u — ZERO ugly black chasm rectangles!)
        Directory.CreateDirectory(TileDir);
        Tile[] roadTop = new Tile[4];
        Tile[] roadFill = new Tile[4];
        Tile[] fortTop = new Tile[4];
        Tile[] fortFill = new Tile[4];
        for (int i = 0; i < 4; i++)
        {
            roadTop[i] = CreateOrLoadTile(TileDir + "/Tile_KingdomRoadTop_0" + (i + 1) + ".asset", roadTopSprites[i]);
            roadFill[i] = CreateOrLoadTile(TileDir + "/Tile_KingdomRoadFill_0" + (i + 1) + ".asset", roadFillSprites[i]);
            fortTop[i] = CreateOrLoadTile(TileDir + "/Tile_CausewayTop_0" + (i + 1) + ".asset", fortTopSprites[i]);
            fortFill[i] = CreateOrLoadTile(TileDir + "/Tile_CausewayFill_0" + (i + 1) + ".asset", fortFillSprites[i]);
        }
        Tile roadDeep = CreateOrLoadTile(TileDir + "/Tile_KingdomRoadDeep.asset", roadDeepSprite);

        var gridGo = new GameObject("Play_LevelGrid");
        gridGo.AddComponent<Grid>();

        var tmGo = new GameObject("Tilemap_PlayGround");
        tmGo.transform.SetParent(gridGo.transform, false);
        tmGo.layer = 10; // Ground
        var tilemap = tmGo.AddComponent<Tilemap>();
        var tmRenderer = tmGo.AddComponent<TilemapRenderer>();
        tmRenderer.sortingLayerName = "Play";
        tmRenderer.sortingOrder = 0;
        tmRenderer.sharedMaterial = mats.quantizedLitMat;

        var tmRb = tmGo.AddComponent<Rigidbody2D>();
        tmRb.bodyType = RigidbodyType2D.Static;
        var tmCol = tmGo.AddComponent<TilemapCollider2D>();
        tmCol.compositeOperation = Collider2D.CompositeOperation.Merge;
        var compCol = tmGo.AddComponent<CompositeCollider2D>();

        // Continuous organic coastal embankment across all 280u (x = -14 .. +268)
        // NOTE: Only paint rows y = -1 and y = -2 (world y = 0.0 down to -2.0; row -3 stays empty so Mirror Water below -1.85 reflects cleanly!)
        for (int x = -14; x <= 268; x++)
        {
            int v = Mathf.Abs(x * 3 + 5) % 4;
            tilemap.SetTile(new Vector3Int(x, -1, 0), roadTop[v]);
            tilemap.SetTile(new Vector3Int(x, -2, 0), roadFill[(v + 1) % 4]);
        }

        // Put the boundary between trim rows 4 and 5 exactly on the waterline.
        // The last ground cell starts at 268. Crop the last repeat at its far edge.
        Sprite bankTrim = LoadSprite(ArtDir + "/PROP_Shoreline_BankTrim.png");
        float bankY = WaterLineWorldY + (5f - 8f) / AssetsPpu;
        for (int left = -14; left <= 268; left += 10)
        {
            int width = Mathf.Min(10, 269 - left);
            var bank = CreateSpriteObj("Shoreline_BankTrim_" + left, bankTrim,
                mats.quantizedLitMat, "Play", 2, new Vector3(left + width * 0.5f, bankY, 0f), gridGo.transform);
            if (width < 10)
            {
                bank.drawMode = SpriteDrawMode.Tiled;
                bank.tileMode = SpriteTileMode.Continuous;
                bank.size = new Vector2(width, 1f);
            }
        }

        // 3 Purposeful Elevated Greek Stone Fortress Battlements (carved stone contrast!)
        PaintTerrace(tilemap, 46, 64, 1, fortTop, fortFill);      // Screen 2 Fortress Battlement (+2u)
        tilemap.SetTile(new Vector3Int(65, 0, 0), fortTop[1]);    // Clean eastern stone descent step
        PaintTerrace(tilemap, 147, 163, 1, fortTop, fortFill);    // Screen 4 Mid-Pass Rampart (+2u)
        tilemap.SetTile(new Vector3Int(164, 0, 0), fortTop[2]);
        PaintTerrace(tilemap, 236, 266, 1, fortTop, fortFill);    // Screen 7 Eastern Sanctuary Bastion (+2u)
        tilemap.SetTile(new Vector3Int(235, 0, 0), fortTop[0]);

        tilemap.RefreshAllTiles();
        tmCol.ProcessTilemapChanges();
        compCol.generationType = CompositeCollider2D.GenerationType.Synchronous;
        compCol.GenerateGeometry();

        // 5. Disciplined, Uncluttered Landmark Composition (Preserves Wide Open Sunset Vistas!)
        var propsRoot = new GameObject("PlayBack_ArchitectureAndShrines");
        propsRoot.transform.SetParent(envRoot.transform, false);

        // Only 7 tastefully spaced Doric Archways across 280u (NEVER overlapping BG2 watchtowers!)
        float archHalfH = archSprite.bounds.extents.y;
        (float x, float surfaceY)[] archPlacements =
        {
            (0.5f, 0f),     // Screen 1 western coastal gate framing Hero (Hero = half-pillar height!)
            (55.0f, 2f),    // Screen 2 battlement arch
            (98.0f, 0f),    // Screen 3 olive grove ruin arch
            (155.0f, 2f),   // Screen 4 rampart arch
            (196.0f, 0f),   // Screen 5 approach colonnade
            (244.0f, 2f),   // Screen 7 sanctuary west arch
            (263.5f, 2f)    // Screen 7 sanctuary east arch
        };
        for (int i = 0; i < archPlacements.Length; i++)
        {
            var p = archPlacements[i];
            CreateSpriteObj("DoricArch_" + i, archSprite, mats.quantizedLitMat, "PlayBack", 2,
                new Vector3(p.x, p.surfaceY + archHalfH - 0.06f, 0f), propsRoot.transform);
        }

        // STRICT RULE: MAX 1 Double-Tier Timber Scaffold per 2+ screens, ALWAYS rooted 100% on SOLID ground right beside a fortress battlement!
        // ZERO floating scaffolds over chasms! ZERO clutter on Screen 1!
        (float x, float surfaceY)[] scaffoldPlacements =
        {
            (42.5f, 0f),    // Screen 2: rooted solidly beside Western Battlement wall (x=46) to climb up!
            (143.5f, 0f),   // Screen 4: rooted solidly beside Mid-Pass Rampart (x=147) to climb up!
            (231.5f, 0f)    // Screen 6-7: rooted solidly beside Eastern Sanctuary Bastion (x=236) to climb up!
        };
        for (int i = 0; i < scaffoldPlacements.Length; i++)
        {
            var s = scaffoldPlacements[i];
            CreateDoubleTierScaffold("TimberScaffold_" + i, scaffoldSprite, mats.quantizedLitMat, s.x, s.surfaceY, propsRoot.transform);
        }

        // 3 Interactive Statue of Ares Checkpoints with right-side fire-bowls (unlit until visited -> Press F to ignite & save JSON!)
        float statueHalfH = statueAres.bounds.extents.y;
        (float x, float surfaceY, string label)[] shrinePlacements =
        {
            (17.5f, 0f, "ShrineAres_StartGate"),
            (130.0f, 0f, "ShrineAres_MidPass"),
            (254.0f, 2f, "ShrineAres_EastSanctuary")
        };
        for (int i = 0; i < shrinePlacements.Length; i++)
        {
            var sh = shrinePlacements[i];
            var shrineSr = CreateSpriteObj(sh.label, statueAres, mats.quantizedLitMat, "PlayBack", 4,
                new Vector3(sh.x, sh.surfaceY + statueHalfH - 0.04f, 0f), propsRoot.transform);

            // Single right-side fire-bowl marks checkpoint visited once ignited (matches Director's statue fire-bowl rule!)
            var brazierRefs = CreateAnimatedBrazier(sh.label + "_Brazier", brazierBowl, brazierFireFrames, mats.quantizedLitMat, mats.unlitSpriteMat,
                sh.x + 2.4f, sh.surfaceY, i * 3.1f, propsRoot.transform, brazierLights);

            var savepoint = shrineSr.gameObject.AddComponent<AresStatueSavepoint>();
            var spSo = new SerializedObject(savepoint);
            spSo.FindProperty("checkpointId").stringValue = sh.label;
            spSo.FindProperty("stageId").stringValue = "Era1_Thermopylae";
            spSo.FindProperty("brazierFireObject").objectReferenceValue = brazierRefs.fireObject;
            spSo.FindProperty("brazierPointLight").objectReferenceValue = brazierRefs.pointLight;
            spSo.FindProperty("interactRadius").floatValue = 3.2f;
            spSo.FindProperty("startLit").boolValue = false;
            spSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // Restrained coastal signal braziers illuminating key landmarks (never spamming every few meters!)
        (float x, float surfaceY)[] extraBraziers =
        {
            (-3.2f, 0f), (49.5f, 2f), (61.5f, 2f),
            (103.0f, 0f), (151.0f, 2f), (191.5f, 0f), (248.5f, 2f)
        };
        for (int i = 0; i < extraBraziers.Length; i++)
        {
            var eb = extraBraziers[i];
            CreateAnimatedBrazier("CoastalBrazier_" + i, brazierBowl, brazierFireFrames, mats.quantizedLitMat, mats.unlitSpriteMat,
                eb.x, eb.surfaceY, i * 2.3f, propsRoot.transform, brazierLights);
        }

        // 6. Crewed triremes at native 212x122, with integer pixel offsets from the waterline.
        //    Rendered strictly ON TOP of water sparkles so the ship, crimson sail & 5 deck archers read crystal clear!
        var shipsRoot = new GameObject("WaterBand_AegeanFleet");
        shipsRoot.transform.SetParent(envRoot.transform, false);

        var shipList = new List<BuoyantWarShip>();
        (string name, float x, float yOff, float speed, float phase)[] fleetConfigs =
        {
            // Unified Greek naval escort patrolling steadily along the Thermopylae strait (75u even spacing — never collide!)
            ("Trireme_Alpha",   4.0f, -2.4375f, 0.28f, 0.0f),
            ("Trireme_Beta",   79.0f, -2.50f,   0.28f, 1.8f),
            ("Trireme_Gamma", 154.0f, -2.4375f, 0.28f, 3.4f),
            ("Trireme_Delta", 229.0f, -2.50f,   0.28f, 5.1f)
        };
        for (int i = 0; i < fleetConfigs.Length; i++)
        {
            var fc = fleetConfigs[i];
            var ship = CreateEnlargedCrewedTrireme(
                fc.name, triremeSprite, wakeSprite,
                watchtowerFlameFrames, shipArcherIdleFrames, shipArcherVolleyFrames, fireArrowFrames,
                mats.quantizedLitMat, mats.unlitSpriteMat,
                new Vector3(fc.x, WaterLineWorldY + fc.yOff, 0f),
                fc.speed, fc.phase, -22f, 278f,
                shipsRoot.transform, brazierLights);
            shipList.Add(ship);
        }

        // Bottom lethal KillZone trigger with automatic respawn at last lit Ares Statue
        var killZoneGo = new GameObject("KillZone_AegeanAbyss");
        killZoneGo.layer = 12;
        killZoneGo.transform.position = new Vector3(128f, -5.5f, 0f);
        var kzCol = killZoneGo.AddComponent<BoxCollider2D>();
        kzCol.isTrigger = true;
        kzCol.size = new Vector2(320f, 1.5f);
        killZoneGo.AddComponent<KillZoneRespawnHandler>();

        // 7. Restored Director-Preferred Roman Spear Hero (at half-pillar scale until SpearKnight16 preview is approved!)
        var heroGo = BuildRestoredRomanSpearHero(mats.quantizedLitMat);
        camRig.followTarget = heroGo.transform;

        // 8. Battlefield Stage Director
        var directorGo = new GameObject("BattlefieldStageDirector");
        var director = directorGo.AddComponent<BattlefieldStageDirector>();
        director.waterLineWorldY = WaterLineWorldY;
        director.waterReflectionEnabled = true;
        director.pixelsPerUnit = AssetsPpu;
        director.trackedCamera = cam;
        director.fxPixelSprite = particleSprite;
        director.salvoIntervalSec = 7.0f;
        director.autoFireSalvos = true;
        director.flickeringBraziers = brazierLights.ToArray();
        director.godRayShafts = Array.Empty<SpriteRenderer>();
        director.warShips = shipList.ToArray();
        director.parallaxLayers = new[]
        {
            // Sky screen-locked (0,0); BG2=0.96 / BG3=0.86 keep bottom edges hidden behind stone bank at max jump while keeping water alpha=0!
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "Sky", layerRoot = skyRoot.transform, parallaxFactorX = 0.00f, parallaxFactorY = 0.00f },
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "Clouds", layerRoot = cloudsRoot.transform, parallaxFactorX = 0.06f, parallaxFactorY = 0.45f },
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "BG3", layerRoot = bg3Root.transform, parallaxFactorX = 0.16f, parallaxFactorY = 0.86f },
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "BG2", layerRoot = bg2Root.transform, parallaxFactorX = 0.36f, parallaxFactorY = 0.96f }
        };

        BuildHdTelemetryOverlay();
        return scene;
    }

    private static void BuildTastefulBg2FoliageAndWatchtowers(
        Transform parent,
        Sprite cypressSingle, Sprite cypressCluster, Sprite oliveTree, Sprite watchtower, Sprite ruinedWall,
        Sprite[] flameFrames, Sprite[] smokeFrames,
        Material treeSwayMat, Material litMat, Material unlitMat,
        List<Light2D> lightsOut)
    {
        // Root every tree, olive bush, and hill watchtower cleanly INSIDE the painted BG2 hillside soil (y = -0.35)!
        float rootY = -0.35f;

        // 3 Distant Hill-Perched Signal Watchtowers (Screen 1 far-right knoll clear of both Screen 1 Shrine & Screen 2 Arch!)
        float[] towerXs = { 13.5f, 70.0f, 126.0f };
        float towerHalfH = watchtower.bounds.extents.y;
        for (int i = 0; i < towerXs.Length; i++)
        {
            // Perched slightly higher on the rocky hillside knoll (+0.65u) just like approved concept art!
            var wtSr = CreateSpriteObj("BG2_Watchtower_" + i, watchtower, litMat, "BG2", 2,
                new Vector3(towerXs[i], rootY + 0.65f + towerHalfH, 0f), parent);

            if (smokeFrames.Length > 0)
            {
                var smokeGo = new GameObject("WatchtowerSmoke_16f");
                smokeGo.transform.SetParent(wtSr.transform, false);
                smokeGo.transform.localPosition = new Vector3(0.42f, 2.78f, 0f);
                var smSr = smokeGo.AddComponent<SpriteRenderer>();
                smSr.sprite = smokeFrames[0];
                smSr.sharedMaterial = unlitMat;
                smSr.sortingLayerName = "BG2";
                smSr.sortingOrder = 3;
                smSr.color = new Color(1f, 1f, 1f, 0.94f);
                var smLoop = smokeGo.AddComponent<AnimatedSpriteLoop2D>();
                smLoop.targetRenderer = smSr;
                smLoop.frames = smokeFrames;
                smLoop.framesPerSecond = 10f;
                smLoop.initialPhaseOffset = i * 4.5f;
            }

            if (flameFrames.Length > 0)
            {
                var fireGo = new GameObject("WatchtowerFlame_16f");
                fireGo.transform.SetParent(wtSr.transform, false);
                fireGo.transform.localPosition = new Vector3(0.06f, 2.52f, 0f);
                var fSr = fireGo.AddComponent<SpriteRenderer>();
                fSr.sprite = flameFrames[0];
                fSr.sharedMaterial = unlitMat;
                fSr.sortingLayerName = "BG2";
                fSr.sortingOrder = 4;
                var fLoop = fireGo.AddComponent<AnimatedSpriteLoop2D>();
                fLoop.targetRenderer = fSr;
                fLoop.frames = flameFrames;
                fLoop.framesPerSecond = 14f;
                fLoop.initialPhaseOffset = i * 3.7f;
            }

            var lGo = new GameObject("WatchtowerBeaconLight");
            lGo.transform.SetParent(wtSr.transform, false);
            lGo.transform.localPosition = new Vector3(0.06f, 2.85f, 0f);
            var l2d = lGo.AddComponent<Light2D>();
            l2d.lightType = Light2D.LightType.Point;
            l2d.color = new Color(1f, 0.58f, 0.24f, 1f);
            l2d.intensity = 1.6f;
            l2d.pointLightInnerRadius = 0.4f;
            l2d.pointLightOuterRadius = 4.2f;
            lightsOut.Add(l2d);
        }

        // Restrained, poetic Kingdom tree composition — leaves open sunset valleys & Parthenon sightlines!
        float cSingleH = cypressSingle.bounds.extents.y;
        float cClusterH = cypressCluster.bounds.extents.y;
        float oliveH = oliveTree.bounds.extents.y;

        float[] singleXs = { -15f, -5.5f, 11.5f, 24.5f, 44f, 58f, 84f, 108f, 142f, 162f };
        for (int i = 0; i < singleXs.Length; i++)
        {
            var sr = CreateSpriteObj("BG2_CypressSingle_" + i, cypressSingle, treeSwayMat, "BG2", 6,
                new Vector3(singleXs[i], rootY + cSingleH, 0f), parent);
            sr.flipX = (i % 2 == 1);
        }

        float[] clusterXs = { -22f, 32f, 78f, 116f, 152f };
        for (int i = 0; i < clusterXs.Length; i++)
        {
            var sr = CreateSpriteObj("BG2_CypressCluster_" + i, cypressCluster, treeSwayMat, "BG2", 5,
                new Vector3(clusterXs[i], rootY + cClusterH, 0f), parent);
            sr.flipX = (i % 2 == 1);
        }

        float[] oliveXs = { -10f, 3.0f, 38f, 64f, 96f, 134f, 168f };
        for (int i = 0; i < oliveXs.Length; i++)
        {
            var sr = CreateSpriteObj("BG2_OliveTree_" + i, oliveTree, treeSwayMat, "BG2", 4,
                new Vector3(oliveXs[i], rootY + oliveH, 0f), parent);
            sr.flipX = (i % 2 == 0);
        }
    }

    private static void PaintTerrace(Tilemap tilemap, int xStart, int xEnd, int topTileY, Tile[] topTiles, Tile[] fillTiles)
    {
        for (int x = xStart; x <= xEnd; x++)
        {
            int v = Mathf.Abs(x * 5 + 3) % 4;
            tilemap.SetTile(new Vector3Int(x, topTileY, 0), topTiles[v]);
            for (int y = topTileY - 1; y >= 0; y--)
            {
                tilemap.SetTile(new Vector3Int(x, y, 0), fillTiles[(v + y + 4) % 4]);
            }
        }
    }

    private static void CreateDoubleTierScaffold(string name, Sprite sprite, Material mat, float worldX, float surfaceY, Transform parent)
    {
        float halfH = sprite.bounds.extents.y;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(worldX, surfaceY + halfH - 0.04f, 0f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = mat;
        sr.sortingLayerName = "PlayBack";
        sr.sortingOrder = 6;

        // Pixel-measured 113x124 Double-Tier Timber Scaffold: Tier 1 top plank = 3.315u (row 69), Tier 2 top plank = 6.495u (row 19)!
        CreateOneWayDeckChild(go.transform, "Deck_Tier1", new Vector2(0f, -0.70f), new Vector2(6.2f, 0.36f));
        CreateOneWayDeckChild(go.transform, "Deck_Tier2", new Vector2(0f, 2.48f), new Vector2(6.2f, 0.36f));
    }

    private static void CreateOneWayDeckChild(Transform parent, string deckName, Vector2 localOffset, Vector2 size)
    {
        var deck = new GameObject(deckName);
        deck.layer = 11; // OneWayPlatform
        deck.transform.SetParent(parent, false);
        deck.transform.localPosition = new Vector3(localOffset.x, localOffset.y, 0f);

        var col = deck.AddComponent<BoxCollider2D>();
        col.size = size;
        col.usedByEffector = true;

        var eff = deck.AddComponent<PlatformEffector2D>();
        eff.useOneWay = true;
        eff.surfaceArc = 160f;
    }

    private static (GameObject fireObject, Light2D pointLight) CreateAnimatedBrazier(
        string name, Sprite bowlSprite, Sprite[] fireFrames,
        Material litMat, Material unlitMat,
        float worldX, float surfaceY, float phaseOffset,
        Transform parent, List<Light2D> lightsOut)
    {
        float halfH = bowlSprite.bounds.extents.y;
        var bSr = CreateSpriteObj(name, bowlSprite, litMat, "PlayBack", 7,
            new Vector3(worldX, surfaceY + halfH - 0.04f, 0f), parent);

        GameObject fireGo = null;
        if (fireFrames.Length > 0)
        {
            fireGo = new GameObject("BrazierFire_16f");
            fireGo.transform.SetParent(bSr.transform, false);
            fireGo.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            var fSr = fireGo.AddComponent<SpriteRenderer>();
            fSr.sprite = fireFrames[0];
            fSr.sharedMaterial = unlitMat;
            fSr.sortingLayerName = "PlayBack";
            fSr.sortingOrder = 8;

            var loop = fireGo.AddComponent<AnimatedSpriteLoop2D>();
            loop.targetRenderer = fSr;
            loop.frames = fireFrames;
            loop.framesPerSecond = 15f;
            loop.initialPhaseOffset = phaseOffset;
        }

        var lGo = new GameObject("BrazierPointLight");
        lGo.transform.SetParent(bSr.transform, false);
        lGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
        var l2d = lGo.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = new Color(1f, 0.56f, 0.22f, 1f);
        l2d.intensity = 2.2f;
        l2d.pointLightInnerRadius = 0.7f;
        l2d.pointLightOuterRadius = 5.6f;
        l2d.falloffIntensity = 0.55f;
        lightsOut.Add(l2d);
        return (fireGo, l2d);
    }

    private static BuoyantWarShip CreateEnlargedCrewedTrireme(
        string name, Sprite shipSprite, Sprite wakeSprite,
        Sprite[] fireFrames, Sprite[] archerIdleFrames, Sprite[] archerVolleyFrames, Sprite[] arrowFrames,
        Material litMat, Material unlitMat,
        Vector3 pos, float sailSpeed, float phaseOffset, float minWrapX, float maxWrapX,
        Transform parent, List<Light2D> lightsOut)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        bool facingRight = sailSpeed >= 0f;
        float dirSign = facingRight ? 1f : -1f;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shipSprite;
        sr.sharedMaterial = litMat;
        sr.sortingLayerName = "WaterBand";
        sr.sortingOrder = 4;
        sr.flipX = !facingRight;

        Transform wakeTf = null;
        if (wakeSprite != null)
        {
            var wakeGo = new GameObject("Wake");
            wakeGo.transform.SetParent(go.transform, false);
            wakeGo.transform.localPosition = new Vector3(-dirSign * 3.375f, -2.375f, 0f);
            var wakeSr = wakeGo.AddComponent<SpriteRenderer>();
            wakeSr.sprite = wakeSprite;
            wakeSr.sharedMaterial = unlitMat;
            wakeSr.sortingLayerName = "WaterBand";
            wakeSr.sortingOrder = 3;
            wakeTf = wakeGo.transform;
        }

        // The 24x24 flame's base sits at the rim (170, 75) relative to hull pivot (106, 61).
        Vector3 prowLocal = new Vector3(dirSign * 4.00f, -0.875f, 0f);
        if (fireFrames.Length > 0)
        {
            var fireGo = new GameObject("ProwBrazierFire_16f");
            fireGo.transform.SetParent(go.transform, false);
            fireGo.transform.localPosition = prowLocal;
            var fSr = fireGo.AddComponent<SpriteRenderer>();
            fSr.sprite = fireFrames[0];
            fSr.sharedMaterial = unlitMat;
            fSr.sortingLayerName = "WaterBand";
            fSr.sortingOrder = 6;

            var fLoop = fireGo.AddComponent<AnimatedSpriteLoop2D>();
            fLoop.targetRenderer = fSr;
            fLoop.frames = fireFrames;
            fLoop.framesPerSecond = 15f;
            fLoop.initialPhaseOffset = phaseOffset * 2.1f;
        }

        // Warm deck illumination so the larger Trireme & 5 archers read unmistakably on dark twilight water!
        var lightGo = new GameObject("ProwBrazierLight");
        lightGo.transform.SetParent(go.transform, false);
        lightGo.transform.localPosition = prowLocal + Vector3.up * 0.5f;
        var l2d = lightGo.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = new Color(1f, 0.68f, 0.36f, 1f);
        l2d.intensity = 2.3f;
        l2d.pointLightInnerRadius = 1.2f;
        l2d.pointLightOuterRadius = 6.5f;
        lightsOut.Add(l2d);

        // Enlarged 128x48 Crewed Deck Archers (5 archers + steersman) seated cleanly on enlarged deck rail
        var crewGo = new GameObject("TriremeArcherCrew");
        crewGo.transform.SetParent(go.transform, false);
        crewGo.transform.localPosition = new Vector3(-dirSign * 0.50f, -1.5625f, 0f);
        var crewSr = crewGo.AddComponent<SpriteRenderer>();
        if (archerIdleFrames.Length > 0) crewSr.sprite = archerIdleFrames[0];
        crewSr.sharedMaterial = litMat;
        crewSr.sortingLayerName = "WaterBand";
        crewSr.sortingOrder = 7;
        crewSr.flipX = !facingRight;

        Transform[] muzzles = new Transform[5];
        for (int m = 0; m < 5; m++)
        {
            var mGo = new GameObject("ArcherMuzzle_" + m);
            mGo.transform.SetParent(crewGo.transform, false);
            float mx = Mathf.Lerp(-2.5f, 2.5f, m / 4f) * dirSign;
            mGo.transform.localPosition = new Vector3(mx, 1.65f, 0f);
            muzzles[m] = mGo.transform;
        }

        var crewCtrl = crewGo.AddComponent<TriremeArcherCrew>();
        var crewSo = new SerializedObject(crewCtrl);
        crewSo.FindProperty("crewRenderer").objectReferenceValue = crewSr;
        AssignSpriteArrayProp(crewSo.FindProperty("idleFrames"), archerIdleFrames);
        AssignSpriteArrayProp(crewSo.FindProperty("volleyFrames"), archerVolleyFrames);
        AssignSpriteArrayProp(crewSo.FindProperty("fireArrowFrames"), arrowFrames);
        crewSo.FindProperty("fps").floatValue = 16f;
        crewSo.FindProperty("releaseFrameIndex").intValue = 8;
        crewSo.FindProperty("maxSupportRangeX").floatValue = 40f;
        crewSo.FindProperty("arrowSortingLayer").stringValue = "PlayFront";
        crewSo.FindProperty("arrowSortingOrder").intValue = 14;
        crewSo.FindProperty("arrowMaterial").objectReferenceValue = unlitMat;
        var muzzlesProp = crewSo.FindProperty("archerMuzzleOffsets");
        muzzlesProp.arraySize = muzzles.Length;
        for (int m = 0; m < muzzles.Length; m++)
            muzzlesProp.GetArrayElementAtIndex(m).objectReferenceValue = muzzles[m];
        crewSo.ApplyModifiedPropertiesWithoutUndo();

        var ship = go.AddComponent<BuoyantWarShip>();
        ship.baseWaterY = pos.y;
        ship.sailSpeed = sailSpeed;
        ship.minWrapX = minWrapX;
        ship.maxWrapX = maxWrapX;
        ship.pixelsPerUnit = AssetsPpu;
        ship.bobAmplitude = 0.125f;
        ship.bobFrequency = 1.55f;
        ship.pitchAngleDeg = 0f;
        ship.phaseOffset = phaseOffset;
        ship.wakeVisual = wakeTf;
        ship.prowBrazierLight = l2d;
        return ship;
    }

    private static GameObject BuildRestoredRomanSpearHero(Material litMat)
    {
        var heroGo = new GameObject("Hero_RomanSpear");
        heroGo.tag = "Player";
        heroGo.layer = 8; // Player
        heroGo.transform.position = new Vector3(5.0f, 0.08f, 0f);

        var sr = heroGo.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Play";
        sr.sortingOrder = 10;
        sr.sharedMaterial = litMat;

        // Restored Director-preferred Roman Spear Knight (PPU=32 -> 3.25u = exact half-pillar height!)
        // New gpt-6.3-astra SpearKnight16 stays out of Unity until Director approves its preview GIFs!
        var idleFrames = LoadOrderedSheetSprites(PolearmHeroDir + "/CHAR_Hero_E1_Polearm_Idle_12f_Sheet.png");
        var runFrames = LoadOrderedSheetSprites(PolearmHeroDir + "/CHAR_Hero_E1_Polearm_Run_12f_Sheet.png");
        var dashFrames = LoadOrderedSheetSprites(PolearmHeroDir + "/CHAR_Hero_E1_Polearm_DashAttack_12f_Sheet.png");
        var jumpFrames = LoadOrderedSheetSprites(PolearmHeroDir + "/CHAR_Hero_E1_Polearm_Jump_12f_Sheet.png");
        var jumpAtkFrames = LoadOrderedSheetSprites(PolearmHeroDir + "/CHAR_Hero_E1_Polearm_JumpAttack_12f_Sheet.png");
        var combo30Frames = LoadOrderedSheetSprites(PolearmHeroDir + "/CHAR_Hero_E1_Polearm_Combo30_Sheet.png");

        if (idleFrames.Length > 0) sr.sprite = idleFrames[0];

        var heroRimGo = new GameObject("HeroRimLight2D");
        heroRimGo.transform.SetParent(heroGo.transform, false);
        heroRimGo.transform.localPosition = new Vector3(0.3f, 1.9f, 0f);
        var heroRim = heroRimGo.AddComponent<Light2D>();
        heroRim.lightType = Light2D.LightType.Point;
        heroRim.color = new Color(1f, 0.86f, 0.72f, 1f);
        heroRim.intensity = 1.15f;
        heroRim.pointLightInnerRadius = 0.4f;
        heroRim.pointLightOuterRadius = 3.6f;

        var rb = heroGo.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 1.0f;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        var col = heroGo.AddComponent<CapsuleCollider2D>();
        col.size = new Vector2(0.72f, 2.45f);
        col.offset = new Vector2(0f, 1.225f);

        var groundCheckGo = new GameObject("GroundCheck");
        groundCheckGo.transform.SetParent(heroGo.transform, false);
        groundCheckGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);

        var animDriver = heroGo.AddComponent<HeroAnimatorDriver>();
        animDriver.targetRenderer = sr;
        animDriver.idleFrames = idleFrames;
        animDriver.runFrames = runFrames;
        animDriver.dashAttackFrames = dashFrames;
        animDriver.jumpFrames = jumpFrames;
        animDriver.jumpAttackFrames = jumpAtkFrames;
        animDriver.combo30Frames = combo30Frames;
        animDriver.callVolleyFrames = idleFrames; // Temporary until SpearKnight16 CallVolley_16f is approved!
        animDriver.movesetFps = 16f;
        animDriver.comboFps = 20f;

        var moveCtrl = heroGo.AddComponent<HeroMovementController>();
        var moveSo = new SerializedObject(moveCtrl);
        moveSo.FindProperty("moveSpeed").floatValue = 9.5f;
        moveSo.FindProperty("jumpSpeed").floatValue = 16.5f;
        moveSo.FindProperty("groundMask").intValue = (1 << 10) | (1 << 11);
        moveSo.FindProperty("groundCheck").objectReferenceValue = groundCheckGo.transform;
        moveSo.FindProperty("groundCheckSize").vector2Value = new Vector2(0.76f, 0.22f);
        moveSo.ApplyModifiedPropertiesWithoutUndo();

        var enchantLightGo = new GameObject("WeaponEnchantLight2D");
        enchantLightGo.transform.SetParent(heroGo.transform, false);
        enchantLightGo.transform.localPosition = new Vector3(0.6f, 1.35f, 0f);
        var enchantLight = enchantLightGo.AddComponent<Light2D>();
        enchantLight.lightType = Light2D.LightType.Point;
        enchantLight.color = new Color(1f, 0.416f, 0.169f, 1f); // #FF6A2B Temper Flame
        enchantLight.intensity = 2.4f;
        enchantLight.pointLightInnerRadius = 0.5f;
        enchantLight.pointLightOuterRadius = 4.2f;
        enchantLight.enabled = false;

        var vitals = heroGo.AddComponent<HeroVitalsAndFervor>();
        var vitalsSo = new SerializedObject(vitals);
        vitalsSo.FindProperty("equippedMeleeWeaponId").stringValue = "wep_e1_pilum";
        vitalsSo.FindProperty("equippedRangedWeaponId").stringValue = "wep_e1_recurve_bow";
        vitalsSo.FindProperty("weaponEnchantLight").objectReferenceValue = enchantLight;
        vitalsSo.ApplyModifiedPropertiesWithoutUndo();

        heroGo.AddComponent<FervorSkillVfxBridge>();

        var combatCtrl = heroGo.AddComponent<HeroCombatController>();
        var combatSo = new SerializedObject(combatCtrl);
        combatSo.FindProperty("dashSpeed").floatValue = 18.5f;
        combatSo.FindProperty("plungeSpeed").floatValue = 23.0f;
        combatSo.ApplyModifiedPropertiesWithoutUndo();

        return heroGo;
    }

    private static void BuildHdTelemetryOverlay()
    {
        var canvasGo = new GameObject("UI_HD_OverlayCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        var panelGo = new GameObject("Gate2Badge");
        panelGo.transform.SetParent(canvasGo.transform, false);
        var panelImg = panelGo.AddComponent<Image>();
        panelImg.color = new Color(0.06f, 0.05f, 0.10f, 0.58f);
        var panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 1f);
        panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot = new Vector2(0f, 1f);
        panelRt.anchoredPosition = new Vector2(24f, -20f);
        panelRt.sizeDelta = new Vector2(1180f, 62f);

        var textGo = new GameObject("TelemetryText");
        textGo.transform.SetParent(panelGo.transform, false);
        var txt = textGo.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 16;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.color = new Color(0.96f, 0.90f, 0.78f, 0.95f);
        txt.alignment = TextAnchor.MiddleLeft;
        txt.text = "EPOCH OF WAR  |  ERA 1 THERMOPYLAE GATE 3 FOUNDATION  (640x360 PPU=16 Zero-Mixel | 280u 7-Screen)\n" +
                   "A/D Move | Space Jump | J/LMB Combo | Shift Dash | E/RMB Volley | Q Heal(1) | R Enchant(2) | C Cleave(3) | V Edict(4) | F Save Statue";
        var txtRt = textGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(16f, 6f);
        txtRt.offsetMax = new Vector2(-16f, -6f);
    }

    private static void AssignSpriteArrayProp(SerializedProperty prop, Sprite[] sprites)
    {
        prop.arraySize = sprites != null ? sprites.Length : 0;
        for (int i = 0; i < prop.arraySize; i++)
            prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }

    private static void PlaceTiledLayer(
        Transform parent, string baseName, Sprite sprite, Material mat,
        string sortingLayer, int order, int count, float tileWidth, float yOffset)
    {
        int start = -(count / 2);
        for (int i = 0; i < count; i++)
        {
            CreateSpriteObj(baseName + "_" + i, sprite, mat, sortingLayer, order,
                new Vector3((start + i) * tileWidth, yOffset, 0f), parent);
        }
    }

    private static SpriteRenderer CreateSpriteObj(
        string name, Sprite sprite, Material mat, string sortingLayer, int order, Vector3 pos, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = mat;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        return sr;
    }

    private static Tile CreateOrLoadTile(string path, Sprite sprite)
    {
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.Grid;
            AssetDatabase.CreateAsset(tile, path);
        }
        else
        {
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.Grid;
            EditorUtility.SetDirty(tile);
        }
        return tile;
    }

    private static Sprite LoadSprite(string path)
    {
        var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sp == null)
            throw new InvalidOperationException("Failed to load Sprite at " + path);
        return sp;
    }

    private static Sprite[] LoadOrderedSheetSprites(string path)
    {
        var all = AssetDatabase.LoadAllAssetsAtPath(path);
        return all.OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
    }

    private static void EnsureSceneInBuildSettings(string scenePath)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == scenePath))
        {
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
