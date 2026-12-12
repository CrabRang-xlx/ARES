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
/// Builds the formal 7-screen (280 world units) Living Thermopylae Era 1 stage at native 640x360 (PPU=16, 100% 1:1 Zero-Mixel):
/// - Seamless starry twilight sky + endlessly drifting pixel clouds (DriftingCloudLayer)
/// - Seamless BG3 Kallidromos cliffs with unique Acropolis Parthenon landmark
/// - 180u living BG2 Mediterranean cypress/olive groves swaying to intermittent coastal gusts (KingdomWindGustController)
///   + 3 distant stone signal watchtowers with live 16-frame fire + 16-frame rising smoke plumes
/// - 280u modular coastal stone causeway Tilemap + Doric marble archways (2x Hero height) + double-tier one-way timber scaffolds
///   + 3 Statue of Ares Checkpoints with 16-frame burning stone braziers & flickering Point Light 2D
/// - 4 buoyant crewed Trireme War Galleys with 16-frame prow fires + 5 animated deck archers responding to Hero's E/RMB Naval Volley!
/// - Playable 112-frame Kingdom16 Golden-Helmed Hero (7 x 16f clips, half-pillar height, 0% scale drift)
/// Run via: unity command script run --file AgentScripts/Build_Gate2.cs --entry Build_Gate2.All
/// </summary>
public static class Build_Gate2
{
    private const string ScenePath = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
    private const string ArtDir = "Assets/Art/Era1/Thermopylae";
    private const string PropsAnimDir = "Assets/Art/Era1/PropsAnim";
    private const string HeroDir = "Assets/Art/Era1/Hero/Kingdom16";
    private const string LegacyFxDir = "Assets/Art/Era1/StageGate2";
    private const string MatDir = "Assets/Materials";
    private const string TileDir = "Assets/Art/Era1/Thermopylae/Tiles";

    private const int VirtualResX = 640;
    private const int VirtualResY = 360;
    private const int AssetsPpu = 16;
    private const float WaterLineWorldY = -1.75f;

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

        return "Gate 2 Living Thermopylae build complete: 280u 7-screen stage at 640x360 PPU=16, 112f Kingdom16 Hero, drifting clouds, gusting foliage, 16f fires/smoke & 4 crewed Trireme archer galleys wired.";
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
        string[] dirs = { ArtDir, PropsAnimDir, HeroDir };
        foreach (string dir in dirs)
        {
            if (!Directory.Exists(dir)) continue;
            // Import NormalMaps first so Secondary Texture binding succeeds in one pass
            foreach (string file in Directory.GetFiles(dir, "*_NormalMap.png"))
                AssetDatabase.ImportAsset(file.Replace('\\', '/'), ImportAssetOptions.ForceUpdate);

            foreach (string file in Directory.GetFiles(dir, "*.png"))
            {
                if (file.EndsWith("_NormalMap.png", StringComparison.OrdinalIgnoreCase)) continue;
                string assetPath = file.Replace('\\', '/');
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }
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
        litMat.SetFloat("_AmbientFloor", 0.36f);
        litMat.SetFloat("_RimStrength", 0.30f);
        litMat.SetFloat("_WindSway", 0f);
        litMat.SetFloat("_WindAnchorTop", 0f);
        EditorUtility.SetDirty(litMat);

        // Intermittent gust-coupled foliage sway (trunk anchored at bottom: _WindAnchorTop = 0)
        var treeSwayMat = LoadOrCreateMaterial(MatDir + "/MAT_QuantizedTreeSway.mat", quantShader);
        treeSwayMat.SetFloat("_LightSteps", 4f);
        treeSwayMat.SetFloat("_AmbientFloor", 0.56f);
        treeSwayMat.SetFloat("_RimStrength", 0.22f);
        treeSwayMat.SetFloat("_WindSway", 2.4f);
        treeSwayMat.SetFloat("_WindSpeed", 2.6f);
        treeSwayMat.SetFloat("_WindAnchorTop", 0f);
        EditorUtility.SetDirty(treeSwayMat);

        var waterMat = LoadOrCreateMaterial(MatDir + "/MAT_KingdomMirrorWater.mat", waterShader);
        waterMat.SetColor("_WaterShallowColor", new Color(0.20f, 0.14f, 0.24f, 1f));
        waterMat.SetColor("_WaterDeepColor", new Color(0.07f, 0.06f, 0.13f, 1f));
        waterMat.SetColor("_ShoreFoamColor", new Color(0.86f, 0.65f, 0.58f, 1f));
        waterMat.SetColor("_SparkleColor", new Color(0.99f, 0.80f, 0.56f, 1f));
        waterMat.SetFloat("_ReflectionScale", 1.0f);
        waterMat.SetFloat("_ReflectionStrength", 0.82f);
        waterMat.SetFloat("_RippleAmplitudePx", 2.2f);
        waterMat.SetFloat("_RippleSpeed", 2.0f);
        waterMat.SetFloat("_FireShimmerStrength", 1.05f);
        waterMat.SetFloat("_RainIntensity", 0.28f);
        waterMat.SetFloat("_ShockwaveDistortPx", 5.5f);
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

        // Load formal extracted Kingdom Two Crowns Era 1 art (100% native 1:1 PPU=16 scale)
        Sprite skySprite = LoadSprite(ArtDir + "/BG_Sky_Twilight_Seamless.png");
        Sprite cloudsSprite = LoadSprite(ArtDir + "/BG_Clouds_Drifting_Seamless.png");
        Sprite bg3Acropolis = LoadSprite(ArtDir + "/BG3_Kallidromos_Acropolis.png");
        Sprite bg3Ridges = LoadSprite(ArtDir + "/BG3_Kallidromos_Ridges.png");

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

        Sprite[] causewayTopSprites =
        {
            LoadSprite(ArtDir + "/TILE_Causeway_Top_01.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Top_02.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Top_03.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Top_04.png")
        };
        Sprite[] causewayFillSprites =
        {
            LoadSprite(ArtDir + "/TILE_Causeway_Fill_01.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Fill_02.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Fill_03.png"),
            LoadSprite(ArtDir + "/TILE_Causeway_Fill_04.png")
        };
        Sprite seawallSprite = LoadSprite(ArtDir + "/TILE_Causeway_Seawall.png");

        // Load live 16-frame animated prop & VFX sheets
        Sprite[] brazierFireFrames = LoadOrderedSheetSprites(PropsAnimDir + "/VFX_BrazierFire_16f_Sheet.png");
        Sprite[] watchtowerSmokeFrames = LoadOrderedSheetSprites(PropsAnimDir + "/VFX_WatchtowerSmoke_16f_Sheet.png");
        Sprite[] shipArcherIdleFrames = LoadOrderedSheetSprites(PropsAnimDir + "/PROP_ShipArcherCrew_Idle_16f_Sheet.png");
        Sprite[] shipArcherVolleyFrames = LoadOrderedSheetSprites(PropsAnimDir + "/PROP_ShipArcherCrew_Volley_16f_Sheet.png");
        Sprite[] fireArrowFrames = LoadOrderedSheetSprites(PropsAnimDir + "/VFX_FireArrow_16f_Sheet.png");

        Sprite godRaySprite = AssetDatabase.LoadAssetAtPath<Sprite>(LegacyFxDir + "/FX_GodRay_Shaft.png");
        Sprite particleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LegacyFxDir + "/FX_Pixel_Particle.png");
        Sprite wakeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LegacyFxDir + "/PROP_Ship_Wake.png");

        // 1. Main Camera: Native 640x360 PixelPerfectCamera (PPU=16 -> 1080p exact 3x / 720p exact 2x Zero-Mixel!)
        // Hero is 50px = 3.125u = 13.9% of 22.5u screen height = exact half of the 6.2u Doric archway column!
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(10.0f, 3.35f, -10f);

        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = (VirtualResY * 0.5f) / AssetsPpu; // 11.25u (total height 22.5u, width 40u)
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
        camRig.minCameraPos = new Vector2(8.0f, 3.35f);
        camRig.maxCameraPos = new Vector2(248.0f, 12.5f);
        camRig.impulseSource = impulseSource;

        // 2. Global 2D Twilight Ambient Light (rich coral-lavender dusk so Kingdom foliage reads warmly while braziers pop!)
        var globalLightGo = new GameObject("GlobalLight2D_Twilight");
        var globalLight = globalLightGo.AddComponent<Light2D>();
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.color = new Color(0.84f, 0.72f, 0.88f, 1f);
        globalLight.intensity = 0.68f;

        // 3. Living 7-Layer Depth Stack (Sky -> Drifting Clouds -> BG3 Mountains -> BG2 Gusting Foliage & Watchtowers -> BG1 -> Play -> WaterBand)
        var envRoot = new GameObject("Environment_Thermopylae");

        // Intermittent Coastal Wind Gust Controller (drives _GlobalWindGust & _GlobalWindWaveX across all BG2 trees)
        var windGo = new GameObject("KingdomWindGustController");
        windGo.transform.SetParent(envRoot.transform, false);
        var windCtrl = windGo.AddComponent<KingdomWindGustController>();
        windCtrl.gustIntervalSec = 4.2f;
        windCtrl.gustDurationSec = 2.8f;
        windCtrl.waveSweepMinX = -24f;
        windCtrl.waveSweepMaxX = 270f;
        windCtrl.waveSpeed = 24f;

        // 3a. Seamless Starry Twilight Sky (640x270 = 40u x 16.875u, covers y = -2.2 .. +14.675 right behind horizon & clouds!)
        var skyRoot = new GameObject("Sky_Twilight");
        skyRoot.transform.SetParent(envRoot.transform, false);
        skyRoot.transform.position = new Vector3(10f, 6.25f, 0f);
        PlaceTiledLayer(skyRoot.transform, "SkyTile", skySprite, mats.unlitSpriteMat, "Sky", 0, 3, 40f, 0f);

        // 3b. Endlessly Drifting Mauve Cumulus Clouds (1280x144 = 80u x 9.0u mirror-paired -> 100% invisible seamless wrap!)
        var cloudsRoot = new GameObject("Sky_DriftingClouds");
        cloudsRoot.transform.SetParent(envRoot.transform, false);
        cloudsRoot.transform.position = new Vector3(10f, 8.6f, 0f);
        for (int i = -1; i <= 2; i++)
        {
            CreateSpriteObj("CloudTile_" + (i + 1), cloudsSprite, mats.unlitSpriteMat, "Sky", 2, new Vector3(i * 80f, 0f, 0f), cloudsRoot.transform);
        }
        var cloudDrifter = cloudsRoot.AddComponent<DriftingCloudLayer>();
        cloudDrifter.driftSpeedUnitsPerSec = 0.65f;
        cloudDrifter.tileWidthUnits = 80f;
        cloudDrifter.pixelsPerUnit = AssetsPpu;

        // 3c. BG3 Far Kallidromos Coastal Cliffs (640x176 = 40u x 11u; bottom sits cleanly below shoreline at y = -2.2 .. +8.8)
        // Unique Acropolis Parthenon placed at center-early ridge; flanking tiles use Parthenon-free seamless ridges!
        var bg3Root = new GameObject("BG3_KallidromosMountains");
        bg3Root.transform.SetParent(envRoot.transform, false);
        bg3Root.transform.position = new Vector3(10f, 3.35f, 0f);
        CreateSpriteObj("Mountains_West", bg3Ridges, mats.unlitSpriteMat, "BG3", 0, new Vector3(-40f, 0f, 0f), bg3Root.transform);
        CreateSpriteObj("Mountains_Acropolis", bg3Acropolis, mats.unlitSpriteMat, "BG3", 0, new Vector3(0f, 0f, 0f), bg3Root.transform);
        CreateSpriteObj("Mountains_EastA", bg3Ridges, mats.unlitSpriteMat, "BG3", 0, new Vector3(40f, 0f, 0f), bg3Root.transform);
        CreateSpriteObj("Mountains_EastB", bg3Ridges, mats.unlitSpriteMat, "BG3", 0, new Vector3(80f, 0f, 0f), bg3Root.transform);

        // 3d. BG2 Living Mediterranean Coastline (~176u wide in BG2 parallax space -> spans entire 280u level!)
        // Every cypress & olive tree uses MAT_QuantizedTreeSway; 3 Watchtowers carry live 16f burning fires + 16f rising smoke!
        var bg2Root = new GameObject("BG2_LivingCoastline");
        bg2Root.transform.SetParent(envRoot.transform, false);
        bg2Root.transform.position = new Vector3(10f, 0f, 0f);

        var brazierLights = new List<Light2D>();
        BuildLivingBg2Coastline(
            bg2Root.transform,
            cypressSingle, cypressCluster, oliveTree, watchtowerSprite, ruinedWall,
            brazierFireFrames, watchtowerSmokeFrames,
            mats.quantizedTreeSwayMat, mats.quantizedLitMat, mats.unlitSpriteMat,
            brazierLights);

        // Subtle diagonal twilight God Rays across early vista & sanctuary areas
        var godRayList = new List<SpriteRenderer>();
        if (godRaySprite != null)
        {
            float[] rayXs = { 6f, 48f, 126f, 206f, 256f };
            for (int i = 0; i < rayXs.Length; i++)
            {
                var raySr = CreateSpriteObj("GodRay_" + i, godRaySprite, mats.unlitSpriteMat, "PlayBack", 1, new Vector3(rayXs[i], 6.4f, 0f), envRoot.transform);
                raySr.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
                raySr.color = new Color(1f, 0.78f, 0.56f, 0.08f);
                godRayList.Add(raySr);
            }
        }

        // 4. REAL Modular 280u Stone Causeway Tilemap + CompositeCollider2D (7+ Screens: x = -12 .. +268!)
        Directory.CreateDirectory(TileDir);
        Tile[] topTiles = new Tile[4];
        Tile[] fillTiles = new Tile[4];
        for (int i = 0; i < 4; i++)
        {
            topTiles[i] = CreateOrLoadTile(TileDir + "/Tile_CausewayTop_0" + (i + 1) + ".asset", causewayTopSprites[i]);
            fillTiles[i] = CreateOrLoadTile(TileDir + "/Tile_CausewayFill_0" + (i + 1) + ".asset", causewayFillSprites[i]);
        }
        Tile seawallTile = CreateOrLoadTile(TileDir + "/Tile_CausewaySeawall.asset", seawallSprite);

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

        // Coastal Chasms over Aegean KillZone (bridged by aerial timber scaffolds)
        bool IsChasm(int x) => (x >= 57 && x <= 60) || (x >= 145 && x <= 148) || (x >= 211 && x <= 214);

        // Main continuous coastal stone causeway from x = -12 to +268 (280 world units = 7.0 full 40u screens!)
        for (int x = -12; x <= 268; x++)
        {
            if (IsChasm(x)) continue;
            int v = Mathf.Abs(x * 3 + 7) % 4;
            tilemap.SetTile(new Vector3Int(x, -1, 0), topTiles[v]);
            tilemap.SetTile(new Vector3Int(x, -2, 0), fillTiles[(v + 1) % 4]);
            tilemap.SetTile(new Vector3Int(x, -3, 0), seawallTile);
        }

        // Raised Stone Battlement Terraces across the 7 screens (rich vertical combat elevation!)
        PaintTerrace(tilemap, 39, 53, 1, topTiles, fillTiles);    // Screen 2: Lower Battlement (+2u)
        tilemap.SetTile(new Vector3Int(38, 0, 0), topTiles[0]);   // Stone step up
        PaintTerrace(tilemap, 97, 111, 2, topTiles, fillTiles);   // Screen 3: High Ruin Causeway (+3u)
        PaintTerrace(tilemap, 160, 172, 1, topTiles, fillTiles);  // Screen 5: West Cliff Terrace (+2u)
        PaintTerrace(tilemap, 173, 186, 2, topTiles, fillTiles);  // Screen 5: High Siege Rampart (+3u)
        tilemap.SetTile(new Vector3Int(159, 0, 0), topTiles[2]);
        PaintTerrace(tilemap, 240, 266, 1, topTiles, fillTiles);  // Screen 7: Eastern Elite Bastion (+2u)
        tilemap.SetTile(new Vector3Int(239, 0, 0), topTiles[1]);

        // Synchronously bake CompositeCollider2D geometry right after SetTile
        tilemap.RefreshAllTiles();
        tmCol.ProcessTilemapChanges();
        compCol.generationType = CompositeCollider2D.GenerationType.Synchronous;
        compCol.GenerateGeometry();

        // 5. Formal Modular Architecture: Doric Archways (pillar ~6.2u = 2x Hero!), Double-Tier Timber Scaffolds,
        //    3 Statue of Ares Checkpoints, and Blazing 16-Frame Stone Braziers!
        var propsRoot = new GameObject("PlayBack_ArchitectureAndShrines");
        propsRoot.transform.SetParent(envRoot.transform, false);

        // Doric Marble Archways (bottom sits cleanly on ground surface y = surfaceY)
        float archHalfH = archSprite.bounds.extents.y;
        (float x, float surfaceY)[] archPlacements =
        {
            (0.5f, 0f),
            (31.5f, 0f),
            (46.0f, 2f),
            (80.0f, 0f),
            (104.0f, 3f),
            (134.0f, 0f),
            (179.0f, 3f),
            (203.0f, 0f),
            (226.0f, 0f),
            (248.0f, 2f),
            (263.5f, 2f)
        };
        for (int i = 0; i < archPlacements.Length; i++)
        {
            var p = archPlacements[i];
            CreateSpriteObj("DoricArch_" + i, archSprite, mats.quantizedLitMat, "PlayBack", 2,
                new Vector3(p.x, p.surfaceY + archHalfH - 0.06f, 0f), propsRoot.transform);
        }

        // Double-Tier Timber Battle Scaffolds (exact 1:1 sprite + dual one-way PlatformEffector2D decks!)
        (float x, float surfaceY)[] scaffoldPlacements =
        {
            (24.5f, 0f),    // Screen 1 right side — leaves BG2 smoking watchtower completely unobstructed!
            (58.5f, 0f),    // Screen 2 aerial chasm bridge!
            (88.5f, 0f),    // Screen 3 twin siege scaffold west
            (114.5f, 0f),   // Screen 3 east descent scaffold
            (146.5f, 0f),   // Screen 4 chasm bridge
            (166.5f, 2f),   // Screen 5 elevated double-tier tower
            (194.5f, 0f),   // Screen 6 approach scaffold
            (212.5f, 0f),   // Screen 6 east chasm bridge
            (234.0f, 0f)    // Screen 7 bastion approach
        };
        for (int i = 0; i < scaffoldPlacements.Length; i++)
        {
            var s = scaffoldPlacements[i];
            CreateDoubleTierScaffold("TimberScaffold_" + i, scaffoldSprite, mats.quantizedLitMat, s.x, s.surfaceY, propsRoot.transform);
        }

        // 3 Statue of Ares Checkpoints flanked by twin burning 16-frame stone braziers!
        float statueHalfH = statueAres.bounds.extents.y;
        (float x, float surfaceY, string label)[] shrinePlacements =
        {
            (11.5f, 0f, "ShrineAres_StartGate"),
            (126.0f, 0f, "ShrineAres_MidPass"),
            (256.0f, 2f, "ShrineAres_EastSanctuary")
        };
        for (int i = 0; i < shrinePlacements.Length; i++)
        {
            var sh = shrinePlacements[i];
            CreateSpriteObj(sh.label, statueAres, mats.quantizedLitMat, "PlayBack", 4,
                new Vector3(sh.x, sh.surfaceY + statueHalfH - 0.04f, 0f), propsRoot.transform);

            // Twin lit stone braziers flanking Ares (right brazier burns to mark checkpoint visited!)
            CreateAnimatedBrazier(sh.label + "_BrazierL", brazierBowl, brazierFireFrames, mats.quantizedLitMat, mats.unlitSpriteMat,
                sh.x - 2.3f, sh.surfaceY, i * 3.1f, propsRoot.transform, brazierLights);
            CreateAnimatedBrazier(sh.label + "_BrazierR", brazierBowl, brazierFireFrames, mats.quantizedLitMat, mats.unlitSpriteMat,
                sh.x + 2.3f, sh.surfaceY, i * 3.1f + 5.7f, propsRoot.transform, brazierLights);
        }

        // Additional coastal signal braziers illuminating key combat zones across the 280u causeway
        (float x, float surfaceY)[] extraBraziers =
        {
            (-2.5f, 0f), (27.5f, 0f), (42.5f, 2f), (51.5f, 2f),
            (74.0f, 0f), (102.0f, 3f), (141.0f, 0f), (163.0f, 2f),
            (182.0f, 3f), (206.0f, 0f), (244.0f, 2f), (261.0f, 2f)
        };
        for (int i = 0; i < extraBraziers.Length; i++)
        {
            var eb = extraBraziers[i];
            CreateAnimatedBrazier("CoastalBrazier_" + i, brazierBowl, brazierFireFrames, mats.quantizedLitMat, mats.unlitSpriteMat,
                eb.x, eb.surfaceY, i * 2.3f, propsRoot.transform, brazierLights);
        }

        // 6. Bottom Aegean Water Band: 4 Buoyant Crewed Trireme War Galleys with 16f Prow Fires + 5 Deck Archers!
        var shipsRoot = new GameObject("WaterBand_AegeanFleet");
        shipsRoot.transform.SetParent(envRoot.transform, false);

        var shipList = new List<BuoyantWarShip>();
        (string name, float x, float yOff, float speed, float phase)[] fleetConfigs =
        {
            ("Trireme_Alpha", 13.5f, -2.42f,  0.42f, 0.0f),  // Right in Screen 1 & Naval Volley range on frame 0!
            ("Trireme_Beta",  76.0f, -2.55f, -0.38f, 1.8f),
            ("Trireme_Gamma", 148.0f, -2.42f,  0.45f, 3.4f),
            ("Trireme_Delta", 222.0f, -2.50f, -0.40f, 5.1f)
        };
        for (int i = 0; i < fleetConfigs.Length; i++)
        {
            var fc = fleetConfigs[i];
            var ship = CreateCrewedTrireme(
                fc.name, triremeSprite, wakeSprite,
                brazierFireFrames, shipArcherIdleFrames, shipArcherVolleyFrames, fireArrowFrames,
                mats.quantizedLitMat, mats.unlitSpriteMat,
                new Vector3(fc.x, WaterLineWorldY + fc.yOff, 0f),
                fc.speed, fc.phase, -18f, 276f,
                shipsRoot.transform, brazierLights);
            shipList.Add(ship);
        }

        // Bottom lethal KillZone trigger spanning entire 280u coast
        var killZoneGo = new GameObject("KillZone_AegeanAbyss");
        killZoneGo.layer = 12;
        killZoneGo.transform.position = new Vector3(128f, -4.5f, 0f);
        var kzCol = killZoneGo.AddComponent<BoxCollider2D>();
        kzCol.isTrigger = true;
        kzCol.size = new Vector2(320f, 1.5f);

        // 7. Playable 112-Frame Kingdom16 Golden-Helmed Hero (50px tall = exact half-pillar height, 0% scale drift!)
        var heroGo = BuildPlayableKingdomHero(mats.quantizedLitMat);
        camRig.followTarget = heroGo.transform;

        // 8. Battlefield Stage Director (parallax, flickering fires, God rays, fleet salvos & mirror water globals)
        var directorGo = new GameObject("BattlefieldStageDirector");
        var director = directorGo.AddComponent<BattlefieldStageDirector>();
        director.waterLineWorldY = WaterLineWorldY;
        director.waterReflectionEnabled = true;
        director.pixelsPerUnit = AssetsPpu;
        director.trackedCamera = cam;
        director.fxPixelSprite = particleSprite;
        director.salvoIntervalSec = 6.5f;
        director.autoFireSalvos = true;
        director.flickeringBraziers = brazierLights.ToArray();
        director.godRayShafts = godRayList.ToArray();
        director.warShips = shipList.ToArray();
        director.parallaxLayers = new[]
        {
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "Sky", layerRoot = skyRoot.transform, parallaxFactorX = 0.02f, parallaxFactorY = 0.01f },
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "Clouds", layerRoot = cloudsRoot.transform, parallaxFactorX = 0.08f, parallaxFactorY = 0.03f },
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "BG3", layerRoot = bg3Root.transform, parallaxFactorX = 0.18f, parallaxFactorY = 0.06f },
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "BG2", layerRoot = bg2Root.transform, parallaxFactorX = 0.42f, parallaxFactorY = 0.12f }
        };

        // 9. Crisp Native HD Telemetry Overlay Canvas (Dual-Canvas verification)
        BuildHdTelemetryOverlay();

        return scene;
    }

    private static void BuildLivingBg2Coastline(
        Transform parent,
        Sprite cypressSingle, Sprite cypressCluster, Sprite oliveTree, Sprite watchtower, Sprite ruinedWall,
        Sprite[] fireFrames, Sprite[] smokeFrames,
        Material treeSwayMat, Material litMat, Material unlitMat,
        List<Light2D> lightsOut)
    {
        float groundY = -1.0f;

        // 3 Distant Stone Signal Watchtowers across the 180u BG2 horizon — each with live 16f fire & rising 16f smoke!
        // Placed at localX = 7.5 (world x = 17.5, completely clear between Ares Shrine & Timber Scaffold on Screen 1!)
        float[] towerXs = { 7.5f, 66.0f, 126.0f };
        float towerHalfH = watchtower.bounds.extents.y;
        for (int i = 0; i < towerXs.Length; i++)
        {
            var wtSr = CreateSpriteObj("BG2_Watchtower_" + i, watchtower, litMat, "BG2", 2,
                new Vector3(towerXs[i], groundY + towerHalfH, 0f), parent);

            // Live 16-frame smoke plume curling high above the watchtower iron fire basket
            if (smokeFrames.Length > 0)
            {
                var smokeGo = new GameObject("WatchtowerSmoke_16f");
                smokeGo.transform.SetParent(wtSr.transform, false);
                smokeGo.transform.localPosition = new Vector3(0.06f, 2.75f, 0f);
                var smSr = smokeGo.AddComponent<SpriteRenderer>();
                smSr.sprite = smokeFrames[0];
                smSr.sharedMaterial = unlitMat;
                smSr.sortingLayerName = "BG2";
                smSr.sortingOrder = 3;
                smSr.color = new Color(0.92f, 0.88f, 0.96f, 0.85f);
                var smLoop = smokeGo.AddComponent<AnimatedSpriteLoop2D>();
                smLoop.targetRenderer = smSr;
                smLoop.frames = smokeFrames;
                smLoop.framesPerSecond = 10f;
                smLoop.initialPhaseOffset = i * 4.5f;
            }

            // Live 16-frame blazing beacon fire inside the watchtower iron basket
            if (fireFrames.Length > 0)
            {
                var fireGo = new GameObject("WatchtowerFire_16f");
                fireGo.transform.SetParent(wtSr.transform, false);
                fireGo.transform.localPosition = new Vector3(0.06f, 2.38f, 0f);
                var fSr = fireGo.AddComponent<SpriteRenderer>();
                fSr.sprite = fireFrames[0];
                fSr.sharedMaterial = unlitMat;
                fSr.sortingLayerName = "BG2";
                fSr.sortingOrder = 4;
                var fLoop = fireGo.AddComponent<AnimatedSpriteLoop2D>();
                fLoop.targetRenderer = fSr;
                fLoop.frames = fireFrames;
                fLoop.framesPerSecond = 14f;
                fLoop.initialPhaseOffset = i * 3.7f;
            }

            var lGo = new GameObject("WatchtowerBeaconLight");
            lGo.transform.SetParent(wtSr.transform, false);
            lGo.transform.localPosition = new Vector3(0.06f, 2.9f, 0f);
            var l2d = lGo.AddComponent<Light2D>();
            l2d.lightType = Light2D.LightType.Point;
            l2d.color = new Color(1f, 0.58f, 0.22f, 1f);
            l2d.intensity = 2.0f;
            l2d.pointLightInnerRadius = 0.5f;
            l2d.pointLightOuterRadius = 5.5f;
            lightsOut.Add(l2d);
        }

        // Ruined ivy stone walls along the BG2 ridge
        float wallHalfH = ruinedWall.bounds.extents.y;
        float[] wallXs = { -16f, 25f, 52f, 88f, 114f, 148f };
        for (int i = 0; i < wallXs.Length; i++)
        {
            var sr = CreateSpriteObj("BG2_RuinedWall_" + i, ruinedWall, litMat, "BG2", 1,
                new Vector3(wallXs[i], groundY + wallHalfH, 0f), parent);
            sr.flipX = (i % 2 == 1);
        }

        // Dense, rhythmic Mediterranean cypress & olive groves swaying to intermittent coastal wind gusts!
        float cSingleH = cypressSingle.bounds.extents.y;
        float cClusterH = cypressCluster.bounds.extents.y;
        float oliveH = oliveTree.bounds.extents.y;

        float[] clusterXs = { -22f, -6f, 18f, 36f, 58f, 78f, 102f, 136f, 158f };
        for (int i = 0; i < clusterXs.Length; i++)
        {
            var sr = CreateSpriteObj("BG2_CypressCluster_" + i, cypressCluster, treeSwayMat, "BG2", 5,
                new Vector3(clusterXs[i], groundY + cClusterH - 0.15f, 0f), parent);
            sr.flipX = (i % 2 == 1);
        }

        float[] oliveXs = { -12f, 3.5f, 28f, 46f, 72f, 94f, 118f, 144f, 166f };
        for (int i = 0; i < oliveXs.Length; i++)
        {
            var sr = CreateSpriteObj("BG2_OliveTree_" + i, oliveTree, treeSwayMat, "BG2", 6,
                new Vector3(oliveXs[i], groundY + oliveH - 0.25f, 0f), parent);
            sr.flipX = (i % 2 == 0);
        }

        float[] singleXs = { -28f, -1f, 15f, 32f, 41f, 62f, 83f, 108f, 131f, 152f, 172f };
        for (int i = 0; i < singleXs.Length; i++)
        {
            var sr = CreateSpriteObj("BG2_CypressSingle_" + i, cypressSingle, treeSwayMat, "BG2", 7,
                new Vector3(singleXs[i], groundY + cSingleH - 0.2f, 0f), parent);
            sr.flipX = (i % 2 == 1);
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

        // Tier 1 one-way deck (+2.85u above surface -> localY = -0.40u)
        CreateOneWayDeckChild(go.transform, "Deck_Tier1", new Vector2(0f, -0.40f), new Vector2(5.4f, 0.34f));
        // Tier 2 one-way deck (+5.70u above surface -> localY = +2.45u)
        CreateOneWayDeckChild(go.transform, "Deck_Tier2", new Vector2(0f, 2.45f), new Vector2(5.4f, 0.34f));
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

    private static void CreateAnimatedBrazier(
        string name, Sprite bowlSprite, Sprite[] fireFrames,
        Material litMat, Material unlitMat,
        float worldX, float surfaceY, float phaseOffset,
        Transform parent, List<Light2D> lightsOut)
    {
        float halfH = bowlSprite.bounds.extents.y;
        var bSr = CreateSpriteObj(name, bowlSprite, litMat, "PlayBack", 7,
            new Vector3(worldX, surfaceY + halfH - 0.04f, 0f), parent);

        // Live 16-frame burning flame sitting right on the brazier coal bed
        if (fireFrames.Length > 0)
        {
            var fireGo = new GameObject("BrazierFire_16f");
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
        l2d.intensity = 2.4f;
        l2d.pointLightInnerRadius = 0.7f;
        l2d.pointLightOuterRadius = 5.8f;
        l2d.falloffIntensity = 0.55f;
        lightsOut.Add(l2d);
    }

    private static BuoyantWarShip CreateCrewedTrireme(
        string name, Sprite shipSprite, Sprite wakeSprite,
        Sprite[] fireFrames, Sprite[] archerIdleFrames, Sprite[] archerVolleyFrames, Sprite[] arrowFrames,
        Material litMat, Material unlitMat,
        Vector3 pos, float sailSpeed, float phaseOffset, float minWrapX, float maxWrapX,
        Transform parent, List<Light2D> lightsOut)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        // PROP_Trireme_Galley unflipped faces RIGHT (ram + prow brazier on right!)
        bool facingRight = sailSpeed >= 0f;
        float dirSign = facingRight ? 1f : -1f;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shipSprite;
        sr.sharedMaterial = litMat;
        sr.sortingLayerName = "WaterBand";
        sr.sortingOrder = 4;
        sr.flipX = !facingRight;

        // Wake ripple trailing behind the hull
        Transform wakeTf = null;
        if (wakeSprite != null)
        {
            var wakeGo = new GameObject("Wake");
            wakeGo.transform.SetParent(go.transform, false);
            wakeGo.transform.localPosition = new Vector3(-dirSign * 2.4f, -1.65f, 0f);
            var wakeSr = wakeGo.AddComponent<SpriteRenderer>();
            wakeSr.sprite = wakeSprite;
            wakeSr.sharedMaterial = unlitMat;
            wakeSr.sortingLayerName = "WaterBand";
            wakeSr.sortingOrder = 3;
            wakeTf = wakeGo.transform;
        }

        // Live 16-frame animated prow brazier flame inside the Trireme's iron prow basket!
        Vector3 prowLocal = new Vector3(dirSign * 3.05f, -0.18f, 0f);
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

        var lightGo = new GameObject("ProwBrazierLight");
        lightGo.transform.SetParent(go.transform, false);
        lightGo.transform.localPosition = prowLocal + new Vector3(0f, 0.55f, 0f);
        var l2d = lightGo.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = new Color(1f, 0.60f, 0.24f, 1f);
        l2d.intensity = 2.0f;
        l2d.pointLightInnerRadius = 0.4f;
        l2d.pointLightOuterRadius = 4.6f;
        lightsOut.Add(l2d);

        // Live Crewed Deck Archers (5 archers + steersman) listening to Hero's E/RMB NavalArcherVolleyBus!
        var crewGo = new GameObject("TriremeArcherCrew");
        crewGo.transform.SetParent(go.transform, false);
        crewGo.transform.localPosition = new Vector3(-dirSign * 0.35f, -0.82f, 0f);
        var crewSr = crewGo.AddComponent<SpriteRenderer>();
        if (archerIdleFrames.Length > 0) crewSr.sprite = archerIdleFrames[0];
        crewSr.sharedMaterial = litMat;
        crewSr.sortingLayerName = "WaterBand";
        crewSr.sortingOrder = 7;
        crewSr.flipX = !facingRight;

        // 5 evenly spaced archer bow muzzles along the wooden deck rail
        Transform[] muzzles = new Transform[5];
        for (int m = 0; m < 5; m++)
        {
            var mGo = new GameObject("ArcherMuzzle_" + m);
            mGo.transform.SetParent(crewGo.transform, false);
            float mx = Mathf.Lerp(-1.8f, 1.8f, m / 4f) * dirSign;
            mGo.transform.localPosition = new Vector3(mx, 1.35f, 0f);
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
        crewSo.FindProperty("maxSupportRangeX").floatValue = 38f;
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
        ship.bobAmplitude = 0.14f;
        ship.bobFrequency = 1.65f;
        ship.pitchAngleDeg = 2.2f;
        ship.phaseOffset = phaseOffset;
        ship.wakeVisual = wakeTf;
        ship.prowBrazierLight = l2d;
        return ship;
    }

    private static GameObject BuildPlayableKingdomHero(Material litMat)
    {
        var heroGo = new GameObject("Hero_KingdomSpartan");
        heroGo.tag = "Player";
        heroGo.layer = 8; // Player
        heroGo.transform.position = new Vector3(4.5f, 0.08f, 0f);

        var sr = heroGo.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Play";
        sr.sortingOrder = 10;
        sr.sharedMaterial = litMat;

        var idleFrames = LoadOrderedSheetSprites(HeroDir + "/CHAR_Hero_E1_Kingdom_Idle_16f_Sheet.png");
        var runFrames = LoadOrderedSheetSprites(HeroDir + "/CHAR_Hero_E1_Kingdom_Run_16f_Sheet.png");
        var slashFrames = LoadOrderedSheetSprites(HeroDir + "/CHAR_Hero_E1_Kingdom_Slash_16f_Sheet.png");
        var jumpFrames = LoadOrderedSheetSprites(HeroDir + "/CHAR_Hero_E1_Kingdom_Jump_16f_Sheet.png");
        var dashFrames = LoadOrderedSheetSprites(HeroDir + "/CHAR_Hero_E1_Kingdom_DashAttack_16f_Sheet.png");
        var jumpAtkFrames = LoadOrderedSheetSprites(HeroDir + "/CHAR_Hero_E1_Kingdom_JumpAttack_16f_Sheet.png");
        var callVolleyFrames = LoadOrderedSheetSprites(HeroDir + "/CHAR_Hero_E1_Kingdom_CallVolley_16f_Sheet.png");

        if (idleFrames.Length > 0) sr.sprite = idleFrames[0];

        // Subtle warm heroic rim light so golden helmet & crimson cape pop cleanly against dusk foliage
        var heroRimGo = new GameObject("HeroRimLight2D");
        heroRimGo.transform.SetParent(heroGo.transform, false);
        heroRimGo.transform.localPosition = new Vector3(0.3f, 1.8f, 0f);
        var heroRim = heroRimGo.AddComponent<Light2D>();
        heroRim.lightType = Light2D.LightType.Point;
        heroRim.color = new Color(1f, 0.86f, 0.68f, 1f);
        heroRim.intensity = 1.15f;
        heroRim.pointLightInnerRadius = 0.4f;
        heroRim.pointLightOuterRadius = 3.5f;

        var rb = heroGo.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 1.0f;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        // Exact collision capsule for 50px (3.125u) Kingdom16 Hero!
        var col = heroGo.AddComponent<CapsuleCollider2D>();
        col.size = new Vector2(0.85f, 2.75f);
        col.offset = new Vector2(0f, 1.375f);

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
        animDriver.combo30Frames = slashFrames; // 16-frame 2-beat Kingdom crescent slash combo!
        animDriver.callVolleyFrames = callVolleyFrames;
        animDriver.movesetFps = 16f;
        animDriver.comboFps = 18f;

        var moveCtrl = heroGo.AddComponent<HeroMovementController>();
        var moveSo = new SerializedObject(moveCtrl);
        moveSo.FindProperty("moveSpeed").floatValue = 9.5f;
        moveSo.FindProperty("jumpSpeed").floatValue = 16.5f; // Apex 4.25u -> effortlessly clears +2.85u scaffold tiers!
        moveSo.FindProperty("groundMask").intValue = (1 << 10) | (1 << 11);
        moveSo.FindProperty("groundCheck").objectReferenceValue = groundCheckGo.transform;
        moveSo.FindProperty("groundCheckSize").vector2Value = new Vector2(0.76f, 0.22f);
        moveSo.ApplyModifiedPropertiesWithoutUndo();

        var combatCtrl = heroGo.AddComponent<HeroCombatController>();
        var combatSo = new SerializedObject(combatCtrl);
        combatSo.FindProperty("dashSpeed").floatValue = 16.5f;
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
        panelImg.color = new Color(0.06f, 0.05f, 0.10f, 0.62f);
        var panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 1f);
        panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot = new Vector2(0f, 1f);
        panelRt.anchoredPosition = new Vector2(24f, -20f);
        panelRt.sizeDelta = new Vector2(960f, 64f);

        var textGo = new GameObject("TelemetryText");
        textGo.transform.SetParent(panelGo.transform, false);
        var txt = textGo.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 17;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.color = new Color(0.96f, 0.90f, 0.78f, 0.95f);
        txt.alignment = TextAnchor.MiddleLeft;
        txt.text = "EPOCH OF WAR  |  ERA 1 THERMOPYLAE LIVING STAGE  (640x360 PPU=16 Zero-Mixel | 280u 7-Screen)\n" +
                   "A/D Move  |  Space Jump  |  J/LMB 16f Crescent Slash  |  Shift Dash  |  Air+J Plunge  |  E/RMB Naval Volley";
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
