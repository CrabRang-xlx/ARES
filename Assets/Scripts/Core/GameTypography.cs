#nullable disable

using UnityEngine;
using UnityEngine.UI;

namespace EpochOfWar.Core
{
    /// <summary>
    /// Approved Option C Hybrid Typography Palette for EpochOfWar:
    /// - Epic Serif (Noto Serif SC Bold / Palatino Linotype Bold) for Boss names, titles & narrative prompts
    /// - Crisp Pixel Font (Fusion Pixel 12px Proportional zh_hans) for HUD HP/Gold/Arrows, keys & combat popups
    /// </summary>
    public static class GameTypography
    {
        private const string PixelFontResourcePath = "Fonts/FusionPixel12px";

        public static readonly Color32 OutlineDark = new Color32(18, 10, 14, 240);
        public static readonly Color32 ShadowDark = new Color32(10, 6, 9, 210);
        public static readonly Color32 BronzeGold = new Color32(246, 217, 148, 255);
        public static readonly Color32 WarmIvory = new Color32(248, 240, 224, 255);

        private static Font pixelFont;
        private static Font serifZhFont;
        private static Font serifEnFont;

        public static Font PixelFont
        {
            get
            {
                if (!pixelFont)
                {
                    pixelFont = Resources.Load<Font>(PixelFontResourcePath);
                    if (!pixelFont)
                        pixelFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Arial" }, 24);
                    if (!pixelFont)
                        pixelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return pixelFont;
            }
        }

        public static Font TitleSerifFont
        {
            get
            {
                if (LocalizationService.IsEnglish)
                {
                    if (!serifEnFont)
                    {
                        serifEnFont = Font.CreateDynamicFontFromOSFont(
                            new[] { "Palatino Linotype", "Georgia", "Cambria", "Times New Roman", "Noto Serif SC" }, 28);
                        if (!serifEnFont)
                            serifEnFont = PixelFont;
                    }
                    return serifEnFont;
                }

                if (!serifZhFont)
                {
                    serifZhFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Noto Serif SC", "SimSun", "STSong", "FangSong", "Palatino Linotype", "Georgia" }, 28);
                    if (!serifZhFont)
                        serifZhFont = PixelFont;
                }
                return serifZhFont;
            }
        }

        public static void StyleHudPixel(Text text, int sizePx, Color color)
        {
            if (!text)
                return;
            text.font = PixelFont;
            text.fontSize = sizePx;
            text.fontStyle = FontStyle.Normal;
            text.color = color;
            ApplyOutlineAndShadow(text, new Vector2(1.5f, -1.5f), new Vector2(0f, -2f));
        }

        public static void StyleHudPixel(TextMesh text, int sizePx, Color color)
        {
            if (!text)
                return;
            text.font = PixelFont;
            text.fontSize = sizePx;
            text.fontStyle = FontStyle.Normal;
            text.color = color;
            text.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
        }

        public static void StyleEpicTitle(Text text, int sizePx, Color color, bool bold = true)
        {
            if (!text)
                return;
            text.font = TitleSerifFont;
            text.fontSize = sizePx;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            ApplyOutlineAndShadow(text, new Vector2(1.8f, -1.8f), new Vector2(0f, -2.5f));
        }

        public static void ApplyOutlineAndShadow(Text text, Vector2 outlineDist, Vector2 shadowDist)
        {
            if (!text)
                return;
            if (!text.TryGetComponent(out Outline outline))
                outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = OutlineDark;
            outline.effectDistance = outlineDist;
            outline.useGraphicAlpha = true;

            Shadow shadow = null;
            foreach (Shadow effect in text.GetComponents<Shadow>())
            {
                if (effect.GetType() != typeof(Shadow))
                    continue;
                shadow = effect;
                break;
            }
            if (!shadow)
                shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = ShadowDark;
            shadow.effectDistance = shadowDist;
            shadow.useGraphicAlpha = true;
        }
    }
}
