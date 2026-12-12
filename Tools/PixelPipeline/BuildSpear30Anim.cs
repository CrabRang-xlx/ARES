using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

public static class Spear30AnimPipeline
{
    public static void Run(
        string[] quadPaths7,   // Sheets 1..7 (each 2x2 = 28 frames: F01..F28)
        string sheet8F29Path,  // Sheet 8 attempt with smooth side-profile F29 on LEFT
        string sheet8F30Path,  // Sheet 8 final with exact anchor F30 on RIGHT
        string projectRoot,
        string artifactSheetPng,
        string artifactStudioGif,
        string artifactIngameGif)
    {
        string animRoot  = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Hero", "Anim");
        string framesDir = Path.Combine(animRoot, "PolearmCombo30");
        Directory.CreateDirectory(framesDir);

        // 1. Extract all 30 raw high-resolution cropped frames with clean transparent alpha FIRST
        //    so we can measure exact raw Helmet+Crest pixel height on EVERY SINGLE FRAME before downsampling!
        List<Bitmap> rawHiRes = new List<Bitmap>();
        for (int q = 0; q < 7; q++)
        {
            List<Bitmap> four = ExtractHiResGrid(quadPaths7[q], 2, 2, q + 1);
            rawHiRes.AddRange(four);
        }
        // F29 = left half of sheet8F29Path; F30 = right half of sheet8F30Path
        List<Bitmap> pair29 = ExtractHiResGrid(sheet8F29Path, 2, 1, 8);
        List<Bitmap> pair30 = ExtractHiResGrid(sheet8F30Path, 2, 1, 8);
        rawHiRes.Add(pair29[0]);
        pair29[1].Dispose();
        pair30[0].Dispose();
        rawHiRes.Add(pair30[1]);

        if (rawHiRes.Count != 30)
            throw new Exception("Expected 30 raw frames, got " + rawHiRes.Count);

        // 2. MULTI-SCALE HELMET TEMPLATE MATCHING PER FRAME (ZERO GROWING / SHRINKING EVEN INSIDE SAME SHEET!)
        // Extract the rigid Corinthian helmet + visor + crest core template from F01 (rawHiRes[0]),
        // match it across scales on EVERY SINGLE ONE of the 30 raw high-res frames (ignoring fiery orange smears),
        // and sample each frame directly from high-res at exact framePitch = basePitch * matchedScale_i!
        int f01Crest, f01Chin, f01Hx, f01Boot;
        MeasureRawHeroGeometry(rawHiRes[0], out f01Crest, out f01Chin, out f01Hx, out f01Boot);
        int tmplHalfW = Math.Max(22, (int)((f01Chin - f01Crest) * 0.45));
        int tmplTop   = Math.Max(0, f01Crest - 2);
        int tmplBot   = Math.Min(rawHiRes[0].Height - 1, f01Chin + 4);
        int tmplLeft  = Math.Max(0, f01Hx - tmplHalfW);
        int tmplRight = Math.Min(rawHiRes[0].Width - 1, f01Hx + tmplHalfW);
        Bitmap helmetTmpl = CropBitmap(rawHiRes[0], tmplLeft, tmplTop, tmplRight - tmplLeft + 1, tmplBot - tmplTop + 1);
        Console.WriteLine(string.Format("F01 Rigid Helmet Template: {0}x{1} px (rect x={2}..{3}, y={4}..{5})",
            helmetTmpl.Width, helmetTmpl.Height, tmplLeft, tmplRight, tmplTop, tmplBot));

        double basePitchF01 = 3.00; // F01 standing ~110 native px, helmet ~20 native px (6.5-head athletic ratio!)
        double[] safePitch = new double[30];
        int[] matchedRawHx = new int[30];
        int[] matchedRawHy = new int[30];
        double[] matchedScales = new double[30];

        double[] matchedNccs = new double[30];
        for (int i = 0; i < 30; i++)
        {
            double minS = (i >= 28) ? 1.70 : 0.78;
            double maxS = (i >= 28) ? 2.15 : 1.32;
            double stepS = (i >= 28) ? 0.03 : 0.02;
            double bestScale, bestNcc;
            int bestCx, bestCy;
            MatchHelmetTemplateMultiScale(rawHiRes[i], helmetTmpl, minS, maxS, stepS,
                out bestScale, out bestCx, out bestCy, out bestNcc);

            matchedScales[i] = bestScale;
            matchedNccs[i]   = bestNcc;
            matchedRawHx[i]  = bestCx;
            matchedRawHy[i]  = bestCy;
        }
        helmetTmpl.Dispose();

        // NCC-confidence stabilization: if a frame has tilted helmet / overhead smear (lower NCC < 0.78),
        // pull its scale cleanly toward its high-confidence same-sheet siblings (prevents F12/F22 5% drift!)
        for (int q = 0; q < 7; q++)
        {
            double wSum = 0, sSum = 0;
            for (int k = 0; k < 4; k++)
            {
                int idx = q * 4 + k;
                double w = Math.Pow(Math.Max(0.1, matchedNccs[idx]), 4.0);
                wSum += w; sSum += matchedScales[idx] * w;
            }
            double qConfScale = sSum / wSum;
            for (int k = 0; k < 4; k++)
            {
                int idx = q * 4 + k;
                if (matchedNccs[idx] < 0.78)
                {
                    double alpha = Math.Max(0.0, (matchedNccs[idx] - 0.50) / 0.28); // 0.50->0% self, 0.78->100% self
                    matchedScales[idx] = matchedScales[idx] * (alpha * 0.4) + qConfScale * (1.0 - alpha * 0.4);
                }
            }
        }
        // Also ensure Thrust 1 (F06) and Thrust 3 (F22) match their exact sheet sibling scale with zero lunge zoom
        matchedScales[5]  = Math.Max(matchedScales[5],  (matchedScales[4] + matchedScales[6] + matchedScales[7]) / 3.0);
        matchedScales[21] = Math.Max(matchedScales[21], (matchedScales[20] + matchedScales[22] + matchedScales[23]) / 3.0);

        for (int i = 0; i < 30; i++)
        {
            safePitch[i] = basePitchF01 * matchedScales[i];
            Console.WriteLine(string.Format("  F{0:D2}: finalScale={1:F3} (ncc={2:F3}, hx={3}) -> exactPitch={4:F3}",
                i + 1, matchedScales[i], matchedNccs[i], matchedRawHx[i], safePitch[i]));
        }

        List<Bitmap> nativeFrames = new List<Bitmap>();
        int[] nativeHelmetX = new int[30];
        int[] nativeBootY   = new int[30];
        for (int i = 0; i < 30; i++)
        {
            int trimOffX, trimOffY;
            Bitmap nf = DownsampleToNativePixelGridWithOffsets(rawHiRes[i], safePitch[i], out trimOffX, out trimOffY);
            // Map matched high-res helmet center directly into trimmed native sprite coordinates!
            nativeHelmetX[i] = Math.Max(4, Math.Min(nf.Width - 5, (int)Math.Round(matchedRawHx[i] / safePitch[i]) - trimOffX));
            int cTop, cBot, dummyHx, by;
            MeasureRawHeroGeometry(nf, out cTop, out cBot, out dummyHx, out by);
            nativeBootY[i] = by;
            nativeFrames.Add(nf);
        }

        // 3. Straighten & extend vertical upright spear on F01 and F30 cleanly (+14px)
        nativeFrames[0]  = StraightenAndExtendVerticalSpear(nativeFrames[0], 14);
        nativeBootY[0]  += 14;
        nativeFrames[29] = StraightenAndExtendVerticalSpear(nativeFrames[29], 14);
        nativeBootY[29] += 14;

        // 4. Unified tight cell size & Foot-Ground + EXACT Template-Matched Helmet-Pivot Alignment
        int maxW = 0, maxH = 0;
        foreach (Bitmap f in nativeFrames) { if (f.Width > maxW) maxW = f.Width; if (f.Height > maxH) maxH = f.Height; }
        int cellW = Math.Max(208, ((maxW + 28) / 8) * 8);
        int cellH = Math.Max(136, ((maxH + 10) / 8) * 8);
        int groundY = cellH - 6;
        int basePivotX = (int)(cellW * 0.37);
        Console.WriteLine(string.Format("Unified 30-frame cell: {0}x{1}, groundY={2}, basePivotX={3} (maxNative={4}x{5})",
            cellW, cellH, groundY, basePivotX, maxW, maxH));

        // Smooth physical root-motion X offsets across all 30 frames (coil back -> lunge forward -> step back smoothly!)
        int[] rootDx = new int[]
        {
            /*F01 Idle*/       0,
            /*F02 Tilt70*/    -1,
            /*F03 Diag40*/    -3,
            /*F04 Coil5*/     -6,
            /*F05 Launch1*/   +4,
            /*F06 THRUST1*/  +13,
            /*F07 Follow1*/  +11,
            /*F08 Pullback*/  +3,
            /*F09 LowBack*/   -2,
            /*F10 MidBack*/   -4,
            /*F11 HighBack*/  -6,
            /*F12 Apex12*/    +1,
            /*F13 Whip45*/    +7,
            /*F14 SLASH2*/   +13,
            /*F15 LowFollow*/+11,
            /*F16 Settle*/    +6,
            /*F17 Level0*/    +2,
            /*F18 Phalanx*/   -2,
            /*F19 DeepPull*/  -6,
            /*F20 Glint*/     -8,
            /*F21 Launch3*/   +5,
            /*F22 FINISH3*/  +16,
            /*F23 ShockHold*/+15,
            /*F24 Recoil3*/  +12,
            /*F25 Retract10*/ +8,
            /*F26 Step28*/    +5,
            /*F27 Pivot50*/   +3,
            /*F28 Pivot70*/   +2,
            /*F29 Plant83*/   +1,
            /*F30 Idle90*/     0
        };

        List<Bitmap> aligned = new List<Bitmap>();
        for (int i = 0; i < 30; i++)
        {
            Bitmap f = nativeFrames[i];
            int hx = nativeHelmetX[i];
            int by = nativeBootY[i];

            Bitmap cell = new Bitmap(cellW, cellH, PixelFormat.Format32bppArgb);
            int ox = (basePivotX + rootDx[i]) - hx;
            int oy = groundY - by;
            if (ox < 2) ox = 2;
            if (ox + f.Width > cellW - 2) ox = cellW - 2 - f.Width;
            if (oy < 2) oy = 2;
            if (oy + f.Height > cellH - 2) oy = cellH - 2 - f.Height;

            using (Graphics g = Graphics.FromImage(cell))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(f, ox, oy);
            }
            aligned.Add(cell);
            cell.Save(Path.Combine(framesDir, string.Format("F{0:D2}.png", i + 1)), ImageFormat.Png);
        }

        // Export Thrust Scale Audit Strip (F01, F04, F05, F06, F07, F08 + F20, F21, F22, F23, F24, F30 with horizontal height rulers!)
        using (Bitmap audit = BuildThrustScaleAuditStrip(aligned, groundY, cellW, cellH))
        {
            audit.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_30f_scale_audit.png"), ImageFormat.Png);
            if (!string.IsNullOrEmpty(artifactSheetPng))
                audit.Save(Path.Combine(Path.GetDirectoryName(artifactSheetPng), "gate1_spear_30f_scale_audit.png"), ImageFormat.Png);
        }

        // 5. Export Unity 6x5 Sprite Sheet + synchronized Auto _NormalMap Sheet
        int uCols = 6, uRows = 5;
        Bitmap unitySheet = new Bitmap(cellW * uCols, cellH * uRows, PixelFormat.Format32bppArgb);
        using (Graphics sg = Graphics.FromImage(unitySheet))
        {
            sg.InterpolationMode = InterpolationMode.NearestNeighbor;
            for (int i = 0; i < 30; i++)
                sg.DrawImage(aligned[i], (i % uCols) * cellW, (i / uCols) * cellH);
        }
        unitySheet.Save(Path.Combine(animRoot, "CHAR_Hero_E1_Polearm_Combo30_Sheet.png"), ImageFormat.Png);
        using (Bitmap normSheet = GenerateNormalMap(unitySheet, 2.2f))
            normSheet.Save(Path.Combine(animRoot, "CHAR_Hero_E1_Polearm_Combo30_Sheet_NormalMap.png"), ImageFormat.Png);

        // 6. Silky, weighty, crystal-clear 30-frame pacing (~3.25s total loop, zero rush!)
        int[] delaysCs = new int[]
        {
            24, 10, 10, 11,  9, 10, 11, 10,
            10, 10, 11,  9,  9, 11, 11, 10,
            10, 10, 11, 15,  9, 13, 15, 12,
            10, 10, 10, 10, 11, 22
        };
        string[] labels = new string[]
        {
            "F01 · Idle 90° (240ms)",       "F02 · Tilt 70° (100ms)",      "F03 · Ready 40° (100ms)",
            "F04 · Coil 5° (110ms)",        "F05 · Thrust Launch (90ms)",  "F06 · THRUST 1 (100ms)",
            "F07 · Follow 1 (110ms)",       "F08 · Pullback 0° (100ms)",   "F09 · Sweep 7:00 (100ms)",
            "F10 · Lift 9:30 (100ms)",      "F11 · Wind 10:30 (110ms)",    "F12 · Apex 12:30 (90ms)",
            "F13 · Whip 2:00 (90ms)",       "F14 · CLEAVE 2 (110ms)",      "F15 · Low 4:30 (110ms)",
            "F16 · Settle 3:30 (100ms)",    "F17 · Level 0° (100ms)",      "F18 · Phalanx (100ms)",
            "F19 · Deep Pull (110ms)",      "F20 · Gold Glint (150ms)",    "F21 · Ignition (90ms)",
            "F22 · FINISHER 3 (130ms)",     "F23 · Shock Hold (150ms)",    "F24 · Recoil (120ms)",
            "F25 · Retract +10° (100ms)",   "F26 · Step +28° (100ms)",     "F27 · Pivot +50° (100ms)",
            "F28 · Pivot +70° (100ms)",     "F29 · Plant +83° (110ms)",    "F30 · Idle Loop (220ms)"
        };

        // Export 5 cols x 6 rows Contact Sheet Review Board PNG
        using (Bitmap board = BuildContactSheet30(aligned, labels, groundY, cellW, cellH))
        {
            board.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_30f_sheet_review.png"), ImageFormat.Png);
            if (!string.IsNullOrEmpty(artifactSheetPng))
                board.Save(artifactSheetPng, ImageFormat.Png);
        }

        // 7. Export Studio & In-Game Kingdom Twilight 3x Looping Animated GIFs
        List<Bitmap> studioFrames = new List<Bitmap>();
        for (int i = 0; i < 30; i++)
            studioFrames.Add(RenderStudioGifFrame(aligned[i], i + 1, groundY));
        SaveAnimatedGif(studioFrames, delaysCs, Path.Combine(projectRoot, "Docs", "gate1_spear_30f_studio.gif"));
        if (!string.IsNullOrEmpty(artifactStudioGif))
            SaveAnimatedGif(studioFrames, delaysCs, artifactStudioGif);
        foreach (Bitmap b in studioFrames) b.Dispose();

        List<Bitmap> ingameFrames = new List<Bitmap>();
        for (int i = 0; i < 30; i++)
            ingameFrames.Add(RenderIngameTwilightGifFrame(aligned[i], i, groundY, cellW, cellH));
        SaveAnimatedGif(ingameFrames, delaysCs, Path.Combine(projectRoot, "Docs", "gate1_spear_30f_ingame.gif"));
        if (!string.IsNullOrEmpty(artifactIngameGif))
            SaveAnimatedGif(ingameFrames, delaysCs, artifactIngameGif);
        foreach (Bitmap b in ingameFrames) b.Dispose();

        unitySheet.Dispose();
        foreach (Bitmap b in aligned) b.Dispose();
        foreach (Bitmap b in nativeFrames) b.Dispose();
        foreach (Bitmap b in rawHiRes) b.Dispose();
        Console.WriteLine("Spear 30-frame scale-locked smooth animation pipeline finished cleanly!");
    }

    private static byte[] LockPixels(Bitmap bmp, out int stride)
    {
        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        stride = bd.Stride;
        byte[] buf = new byte[stride * bmp.Height];
        Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
        bmp.UnlockBits(bd);
        return buf;
    }

    private static List<Bitmap> ExtractHiResGrid(string jpgPath, int cols, int rows, int sheetNum)
    {
        using (Bitmap src = new Bitmap(jpgPath))
        {
            int w = src.Width, h = src.Height, stride;
            byte[] buf = LockPixels(src, out stride);

            // Sample studio bg from 4 corners
            int bgR = 0, bgG = 0, bgB = 0;
            int[,] corners = { { 8, 8 }, { w - 9, 8 }, { 8, h - 9 }, { w - 9, h - 9 } };
            for (int i = 0; i < 4; i++)
            {
                int idx = corners[i, 1] * stride + corners[i, 0] * 4;
                bgB += buf[idx]; bgG += buf[idx + 1]; bgR += buf[idx + 2];
            }
            bgR /= 4; bgG /= 4; bgB /= 4;

            // Clean bg mask at full high resolution using BFS flood fill from outer border
            bool[,] isBg = new bool[w, h];
            Queue<int> q = new Queue<int>();
            Action<int, int, int> tryEnq = (x, y, th) =>
            {
                if (isBg[x, y]) return;
                int idx = y * stride + x * 4;
                int d = Math.Abs(buf[idx + 2] - bgR) + Math.Abs(buf[idx + 1] - bgG) + Math.Abs(buf[idx] - bgB);
                if (d <= th) { isBg[x, y] = true; q.Enqueue((y << 16) | x); }
            };
            for (int x = 0; x < w; x++) { tryEnq(x, 0, 44); tryEnq(x, h - 1, 44); }
            for (int y = 0; y < h; y++) { tryEnq(0, y, 44); tryEnq(w - 1, y, 44); }
            int[] d4x = { -1, 1, 0, 0 }, d4y = { 0, 0, -1, 1 };
            while (q.Count > 0)
            {
                int code = q.Dequeue();
                int cx = code & 0xFFFF, cy = code >> 16;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + d4x[k], ny = cy + d4y[k];
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h && !isBg[nx, ny])
                        tryEnq(nx, ny, 40);
                }
            }

            // Interior bg pockets (e.g. between arms/legs/spear) - fast scan on stride-2 grid then fill
            for (int y = 2; y < h - 2; y += 2)
                for (int x = 2; x < w - 2; x += 2)
                {
                    if (isBg[x, y]) continue;
                    int idx = y * stride + x * 4;
                    if (Math.Abs(buf[idx + 2] - bgR) + Math.Abs(buf[idx + 1] - bgG) + Math.Abs(buf[idx] - bgB) <= 20)
                    {
                        List<int> pkt = new List<int>();
                        Queue<int> pq = new Queue<int>();
                        pq.Enqueue((y << 16) | x);
                        isBg[x, y] = true;
                        while (pq.Count > 0 && pkt.Count < 45000)
                        {
                            int cur = pq.Dequeue(); pkt.Add(cur);
                            int cx = cur & 0xFFFF, cy = cur >> 16;
                            for (int k = 0; k < 4; k++)
                            {
                                int nx = cx + d4x[k], ny = cy + d4y[k];
                                if (nx >= 0 && nx < w && ny >= 0 && ny < h && !isBg[nx, ny])
                                {
                                    int ni = ny * stride + nx * 4;
                                    if (Math.Abs(buf[ni + 2] - bgR) + Math.Abs(buf[ni + 1] - bgG) + Math.Abs(buf[ni] - bgB) <= 26)
                                    { isBg[nx, ny] = true; pq.Enqueue((ny << 16) | nx); }
                                }
                            }
                        }
                        if (pkt.Count < 35)
                            foreach (int p in pkt) isBg[p & 0xFFFF, p >> 16] = false;
                    }
                }

            // Determine clean row split(s) and per-row column split(s)
            int[] rowBounds = new int[rows + 1];
            rowBounds[0] = 0; rowBounds[rows] = h;
            if (rows == 2)
            {
                int bestY = h / 2, minPx = int.MaxValue;
                for (int y = h / 2 - 48; y <= h / 2 + 48; y++)
                {
                    int cnt = 0;
                    for (int x = 0; x < w; x += 2) if (!isBg[x, y]) cnt++;
                    if (cnt < minPx) { minPx = cnt; bestY = y; }
                }
                rowBounds[1] = bestY;
            }

            List<Bitmap> outCells = new List<Bitmap>();
            for (int r = 0; r < rows; r++)
            {
                int y0 = rowBounds[r], y1 = rowBounds[r + 1];
                int[] colBounds = new int[cols + 1];
                colBounds[0] = 0; colBounds[cols] = w;
                if (cols == 2)
                {
                    int bestX = w / 2, minPx = int.MaxValue;
                    for (int x = w / 2 - 70; x <= w / 2 + 70; x++)
                    {
                        int cnt = 0;
                        for (int y = y0; y < y1; y += 2) if (!isBg[x, y]) cnt++;
                        if (cnt < minPx) { minPx = cnt; bestX = x; }
                    }
                    colBounds[1] = bestX;
                }

                for (int c = 0; c < cols; c++)
                {
                    int x0 = colBounds[c], x1 = colBounds[c + 1];
                    int minX = x1, maxX = x0, minY = y1, maxY = y0;
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                            if (!isBg[x, y])
                            {
                                if (x < minX) minX = x; if (x > maxX) maxX = x;
                                if (y < minY) minY = y; if (y > maxY) maxY = y;
                            }
                    int rw = Math.Max(1, maxX - minX + 1);
                    int rh = Math.Max(1, maxY - minY + 1);
                    Bitmap sp = new Bitmap(rw, rh, PixelFormat.Format32bppArgb);
                    BitmapData sbd = sp.LockBits(new Rectangle(0, 0, rw, rh), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    byte[] ob = new byte[sbd.Stride * rh];
                    for (int y = 0; y < rh; y++)
                        for (int x = 0; x < rw; x++)
                        {
                            if (isBg[minX + x, minY + y]) continue;
                            int si = (minY + y) * stride + (minX + x) * 4;
                            int di = y * sbd.Stride + x * 4;
                            ob[di] = buf[si]; ob[di + 1] = buf[si + 1]; ob[di + 2] = buf[si + 2]; ob[di + 3] = 255;
                        }
                    Marshal.Copy(ob, 0, sbd.Scan0, ob.Length);
                    sp.UnlockBits(sbd);
                    outCells.Add(sp);
                }
            }
            return outCells;
        }
    }

    private static void MeasureRawHeroGeometry(Bitmap sp, out int crestTopY, out int helmetBotY, out int helmetCenterX, out int bootBotY)
    {
        int w = sp.Width, h = sp.Height, stride;
        byte[] buf = LockPixels(sp, out stride);

        // 1. Boot bottom Y: lowest row with >= 4 non-fiery armored/dark pixels
        bootBotY = h - 1;
        int minBootPx = Math.Max(3, w / 45);
        for (int y = h - 1; y >= h / 2; y--)
        {
            int cnt = 0;
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4;
                if (buf[i + 3] == 0) continue;
                bool fiery = (buf[i + 2] > 190 && buf[i + 1] > 65 && buf[i] < 100);
                if (!fiery) cnt++;
            }
            if (cnt >= minBootPx) { bootBotY = y; break; }
        }

        // 2. Locate Helmet Center X first via upper-central cool silver-steel metal density (y in 8%..55% of bootBotY)
        //    (Using a 1D column histogram peak so horizontal spears/capes NEVER pull helmetCenterX off!)
        int yA = Math.Max(0, (int)(bootBotY * 0.08));
        int yB = Math.Min(h - 1, (int)(bootBotY * 0.56));
        double[] colScore = new double[w];
        for (int y = yA; y <= yB; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4;
                if (buf[i + 3] == 0) continue;
                int r = buf[i + 2], g = buf[i + 1], b = buf[i];
                int sat = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                int lum = (r + g + b) / 3;
                if (sat < 34 && lum >= 80 && lum <= 235)
                {
                    double wt = (y < bootBotY * 0.36) ? 2.2 : 1.0;
                    colScore[x] += wt;
                }
            }
        // Smooth column score with window ~8% of width to find the exact steel torso/helmet spine!
        int win = Math.Max(4, w / 16);
        int bestX = w / 2; double bestSum = -1;
        for (int x = win; x < w - win; x++)
        {
            double s = 0;
            for (int dx = -win; dx <= win; dx++) s += colScore[x + dx];
            if (s > bestSum) { bestSum = s; bestX = x; }
        }
        helmetCenterX = bestX;

        // 3. Within a tight vertical corridor around helmetCenterX (+/- 11% of bootBotY),
        //    locate exact TOP of crimson helmet plume (crestTopY) and BOTTOM of silver helmet visor (helmetBotY)!
        int corrHalf = Math.Max(6, (int)(bootBotY * 0.11));
        int lx = Math.Max(0, helmetCenterX - corrHalf);
        int rx = Math.Min(w - 1, helmetCenterX + corrHalf);

        // Scan downward from top of hero corridor to find crimson crest plume (pure deep red: R>95, G<55, B<65)
        crestTopY = -1;
        int crestEndY = -1;
        for (int y = 0; y < (int)(bootBotY * 0.45); y++)
        {
            int redCnt = 0;
            for (int x = lx; x <= rx; x++)
            {
                int i = y * stride + x * 4;
                if (buf[i + 3] == 0) continue;
                int r = buf[i + 2], g = buf[i + 1], b = buf[i];
                if (r > 95 && g < 58 && b < 68 && r > g * 2) redCnt++;
            }
            if (redCnt >= Math.Max(2, corrHalf / 5))
            {
                if (crestTopY == -1) crestTopY = y;
                crestEndY = y;
            }
            else if (crestTopY != -1 && y > crestTopY + Math.Max(4, (int)(bootBotY * 0.05)))
            {
                break; // end of plume, entering silver helmet dome!
            }
        }
        if (crestTopY == -1) crestTopY = (int)(bootBotY * 0.04);

        // Below crestEndY, scan downward through silver helmet dome until we hit the crimson neck collar (or neck shadow gap)!
        int searchStart = Math.Max(crestTopY + Math.Max(4, (int)(bootBotY * 0.08)), crestEndY + 1);
        helmetBotY = crestTopY + (int)(bootBotY * 0.24);
        bool sawSilverDome = false;
        for (int y = searchStart; y < Math.Min(h - 1, crestTopY + (int)(bootBotY * 0.36)); y++)
        {
            int silCnt = 0, redCollarCnt = 0;
            for (int x = lx; x <= rx; x++)
            {
                int i = y * stride + x * 4;
                if (buf[i + 3] == 0) continue;
                int r = buf[i + 2], g = buf[i + 1], b = buf[i];
                int sat = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                int lum = (r + g + b) / 3;
                if (sat < 35 && lum >= 90 && lum <= 240) silCnt++;
                if (r > 90 && g < 55 && b < 62 && r > g * 2) redCollarCnt++;
            }
            if (silCnt >= Math.Max(2, corrHalf / 5)) sawSilverDome = true;
            if (sawSilverDome && redCollarCnt >= Math.Max(2, corrHalf / 4))
            {
                helmetBotY = y;
                break;
            }
        }
    }

    private static Bitmap CropBitmap(Bitmap src, int x, int y, int w, int h)
    {
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(src, new Rectangle(0, 0, w, h), new Rectangle(x, y, w, h), GraphicsUnit.Pixel);
        }
        return b;
    }

    private static void MatchHelmetTemplateMultiScale(
        Bitmap target, Bitmap tmpl, double minScale, double maxScale, double stepScale,
        out double bestScale, out int bestCenterX, out int bestCenterY, out double bestScore)
    {
        // Downscale both target & template by 2x into fast feature maps (lum + deepCrimson - fieryOrange)
        // for super-fast, smear-immune normalized cross-correlation!
        int tw = target.Width / 2, th = target.Height / 2;
        int tStride;
        byte[] tBuf = LockPixels(target, out tStride);
        float[,] tLum = new float[tw, th];
        float[,] tRed = new float[tw, th];
        bool[,]  tMask = new bool[tw, th];

        for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                int i = (y * 2) * tStride + (x * 2) * 4;
                if (tBuf[i + 3] < 128) continue;
                int r = tBuf[i + 2], g = tBuf[i + 1], b = tBuf[i];
                // Ignore bright fiery orange/yellow smear pixels so flames NEVER interfere with helmet match!
                if (r > 205 && g > 75 && b < 110) continue;
                tMask[x, y] = true;
                tLum[x, y] = (r * 0.299f + g * 0.587f + b * 0.114f) / 255f;
                tRed[x, y] = (r > 95 && r > g * 2 && b < 70) ? 1.0f : 0.0f;
            }

        int mStride;
        byte[] mBuf = LockPixels(tmpl, out mStride);
        int mw0 = tmpl.Width, mh0 = tmpl.Height;

        // Pre-sample a compact grid of template feature points (16x16 grid across template)
        const int G = 14;
        float[] fx = new float[G * G], fy = new float[G * G], fLum = new float[G * G], fRed = new float[G * G];
        int fCount = 0;
        double meanLum = 0, meanRed = 0;
        for (int gy = 0; gy < G; gy++)
            for (int gx = 0; gx < G; gx++)
            {
                int sx = (int)((gx + 0.5) * mw0 / G);
                int sy = (int)((gy + 0.5) * mh0 / G);
                int i = sy * mStride + sx * 4;
                if (mBuf[i + 3] < 128) continue;
                int r = mBuf[i + 2], g = mBuf[i + 1], b = mBuf[i];
                float lum = (r * 0.299f + g * 0.587f + b * 0.114f) / 255f;
                float red = (r > 95 && r > g * 2 && b < 70) ? 1.0f : 0.0f;
                fx[fCount] = (sx - mw0 * 0.5f) * 0.5f; // in 2x-downscaled coords
                fy[fCount] = (sy - mh0 * 0.5f) * 0.5f;
                fLum[fCount] = lum;
                fRed[fCount] = red;
                meanLum += lum; meanRed += red;
                fCount++;
            }
        meanLum /= Math.Max(1, fCount);
        meanRed /= Math.Max(1, fCount);
        double varLum = 1e-6, varRed = 1e-6;
        for (int k = 0; k < fCount; k++)
        {
            fLum[k] -= (float)meanLum; varLum += fLum[k] * fLum[k];
            fRed[k] -= (float)meanRed; varRed += fRed[k] * fRed[k];
        }
        double invStdLum = 1.0 / Math.Sqrt(varLum);
        double invStdRed = 1.0 / Math.Sqrt(varRed);

        // Search upper 58% of target frame across scales (coarse stride 2 -> refine around peak!)
        bestScale = 1.0; bestCenterX = target.Width / 2; bestCenterY = target.Height / 4; bestScore = -1e9;
        int yMax = Math.Min(th - 6, (int)(th * 0.58));

        for (double s = minScale; s <= maxScale + 1e-6; s += stepScale)
        {
            int marginX = Math.Max(6, (int)(mw0 * 0.22 * s));
            int marginY = Math.Max(6, (int)(mh0 * 0.22 * s));
            for (int cy = marginY; cy <= yMax; cy += 2)
            {
                for (int cx = marginX; cx < tw - marginX; cx += 2)
                {
                    // Quick reject: helmet center area must be opaque
                    if (!tMask[cx, cy]) continue;
                    double dotL = 0, dotR = 0, sumL = 0, sumL2 = 0, sumR = 0, sumR2 = 0;
                    int valid = 0;
                    for (int k = 0; k < fCount; k++)
                    {
                        int px = cx + (int)Math.Round(fx[k] * s);
                        int py = cy + (int)Math.Round(fy[k] * s);
                        if (px < 0 || px >= tw || py < 0 || py >= th) continue;
                        if (tMask[px, py]) valid++;
                        float tl = tMask[px, py] ? tLum[px, py] : 0f;
                        float tr = tMask[px, py] ? tRed[px, py] : 0f;
                        dotL += tl * fLum[k];
                        dotR += tr * fRed[k];
                        sumL += tl; sumL2 += tl * tl;
                        sumR += tr; sumR2 += tr * tr;
                    }
                    if (valid < fCount * 0.72) continue;
                    double tVarL = Math.Max(1e-5, sumL2 - (sumL * sumL) / fCount);
                    double tVarR = Math.Max(1e-5, sumR2 - (sumR * sumR) / fCount);
                    double nccL = (dotL * invStdLum) / Math.Sqrt(tVarL);
                    double nccR = (dotR * invStdRed) / Math.Sqrt(tVarR);
                    double score = nccL * 0.65 + nccR * 0.35;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestScale = s;
                        bestCenterX = cx * 2;
                        bestCenterY = cy * 2;
                    }
                }
            }
        }
    }

    private static Bitmap BuildThrustScaleAuditStrip(List<Bitmap> aligned, int groundY, int cellW, int cellH)
    {
        // Side-by-side ruler comparison of Thrust 1 (F01,F04,F05,F06,F07,F08) and Thrust 3 (F19,F20,F21,F22,F23,F30)
        int[] indices = { 0, 3, 4, 5, 6, 7, 18, 19, 20, 21, 22, 29 };
        string[] tags = { "F01 Idle", "F04 Coil", "F05 Launch", "F06 THRUST 1", "F07 Follow", "F08 Pullback",
                          "F19 Pull", "F20 Glint", "F21 Ignite", "F22 THRUST 3", "F23 Shock", "F30 Idle" };
        int scale = 2, cols = 6, rows = 2;
        int bw = cellW * scale, bh = cellH * scale, pad = 10, hdr = 44, lbl = 20;
        int W = pad * (cols + 1) + bw * cols;
        int H = hdr + pad * (rows + 1) + (bh + lbl) * rows;

        Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.Clear(Color.FromArgb(255, 0x16, 0x18, 0x22));
            Font fH = new Font("Segoe UI", 14, FontStyle.Bold);
            Font fL = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
            Brush bR = new SolidBrush(Color.FromArgb(255, 0xFF, 0x52, 0x58));
            Pen pG = new Pen(Color.FromArgb(140, 0x4C, 0xD9, 0x64), 1);
            Pen pY = new Pen(Color.FromArgb(100, 0xFF, 0xCC, 0x44), 1);
            Pen pBox = new Pen(Color.FromArgb(255, 0x3A, 0x42, 0x58), 1);

            g.DrawString("THRUST SCALE AUDIT (F01/F04-F08 & F19-F23/F30) — HORIZONTAL 20px HELMET & GROUND RULERS", fH, bC, 16, 10);
            for (int k = 0; k < indices.Length; k++)
            {
                int col = k % cols, row = k / cols;
                int x = pad + col * (bw + pad);
                int y = hdr + pad + row * (bh + lbl + pad);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x22, 0x26, 0x33)), x, y, bw, bh);
                // Rulers every 20 native px above groundY
                g.DrawLine(pG, x, y + groundY * scale, x + bw, y + groundY * scale);
                for (int dy = 20; dy <= 120; dy += 20)
                    g.DrawLine(pY, x, y + (groundY - dy) * scale, x + bw, y + (groundY - dy) * scale);
                g.DrawImage(aligned[indices[k]], new Rectangle(x, y, bw, bh));
                g.DrawRectangle(pBox, x, y, bw, bh);
                bool hi = (indices[k] == 5 || indices[k] == 21);
                g.DrawString(tags[k], fL, hi ? bR : bC, x + 4, y + bh + 2);
            }
        }
        return b;
    }

    private static Bitmap DownsampleToNativePixelGridWithOffsets(Bitmap hiRes, double pitch, out int trimOffX, out int trimOffY)
    {
        int w = hiRes.Width, h = hiRes.Height, stride;
        byte[] buf = LockPixels(hiRes, out stride);

        // Optimize sub-pixel phase (ox, oy) at this exact frame pitch for razor-sharp 1px outlines
        double pOx = 0, pOy = 0, bestX = -1, bestY = -1;
        for (double ox = 0; ox < pitch; ox += 0.25)
        {
            double s = 0; int cnt = 0;
            for (double gx = ox + 1; gx < w - 2; gx += pitch)
            {
                int ix = (int)Math.Round(gx);
                for (int y = 2; y < h - 2; y += 6)
                {
                    int i1 = y * stride + ix * 4, i2 = y * stride + (ix + 1) * 4;
                    s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]) + Math.Abs(buf[i1 + 3] - buf[i2 + 3]);
                    cnt++;
                }
            }
            if (s / Math.Max(1, cnt) > bestX) { bestX = s / Math.Max(1, cnt); pOx = ox; }
        }
        for (double oy = 0; oy < pitch; oy += 0.25)
        {
            double s = 0; int cnt = 0;
            for (double gy = oy + 1; gy < h - 2; gy += pitch)
            {
                int iy = (int)Math.Round(gy);
                for (int x = 2; x < w - 2; x += 6)
                {
                    int i1 = iy * stride + x * 4, i2 = (iy + 1) * stride + x * 4;
                    s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]) + Math.Abs(buf[i1 + 3] - buf[i2 + 3]);
                    cnt++;
                }
            }
            if (s / Math.Max(1, cnt) > bestY) { bestY = s / Math.Max(1, cnt); pOy = oy; }
        }

        int nw = Math.Max(1, (int)Math.Ceiling((w - pOx) / pitch));
        int nh = Math.Max(1, (int)Math.Ceiling((h - pOy) / pitch));
        Bitmap outB = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);
        for (int gy = 0; gy < nh; gy++)
        {
            int cy = (int)Math.Round(pOy + (gy + 0.5) * pitch);
            if (cy < 0 || cy >= h) continue;
            for (int gx = 0; gx < nw; gx++)
            {
                int cx = (int)Math.Round(pOx + (gx + 0.5) * pitch);
                if (cx < 0 || cx >= w) continue;
                int idx = cy * stride + cx * 4;
                if (buf[idx + 3] < 128) continue;
                Color c = Color.FromArgb(255, buf[idx + 2], buf[idx + 1], buf[idx]);
                outB.SetPixel(gx, gy, c);
            }
        }

        List<Point> kill = new List<Point>();
        for (int y = 1; y < nh - 1; y++)
            for (int x = 1; x < nw - 1; x++)
            {
                Color c = outB.GetPixel(x, y);
                if (c.A == 0) continue;
                bool edge = outB.GetPixel(x - 1, y).A == 0 || outB.GetPixel(x + 1, y).A == 0 ||
                            outB.GetPixel(x, y - 1).A == 0 || outB.GetPixel(x, y + 1).A == 0;
                if (!edge) continue;
                int distBg = Math.Abs(c.R - 59) + Math.Abs(c.G - 63) + Math.Abs(c.B - 73);
                int sat = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                if (distBg < 44 && sat < 20 && c.R > 36) kill.Add(new Point(x, y));
            }
        foreach (Point p in kill) outB.SetPixel(p.X, p.Y, Color.FromArgb(0, 0, 0, 0));

        int minX = nw, maxX = 0, minY = nh, maxY = 0;
        for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
                if (outB.GetPixel(x, y).A > 0)
                { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
        if (maxX < minX) { trimOffX = 0; trimOffY = 0; return outB; }
        trimOffX = minX; trimOffY = minY;
        int tw = maxX - minX + 1, th = maxY - minY + 1;
        Bitmap trimmed = new Bitmap(tw, th, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(trimmed))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(outB, new Rectangle(0, 0, tw, th), new Rectangle(minX, minY, tw, th), GraphicsUnit.Pixel);
        }
        outB.Dispose();
        return trimmed;
    }

    private static Bitmap StraightenAndExtendVerticalSpear(Bitmap hero, int extraShaftPx)
    {
        int w = hero.Width, h = hero.Height;
        int gauntletTop = (int)(h * 0.42), gauntletBot = (int)(h * 0.50);
        for (int y = (int)(h * 0.34); y <= (int)(h * 0.58); y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            {
                if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; }
                else if (rx != -1) break;
            }
            if (rx != -1 && (rx - lx) > 7) { if (y < gauntletTop) gauntletTop = y; gauntletBot = y; }
        }
        int cutY = Math.Max(4, gauntletTop - 4);
        int shRx = -1, shLx = -1;
        for (int x = w - 1; x >= (int)(w * 0.70); x--)
        {
            if (hero.GetPixel(x, cutY).A > 0) { if (shRx == -1) shRx = x; shLx = x; }
            else if (shRx != -1) break;
        }
        if (shRx == -1 || (shRx - shLx) > 7) return hero;

        double targetCenter = (shLx + shRx) * 0.5;
        for (int y = gauntletBot + 1; y < h; y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            {
                if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; }
                else if (rx != -1) break;
            }
            if (rx == -1 || (rx - lx) > 6 || (lx > 0 && hero.GetPixel(lx - 1, y).A > 0)) continue;
            int shift = (int)Math.Round(targetCenter - (lx + rx) * 0.5);
            if (shift == 0) continue;
            int span = rx - lx + 1;
            Color[] row = new Color[span];
            for (int i = 0; i < span; i++) { row[i] = hero.GetPixel(lx + i, y); hero.SetPixel(lx + i, y, Color.FromArgb(0, 0, 0, 0)); }
            for (int i = 0; i < span; i++) { int nx = lx + i + shift; if (nx >= 0 && nx < w) hero.SetPixel(nx, y, row[i]); }
        }

        int spearRegionMinX = Math.Max(0, shLx - 6);
        Bitmap tall = new Bitmap(w, h + extraShaftPx, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tall.SetPixel(x, y + extraShaftPx, hero.GetPixel(x, y));

        for (int y = 0; y <= cutY; y++)
            for (int x = spearRegionMinX; x < w; x++)
            {
                Color c = hero.GetPixel(x, y);
                if (c.A > 0)
                {
                    tall.SetPixel(x, y + extraShaftPx, Color.FromArgb(0, 0, 0, 0));
                    tall.SetPixel(x, y, c);
                }
            }
        Color[] shaftSlice = new Color[shRx - shLx + 1];
        for (int i = 0; i < shaftSlice.Length; i++) shaftSlice[i] = hero.GetPixel(shLx + i, cutY);
        for (int y = cutY + 1; y <= cutY + extraShaftPx; y++)
            for (int i = 0; i < shaftSlice.Length; i++)
                tall.SetPixel(shLx + i, y, shaftSlice[i]);

        hero.Dispose();
        return tall;
    }

    private static Bitmap GenerateNormalMap(Bitmap src, float strength)
    {
        int w = src.Width, h = src.Height, stride;
        byte[] buf = LockPixels(src, out stride);
        float[,] height = new float[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int idx = y * stride + x * 4;
                if (buf[idx + 3] == 0) continue;
                int minEdge = 3;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h || buf[ny * stride + nx * 4 + 3] == 0)
                        { int d = Math.Abs(dx) + Math.Abs(dy); if (d < minEdge) minEdge = d; }
                    }
                float lum = (buf[idx + 2] * 0.299f + buf[idx + 1] * 0.587f + buf[idx] * 0.114f) / 255f;
                height[x, y] = (minEdge / 3.0f) * 0.65f + lum * 0.35f;
            }
        Bitmap norm = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        BitmapData nbd = norm.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        byte[] outBuf = new byte[nbd.Stride * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int si = y * stride + x * 4, di = y * nbd.Stride + x * 4;
                if (buf[si + 3] == 0) { outBuf[di] = 255; outBuf[di + 1] = 128; outBuf[di + 2] = 128; outBuf[di + 3] = 0; continue; }
                float hL = x > 0 ? height[x - 1, y] : 0f;
                float hR = x < w - 1 ? height[x + 1, y] : 0f;
                float hU = y > 0 ? height[x, y - 1] : 0f;
                float hD = y < h - 1 ? height[x, y + 1] : 0f;
                float nx = (hL - hR) * strength, ny = (hD - hU) * strength, nz = 1.0f;
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                outBuf[di + 2] = ClampByte((int)Math.Round(((nx / len) * 0.5f + 0.5f) * 255f));
                outBuf[di + 1] = ClampByte((int)Math.Round(((ny / len) * 0.5f + 0.5f) * 255f));
                outBuf[di + 0] = ClampByte((int)Math.Round(((nz / len) * 0.5f + 0.5f) * 255f));
                outBuf[di + 3] = 255;
            }
        Marshal.Copy(outBuf, 0, nbd.Scan0, outBuf.Length);
        norm.UnlockBits(nbd);
        return norm;
    }

    private static byte ClampByte(int v) { return (byte)(v < 0 ? 0 : (v > 255 ? 255 : v)); }

    private static Bitmap BuildContactSheet30(List<Bitmap> frames, string[] labels, int groundY, int cellW, int cellH)
    {
        // 5 cols x 6 rows at exact 2x NearestNeighbor!
        int scale = 2;
        int cols = 5, rows = 6;
        int boxW = cellW * scale;
        int boxH = cellH * scale;
        int pad = 12, hdrH = 66, labelH = 22;
        int W = pad * (cols + 1) + boxW * cols;
        int H = hdrH + pad * (rows + 1) + (boxH + labelH) * rows;

        Bitmap sheet = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode   = PixelOffsetMode.Half;
            g.SmoothingMode     = SmoothingMode.None;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(255, 0x14, 0x16, 0x1E));

            Font fTitle = new Font("Segoe UI", 18, FontStyle.Bold);
            Font fSub   = new Font("Segoe UI", 10, FontStyle.Regular);
            Font fLbl   = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            Brush bCream = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
            Brush bMuted = new SolidBrush(Color.FromArgb(255, 0x9B, 0xA3, 0xB8));
            Brush bRed   = new SolidBrush(Color.FromArgb(255, 0xE4, 0x46, 0x4E));
            Pen pBorder  = new Pen(Color.FromArgb(255, 0x35, 0x3C, 0x50), 1);
            Pen pActive  = new Pen(Color.FromArgb(255, 0xD8, 0x36, 0x3E), 2);
            Pen pGround  = new Pen(Color.FromArgb(110, 0xD9, 0x6A, 0x56), 1);

            g.DrawString("TRADITIONAL 30-FRAME SPRITE SHEET — SCALE-LOCKED 6.5-HEAD HERO & ZERO-REVERSAL 1.8× WAR SPEAR", fTitle, bCream, 20, 14);
            g.DrawString(string.Format("Cell: {0}×{1} Native Transparent PNG (2× Integer) · Per-Frame Helmet Scale Normalization · Monotonic Clockwise Swing · 3.25s Pace", cellW, cellH), fSub, bMuted, 20, 44);

            for (int i = 0; i < 30; i++)
            {
                int col = i % cols, row = i / cols;
                int x = pad + col * (boxW + pad);
                int y = hdrH + pad + row * (boxH + labelH + pad);
                bool isActive = (i == 5 || i == 13 || i == 21);

                using (Brush b1 = new SolidBrush(Color.FromArgb(255, 0x24, 0x28, 0x34)))
                using (Brush b2 = new SolidBrush(Color.FromArgb(255, 0x1E, 0x22, 0x2C)))
                {
                    for (int cy = 0; cy < boxH; cy += 16)
                        for (int cx = 0; cx < boxW; cx += 16)
                            g.FillRectangle(((cx / 16 + cy / 16) % 2 == 0) ? b1 : b2, x + cx, y + cy, Math.Min(16, boxW - cx), Math.Min(16, boxH - cy));
                }

                int gyLine = y + groundY * scale;
                g.DrawLine(pGround, x, gyLine, x + boxW, gyLine);
                g.DrawImage(frames[i], new Rectangle(x, y, boxW, boxH));
                g.DrawRectangle(isActive ? pActive : pBorder, x, y, boxW, boxH);
                g.DrawString(labels[i], fLbl, isActive ? bRed : bCream, x + 4, y + boxH + 3);
            }
        }
        return sheet;
    }

    private static Bitmap RenderStudioGifFrame(Bitmap frame, int frameNum, int groundY)
    {
        int scale = 3;
        int w = frame.Width * scale, h = frame.Height * scale;
        Bitmap outB = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(outB))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode   = PixelOffsetMode.Half;
            g.Clear(Color.FromArgb(255, 0x1E, 0x22, 0x2D));

            int gy = groundY * scale;
            using (Brush fl = new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)))
                g.FillRectangle(fl, 0, gy, w, h - gy);
            using (Pen top = new Pen(Color.FromArgb(255, 0x58, 0x4E, 0x52), 3))
                g.DrawLine(top, 0, gy, w, gy);
            using (Brush sh = new SolidBrush(Color.FromArgb(120, 0x0B, 0x0C, 0x10)))
                g.FillEllipse(sh, (int)(w * 0.24), gy - 8, 176, 16);

            g.DrawImage(frame, new Rectangle(0, 0, w, h));

            using (Font f = new Font("Consolas", 11f, FontStyle.Bold))
            using (Brush b = new SolidBrush(Color.FromArgb(255, 0xE6, 0xDC, 0xC6)))
                g.DrawString(string.Format("SCALE-LOCKED 30F WAR SPEAR  [{0:D2}/30]  3.25s", frameNum), f, b, 12, 10);
        }
        return outB;
    }

    private static Bitmap RenderIngameTwilightGifFrame(Bitmap frame, int idx, int groundY, int cellW, int cellH)
    {
        int nw = Math.Max(236, cellW + 30);
        int nh = Math.Max(172, cellH + 38);
        int floorY = nh - 42;
        int waterY = floorY + 9;
        Bitmap s = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);

        for (int y = 0; y < waterY; y++)
        {
            double t = y / (double)waterY;
            Color c = t < 0.25 ? Color.FromArgb(255, 0x28, 0x30, 0x58)
                    : (t < 0.52 ? Color.FromArgb(255, 0x50, 0x44, 0x6A)
                    : (t < 0.78 ? Color.FromArgb(255, 0x82, 0x5A, 0x72)
                    : Color.FromArgb(255, 0xD9, 0x6A, 0x56)));
            for (int x = 0; x < nw; x++) s.SetPixel(x, y, c);
        }

        Color bg3 = Color.FromArgb(255, 0x4E, 0x3C, 0x54);
        Color bg2 = Color.FromArgb(255, 0x32, 0x26, 0x36);
        for (int x = 0; x < nw; x++)
        {
            int h3 = (int)(waterY - 52 - Math.Sin(x * 0.024) * 16 - Math.Cos(x * 0.052) * 6);
            for (int y = Math.Max(0, h3); y < waterY; y++) s.SetPixel(x, y, bg3);
            int h2 = (int)(waterY - 30 - Math.Sin(x * 0.04 + 1.2) * 8);
            for (int y = Math.Max(0, h2); y < waterY; y++) s.SetPixel(x, y, bg2);
        }

        Color stTop = Color.FromArgb(255, 0x6E, 0x60, 0x5B);
        Color stMid = Color.FromArgb(255, 0x47, 0x3D, 0x40);
        Color stDk  = Color.FromArgb(255, 0x24, 0x1E, 0x24);
        for (int x = 0; x < nw; x++)
            for (int y = floorY; y < waterY; y++)
                s.SetPixel(x, y, (y <= floorY + 1) ? stTop : ((y < waterY - 3 && ((x / 12 + y / 4) % 2 == 0)) ? stMid : stDk));

        using (Graphics g = Graphics.FromImage(s))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(frame, 14, floorY - groundY);
        }

        double phase = idx * 0.45;
        for (int y = waterY; y < nh; y++)
        {
            int depth = y - waterY;
            int srcY = waterY - 1 - (int)(depth * 1.9);
            int waveShift = (int)Math.Round(Math.Sin(depth * 0.52 + phase) * (0.7 + depth * 0.055));
            for (int x = 0; x < nw; x++)
            {
                int sx = Math.Max(0, Math.Min(nw - 1, x + waveShift));
                Color refl = (srcY >= 0 && srcY < waterY) ? s.GetPixel(sx, srcY) : Color.FromArgb(255, 0x28, 0x30, 0x58);
                int r = (int)(refl.R * 0.60 + 0x16 * 0.40);
                int gr = (int)(refl.G * 0.54 + 0x15 * 0.46);
                int bl = (int)(refl.B * 0.65 + 0x28 * 0.35);
                if (depth > 1 && (((x + idx * 3) * 11 + y * 17) % 131 == 0))
                { r = 0xE6; gr = 0x9C; bl = 0x82; }
                s.SetPixel(x, y, Color.FromArgb(255, r, gr, bl));
            }
        }

        int scale = 3;
        Bitmap scaled = new Bitmap(nw * scale, nh * scale, PixelFormat.Format32bppArgb);
        using (Graphics sg = Graphics.FromImage(scaled))
        {
            sg.InterpolationMode = InterpolationMode.NearestNeighbor;
            sg.PixelOffsetMode   = PixelOffsetMode.Half;
            sg.DrawImage(s, new Rectangle(0, 0, nw * scale, nh * scale));
        }
        s.Dispose();
        return scaled;
    }

    private static void SaveAnimatedGif(List<Bitmap> frames, int[] delaysCs, string outputPath)
    {
        GifBitmapEncoder enc = new GifBitmapEncoder();
        foreach (Bitmap bmp in frames)
        {
            IntPtr hBmp = bmp.GetHbitmap();
            try
            {
                BitmapSource src = Imaging.CreateBitmapSourceFromHBitmap(
                    hBmp, IntPtr.Zero, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                enc.Frames.Add(BitmapFrame.Create(src));
            }
            finally { DeleteObject(hBmp); }
        }
        byte[] raw;
        using (MemoryStream ms = new MemoryStream()) { enc.Save(ms); raw = ms.ToArray(); }
        File.WriteAllBytes(outputPath, PatchGifLoopAndDelays(raw, delaysCs));
    }

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    private static byte[] PatchGifLoopAndDelays(byte[] src, int[] delaysCs)
    {
        using (MemoryStream outMs = new MemoryStream())
        {
            int pos = 0;
            outMs.Write(src, 0, 13);
            byte packed = src[10];
            pos = 13;
            if ((packed & 0x80) != 0)
            {
                int gctSize = 3 * (1 << ((packed & 0x07) + 1));
                outMs.Write(src, pos, gctSize);
                pos += gctSize;
            }
            byte[] netscape = new byte[]
            {
                0x21, 0xFF, 0x0B,
                (byte)'N',(byte)'E',(byte)'T',(byte)'S',(byte)'C',(byte)'A',(byte)'P',(byte)'E',(byte)'2',(byte)'.',(byte)'0',
                0x03, 0x01, 0x00, 0x00, 0x00
            };
            outMs.Write(netscape, 0, netscape.Length);

            int frameIdx = 0;
            while (pos < src.Length)
            {
                byte intro = src[pos];
                if (intro == 0x3B) { outMs.WriteByte(0x3B); break; }
                else if (intro == 0x21)
                {
                    byte label = src[pos + 1];
                    int start = pos; pos += 2;
                    while (pos < src.Length) { int sz = src[pos++]; if (sz == 0) break; pos += sz; }
                    if (label != 0xF9 && label != 0xFF) outMs.Write(src, start, pos - start);
                }
                else if (intro == 0x2C)
                {
                    int delay = (frameIdx < delaysCs.Length) ? delaysCs[frameIdx] : 10;
                    byte[] gce = new byte[] { 0x21, 0xF9, 0x04, 0x04, (byte)(delay & 0xFF), (byte)((delay >> 8) & 0xFF), 0x00, 0x00 };
                    outMs.Write(gce, 0, gce.Length);
                    frameIdx++;

                    int start = pos;
                    byte imgPacked = src[pos + 9];
                    pos += 10;
                    if ((imgPacked & 0x80) != 0) pos += 3 * (1 << ((imgPacked & 0x07) + 1));
                    pos += 1;
                    while (pos < src.Length) { int sz = src[pos++]; if (sz == 0) break; pos += sz; }
                    outMs.Write(src, start, pos - start);
                }
                else pos++;
            }
            return outMs.ToArray();
        }
    }
}
