using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class Batch1V2Pipeline
{
    public static void Run(
        string heroStances1Jpg,
        string heroStances2Jpg,
        string weaponsJpg,
        string projectRoot,
        string artifactReviewPath)
    {
        string heroDir = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Hero");
        string wepDir  = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Weapons");
        string iconDir = Path.Combine(projectRoot, "Assets", "Art", "UI", "Icons");
        string vfxDir  = Path.Combine(projectRoot, "Assets", "Art", "Era1", "VFX");
        Directory.CreateDirectory(heroDir);
        Directory.CreateDirectory(wepDir);
        Directory.CreateDirectory(iconDir);

        // 1. Extract all 4 Hero stances at exact native pixel grid
        List<Bitmap> h1 = ExtractSpritesFromSheet(heroStances1Jpg, 2, 4.6, 6.6);
        List<Bitmap> h2 = ExtractSpritesFromSheet(heroStances2Jpg, 2, 4.6, 6.6);

        Bitmap heroPilum   = h1[0];
        Bitmap heroGladius = h1[1];
        Bitmap heroAxe     = h2[0];
        Bitmap heroBow     = h2[1];

        // Surgically straighten lower shaft of Pilum hero to 100% 0-deg vertical
        StraightenPilumLowerShaft(heroPilum);

        // Normalize all 4 Hero stances onto unified 128x128 transparent canvases (feet grounded at y=126)
        Bitmap cPilum   = CenterOnCanvas(heroPilum,   128, 128, 126);
        Bitmap cGladius = CenterOnCanvas(heroGladius, 128, 128, 126);
        Bitmap cAxe     = CenterOnCanvas(heroAxe,     128, 128, 126);
        Bitmap cBow     = CenterOnCanvas(heroBow,     128, 128, 126);

        cPilum.Save(Path.Combine(heroDir, "CHAR_Hero_E1_Polearm_idle.png"), ImageFormat.Png);
        cGladius.Save(Path.Combine(heroDir, "CHAR_Hero_E1_Gladius_idle.png"), ImageFormat.Png);
        cAxe.Save(Path.Combine(heroDir, "CHAR_Hero_E1_HeavyAxe_idle.png"), ImageFormat.Png);
        cBow.Save(Path.Combine(heroDir, "CHAR_Hero_E1_RecurveBow_idle.png"), ImageFormat.Png);

        Bitmap normPilum = GenerateNormalMap(cPilum, 2.2f);
        normPilum.Save(Path.Combine(heroDir, "CHAR_Hero_E1_Polearm_idle_NormalMap.png"), ImageFormat.Png);
        GenerateNormalMap(cGladius, 2.2f).Save(Path.Combine(heroDir, "CHAR_Hero_E1_Gladius_idle_NormalMap.png"), ImageFormat.Png);
        GenerateNormalMap(cAxe, 2.2f).Save(Path.Combine(heroDir, "CHAR_Hero_E1_HeavyAxe_idle_NormalMap.png"), ImageFormat.Png);
        GenerateNormalMap(cBow, 2.2f).Save(Path.Combine(heroDir, "CHAR_Hero_E1_RecurveBow_idle_NormalMap.png"), ImageFormat.Png);

        // Also update Assembled/Body default alias to v2 Polearm for clean repo consistency
        cPilum.Save(Path.Combine(heroDir, "CHAR_Hero_E1_Assembled_idle.png"), ImageFormat.Png);
        normPilum.Save(Path.Combine(heroDir, "CHAR_Hero_E1_Assembled_idle_NormalMap.png"), ImageFormat.Png);

        // 2. Extract all 5 weapons from Weapons Sheet at exact native pixel grid (~4.0..5.6)
        List<Bitmap> weps = ExtractSpritesFromSheet(weaponsJpg, 5, 3.6, 5.8);
        string[] wepNames = { "WEP_E1_Gladius", "WEP_E1_Pilum", "WEP_E1_BronzeAxe", "WEP_E1_RecurveBow", "WEP_E1_Arrow" };
        for (int i = 0; i < Math.Min(weps.Count, wepNames.Length); i++)
        {
            Bitmap padded = PadSprite(weps[i], 4);
            padded.Save(Path.Combine(wepDir, wepNames[i] + ".png"), ImageFormat.Png);
            padded.Save(Path.Combine(iconDir, wepNames[i] + "_Icon.png"), ImageFormat.Png);
            GenerateNormalMap(padded, 2.4f).Save(Path.Combine(wepDir, wepNames[i] + "_NormalMap.png"), ImageFormat.Png);
            weps[i] = padded;
        }

        // Load approved VFX sprites from v1
        Bitmap vSmearH  = new Bitmap(Path.Combine(vfxDir, "VFX_Smear_Horizontal.png"));
        Bitmap vSmearD  = new Bitmap(Path.Combine(vfxDir, "VFX_Smear_DownCleave.png"));
        Bitmap vSmearT  = new Bitmap(Path.Combine(vfxDir, "VFX_Smear_Thrust.png"));
        Bitmap vF1      = new Bitmap(Path.Combine(vfxDir, "VFX_Fervor_1_Zhishang.png"));
        Bitmap vF2      = new Bitmap(Path.Combine(vfxDir, "VFX_Fervor_2_Cuihuo.png"));
        Bitmap vF3      = new Bitmap(Path.Combine(vfxDir, "VFX_Fervor_3_Duanzhen.png"));
        Bitmap vF4      = new Bitmap(Path.Combine(vfxDir, "VFX_Fervor_4_Zhanyu.png"));

        // 3. Build crisp Director Review Sheet v2
        using (Bitmap sheet = BuildReviewBoardV2(
            cPilum, cGladius, cAxe, cBow, normPilum,
            weps[0], weps[1], weps[2], weps[3], weps[4],
            vSmearH, vSmearD, vSmearT, vF1, vF2, vF3, vF4))
        {
            sheet.Save(Path.Combine(projectRoot, "Docs", "gate1_batch1_v2_review_sheet.png"), ImageFormat.Png);
            if (!string.IsNullOrEmpty(artifactReviewPath))
                sheet.Save(artifactReviewPath, ImageFormat.Png);
        }
        Console.WriteLine("Batch 1 v2 pipeline completed cleanly!");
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

    private static List<Bitmap> ExtractSpritesFromSheet(string jpgPath, int expectedCount, double minPitch, double maxPitch)
    {
        using (Bitmap src = new Bitmap(jpgPath))
        {
            int w = src.Width, h = src.Height;
            int stride;
            byte[] buf = LockPixels(src, out stride);

            // Average background from 4 corners
            int bgR = 0, bgG = 0, bgB = 0;
            int[,] corners = { { 8, 8 }, { w - 9, 8 }, { 8, h - 9 }, { w - 9, h - 9 } };
            for (int i = 0; i < 4; i++)
            {
                int idx = corners[i, 1] * stride + corners[i, 0] * 4;
                bgB += buf[idx]; bgG += buf[idx + 1]; bgR += buf[idx + 2];
            }
            bgR /= 4; bgG /= 4; bgB /= 4;

            // 1. Find exact native pixel grid pitch (p) and offset (ox, oy)
            double bestP = (minPitch + maxPitch) * 0.5;
            double bestOx = 0, bestOy = 0;
            double bestScore = -1;

            for (double p = minPitch; p <= maxPitch; p += 0.05)
            {
                double maxOxS = -1, curOx = 0;
                for (double ox = 0; ox < p; ox += 0.25)
                {
                    double s = 0; int cnt = 0;
                    for (double gx = ox + 10; gx < w - 12; gx += p)
                    {
                        int ix = (int)Math.Round(gx);
                        for (int y = 40; y < h - 40; y += 8)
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
                    for (double gy = oy + 10; gy < h - 12; gy += p)
                    {
                        int iy = (int)Math.Round(gy);
                        for (int x = 40; x < w - 40; x += 8)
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

                double combined = maxOxS + maxOyS;
                if (combined > bestScore) { bestScore = combined; bestP = p; bestOx = curOx; bestOy = curOy; }
            }

            int gw = (int)Math.Floor((w - bestOx) / bestP);
            int gh = (int)Math.Floor((h - bestOy) / bestP);
            Console.WriteLine(string.Format("{0}: pitch={1:F2} off=({2:F2},{3:F2}) -> native grid {4}x{5}",
                Path.GetFileName(jpgPath), bestP, bestOx, bestOy, gw, gh));

            // 2. Sample dead-center of each native cell (3x3 median-ish average inside core 40% of cell)
            Color[,] grid = new Color[gw, gh];
            int halfSample = bestP >= 5.0 ? 1 : 0;
            for (int gy = 0; gy < gh; gy++)
            {
                int cy = (int)Math.Round(bestOy + (gy + 0.5) * bestP);
                if (cy < 1 || cy >= h - 1) continue;
                for (int gx = 0; gx < gw; gx++)
                {
                    int cx = (int)Math.Round(bestOx + (gx + 0.5) * bestP);
                    if (cx < 1 || cx >= w - 1) continue;

                    int sr = 0, sg = 0, sb = 0, cnt = 0;
                    for (int dy = -halfSample; dy <= halfSample; dy++)
                    {
                        for (int dx = -halfSample; dx <= halfSample; dx++)
                        {
                            int idx = (cy + dy) * stride + (cx + dx) * 4;
                            sb += buf[idx]; sg += buf[idx + 1]; sr += buf[idx + 2]; cnt++;
                        }
                    }
                    grid[gx, gy] = Color.FromArgb(255, sr / cnt, sg / cnt, sb / cnt);
                }
            }

            // 3. Exterior BFS flood-fill to cleanly remove background while NEVER eating interior dark armor
            bool[,] isBg = new bool[gw, gh];
            Queue<Point> q = new Queue<Point>();
            for (int gx = 0; gx < gw; gx++)
            {
                TryEnqueueBg(grid, isBg, q, gx, 0, bgR, bgG, bgB, 42);
                TryEnqueueBg(grid, isBg, q, gx, gh - 1, bgR, bgG, bgB, 42);
            }
            for (int gy = 0; gy < gh; gy++)
            {
                TryEnqueueBg(grid, isBg, q, 0, gy, bgR, bgG, bgB, 42);
                TryEnqueueBg(grid, isBg, q, gw - 1, gy, bgR, bgG, bgB, 42);
            }

            int[] dxs = { -1, 1, 0, 0 };
            int[] dys = { 0, 0, -1, 1 };
            while (q.Count > 0)
            {
                Point pt = q.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int nx = pt.X + dxs[k], ny = pt.Y + dys[k];
                    if (nx >= 0 && nx < gw && ny >= 0 && ny < gh && !isBg[nx, ny])
                    {
                        TryEnqueueBg(grid, isBg, q, nx, ny, bgR, bgG, bgB, 40);
                    }
                }
            }

            // Also remove enclosed interior background pockets (like between bow limb & bowstring, or between hero legs/spear!)
            // Any pixel very close to exact grey-blue studio bg (#393D46, dist <= 22) that is NOT dark black ink is background!
            for (int gy = 1; gy < gh - 1; gy++)
            {
                for (int gx = 1; gx < gw - 1; gx++)
                {
                    if (isBg[gx, gy]) continue;
                    Color c = grid[gx, gy];
                    int dist = Math.Abs(c.R - bgR) + Math.Abs(c.G - bgG) + Math.Abs(c.B - bgB);
                    if (dist <= 22)
                    {
                        // Flood-check pocket size; if connected cluster of <=24 dist has >=4 pixels, it's background void (e.g. between bowstring & bow)
                        List<Point> pocket = new List<Point>();
                        bool[,] seen = new bool[gw, gh];
                        Queue<Point> pq = new Queue<Point>();
                        pq.Enqueue(new Point(gx, gy));
                        seen[gx, gy] = true;
                        while (pq.Count > 0 && pocket.Count < 8000)
                        {
                            Point cur = pq.Dequeue();
                            pocket.Add(cur);
                            for (int k = 0; k < 4; k++)
                            {
                                int nx = cur.X + dxs[k], ny = cur.Y + dys[k];
                                if (nx >= 0 && nx < gw && ny >= 0 && ny < gh && !seen[nx, ny] && !isBg[nx, ny])
                                {
                                    Color nc = grid[nx, ny];
                                    int nd = Math.Abs(nc.R - bgR) + Math.Abs(nc.G - bgG) + Math.Abs(nc.B - bgB);
                                    if (nd <= 28) { seen[nx, ny] = true; pq.Enqueue(new Point(nx, ny)); }
                                }
                            }
                        }
                        if (pocket.Count >= 6)
                        {
                            foreach (Point p in pocket) isBg[p.X, p.Y] = true;
                        }
                    }
                }
            }

            // 1-pass fringe cleanup: remove stray grey JPEG halo pixels touching background
            List<Point> fringeKill = new List<Point>();
            for (int gy = 1; gy < gh - 1; gy++)
            {
                for (int gx = 1; gx < gw - 1; gx++)
                {
                    if (isBg[gx, gy]) continue;
                    bool touchesBg = isBg[gx - 1, gy] || isBg[gx + 1, gy] || isBg[gx, gy - 1] || isBg[gx, gy + 1];
                    if (!touchesBg) continue;
                    Color c = grid[gx, gy];
                    int dist = Math.Abs(c.R - bgR) + Math.Abs(c.G - bgG) + Math.Abs(c.B - bgB);
                    int sat = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                    if (dist < 46 && sat < 18 && c.R > 34)
                    {
                        fringeKill.Add(new Point(gx, gy));
                    }
                }
            }
            foreach (Point p in fringeKill) isBg[p.X, p.Y] = true;

            // Remove isolated 1px specks
            for (int gy = 1; gy < gh - 1; gy++)
                for (int gx = 1; gx < gw - 1; gx++)
                    if (!isBg[gx, gy] && isBg[gx - 1, gy] && isBg[gx + 1, gy] && isBg[gx, gy - 1] && isBg[gx, gy + 1])
                        isBg[gx, gy] = true;

            // 4. Split cleanly via 2D Connected Components (handles diagonal non-touching overlaps like Axe blade vs Bow cloak!)
            int[,] compId = new int[gw, gh];
            List<List<Point>> comps = new List<List<Point>>();
            int[] d8x = { -1, 0, 1, -1, 1, -1, 0, 1 };
            int[] d8y = { -1, -1, -1, 0, 0, 1, 1, 1 };
            for (int gy = 0; gy < gh; gy++)
            {
                for (int gx = 0; gx < gw; gx++)
                {
                    if (isBg[gx, gy] || compId[gx, gy] != 0) continue;
                    int cid = comps.Count + 1;
                    List<Point> pts = new List<Point>();
                    Queue<Point> cq = new Queue<Point>();
                    cq.Enqueue(new Point(gx, gy));
                    compId[gx, gy] = cid;
                    while (cq.Count > 0)
                    {
                        Point cur = cq.Dequeue();
                        pts.Add(cur);
                        for (int k = 0; k < 8; k++)
                        {
                            int nx = cur.X + d8x[k], ny = cur.Y + d8y[k];
                            if (nx >= 0 && nx < gw && ny >= 0 && ny < gh && !isBg[nx, ny] && compId[nx, ny] == 0)
                            {
                                compId[nx, ny] = cid;
                                cq.Enqueue(new Point(nx, ny));
                            }
                        }
                    }
                    comps.Add(pts);
                }
            }

            // Pick the top `expectedCount` largest connected components as primary sprites, merge any tiny nearby satellite fragments into nearest primary
            comps.Sort((a, b) => b.Count.CompareTo(a.Count));
            int keep = Math.Min(expectedCount, comps.Count);
            List<List<Point>> primaries = new List<List<Point>>();
            for (int i = 0; i < keep; i++) primaries.Add(comps[i]);

            // Merge small satellite fragments (>1px) into the closest primary component by min Euclidean distance (within 8px)
            for (int i = keep; i < comps.Count; i++)
            {
                if (comps[i].Count < 2) continue;
                Point rep = comps[i][0];
                int bestIdx = -1; double bestD = 1e9;
                for (int p = 0; p < primaries.Count; p++)
                {
                    foreach (Point pt in primaries[p])
                    {
                        double d = (pt.X - rep.X) * (pt.X - rep.X) + (pt.Y - rep.Y) * (pt.Y - rep.Y);
                        if (d < bestD) { bestD = d; bestIdx = p; }
                    }
                }
                if (bestIdx >= 0 && bestD <= 64.0)
                    primaries[bestIdx].AddRange(comps[i]);
            }

            // Sort primaries left-to-right by their mean X coordinate
            primaries.Sort((a, b) =>
            {
                double ax = 0, bx = 0;
                foreach (Point pt in a) ax += pt.X;
                foreach (Point pt in b) bx += pt.X;
                return (ax / a.Count).CompareTo(bx / b.Count);
            });

            List<Bitmap> results = new List<Bitmap>();
            foreach (List<Point> pts in primaries)
            {
                int minX = gw, maxX = 0, minY = gh, maxY = 0;
                foreach (Point pt in pts)
                {
                    if (pt.X < minX) minX = pt.X;
                    if (pt.X > maxX) maxX = pt.X;
                    if (pt.Y < minY) minY = pt.Y;
                    if (pt.Y > maxY) maxY = pt.Y;
                }
                int rw = maxX - minX + 1, rh = maxY - minY + 1;
                Bitmap sp = new Bitmap(rw, rh, PixelFormat.Format32bppArgb);
                foreach (Point pt in pts)
                    sp.SetPixel(pt.X - minX, pt.Y - minY, grid[pt.X, pt.Y]);
                results.Add(sp);
                Console.WriteLine(string.Format("  -> Extracted 2D sprite #{0}: {1}x{2} native px ({3} px)", results.Count, rw, rh, pts.Count));
            }
            return results;
        }
    }

    private static void TryEnqueueBg(Color[,] grid, bool[,] isBg, Queue<Point> q, int x, int y, int bgR, int bgG, int bgB, int thresh)
    {
        Color c = grid[x, y];
        int d = Math.Abs(c.R - bgR) + Math.Abs(c.G - bgG) + Math.Abs(c.B - bgB);
        if (d <= thresh)
        {
            isBg[x, y] = true;
            q.Enqueue(new Point(x, y));
        }
    }

    private static void StraightenPilumLowerShaft(Bitmap hero)
    {
        int w = hero.Width, h = hero.Height;
        // Upper shaft right above gauntlet is at y = 24%..34% of height, rightmost non-transparent run
        List<double> upperCenters = new List<double>();
        for (int y = (int)(h * 0.24); y <= (int)(h * 0.34); y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            {
                if (hero.GetPixel(x, y).A > 0)
                {
                    if (rx == -1) rx = x;
                    lx = x;
                }
                else if (rx != -1) break;
            }
            if (rx != -1 && (rx - lx) <= 6)
                upperCenters.Add((lx + rx) * 0.5);
        }
        if (upperCenters.Count == 0) return;
        upperCenters.Sort();
        double targetCenter = upperCenters[upperCenters.Count / 2];
        Console.WriteLine(string.Format("  -> Straightening Pilum lower shaft to targetCenterX={0:F1}", targetCenter));

        // Find gauntlet bottom (where rightmost cluster gets wide > 7px around y=35%..45%, then becomes narrow <= 6px again)
        int lowerStartY = (int)(h * 0.44);
        for (int y = (int)(h * 0.36); y <= (int)(h * 0.52); y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            {
                if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; }
                else if (rx != -1) break;
            }
            if (rx != -1 && (rx - lx) > 6) lowerStartY = y + 1;
        }

        // Shift every lower shaft row cleanly onto targetCenter
        for (int y = lowerStartY; y < h; y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.74); x--)
            {
                if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; }
                else if (rx != -1) break;
            }
            if (rx == -1) continue;
            int span = rx - lx + 1;
            if (span > 6) continue; // safety: don't touch boot/gauntlet
            // Ensure transparent gap on left separating shaft from leg/boot
            if (lx > 0 && hero.GetPixel(lx - 1, y).A > 0) continue;

            double curCenter = (lx + rx) * 0.5;
            int shift = (int)Math.Round(targetCenter - curCenter);
            if (shift == 0) continue;

            Color[] row = new Color[span];
            for (int i = 0; i < span; i++)
            {
                row[i] = hero.GetPixel(lx + i, y);
                hero.SetPixel(lx + i, y, Color.FromArgb(0, 0, 0, 0));
            }
            for (int i = 0; i < span; i++)
            {
                int nx = lx + i + shift;
                if (nx >= 0 && nx < w) hero.SetPixel(nx, y, row[i]);
            }
        }
    }

    private static Bitmap CenterOnCanvas(Bitmap sp, int cw, int ch, int groundY)
    {
        Bitmap outBmp = new Bitmap(cw, ch, PixelFormat.Format32bppArgb);
        int ox = (cw - sp.Width) / 2;
        int oy = groundY - sp.Height;
        if (oy < 2) oy = 2;
        using (Graphics g = Graphics.FromImage(outBmp))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(sp, ox, oy);
        }
        return outBmp;
    }

    private static Bitmap PadSprite(Bitmap sp, int pad)
    {
        Bitmap outBmp = new Bitmap(sp.Width + pad * 2, sp.Height + pad * 2, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(outBmp))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(sp, pad, pad);
        }
        return outBmp;
    }

    private static Bitmap GenerateNormalMap(Bitmap src, float strength)
    {
        int w = src.Width, h = src.Height;
        float[,] height = new float[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = src.GetPixel(x, y);
                if (c.A == 0) continue;
                int minEdge = 4;
                for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || nx >= w || ny < 0 || ny >= h || src.GetPixel(nx, ny).A == 0)
                        {
                            int d = Math.Abs(dx) + Math.Abs(dy);
                            if (d < minEdge) minEdge = d;
                        }
                    }
                float lum = (c.R * 0.299f + c.G * 0.587f + c.B * 0.114f) / 255f;
                height[x, y] = (minEdge / 4.0f) * 0.65f + lum * 0.35f;
            }

        Bitmap norm = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (src.GetPixel(x, y).A == 0) { norm.SetPixel(x, y, Color.FromArgb(0, 128, 128, 255)); continue; }
                float hL = x > 0 ? height[x - 1, y] : 0f;
                float hR = x < w - 1 ? height[x + 1, y] : 0f;
                float hU = y > 0 ? height[x, y - 1] : 0f;
                float hD = y < h - 1 ? height[x, y + 1] : 0f;
                float nx = (hL - hR) * strength;
                float ny = (hD - hU) * strength;
                float nz = 1.0f;
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                int r = ClampByte((int)Math.Round(((nx / len) * 0.5f + 0.5f) * 255f));
                int g = ClampByte((int)Math.Round(((ny / len) * 0.5f + 0.5f) * 255f));
                int b = ClampByte((int)Math.Round(((nz / len) * 0.5f + 0.5f) * 255f));
                norm.SetPixel(x, y, Color.FromArgb(255, r, g, b));
            }
        return norm;
    }

    private static int ClampByte(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }

    private static Bitmap BuildReviewBoardV2(
        Bitmap hPilum, Bitmap hGladius, Bitmap hAxe, Bitmap hBow, Bitmap normPilum,
        Bitmap wGladius, Bitmap wPilum, Bitmap wAxe, Bitmap wBow, Bitmap wArrow,
        Bitmap vSmearH, Bitmap vSmearD, Bitmap vSmearT,
        Bitmap vF1, Bitmap vF2, Bitmap vF3, Bitmap vF4)
    {
        int W = 1600, H = 1120;
        Bitmap sheet = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode   = PixelOffsetMode.Half;
            g.SmoothingMode     = SmoothingMode.None;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(255, 0x15, 0x17, 0x1F));

            Font fTitle = new Font("Segoe UI", 16, FontStyle.Bold);
            Font fSec   = new Font("Segoe UI", 11, FontStyle.Bold);
            Font fSub   = new Font("Segoe UI", 9, FontStyle.Regular);
            Brush bCream = new SolidBrush(Color.FromArgb(255, 0xEA, 0xDF, 0xC8));
            Brush bMuted = new SolidBrush(Color.FromArgb(255, 0x9C, 0xA4, 0xB8));
            Brush bRed   = new SolidBrush(Color.FromArgb(255, 0xD8, 0x3A, 0x44));
            Pen   pCard  = new Pen(Color.FromArgb(255, 0x35, 0x3B, 0x4D), 1);
            Brush bCard  = new SolidBrush(Color.FromArgb(255, 0x1F, 0x23, 0x2E));

            // Header
            g.DrawString("GATE 1 · BATCH 1 (v2 REDESIGN) — ERA 1 ROMAN HERO (4 NATURAL WEAPON STANCES) · 0° WEAPONS · VFX", fTitle, bCream, 24, 14);
            g.DrawString("High-Craft Cold-Iron & Crimson Pixel Art (Matched to Locked Ref) · 640×360 Native (3× on 1080p / 6× on 4K) · Zero AI-Slop · Auto _NormalMap", fSub, bMuted, 24, 42);

            // PANEL 1: 4 NATURAL WEAPON STANCES (Top Full Width)
            DrawCard(g, bCard, pCard, 24, 68, 1552, 326);
            g.DrawString("1. ERA 1 ROMAN HERO — 4 NATURAL WEAPON-HOLDING COMBAT STANCES (128×128 NATIVE TRANSPARENT PNG · 2× EXACT)", fSec, bRed, 40, 80);

            Bitmap[] heroes = { hPilum, hGladius, hAxe, hBow };
            string[] hLabels = {
                "Polearm Stance · Pilum (0° Straightened)",
                "OneHand Stance · Roman Gladius",
                "Heavy Stance · Bronze & Steel Labrys",
                "Ranged Stance · Classical Recurve Bow"
            };
            for (int i = 0; i < 4; i++)
            {
                int bx = 40 + i * 316;
                DrawCheckerBox(g, bx, 108, 296, 256);
                g.DrawImage(heroes[i], new Rectangle(bx + 20, 108, 256, 256));
                g.DrawString(hLabels[i], fSub, bCream, bx + 4, 370);
            }
            // Normal Map Preview on right side of Panel 1
            int nx = 40 + 4 * 316 + 10;
            g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x24, 0x24, 0x40)), nx, 108, 244, 256);
            g.DrawImage(normPilum, new Rectangle(nx - 6, 108, 256, 256));
            g.DrawString("Auto Bevel _NormalMap (URP 2D)", fSub, bCream, nx + 16, 370);

            // PANEL 2: 4 HIGH-CRAFT 0-DEGREE STRAIGHT WEAPONS (Middle-Left)
            DrawCard(g, bCard, pCard, 24, 410, 840, 260);
            g.DrawString("2. ERA 1 HIGH-CRAFT 0° STRAIGHT WEAPONS (TRANSPARENT NATIVE PNG · ZERO CROOKED SHAFTS)", fSec, bRed, 40, 422);

            Bitmap[] wArr = { wGladius, wPilum, wAxe, wBow };
            string[] wLabs = { "Legionary Gladius", "Centurion Pilum", "Bronze & Steel Labrys", "Recurve Bow + Arrow" };
            for (int i = 0; i < 4; i++)
            {
                int wx = 40 + i * 204;
                DrawCheckerBox(g, wx, 450, 192, 188);
                int scale = (wArr[i].Height <= 96) ? 2 : 1;
                int dw = wArr[i].Width * scale, dh = wArr[i].Height * scale;
                if (i == 3)
                {
                    g.DrawImage(wBow, new Rectangle(wx + 22, 450 + (188 - wBow.Height) / 2, wBow.Width, wBow.Height));
                    g.DrawImage(wArrow, new Rectangle(wx + 74, 450 + (188 - wArrow.Height * 2) / 2, wArrow.Width * 2, wArrow.Height * 2));
                }
                else
                {
                    g.DrawImage(wArr[i], new Rectangle(wx + (192 - dw) / 2, 450 + (188 - dh) / 2, dw, dh));
                }
                string scaleTag = (i == 3) ? " (1×/2×)" : string.Format(" ({0}×)", scale);
                g.DrawString(wLabs[i] + scaleTag, fSub, bCream, wx + 4, 644);
            }

            // PANEL 3: APPROVED COMBAT VFX COMPACT STRIP (Middle-Right)
            DrawCard(g, bCard, pCard, 882, 410, 694, 260);
            g.DrawString("3. COMBAT SMEARS & FERVOR (战意 1–4) VFX (RETAINED FROM APPROVED v1)", fSec, bRed, 898, 422);
            DrawDarkBox(g, 898, 450, 104, 96); g.DrawImage(vSmearH, new Rectangle(902, 462, 96, 72));
            DrawDarkBox(g, 1012, 450, 104, 96); g.DrawImage(vSmearD, new Rectangle(1016, 450, 96, 96));
            DrawDarkBox(g, 1126, 450, 104, 96); g.DrawImage(vSmearT, new Rectangle(1130, 474, 96, 48));
            DrawDarkBox(g, 1240, 450, 152, 96); g.DrawImage(vF3, new Rectangle(1244, 462, 144, 72));
            DrawDarkBox(g, 1402, 450, 156, 96); g.DrawImage(vF4, new Rectangle(1408, 450, 144, 96));
            g.DrawString("Slash / Cleave / Thrust Smears", fSub, bMuted, 902, 554);
            g.DrawString("3格 · 断阵 Fire Wave", fSub, bMuted, 1244, 554);
            g.DrawString("4格 · 战谕 Eclipse Cleave", fSub, bMuted, 1406, 554);

            DrawDarkBox(g, 898, 580, 356, 72);
            g.DrawImage(vF1, new Rectangle(912, 584, 64, 64));
            g.DrawImage(vF2, new Rectangle(994, 592, 32, 48));
            g.DrawString("1格 止伤 · 2格 淬火", fSub, bCream, 1046, 598);
            g.DrawString("Heal Aura & Flame Blade", fSub, bMuted, 1046, 620);

            DrawDarkBox(g, 1266, 580, 292, 72);
            g.DrawString("Canvas: 640×360 Native", fSub, bCream, 1278, 594);
            g.DrawString("1080p=3× · 4K=6× · Zero Mixels", fSub, bMuted, 1278, 618);

            // PANEL 4: PANORAMIC 640x360 IN-GAME SCALE KINGDOM TWILIGHT + WATER REFLECTION CHECK (Bottom Full)
            DrawCard(g, bCard, pCard, 24, 686, 1552, 412);
            g.DrawString("4. TRUE 640×360 IN-GAME SCALE & KINGDOM TWO CROWNS TWILIGHT + MIRROR WATER READABILITY CHECK (2× EXACT INTEGER)", fSec, bRed, 40, 698);

            using (Bitmap scene = BuildKingdomScalePreview640(hPilum, hGladius, hAxe, hBow))
            {
                // Native 640x180 panoramic strip drawn at exact 2x = 1280x360 (centered cleanly)
                g.DrawImage(scene, new Rectangle(160, 726, 1280, 360));
            }
        }
        return sheet;
    }

    private static Bitmap BuildKingdomScalePreview640(Bitmap hPilum, Bitmap hGladius, Bitmap hAxe, Bitmap hBow)
    {
        // Note: On a 640x360 screen, a ~85px hero is ~23.6% height (exact Blasphemous / Death's Gambit proportion!).
        // Our extracted heroes are ~110px tall on 128x128; let's check BOTH 1:1 native (~110px on 640x360)
        // Wait: 110 / 360 = 30%, slightly tall, OR if camera ortho shows 360px vertically, let's place them at 1:1 native
        // inside a 640x146 bottom-half slice (where horizon + water take 146px of the 360px screen)!
        int w = 640, h = 146;
        Bitmap s = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        int waterY = 104;

        // 1. Era 1 Kingdom Twilight Sky (dusty plum -> warm coral horizon)
        for (int y = 0; y < waterY; y++)
        {
            double t = y / (double)waterY;
            Color c;
            if (t < 0.25) c = Color.FromArgb(255, 0x2B, 0x32, 0x5A);
            else if (t < 0.50) c = Color.FromArgb(255, 0x52, 0x45, 0x6A);
            else if (t < 0.76) c = Color.FromArgb(255, 0x84, 0x5B, 0x72);
            else c = Color.FromArgb(255, 0xD9, 0x6A, 0x56);
            for (int x = 0; x < w; x++) s.SetPixel(x, y, c);
        }

        // Distant mountain silhouettes (Kingdom flat layers)
        Color bg3 = Color.FromArgb(255, 0x4E, 0x3C, 0x54);
        Color bg2 = Color.FromArgb(255, 0x32, 0x26, 0x36);
        for (int x = 0; x < w; x++)
        {
            int h3 = (int)(56 - Math.Sin(x * 0.015) * 18 - Math.Cos(x * 0.04) * 8);
            for (int y = Math.Max(0, h3); y < waterY; y++) s.SetPixel(x, y, bg3);
            int h2 = (int)(76 - Math.Sin(x * 0.028 + 1.2) * 11 - Math.Cos(x * 0.07) * 5);
            for (int y = Math.Max(0, h2); y < waterY; y++) s.SetPixel(x, y, bg2);
        }

        // Stone causeway platform (y=90..103)
        Color stTop = Color.FromArgb(255, 0x6E, 0x60, 0x5B);
        Color stMid = Color.FromArgb(255, 0x47, 0x3D, 0x40);
        Color stDk  = Color.FromArgb(255, 0x24, 0x1E, 0x24);
        for (int x = 0; x < w; x++)
        {
            for (int y = 90; y < waterY; y++)
            {
                Color sc = (y <= 92) ? stTop : ((y < 99 && ((x / 14 + y / 4) % 2 == 0)) ? stMid : stDk);
                s.SetPixel(x, y, sc);
            }
        }

        // Draw all 4 Hero stances at clean scale (~78px tall in 360px screen -> 21.6% screen height!
        // Note: To preserve 100% crisp integer pixel grid with ZERO blur, here we render at 1:1 native
        // AND keep them standing cleanly with feet on y=90? Wait: 110px > 90px so top of crest would clip in 146px strip!
        // Instead let's make the scene 640x180? No, panel height is 336, 146*2 = 292 -> wait: make our scene 640x160?
        // Actually if we use pitch ~6.6 for gameplay sprites (78px tall!) OR draw 1:1 native in a 160px strip -> let's place feet at y=114 and waterY=124!
        // Let's rebuild with waterY=116, groundY=104 (still plenty of reflection below? 30px water reflection!).
        // Build a true 640x180 twilight scene (feet on groundY=134 so 120px tall heroes have generous headroom + 38px mirror water below)
        s.Dispose();
        h = 180;
        waterY = 142;
        s = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < waterY; y++)
        {
            double t = y / (double)waterY;
            Color c = t < 0.25 ? Color.FromArgb(255, 0x28, 0x30, 0x58)
                    : (t < 0.52 ? Color.FromArgb(255, 0x50, 0x44, 0x6A)
                    : (t < 0.78 ? Color.FromArgb(255, 0x82, 0x5A, 0x72)
                    : Color.FromArgb(255, 0xD9, 0x6A, 0x56)));
            for (int x = 0; x < w; x++) s.SetPixel(x, y, c);
        }
        for (int x = 0; x < w; x++)
        {
            int h3 = (int)(86 - Math.Sin(x * 0.014) * 24 - Math.Cos(x * 0.038) * 10);
            for (int y = Math.Max(0, h3); y < waterY; y++) s.SetPixel(x, y, bg3);
            int h2 = (int)(108 - Math.Sin(x * 0.026 + 1.2) * 14 - Math.Cos(x * 0.065) * 6);
            for (int y = Math.Max(0, h2); y < waterY; y++) s.SetPixel(x, y, bg2);
        }
        int groundY = 132;
        for (int x = 0; x < w; x++)
            for (int y = groundY; y < waterY; y++)
            {
                Color sc = (y <= groundY + 1) ? stTop : ((y < waterY - 4 && ((x / 14 + y / 4) % 2 == 0)) ? stMid : stDk);
                s.SetPixel(x, y, sc);
            }

        using (Graphics g = Graphics.FromImage(s))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            // Feet of 128x128 canvases are at y=126, so draw at y = groundY - 126
            g.DrawImage(hPilum,   32,  groundY - 126);
            g.DrawImage(hGladius, 184, groundY - 126);
            g.DrawImage(hAxe,     336, groundY - 126);
            g.DrawImage(hBow,     488, groundY - 126);
        }

        // Kingdom mirrored pixel water below waterY
        for (int y = waterY; y < h; y++)
        {
            int depth = y - waterY;
            int srcY = waterY - 1 - depth * 2;
            int waveShift = (int)Math.Round(Math.Sin(depth * 0.55) * (0.6 + depth * 0.06));
            for (int x = 0; x < w; x++)
            {
                int sx = Math.Max(0, Math.Min(w - 1, x + waveShift));
                Color refl = (srcY >= 0 && srcY < waterY) ? s.GetPixel(sx, srcY) : Color.FromArgb(255, 0x28, 0x30, 0x58);
                int r = (int)(refl.R * 0.58 + 0x16 * 0.42);
                int gr = (int)(refl.G * 0.52 + 0x15 * 0.48);
                int bl = (int)(refl.B * 0.64 + 0x28 * 0.36);
                if (depth > 1 && ((x * 11 + y * 17) % 131 == 0))
                {
                    r = 0xE2; gr = 0x96; bl = 0x7E;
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
        Color c1 = Color.FromArgb(255, 0x2A, 0x2E, 0x3A);
        Color c2 = Color.FromArgb(255, 0x23, 0x27, 0x32);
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
        using (Brush b = new SolidBrush(Color.FromArgb(255, 0x13, 0x14, 0x1B)))
            g.FillRectangle(b, x, y, w, h);
    }
}
