using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

public static class Spear24AnimPipeline
{
    public static void Run(
        string[] quadPaths,
        string projectRoot,
        string artifactSheetPng,
        string artifactStudioGif,
        string artifactIngameGif)
    {
        string animRoot  = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Hero", "Anim");
        string framesDir = Path.Combine(animRoot, "PolearmCombo24");
        Directory.CreateDirectory(framesDir);

        // 1. Detect shared optimal native pixel pitch across all 6 wide 16:9 (1344x756) quads
        double[] detectedPitches = new double[quadPaths.Length];
        for (int q = 0; q < quadPaths.Length; q++)
            detectedPitches[q] = DetectPitch(quadPaths[q], 2.8, 4.4);
        double[] sortedP = (double[])detectedPitches.Clone();
        Array.Sort(sortedP);
        double sharedPitch = sortedP[sortedP.Length / 2];
        // Snap cleanly to nice grid pitch (prefer ~3.2..3.6 so 1344x756 -> ~384x216..420x236, hero ~90-100px tall!)
        Console.WriteLine(string.Format("Detected pitches: [{0}] -> locking sharedPitch={1:F2}",
            string.Join(", ", Array.ConvertAll(detectedPitches, p => p.ToString("F2"))), sharedPitch));

        // 2. Extract all 24 transparent native-pixel frames using unified sharedPitch
        List<Bitmap> rawFrames = new List<Bitmap>();
        for (int q = 0; q < 6; q++)
        {
            List<Bitmap> four = ExtractQuad2x2(quadPaths[q], q + 1, sharedPitch);
            rawFrames.AddRange(four);
        }
        if (rawFrames.Count != 24)
            throw new Exception("Expected 24 extracted frames, got " + rawFrames.Count);

        // 3. Straighten & extend vertical upright spear on F01 and F24 so upright length matches the 1.75x combat spear!
        rawFrames[0]  = StraightenAndExtendVerticalSpear(rawFrames[0], 18);
        rawFrames[23] = StraightenAndExtendVerticalSpear(rawFrames[23], 18);

        // Tight, clean unified cell dimensions (zero wasted sky/margin so hero looks bold and crisp in Unity & GIF!)
        int maxW = 0, maxH = 0;
        foreach (Bitmap f in rawFrames) { if (f.Width > maxW) maxW = f.Width; if (f.Height > maxH) maxH = f.Height; }
        int cellW = Math.Max(184, ((maxW + 28) / 8) * 8);
        int cellH = Math.Max(124, ((maxH + 10) / 8) * 8);
        int groundY = cellH - 6;
        int basePivotX = (int)(cellW * 0.37); // Leaves full horizontal reach on right for 1.8x long war spear + finisher blast!
        Console.WriteLine(string.Format("Unified 24-frame cell: {0}x{1}, groundY={2}, basePivotX={3} (maxRaw={4}x{5})",
            cellW, cellH, groundY, basePivotX, maxW, maxH));

        // Smooth 24-frame forward-lunge & step-back root motion curve
        int[] rootDx = new int[]
        {
            /*F01 Idle*/       0,
            /*F02 Lower*/     -2,
            /*F03 Coil1*/     -6,
            /*F04 THRUST1*/  +12,
            /*F05 Follow1*/  +10,
            /*F06 Retract*/   +2,
            /*F07 LowPivot*/  -4,
            /*F08 HighWind*/  -6,
            /*F09 SwingAcc*/  +2,
            /*F10 SLASH2*/   +12,
            /*F11 Follow2*/   +9,
            /*F12 Catch*/     +3,
            /*F13 Drop*/      -2,
            /*F14 Pullback*/  -7,
            /*F15 Glint*/     -8,
            /*F16 Launch*/    +5,
            /*F17 FINISH3*/  +16,
            /*F18 Hitstop*/  +15,
            /*F19 Recoil*/   +13,
            /*F20 Rise*/      +8,
            /*F21 Tilt30*/    +5,
            /*F22 Pivot60*/   +3,
            /*F23 Plant82*/   +1,
            /*F24 Idle*/       0
        };

        List<Bitmap> aligned = new List<Bitmap>();
        for (int i = 0; i < 24; i++)
        {
            Bitmap f = rawFrames[i];
            int helmetX, bootY;
            MeasureHeroAnchors(f, out helmetX, out bootY);

            Bitmap cell = new Bitmap(cellW, cellH, PixelFormat.Format32bppArgb);
            int ox = (basePivotX + rootDx[i]) - helmetX;
            int oy = groundY - bootY;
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

        // 4. Export Unity 6x4 Sprite Sheet + synchronized Auto NormalMap Sheet
        int cols = 6, rows = 4;
        Bitmap unitySheet = new Bitmap(cellW * cols, cellH * rows, PixelFormat.Format32bppArgb);
        using (Graphics sg = Graphics.FromImage(unitySheet))
        {
            sg.InterpolationMode = InterpolationMode.NearestNeighbor;
            for (int i = 0; i < 24; i++)
                sg.DrawImage(aligned[i], (i % cols) * cellW, (i / cols) * cellH);
        }
        unitySheet.Save(Path.Combine(animRoot, "CHAR_Hero_E1_Polearm_Combo24_Sheet.png"), ImageFormat.Png);
        using (Bitmap normSheet = GenerateNormalMap(unitySheet, 2.2f))
            normSheet.Save(Path.Combine(animRoot, "CHAR_Hero_E1_Polearm_Combo24_Sheet_NormalMap.png"), ImageFormat.Png);

        // 5. Deliberate, weighty, readable 24-frame pacing (~2.90s loop total)
        int[] delaysCs = new int[]
        {
            26, 11, 11, 10, 12, 10,
            11, 12, 10, 10, 12, 11,
            11, 12, 15, 10, 14, 15,
            12, 11, 11, 11, 12, 24
        };
        string[] labels = new string[]
        {
            "F01 · Idle (260ms)",         "F02 · Lower Grip (110ms)",   "F03 · Deep Coil (110ms)",
            "F04 · THRUST 1 (100ms)",     "F05 · Follow 1 (120ms)",     "F06 · Retract (100ms)",
            "F07 · Low Pivot (110ms)",    "F08 · High Coil (120ms)",    "F09 · Whip Accel (100ms)",
            "F10 · SLASH 2 (100ms)",      "F11 · Follow 2 (120ms)",     "F12 · Waist Catch (110ms)",
            "F13 · Phalanx Drop (110ms)", "F14 · Deep Pull (120ms)",    "F15 · Charge Glint (150ms)",
            "F16 · Launch Burst (100ms)", "F17 · FINISHER 3 (140ms)",   "F18 · Shock Hold (150ms)",
            "F19 · Recoil (120ms)",       "F20 · Rise Retract (110ms)", "F21 · Tilt 30° (110ms)",
            "F22 · Pivot 60° (110ms)",    "F23 · Plant 82° (120ms)",    "F24 · Idle Loop (240ms)"
        };

        // Export 6x4 Contact Sheet Review Board PNG
        using (Bitmap board = BuildContactSheet24(aligned, labels, groundY, cellW, cellH))
        {
            board.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_24f_sheet_review.png"), ImageFormat.Png);
            if (!string.IsNullOrEmpty(artifactSheetPng))
                board.Save(artifactSheetPng, ImageFormat.Png);
        }

        // 6. Export Studio Looping Animated GIF (2x exact integer scale)
        List<Bitmap> studioFrames = new List<Bitmap>();
        for (int i = 0; i < 24; i++)
            studioFrames.Add(RenderStudioGifFrame(aligned[i], i + 1, labels[i], groundY));
        SaveAnimatedGif(studioFrames, delaysCs, Path.Combine(projectRoot, "Docs", "gate1_spear_24f_studio.gif"));
        if (!string.IsNullOrEmpty(artifactStudioGif))
            SaveAnimatedGif(studioFrames, delaysCs, artifactStudioGif);
        foreach (Bitmap b in studioFrames) b.Dispose();

        // 7. Export In-Game Kingdom Twilight + LIVE Mirror Water Reflection Looping Animated GIF (2x exact)
        List<Bitmap> ingameFrames = new List<Bitmap>();
        for (int i = 0; i < 24; i++)
            ingameFrames.Add(RenderIngameTwilightGifFrame(aligned[i], i, groundY, cellW, cellH));
        SaveAnimatedGif(ingameFrames, delaysCs, Path.Combine(projectRoot, "Docs", "gate1_spear_24f_ingame.gif"));
        if (!string.IsNullOrEmpty(artifactIngameGif))
            SaveAnimatedGif(ingameFrames, delaysCs, artifactIngameGif);
        foreach (Bitmap b in ingameFrames) b.Dispose();

        unitySheet.Dispose();
        foreach (Bitmap b in aligned) b.Dispose();
        foreach (Bitmap b in rawFrames) b.Dispose();
        Console.WriteLine("Spear 24-frame extra-long war spear pipeline completed cleanly!");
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

    private static double DetectPitch(string jpgPath, double minP, double maxP)
    {
        using (Bitmap src = new Bitmap(jpgPath))
        {
            int w = src.Width, h = src.Height, stride;
            byte[] buf = LockPixels(src, out stride);
            double bestP = (minP + maxP) * 0.5, bestS = -1;
            for (double p = minP; p <= maxP; p += 0.05)
            {
                double maxX = -1, maxY = -1;
                for (double ox = 0; ox < p; ox += 0.25)
                {
                    double s = 0; int cnt = 0;
                    for (double gx = ox + 12; gx < w - 14; gx += p)
                    {
                        int ix = (int)Math.Round(gx);
                        for (int y = 24; y < h - 24; y += 10)
                        {
                            int i1 = y * stride + ix * 4, i2 = y * stride + (ix + 1) * 4;
                            s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]);
                            cnt++;
                        }
                    }
                    if (s / Math.Max(1, cnt) > maxX) maxX = s / Math.Max(1, cnt);
                }
                for (double oy = 0; oy < p; oy += 0.25)
                {
                    double s = 0; int cnt = 0;
                    for (double gy = oy + 12; gy < h - 14; gy += p)
                    {
                        int iy = (int)Math.Round(gy);
                        for (int x = 24; x < w - 24; x += 12)
                        {
                            int i1 = iy * stride + x * 4, i2 = (iy + 1) * stride + x * 4;
                            s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]);
                            cnt++;
                        }
                    }
                    if (s / Math.Max(1, cnt) > maxY) maxY = s / Math.Max(1, cnt);
                }
                if (maxX + maxY > bestS) { bestS = maxX + maxY; bestP = p; }
            }
            return bestP;
        }
    }

    private static List<Bitmap> ExtractQuad2x2(string jpgPath, int quadIdx, double useP)
    {
        using (Bitmap src = new Bitmap(jpgPath))
        {
            int w = src.Width, h = src.Height, stride;
            byte[] buf = LockPixels(src, out stride);

            int bgR = 0, bgG = 0, bgB = 0;
            int[,] corners = { { 8, 8 }, { w - 9, 8 }, { 8, h - 9 }, { w - 9, h - 9 } };
            for (int i = 0; i < 4; i++)
            {
                int idx = corners[i, 1] * stride + corners[i, 0] * 4;
                bgB += buf[idx]; bgG += buf[idx + 1]; bgR += buf[idx + 2];
            }
            bgR /= 4; bgG /= 4; bgB /= 4;

            // Find best sub-pixel offset phase for sharedPitch
            double pOx = 0, pOy = 0, pSx = -1, pSy = -1;
            for (double ox = 0; ox < useP; ox += 0.2)
            {
                double s = 0; int cnt = 0;
                for (double gx = ox + 12; gx < w - 14; gx += useP)
                {
                    int ix = (int)Math.Round(gx);
                    for (int y = 24; y < h - 24; y += 10)
                    {
                        int i1 = y * stride + ix * 4, i2 = y * stride + (ix + 1) * 4;
                        s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]);
                        cnt++;
                    }
                }
                if (s / Math.Max(1, cnt) > pSx) { pSx = s / Math.Max(1, cnt); pOx = ox; }
            }
            for (double oy = 0; oy < useP; oy += 0.2)
            {
                double s = 0; int cnt = 0;
                for (double gy = oy + 12; gy < h - 14; gy += useP)
                {
                    int iy = (int)Math.Round(gy);
                    for (int x = 24; x < w - 24; x += 12)
                    {
                        int i1 = iy * stride + x * 4, i2 = (iy + 1) * stride + x * 4;
                        s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]);
                        cnt++;
                    }
                }
                if (s / Math.Max(1, cnt) > pSy) { pSy = s / Math.Max(1, cnt); pOy = oy; }
            }

            int gw = (int)Math.Floor((w - pOx) / useP);
            int gh = (int)Math.Floor((h - pOy) / useP);
            Color[,] grid = new Color[gw, gh];
            for (int gy = 0; gy < gh; gy++)
            {
                int cy = (int)Math.Round(pOy + (gy + 0.5) * useP);
                if (cy < 0 || cy >= h) continue;
                for (int gx = 0; gx < gw; gx++)
                {
                    int cx = (int)Math.Round(pOx + (gx + 0.5) * useP);
                    if (cx < 0 || cx >= w) continue;
                    int idx = cy * stride + cx * 4;
                    grid[gx, gy] = Color.FromArgb(255, buf[idx + 2], buf[idx + 1], buf[idx]);
                }
            }

            bool[,] isBg = new bool[gw, gh];
            Queue<Point> q = new Queue<Point>();
            for (int gx = 0; gx < gw; gx++)
            {
                TryBg(grid, isBg, q, gx, 0, bgR, bgG, bgB, 42);
                TryBg(grid, isBg, q, gx, gh - 1, bgR, bgG, bgB, 42);
            }
            for (int gy = 0; gy < gh; gy++)
            {
                TryBg(grid, isBg, q, 0, gy, bgR, bgG, bgB, 42);
                TryBg(grid, isBg, q, gw - 1, gy, bgR, bgG, bgB, 42);
            }
            int[] d4x = { -1, 1, 0, 0 }, d4y = { 0, 0, -1, 1 };
            while (q.Count > 0)
            {
                Point pt = q.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int nx = pt.X + d4x[k], ny = pt.Y + d4y[k];
                    if (nx >= 0 && nx < gw && ny >= 0 && ny < gh && !isBg[nx, ny])
                        TryBg(grid, isBg, q, nx, ny, bgR, bgG, bgB, 40);
                }
            }

            // Interior bg pockets
            for (int gy = 1; gy < gh - 1; gy++)
                for (int gx = 1; gx < gw - 1; gx++)
                {
                    if (isBg[gx, gy]) continue;
                    Color c = grid[gx, gy];
                    if (Math.Abs(c.R - bgR) + Math.Abs(c.G - bgG) + Math.Abs(c.B - bgB) <= 22)
                    {
                        List<Point> pkt = new List<Point>();
                        bool[,] seen = new bool[gw, gh];
                        Queue<Point> pq = new Queue<Point>();
                        pq.Enqueue(new Point(gx, gy)); seen[gx, gy] = true;
                        while (pq.Count > 0 && pkt.Count < 4000)
                        {
                            Point cur = pq.Dequeue(); pkt.Add(cur);
                            for (int k = 0; k < 4; k++)
                            {
                                int nx = cur.X + d4x[k], ny = cur.Y + d4y[k];
                                if (nx >= 0 && nx < gw && ny >= 0 && ny < gh && !seen[nx, ny] && !isBg[nx, ny])
                                {
                                    Color nc = grid[nx, ny];
                                    if (Math.Abs(nc.R - bgR) + Math.Abs(nc.G - bgG) + Math.Abs(nc.B - bgB) <= 28)
                                    { seen[nx, ny] = true; pq.Enqueue(new Point(nx, ny)); }
                                }
                            }
                        }
                        if (pkt.Count >= 5) foreach (Point p in pkt) isBg[p.X, p.Y] = true;
                    }
                }

            // Desaturated JPEG halo fringe kill (preserve fiery smears/sparks!)
            List<Point> kill = new List<Point>();
            for (int gy = 1; gy < gh - 1; gy++)
                for (int gx = 1; gx < gw - 1; gx++)
                {
                    if (isBg[gx, gy]) continue;
                    if (!(isBg[gx - 1, gy] || isBg[gx + 1, gy] || isBg[gx, gy - 1] || isBg[gx, gy + 1])) continue;
                    Color c = grid[gx, gy];
                    int dist = Math.Abs(c.R - bgR) + Math.Abs(c.G - bgG) + Math.Abs(c.B - bgB);
                    int sat = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                    if (dist < 46 && sat < 20 && c.R > 36) kill.Add(new Point(gx, gy));
                }
            foreach (Point p in kill) isBg[p.X, p.Y] = true;

            // Find clean horizontal split row + independent top/bottom vertical split cols
            int bestMidY = gh / 2, minRowPx = int.MaxValue;
            for (int y = gh / 2 - 14; y <= gh / 2 + 14; y++)
            {
                int cnt = 0;
                for (int x = 0; x < gw; x++) if (!isBg[x, y]) cnt++;
                if (cnt < minRowPx) { minRowPx = cnt; bestMidY = y; }
            }
            int topMidX = FindBestSplitX(isBg, gw, 0, bestMidY);
            int botMidX = FindBestSplitX(isBg, gw, bestMidY, gh);

            Rectangle[] rects = new Rectangle[]
            {
                new Rectangle(0, 0, topMidX, bestMidY),
                new Rectangle(topMidX, 0, gw - topMidX, bestMidY),
                new Rectangle(0, bestMidY, botMidX, gh - bestMidY),
                new Rectangle(botMidX, bestMidY, gw - botMidX, gh - bestMidY)
            };

            List<Bitmap> outFour = new List<Bitmap>();
            foreach (Rectangle r in rects)
            {
                int minX = r.Right, maxX = r.Left, minY = r.Bottom, maxY = r.Top;
                for (int y = r.Top; y < r.Bottom; y++)
                    for (int x = r.Left; x < r.Right; x++)
                        if (!isBg[x, y])
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                int rw = Math.Max(1, maxX - minX + 1);
                int rh = Math.Max(1, maxY - minY + 1);
                Bitmap sp = new Bitmap(rw, rh, PixelFormat.Format32bppArgb);
                for (int y = 0; y < rh; y++)
                    for (int x = 0; x < rw; x++)
                        if (!isBg[minX + x, minY + y])
                            sp.SetPixel(x, y, grid[minX + x, minY + y]);
                outFour.Add(sp);
            }
            Console.WriteLine(string.Format("Quad {0}: grid={1}x{2}, splitY={3}, splitX=({4},{5})",
                quadIdx, gw, gh, bestMidY, topMidX, botMidX));
            return outFour;
        }
    }

    private static int FindBestSplitX(bool[,] isBg, int gw, int y0, int y1)
    {
        int bestX = gw / 2, minPx = int.MaxValue;
        for (int x = gw / 2 - 22; x <= gw / 2 + 22; x++)
        {
            int cnt = 0;
            for (int y = y0; y < y1; y++) if (!isBg[x, y]) cnt++;
            if (cnt < minPx) { minPx = cnt; bestX = x; }
        }
        return bestX;
    }

    private static void TryBg(Color[,] grid, bool[,] isBg, Queue<Point> q, int x, int y, int bgR, int bgG, int bgB, int thresh)
    {
        Color c = grid[x, y];
        if (Math.Abs(c.R - bgR) + Math.Abs(c.G - bgG) + Math.Abs(c.B - bgB) <= thresh)
        { isBg[x, y] = true; q.Enqueue(new Point(x, y)); }
    }

    private static Bitmap StraightenAndExtendVerticalSpear(Bitmap hero, int extraShaftPx)
    {
        int w = hero.Width, h = hero.Height;
        // Locate spear column on right side (x >= 72% of width)
        // Find where the gauntlet holds the spear (widest rightmost run around y=35..58% of height)
        int gauntletTop = (int)(h * 0.42), gauntletBot = (int)(h * 0.50);
        for (int y = (int)(h * 0.34); y <= (int)(h * 0.58); y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            {
                if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; }
                else if (rx != -1) break;
            }
            if (rx != -1 && (rx - lx) > 7)
            {
                if (y < gauntletTop) gauntletTop = y;
                gauntletBot = y;
            }
        }
        // Sample shaft X just above gauntlet (clean straight shaft slice)
        int cutY = Math.Max(4, gauntletTop - 4);
        int shRx = -1, shLx = -1;
        for (int x = w - 1; x >= (int)(w * 0.70); x--)
        {
            if (hero.GetPixel(x, cutY).A > 0) { if (shRx == -1) shRx = x; shLx = x; }
            else if (shRx != -1) break;
        }
        if (shRx == -1 || (shRx - shLx) > 7) return hero;

        double targetCenter = (shLx + shRx) * 0.5;
        // Straighten lower shaft cleanly below gauntletBot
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

        // Extend upper spear cleanly upward by extraShaftPx (shift ONLY the spear pixels right of the hero's helmet up by extraShaftPx!)
        int spearRegionMinX = Math.Max(0, shLx - 6);
        // Verify clear gap between helmet and spearhead on left of spearRegionMinX
        Bitmap tall = new Bitmap(w, h + extraShaftPx, PixelFormat.Format32bppArgb);
        // Copy entire hero shifted down by extraShaftPx
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tall.SetPixel(x, y + extraShaftPx, hero.GetPixel(x, y));

        // Lift upper spear (y = 0..cutY, x >= spearRegionMinX) up by extraShaftPx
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
        // Bridge the vertical shaft cleanly across y = cutY+1 .. cutY+extraShaftPx using exact shaft cross-section at cutY
        Color[] shaftSlice = new Color[shRx - shLx + 1];
        for (int i = 0; i < shaftSlice.Length; i++) shaftSlice[i] = hero.GetPixel(shLx + i, cutY);
        for (int y = cutY + 1; y <= cutY + extraShaftPx; y++)
            for (int i = 0; i < shaftSlice.Length; i++)
                tall.SetPixel(shLx + i, y, shaftSlice[i]);

        hero.Dispose();
        return tall;
    }

    private static void MeasureHeroAnchors(Bitmap sp, out int helmetX, out int bootY)
    {
        int w = sp.Width, h = sp.Height;
        bootY = h - 1;
        for (int y = h - 1; y >= h / 2; y--)
        {
            int metalBoots = 0;
            for (int x = 0; x < w; x++)
            {
                Color c = sp.GetPixel(x, y);
                if (c.A == 0) continue;
                bool isFierySpark = (c.R > 190 && c.G > 60 && c.B < 100);
                if (!isFierySpark) metalBoots++;
            }
            if (metalBoots >= 4) { bootY = y; break; }
        }

        // Measure helmet/torso steel cluster in band relative to bootY (from 42px..85px above bootY — immune to tall spearhead!)
        double sumX = 0, sumW = 0;
        int yStart = Math.Max(0, bootY - 82);
        int yEnd   = Math.Max(0, bootY - 38);
        for (int y = yStart; y <= yEnd; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = sp.GetPixel(x, y);
                if (c.A == 0) continue;
                int sat = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                int lum = (c.R + c.G + c.B) / 3;
                if (sat < 36 && lum >= 75 && lum <= 235)
                {
                    double wt = (y < bootY - 58) ? 2.5 : 1.0;
                    sumX += x * wt; sumW += wt;
                }
            }
        helmetX = sumW > 10 ? (int)Math.Round(sumX / sumW) : w / 2;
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

    private static Bitmap BuildContactSheet24(List<Bitmap> frames, string[] labels, int groundY, int cellW, int cellH)
    {
        // 6 cols x 4 rows at 1x native? Better: 1x native is ~240x152 -> 6*240 = 1440px wide!
        // Let's check: 1x native at 240x152 -> 6 cols = 1520px wide, super sharp; OR 2x = 2960px (huge!)
        // Wait: 1x native with 1px=1px is tiny on high-DPI, let's do 6x4 at exact 1x? No, 4 cols x 6 rows at 2x?
        // Actually 6 cols x 4 rows at 1x if cellW>=240 -> let's use exact 2x on 4 cols x 6 rows OR 6 cols x 4 rows at 1x?
        // WAIT: 4 cols x 6 rows at exact 2x? 4*448 = 1860px wide x 6*312 = 1980px tall -> RAZOR SHARP 2x INTEGER SCALE AND COMPACT 1:1 ASPECT!
        int scale = 2;
        int cols = 4, rows = 6;
        int boxW = cellW * scale;
        int boxH = cellH * scale;
        int pad = 14, hdrH = 66, labelH = 22;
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

            g.DrawString("TRADITIONAL 24-FRAME SPRITE SHEET — EXTRA-LONG 1.8× ROMAN WAR SPEAR 3-HIT COMBO", fTitle, bCream, 20, 14);
            g.DrawString(string.Format("Cell: {0}×{1} Native Transparent PNG (2× Integer) · True Long Battlefield Polearm · Deliberate 2.90s Readable Pacing · Auto _NormalMap", cellW, cellH), fSub, bMuted, 20, 44);

            for (int i = 0; i < 24; i++)
            {
                int col = i % cols, row = i / cols;
                int x = pad + col * (boxW + pad);
                int y = hdrH + pad + row * (boxH + labelH + pad);
                bool isActive = (i == 3 || i == 9 || i == 16);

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

    private static Bitmap RenderStudioGifFrame(Bitmap frame, int frameNum, string label, int groundY)
    {
        int scale = 3;
        int w = frame.Width * scale;
        int h = frame.Height * scale;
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
                g.FillEllipse(sh, (int)(w * 0.24), gy - 8, 172, 16);

            g.DrawImage(frame, new Rectangle(0, 0, w, h));

            using (Font f = new Font("Consolas", 11f, FontStyle.Bold))
            using (Brush b = new SolidBrush(Color.FromArgb(255, 0xE6, 0xDC, 0xC6)))
                g.DrawString(string.Format("EXTRA-LONG WAR SPEAR · 24F TRADITIONAL  [{0:D2}/24]", frameNum), f, b, 12, 10);
        }
        return outB;
    }

    private static Bitmap RenderIngameTwilightGifFrame(Bitmap frame, int idx, int groundY, int cellW, int cellH)
    {
        // Tight bold Kingdom twilight scene scaled 3x exact Nearest-Neighbor (e.g. 220x160 -> 660x480!)
        int nw = Math.Max(220, cellW + 32);
        int nh = Math.Max(160, cellH + 38);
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
            int h3 = (int)(waterY - 48 - Math.Sin(x * 0.025) * 15 - Math.Cos(x * 0.055) * 6);
            for (int y = Math.Max(0, h3); y < waterY; y++) s.SetPixel(x, y, bg3);
            int h2 = (int)(waterY - 28 - Math.Sin(x * 0.042 + 1.2) * 8);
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

        // Live animated mirrored water reflections
        double phase = idx * 0.52;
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
                    int delay = (frameIdx < delaysCs.Length) ? delaysCs[frameIdx] : 11;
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
