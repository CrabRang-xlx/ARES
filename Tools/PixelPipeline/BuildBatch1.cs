using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class Batch1PixelPipeline
{
    private static readonly Color[] HeroPalette = new Color[]
    {
        Color.FromArgb(255, 0x12, 0x14, 0x1C), // 0 Void shadow
        Color.FromArgb(255, 0x21, 0x25, 0x30), // 1 Iron dark
        Color.FromArgb(255, 0x36, 0x3D, 0x4D), // 2 Iron mid-dark
        Color.FromArgb(255, 0x55, 0x5F, 0x73), // 3 Iron mid
        Color.FromArgb(255, 0x87, 0x94, 0xAB), // 4 Iron light
        Color.FromArgb(255, 0xB4, 0xC0, 0xD4), // 5 Iron specular
        Color.FromArgb(255, 0x69, 0x11, 0x18), // 6 Crimson deep
        Color.FromArgb(255, 0xA8, 0x1B, 0x24), // 7 Crimson mid
        Color.FromArgb(255, 0xD4, 0x2A, 0x34), // 8 Crimson bright
        Color.FromArgb(255, 0x2D, 0x1D, 0x19), // 9 Leather dark
        Color.FromArgb(255, 0x4A, 0x30, 0x26), // 10 Leather mid
        Color.FromArgb(255, 0x69, 0x46, 0x36), // 11 Leather light
    };

    public static void Run(string conceptJpgPath, string projectRoot, string artifactReviewPath)
    {
        string heroDir = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Hero");
        string wepDir  = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Weapons");
        string vfxDir  = Path.Combine(projectRoot, "Assets", "Art", "Era1", "VFX");
        Directory.CreateDirectory(heroDir);
        Directory.CreateDirectory(wepDir);
        Directory.CreateDirectory(vfxDir);

        // 1. Extract native pixel hero + split layers
        Bitmap assembled, bodyOnly, cloakOnly;
        ExtractAndSplitHero(conceptJpgPath, out assembled, out bodyOnly, out cloakOnly);

        string pAssembled = Path.Combine(heroDir, "CHAR_Hero_E1_Assembled_idle.png");
        string pBody      = Path.Combine(heroDir, "CHAR_Hero_E1_Roman_Body_idle.png");
        string pCloak     = Path.Combine(heroDir, "CHAR_Hero_Cloak_Ares_idle.png");
        assembled.Save(pAssembled, ImageFormat.Png);
        bodyOnly.Save(pBody, ImageFormat.Png);
        cloakOnly.Save(pCloak, ImageFormat.Png);

        Bitmap assembledNorm = GenerateNormalMap(assembled, 2.2f);
        Bitmap assembledMask = GenerateEmissiveMask(assembled, false);
        assembledNorm.Save(Path.Combine(heroDir, "CHAR_Hero_E1_Assembled_idle_NormalMap.png"), ImageFormat.Png);
        assembledMask.Save(Path.Combine(heroDir, "CHAR_Hero_E1_Assembled_idle_MaskTex.png"), ImageFormat.Png);
        GenerateNormalMap(bodyOnly, 2.2f).Save(Path.Combine(heroDir, "CHAR_Hero_E1_Roman_Body_idle_NormalMap.png"), ImageFormat.Png);
        GenerateNormalMap(cloakOnly, 1.8f).Save(Path.Combine(heroDir, "CHAR_Hero_Cloak_Ares_idle_NormalMap.png"), ImageFormat.Png);

        // 2. Build 4 strictly 0-degree pixel-straight Era 1 weapons
        Bitmap wGladius = BuildGladius();
        Bitmap wPilum   = BuildPilum();
        Bitmap wAxe     = BuildBronzeAxe();
        Bitmap wBow     = BuildRecurveBow();
        Bitmap wArrow   = BuildWarArrow();

        wGladius.Save(Path.Combine(wepDir, "WEP_E1_Gladius.png"), ImageFormat.Png);
        wPilum.Save(Path.Combine(wepDir, "WEP_E1_Pilum.png"), ImageFormat.Png);
        wAxe.Save(Path.Combine(wepDir, "WEP_E1_BronzeAxe.png"), ImageFormat.Png);
        wBow.Save(Path.Combine(wepDir, "WEP_E1_RecurveBow.png"), ImageFormat.Png);
        wArrow.Save(Path.Combine(wepDir, "WEP_E1_Arrow.png"), ImageFormat.Png);

        GenerateNormalMap(wGladius, 2.5f).Save(Path.Combine(wepDir, "WEP_E1_Gladius_NormalMap.png"), ImageFormat.Png);
        GenerateNormalMap(wPilum, 2.5f).Save(Path.Combine(wepDir, "WEP_E1_Pilum_NormalMap.png"), ImageFormat.Png);
        GenerateNormalMap(wAxe, 2.5f).Save(Path.Combine(wepDir, "WEP_E1_BronzeAxe_NormalMap.png"), ImageFormat.Png);
        GenerateNormalMap(wBow, 2.0f).Save(Path.Combine(wepDir, "WEP_E1_RecurveBow_NormalMap.png"), ImageFormat.Png);

        // 3. Build Combat Smears & Fervor 1-4 Key VFX
        Bitmap vSmearH   = BuildSmearHorizontal();
        Bitmap vSmearD   = BuildSmearDownCleave();
        Bitmap vSmearT   = BuildSmearThrust();
        Bitmap vFervor1  = BuildFervor1Zhishang();
        Bitmap vFervor2  = BuildFervor2Cuihuo();
        Bitmap vFervor3  = BuildFervor3Duanzhen();
        Bitmap vFervor4  = BuildFervor4Zhanyu();

        vSmearH.Save(Path.Combine(vfxDir, "VFX_Smear_Horizontal.png"), ImageFormat.Png);
        vSmearD.Save(Path.Combine(vfxDir, "VFX_Smear_DownCleave.png"), ImageFormat.Png);
        vSmearT.Save(Path.Combine(vfxDir, "VFX_Smear_Thrust.png"), ImageFormat.Png);
        vFervor1.Save(Path.Combine(vfxDir, "VFX_Fervor_1_Zhishang.png"), ImageFormat.Png);
        vFervor2.Save(Path.Combine(vfxDir, "VFX_Fervor_2_Cuihuo.png"), ImageFormat.Png);
        vFervor3.Save(Path.Combine(vfxDir, "VFX_Fervor_3_Duanzhen.png"), ImageFormat.Png);
        vFervor4.Save(Path.Combine(vfxDir, "VFX_Fervor_4_Zhanyu.png"), ImageFormat.Png);

        // 4. Build Director Review Board
        using (Bitmap sheet = BuildReviewBoard(
            assembled, bodyOnly, cloakOnly, assembledNorm,
            wGladius, wPilum, wAxe, wBow, wArrow,
            vSmearH, vSmearD, vSmearT, vFervor1, vFervor2, vFervor3, vFervor4))
        {
            string projSheet = Path.Combine(projectRoot, "Docs", "gate1_batch1_review_sheet.png");
            sheet.Save(projSheet, ImageFormat.Png);
            if (!string.IsNullOrEmpty(artifactReviewPath))
            {
                sheet.Save(artifactReviewPath, ImageFormat.Png);
            }
        }
    }

    private static void ExtractAndSplitHero(string jpgPath, out Bitmap assembled, out Bitmap bodyOnly, out Bitmap cloakOnly)
    {
        using (Bitmap src = new Bitmap(jpgPath))
        {
            Color bg = src.GetPixel(10, 10);
            int w = src.Width, h = src.Height;

            // Find tight foreground bbox
            int minX = w, maxX = 0, minY = h, maxY = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = src.GetPixel(x, y);
                    if (ColorDist(c, bg) > 36)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            // Fine-tune native cell pitch around 14.2-14.6 by checking edge alignment
            double bestPitch = 14.35;
            double bestScore = -1;
            double bestOffX = minX, bestOffY = minY;
            for (double pitch = 13.8; pitch <= 15.0; pitch += 0.05)
            {
                for (double ox = minX - 4; ox <= minX + 4; ox += 1.0)
                {
                    double score = 0;
                    int steps = (int)((maxX - minX) / pitch);
                    for (int i = 0; i <= steps; i++)
                    {
                        int gx = (int)Math.Round(ox + i * pitch);
                        if (gx < 1 || gx >= w - 1) continue;
                        for (int y = minY; y <= maxY; y += 6)
                        {
                            score += ColorDist(src.GetPixel(gx - 1, y), src.GetPixel(gx, y));
                        }
                    }
                    if (score > bestScore) { bestScore = score; bestPitch = pitch; bestOffX = ox; }
                }
            }

            double bestYScore = -1;
            for (double oy = minY - 4; oy <= minY + 4; oy += 1.0)
            {
                double score = 0;
                int steps = (int)((maxY - minY) / bestPitch);
                for (int i = 0; i <= steps; i++)
                {
                    int gy = (int)Math.Round(oy + i * bestPitch);
                    if (gy < 1 || gy >= h - 1) continue;
                    for (int x = minX; x <= maxX; x += 6)
                    {
                        score += ColorDist(src.GetPixel(x, gy - 1), src.GetPixel(x, gy));
                    }
                }
                if (score > bestYScore) { bestYScore = score; bestOffY = oy; }
            }

            // Target clean hero total height ~46px (plume to boot, body ~39px) inside 64x64
            // Let's sample directly at exact native grid first!
            int gridW = (int)Math.Ceiling((maxX - bestOffX) / bestPitch);
            int gridH = (int)Math.Ceiling((maxY - bestOffY) / bestPitch);
            // Make sure it fits inside 54px height comfortably (native grid is ~23x52)
            Console.WriteLine(string.Format("Detected native grid: {0}x{1} at pitch={2:F2}", gridW, gridH, bestPitch));

            // Sample center 3x3 of each native cell
            Color[,] raw = new Color[gridW, gridH];
            bool[,] fg = new bool[gridW, gridH];
            for (int gy = 0; gy < gridH; gy++)
            {
                for (int gx = 0; gx < gridW; gx++)
                {
                    int cx = (int)Math.Round(bestOffX + (gx + 0.5) * bestPitch);
                    int cy = (int)Math.Round(bestOffY + (gy + 0.5) * bestPitch);
                    if (cx < 2 || cx >= w - 2 || cy < 2 || cy >= h - 2) continue;

                    int sr = 0, sg = 0, sb = 0, cnt = 0;
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            Color p = src.GetPixel(cx + dx, cy + dy);
                            sr += p.R; sg += p.G; sb += p.B; cnt++;
                        }
                    }
                    Color avg = Color.FromArgb(255, sr / cnt, sg / cnt, sb / cnt);
                    if (ColorDist(avg, bg) > 26)
                    {
                        fg[gx, gy] = true;
                        raw[gx, gy] = SnapToPalette(avg, HeroPalette);
                    }
                }
            }

            // Remove isolated 1px JPEG fringe specks
            for (int gy = 0; gy < gridH; gy++)
            {
                for (int gx = 0; gx < gridW; gx++)
                {
                    if (!fg[gx, gy]) continue;
                    int n = 0;
                    if (gx > 0 && fg[gx - 1, gy]) n++;
                    if (gx < gridW - 1 && fg[gx + 1, gy]) n++;
                    if (gy > 0 && fg[gx, gy - 1]) n++;
                    if (gy < gridH - 1 && fg[gx, gy + 1]) n++;
                    if (n == 0) fg[gx, gy] = false;
                }
            }

            // Trim exact fg bounds
            int tMinX = gridW, tMaxX = 0, tMinY = gridH, tMaxY = 0;
            for (int gy = 0; gy < gridH; gy++)
                for (int gx = 0; gx < gridW; gx++)
                    if (fg[gx, gy])
                    {
                        if (gx < tMinX) tMinX = gx;
                        if (gx > tMaxX) tMaxX = gx;
                        if (gy < tMinY) tMinY = gy;
                        if (gy > tMaxY) tMaxY = gy;
                    }

            int fw = tMaxX - tMinX + 1;
            int fh = tMaxY - tMinY + 1;
            Console.WriteLine(string.Format("Clean trimmed hero sprite: {0}x{1} px (placed into 64x64)", fw, fh));

            assembled = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
            bodyOnly  = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
            cloakOnly = new Bitmap(64, 64, PixelFormat.Format32bppArgb);

            // Place feet at y=61, torso centered horizontally around x=32
            int destX0 = 32 - fw / 2;
            int destY0 = 62 - fh;

            // Detect collar Y (where the helmet ends and crimson cloak starts)
            // Plume is top ~28% of sprite; shoulder cloak starts around 35% of fh
            int collarRelY = (int)Math.Round(fh * 0.34);
            int shoulderCloakEndY = (int)Math.Round(fh * 0.43);

            for (int gy = tMinY; gy <= tMaxY; gy++)
            {
                for (int gx = tMinX; gx <= tMaxX; gx++)
                {
                    if (!fg[gx, gy]) continue;
                    int px = destX0 + (gx - tMinX);
                    int py = destY0 + (gy - tMinY);
                    if (px < 0 || px >= 64 || py < 0 || py >= 64) continue;

                    Color c = raw[gx, gy];
                    assembled.SetPixel(px, py, c);

                    int relY = gy - tMinY;
                    int relX = gx - tMinX;
                    bool isCrimson = IsCrimson(c);

                    // Separate flowing back cloak (below helmet neck) into Layer 2 Cloak
                    // Keep helmet plume (relY < collarRelY) & front collar clasp (relY < shoulderCloakEndY && relX > fw*0.38) on Body!
                    bool isCloakPixel = false;
                    if (isCrimson && relY >= collarRelY)
                    {
                        if (relY >= shoulderCloakEndY || relX <= (int)(fw * 0.42))
                            isCloakPixel = true;
                    }

                    if (isCloakPixel)
                    {
                        cloakOnly.SetPixel(px, py, c);
                    }
                    else
                    {
                        bodyOnly.SetPixel(px, py, c);
                    }
                }
            }

            // Fill solid unbroken crimson cloak body behind the arm/back so Layer 2 has ZERO holes
            // when the hero swings his arm forward!
            Color crDeep = HeroPalette[6];
            Color crMid  = HeroPalette[7];
            for (int py = destY0 + collarRelY; py <= destY0 + fh - 6; py++)
            {
                int leftEdge = -1, rightEdge = -1;
                for (int px = 0; px < 64; px++)
                {
                    if (cloakOnly.GetPixel(px, py).A > 0)
                    {
                        if (leftEdge == -1) leftEdge = px;
                        rightEdge = px;
                    }
                }
                // Extend cloak right edge smoothly under the back shoulder/arm silhouette
                int bodyLeft = -1;
                for (int px = 0; px < 64; px++)
                    if (bodyOnly.GetPixel(px, py).A > 0) { bodyLeft = px; break; }

                if (leftEdge != -1)
                {
                    int fillTo = Math.Max(rightEdge, bodyLeft > 0 ? bodyLeft + 2 : rightEdge);
                    for (int px = leftEdge; px <= fillTo && px < 64; px++)
                    {
                        if (cloakOnly.GetPixel(px, py).A == 0)
                        {
                            cloakOnly.SetPixel(px, py, (px >= fillTo - 2) ? crDeep : crMid);
                        }
                    }
                }
            }

            // Ensure bodyOnly has clean solid dark-iron back edge behind shoulder where cloak detached
            Color ironDark = HeroPalette[1];
            for (int py = destY0 + collarRelY + 1; py <= destY0 + (int)(fh * 0.72); py++)
            {
                for (int px = 1; px < 63; px++)
                {
                    if (bodyOnly.GetPixel(px, py).A == 0 && cloakOnly.GetPixel(px, py).A > 0 && bodyOnly.GetPixel(px + 1, py).A > 0)
                    {
                        Color rightC = bodyOnly.GetPixel(px + 1, py);
                        if (!IsCrimson(rightC))
                            bodyOnly.SetPixel(px, py, ironDark);
                    }
                }
            }

            // Re-composite assembled strictly from Layer 2 (Cloak behind) + Layer 1 (Body on top)
            // so the assembled preview is 100% identical to runtime 3-layer rendering!
            using (Bitmap recomp = new Bitmap(64, 64, PixelFormat.Format32bppArgb))
            using (Graphics rg = Graphics.FromImage(recomp))
            {
                rg.InterpolationMode = InterpolationMode.NearestNeighbor;
                rg.DrawImage(cloakOnly, 0, 0);
                rg.DrawImage(bodyOnly, 0, 0);
                assembled.Dispose();
                assembled = new Bitmap(recomp);
            }
        }
    }

    private static bool IsCrimson(Color c)
    {
        return c.R > 95 && c.R > c.G * 2 && c.R > c.B * 2;
    }

    private static int ColorDist(Color a, Color b)
    {
        return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
    }

    private static Color SnapToPalette(Color c, Color[] pal)
    {
        Color best = pal[0];
        int bestD = int.MaxValue;
        foreach (Color p in pal)
        {
            int dr = c.R - p.R, dg = c.G - p.G, db = c.B - p.B;
            int d = dr * dr * 2 + dg * dg * 3 + db * db * 2;
            if (d < bestD) { bestD = d; best = p; }
        }
        return best;
    }

    // ==================== 0-DEGREE STRAIGHT ERA 1 WEAPONS ====================
    // Strictly native pixel art, ZERO black comic outlines, 3-tone Kingdom shading

    private static Bitmap BuildGladius()
    {
        // 16x32 native canvas, sleek 3px Roman Gladius strictly 0-deg vertical centered at x=7..9
        Bitmap b = new Bitmap(16, 32, PixelFormat.Format32bppArgb);
        Color stDark = Color.FromArgb(255, 0x33, 0x3C, 0x4E);
        Color stMid  = Color.FromArgb(255, 0x6A, 0x78, 0x90);
        Color stHi   = Color.FromArgb(255, 0xA8, 0xB6, 0xCC);
        Color stTip  = Color.FromArgb(255, 0xDC, 0xE5, 0xF2);
        Color bzDark = Color.FromArgb(255, 0x58, 0x3B, 0x20);
        Color bzMid  = Color.FromArgb(255, 0x96, 0x6B, 0x36);
        Color bzHi   = Color.FromArgb(255, 0xCE, 0xA0, 0x56);
        Color grip1  = Color.FromArgb(255, 0x4A, 0x1A, 0x1A);
        Color grip2  = Color.FromArgb(255, 0x7E, 0x22, 0x24);

        // Tapered Roman Pompeii/Mainz leaf point (y=4..7)
        b.SetPixel(8, 4, stTip);
        b.SetPixel(7, 5, stHi);  b.SetPixel(8, 5, stTip);
        b.SetPixel(7, 6, stHi);  b.SetPixel(8, 6, stTip); b.SetPixel(9, 6, stDark);
        b.SetPixel(7, 7, stHi);  b.SetPixel(8, 7, stMid); b.SetPixel(9, 7, stDark);

        // Sleek 3px strictly straight Gladius blade (y=8..21)
        for (int y = 8; y <= 21; y++)
        {
            b.SetPixel(7, y, y < 15 ? stHi : stMid);
            b.SetPixel(8, y, y < 14 ? stTip : stHi); // fuller glint
            b.SetPixel(9, y, stDark);
        }

        // Antique bronze Roman semi-oval guard (y=22..23)
        for (int x = 5; x <= 11; x++) b.SetPixel(x, 22, x <= 8 ? bzHi : (x <= 9 ? bzMid : bzDark));
        for (int x = 6; x <= 10; x++) b.SetPixel(x, 23, x <= 7 ? bzMid : bzDark);

        // Ribbed crimson-leather grip (y=24..27)
        for (int y = 24; y <= 27; y++)
        {
            b.SetPixel(7, y, (y % 2 == 0) ? grip2 : grip1);
            b.SetPixel(8, y, grip1);
        }

        // Spherical bronze pommel (y=28..30)
        b.SetPixel(7, 28, bzHi);  b.SetPixel(8, 28, bzMid); b.SetPixel(9, 28, bzDark);
        b.SetPixel(7, 29, bzMid); b.SetPixel(8, 29, bzDark);b.SetPixel(9, 29, bzDark);
        b.SetPixel(8, 30, bzDark);

        return b;
    }

    private static Bitmap BuildPilum()
    {
        // 16x48 native canvas, 100% strictly 0-deg vertical shaft at x=7..8
        Bitmap b = new Bitmap(16, 48, PixelFormat.Format32bppArgb);
        Color stDark = Color.FromArgb(255, 0x35, 0x3E, 0x4F);
        Color stMid  = Color.FromArgb(255, 0x76, 0x84, 0x9B);
        Color stHi   = Color.FromArgb(255, 0xC8, 0xD4, 0xE6);
        Color stTip  = Color.FromArgb(255, 0xF0, 0xF5, 0xFF);
        Color wdDark = Color.FromArgb(255, 0x36, 0x22, 0x18);
        Color wdMid  = Color.FromArgb(255, 0x5B, 0x3B, 0x28);
        Color wdHi   = Color.FromArgb(255, 0x7A, 0x52, 0x38);
        Color crDark = Color.FromArgb(255, 0x6E, 0x12, 0x1A);
        Color crMid  = Color.FromArgb(255, 0xB8, 0x20, 0x2A);
        Color crHi   = Color.FromArgb(255, 0xDF, 0x38, 0x42);
        Color bzMid  = Color.FromArgb(255, 0x9E, 0x72, 0x3B);
        Color bzDark = Color.FromArgb(255, 0x5C, 0x3E, 0x20);

        // Leaf-shaped cold-steel spearhead (y=1..11)
        b.SetPixel(7, 1, stTip);
        b.SetPixel(7, 2, stTip); b.SetPixel(8, 2, stHi);
        b.SetPixel(6, 3, stHi);  b.SetPixel(7, 3, stTip); b.SetPixel(8, 3, stMid);
        b.SetPixel(6, 4, stHi);  b.SetPixel(7, 4, stTip); b.SetPixel(8, 4, stMid); b.SetPixel(9, 4, stDark);
        for (int y = 5; y <= 8; y++)
        {
            b.SetPixel(5, y, stHi);
            b.SetPixel(6, y, stTip);
            b.SetPixel(7, y, stHi);
            b.SetPixel(8, y, stMid);
            b.SetPixel(9, y, stDark);
            b.SetPixel(10, y, stDark);
        }
        b.SetPixel(6, 9, stMid);  b.SetPixel(7, 9, stHi);  b.SetPixel(8, 9, stMid);  b.SetPixel(9, 9, stDark);
        b.SetPixel(6, 10, stDark);b.SetPixel(7, 10, stMid);b.SetPixel(8, 10, stDark);

        // Iron collar + crimson war-tassel tie (y=11..15)
        b.SetPixel(7, 11, bzMid); b.SetPixel(8, 11, bzDark);
        b.SetPixel(6, 12, crHi);  b.SetPixel(7, 12, crMid); b.SetPixel(8, 12, crDark);
        b.SetPixel(5, 13, crMid); b.SetPixel(6, 13, crDark);b.SetPixel(7, 13, crMid); b.SetPixel(8, 13, crDark);
        b.SetPixel(5, 14, crDark);b.SetPixel(7, 14, wdMid); b.SetPixel(8, 14, wdDark);
        b.SetPixel(4, 15, crDark);b.SetPixel(7, 15, wdMid); b.SetPixel(8, 15, wdDark);

        // 100% strictly 0-deg straight shaft (y=16..43)
        for (int y = 16; y <= 43; y++)
        {
            bool wrap = (y >= 26 && y <= 31);
            b.SetPixel(7, y, wrap ? crMid : (y % 4 == 0 ? wdHi : wdMid));
            b.SetPixel(8, y, wrap ? crDark : wdDark);
        }

        // Bronze butt-spike / sauroter (y=44..46)
        b.SetPixel(7, 44, bzMid);  b.SetPixel(8, 44, bzDark);
        b.SetPixel(7, 45, bzMid);  b.SetPixel(8, 45, bzDark);
        b.SetPixel(7, 46, bzDark);

        return b;
    }

    private static Bitmap BuildBronzeAxe()
    {
        // 16x48 native canvas, strictly 0-deg straight heavy battle axe (Labrys / Bearded War Axe)
        Bitmap b = new Bitmap(16, 48, PixelFormat.Format32bppArgb);
        Color bzDark = Color.FromArgb(255, 0x54, 0x38, 0x1E);
        Color bzMid  = Color.FromArgb(255, 0x94, 0x67, 0x34);
        Color bzHi   = Color.FromArgb(255, 0xCF, 0x9F, 0x52);
        Color edgeHi = Color.FromArgb(255, 0xE6, 0xEC, 0xF5);
        Color edgeMd = Color.FromArgb(255, 0x9A, 0xA6, 0xB8);
        Color stDark = Color.FromArgb(255, 0x30, 0x37, 0x45);
        Color wdDark = Color.FromArgb(255, 0x32, 0x20, 0x17);
        Color wdMid  = Color.FromArgb(255, 0x58, 0x39, 0x26);
        Color crDark = Color.FromArgb(255, 0x6E, 0x12, 0x1A);
        Color crMid  = Color.FromArgb(255, 0xB0, 0x1E, 0x28);

        // Top iron finial spike (y=3..5)
        b.SetPixel(7, 3, edgeHi);
        b.SetPixel(7, 4, edgeMd); b.SetPixel(8, 4, stDark);
        b.SetPixel(7, 5, stDark); b.SetPixel(8, 5, stDark);

        // Straight 2px haft (y=6..44)
        for (int y = 6; y <= 44; y++)
        {
            bool grip = (y >= 31 && y <= 39);
            bool band = (y == 20 || y == 21 || y == 43 || y == 44);
            b.SetPixel(7, y, band ? bzHi : (grip ? crMid : wdMid));
            b.SetPixel(8, y, band ? bzDark : (grip ? crDark : wdDark));
        }

        // Symmetrical Labrys Double-Crescent Heavy Bronze Head (y=6..18)
        int[] halfSpan = new int[] { 5, 6, 6, 5, 4, 4, 4, 4, 5, 6, 6, 5, 4 };
        for (int i = 0; i < halfSpan.Length; i++)
        {
            int y = 6 + i;
            int span = halfSpan[i];
            for (int dx = 1; dx <= span; dx++)
            {
                // Right blade (lit leading edge)
                int rx = 8 + dx;
                if (rx < 16)
                {
                    Color rc = (dx == span) ? edgeHi : (dx == span - 1 ? bzHi : (dx <= 2 ? bzDark : bzMid));
                    if (y == 6 || y == 18) rc = (dx == span) ? edgeMd : bzDark;
                    b.SetPixel(rx, y, rc);
                }
                // Left blade (slightly darker side)
                int lx = 7 - dx;
                if (lx >= 0)
                {
                    Color lc = (dx == span) ? edgeMd : (dx == span - 1 ? bzMid : bzDark);
                    b.SetPixel(lx, y, lc);
                }
            }
            // Center bronze socket band
            b.SetPixel(7, y, (i % 3 == 0) ? bzHi : bzMid);
            b.SetPixel(8, y, bzDark);
        }

        return b;
    }

    private static Bitmap BuildRecurveBow()
    {
        // 16x32 native canvas: Classical Horn-Wood Recurve Bow facing RIGHT, strictly vertical 0-deg string at x=4
        Bitmap b = new Bitmap(16, 32, PixelFormat.Format32bppArgb);
        Color wdDark = Color.FromArgb(255, 0x3D, 0x25, 0x18);
        Color wdMid  = Color.FromArgb(255, 0x73, 0x48, 0x2B);
        Color wdHi   = Color.FromArgb(255, 0xA8, 0x72, 0x43);
        Color horn   = Color.FromArgb(255, 0xD6, 0xBE, 0x8A);
        Color strC   = Color.FromArgb(255, 0xC6, 0xC0, 0xB4);
        Color crMid  = Color.FromArgb(255, 0xB8, 0x20, 0x2A);
        Color crDark = Color.FromArgb(255, 0x6E, 0x12, 0x1A);

        // Strictly vertical 0-deg bowstring (x=4, y=3..28)
        for (int y = 3; y <= 28; y++)
            b.SetPixel(4, y, strC);

        // Recurve profile x-offsets (classic double-S recurve)
        int[] profile = new int[]
        {
            /*y=2 */ 5,
            /*y=3 */ 6,
            /*y=4 */ 8,
            /*y=5 */ 9,
            /*y=6 */ 10,
            /*y=7 */ 11,
            /*y=8 */ 11,
            /*y=9 */ 11,
            /*y=10*/ 10,
            /*y=11*/ 10,
            /*y=12*/ 9,
            /*y=13*/ 9,
            /*y=14*/ 9,
            /*y=15*/ 9,
            /*y=16*/ 9,
            /*y=17*/ 9,
            /*y=18*/ 9,
            /*y=19*/ 9,
            /*y=20*/ 10,
            /*y=21*/ 10,
            /*y=22*/ 11,
            /*y=23*/ 11,
            /*y=24*/ 11,
            /*y=25*/ 10,
            /*y=26*/ 9,
            /*y=27*/ 8,
            /*y=28*/ 6,
            /*y=29*/ 5
        };

        for (int i = 0; i < profile.Length; i++)
        {
            int y = 2 + i;
            int x = profile[i];
            bool isTip = (y <= 3 || y >= 28);
            bool isGrip = (y >= 13 && y <= 18);
            b.SetPixel(x, y, isTip ? horn : (isGrip ? crMid : wdHi));
            b.SetPixel(x - 1, y, isTip ? wdMid : (isGrip ? crDark : wdMid));
            if (y >= 6 && y <= 25 && !isGrip)
                b.SetPixel(x - 2, y, wdDark);
        }

        // Nocked strictly 0-deg horizontal arrow hint? Keep bow clean and provide separate arrow!
        return b;
    }

    private static Bitmap BuildWarArrow()
    {
        // 16x8 strictly 0-deg horizontal war arrow
        Bitmap b = new Bitmap(16, 8, PixelFormat.Format32bppArgb);
        Color stHi  = Color.FromArgb(255, 0xDF, 0xE7, 0xF5);
        Color stMd  = Color.FromArgb(255, 0x76, 0x84, 0x9B);
        Color wdMd  = Color.FromArgb(255, 0x7A, 0x52, 0x38);
        Color crHi  = Color.FromArgb(255, 0xD4, 0x2A, 0x34);
        Color crDk  = Color.FromArgb(255, 0x78, 0x16, 0x1E);

        // Crimson fletching (x=1..4)
        b.SetPixel(1, 2, crHi); b.SetPixel(2, 2, crHi); b.SetPixel(3, 2, crDk);
        b.SetPixel(1, 4, crDk); b.SetPixel(2, 4, crDk); b.SetPixel(3, 4, crDk);
        // Strictly straight shaft (y=3, x=1..12)
        for (int x = 1; x <= 12; x++) b.SetPixel(x, 3, wdMd);
        // Crisp steel arrowhead (x=12..15)
        b.SetPixel(12, 2, stMd); b.SetPixel(13, 2, stHi);
        b.SetPixel(13, 3, stHi); b.SetPixel(14, 3, stHi); b.SetPixel(15, 3, stHi);
        b.SetPixel(12, 4, stMd); b.SetPixel(13, 4, stMd);
        return b;
    }

    // ==================== COMBAT SMEARS & FERVOR 1-4 KEY VFX ====================

    private static Bitmap BuildSmearHorizontal()
    {
        Bitmap b = new Bitmap(64, 48, PixelFormat.Format32bppArgb);
        Color cDeep  = Color.FromArgb(220, 0x6E, 0x0F, 0x18);
        Color cMid   = Color.FromArgb(245, 0xC8, 0x22, 0x2C);
        Color cHot   = Color.FromArgb(255, 0xF2, 0x6B, 0x3A);
        Color cWhite = Color.FromArgb(255, 0xFF, 0xF3, 0xDC);

        // Sweeping Dead-Cells crescent slash arc facing right
        double cx = 20.0, cy = 24.0;
        for (int y = 0; y < 48; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                double dx = (x - cx) / 1.15;
                double dy = (y - cy) / 0.85;
                double r = Math.Sqrt(dx * dx + dy * dy);
                double ang = Math.Atan2(dy, dx); // -PI..PI, right is 0

                if (ang > -1.35 && ang < 1.25)
                {
                    double t = (ang + 1.35) / 2.6; // 0 at top tail, 1 at leading bottom-right tip
                    double outerR = 30.0 + Math.Sin(t * Math.PI) * 5.0;
                    double thickness = 2.0 + Math.Pow(t, 1.35) * 11.5;
                    double innerR = outerR - thickness;

                    if (r <= outerR && r >= innerR)
                    {
                        double radialFrac = (r - innerR) / Math.Max(1.0, thickness);
                        if (radialFrac > 0.78 && t > 0.35)
                            b.SetPixel(x, y, cWhite);
                        else if (radialFrac > 0.50 && t > 0.2)
                            b.SetPixel(x, y, cHot);
                        else if (radialFrac > 0.22)
                            b.SetPixel(x, y, cMid);
                        else if (t > 0.12)
                            b.SetPixel(x, y, cDeep);
                    }
                }
            }
        }
        // Speed spark flecks
        int[,] sparks = { { 55, 16 }, { 59, 22 }, { 57, 30 }, { 50, 38 }, { 42, 10 } };
        for (int i = 0; i < sparks.GetLength(0); i++)
        {
            b.SetPixel(sparks[i, 0], sparks[i, 1], cWhite);
            if (sparks[i, 0] + 1 < 64) b.SetPixel(sparks[i, 0] + 1, sparks[i, 1], cHot);
        }
        return b;
    }

    private static Bitmap BuildSmearDownCleave()
    {
        Bitmap b = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
        Color cDeep  = Color.FromArgb(220, 0x69, 0x11, 0x18);
        Color cMid   = Color.FromArgb(245, 0xBD, 0x1E, 0x28);
        Color cGold  = Color.FromArgb(255, 0xF0, 0x9C, 0x38);
        Color cWhite = Color.FromArgb(255, 0xFF, 0xF5, 0xE0);

        double cx = 18.0, cy = 36.0;
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                double dx = x - cx;
                double dy = y - cy;
                double r = Math.Sqrt(dx * dx + dy * dy);
                double ang = Math.Atan2(dy, dx);
                // Top-left (-2.1) sweeping overhead to bottom-right (+0.75)
                if (ang > -2.05 && ang < 0.78)
                {
                    double t = (ang + 2.05) / 2.83;
                    double outerR = 32.0 + t * 8.0;
                    double thick = 2.0 + Math.Pow(t, 1.5) * 14.0;
                    if (r <= outerR && r >= outerR - thick)
                    {
                        double frac = (r - (outerR - thick)) / Math.Max(1.0, thick);
                        if (frac > 0.76 && t > 0.45) b.SetPixel(x, y, cWhite);
                        else if (frac > 0.50 && t > 0.25) b.SetPixel(x, y, cGold);
                        else if (frac > 0.20) b.SetPixel(x, y, cMid);
                        else b.SetPixel(x, y, cDeep);
                    }
                }
            }
        }
        return b;
    }

    private static Bitmap BuildSmearThrust()
    {
        Bitmap b = new Bitmap(64, 32, PixelFormat.Format32bppArgb);
        Color cDeep  = Color.FromArgb(200, 0x6E, 0x10, 0x18);
        Color cMid   = Color.FromArgb(245, 0xCC, 0x24, 0x2E);
        Color cHot   = Color.FromArgb(255, 0xF5, 0x86, 0x3A);
        Color cWhite = Color.FromArgb(255, 0xFF, 0xF5, 0xE4);

        // Razor-sharp spear thrust lance streak + crisp speed wake lines
        for (int x = 6; x < 62; x++)
        {
            double t = (x - 6) / 56.0;
            int halfH = (x > 46) ? Math.Max(0, (62 - x) / 5) : (int)Math.Round(0.6 + Math.Pow(t, 0.7) * 2.8);
            for (int dy = -halfH; dy <= halfH; dy++)
            {
                int y = 16 + dy;
                int ady = Math.Abs(dy);
                if (ady == 0 && x > 14) b.SetPixel(x, y, cWhite);
                else if (ady == 1 && x > 20) b.SetPixel(x, y, cHot);
                else if (ady <= 2) b.SetPixel(x, y, cMid);
                else b.SetPixel(x, y, cDeep);
            }
        }
        // Tapered supersonic shock chevron at x=42
        for (int d = 2; d <= 9; d++)
        {
            int rx = 42 - d;
            Color cc = (d <= 5) ? cWhite : (d <= 7 ? cHot : cMid);
            b.SetPixel(rx, 16 - d, cc);
            b.SetPixel(rx - 1, 16 - d, cDeep);
            b.SetPixel(rx, 16 + d, cc);
            b.SetPixel(rx - 1, 16 + d, cDeep);
        }
        // Trailing wind lines
        for (int x = 10; x < 30; x++) { b.SetPixel(x, 11, cDeep); b.SetPixel(x + 4, 21, cDeep); }
        return b;
    }

    private static Bitmap BuildFervor1Zhishang()
    {
        // 止伤 (1格回血): clean translucent sacred crimson-gold ember ring & flanking flame wisps (keeps hero silhouette 100% readable)
        Bitmap b = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
        Color cDeep  = Color.FromArgb(190, 0x8F, 0x1C, 0x20);
        Color cMid   = Color.FromArgb(225, 0xE0, 0x5B, 0x28);
        Color cGold  = Color.FromArgb(245, 0xF7, 0xC6, 0x52);
        Color cWhite = Color.FromArgb(255, 0xFF, 0xFA, 0xE0);

        // Ground ember seal ellipse (y=58..62)
        for (int x = 15; x <= 49; x++)
        {
            double nx = (x - 32.0) / 17.0;
            int yOff = (int)Math.Round(Math.Sqrt(Math.Max(0, 1.0 - nx * nx)) * 2.4);
            b.SetPixel(x, 60 + yOff, cGold);
            b.SetPixel(x, 59 - yOff, cMid);
            if (61 + yOff < 64) b.SetPixel(x, 61 + yOff, cDeep);
        }
        // Flanking sacred ribbons curling cleanly OUTSIDE the hero's chest/helmet
        int[] basesX = { 17, 21, 43, 47 };
        int[] heights = { 24, 38, 36, 22 };
        int[] dirs = { -1, -1, 1, 1 };
        for (int i = 0; i < basesX.Length; i++)
        {
            for (int k = 0; k < heights[i]; k++)
            {
                double frac = k / (double)heights[i];
                int y = 59 - k;
                int x = basesX[i] + (int)Math.Round(Math.Sin(frac * 5.5 + i) * 2.0) + (int)(dirs[i] * frac * 2.0);
                if (x < 1 || x >= 63 || y < 0 || y >= 64) continue;
                b.SetPixel(x, y, frac < 0.4 ? cWhite : (frac < 0.72 ? cGold : cMid));
                if (frac < 0.55) b.SetPixel(x + dirs[i], y, cDeep);
            }
        }
        // Floating rising healing motes
        int[,] motes = { { 19, 20 }, { 25, 14 }, { 39, 12 }, { 45, 22 }, { 15, 34 }, { 48, 36 } };
        for (int i = 0; i < motes.GetLength(0); i++)
        {
            b.SetPixel(motes[i, 0], motes[i, 1], cWhite);
            b.SetPixel(motes[i, 0], motes[i, 1] + 1, cGold);
        }
        return b;
    }

    private static Bitmap BuildFervor2Cuihuo()
    {
        // 淬火 (2格武器附魔): blazing weapon coating aura
        Bitmap b = new Bitmap(32, 48, PixelFormat.Format32bppArgb);
        Color cDeep  = Color.FromArgb(220, 0x99, 0x19, 0x1E);
        Color cMid   = Color.FromArgb(245, 0xE8, 0x5C, 0x24);
        Color cGold  = Color.FromArgb(255, 0xFF, 0xCA, 0x4B);
        Color cWhite = Color.FromArgb(255, 0xFF, 0xF9, 0xDF);

        for (int y = 4; y <= 40; y++)
        {
            double t = (y - 4) / 36.0;
            int sway = (int)Math.Round(Math.Sin(t * 9.0) * 2.0);
            int halfW = (int)Math.Round(2.5 + Math.Sin(t * Math.PI) * 5.0);
            for (int dx = -halfW; dx <= halfW; dx++)
            {
                int x = 16 + dx + sway;
                if (x < 0 || x >= 32) continue;
                double d = Math.Abs(dx) / (double)Math.Max(1, halfW);
                if (d < 0.28) b.SetPixel(x, y, cWhite);
                else if (d < 0.55) b.SetPixel(x, y, cGold);
                else if (d < 0.82) b.SetPixel(x, y, cMid);
                else if ((x + y) % 2 == 0) b.SetPixel(x, y, cDeep);
            }
        }
        return b;
    }

    private static Bitmap BuildFervor3Duanzhen()
    {
        // 断阵 (3格破盾裂地波): organic roaring magma-crimson ground shockwave crest + shattered stone sparks
        Bitmap b = new Bitmap(96, 48, PixelFormat.Format32bppArgb);
        Color cDeep  = Color.FromArgb(235, 0x6A, 0x0E, 0x16);
        Color cMid   = Color.FromArgb(250, 0xC9, 0x22, 0x2B);
        Color cHot   = Color.FromArgb(255, 0xEB, 0x6D, 0x28);
        Color cGold  = Color.FromArgb(255, 0xF8, 0xBE, 0x46);
        Color cWhite = Color.FromArgb(255, 0xFF, 0xF5, 0xE0);
        Color rock1  = Color.FromArgb(255, 0x4D, 0x44, 0x4C);
        Color rock2  = Color.FromArgb(255, 0x29, 0x23, 0x2B);

        // Surging curling ground wave body (continuous roar rising toward the front right at x=82)
        for (int x = 6; x <= 88; x++)
        {
            double t = (x - 6) / 82.0;
            // Curling wave height with roaring jagged flame tongues
            double waveH = 4.0 + Math.Pow(t, 1.25) * 30.0
                         + Math.Sin(t * 22.0) * (3.5 + t * 4.5)
                         + Math.Cos(t * 41.0) * 2.0;
            if (x > 80) waveH *= (89 - x) / 9.0; // sharp curling front lip
            int hInt = Math.Max(2, Math.Min(40, (int)Math.Round(waveH)));

            for (int k = 0; k < hInt; k++)
            {
                int y = 44 - k;
                int leanX = x + (int)(k * 0.22);
                if (leanX < 0 || leanX >= 96 || y < 2 || y >= 46) continue;
                double frac = k / (double)Math.Max(1, hInt);
                bool frontRim = (x > 70 && frac > 0.55) || (frac > 0.85 && t > 0.45);
                Color col;
                if (frontRim || (k <= 2 && t > 0.35)) col = cWhite;
                else if (frac > 0.62 || k <= 4) col = cGold;
                else if (frac > 0.34) col = cHot;
                else if (frac > 0.14) col = cMid;
                else col = cDeep;
                b.SetPixel(leanX, y, col);
            }
        }
        // Scorched fissure base
        for (int x = 6; x <= 90; x++)
        {
            b.SetPixel(x, 45, (x > 30) ? cGold : cMid);
            b.SetPixel(x, 46, cDeep);
        }
        // Shattered rock chunks & ember flecks bursting forward
        int[,] rocks = { { 22, 33 }, { 42, 24 }, { 58, 16 }, { 74, 10 }, { 89, 20 }, { 92, 34 } };
        for (int i = 0; i < rocks.GetLength(0); i++)
        {
            int rx = rocks[i, 0], ry = rocks[i, 1];
            b.SetPixel(rx, ry, rock1);
            if (rx + 1 < 96) b.SetPixel(rx + 1, ry, rock2);
            if (ry + 1 < 48) b.SetPixel(rx, ry + 1, rock2);
            if (rx - 1 >= 0 && ry - 1 >= 0) b.SetPixel(rx - 1, ry - 1, cGold);
        }
        return b;
    }

    private static Bitmap BuildFervor4Zhanyu()
    {
        // 战谕 (4格压暗天幕大招): colossal blood-eclipse crimson-gold-white sky cleave + tapered impact flares
        Bitmap b = new Bitmap(96, 64, PixelFormat.Format32bppArgb);
        Color cVoid  = Color.FromArgb(210, 0x26, 0x06, 0x0E);
        Color cDeep  = Color.FromArgb(235, 0x8C, 0x14, 0x20);
        Color cMid   = Color.FromArgb(255, 0xD9, 0x28, 0x32);
        Color cGold  = Color.FromArgb(255, 0xFA, 0xBE, 0x4E);
        Color cWhite = Color.FromArgb(255, 0xFF, 0xF8, 0xE8);

        // Blood eclipse disc with fiery corona edge
        int ecx = 48, ecy = 32;
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 96; x++)
            {
                double r = Math.Sqrt((x - ecx) * (x - ecx) + (y - ecy) * (y - ecy));
                if (r >= 21.5 && r <= 23.5) b.SetPixel(x, y, cGold);
                else if (r >= 19.5 && r < 21.5) b.SetPixel(x, y, cMid);
                else if (r >= 17.5 && r < 19.5) b.SetPixel(x, y, cDeep);
                else if (r < 17.5) b.SetPixel(x, y, cVoid);
            }

        // Tapered central diamond star flare (no flat 1px line!)
        for (int dx = -28; dx <= 28; dx++)
        {
            int ax = Math.Abs(dx);
            int halfH = ax < 6 ? 3 : (ax < 14 ? 2 : (ax < 22 ? 1 : 0));
            for (int dy = -halfH; dy <= halfH; dy++)
            {
                Color sc = (ax < 10 && Math.Abs(dy) <= 1) ? cWhite : (ax < 18 ? cGold : cMid);
                b.SetPixel(ecx + dx, ecy + dy, sc);
            }
        }

        // Colossal curved diagonal sky-splitting finisher crescent
        for (int x = 4; x < 92; x++)
        {
            double t = (x - 4) / 88.0;
            int cy = (int)Math.Round(55 - t * 46 - Math.Sin(t * Math.PI) * 3.0);
            int halfH = (int)Math.Round(1.0 + Math.Pow(Math.Sin(t * Math.PI), 0.8) * 8.5);
            for (int dy = -halfH; dy <= halfH; dy++)
            {
                int y = cy + dy;
                if (y < 0 || y >= 64) continue;
                int ady = Math.Abs(dy);
                if (ady <= 1 || (ady == 2 && t > 0.25 && t < 0.75)) b.SetPixel(x, y, cWhite);
                else if (ady <= 4) b.SetPixel(x, y, cGold);
                else if (ady <= 6) b.SetPixel(x, y, cMid);
                else b.SetPixel(x, y, cDeep);
            }
        }
        // Sharp diagonal splatter sparks
        int[,] sparks = { { 22, 22 }, { 70, 44 }, { 34, 52 }, { 64, 12 }, { 14, 42 }, { 82, 22 } };
        for (int i = 0; i < sparks.GetLength(0); i++)
        {
            b.SetPixel(sparks[i, 0], sparks[i, 1], cWhite);
            b.SetPixel(sparks[i, 0] + 1, sparks[i, 1], cGold);
        }
        return b;
    }

    // ==================== AUTOMATED HEIGHT-TO-NORMAL BEVEL + MASK ====================

    private static Bitmap GenerateNormalMap(Bitmap src, float strength)
    {
        int w = src.Width, h = src.Height;
        float[,] height = new float[w, h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = src.GetPixel(x, y);
                if (c.A == 0) { height[x, y] = 0f; continue; }
                // Edge bevel distance (1..4 px inward) + subtle luminance relief
                int minEdge = 4;
                for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        bool empty = (nx < 0 || nx >= w || ny < 0 || ny >= h || src.GetPixel(nx, ny).A == 0);
                        if (empty)
                        {
                            int d = Math.Abs(dx) + Math.Abs(dy);
                            if (d < minEdge) minEdge = d;
                        }
                    }
                float lum = (c.R * 0.299f + c.G * 0.587f + c.B * 0.114f) / 255f;
                height[x, y] = (minEdge / 4.0f) * 0.75f + lum * 0.25f;
            }
        }

        Bitmap norm = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (src.GetPixel(x, y).A == 0)
                {
                    norm.SetPixel(x, y, Color.FromArgb(0, 128, 128, 255));
                    continue;
                }
                float hL = x > 0 ? height[x - 1, y] : 0f;
                float hR = x < w - 1 ? height[x + 1, y] : 0f;
                float hU = y > 0 ? height[x, y - 1] : 0f;
                float hD = y < h - 1 ? height[x, y + 1] : 0f;

                float nx = (hL - hR) * strength;
                float ny = (hD - hU) * strength; // Unity tangent-space Y-up
                float nz = 1.0f;
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= len; ny /= len; nz /= len;

                int r = ClampByte((int)Math.Round((nx * 0.5f + 0.5f) * 255f));
                int g = ClampByte((int)Math.Round((ny * 0.5f + 0.5f) * 255f));
                int bl = ClampByte((int)Math.Round((nz * 0.5f + 0.5f) * 255f));
                norm.SetPixel(x, y, Color.FromArgb(255, r, g, bl));
            }
        }
        return norm;
    }

    private static Bitmap GenerateEmissiveMask(Bitmap src, bool allBright)
    {
        int w = src.Width, h = src.Height;
        Bitmap mask = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = src.GetPixel(x, y);
                if (c.A == 0) { mask.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0)); continue; }
                bool glow = allBright || (c.R > 200 && c.G < 60 && c.B < 70);
                mask.SetPixel(x, y, glow ? Color.FromArgb(255, 255, 80, 40) : Color.FromArgb(255, 0, 0, 0));
            }
        return mask;
    }

    private static int ClampByte(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }

    // ==================== DIRECTOR REVIEW CONTACT SHEET ====================

    private static Bitmap BuildReviewBoard(
        Bitmap assembled, Bitmap bodyOnly, Bitmap cloakOnly, Bitmap normMap,
        Bitmap wGladius, Bitmap wPilum, Bitmap wAxe, Bitmap wBow, Bitmap wArrow,
        Bitmap vSmearH, Bitmap vSmearD, Bitmap vSmearT,
        Bitmap vF1, Bitmap vF2, Bitmap vF3, Bitmap vF4)
    {
        int W = 1520, H = 920;
        Bitmap sheet = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode   = PixelOffsetMode.Half;
            g.SmoothingMode     = SmoothingMode.None;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            // Deep slate gallery background
            g.Clear(Color.FromArgb(255, 0x16, 0x18, 0x20));

            Font fTitle = new Font("Segoe UI", 16, FontStyle.Bold);
            Font fSec   = new Font("Segoe UI", 11, FontStyle.Bold);
            Font fSub   = new Font("Segoe UI", 9, FontStyle.Regular);
            Brush bCream = new SolidBrush(Color.FromArgb(255, 0xEA, 0xDF, 0xC8));
            Brush bMuted = new SolidBrush(Color.FromArgb(255, 0x9C, 0xA4, 0xB8));
            Brush bRed   = new SolidBrush(Color.FromArgb(255, 0xD4, 0x38, 0x42));
            Pen   pCard  = new Pen(Color.FromArgb(255, 0x34, 0x3A, 0x4C), 1);
            Brush bCard  = new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30));

            // Header bar
            g.DrawString("GATE 1 · BATCH 1 — ERA 1 ROMAN HERO (3-LAYER) · 0° STRAIGHT WEAPONS · COMBAT VFX", fTitle, bCream, 24, 16);
            g.DrawString("Native 480x270 Pixel Grid (PPU=16 · Zero Mixels · Zero Black Comic Outline · Auto _NormalMap) — Director Visual Sign-Off Board", fSub, bMuted, 24, 44);

            // PANEL 1: HERO 3-LAYER MODULAR RIG (Top-Left)
            DrawCard(g, bCard, pCard, 24, 72, 720, 410);
            g.DrawString("1. ERA 1 ROMAN HERO — 3-LAYER MODULAR STATIC MODEL (64×64 NATIVE)", fSec, bRed, 40, 84);

            // Assembled 5x (320x320)
            DrawCheckerBox(g, 40, 114, 256, 256);
            g.DrawImage(assembled, new Rectangle(40, 114, 256, 256));
            g.DrawString("Assembled Hero (4× · 64×64)", fSub, bCream, 44, 378);
            g.DrawString("No Face · Flat Kingdom 3-Tone", fSub, bMuted, 44, 396);

            // Layer 1 Body (3x = 192x192 -> compact 136x136)
            DrawCheckerBox(g, 316, 114, 192, 192);
            g.DrawImage(bodyOnly, new Rectangle(316, 114, 192, 192));
            g.DrawString("Layer 1: Roman Body Only", fSub, bCream, 316, 314);
            g.DrawString("Shared across 5 motion families", fSub, bMuted, 316, 332);

            // Layer 2 Cloak
            DrawCheckerBox(g, 526, 114, 192, 192);
            g.DrawImage(cloakOnly, new Rectangle(526, 114, 192, 192));
            g.DrawString("Layer 2: Solid Crimson Cloak", fSub, bCream, 526, 314);
            g.DrawString("Independent wind/dash layer", fSub, bMuted, 526, 332);

            // Auto Normal Map preview (small 2x = 128x128)
            g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x26, 0x26, 0x42)), 316, 356, 120, 112);
            g.DrawImage(normMap, new Rectangle(316, 356, 112, 112));
            g.DrawString("Auto Bevel _NormalMap", fSub, bCream, 440, 384);
            g.DrawString("Batch-generated for URP 2D", fSub, bMuted, 440, 404);
            g.DrawString("dynamic fire & slash lighting", fSub, bMuted, 440, 422);

            // PANEL 2: 0-DEGREE STRAIGHT WEAPONS + EQUIPPED HERO PREVIEWS (Top-Right)
            DrawCard(g, bCard, pCard, 764, 72, 732, 410);
            g.DrawString("2. ERA 1 WEAPONS (STRICTLY 0° PIXEL-STRAIGHT) + EQUIPPED MODULAR CHECK", fSec, bRed, 780, 84);

            Bitmap[] weps = { wGladius, wPilum, wAxe, wBow };
            string[] wNames = { "Gladius (16×32)", "Pilum Spear (16×48)", "Bronze Labrys (16×48)", "Recurve Bow (16×32)" };
            // Align weapon grip directly onto hero's forward gauntlet socket (x=37..39, y=38..40)
            int[] equipDx = { 7, 7, 7, 7 };
            int[] equipDy = { 16, 4, 8, 22 };
            bool[] drawBehindBody = { false, false, false, false };

            for (int i = 0; i < 4; i++)
            {
                int colX = 780 + i * 176;
                DrawCheckerBox(g, colX, 114, 162, 158);
                int scale = (weps[i].Height == 48) ? 3 : 4;
                int dw = weps[i].Width * scale;
                int dh = weps[i].Height * scale;
                g.DrawImage(weps[i], new Rectangle(colX + (162 - dw) / 2, 114 + (158 - dh) / 2, dw, dh));
                if (i == 3)
                {
                    g.DrawImage(wArrow, new Rectangle(colX + 96, 180, 16 * 3, 8 * 3));
                }
                g.DrawString(wNames[i], fSub, bCream, colX + 4, 276);

                DrawCheckerBox(g, colX, 300, 162, 146);
                using (Bitmap eq = new Bitmap(64, 64, PixelFormat.Format32bppArgb))
                using (Graphics eg = Graphics.FromImage(eq))
                {
                    eg.InterpolationMode = InterpolationMode.NearestNeighbor;
                    if (drawBehindBody[i])
                    {
                        eg.DrawImage(weps[i], 32 + equipDx[i] - weps[i].Width / 2, equipDy[i]);
                        eg.DrawImage(assembled, 0, 0);
                    }
                    else
                    {
                        eg.DrawImage(assembled, 0, 0);
                        eg.DrawImage(weps[i], 32 + equipDx[i] - weps[i].Width / 2, equipDy[i]);
                        // Draw small 3x2 dark-iron gauntlet grip cap over weapon handle so hand visibly holds it
                        int gx = (i == 3) ? 39 : 38;
                        int gy = (i == 0) ? 41 : (i == 1 ? 37 : (i == 2 ? 41 : 37));
                        eq.SetPixel(gx, gy, HeroPalette[3]);
                        eq.SetPixel(gx + 1, gy, HeroPalette[4]);
                        eq.SetPixel(gx, gy + 1, HeroPalette[1]);
                        eq.SetPixel(gx + 1, gy + 1, HeroPalette[2]);
                    }
                    g.DrawImage(eq, new Rectangle(colX + 17, 308, 128, 128));
                }
                g.DrawString("Equipped (2× exact)", fSub, bMuted, colX + 20, 452);
            }

            // PANEL 3: COMBAT SMEARS & FERVOR 1-4 KEY VFX (Bottom-Left)
            DrawCard(g, bCard, pCard, 24, 500, 810, 396);
            g.DrawString("3. COMBAT SMEARS (DEAD CELLS PACE) & FERVOR (战意 1–4) KEY VFX STYLE", fSec, bRed, 40, 512);

            DrawDarkBox(g, 40, 542, 144, 110);
            g.DrawImage(vSmearH, new Rectangle(48, 548, 128, 96));
            g.DrawString("Horizontal Slash Smear", fSub, bCream, 42, 658);

            DrawDarkBox(g, 200, 542, 144, 144);
            g.DrawImage(vSmearD, new Rectangle(208, 550, 128, 128));
            g.DrawString("Heavy Cleave Smear", fSub, bCream, 206, 692);

            DrawDarkBox(g, 360, 542, 144, 110);
            g.DrawImage(vSmearT, new Rectangle(368, 565, 128, 64));
            g.DrawString("Spear Thrust Smear", fSub, bCream, 368, 658);

            // Fervor 1: Zhishang (with hero ghost silhouette inside)
            DrawDarkBox(g, 520, 542, 144, 144);
            g.DrawImage(assembled, new Rectangle(528, 550, 128, 128));
            g.DrawImage(vF1, new Rectangle(528, 550, 128, 128));
            g.DrawString("1格 · 止伤 (Heal Aura)", fSub, bCream, 522, 692);

            // Fervor 2: Cuihuo (flaming sword)
            DrawDarkBox(g, 680, 542, 138, 144);
            g.DrawImage(vF2, new Rectangle(717, 566, 64, 96));
            g.DrawImage(wGladius, new Rectangle(733, 582, 32, 64));
            g.DrawString("2格 · 淬火 (Flame Blade)", fSub, bCream, 678, 692);

            // Fervor 3: Duanzhen
            DrawDarkBox(g, 40, 720, 380, 136);
            g.DrawImage(vF3, new Rectangle(134, 740, 192, 96));
            g.DrawString("3格 · 断阵 (Guard-Breaking Fire Shockwave + Water Ripple)", fSub, bCream, 44, 862);

            // Fervor 4: Zhanyu
            DrawDarkBox(g, 438, 720, 380, 136);
            g.DrawImage(vF4, new Rectangle(532, 724, 192, 128));
            g.DrawString("4格 · 战谕 (Sky-Darkening Blood-Gold Finisher)", fSub, bCream, 442, 862);

            // PANEL 4: TRUE 480x270 IN-GAME SCALE PREVIEW (Bottom-Right)
            DrawCard(g, bCard, pCard, 854, 500, 642, 396);
            g.DrawString("4. TRUE 480×270 IN-GAME SCALE & KINGDOM TWILIGHT READABILITY CHECK", fSec, bRed, 870, 512);

            using (Bitmap scene = BuildInGameScalePreview(assembled, wPilum, wGladius))
            {
                // Draw native 305x172 crop at exact 2x integer scale = 610x344 (ZERO mixels!)
                g.DrawImage(scene, new Rectangle(870, 540, 610, 344));
            }
        }
        return sheet;
    }

    private static Bitmap BuildInGameScalePreview(Bitmap hero, Bitmap pilum, Bitmap gladius)
    {
        // Native 305x172 chunk of a 480x270 Kingdom twilight cliff + water reflection
        int w = 305, h = 172;
        Bitmap s = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        int waterY = 126;

        // 1. Era 1 Twilight Sky (indigo -> dusty rose -> warm coral horizon)
        for (int y = 0; y < waterY; y++)
        {
            double t = y / (double)waterY;
            Color c;
            if (t < 0.35) c = Color.FromArgb(255, 0x28, 0x30, 0x58);
            else if (t < 0.58) c = Color.FromArgb(255, 0x4E, 0x44, 0x69);
            else if (t < 0.78) c = Color.FromArgb(255, 0x7D, 0x5B, 0x74);
            else c = Color.FromArgb(255, 0xD9, 0x68, 0x57);
            for (int x = 0; x < w; x++) s.SetPixel(x, y, c);
        }

        // Stars
        int[,] stars = { { 22, 12 }, { 64, 18 }, { 118, 8 }, { 190, 14 }, { 244, 9 }, { 282, 22 }, { 150, 24 } };
        for (int i = 0; i < stars.GetLength(0); i++)
            s.SetPixel(stars[i, 0], stars[i, 1], Color.FromArgb(255, 0xE6, 0xD6, 0xC8));

        // 2. Distant mountain & ridge silhouettes (flat Kingdom layers)
        Color bg3 = Color.FromArgb(255, 0x4A, 0x3A, 0x52);
        Color bg2 = Color.FromArgb(255, 0x32, 0x26, 0x36);
        for (int x = 0; x < w; x++)
        {
            int h3 = (int)(86 - Math.Sin(x * 0.025) * 18 - Math.Cos(x * 0.06) * 8);
            for (int y = h3; y < waterY; y++) s.SetPixel(x, y, bg3);
            int h2 = (int)(102 - Math.Sin(x * 0.04 + 1.5) * 10 - (x < 90 ? (90 - x) * 0.25 : 0));
            for (int y = h2; y < waterY; y++) s.SetPixel(x, y, bg2);
        }

        // 3. Stone causeway platform (y=110..125)
        Color stTop = Color.FromArgb(255, 0x66, 0x5B, 0x58);
        Color stMid = Color.FromArgb(255, 0x45, 0x3C, 0x3E);
        Color stDk  = Color.FromArgb(255, 0x26, 0x20, 0x26);
        for (int x = 0; x < w; x++)
        {
            for (int y = 110; y < waterY; y++)
            {
                Color sc = (y <= 112) ? stTop : ((y < 119 && ((x / 12 + y / 5) % 2 == 0)) ? stMid : stDk);
                s.SetPixel(x, y, sc);
            }
        }

        // 4. Composite Hero with Pilum at x=78 and Hero holding Gladius at x=178 (gripped at forward gauntlet)
        using (Graphics g = Graphics.FromImage(s))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(hero, 78, 110 - 62);
            g.DrawImage(pilum, 78 + 39 - 8, 110 - 62 + 4);

            g.DrawImage(hero, 178, 110 - 62);
            g.DrawImage(gladius, 178 + 39 - 8, 110 - 62 + 16);
        }

        // 5. Kingdom-style mirrored pixel water below waterY
        for (int y = waterY; y < h; y++)
        {
            int depth = y - waterY;
            int srcY = waterY - 1 - depth;
            int waveShift = (int)Math.Round(Math.Sin(depth * 0.65) * (0.5 + depth * 0.05));
            for (int x = 0; x < w; x++)
            {
                int sx = Math.Max(0, Math.Min(w - 1, x + waveShift));
                Color refl = srcY >= 0 ? s.GetPixel(sx, srcY) : Color.FromArgb(255, 0x28, 0x30, 0x58);
                // Darken & tint into twilight water + sparse 1px sparkle ripples
                int r = (int)(refl.R * 0.55 + 0x18 * 0.45);
                int gr = (int)(refl.G * 0.50 + 0x16 * 0.50);
                int bl = (int)(refl.B * 0.62 + 0x2A * 0.38);
                if (depth > 2 && ((x * 7 + y * 13) % 97 == 0))
                {
                    r = 0xD8; gr = 0x8E; bl = 0x7A; // crisp 1px specular wave glint
                }
                s.SetPixel(x, y, Color.FromArgb(255, r, gr, bl));
            }
        }
        return s;
    }

    private static void DrawCard(Graphics g, Brush fill, Pen border, int x, int y, int w, int h)
    {
        g.FillRectangle(fill, x, y, w, h);
        g.DrawRectangle(border, x, y, w, h);
    }

    private static void DrawCheckerBox(Graphics g, int x, int y, int w, int h)
    {
        Color c1 = Color.FromArgb(255, 0x2A, 0x2F, 0x3D);
        Color c2 = Color.FromArgb(255, 0x24, 0x28, 0x35);
        int cell = 16;
        using (Brush b1 = new SolidBrush(c1))
        using (Brush b2 = new SolidBrush(c2))
        {
            for (int cy = 0; cy < h; cy += cell)
                for (int cx = 0; cx < w; cx += cell)
                    g.FillRectangle(((cx / cell + cy / cell) % 2 == 0) ? b1 : b2, x + cx, y + cy, Math.Min(cell, w - cx), Math.Min(cell, h - cy));
        }
    }

    private static void DrawDarkBox(Graphics g, int x, int y, int w, int h)
    {
        using (Brush b = new SolidBrush(Color.FromArgb(255, 0x14, 0x15, 0x1C)))
            g.FillRectangle(b, x, y, w, h);
    }
}
