using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ephemeral Unity Pipeline builder script (lives outside Assets/ — zero domain reload).
/// Generates crisp, zero-mixel PPU=16 procedural Era 1 Thermopylae twilight stand-in sprites
/// matching eras.json Era 1 Kingdom Two Crowns dusk palette (#283058 -> #7D5B74 -> #D96857)
/// for Gate 2 engine verification (replaced later by Director-locked Gate 1 Batch 2-4 art).
/// </summary>
public static class Generate_Gate2_StageArt
{
    private const string OutDir = "Assets/Art/Era1/StageGate2";

    public static string Run()
    {
        Directory.CreateDirectory(OutDir);

        SavePng("BG_Sky_Twilight.png", BuildSkyTexture(640, 288));
        SavePng("BG3_Kallidromos_Cliffs.png", BuildFarCliffsTexture(640, 160));
        SavePng("BG2_Cypress_SiegeLine.png", BuildMidTreelineTexture(640, 120));
        SavePng("BG1_Doric_Archway.png", BuildArchwayTexture(96, 128));
        SavePng("BG1_Roman_Banner.png", BuildBannerTexture(24, 64));
        SavePng("TILE_Stone_Causeway.png", BuildStoneTileTexture(16, 16, true));
        SavePng("TILE_Stone_Fill.png", BuildStoneTileTexture(16, 16, false));
        SavePng("PROP_Timber_Scaffold.png", BuildScaffoldTexture(64, 16));
        SavePng("PROP_Stone_Brazier.png", BuildBrazierTexture(24, 32));
        SavePng("PROP_Trireme_Ship.png", BuildTriremeTexture(96, 56));
        SavePng("PROP_Ship_Wake.png", BuildWakeTexture(48, 8));
        SavePng("FX_GodRay_Shaft.png", BuildGodRayTexture(48, 160));
        SavePng("FX_Pixel_Particle.png", BuildPixelParticleTexture(8, 8));

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return "Generated 13 Era 1 Thermopylae Gate 2 stand-in pixel textures in " + OutDir;
    }

    private static void SavePng(string name, Texture2D tex)
    {
        string path = Path.Combine(OutDir, name);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    private static Color Hex(int rgb, float a = 1f)
    {
        return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    }

    private static Texture2D CreateTex(int w, int h, Color clear)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = clear;
        tex.SetPixels(px);
        return tex;
    }

    private static void FillRect(Texture2D tex, int x0, int y0, int w, int h, Color c)
    {
        int x1 = Mathf.Min(tex.width, x0 + w);
        int y1 = Mathf.Min(tex.height, y0 + h);
        for (int y = Mathf.Max(0, y0); y < y1; y++)
            for (int x = Mathf.Max(0, x0); x < x1; x++)
                tex.SetPixel(x, y, c);
    }

    private static void FillCircle(Texture2D tex, float cx, float cy, float r, Color c)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt(cx - r));
        int maxX = Mathf.Min(tex.width - 1, Mathf.CeilToInt(cx + r));
        int minY = Mathf.Max(0, Mathf.FloorToInt(cy - r));
        int maxY = Mathf.Min(tex.height - 1, Mathf.CeilToInt(cy + r));
        float r2 = r * r;
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - cx, dy = y - cy;
                if (dx * dx + dy * dy <= r2) tex.SetPixel(x, y, c);
            }
    }

    // 1. Kingdom Two Crowns-inspired stepped twilight sky with glowing crimson horizon, dusk clouds, and stars
    private static Texture2D BuildSkyTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Hex(0x283058));
        Color[] bands =
        {
            Hex(0xD96857), // horizon glow (bottom)
            Hex(0xB8595B),
            Hex(0x965867),
            Hex(0x7D5B74),
            Hex(0x5B4A6D),
            Hex(0x3E3C64),
            Hex(0x283058),
            Hex(0x1D2242)  // zenith twilight (top)
        };

        for (int y = 0; y < h; y++)
        {
            float t = y / (float)(h - 1);
            float f = t * (bands.Length - 1);
            int idx = Mathf.Clamp(Mathf.FloorToInt(f), 0, bands.Length - 2);
            float frac = f - idx;
            for (int x = 0; x < w; x++)
            {
                // Subtle ordered Bayer-like pixel dither between twilight bands
                bool dither = ((x & 1) ^ (y & 1)) == 0 && frac > 0.72f || ((x % 4 == 0) && (y % 2 == 0) && frac > 0.52f);
                tex.SetPixel(x, y, dither ? bands[idx + 1] : bands[idx]);
            }
        }

        // Low Aegean setting sun disk + warm stepped halo (sits cleanly above cliff horizon)
        float sunX = w * 0.24f, sunY = 58f;
        FillCircle(tex, sunX, sunY, 48f, Hex(0xC96256));
        FillCircle(tex, sunX, sunY, 32f, Hex(0xE07A57));
        FillCircle(tex, sunX, sunY, 18f, Hex(0xF2A066));
        FillCircle(tex, sunX, sunY, 10f, Hex(0xFCE0A6));

        // Layered Kingdom-style flat pixel dusk cloud banks (no outlines)
        Color cloudDark = Hex(0x4E3C5C);
        Color cloudMid = Hex(0x6E4D6B);
        Color cloudLit = Hex(0xB96768);
        for (int x = 0; x < w; x++)
        {
            int cTop = 162 + Mathf.RoundToInt(Mathf.Sin(x * 0.016f) * 32f + Mathf.Sin(x * 0.041f + 1.2f) * 16f + Mathf.Cos(x * 0.085f) * 6f);
            int cBot = 78 + Mathf.RoundToInt(Mathf.Sin(x * 0.025f + 2.4f) * 12f);
            for (int y = cBot; y < Mathf.Min(h - 24, cTop); y++)
            {
                int distFromBot = y - cBot;
                int distFromTop = cTop - y;
                Color c = distFromBot < 10 ? cloudLit : (distFromTop < 18 ? cloudMid : cloudDark);
                if (Mathf.Abs(x - sunX) < 125 && distFromBot < 16) c = cloudLit;
                tex.SetPixel(x, y, c);
            }
        }

        // Sparse crisp 1px twilight stars near zenith
        var rng = new System.Random(216);
        for (int i = 0; i < 64; i++)
        {
            int sx = rng.Next(4, w - 4);
            int sy = rng.Next(h - 104, h - 4);
            tex.SetPixel(sx, sy, (i % 3 == 0) ? Hex(0xFCEAC2) : Hex(0xB8C3E6));
        }

        tex.Apply(false, false);
        return tex;
    }

    // 2. Far Kallidromos mountain cliffs + distant Acropolis ruin silhouette
    private static Texture2D BuildFarCliffsTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color farRidge = Hex(0x3D324D);
        Color nearRidge = Hex(0x2D243B);
        Color rimGlow = Hex(0x6E485B);

        for (int x = 0; x < w; x++)
        {
            int hFar = 64 + Mathf.RoundToInt(Mathf.Sin(x * 0.014f + 0.5f) * 28f + Mathf.Sin(x * 0.037f) * 16f + Mathf.Cos(x * 0.08f) * 6f);
            int hNear = 40 + Mathf.RoundToInt(Mathf.Sin(x * 0.021f + 2.1f) * 20f + Mathf.Cos(x * 0.055f) * 9f);
            for (int y = 0; y < Mathf.Min(h, hFar); y++)
                tex.SetPixel(x, y, (y >= hFar - 2) ? rimGlow : farRidge);
            for (int y = 0; y < Mathf.Min(h, hNear); y++)
                tex.SetPixel(x, y, nearRidge);
        }

        // Distant Greek cliff temple silhouette on high crest
        int tx = 430, ty = 86;
        FillRect(tex, tx, ty, 52, 5, nearRidge);
        for (int c = 0; c < 6; c++) FillRect(tex, tx + 4 + c * 8, ty + 5, 4, 16, nearRidge);
        FillRect(tex, tx - 2, ty + 21, 56, 4, nearRidge);
        for (int k = 0; k < 8; k++) FillRect(tex, tx + 2 + k * 3, ty + 25 + k, 48 - k * 6, 1, nearRidge);

        tex.Apply(false, false);
        return tex;
    }

    // 3. Midground Mediterranean cypress trees + distant burning siege watchtower
    private static Texture2D BuildMidTreelineTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color baseDark = Hex(0x1E1826);
        Color foliageMid = Hex(0x282130);
        Color warmRim = Hex(0x4E3342);

        // Low ridge base
        for (int x = 0; x < w; x++)
        {
            int ridge = 18 + Mathf.RoundToInt(Mathf.Sin(x * 0.03f) * 5f + Mathf.Cos(x * 0.09f) * 2f);
            for (int y = 0; y < ridge; y++) tex.SetPixel(x, y, baseDark);
        }

        // Tall Mediterranean cypress silhouettes (clean Kingdom clusters)
        var rng = new System.Random(480);
        for (int i = 0; i < 46; i++)
        {
            int cx = (i * 14 + rng.Next(-4, 5) + w) % w;
            int treeH = rng.Next(36, 78);
            int halfW = rng.Next(4, 9);
            for (int y = 12; y < Mathf.Min(h - 2, 12 + treeH); y++)
            {
                float u = (y - 12f) / treeH;
                float profile = Mathf.Sin(u * Mathf.PI) * (1f - u * 0.35f);
                int span = Mathf.Max(1, Mathf.RoundToInt(halfW * profile));
                for (int dx = -span; dx <= span; dx++)
                {
                    int px = (cx + dx + w) % w;
                    Color c = (dx < 0 && u > 0.25f) ? foliageMid : baseDark;
                    if (dx == -span && u > 0.4f && (y % 3 != 0)) c = warmRim;
                    tex.SetPixel(px, y, c);
                }
            }
        }

        // Distant burning siege watchtower silhouette with warm flame pixels
        int wx = 175;
        FillRect(tex, wx, 14, 24, 52, baseDark);
        FillRect(tex, wx - 4, 62, 32, 8, foliageMid);
        FillRect(tex, wx + 4, 70, 16, 6, Hex(0xD94B2B));
        FillRect(tex, wx + 7, 72, 10, 8, Hex(0xFF9E3D));
        FillRect(tex, wx + 9, 75, 5, 5, Hex(0xFFF0B5));

        tex.Apply(false, false);
        return tex;
    }

    // 4. Weathered Doric stone archway (BG1 atmospheric prop)
    private static Texture2D BuildArchwayTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color dark = Hex(0x2B2933);
        Color mid = Hex(0x474552);
        Color light = Hex(0x6D6A78);

        // Two fluted stone pillars
        FillRect(tex, 10, 0, 18, 92, mid);
        FillRect(tex, 68, 0, 18, 92, mid);
        for (int y = 0; y < 92; y++)
        {
            tex.SetPixel(10, y, dark); tex.SetPixel(11, y, dark);
            tex.SetPixel(26, y, light); tex.SetPixel(27, y, light);
            tex.SetPixel(68, y, dark); tex.SetPixel(69, y, dark);
            tex.SetPixel(84, y, light); tex.SetPixel(85, y, light);
            if (y % 14 == 0)
            {
                FillRect(tex, 10, y, 18, 1, dark);
                FillRect(tex, 68, y, 18, 1, dark);
            }
        }
        // Capitals + broken lintel
        FillRect(tex, 6, 90, 26, 8, light);
        FillRect(tex, 64, 90, 26, 8, light);
        FillRect(tex, 4, 98, 88, 14, mid);
        FillRect(tex, 4, 108, 88, 4, light);
        FillRect(tex, 38, 104, 18, 8, Color.clear); // weathered crack gap
        FillRect(tex, 42, 100, 10, 6, Color.clear);

        tex.Apply(false, false);
        return tex;
    }

    // 5. Torn crimson Roman legion war banner (driven by shader _WindSway)
    private static Texture2D BuildBannerTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color pole = Hex(0x4A3A32);
        Color gold = Hex(0xD9A243);
        Color crimDark = Hex(0x5E111B);
        Color crimMid = Hex(0x9E1E2B);
        Color crimHi = Hex(0xC73238);

        // Pole + crossbar
        FillRect(tex, 11, 0, 2, 62, pole);
        FillRect(tex, 3, 56, 18, 2, gold);
        FillRect(tex, 10, 60, 4, 4, gold);

        // Banner cloth with swallowtail tear
        for (int y = 14; y < 56; y++)
        {
            for (int x = 4; x < 20; x++)
            {
                int tailCut = 14 + Mathf.Abs(x - 12);
                if (y < tailCut) continue;
                bool border = (x == 4 || x == 19 || y == 55);
                Color c = border ? gold : (x < 9 ? crimDark : (x > 14 ? crimHi : crimMid));
                // Gold SPQR wreath emblem center
                if (y >= 34 && y <= 44 && x >= 9 && x <= 14 && (Mathf.Abs(x - 11.5f) + Mathf.Abs(y - 39f) >= 2.5f) && (Mathf.Abs(x - 11.5f) + Mathf.Abs(y - 39f) <= 4.2f))
                    c = gold;
                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply(false, false);
        return tex;
    }

    // 6. Crisp 16x16 Aegean stone causeway tiles (top with warm sunset moss/edge, fill dark masonry)
    private static Texture2D BuildStoneTileTexture(int w, int h, bool isTop)
    {
        var tex = CreateTex(w, h, Hex(0x2F2B34));
        Color mortar = Hex(0x1B1720);
        Color stoneDark = Hex(0x312C38);
        Color stoneMid = Hex(0x4B4454);
        Color stoneHi = Hex(0x706578);
        Color topEdge = Hex(0x9A7A70);
        Color moss = Hex(0x3D4C37);

        FillRect(tex, 0, 0, 16, 16, stoneDark);
        // Brick courses
        FillRect(tex, 1, 1, 6, 6, stoneMid);
        FillRect(tex, 8, 1, 7, 6, stoneMid);
        FillRect(tex, 0, 8, 10, 6, stoneMid);
        FillRect(tex, 11, 8, 5, 6, stoneMid);
        // Top highlights per brick
        FillRect(tex, 1, 6, 6, 1, stoneHi);
        FillRect(tex, 8, 6, 7, 1, stoneHi);
        FillRect(tex, 0, 13, 10, 1, stoneHi);
        FillRect(tex, 11, 13, 5, 1, stoneHi);
        // Mortar seams
        FillRect(tex, 0, 0, 16, 1, mortar);
        FillRect(tex, 0, 7, 16, 1, mortar);
        FillRect(tex, 7, 1, 1, 6, mortar);
        FillRect(tex, 10, 8, 1, 6, mortar);

        if (isTop)
        {
            FillRect(tex, 0, 14, 16, 2, topEdge);
            FillRect(tex, 2, 13, 4, 2, moss);
            FillRect(tex, 11, 14, 3, 2, moss);
        }

        tex.Apply(false, false);
        return tex;
    }

    // 7. One-way wooden siege battle scaffold platform (64x16)
    private static Texture2D BuildScaffoldTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color woodDark = Hex(0x2B1B17);
        Color woodMid = Hex(0x523326);
        Color woodHi = Hex(0x7D513B);
        Color iron = Hex(0x353B47);

        // Top deck planks
        FillRect(tex, 0, 10, w, 6, woodMid);
        FillRect(tex, 0, 14, w, 2, woodHi);
        FillRect(tex, 0, 10, w, 1, woodDark);
        for (int x = 0; x < w; x += 16)
        {
            FillRect(tex, x, 10, 1, 6, woodDark);
            FillRect(tex, x + 2, 12, 2, 2, iron);
        }
        // Under-beams + diagonal struts
        FillRect(tex, 4, 6, w - 8, 4, woodDark);
        FillRect(tex, 6, 0, 4, 10, woodMid);
        FillRect(tex, w - 10, 0, 4, 10, woodMid);
        for (int i = 0; i < 8; i++)
        {
            FillRect(tex, 10 + i, 2 + i / 2, 2, 2, woodDark);
            FillRect(tex, w - 12 - i, 2 + i / 2, 2, 2, woodDark);
        }

        tex.Apply(false, false);
        return tex;
    }

    // 8. Blazing Ares stone brazier (24x32)
    private static Texture2D BuildBrazierTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color stoneDark = Hex(0x282630);
        Color stoneMid = Hex(0x4E4C5C);
        Color stoneHi = Hex(0x787687);

        // Pedestal & bowl
        FillRect(tex, 5, 0, 14, 4, stoneDark);
        FillRect(tex, 8, 4, 8, 10, stoneMid);
        FillRect(tex, 13, 4, 3, 10, stoneHi);
        FillRect(tex, 4, 14, 16, 4, stoneMid);
        FillRect(tex, 6, 12, 12, 2, stoneDark);
        FillRect(tex, 4, 17, 16, 1, stoneHi);

        // Crisp 3-tone pixel flame crown
        FillRect(tex, 6, 18, 12, 5, Hex(0xCC331E));
        FillRect(tex, 8, 20, 8, 6, Hex(0xF57D24));
        FillRect(tex, 10, 22, 4, 7, Hex(0xFFD95E));
        FillRect(tex, 11, 24, 2, 3, Hex(0xFFFBE0));

        tex.Apply(false, false);
        return tex;
    }

    // 9. Aegean Trireme War Ship (96x56) with bronze ram, oars, dark crimson square sail & prow fire
    private static Texture2D BuildTriremeTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color hullDark = Hex(0x22181E);
        Color hullMid = Hex(0x3D292A);
        Color hullHi = Hex(0x634239);
        Color bronze = Hex(0xB88746);
        Color sailDark = Hex(0x52121D);
        Color sailMid = Hex(0x8A1D2A);
        Color sailHi = Hex(0xB82D35);

        // Hull silhouette (sitting at y=8..20)
        for (int x = 12; x < 84; x++)
        {
            int bot = 8 + ((x < 22) ? (22 - x) / 3 : (x > 74 ? (x - 74) / 3 : 0));
            int top = 19 + ((x < 20 || x > 76) ? 3 : 0);
            for (int y = bot; y <= top; y++)
            {
                Color c = (y >= top - 1) ? hullHi : (y <= bot + 2 ? hullDark : hullMid);
                tex.SetPixel(x, y, c);
            }
        }
        // Bronze naval prow ram (left side) + curved stern ornament
        FillRect(tex, 4, 11, 10, 4, bronze);
        FillRect(tex, 2, 12, 4, 2, Hex(0xE8B968));
        FillRect(tex, 81, 20, 4, 12, hullMid);
        FillRect(tex, 83, 30, 5, 4, bronze);

        // Row of trireme oars dipping into the water
        for (int i = 0; i < 8; i++)
        {
            int ox = 24 + i * 7;
            for (int s = 0; s < 10; s++)
                tex.SetPixel(ox + s / 2, 12 - s, hullHi);
        }

        // Mast + billowing crimson square war sail
        FillRect(tex, 46, 18, 3, 34, hullDark);
        FillRect(tex, 26, 48, 44, 2, hullHi);
        for (int y = 26; y < 48; y++)
        {
            float billow = Mathf.Sin((y - 26f) / 22f * Mathf.PI) * 5f;
            int sx0 = 28 - Mathf.RoundToInt(billow);
            int sx1 = 68 - Mathf.RoundToInt(billow * 0.4f);
            for (int x = sx0; x <= sx1; x++)
            {
                bool stripe = ((x - sx0) % 10 < 2);
                Color c = (x < sx0 + 9) ? sailHi : (x > sx1 - 10 ? sailDark : sailMid);
                if (stripe) c = Color.Lerp(c, bronze, 0.35f);
                tex.SetPixel(x, y, c);
            }
        }

        // Glowing prow brazier flame
        FillRect(tex, 15, 22, 5, 4, Hex(0xD94521));
        FillRect(tex, 16, 24, 3, 4, Hex(0xFFBD47));

        tex.Apply(false, false);
        return tex;
    }

    // 10. Crisp pixel bow wake foam
    private static Texture2D BuildWakeTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color foamHi = Hex(0xE8C8B8, 0.85f);
        Color foamMid = Hex(0x9E7D82, 0.65f);
        for (int x = 0; x < w; x++)
        {
            int len = Mathf.Max(1, 3 - (x * 3) / w);
            for (int y = 2; y < 2 + len; y++)
                tex.SetPixel(x, y, (x % 3 == 0) ? foamHi : foamMid);
        }
        tex.Apply(false, false);
        return tex;
    }

    // 11. Diagonal twilight 2D God Ray light shaft (smooth full-height shaft without hard oval ends)
    private static Texture2D BuildGodRayTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        Color rayCol = Hex(0xF5BE84);
        for (int y = 0; y < h; y++)
        {
            float vy = y / (float)(h - 1);
            float vFade = Mathf.SmoothStep(0f, 0.28f, vy) * Mathf.Lerp(0.35f, 1.0f, vy);
            for (int x = 0; x < w; x++)
            {
                float hFade = 1f - Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                float a = Mathf.Clamp01(hFade * hFade * vFade * 0.42f);
                a = Mathf.Floor(a * 5f) / 5f;
                tex.SetPixel(x, y, new Color(rayCol.r, rayCol.g, rayCol.b, a));
            }
        }
        tex.Apply(false, false);
        return tex;
    }

    // 12. Crisp 8x8 pixel smoke/ember circle particle
    private static Texture2D BuildPixelParticleTexture(int w, int h)
    {
        var tex = CreateTex(w, h, Color.clear);
        FillCircle(tex, 3.5f, 3.5f, 3.2f, Color.white);
        tex.Apply(false, false);
        return tex;
    }
}
