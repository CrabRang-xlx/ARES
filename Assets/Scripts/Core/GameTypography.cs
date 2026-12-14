#nullable disable

using UnityEngine;
using UnityEngine.UI;

namespace EpochOfWar.Core
{
    public static class GameTypography
    {
        private const string PixelFontResourcePath = "Fonts/FusionPixel12px";

        public static readonly Color32 OutlineDark = new Color32(35, 21, 17, 225);
        public static readonly Color32 ShadowDark = new Color32(18, 11, 9, 175);
        public static readonly Color32 BronzeGold = new Color32(246, 217, 148, 255);
        public static readonly Color32 WarmIvory = new Color32(248, 240, 224, 255);

        private static Font pixelFont;
        private static Font serifZhFont;
        private static Font serifEnFont;
        private static readonly Vector2 OutlineDistance = new Vector2(1.2f, -1.2f);
        private static readonly Vector2 ShadowDistance = new Vector2(0f, -1.5f);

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

        public static Font TitleSerifFont => LocalizationService.IsEnglish ? EnglishSerif : ChineseSerif;

        private static Font EnglishSerif
        {
            get
            {
                if (!serifEnFont)
                    serifEnFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Palatino Linotype", "Georgia", "Cambria", "Times New Roman", "Noto Serif SC" }, 28);
                return serifEnFont ? serifEnFont : ChineseSerif;
            }
        }

        private static Font ChineseSerif
        {
            get
            {
                if (!serifZhFont)
                    serifZhFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Noto Serif SC", "Microsoft YaHei", "SimSun", "Noto Sans CJK SC",
                            "PingFang SC", "Palatino Linotype", "Georgia" }, 28);
                return serifZhFont ? serifZhFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        public static void StyleHudPixel(Text text, int sizePx, Color color)
        {
            StyleText(text, ChineseSerif, Mathf.Clamp(sizePx, 22, 32), color, FontStyle.Normal);
        }

        public static void StylePopup(Text text, int sizePx, Color color)
        {
            StyleText(text, ChineseSerif, sizePx, color, FontStyle.Bold);
            if (text)
                text.raycastTarget = false;
        }

        public static void StyleEpicTitle(Text text, int sizePx, Color color, bool bold = true)
        {
            StyleText(text, TitleSerifFont, sizePx, color, bold ? FontStyle.Bold : FontStyle.Normal);
        }

        private static void StyleText(Text text, Font font, int sizePx, Color color, FontStyle style)
        {
            if (!text)
                return;
            text.font = font;
            text.fontSize = sizePx;
            text.fontStyle = style;
            text.color = color;
            ApplyOutlineAndShadow(text, OutlineDistance, ShadowDistance);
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
