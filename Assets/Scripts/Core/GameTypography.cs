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
        private static Font serifZhBoldFont;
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
                        new[] { "Palatino Linotype", "Georgia", "Cambria", "Times New Roman", "Microsoft YaHei" }, 44);
                return serifEnFont ? serifEnFont : ChineseSerif;
            }
        }

        private static Font ChineseSerif
        {
            get
            {
                if (!serifZhFont)
                    serifZhFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei", "Noto Serif SC", "SimSun", "Noto Sans CJK SC",
                            "PingFang SC", "Palatino Linotype", "Georgia" }, 44);
                return serifZhFont ? serifZhFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        private static Font ChineseSerifBold
        {
            get
            {
                if (!serifZhBoldFont)
                    serifZhBoldFont = Font.CreateDynamicFontFromOSFont(
                        new[] { "Microsoft YaHei Bold", "SimHei", "Noto Serif SC Bold", "Microsoft YaHei" }, 44);
                return serifZhBoldFont ? serifZhBoldFont : ChineseSerif;
            }
        }

        public static void StyleHudPixel(Text text, int sizePx, Color color)
        {
            StyleText(text, ChineseSerif, Mathf.Clamp(sizePx, 14, 34), color, FontStyle.Normal);
        }

        public static void StylePopup(Text text, int sizePx, Color color)
        {
            StyleText(text, ChineseSerif, sizePx, color, FontStyle.Bold);
            if (text)
                text.raycastTarget = false;
        }

        public static void StyleEpicTitle(Text text, int sizePx, Color color, bool bold = true)
        {
            // Avoid Unity's blurry faux-bold synthesizer on CJK dynamic fonts: use true native bold OS font + FontStyle.Normal.
            if (!LocalizationService.IsEnglish)
                StyleText(text, bold ? ChineseSerifBold : ChineseSerif, sizePx, color, FontStyle.Normal);
            else
                StyleText(text, EnglishSerif, sizePx, color, bold ? FontStyle.Bold : FontStyle.Normal);
        }

        public static void StyleParchmentInk(Text text, int sizePx, Color color, bool bold = false)
        {
            if (!text)
                return;
            if (!LocalizationService.IsEnglish)
            {
                text.font = bold ? ChineseSerifBold : ChineseSerif;
                text.fontStyle = FontStyle.Normal;
            }
            else
            {
                text.font = EnglishSerif;
                text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            }
            text.fontSize = sizePx;
            text.color = color;
            foreach (Shadow effect in text.GetComponents<Shadow>())
                effect.enabled = false;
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
