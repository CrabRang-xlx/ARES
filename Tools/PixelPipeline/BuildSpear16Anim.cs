using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

public static class Spear16AnimPipeline
{
    public static void Run(
        string[] quadPaths,
        string projectRoot,
        string artifactSheetPng,
        string artifactStudioGif,
        string artifactIngameGif)
    {
        string animRoot = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Hero", "Anim");
        string framesDir = Path.Combine(animRoot, "PolearmCombo16");
        Directory.CreateDirectory(framesDir);

        // 1. Extract all 16 raw transparent native-pixel frames from the 4 2x2 quads
        List<Bitmap> rawFrames = new List<Bitmap>();
        for (int q = 0; q < 4; q++)
        {
            List<Bitmap> four = ExtractQuad2x2(quadPaths[q], q + 1);
            rawFrames.AddRange(four);
        }

        if (rawFrames.Count != 16)
            throw new Exception("Expected 16 extracted frames, got " + rawFrames.Count);

        // Surgically straighten vertical spear on F01 and F16 if needed
        StraightenVerticalSpear(rawFrames[0]);
        StraightenVerticalSpear(rawFrames[15]);

        // 2. Compute unified uniform cell size (192x144 native px — plenty of room for lunge + cloak + smears!)
        // Normalize subtle per-frame pitch scale differences if any quadrant differed slightly, using exact median boot-to-crest height of upright frames
        int cellW = 192, cellH = 148;
        int groundY = 138;
        int basePivotX = 82; // Torso/helmet anchor slightly left of center so wide forward spear lunges fit effortlessly!

        // Subtle authentic Dead Cells root-motion horizontal offsets per frame (coil back -> lunge forward -> recover!)
        int[] rootDx = new int[]
        {
            /*F01 Idle*/      0,
            /*F02 Coil*/     -4,
            /*F03 Thrust1*/  +10,
            /*F04 Follow1*/  +8,
            /*F05 Pullback*/ -2,
            /*F06 SwingUp*/  -4,
            /*F07 Slash2*/   +9,
            /*F08 Follow2*/  +6,
            /*F09 HeavyCoil*/-6,
            /*F10 Charge*/   -3,
            /*F11 Finish3*/  +14,
            /*F12 Recoil3*/  +12,
            /*F13 Retract*/  +6,
            /*F14 Pivot*/    +3,
            /*F15 Plant*/    +1,
            /*F16 Idle*/      0
        };

        List<Bitmap> alignedFrames = new List<Bitmap>();
        for (int i = 0; i < 16; i++)
        {
            Bitmap f = rawFrames[i];
            int helmetX, bootY;
            MeasureHeroAnchors(f, out helmetX, out bootY);

            Bitmap cell = new Bitmap(cellW, cellH, PixelFormat.Format32bppArgb);
            int ox = (basePivotX + rootDx[i]) - helmetX;
            int oy = groundY - bootY;

            // Clamp safely so no smear/cloak gets clipped off canvas edges
            if (ox < 2) ox = 2;
            if (ox + f.Width > cellW - 2) ox = cellW - 2 - f.Width;
            if (oy < 2) oy = 2;
            if (oy + f.Height > cellH - 2) oy = cellH - 2 - f.Height;

            using (Graphics g = Graphics.FromImage(cell))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(f, ox, oy);
            }
            alignedFrames.Add(cell);
            cell.Save(Path.Combine(framesDir, string.Format("F{0:D2}.png", i + 1)), ImageFormat.Png);
            Console.WriteLine(string.Format("  F{0:D2}: raw={1}x{2} anchor=(hx={3}, by={4}) -> placed at ({5},{6})",
                i + 1, f.Width, f.Height, helmetX, bootY, ox, oy));
        }

        // 3. Export Unity-ready 4x4 Sprite Sheet + Auto NormalMap Sheet
        Bitmap unitySheet = new Bitmap(cellW * 4, cellH * 4, PixelFormat.Format32bppArgb);
        using (Graphics sg = Graphics.FromImage(unitySheet))
        {
            sg.InterpolationMode = InterpolationMode.NearestNeighbor;
            for (int i = 0; i < 16; i++)
            {
                int col = i % 4, row = i / 4;
                sg.DrawImage(alignedFrames[i], col * cellW, row * cellH);
            }
        }
        string unitySheetPath = Path.Combine(animRoot, "CHAR_Hero_E1_Polearm_Combo16_Sheet.png");
        unitySheet.Save(unitySheetPath, ImageFormat.Png);
        using (Bitmap normSheet = GenerateNormalMap(unitySheet, 2.2f))
        {
            normSheet.Save(Path.Combine(animRoot, "CHAR_Hero_E1_Polearm_Combo16_Sheet_NormalMap.png"), ImageFormat.Png);
        }

        // 4. Export 4x4 Director Review Contact Sheet PNG (with frame labels, timing, and ground-line verification)
        int[] delaysCs = new int[] { 22, 8, 7, 9, 7, 8, 7, 9, 11, 9, 10, 11, 8, 8, 9, 20 }; // centiseconds (10ms units)
        string[] labels = new string[]
        {
            "F01 · Idle Stance (220ms)",
            "F02 · Coil Windup (80ms)",
            "F03 · ACTIVE Thrust 1 Smear (70ms)",
            "F04 · Thrust Follow-Through (90ms)",
            "F05 · Snap Pullback Pivot (70ms)",
            "F06 · High Swing Coil (80ms)",
            "F07 · ACTIVE Crescent Slash 2 (70ms)",
            "F08 · Slash Follow-Through (90ms)",
            "F09 · Heavy Phalanx Windup (110ms)",
            "F10 · Peak Charge Tension (90ms)",
            "F11 · ACTIVE Finisher Thrust 3 (100ms)",
            "F12 · Impact Recoil Hold (110ms)",
            "F13 · Controlled Retract (80ms)",
            "F14 · Upright 45° Pivot (80ms)",
            "F15 · Plant & Settle (90ms)",
            "F16 · Locked Idle Loop (200ms)"
        };

        using (Bitmap board = BuildContactSheet16(alignedFrames, labels, groundY, cellW, cellH))
        {
            board.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_16f_sheet_review.png"), ImageFormat.Png);
            if (!string.IsNullOrEmpty(artifactSheetPng))
                board.Save(artifactSheetPng, ImageFormat.Png);
        }

        // 5. Export Studio Looping Animated GIF (2x exact integer scale = 384x296)
        List<Bitmap> studioGifFrames = new List<Bitmap>();
        for (int i = 0; i < 16; i++)
            studioGifFrames.Add(RenderStudioGifFrame(alignedFrames[i], i + 1, labels[i], groundY));
        SaveAnimatedGif(studioGifFrames, delaysCs, Path.Combine(projectRoot, "Docs", "gate1_spear_16f_studio.gif"));
        if (!string.IsNullOrEmpty(artifactStudioGif))
            SaveAnimatedGif(studioGifFrames, delaysCs, artifactStudioGif);
        foreach (Bitmap b in studioGifFrames) b.Dispose();

        // 6. Export In-Game Kingdom Twilight + LIVE Mirror Water Reflection Looping Animated GIF (2x exact = 520x340)
        List<Bitmap> ingameGifFrames = new List<Bitmap>();
        for (int i = 0; i < 16; i++)
            ingameGifFrames.Add(RenderIngameTwilightGifFrame(alignedFrames[i], i, groundY));
        SaveAnimatedGif(ingameGifFrames, delaysCs, Path.Combine(projectRoot, "Docs", "gate1_spear_16f_ingame.gif"));
        if (!string.IsNullOrEmpty(artifactIngameGif))
            SaveAnimatedGif(ingameGifFrames, delaysCs, artifactIngameGif);
        foreach (Bitmap b in ingameGifFrames) b.Dispose();

        unitySheet.Dispose();
        foreach (Bitmap b in alignedFrames) b.Dispose();
        foreach (Bitmap b in rawFrames) b.Dispose();
        Console.WriteLine("Spear 16-frame traditional animation pipeline finished cleanly!");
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

    private static List<Bitmap> ExtractQuad2x2(string jpgPath, int quadIdx)
    {
        using (Bitmap src = new Bitmap(jpgPath))
        {
            int w = src.Width, h = src.Height;
            int stride;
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

            // Auto-detect native pixel grid pitch in [3.2..5.2] (for 1024x1024 2x2 sheets -> ~3.8..4.2 -> ~256x256 grid!)
            // Wait: standardize ALL 4 quads to the exact same native output pitch (4.0 exact -> 256x256 grid, each hero ~105px tall!)
            // First check detected pitch to report diagnostics, then snap offset to optimal phase at pitch=4.0 (or detected if sharper)
            double bestP = 4.0, bestOx = 0, bestOy = 0, bestS = -1;
            for (double p = 3.6; p <= 4.4; p += 0.05)
            {
                double maxOxS = -1, curOx = 0;
                for (double ox = 0; ox < p; ox += 0.25)
                {
                    double s = 0; int cnt = 0;
                    for (double gx = ox + 12; gx < w - 14; gx += p)
                    {
                        int ix = (int)Math.Round(gx);
                        for (int y = 30; y < h - 30; y += 10)
                        {
                            int i1 = y * stride + ix * 4;
                            int i2 = y * stride + (ix + 1) * 4;
                            s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]);
                            cnt++;
                        }
                    }
                    double avg = s / Math.Max(1, cnt);
                    if (avg > maxOxS) { maxOxS = avg; curOx = ox; }
                }
                double maxOyS = -1, curOy = 0;
                for (double oy = 0; oy < p; oy += 0.25)
                {
                    double s = 0; int cnt = 0;
                    for (double gy = oy + 12; gy < h - 14; gy += p)
                    {
                        int iy = (int)Math.Round(gy);
                        for (int x = 30; x < w - 30; x += 10)
                        {
                            int i1 = iy * stride + x * 4;
                            int i2 = (iy + 1) * stride + x * 4;
                            s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]);
                            cnt++;
                        }
                    }
                    double avg = s / Math.Max(1, cnt);
                    if (avg > maxOyS) { maxOyS = avg; curOy = oy; }
                }
                if (maxOxS + maxOyS > bestS) { bestS = maxOxS + maxOyS; bestP = p; bestOx = curOx; bestOy = curOy; }
            }

            // Lock to uniform pitch=4.0 across all 4 quads so character pixel scale stays 100% uniform across all 16 frames!
            double useP = 4.0;
            // Find optimal phase for pitch=4.0
            double pOx = 0, pOy = 0, pSx = -1, pSy = -1;
            for (double ox = 0; ox < useP; ox += 0.25)
            {
                double s = 0; int cnt = 0;
                for (double gx = ox + 12; gx < w - 14; gx += useP)
                {
                    int ix = (int)Math.Round(gx);
                    for (int y = 30; y < h - 30; y += 10)
                    {
                        int i1 = y * stride + ix * 4, i2 = y * stride + (ix + 1) * 4;
                        s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]);
                        cnt++;
                    }
                }
                if (s / cnt > pSx) { pSx = s / cnt; pOx = ox; }
            }
            for (double oy = 0; oy < useP; oy += 0.25)
            {
                double s = 0; int cnt = 0;
                for (double gy = oy + 12; gy < h - 14; gy += useP)
                {
                    int iy = (int)Math.Round(gy);
                    for (int x = 30; x < w - 30; x += 10)
                    {
                        int i1 = iy * stride + x * 4, i2 = (iy + 1) * stride + x * 4;
                        s += Math.Abs(buf[i1] - buf[i2]) + Math.Abs(buf[i1 + 1] - buf[i2 + 1]) + Math.Abs(buf[i1 + 2] - buf[i2 + 2]);
                        cnt++;
                    }
                }
                if (s / cnt > pSy) { pSy = s / cnt; pOy = oy; }
            }

            int gw = (int)Math.Floor((w - pOx) / useP);
            int gh = (int)Math.Floor((h - pOy) / useP);
            Console.WriteLine(string.Format("Quad {0} ({1}): detectedP={2:F2}, lockedP=4.00 off=({3:F2},{4:F2}) grid={5}x{6}",
                quadIdx, Path.GetFileName(jpgPath), bestP, pOx, pOy, gw, gh));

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

            // Exterior flood-fill bg removal + enclosed bg pocket removal (between legs/arms/spear!)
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

            // Interior bg pockets (dist <= 22, cluster >= 5 px)
            for (int gy = 1; gy < gh - 1; gy++)
            {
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
            }

            // Fringe cleanup on desaturated grey halo touching bg (preserve glowing red/orange/white smear pixels!)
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

            // Find clean horizontal split row (near gh/2) and vertical split col (near gw/2) with minimal foreground pixels
            int midY = gh / 2;
            int bestMidY = midY, minRowPx = int.MaxValue;
            for (int y = gh / 2 - 14; y <= gh / 2 + 14; y++)
            {
                int cnt = 0;
                for (int x = 0; x < gw; x++) if (!isBg[x, y]) cnt++;
                if (cnt < minRowPx) { minRowPx = cnt; bestMidY = y; }
            }

            // Top row vertical split & Bottom row vertical split independently!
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
            return outFour;
        }
    }

    private static int FindBestSplitX(bool[,] isBg, int gw, int y0, int y1)
    {
        int bestX = gw / 2, minPx = int.MaxValue;
        for (int x = gw / 2 - 18; x <= gw / 2 + 18; x++)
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
        {
            isBg[x, y] = true;
            q.Enqueue(new Point(x, y));
        }
    }

    private static void MeasureHeroAnchors(Bitmap sp, out int helmetX, out int bootY)
    {
        int w = sp.Width, h = sp.Height;
        // 1. Boot Y: lowest row that has dark armored metal/leather pixels (ignoring bright fiery orange/red sparks!)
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

        // 2. Helmet / Torso X: locate the bright silver/steel helmet & chest cluster in upper-middle band (y = 12%..55% of bootY)
        // This naturally ignores both the wide crimson cloak on the left AND long horizontal spear smears on the right!
        double sumX = 0, sumW = 0;
        int yStart = Math.Max(0, (int)(bootY * 0.14));
        int yEnd   = Math.Min(h - 1, (int)(bootY * 0.54));
        for (int y = yStart; y <= yEnd; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color c = sp.GetPixel(x, y);
                if (c.A == 0) continue;
                // Detect cool steel/silver armor pixels (low saturation, mid-to-bright luminance, bluish-grey metal!)
                int sat = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                int lum = (c.R + c.G + c.B) / 3;
                if (sat < 36 && lum >= 75 && lum <= 235)
                {
                    // Extra weight near helmet crown (upper 35%)
                    double wt = (y < bootY * 0.36) ? 2.5 : 1.0;
                    sumX += x * wt;
                    sumW += wt;
                }
            }
        }
        helmetX = sumW > 10 ? (int)Math.Round(sumX / sumW) : w / 2;
    }

    private static void StraightenVerticalSpear(Bitmap hero)
    {
        int w = hero.Width, h = hero.Height;
        List<double> upperCenters = new List<double>();
        for (int y = (int)(h * 0.24); y <= (int)(h * 0.34); y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            {
                if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; }
                else if (rx != -1) break;
            }
            if (rx != -1 && (rx - lx) <= 6) upperCenters.Add((lx + rx) * 0.5);
        }
        if (upperCenters.Count == 0) return;
        upperCenters.Sort();
        double targetCenter = upperCenters[upperCenters.Count / 2];

        int lowerStartY = (int)(h * 0.45);
        for (int y = (int)(h * 0.35); y <= (int)(h * 0.52); y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            {
                if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; }
                else if (rx != -1) break;
            }
            if (rx != -1 && (rx - lx) > 6) lowerStartY = y + 1;
        }

        for (int y = lowerStartY; y < h; y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            {
                if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; }
                else if (rx != -1) break;
            }
            if (rx == -1) continue;
            int span = rx - lx + 1;
            if (span > 6) continue;
            if (lx > 0 && hero.GetPixel(lx - 1, y).A > 0) continue;
            int shift = (int)Math.Round(targetCenter - (lx + rx) * 0.5);
            if (shift == 0) continue;
            Color[] row = new Color[span];
            for (int i = 0; i < span; i++) { row[i] = hero.GetPixel(lx + i, y); hero.SetPixel(lx + i, y, Color.FromArgb(0, 0, 0, 0)); }
            for (int i = 0; i < span; i++) { int nx = lx + i + shift; if (nx >= 0 && nx < w) hero.SetPixel(nx, y, row[i]); }
        }
    }

    private static Bitmap GenerateNormalMap(Bitmap src, float strength)
    {
        int w = src.Width, h = src.Height;
        int stride;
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
                        {
                            int d = Math.Abs(dx) + Math.Abs(dy);
                            if (d < minEdge) minEdge = d;
                        }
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
                int si = y * stride + x * 4;
                int di = y * nbd.Stride + x * 4;
                if (buf[si + 3] == 0) { outBuf[di] = 255; outBuf[di + 1] = 128; outBuf[di + 2] = 128; outBuf[di + 3] = 0; continue; }
                float hL = x > 0 ? height[x - 1, y] : 0f;
                float hR = x < w - 1 ? height[x + 1, y] : 0f;
                float hU = y > 0 ? height[x, y - 1] : 0f;
                float hD = y < h - 1 ? height[x, y + 1] : 0f;
                float nx = (hL - hR) * strength;
                float ny = (hD - hU) * strength;
                float nz = 1.0f;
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

    private static Bitmap BuildContactSheet16(List<Bitmap> frames, string[] labels, int groundY, int cellW, int cellH)
    {
        // 4x4 grid of 2x scaled frames (384x296 each) inside clean dark presentation board
        int scale = 2;
        int boxW = cellW * scale; // 384
        int boxH = cellH * scale; // 296
        int pad = 16, hdrH = 66, labelH = 24;
        int W = pad * 5 + boxW * 4;
        int H = hdrH + pad * 5 + (boxH + labelH) * 4;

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

            g.DrawString("TRADITIONAL 16-FRAME SPRITE SHEET — ERA 1 ROMAN PILUM 3-HIT COMBO (4×4 UNITY GRID)", fTitle, bCream, 20, 14);
            g.DrawString("Cell Size: 192×148 Native Transparent PNG (2× Exact Integer Display) · Foot-Anchored Ground Line · Variable Dead Cells Frame Timing · Auto _NormalMap Included", fSub, bMuted, 20, 44);

            for (int i = 0; i < 16; i++)
            {
                int col = i % 4, row = i / 4;
                int x = pad + col * (boxW + pad);
                int y = hdrH + pad + row * (boxH + labelH + pad);
                bool isActive = (i == 2 || i == 6 || i == 10);

                // Subtle checker backdrop
                using (Brush b1 = new SolidBrush(Color.FromArgb(255, 0x24, 0x28, 0x34)))
                using (Brush b2 = new SolidBrush(Color.FromArgb(255, 0x1E, 0x22, 0x2C)))
                {
                    for (int cy = 0; cy < boxH; cy += 16)
                        for (int cx = 0; cx < boxW; cx += 16)
                            g.FillRectangle(((cx / 16 + cy / 16) % 2 == 0) ? b1 : b2, x + cx, y + cy, Math.Min(16, boxW - cx), Math.Min(16, boxH - cy));
                }

                // Ground alignment guide line
                int gyLine = y + groundY * scale;
                g.DrawLine(pGround, x, gyLine, x + boxW, gyLine);

                // Draw frame at exact 2x nearest-neighbor
                g.DrawImage(frames[i], new Rectangle(x, y, boxW, boxH));
                g.DrawRectangle(isActive ? pActive : pBorder, x, y, boxW, boxH);
                g.DrawString(labels[i], fLbl, isActive ? bRed : bCream, x + 4, y + boxH + 4);
            }
        }
        return sheet;
    }

    private static Bitmap RenderStudioGifFrame(Bitmap frame, int frameNum, string label, int groundY)
    {
        int scale = 2;
        int w = frame.Width * scale;  // 384
        int h = frame.Height * scale; // 296
        Bitmap outB = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(outB))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode   = PixelOffsetMode.Half;
            g.Clear(Color.FromArgb(255, 0x1E, 0x22, 0x2D));

            // Arena stone floor strip below groundY
            int gy = groundY * scale;
            using (Brush fl = new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)))
                g.FillRectangle(fl, 0, gy, w, h - gy);
            using (Pen top = new Pen(Color.FromArgb(255, 0x58, 0x4E, 0x52), 2))
                g.DrawLine(top, 0, gy, w, gy);

            // Subtle grounded shadow ellipse
            using (Brush sh = new SolidBrush(Color.FromArgb(120, 0x0B, 0x0C, 0x10)))
                g.FillEllipse(sh, 108, gy - 6, 128, 12);

            g.DrawImage(frame, new Rectangle(0, 0, w, h));

            // Clean top HUD tag
            using (Font f = new Font("Consolas", 9.5f, FontStyle.Bold))
            using (Brush b = new SolidBrush(Color.FromArgb(255, 0xE6, 0xDC, 0xC6)))
            {
                g.DrawString(string.Format("PILUM 16-FRAME COMBO  [{0:D2}/16]", frameNum), f, b, 10, 8);
            }
        }
        return outB;
    }

    private static Bitmap RenderIngameTwilightGifFrame(Bitmap frame, int idx, int groundY)
    {
        // Native 260x170 Kingdom twilight cliff + LIVE mirrored water reflection -> scaled 2x exact to 520x340!
        int nw = 260, nh = 170;
        int waterY = 128;
        int floorY = 118;
        Bitmap s = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);

        // Sky
        for (int y = 0; y < waterY; y++)
        {
            double t = y / (double)waterY;
            Color c = t < 0.25 ? Color.FromArgb(255, 0x28, 0x30, 0x58)
                    : (t < 0.52 ? Color.FromArgb(255, 0x50, 0x44, 0x6A)
                    : (t < 0.78 ? Color.FromArgb(255, 0x82, 0x5A, 0x72)
                    : Color.FromArgb(255, 0xD9, 0x6A, 0x56)));
            for (int x = 0; x < nw; x++) s.SetPixel(x, y, c);
        }

        // Distant mountain ridges
        Color bg3 = Color.FromArgb(255, 0x4E, 0x3C, 0x54);
        Color bg2 = Color.FromArgb(255, 0x32, 0x26, 0x36);
        for (int x = 0; x < nw; x++)
        {
            int h3 = (int)(74 - Math.Sin(x * 0.025) * 18 - Math.Cos(x * 0.055) * 7);
            for (int y = Math.Max(0, h3); y < waterY; y++) s.SetPixel(x, y, bg3);
            int h2 = (int)(94 - Math.Sin(x * 0.04 + 1.2) * 10);
            for (int y = Math.Max(0, h2); y < waterY; y++) s.SetPixel(x, y, bg2);
        }

        // Stone causeway
        Color stTop = Color.FromArgb(255, 0x6E, 0x60, 0x5B);
        Color stMid = Color.FromArgb(255, 0x47, 0x3D, 0x40);
        Color stDk  = Color.FromArgb(255, 0x24, 0x1E, 0x24);
        for (int x = 0; x < nw; x++)
            for (int y = floorY; y < waterY; y++)
                s.SetPixel(x, y, (y <= floorY + 1) ? stTop : ((y < waterY - 3 && ((x / 12 + y / 4) % 2 == 0)) ? stMid : stDk));

        // Draw animated Hero frame cleanly onto stone causeway (align frame's groundY onto floorY!)
        using (Graphics g = Graphics.FromImage(s))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(frame, 36, floorY - groundY);
        }

        // Live animated pixel water reflection (ripples gently shift each frame!)
        double phase = idx * 0.65;
        for (int y = waterY; y < nh; y++)
        {
            int depth = y - waterY;
            int srcY = waterY - 1 - (int)(depth * 1.9);
            int waveShift = (int)Math.Round(Math.Sin(depth * 0.55 + phase) * (0.7 + depth * 0.06));
            for (int x = 0; x < nw; x++)
            {
                int sx = Math.Max(0, Math.Min(nw - 1, x + waveShift));
                Color refl = (srcY >= 0 && srcY < waterY) ? s.GetPixel(sx, srcY) : Color.FromArgb(255, 0x28, 0x30, 0x58);
                int r = (int)(refl.R * 0.60 + 0x16 * 0.40);
                int gr = (int)(refl.G * 0.54 + 0x15 * 0.46);
                int bl = (int)(refl.B * 0.65 + 0x28 * 0.35);
                if (depth > 1 && (((x + idx * 3) * 11 + y * 17) % 127 == 0))
                { r = 0xE6; gr = 0x9C; bl = 0x82; }
                s.SetPixel(x, y, Color.FromArgb(255, r, gr, bl));
            }
        }

        // Scale exact 2x NearestNeighbor (520x340)
        Bitmap scaled = new Bitmap(nw * 2, nh * 2, PixelFormat.Format32bppArgb);
        using (Graphics sg = Graphics.FromImage(scaled))
        {
            sg.InterpolationMode = InterpolationMode.NearestNeighbor;
            sg.PixelOffsetMode   = PixelOffsetMode.Half;
            sg.DrawImage(s, new Rectangle(0, 0, nw * 2, nh * 2));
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
            finally
            {
                DeleteObject(hBmp);
            }
        }

        byte[] raw;
        using (MemoryStream ms = new MemoryStream())
        {
            enc.Save(ms);
            raw = ms.ToArray();
        }

        // Patch raw GIF89a binary stream with NETSCAPE2.0 infinite loop + exact per-frame GCE delays
        byte[] patched = PatchGifLoopAndDelays(raw, delaysCs);
        File.WriteAllBytes(outputPath, patched);
    }

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    private static byte[] PatchGifLoopAndDelays(byte[] src, int[] delaysCs)
    {
        using (MemoryStream outMs = new MemoryStream())
        {
            int pos = 0;
            // 1. Copy Header (6) + Logical Screen Descriptor (7)
            outMs.Write(src, 0, 13);
            byte packed = src[10];
            pos = 13;
            if ((packed & 0x80) != 0)
            {
                int gctSize = 3 * (1 << ((packed & 0x07) + 1));
                outMs.Write(src, pos, gctSize);
                pos += gctSize;
            }

            // 2. Inject NETSCAPE2.0 Infinite Loop Application Extension (19 bytes)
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
                if (intro == 0x3B) // Trailer
                {
                    outMs.WriteByte(0x3B);
                    break;
                }
                else if (intro == 0x21) // Extension
                {
                    byte label = src[pos + 1];
                    int start = pos;
                    pos += 2;
                    while (pos < src.Length)
                    {
                        int sz = src[pos++];
                        if (sz == 0) break;
                        pos += sz;
                    }
                    // Skip existing GCE (0xF9) and NETSCAPE blocks since we inject clean ones before each image
                    if (label != 0xF9 && label != 0xFF)
                        outMs.Write(src, start, pos - start);
                }
                else if (intro == 0x2C) // Image Descriptor
                {
                    int delay = (frameIdx < delaysCs.Length) ? delaysCs[frameIdx] : 10;
                    // Inject clean Graphic Control Extension (8 bytes: disposal=1, no transparency since opaque frame)
                    byte[] gce = new byte[]
                    {
                        0x21, 0xF9, 0x04, 0x04,
                        (byte)(delay & 0xFF), (byte)((delay >> 8) & 0xFF),
                        0x00, 0x00
                    };
                    outMs.Write(gce, 0, gce.Length);
                    frameIdx++;

                    int start = pos;
                    byte imgPacked = src[pos + 9];
                    pos += 10;
                    if ((imgPacked & 0x80) != 0)
                    {
                        int lctSize = 3 * (1 << ((imgPacked & 0x07) + 1));
                        pos += lctSize;
                    }
                    pos += 1; // LZW minimum code size
                    while (pos < src.Length)
                    {
                        int sz = src[pos++];
                        if (sz == 0) break;
                        pos += sz;
                    }
                    outMs.Write(src, start, pos - start);
                }
                else
                {
                    pos++;
                }
            }
            return outMs.ToArray();
        }
    }
}
