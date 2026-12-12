using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace EpochOfWar.Editor
{
    /// <summary>
    /// Enforces EpochOfWar zero-mixel pixel-art texture import rules across Assets/Art/:
    /// - TextureImporterType.Sprite, FilterMode.Point, Uncompressed, mipmapEnabled=false, FullRect, PPU=16
    /// - Automatic grid slicing for Era 1 Spear 12f sheets (4x3, 232x144, PivotX=86, Ground=136)
    ///   and Combo30 sheet (6x5, 208x136, ground-aligned pivot)
    /// - Automatic Secondary Texture binding of matching *_NormalMap.png -> "_NormalMap"
    /// </summary>
    public sealed class PixelArtAssetPostprocessor : AssetPostprocessor
    {
        private const float BasePpu = 16f;
        private const float HeroAnimPpu = 24f;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/"))
                return;

            var importer = assetImporter as TextureImporter;
            if (importer == null)
                return;

            string fileName = Path.GetFileName(assetPath);
            bool isNormalMap = fileName.EndsWith("_NormalMap.png");
            bool isMaskTex = fileName.EndsWith("_MaskTex.png");

            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.anisoLevel = 0;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = !isNormalMap;
            importer.wrapMode = TextureWrapMode.Clamp;

            if (isNormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                return;
            }

            if (isMaskTex)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            bool isHeroSheet = TryGetSheetSpec(fileName, out _, out _, out _, out _, out _);
            importer.spritePixelsPerUnit = isHeroSheet ? HeroAnimPpu : BasePpu;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;

            if (isHeroSheet)
            {
                settings.spriteMode = (int)SpriteImportMode.Multiple;
                importer.spriteImportMode = SpriteImportMode.Multiple;
            }
            else
            {
                settings.spriteMode = (int)SpriteImportMode.Single;
                importer.spriteImportMode = SpriteImportMode.Single;
            }

            importer.SetTextureSettings(settings);
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            // Slice sheets & bind matching *_NormalMap.png cleanly AFTER initial texture import
            foreach (string path in importedAssets)
            {
                if (!path.StartsWith("Assets/Art/") || !path.EndsWith(".png"))
                    continue;

                if (path.EndsWith("_NormalMap.png"))
                {
                    string diffusePath = path.Replace("_NormalMap.png", ".png");
                    TryBindSecondaryNormalMap(diffusePath, path);
                }
                else if (!path.EndsWith("_MaskTex.png"))
                {
                    EnsureSheetSliced(path);
                    string normalPath = path.Substring(0, path.Length - 4) + "_NormalMap.png";
                    TryBindSecondaryNormalMap(path, normalPath);
                }
            }
        }

        public static void EnsureSheetSliced(string assetPath)
        {
            string fileName = Path.GetFileName(assetPath);
            if (!TryGetSheetSpec(fileName, out int cols, out int rows, out int cellW, out int cellH, out Vector2 pivotNorm))
                return;

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
                return;

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null)
                return;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
                return;

            dataProvider.InitSpriteEditorDataProvider();
            var existing = dataProvider.GetSpriteRects();
            int expectedCount = cols * rows;
            string baseName = Path.GetFileNameWithoutExtension(fileName);

            bool matches = existing != null
                && existing.Length == expectedCount
                && existing[0].name == $"{baseName}_F01"
                && Mathf.Approximately(existing[0].rect.width, cellW)
                && Mathf.Approximately(existing[0].rect.height, cellH)
                && Vector2.Distance(existing[0].pivot, pivotNorm) < 0.001f;

            if (matches)
                return;

            var rects = new List<SpriteRect>(expectedCount);
            int frameIndex = 0;
            for (int r = 0; r < rows; r++)
            {
                int yBottom = tex.height - (r + 1) * cellH;
                for (int c = 0; c < cols; c++)
                {
                    frameIndex++;
                    GUID spriteId = (existing != null && frameIndex - 1 < existing.Length)
                        ? existing[frameIndex - 1].spriteID
                        : GUID.Generate();

                    rects.Add(new SpriteRect
                    {
                        name = $"{baseName}_F{frameIndex:D2}",
                        rect = new Rect(c * cellW, yBottom, cellW, cellH),
                        alignment = SpriteAlignment.Custom,
                        pivot = pivotNorm,
                        spriteID = spriteId
                    });
                }
            }

            dataProvider.SetSpriteRects(rects.ToArray());
            dataProvider.Apply();
            importer.SaveAndReimport();
        }

        public static void TryBindSecondaryNormalMap(string diffuseAssetPath, string normalAssetPath)
        {
            if (!File.Exists(diffuseAssetPath) || !File.Exists(normalAssetPath))
                return;

            var importer = AssetImporter.GetAtPath(diffuseAssetPath) as TextureImporter;
            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalAssetPath);
            if (importer == null || normalTex == null)
                return;

            var existing = importer.secondarySpriteTextures;
            if (existing != null)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    if (existing[i].name == "_NormalMap" && existing[i].texture == normalTex)
                        return;
                }
            }

            var updated = new List<SecondarySpriteTexture>();
            if (existing != null)
            {
                foreach (var entry in existing)
                {
                    if (entry.name != "_NormalMap")
                        updated.Add(entry);
                }
            }

            updated.Add(new SecondarySpriteTexture
            {
                name = "_NormalMap",
                texture = normalTex
            });

            importer.secondarySpriteTextures = updated.ToArray();
            importer.SaveAndReimport();
        }

        public static bool TryGetSheetSpec(
            string fileName,
            out int cols,
            out int rows,
            out int cellW,
            out int cellH,
            out Vector2 pivotNorm)
        {
            // Unified 12f native-pixel sheets: 928x432 = 4x3 cells of 232x144 (PivotX=86, Ground=136 from top -> 8px from bottom)
            if (fileName.StartsWith("CHAR_Hero_E1_Polearm_") && fileName.EndsWith("_12f_Sheet.png"))
            {
                cols = 4;
                rows = 3;
                cellW = 232;
                cellH = 144;
                pivotNorm = new Vector2(86f / 232f, 8f / 144f);
                return true;
            }

            // 30-frame 3-hit Spear Combo sheet: 1248x680 = 6x5 cells of 208x136
            if (fileName == "CHAR_Hero_E1_Polearm_Combo30_Sheet.png")
            {
                cols = 6;
                rows = 5;
                cellW = 208;
                cellH = 136;
                pivotNorm = new Vector2(76f / 208f, 6f / 136f);
                return true;
            }

            cols = rows = cellW = cellH = 0;
            pivotNorm = new Vector2(0.5f, 0f);
            return false;
        }

        // Grid slicing handled cleanly in EnsureSheetSliced() via OnPostprocessAllAssets.
    }
}
