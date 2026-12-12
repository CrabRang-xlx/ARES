using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class ExtractEra1ArtKits
{
    private sealed class Img
    {
        public readonly int W;
        public readonly int H;
        public readonly byte[] Bgra;

        public Img(int w, int h)
        {
            W = w;
            H = h;
            Bgra = new byte[w * h * 4];
        }

        public static Img FromFile(string path)
        {
            using (Bitmap src = new Bitmap(path))
            {
                Bitmap bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.DrawImage(src, 0, 0, src.Width, src.Height);
                }

                try
                {
                    Img img = new Img(bmp.Width, bmp.Height);
                    BitmapData data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        Marshal.Copy(data.Scan0, img.Bgra, 0, img.Bgra.Length);
                    }
                    finally
                    {
                        bmp.UnlockBits(data);
                    }
                    return img;
                }
                finally
                {
                    bmp.Dispose();
                }
            }
        }

        public void SavePng(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
            {
                BitmapData data = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    Marshal.Copy(Bgra, 0, data.Scan0, Bgra.Length);
                }
                finally
                {
                    bmp.UnlockBits(data);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        public int Idx(int x, int y) { return (y * W + x) * 4; }
    }

    public static void Main(string[] args)
    {
        if (args == null || args.Length < 2)
        {
            throw new ArgumentException("Usage: ExtractEra1ArtKits <projectRoot> <artifactDir>");
        }

        string root = args[0];
        string artifactDir = args[1];
        string srcDir = Path.Combine(root, "main-ref", "era1_sheets");
        string outDir = Path.Combine(root, "Assets", "Art", "Era1", "Thermopylae");
        Directory.CreateDirectory(outDir);

        string skyCloudsPath = Path.Combine(srcDir, "gate1_batch4_sky_and_clouds_v1.jpg");
        string bg3Path = Path.Combine(srcDir, "gate1_batch4_bg3_mountains_v1.jpg");
        string foliagePath = Path.Combine(srcDir, "gate1_batch4_living_foliage_kit_v1.jpg");
        string kitPath = Path.Combine(srcDir, "gate1_batch2_thermopylae_kit_v1.jpg");

        var auditItems = new List<Tuple<string, Img>>();

        // 1. Sky + Drifting Clouds
        Img skySheet = Img.FromFile(skyCloudsPath);
        int greenSplitY = FindGreenBandStartY(skySheet);
        Console.WriteLine("Sky/Clouds green split Y = " + greenSplitY);

        Img skyCrop = Crop(skySheet, 0, 0, skySheet.W, Math.Max(10, greenSplitY - 5));
        Img skyResampled = ResampleOpaque(skyCrop, 640, 270);
        MakeHorizontalSeamless(skyResampled, 28, false);
        SaveAsset(outDir, "BG_Sky_Twilight_Seamless.png", skyResampled, false);
        auditItems.Add(Tuple.Create("BG_Sky_Twilight_Seamless", skyResampled));

        Img cloudsCrop = Crop(skySheet, 0, greenSplitY + 4, skySheet.W, skySheet.H - (greenSplitY + 4));
        KeyGreenChroma(cloudsCrop);
        Rectangle cloudsBounds = FindAlphaBounds(cloudsCrop);
        Img cloudsTight = Crop(cloudsCrop, 0, Math.Max(0, cloudsBounds.Y - 4), cloudsCrop.W, Math.Min(cloudsCrop.H - Math.Max(0, cloudsBounds.Y - 4), cloudsBounds.Height + 8));
        Img cloudsHalf = ResampleKeyed(cloudsTight, 640, 144, 0.42f);
        DespillGreenGlobal(cloudsHalf);
        // Mirror-pair 640px + flipped 640px -> 1280x144 (80u) 100% mathematically seamless cloud bank with ZERO vertical seam!
        Img cloudsResampled = MirrorPairHorizontal(cloudsHalf);
        SaveAsset(outDir, "BG_Clouds_Drifting_Seamless.png", cloudsResampled, false);
        auditItems.Add(Tuple.Create("BG_Clouds_Drifting_Seamless", cloudsHalf));

        // 2. BG3 Kallidromos Mountains (Acropolis landmark + clean ridge tile)
        Img bg3Sheet = Img.FromFile(bg3Path);
        KeyGreenChroma(bg3Sheet);
        Rectangle bg3Bounds = FindAlphaBounds(bg3Sheet);
        int bg3Top = Math.Max(0, bg3Bounds.Y - 6);
        Img bg3Tight = Crop(bg3Sheet, 0, bg3Top, bg3Sheet.W, bg3Sheet.H - bg3Top);
        Img bg3Acropolis = ResampleKeyed(bg3Tight, 640, 176, 0.42f);
        DespillGreenGlobal(bg3Acropolis);
        MakeHorizontalSeamless(bg3Acropolis, 24, true);
        SaveAsset(outDir, "BG3_Kallidromos_Acropolis.png", bg3Acropolis, false);
        auditItems.Add(Tuple.Create("BG3_Kallidromos_Acropolis", bg3Acropolis));

        Img bg3Ridges = BuildNoTempleMountainVariant(bg3Acropolis);
        MakeHorizontalSeamless(bg3Ridges, 24, true);
        SaveAsset(outDir, "BG3_Kallidromos_Ridges.png", bg3Ridges, false);
        auditItems.Add(Tuple.Create("BG3_Kallidromos_Ridges", bg3Ridges));

        // 3. Living Foliage & Watchtower Kit (flat dark slate #24222E)
        Img foliageSheet = Img.FromFile(foliagePath);
        auditItems.Add(ExtractSlateSprite(foliageSheet, new Rectangle(0, 0, 430, 395), outDir, "BG2_Cypress_Single.png", 0, 124, true, 0, false, 0f));
        auditItems.Add(ExtractSlateSprite(foliageSheet, new Rectangle(430, 0, 450, 395), outDir, "BG2_Olive_Tree.png", 0, 96, true, 0, false, 0f));
        // Watchtower: only clear interior slate holes in the top 34% (open iron fire basket), keep stone doorways solid!
        auditItems.Add(ExtractSlateSprite(foliageSheet, new Rectangle(880, 0, 464, 395), outDir, "BG2_Watchtower.png", 0, 104, true, 3, true, 0.34f));
        auditItems.Add(ExtractSlateSprite(foliageSheet, new Rectangle(0, 395, 510, 361), outDir, "BG2_Ruined_Wall.png", 0, 64, true, 0, false, 0f));
        auditItems.Add(ExtractSlateSprite(foliageSheet, new Rectangle(510, 395, 310, 361), outDir, "BG2_Cypress_Cluster.png", 0, 126, true, 0, false, 0f));
        auditItems.Add(ExtractSlateSprite(foliageSheet, new Rectangle(820, 395, 524, 361), outDir, "BG3_Acropolis_Crest.png", 0, 96, false, 3, false, 0.50f));

        // 4. Modular Architecture, Statue, Brazier & Trireme Kit (flat dark slate #24222E)
        Img kitSheet = Img.FromFile(kitPath);

        // 4a. Stone Causeway Strip + 16x16 Seamless Tiles for Unity Tilemap
        Img causewayRoi = Crop(kitSheet, 40, 120, 535, 200);
        KeyDarkSlate(causewayRoi, 0, false, 0f);
        Rectangle cwBounds = FindAlphaBounds(causewayRoi);
        Img cwTight = Crop(causewayRoi, cwBounds.X, cwBounds.Y, cwBounds.Width, cwBounds.Height);
        // Stretch width slightly to exact 192px (12 tiles of 16px) and height 48px (3 tiles tall)
        Img cwStrip = ResampleKeyed(cwTight, 192, 48, 0.35f);
        MakeHorizontalSeamless(cwStrip, 16, true);
        SaveAsset(outDir, "TILE_Stone_Causeway_Strip.png", cwStrip, true);
        auditItems.Add(Tuple.Create("TILE_Stone_Causeway_Strip", cwStrip));

        // Slice 4 varied 16x16 top tiles + 4 mid masonry tiles + 2 deep cliff/seawall tiles
        ExtractCausewayTiles(cwStrip, outDir, auditItems);

        // 4b. Doric Archway (pillar ~100px = 2x Hero's 50px!; keep cleanly above Trireme sail!)
        auditItems.Add(ExtractSlateSprite(kitSheet, new Rectangle(580, 15, 325, 442), outDir, "PROP_Doric_Arch.png", 0, 124, true, 8, true, 1.0f));

        // 4c. Double-Tier Timber Scaffold (trim bottom to y=378 cleanly above Trireme sail!)
        auditItems.Add(ExtractSlateSprite(kitSheet, new Rectangle(950, 30, 370, 378), outDir, "PROP_Timber_Scaffold_2Tier.png", 0, 104, true, 3, true, 1.0f));

        // 4d. Statue of Ares Checkpoint (solid marble — outer flood-fill only!)
        auditItems.Add(ExtractSlateSprite(kitSheet, new Rectangle(55, 330, 255, 410), outDir, "PROP_Statue_Ares.png", 0, 88, true, 0, true, 0f));

        // 4e. Unlit Brazier Bowl (clear slate between tripod legs!)
        auditItems.Add(ExtractSlateSprite(kitSheet, new Rectangle(305, 550, 130, 190), outDir, "PROP_Brazier_Bowl.png", 0, 28, true, 4, true, 1.0f));

        // 4f. Trireme War Galley (start at y=432 to keep FULL mast & crimson sail yardarm; sample guaranteed slate bg from kitSheet(4,4)!)
        byte sheetBgB = kitSheet.Bgra[kitSheet.Idx(4, 4)];
        byte sheetBgG = kitSheet.Bgra[kitSheet.Idx(4, 4) + 1];
        byte sheetBgR = kitSheet.Bgra[kitSheet.Idx(4, 4) + 2];
        Img triremeRoi = Crop(kitSheet, 680, 432, 560, 312);
        MaskRectWithBg(triremeRoi, 0, 0, 215, 42, sheetBgR, sheetBgG, sheetBgB);
        RemoveStaticTriremeProwFire(triremeRoi, sheetBgR, sheetBgG, sheetBgB);
        KeyDarkSlate(triremeRoi, 4, true, 0.72f);
        Rectangle trBounds = FindAlphaBounds(triremeRoi);
        Img trTight = Crop(triremeRoi, trBounds.X, trBounds.Y, trBounds.Width, trBounds.Height);
        int trTargetW = 152;
        int trTargetH = Math.Max(16, (int)Math.Round((double)trTight.H * trTargetW / trTight.W));
        Img trFinal = ResampleKeyed(trTight, trTargetW, trTargetH, 0.38f);
        SaveAsset(outDir, "PROP_Trireme_Galley.png", trFinal, true);
        auditItems.Add(Tuple.Create("PROP_Trireme_Galley", trFinal));

        // 5. Render Visual Verification Contact Sheet (checkerboard + bright sky/magenta test strip)
        Img audit = BuildAuditContactSheet(auditItems);
        string docsAudit = Path.Combine(root, "Docs", "era1_extracted_kit_audit_v3.png");
        audit.SavePng(docsAudit);
        if (Directory.Exists(artifactDir))
        {
            audit.SavePng(Path.Combine(artifactDir, "era1_extracted_kit_audit_v3.png"));
        }

        Console.WriteLine("Extracted " + auditItems.Count + " formal Era 1 Thermopylae sprites + normal maps to " + outDir);
    }

    private static int FindGreenBandStartY(Img img)
    {
        for (int y = img.H / 4; y < img.H * 3 / 4; y++)
        {
            int greenCount = 0;
            for (int x = 0; x < img.W; x += 4)
            {
                int i = img.Idx(x, y);
                byte b = img.Bgra[i], g = img.Bgra[i + 1], r = img.Bgra[i + 2];
                if (g > 180 && r < 90 && b < 90) greenCount++;
            }
            if (greenCount > (img.W / 4) * 0.7f) return y;
        }
        return img.H / 2;
    }

    private static Img Crop(Img src, int x0, int y0, int w, int h)
    {
        x0 = Math.Max(0, Math.Min(src.W - 1, x0));
        y0 = Math.Max(0, Math.Min(src.H - 1, y0));
        w = Math.Max(1, Math.Min(src.W - x0, w));
        h = Math.Max(1, Math.Min(src.H - y0, h));
        Img dst = new Img(w, h);
        for (int y = 0; y < h; y++)
        {
            Buffer.BlockCopy(src.Bgra, src.Idx(x0, y0 + y), dst.Bgra, dst.Idx(0, y), w * 4);
        }
        return dst;
    }

    private static void KeyGreenChroma(Img img)
    {
        int w = img.W, h = img.H;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = img.Idx(x, y);
                int b = img.Bgra[i], g = img.Bgra[i + 1], r = img.Bgra[i + 2];
                int maxRB = Math.Max(r, b);
                int greenness = g - maxRB;
                if ((g > 95 && greenness > 26) || (g > 150 && greenness > 16) || (g > 60 && greenness > 36))
                {
                    img.Bgra[i + 3] = 0;
                }
            }
        }

        // Erode 1px greenish fringe adjacent to transparent pixels
        bool[] clearMask = new bool[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = img.Idx(x, y);
                if (img.Bgra[i + 3] == 0) continue;
                bool touchesAlpha =
                    (x > 0 && img.Bgra[img.Idx(x - 1, y) + 3] == 0) ||
                    (x < w - 1 && img.Bgra[img.Idx(x + 1, y) + 3] == 0) ||
                    (y > 0 && img.Bgra[img.Idx(x, y - 1) + 3] == 0) ||
                    (y < h - 1 && img.Bgra[img.Idx(x, y + 1) + 3] == 0);
                if (!touchesAlpha) continue;

                int b = img.Bgra[i], g = img.Bgra[i + 1], r = img.Bgra[i + 2];
                if (g > Math.Max(r, b) + 6)
                {
                    clearMask[y * w + x] = true;
                }
            }
        }
        for (int p = 0; p < clearMask.Length; p++)
        {
            if (clearMask[p]) img.Bgra[p * 4 + 3] = 0;
        }
    }

    private static void DespillGreenGlobal(Img img)
    {
        for (int i = 0; i < img.Bgra.Length; i += 4)
        {
            if (img.Bgra[i + 3] == 0) continue;
            int b = img.Bgra[i], g = img.Bgra[i + 1], r = img.Bgra[i + 2];
            int cap = Math.Max(r, b);
            if (g > cap)
            {
                // Twilight clouds & purple mountains never have bright green dominance
                int avg = (r + b) / 2;
                img.Bgra[i + 1] = (byte)Math.Min(g, Math.Min(cap, avg + 4));
            }
        }
    }

    private static void MaskRectWithBg(Img roi, int rx, int ry, int rw, int rh, byte bgR, byte bgG, byte bgB)
    {
        int x1 = Math.Min(roi.W, rx + rw);
        int y1 = Math.Min(roi.H, ry + rh);
        for (int y = Math.Max(0, ry); y < y1; y++)
        {
            for (int x = Math.Max(0, rx); x < x1; x++)
            {
                int i = roi.Idx(x, y);
                roi.Bgra[i] = bgB;
                roi.Bgra[i + 1] = bgG;
                roi.Bgra[i + 2] = bgR;
            }
        }
    }

    private static Img MirrorPairHorizontal(Img src)
    {
        int w = src.W, h = src.H;
        Img dst = new Img(w * 2, h);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int si = src.Idx(x, y);
                Buffer.BlockCopy(src.Bgra, si, dst.Bgra, dst.Idx(x, y), 4);
                Buffer.BlockCopy(src.Bgra, si, dst.Bgra, dst.Idx(w * 2 - 1 - x, y), 4);
            }
        }
        return dst;
    }

    private static void RemoveStaticTriremeProwFire(Img roi, byte bgR, byte bgG, byte bgB)
    {
        // On kitSheet (1344x756), ROI starts at (680, 432).
        // Prow fire sits around kitSheet x=[1068..1150], y=[515..606] => roi x=[388..470], y=[83..174]

        int xMin = Math.Min(roi.W - 1, 385);
        int xMax = Math.Min(roi.W - 1, 474);
        int yMin = Math.Min(roi.H - 1, 76);
        int yMax = Math.Min(roi.H - 1, 176);

        for (int y = yMin; y <= yMax; y++)
        {
            for (int x = xMin; x <= xMax; x++)
            {
                int i = roi.Idx(x, y);
                int b = roi.Bgra[i], g = roi.Bgra[i + 1], r = roi.Bgra[i + 2];
                // Keep dark iron bowl rim and wooden prow horn at right (x > 462 && y > 148)
                if (x > 462 && y > 148 && r < 140) continue;
                bool isWhiteYellowCore = (r > 135 && g > 115 && b > 60 && y <= 175);
                bool isBrightFlame = (r > 120 && r - b > 26 && g > 55);
                bool isWarmSparkOrGlow = (r > 72 && r - b > 18 && y <= 170);
                bool isOrangeHalo = (r > 56 && g > 40 && b < 58 && (r - b) > 12 && y <= 171 && x >= 395 && x <= 465);
                if (isWhiteYellowCore || isBrightFlame || isWarmSparkOrGlow || isOrangeHalo)
                {
                    roi.Bgra[i] = (byte)bgB;
                    roi.Bgra[i + 1] = (byte)bgG;
                    roi.Bgra[i + 2] = (byte)bgR;
                }
            }
        }
    }

    private static void KeyDarkSlate(Img img, int minInteriorHolePixels, bool aggressiveEdgeShave, float interiorMaxYFrac)
    {
        int w = img.W, h = img.H;
        // Sample background color median from 4 corners
        int[] samplesR = new int[16];
        int[] samplesG = new int[16];
        int[] samplesB = new int[16];
        int s = 0;
        int[] cx = { 2, 6, w - 3, w - 7 };
        int[] cy = { 2, 6, h - 3, h - 7 };
        foreach (int x in cx)
        {
            foreach (int y in cy)
            {
                int idx = img.Idx(Math.Max(0, Math.Min(w - 1, x)), Math.Max(0, Math.Min(h - 1, y)));
                samplesB[s] = img.Bgra[idx];
                samplesG[s] = img.Bgra[idx + 1];
                samplesR[s] = img.Bgra[idx + 2];
                s++;
            }
        }
        Array.Sort(samplesR);
        Array.Sort(samplesG);
        Array.Sort(samplesB);
        int bgR = samplesR[8], bgG = samplesG[8], bgB = samplesB[8];

        bool[] isBg = new bool[w * h];
        Queue<int> q = new Queue<int>();

        Func<int, int, bool> matchOuter = (px, py) =>
        {
            int idx = img.Idx(px, py);
            int b = img.Bgra[idx], g = img.Bgra[idx + 1], r = img.Bgra[idx + 2];
            int dr = r - bgR, dg = g - bgG, db = b - bgB;
            int dist2 = dr * dr + dg * dg + db * db;
            return dist2 <= 18 * 18 && (b >= r + 4 || dist2 <= 10 * 10);
        };

        for (int x = 0; x < w; x++)
        {
            if (matchOuter(x, 0)) { isBg[x] = true; q.Enqueue(x); }
            int btm = (h - 1) * w + x;
            if (!isBg[btm] && matchOuter(x, h - 1)) { isBg[btm] = true; q.Enqueue(btm); }
        }
        for (int y = 0; y < h; y++)
        {
            int l = y * w;
            if (!isBg[l] && matchOuter(0, y)) { isBg[l] = true; q.Enqueue(l); }
            int rIdx = y * w + (w - 1);
            if (!isBg[rIdx] && matchOuter(w - 1, y)) { isBg[rIdx] = true; q.Enqueue(rIdx); }
        }

        int[] dx4 = { -1, 1, 0, 0 };
        int[] dy4 = { 0, 0, -1, 1 };
        while (q.Count > 0)
        {
            int p = q.Dequeue();
            int px = p % w, py = p / w;
            for (int d = 0; d < 4; d++)
            {
                int nx = px + dx4[d], ny = py + dy4[d];
                if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                int np = ny * w + nx;
                if (isBg[np]) continue;
                if (matchOuter(nx, ny))
                {
                    isBg[np] = true;
                    q.Enqueue(np);
                }
            }
        }

        // Pass 2: Interior slate holes (ONLY when minInteriorHolePixels > 0, restricted to y <= interiorMaxY)
        int maxInteriorY = Math.Min(h - 1, (int)Math.Round(h * interiorMaxYFrac));
        if (minInteriorHolePixels > 0 && maxInteriorY > 1)
        {
            bool[] visited = new bool[w * h];
            List<int> comp = new List<int>();
            for (int y = 1; y < maxInteriorY; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    int start = y * w + x;
                    if (isBg[start] || visited[start]) continue;
                    if (!IsTightSlate(img, x, y, bgR, bgG, bgB)) continue;

                    comp.Clear();
                    q.Enqueue(start);
                    visited[start] = true;
                    while (q.Count > 0)
                    {
                        int p = q.Dequeue();
                        comp.Add(p);
                        int px = p % w, py = p / w;
                        for (int d = 0; d < 4; d++)
                        {
                            int nx = px + dx4[d], ny = py + dy4[d];
                            if (nx < 0 || nx >= w || ny < 0 || ny >= maxInteriorY) continue;
                            int np = ny * w + nx;
                            if (isBg[np] || visited[np]) continue;
                            if (IsTightSlate(img, nx, ny, bgR, bgG, bgB))
                            {
                                visited[np] = true;
                                q.Enqueue(np);
                            }
                        }
                    }

                    if (comp.Count >= minInteriorHolePixels)
                    {
                        foreach (int p in comp) isBg[p] = true;
                    }
                }
            }
        }

        for (int p = 0; p < isBg.Length; p++)
        {
            if (isBg[p]) img.Bgra[p * 4 + 3] = 0;
        }

        // Pass 3: 1px Edge De-Halo for JPEG purple-slate ringing around crisp silhouettes
        if (aggressiveEdgeShave)
        {
            bool[] shave = new bool[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int p = y * w + x;
                    if (isBg[p]) continue;
                    bool adj =
                        (x > 0 && isBg[p - 1]) || (x < w - 1 && isBg[p + 1]) ||
                        (y > 0 && isBg[p - w]) || (y < h - 1 && isBg[p + w]);
                    if (!adj) continue;
                    int idx = p * 4;
                    int b = img.Bgra[idx], g = img.Bgra[idx + 1], r = img.Bgra[idx + 2];
                    int dr = r - bgR, dg = g - bgG, db = b - bgB;
                    int dist2 = dr * dr + dg * dg + db * db;
                    if (dist2 <= 30 * 30 && b >= r + 4 && b >= g + 4)
                    {
                        shave[p] = true;
                    }
                }
            }
            for (int p = 0; p < shave.Length; p++)
            {
                if (shave[p]) img.Bgra[p * 4 + 3] = 0;
            }
        }
    }

    private static bool IsTightSlate(Img img, int x, int y, int bgR, int bgG, int bgB)
    {
        int idx = img.Idx(x, y);
        int b = img.Bgra[idx], g = img.Bgra[idx + 1], r = img.Bgra[idx + 2];
        int dr = r - bgR, dg = g - bgG, db = b - bgB;
        int dist2 = dr * dr + dg * dg + db * db;
        return dist2 <= 12 * 12 && b >= r + 7 && b >= g + 7;
    }

    private static Rectangle FindAlphaBounds(Img img)
    {
        int minX = img.W, minY = img.H, maxX = -1, maxY = -1;
        for (int y = 0; y < img.H; y++)
        {
            for (int x = 0; x < img.W; x++)
            {
                if (img.Bgra[img.Idx(x, y) + 3] > 0)
                {
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }
        }
        if (maxX < minX) return new Rectangle(0, 0, img.W, img.H);
        return new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static Img ResampleOpaque(Img src, int dstW, int dstH)
    {
        Img dst = new Img(dstW, dstH);
        double sx = (double)src.W / dstW;
        double sy = (double)src.H / dstH;
        for (int y = 0; y < dstH; y++)
        {
            int y0 = (int)Math.Floor(y * sy);
            int y1 = Math.Min(src.H, Math.Max(y0 + 1, (int)Math.Ceiling((y + 1) * sy)));
            for (int x = 0; x < dstW; x++)
            {
                int x0 = (int)Math.Floor(x * sx);
                int x1 = Math.Min(src.W, Math.Max(x0 + 1, (int)Math.Ceiling((x + 1) * sx)));
                long sr = 0, sg = 0, sb = 0, cnt = 0;
                for (int yy = y0; yy < y1; yy++)
                {
                    for (int xx = x0; xx < x1; xx++)
                    {
                        int i = src.Idx(xx, yy);
                        sb += src.Bgra[i];
                        sg += src.Bgra[i + 1];
                        sr += src.Bgra[i + 2];
                        cnt++;
                    }
                }
                int di = dst.Idx(x, y);
                dst.Bgra[di] = (byte)(sb / cnt);
                dst.Bgra[di + 1] = (byte)(sg / cnt);
                dst.Bgra[di + 2] = (byte)(sr / cnt);
                dst.Bgra[di + 3] = 255;
            }
        }
        return dst;
    }

    private static Img ResampleKeyed(Img src, int dstW, int dstH, float coverageThreshold)
    {
        Img dst = new Img(dstW, dstH);
        double sx = (double)src.W / dstW;
        double sy = (double)src.H / dstH;
        for (int y = 0; y < dstH; y++)
        {
            int y0 = (int)Math.Floor(y * sy);
            int y1 = Math.Min(src.H, Math.Max(y0 + 1, (int)Math.Ceiling((y + 1) * sy)));
            for (int x = 0; x < dstW; x++)
            {
                int x0 = (int)Math.Floor(x * sx);
                int x1 = Math.Min(src.W, Math.Max(x0 + 1, (int)Math.Ceiling((x + 1) * sx)));
                long sr = 0, sg = 0, sb = 0, opaqueCnt = 0, totalCnt = 0;
                for (int yy = y0; yy < y1; yy++)
                {
                    for (int xx = x0; xx < x1; xx++)
                    {
                        int i = src.Idx(xx, yy);
                        totalCnt++;
                        if (src.Bgra[i + 3] > 127)
                        {
                            sb += src.Bgra[i];
                            sg += src.Bgra[i + 1];
                            sr += src.Bgra[i + 2];
                            opaqueCnt++;
                        }
                    }
                }

                if (opaqueCnt > 0 && (float)opaqueCnt / totalCnt >= coverageThreshold)
                {
                    int di = dst.Idx(x, y);
                    dst.Bgra[di] = (byte)(sb / opaqueCnt);
                    dst.Bgra[di + 1] = (byte)(sg / opaqueCnt);
                    dst.Bgra[di + 2] = (byte)(sr / opaqueCnt);
                    dst.Bgra[di + 3] = 255;
                }
            }
        }
        return dst;
    }

    private static void MakeHorizontalSeamless(Img img, int blendW, bool respectAlpha)
    {
        if (blendW <= 0 || blendW * 2 >= img.W) return;
        byte[] copy = (byte[])img.Bgra.Clone();
        int w = img.W, h = img.H;
        for (int y = 0; y < h; y++)
        {
            for (int k = 0; k < blendW; k++)
            {
                float t = (float)(k + 1) / (blendW + 1); // 0..1 across right edge into left edge
                int lx = k;
                int rx = w - blendW + k;
                int li = (y * w + lx) * 4;
                int ri = (y * w + rx) * 4;

                if (respectAlpha)
                {
                    byte la = copy[li + 3];
                    byte ra = copy[ri + 3];
                    if (la == 0 && ra == 0) continue;
                    // Smoothly cross-blend heights & pixels across seam
                    float aBlend = ra * (1f - t) + la * t;
                    if (aBlend < 128f)
                    {
                        img.Bgra[ri + 3] = 0;
                        continue;
                    }
                    float wr = (ra > 0 ? (1f - t) : 0f);
                    float wl = (la > 0 ? t : 0f);
                    float wSum = Math.Max(0.0001f, wr + wl);
                    img.Bgra[ri] = (byte)Math.Round((copy[ri] * wr + copy[li] * wl) / wSum);
                    img.Bgra[ri + 1] = (byte)Math.Round((copy[ri + 1] * wr + copy[li + 1] * wl) / wSum);
                    img.Bgra[ri + 2] = (byte)Math.Round((copy[ri + 2] * wr + copy[li + 2] * wl) / wSum);
                    img.Bgra[ri + 3] = 255;
                }
                else
                {
                    for (int c = 0; c < 3; c++)
                    {
                        img.Bgra[ri + c] = (byte)Math.Round(copy[ri + c] * (1f - t) + copy[li + c] * t);
                    }
                    img.Bgra[ri + 3] = 255;
                }
            }
        }
    }

    private static Img BuildNoTempleMountainVariant(Img acropolis)
    {
        // Symmetric mirror of Parthenon-free left half [0..319] -> [639..320]:
        // Zero vertical cliff seam, exact matching left/right edge elevations with acropolis!
        int w = acropolis.W, h = acropolis.H;
        Img dst = new Img(w, h);
        int mid = w / 2;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int pickX = (x < mid) ? x : (w - 1 - x);
                Buffer.BlockCopy(acropolis.Bgra, acropolis.Idx(pickX, y), dst.Bgra, dst.Idx(x, y), 4);
            }
        }
        return dst;
    }

    private static Tuple<string, Img> ExtractSlateSprite(
        Img sheet, Rectangle roiRect, string outDir, string fileName,
        int targetW, int targetH, bool bakeNormal, int minInteriorHole, bool aggressiveShave, float interiorMaxYFrac)
    {
        Img roi = Crop(sheet, roiRect.X, roiRect.Y, roiRect.Width, roiRect.Height);
        KeyDarkSlate(roi, minInteriorHole, aggressiveShave, interiorMaxYFrac);
        Rectangle b = FindAlphaBounds(roi);
        Img tight = Crop(roi, b.X, b.Y, b.Width, b.Height);

        int outW, outH;
        if (targetW > 0 && targetH > 0) { outW = targetW; outH = targetH; }
        else if (targetH > 0) { outH = targetH; outW = Math.Max(8, (int)Math.Round((double)tight.W * targetH / tight.H)); }
        else { outW = targetW; outH = Math.Max(8, (int)Math.Round((double)tight.H * targetW / tight.W)); }

        Img resampled = ResampleKeyed(tight, outW, outH, 0.40f);
        SaveAsset(outDir, fileName, resampled, bakeNormal);
        return Tuple.Create(Path.GetFileNameWithoutExtension(fileName), resampled);
    }

    private static void ExtractCausewayTiles(Img strip, string outDir, List<Tuple<string, Img>> audit)
    {
        // strip is 192x48. Top ~6px has moss tufts; stone road surface starts around y=4..35; bottom is masonry edge.
        // Build 4 crisp 16x16 top causeway tiles (taking y=4..20, solid opaque stone + mossy top edge!)
        // and 4 16x16 lower masonry fill tiles (taking y=20..36, solid opaque!)
        // and 2 dark coastal seawall/bedrock foundation tiles (derived from strip darkened 48% for seawall depth!).
        int[] xStarts = { 0, 48, 96, 144 };
        for (int t = 0; t < 4; t++)
        {
            Img top = new Img(16, 16);
            Img mid = new Img(16, 16);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    int sx = (xStarts[t] + x) % strip.W;
                    // Top tile samples y=3..18; if transparent above stone cap, fill top moss/cap cleanly or keep crisp edge
                    int syTop = Math.Min(strip.H - 1, 3 + y);
                    int siTop = strip.Idx(sx, syTop);
                    int di = top.Idx(x, y);
                    if (strip.Bgra[siTop + 3] > 0)
                    {
                        Buffer.BlockCopy(strip.Bgra, siTop, top.Bgra, di, 4);
                    }
                    else if (y >= 4)
                    {
                        // Solid stone fill below y=4 so zero seams between tiles
                        int fallback = strip.Idx(sx, Math.Min(strip.H - 1, 14));
                        Buffer.BlockCopy(strip.Bgra, fallback, top.Bgra, di, 4);
                        top.Bgra[di + 3] = 255;
                    }

                    // Mid masonry tile: 100% solid opaque stone courses from y=19..34
                    int syMid = Math.Min(strip.H - 1, 18 + y);
                    int siMid = strip.Idx(sx, syMid);
                    if (strip.Bgra[siMid + 3] > 0)
                    {
                        Buffer.BlockCopy(strip.Bgra, siMid, mid.Bgra, di, 4);
                        mid.Bgra[di + 3] = 255;
                    }
                    else
                    {
                        int fallback = strip.Idx(sx, 22);
                        Buffer.BlockCopy(strip.Bgra, fallback, mid.Bgra, di, 4);
                        mid.Bgra[di + 3] = 255;
                    }
                }
            }

            string topName = "TILE_Causeway_Top_0" + (t + 1) + ".png";
            string midName = "TILE_Causeway_Fill_0" + (t + 1) + ".png";
            SaveAsset(outDir, topName, top, true);
            SaveAsset(outDir, midName, mid, true);
            if (t == 0)
            {
                audit.Add(Tuple.Create("TILE_Causeway_Top_01", top));
                audit.Add(Tuple.Create("TILE_Causeway_Fill_01", mid));
            }
        }

        // Deep seawall / wet cliff foundation tile (darkened stone Masonry with cool Aegean dusk tint)
        Img deep = new Img(16, 16);
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                int si = strip.Idx(32 + x, 20 + (y % 14));
                int di = deep.Idx(x, y);
                int b = (int)(strip.Bgra[si] * 0.56f + 10);
                int g = (int)(strip.Bgra[si + 1] * 0.46f + 4);
                int r = (int)(strip.Bgra[si + 2] * 0.44f + 4);
                deep.Bgra[di] = (byte)Math.Min(255, b);
                deep.Bgra[di + 1] = (byte)Math.Min(255, g);
                deep.Bgra[di + 2] = (byte)Math.Min(255, r);
                deep.Bgra[di + 3] = 255;
            }
        }
        SaveAsset(outDir, "TILE_Causeway_Seawall.png", deep, true);
        audit.Add(Tuple.Create("TILE_Causeway_Seawall", deep));
    }

    private static void SaveAsset(string outDir, string fileName, Img img, bool bakeNormal)
    {
        string path = Path.Combine(outDir, fileName);
        img.SavePng(path);
        if (bakeNormal)
        {
            Img nrm = BakeTangentNormalMap(img);
            string nrmName = Path.GetFileNameWithoutExtension(fileName) + "_NormalMap.png";
            nrm.SavePng(Path.Combine(outDir, nrmName));
        }
    }

    private static Img BakeTangentNormalMap(Img src)
    {
        int w = src.W, h = src.H;
        Img nrm = new Img(w, h);
        Func<int, int, float> sampleHeight = (x, y) =>
        {
            if (x < 0 || x >= w || y < 0 || y >= h) return 0f;
            int i = src.Idx(x, y);
            if (src.Bgra[i + 3] == 0) return 0f;
            float lum = (src.Bgra[i + 2] * 0.299f + src.Bgra[i + 1] * 0.587f + src.Bgra[i] * 0.114f) / 255f;
            return 0.35f + lum * 0.65f;
        };

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i = src.Idx(x, y);
                if (src.Bgra[i + 3] == 0)
                {
                    nrm.Bgra[i] = 255;
                    nrm.Bgra[i + 1] = 128;
                    nrm.Bgra[i + 2] = 128;
                    nrm.Bgra[i + 3] = 0;
                    continue;
                }

                float l = sampleHeight(x - 1, y);
                float r = sampleHeight(x + 1, y);
                float u = sampleHeight(x, y - 1);
                float d = sampleHeight(x, y + 1);
                float nx = (l - r) * 1.45f;
                float ny = (d - u) * 1.45f; // Unity tangent +Y is up
                float nz = 1.0f;
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= len; ny /= len; nz /= len;

                nrm.Bgra[i] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round((nz * 0.5f + 0.5f) * 255f)));
                nrm.Bgra[i + 1] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round((ny * 0.5f + 0.5f) * 255f)));
                nrm.Bgra[i + 2] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round((nx * 0.5f + 0.5f) * 255f)));
                nrm.Bgra[i + 3] = 255;
            }
        }
        return nrm;
    }

    private static Img BuildAuditContactSheet(List<Tuple<string, Img>> items)
    {
        // Composite onto a 1400x1520 sheet so EVERY sprite including the Trireme & Scaffold fits cleanly!
        int cw = 1400, ch = 1520;
        using (Bitmap bmp = new Bitmap(cw, ch, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;

            // Checkerboard background (alternating warm peach & sky slate so both green and dark-slate fringes are 100% exposed!)
            for (int y = 0; y < ch; y += 16)
            {
                for (int x = 0; x < cw; x += 16)
                {
                    bool alt = ((x / 16 + y / 16) & 1) == 0;
                    using (Brush br = new SolidBrush(alt ? Color.FromArgb(255, 196, 154, 146) : Color.FromArgb(255, 148, 128, 152)))
                    {
                        g.FillRectangle(br, x, y, 16, 16);
                    }
                }
            }

            using (Font font = new Font("Consolas", 11f, FontStyle.Bold))
            using (Brush bgLabel = new SolidBrush(Color.FromArgb(190, 20, 18, 28)))
            using (Brush fgLabel = new SolidBrush(Color.White))
            {
                int curX = 16, curY = 16, rowH = 0;
                foreach (var item in items)
                {
                    string name = item.Item1;
                    Img im = item.Item2;
                    int scale = (im.W <= 64 && im.H <= 64) ? 3 : (im.W >= 500 ? 1 : 2);
                    int dw = im.W * scale;
                    int dh = im.H * scale;
                    if (curX + dw + 16 > cw)
                    {
                        curX = 16;
                        curY += rowH + 34;
                        rowH = 0;
                    }

                    using (Bitmap sub = new Bitmap(im.W, im.H, PixelFormat.Format32bppArgb))
                    {
                        BitmapData d = sub.LockBits(new Rectangle(0, 0, im.W, im.H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                        Marshal.Copy(im.Bgra, 0, d.Scan0, im.Bgra.Length);
                        sub.UnlockBits(d);
                        g.DrawImage(sub, new Rectangle(curX, curY + 20, dw, dh));
                    }

                    string caption = string.Format("{0} ({1}x{2} @{3}x)", name, im.W, im.H, scale);
                    g.FillRectangle(bgLabel, curX, curY, Math.Max(dw, 180), 18);
                    g.DrawString(caption, font, fgLabel, curX + 4, curY + 2);
                    curX += Math.Max(dw, 180) + 18;
                    if (dh + 24 > rowH) rowH = dh + 24;
                }
            }

            Img outImg = new Img(cw, ch);
            BitmapData od = bmp.LockBits(new Rectangle(0, 0, cw, ch), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(od.Scan0, outImg.Bgra, 0, outImg.Bgra.Length);
            bmp.UnlockBits(od);
            return outImg;
        }
    }
}
