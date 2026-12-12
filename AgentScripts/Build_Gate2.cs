using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
/// Run via: unity command script run --file AgentScripts/Build_Gate2.cs --entry Build_Gate2.All
/// </summary>
public static class Build_Gate2
{
    private const string ScenePath = "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity";
    private const string StageArtDir = "Assets/Art/Era1/StageGate2";
    private const string HeroAnimDir = "Assets/Art/Era1/Hero/Anim";
    private const string MatDir = "Assets/Materials";
    private const string TileDir = "Assets/Art/Era1/StageGate2/Tiles";
    private const float WaterLineWorldY = -1.85f;

    public static string All()
    {
        ConfigureTagAndLayerManager();
        ConfigureQualityAndPhysics();
        ReimportStageAndHeroArt();

        var materials = CreateOrUpdateMaterials();
        WireUrpAndRenderer2D(materials.waterMat);

        var scene = BuildThermopylaeSandboxScene(materials);
        EditorSceneManager.SaveScene(scene, ScenePath);
        EnsureSceneInBuildSettings(ScenePath);
        AssetDatabase.SaveAssets();

        return "Gate 2 build complete: " + ScenePath + " saved, URP 2D WaterReflectionRendererFeature2D wired, 90-frame Hero ready.";
    }

    private sealed class Gate2Materials
    {
        public Material quantizedLitMat;
        public Material quantizedBannerMat;
        public Material waterMat;
        public Material unlitSpriteMat;
    }

    private static void ConfigureTagAndLayerManager()
    {
        var tagManagerAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
        var so = new SerializedObject(tagManagerAsset);

        // 1. Configure 7-layer depth stack + UI Sorting Layers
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

        // 2. Configure Physics2D User Layers (8..13)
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
        {
            layersProp.GetArrayElementAtIndex(index).stringValue = name;
        }
    }

    private static void ConfigureQualityAndPhysics()
    {
        QualitySettings.antiAliasing = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
        Time.fixedDeltaTime = 1f / 60f;
        Physics2D.gravity = new Vector2(0f, -32f);

        // Player (8) ignores Enemy (9) solid pass-through when needed, collides Ground (10), OneWayPlatform (11), KillZone (12)
        Physics2D.IgnoreLayerCollision(8, 10, false);
        Physics2D.IgnoreLayerCollision(8, 11, false);
        Physics2D.IgnoreLayerCollision(8, 12, false);
    }

    private static void ReimportStageAndHeroArt()
    {
        string[] sheets =
        {
            "CHAR_Hero_E1_Polearm_Idle_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Run_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_DashAttack_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Jump_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_JumpAttack_12f_Sheet.png",
            "CHAR_Hero_E1_Polearm_Combo30_Sheet.png"
        };

        foreach (string sheet in sheets)
        {
            string p = HeroAnimDir + "/" + sheet;
            string n = HeroAnimDir + "/" + Path.GetFileNameWithoutExtension(sheet) + "_NormalMap.png";
            if (File.Exists(n)) AssetDatabase.ImportAsset(n, ImportAssetOptions.ForceUpdate);
            if (File.Exists(p)) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
        }

        if (Directory.Exists(StageArtDir))
        {
            foreach (string file in Directory.GetFiles(StageArtDir, "*.png"))
            {
                string assetPath = file.Replace('\\', '/');
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }
        }
    }

    private static Gate2Materials CreateOrUpdateMaterials()
    {
        Directory.CreateDirectory(MatDir);

        Shader quantShader = Shader.Find("EpochOfWar/2D/QuantizedLitSprite");
        if (quantShader == null) throw new InvalidOperationException("Missing shader EpochOfWar/2D/QuantizedLitSprite");

        Shader waterShader = Shader.Find("EpochOfWar/2D/KingdomMirrorWater");
        if (waterShader == null) throw new InvalidOperationException("Missing shader EpochOfWar/2D/KingdomMirrorWater");

        Shader unlitShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");

        var litMat = LoadOrCreateMaterial(MatDir + "/MAT_QuantizedLitSprite.mat", quantShader);
        litMat.SetFloat("_LightSteps", 4f);
        litMat.SetFloat("_AmbientFloor", 0.30f);
        litMat.SetFloat("_RimStrength", 0.32f);
        litMat.SetFloat("_WindSway", 0f);
        EditorUtility.SetDirty(litMat);

        var bannerMat = LoadOrCreateMaterial(MatDir + "/MAT_QuantizedBanner.mat", quantShader);
        bannerMat.SetFloat("_LightSteps", 4f);
        bannerMat.SetFloat("_AmbientFloor", 0.32f);
        bannerMat.SetFloat("_RimStrength", 0.25f);
        bannerMat.SetFloat("_WindSway", 2.2f);
        bannerMat.SetFloat("_WindSpeed", 4.6f);
        EditorUtility.SetDirty(bannerMat);

        var waterMat = LoadOrCreateMaterial(MatDir + "/MAT_KingdomMirrorWater.mat", waterShader);
        waterMat.SetColor("_WaterShallowColor", new Color(0.18f, 0.14f, 0.23f, 1f));
        waterMat.SetColor("_WaterDeepColor", new Color(0.06f, 0.06f, 0.12f, 1f));
        waterMat.SetColor("_ShoreFoamColor", new Color(0.84f, 0.63f, 0.58f, 1f));
        waterMat.SetColor("_SparkleColor", new Color(0.98f, 0.78f, 0.56f, 1f));
        waterMat.SetFloat("_ReflectionScale", 1.0f);
        waterMat.SetFloat("_ReflectionStrength", 0.80f);
        waterMat.SetFloat("_RippleAmplitudePx", 2.5f);
        waterMat.SetFloat("_RippleSpeed", 2.1f);
        waterMat.SetFloat("_FireShimmerStrength", 0.95f);
        waterMat.SetFloat("_RainIntensity", 0.32f);
        waterMat.SetFloat("_ShockwaveDistortPx", 5.5f);
        EditorUtility.SetDirty(waterMat);

        var unlitMat = LoadOrCreateMaterial(MatDir + "/MAT_PixelUnlit.mat", unlitShader);
        EditorUtility.SetDirty(unlitMat);

        AssetDatabase.SaveAssets();

        return new Gate2Materials
        {
            quantizedLitMat = litMat,
            quantizedBannerMat = bannerMat,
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
        // Configure UniversalRP asset for crisp Zero-Mixel pixel art (no MSAA, no HDR blur)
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

        // Wire WaterReflectionRendererFeature2D onto Renderer2D.asset idempotently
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
        existingFeature.settings.virtualResolution = new Vector2Int(960, 540);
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

    private static Scene BuildThermopylaeSandboxScene(Gate2Materials mats)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Load sprites
        Sprite skySprite = LoadSprite(StageArtDir + "/BG_Sky_Twilight.png");
        Sprite bg3Sprite = LoadSprite(StageArtDir + "/BG3_Kallidromos_Cliffs.png");
        Sprite bg2Sprite = LoadSprite(StageArtDir + "/BG2_Cypress_SiegeLine.png");
        Sprite archSprite = LoadSprite(StageArtDir + "/BG1_Doric_Archway.png");
        Sprite bannerSprite = LoadSprite(StageArtDir + "/BG1_Roman_Banner.png");
        Sprite stoneTopSprite = LoadSprite(StageArtDir + "/TILE_Stone_Causeway.png");
        Sprite stoneFillSprite = LoadSprite(StageArtDir + "/TILE_Stone_Fill.png");
        Sprite scaffoldSprite = LoadSprite(StageArtDir + "/PROP_Timber_Scaffold.png");
        Sprite brazierSprite = LoadSprite(StageArtDir + "/PROP_Stone_Brazier.png");
        Sprite shipSprite = LoadSprite(StageArtDir + "/PROP_Trireme_Ship.png");
        Sprite wakeSprite = LoadSprite(StageArtDir + "/PROP_Ship_Wake.png");
        Sprite godRaySprite = LoadSprite(StageArtDir + "/FX_GodRay_Shaft.png");
        Sprite particleSprite = LoadSprite(StageArtDir + "/FX_Pixel_Particle.png");

        // 1. Main Camera (960x540 PixelPerfectCamera -> 1080p exact 2x / 4K exact 4x Zero-Mixel; Hero ~18.5% screen height!)
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(5.0f, 6.4f, -10f);

        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 16.875f; // 540 / (2 * 16)
        cam.backgroundColor = new Color(0.02f, 0.02f, 0.04f, 0f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        cam.allowDynamicResolution = false;

        var urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
        urpCamData.renderPostProcessing = true;

        var ppc = camGo.AddComponent<PixelPerfectCamera>();
        ppc.assetsPPU = 16;
        ppc.refResolutionX = 960;
        ppc.refResolutionY = 540;
        ppc.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
        ppc.cropFrame = PixelPerfectCamera.CropFrame.StretchFill;

        var impulseSource = camGo.AddComponent<CinemachineImpulseSource>();
        var camRig = camGo.AddComponent<PixelSafeCameraRig>();
        camRig.refResolutionX = 960;
        camRig.refResolutionY = 540;
        camRig.assetsPPU = 16;
        camRig.followOffset = new Vector2(3.5f, 6.4f);
        camRig.minCameraPos = new Vector2(-6f, 6.4f);
        camRig.maxCameraPos = new Vector2(36f, 16f);
        camRig.impulseSource = impulseSource;

        // 2. Global 2D Twilight Ambient Light (low dusk intensity so braziers & slashes pop)
        var globalLightGo = new GameObject("GlobalLight2D_Twilight");
        var globalLight = globalLightGo.AddComponent<Light2D>();
        globalLight.lightType = Light2D.LightType.Global;
        globalLight.color = new Color(0.76f, 0.67f, 0.88f, 1f);
        globalLight.intensity = 0.56f;

        // 3. 7-Layer Depth Stack Backgrounds (Sky, BG3, BG2, BG1)
        var envRoot = new GameObject("Environment_Thermopylae");

        // Sky backdrop (scaled up temporarily for 960x540 camera coverage until real Gate 1 Batch 4 sky locks)
        var skyRoot = new GameObject("Sky_Twilight");
        skyRoot.transform.SetParent(envRoot.transform);
        skyRoot.transform.position = new Vector3(5f, 11.65f, 0f);
        skyRoot.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
        PlaceTiledLayer(skyRoot.transform, "SkyTile", skySprite, mats.unlitSpriteMat, "Sky", 0, 3, 40f, 0f);

        // BG3 Far Kallidromos Cliffs (640x160 = 40u x 10u; sits above shoreline y = -1.85..+8.15)
        var bg3Root = new GameObject("BG3_KallidromosCliffs");
        bg3Root.transform.SetParent(envRoot.transform);
        bg3Root.transform.position = new Vector3(4f, 3.3f, 0f);
        PlaceTiledLayer(bg3Root.transform, "Cliffs", bg3Sprite, mats.unlitSpriteMat, "BG3", 0, 3, 40f, 0f);

        // BG2 Midground Cypress & Burning Siege Tower (640x120 = 40u x 7.5u; sits above shoreline y = -1.5..+6.0)
        var bg2Root = new GameObject("BG2_CypressSiegeLine");
        bg2Root.transform.SetParent(envRoot.transform);
        bg2Root.transform.position = new Vector3(4f, 2.35f, 0f);
        PlaceTiledLayer(bg2Root.transform, "Treeline", bg2Sprite, mats.unlitSpriteMat, "BG2", 0, 3, 40f, 0f);

        // BG1 Ruined Doric Archways & Fluttering Roman War Banners
        var bg1Root = new GameObject("BG1_RuinsAndBanners");
        bg1Root.transform.SetParent(envRoot.transform);
        bg1Root.transform.position = Vector3.zero;
        float[] archXs = { -3.5f, 10.5f, 25.0f };
        foreach (float ax in archXs)
        {
            CreateSpriteObj("DoricArch", archSprite, mats.quantizedLitMat, "BG1", 1, new Vector3(ax, 4.0f, 0f), bg1Root.transform);
        }
        float[] bannerXs = { -7.0f, 6.2f, 15.8f, 22.0f };
        foreach (float bx in bannerXs)
        {
            CreateSpriteObj("RomanBanner", bannerSprite, mats.quantizedBannerMat, "BG1", 4, new Vector3(bx, 2.0f, 0f), bg1Root.transform);
        }

        // Diagonal Twilight 2D God Rays (tall feathered beams stretching from upper sky down to stone causeway)
        var godRayList = new List<SpriteRenderer>();
        float[] rayXs = { -3.5f, 5.5f, 16.5f };
        for (int i = 0; i < rayXs.Length; i++)
        {
            var raySr = CreateSpriteObj("GodRay_" + i, godRaySprite, mats.unlitSpriteMat, "PlayBack", 2, new Vector3(rayXs[i], 8.8f, 0f), envRoot.transform);
            raySr.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            raySr.transform.localScale = new Vector3(2.2f, 1.95f, 1f);
            raySr.color = new Color(1f, 0.78f, 0.56f, 0.10f);
            godRayList.Add(raySr);
        }

        // 4. REAL Modular Tilemap + CompositeCollider2D Terrain + Multi-Tier Vertical Scaffolds
        Directory.CreateDirectory(TileDir);
        Tile topTile = CreateOrLoadTile(TileDir + "/Tile_StoneTop.asset", stoneTopSprite);
        Tile fillTile = CreateOrLoadTile(TileDir + "/Tile_StoneFill.asset", stoneFillSprite);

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
        tmGo.AddComponent<CompositeCollider2D>();

        // Main coastal stone causeway (y = -1 top surface at world Y = 0.0, down to y = -2 shoreline lip)
        // Gap at x = 19..21 exposing Aegean drop + KillZone for vertical platforming test!
        for (int x = -18; x <= 44; x++)
        {
            if (x >= 19 && x <= 21) continue;
            tilemap.SetTile(new Vector3Int(x, -1, 0), topTile);
            tilemap.SetTile(new Vector3Int(x, -2, 0), fillTile);
        }
        // Raised eastern stone battlement terrace (x = 12..18, height +2 tiles)
        for (int x = 12; x <= 18; x++)
        {
            tilemap.SetTile(new Vector3Int(x, 1, 0), topTile);
            tilemap.SetTile(new Vector3Int(x, 0, 0), fillTile);
        }
        // Stone step leading up to eastern terrace
        tilemap.SetTile(new Vector3Int(11, 0, 0), topTile);

        // CRITICAL: Bake TilemapCollider2D + CompositeCollider2D geometry immediately after SetTile!
        tilemap.RefreshAllTiles();
        tmCol.ProcessTilemapChanges();
        var compCol = tmGo.GetComponent<CompositeCollider2D>();
        compCol.generationType = CompositeCollider2D.GenerationType.Synchronous;
        compCol.GenerateGeometry();
        if (compCol.pathCount <= 0)
        {
            // Fallback explicit BoxCollider2D ground strip guarantees Hero never tunnels on frame 0
            var safeFloor = new GameObject("GroundSafeCollider");
            safeFloor.layer = 10;
            safeFloor.transform.SetParent(gridGo.transform, false);
            var bLeft = safeFloor.AddComponent<BoxCollider2D>();
            bLeft.offset = new Vector2(0.5f, -1.0f);
            bLeft.size = new Vector2(37.0f, 2.0f);
            var bTerrace = safeFloor.AddComponent<BoxCollider2D>();
            bTerrace.offset = new Vector2(15.5f, 1.0f);
            bTerrace.size = new Vector2(7.0f, 2.0f);
            var bRight = safeFloor.AddComponent<BoxCollider2D>();
            bRight.offset = new Vector2(33.5f, -1.0f);
            bRight.size = new Vector2(23.0f, 2.0f);
        }

        // Two vertical one-way timber battle scaffolds (PlatformEffector2D) for jump + plunge attacks
        CreateOneWayScaffold("Scaffold_LowerTier", scaffoldSprite, mats.quantizedLitMat, new Vector3(4.5f, 3.0f, 0f), envRoot.transform);
        CreateOneWayScaffold("Scaffold_UpperTier", scaffoldSprite, mats.quantizedLitMat, new Vector3(9.5f, 5.6f, 0f), envRoot.transform);
        CreateOneWayScaffold("Scaffold_EastBridge", scaffoldSprite, mats.quantizedLitMat, new Vector3(20.0f, 2.8f, 0f), envRoot.transform);

        // 5. Blazing Stone Braziers + Warm Orange Point Lights 2D (reflecting dramatically in mirror water!)
        var brazierLights = new List<Light2D>();
        Vector3[] brazierPos =
        {
            new Vector3(-1.8f, 1.0f, 0f),
            new Vector3(7.6f, 1.0f, 0f),
            new Vector3(14.5f, 3.0f, 0f),
            new Vector3(25.2f, 1.0f, 0f)
        };
        for (int i = 0; i < brazierPos.Length; i++)
        {
            var bSr = CreateSpriteObj("AresBrazier_" + i, brazierSprite, mats.quantizedLitMat, "PlayBack", 5, brazierPos[i], envRoot.transform);
            var lGo = new GameObject("BrazierPointLight_" + i);
            lGo.transform.SetParent(bSr.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            var l2d = lGo.AddComponent<Light2D>();
            l2d.lightType = Light2D.LightType.Point;
            l2d.color = new Color(1f, 0.56f, 0.22f, 1f);
            l2d.intensity = 2.6f;
            l2d.pointLightInnerRadius = 0.8f;
            l2d.pointLightOuterRadius = 6.2f;
            l2d.falloffIntensity = 0.55f;
            brazierLights.Add(l2d);
        }

        // 6. Bottom Aegean Water Band: Buoyant Trireme War Ships cleanly positioned inside dark mirror water band
        var shipsRoot = new GameObject("WaterBand_AegeanFleet");
        shipsRoot.transform.SetParent(envRoot.transform);
        var ship1 = CreateWarShip("Trireme_Alpha", shipSprite, wakeSprite, mats.quantizedLitMat, mats.unlitSpriteMat, new Vector3(11.5f, WaterLineWorldY - 1.95f, 0f), -0.45f, 0.0f, shipsRoot.transform);
        var ship2 = CreateWarShip("Trireme_Beta", shipSprite, wakeSprite, mats.quantizedLitMat, mats.unlitSpriteMat, new Vector3(-5.0f, WaterLineWorldY - 2.55f, 0f), 0.38f, 2.3f, shipsRoot.transform);
        ship1.transform.localScale = new Vector3(0.85f, 0.85f, 1f);
        ship2.transform.localScale = new Vector3(0.75f, 0.75f, 1f);

        // Bottom lethal KillZone trigger (matches stages_era1.json killZoneWorldY = -4.0)
        var killZoneGo = new GameObject("KillZone_AegeanAbyss");
        killZoneGo.layer = 12;
        killZoneGo.transform.position = new Vector3(12f, -4.5f, 0f);
        var kzCol = killZoneGo.AddComponent<BoxCollider2D>();
        kzCol.isTrigger = true;
        kzCol.size = new Vector2(120f, 1.5f);

        // 7. Playable 90-Frame Era 1 Roman Spear Hero
        var heroGo = BuildPlayableHero(mats.quantizedLitMat);
        camRig.followTarget = heroGo.transform;

        // 8. Battlefield Stage Director (wires parallax, braziers, God rays, war ships, naval salvos & water shader globals)
        var directorGo = new GameObject("BattlefieldStageDirector");
        var director = directorGo.AddComponent<BattlefieldStageDirector>();
        director.waterLineWorldY = WaterLineWorldY;
        director.waterReflectionEnabled = true;
        director.pixelsPerUnit = 16;
        director.trackedCamera = cam;
        director.fxPixelSprite = particleSprite;
        director.salvoIntervalSec = 5.0f;
        director.autoFireSalvos = true;
        director.flickeringBraziers = brazierLights.ToArray();
        director.godRayShafts = godRayList.ToArray();
        director.warShips = new[] { ship1, ship2 };
        director.parallaxLayers = new[]
        {
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "Sky", layerRoot = skyRoot.transform, parallaxFactorX = 0.04f, parallaxFactorY = 0.02f },
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "BG3", layerRoot = bg3Root.transform, parallaxFactorX = 0.16f, parallaxFactorY = 0.06f },
            new BattlefieldStageDirector.ParallaxLayerBinding { label = "BG2", layerRoot = bg2Root.transform, parallaxFactorX = 0.34f, parallaxFactorY = 0.12f }
        };

        // 9. Screen Space - Overlay HD UI Canvas (proves Low-Res 640x360 World + Crisp Native HD UI dual-canvas)
        BuildHdTelemetryOverlay();

        return scene;
    }

    private static GameObject BuildPlayableHero(Material litMat)
    {
        var heroGo = new GameObject("Hero_RomanSpear");
        heroGo.tag = "Player";
        heroGo.layer = 8; // Player
        heroGo.transform.position = new Vector3(1.5f, 0.08f, 0f);

        var sr = heroGo.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Play";
        sr.sortingOrder = 10;
        sr.sharedMaterial = litMat;

        var idleFrames = LoadOrderedSheetSprites(HeroAnimDir + "/CHAR_Hero_E1_Polearm_Idle_12f_Sheet.png");
        var runFrames = LoadOrderedSheetSprites(HeroAnimDir + "/CHAR_Hero_E1_Polearm_Run_12f_Sheet.png");
        var dashFrames = LoadOrderedSheetSprites(HeroAnimDir + "/CHAR_Hero_E1_Polearm_DashAttack_12f_Sheet.png");
        var jumpFrames = LoadOrderedSheetSprites(HeroAnimDir + "/CHAR_Hero_E1_Polearm_Jump_12f_Sheet.png");
        var jumpAtkFrames = LoadOrderedSheetSprites(HeroAnimDir + "/CHAR_Hero_E1_Polearm_JumpAttack_12f_Sheet.png");
        var combo30Frames = LoadOrderedSheetSprites(HeroAnimDir + "/CHAR_Hero_E1_Polearm_Combo30_Sheet.png");

        if (idleFrames.Length > 0) sr.sprite = idleFrames[0];

        // Subtle warm heroic rim point light around hero's spear/armor so normal maps catch firelight cleanly
        var heroRimGo = new GameObject("HeroRimLight2D");
        heroRimGo.transform.SetParent(heroGo.transform, false);
        heroRimGo.transform.localPosition = new Vector3(0.4f, 2.2f, 0f);
        var heroRim = heroRimGo.AddComponent<Light2D>();
        heroRim.lightType = Light2D.LightType.Point;
        heroRim.color = new Color(1f, 0.84f, 0.68f, 1f);
        heroRim.intensity = 1.05f;
        heroRim.pointLightInnerRadius = 0.4f;
        heroRim.pointLightOuterRadius = 3.6f;

        var rb = heroGo.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 1.0f;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.constraints = RigidbodyConstraints2D.FreezeRotation;

        var col = heroGo.AddComponent<CapsuleCollider2D>();
        col.size = new Vector2(0.76f, 2.65f);
        col.offset = new Vector2(0f, 1.325f);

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
        animDriver.movesetFps = 16f;
        animDriver.comboFps = 20f;

        var moveCtrl = heroGo.AddComponent<HeroMovementController>();
        var moveSo = new SerializedObject(moveCtrl);
        moveSo.FindProperty("moveSpeed").floatValue = 10.5f;
        moveSo.FindProperty("jumpSpeed").floatValue = 20.5f;
        moveSo.FindProperty("groundMask").intValue = (1 << 10) | (1 << 11);
        moveSo.FindProperty("groundCheck").objectReferenceValue = groundCheckGo.transform;
        moveSo.FindProperty("groundCheckSize").vector2Value = new Vector2(0.72f, 0.22f);
        moveSo.ApplyModifiedPropertiesWithoutUndo();

        var combatCtrl = heroGo.AddComponent<HeroCombatController>();
        var combatSo = new SerializedObject(combatCtrl);
        combatSo.FindProperty("dashSpeed").floatValue = 17.5f;
        combatSo.FindProperty("plungeSpeed").floatValue = 25.0f;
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

        // Compact dark translucent top-left technical verification badge (native HD font clarity)
        var panelGo = new GameObject("Gate2Badge");
        panelGo.transform.SetParent(canvasGo.transform, false);
        var panelImg = panelGo.AddComponent<Image>();
        panelImg.color = new Color(0.06f, 0.05f, 0.09f, 0.62f);
        var panelRt = panelGo.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0f, 1f);
        panelRt.anchorMax = new Vector2(0f, 1f);
        panelRt.pivot = new Vector2(0f, 1f);
        panelRt.anchoredPosition = new Vector2(24f, -20f);
        panelRt.sizeDelta = new Vector2(760f, 64f);

        var textGo = new GameObject("TelemetryText");
        textGo.transform.SetParent(panelGo.transform, false);
        var txt = textGo.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 20;
        txt.color = new Color(0.94f, 0.88f, 0.76f, 0.95f);
        txt.alignment = TextAnchor.MiddleLeft;
        txt.text = "EPOCH OF WAR  |  GATE 2 URP 2D (960x540 PPU=16 -> 1080p 2x Zero-Mixel + HD UI)\n" +
                   "A/D Move   Space Jump   J 30f Combo   Shift Dash   Air+J Plunge Water Shockwave";
        var txtRt = textGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(16f, 6f);
        txtRt.offsetMax = new Vector2(-16f, -6f);
    }

    private static void CreateOneWayScaffold(string name, Sprite sprite, Material mat, Vector3 pos, Transform parent)
    {
        var go = new GameObject(name);
        go.layer = 11; // OneWayPlatform
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sharedMaterial = mat;
        sr.sortingLayerName = "Play";
        sr.sortingOrder = 2;

        var col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(4.0f, 0.38f);
        col.offset = new Vector2(0f, 0.30f);
        col.usedByEffector = true;

        var eff = go.AddComponent<PlatformEffector2D>();
        eff.useOneWay = true;
        eff.surfaceArc = 160f;
    }

    private static BuoyantWarShip CreateWarShip(
        string name, Sprite shipSprite, Sprite wakeSprite, Material litMat, Material unlitMat,
        Vector3 pos, float sailSpeed, float phaseOffset, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shipSprite;
        sr.sharedMaterial = litMat;
        sr.sortingLayerName = "WaterBand";
        sr.sortingOrder = 4;
        sr.flipX = sailSpeed > 0f;

        var wakeGo = new GameObject("Wake");
        wakeGo.transform.SetParent(go.transform, false);
        wakeGo.transform.localPosition = new Vector3(sailSpeed > 0f ? -1.4f : 1.4f, -0.85f, 0f);
        var wakeSr = wakeGo.AddComponent<SpriteRenderer>();
        wakeSr.sprite = wakeSprite;
        wakeSr.sharedMaterial = unlitMat;
        wakeSr.sortingLayerName = "WaterBand";
        wakeSr.sortingOrder = 5;

        var lightGo = new GameObject("ProwBrazierLight");
        lightGo.transform.SetParent(go.transform, false);
        lightGo.transform.localPosition = new Vector3(sailSpeed > 0f ? 2.0f : -2.0f, 0.65f, 0f);
        var l2d = lightGo.AddComponent<Light2D>();
        l2d.lightType = Light2D.LightType.Point;
        l2d.color = new Color(1f, 0.62f, 0.25f, 1f);
        l2d.intensity = 1.9f;
        l2d.pointLightInnerRadius = 0.3f;
        l2d.pointLightOuterRadius = 4.2f;

        var ship = go.AddComponent<BuoyantWarShip>();
        ship.baseWaterY = pos.y;
        ship.sailSpeed = sailSpeed;
        ship.minWrapX = -16f;
        ship.maxWrapX = 42f;
        ship.bobAmplitude = 0.16f;
        ship.bobFrequency = 1.7f;
        ship.pitchAngleDeg = 2.6f;
        ship.phaseOffset = phaseOffset;
        ship.wakeVisual = wakeGo.transform;
        ship.prowBrazierLight = l2d;
        return ship;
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
        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == scenePath))
        {
            list.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
