using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

public static class SpearMovesetPipeline
{
    public static void Run(
        string f01RefSheetPath,   // anim_spear30_s1_f01_04 (Top-Left = locked F01 Rigid Helmet Template!)
        string[] idlePaths,       // [IdleA, IdleB]
        string[] runPaths,        // [RunA, RunB]
        string[] dashPaths,       // [DashA, DashB]
        string[] jumpPaths,       // [JumpA, JumpB]
        string[] jumpAtkPaths,    // [JumpAtkA, JumpAtkB]
        string projectRoot,
        string artifactDir)
    {
        string animRoot = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Hero", "Anim");
        Directory.CreateDirectory(animRoot);

        // 1. Build our exact locked Rigid Helmet Template from F01 (same 100% scale standard as 30f Combo!)
        List<Bitmap> refFour = ExtractHiResGrid(f01RefSheetPath, 2, 2);
        Bitmap f01Raw = refFour[0];
        for (int k = 1; k < refFour.Count; k++) refFour[k].Dispose();

        int f01Crest, f01Chin, f01Hx, f01Boot;
        MeasureRawHeroGeometry(f01Raw, out f01Crest, out f01Chin, out f01Hx, out f01Boot);
        int tmplHalfW = Math.Max(22, (int)((f01Chin - f01Crest) * 0.45));
        int tmplTop   = Math.Max(0, f01Crest - 2);
        int tmplBot   = Math.Min(f01Raw.Height - 1, f01Chin + 4);
        int tmplLeft  = Math.Max(0, f01Hx - tmplHalfW);
        int tmplRight = Math.Min(f01Raw.Width - 1, f01Hx + tmplHalfW);
        Bitmap helmetTmpl = CropBitmap(f01Raw, tmplLeft, tmplTop, tmplRight - tmplLeft + 1, tmplBot - tmplTop + 1);
        f01Raw.Dispose();

        // 2. Extract ALL 40 raw high-res frames across the 5 clips (10 sheets x 4 frames)
        string[] clipNames = { "Idle", "Run", "DashAttack", "Jump", "JumpAttack" };
        string[][] allSheetPairs = { idlePaths, runPaths, dashPaths, jumpPaths, jumpAtkPaths };

        List<Bitmap> rawAll = new List<Bitmap>();
        for (int c = 0; c < 5; c++)
        {
            for (int p = 0; p < 2; p++)
            {
                List<Bitmap> four = ExtractHiResGrid(allSheetPairs[c][p], 2, 2);
                rawAll.AddRange(four);
            }
        }
        if (rawAll.Count != 40) throw new Exception("Expected 40 frames, got " + rawAll.Count);

        // 3. Multi-Scale Rigid Helmet NCC Template Matching on ALL 40 frames (same basePitchF01 = 3.00 as 30f Combo!)
        double basePitchF01 = 3.00;
        double[] scales = new double[40];
        double[] nccs   = new double[40];
        int[] rawHx     = new int[40];
        int[] rawHy     = new int[40];

        for (int i = 0; i < 40; i++)
        {
            double bestS, bestNcc; int bestCx, bestCy;
            MatchHelmetTemplateMultiScale(rawAll[i], helmetTmpl, 0.78, 1.38, 0.02, out bestS, out bestCx, out bestCy, out bestNcc);
            scales[i] = bestS; nccs[i] = bestNcc; rawHx[i] = bestCx; rawHy[i] = bestCy;
        }
        helmetTmpl.Dispose();

        // NCC-confidence stabilization per 4-frame sheet (prevents overhead smears/tilted helmets from causing 5% scale drift!)
        for (int q = 0; q < 10; q++)
        {
            double wSum = 0, sSum = 0;
            for (int k = 0; k < 4; k++)
            {
                int idx = q * 4 + k;
                double w = Math.Pow(Math.Max(0.1, nccs[idx]), 4.0);
                wSum += w; sSum += scales[idx] * w;
            }
            double qConf = sSum / wSum;
            for (int k = 0; k < 4; k++)
            {
                int idx = q * 4 + k;
                if (nccs[idx] < 0.78)
                {
                    double alpha = Math.Max(0.0, (nccs[idx] - 0.50) / 0.28);
                    scales[idx] = scales[idx] * (alpha * 0.4) + qConf * (1.0 - alpha * 0.4);
                }
            }
        }
        // Extra guard on active burst frames (Dash F04 = idx 19), Run F01 slight normalization so F01 matches F05 Contact height,
        // Jump A slight normalization, and surgical pixel-measured alignment of JumpAttack F01..F04 & F05..F08!
        scales[8]  *= 1.05;  // Run F01 Contact: smooth 41->45->39->38->42->46->39->38 symmetric head-bob wave!
        scales[19] = Math.Max(scales[19], (scales[16] + scales[17] + scales[18]) / 3.0);
        for (int k = 24; k <= 27; k++) scales[k] *= 1.035; // Normalize Jump A (F01..F04) 3.5% to exact Run/JumpB scale
        scales[32] *= 1.10;  // JumpAttack F01 Coil: remove +10% raw oversize vs Jump F04 / JAtk F02..F08
        scales[33] *= 1.035; // JumpAttack F02 Whip: match golden 1.00x reference
        scales[34] *= 1.035; // JumpAttack F03 Cleave: match golden 1.00x reference
        scales[35] *= 1.07;  // JumpAttack F04 Slam: lock 1:1 to F05..F08 so F04 -> F05 transition has 0% pop
        double jAtkBSibScale = (scales[37] + scales[38] + scales[39]) / 3.0;
        scales[36] = jAtkBSibScale; // Locks JumpAttack F05 identically to F06..F08!

        List<Bitmap> nativeAll = new List<Bitmap>();
        int[] natHx = new int[40];
        int[] natBy = new int[40];
        for (int i = 0; i < 40; i++)
        {
            double pitch = basePitchF01 * scales[i];
            int trimX, trimY;
            Bitmap nf = DownsampleToNativePixelGridWithOffsets(rawAll[i], pitch, out trimX, out trimY);
            natHx[i] = Math.Max(4, Math.Min(nf.Width - 5, (int)Math.Round(rawHx[i] / pitch) - trimX));
            natBy[i] = MeasureBootBottomNearBody(nf, natHx[i]);
            nativeAll.Add(nf);
            Console.WriteLine(string.Format("  {0}_F{1:D2}: scale={2:F3} (ncc={3:F3}) pitch={4:F2} -> native={5}x{6} (bootY={7})",
                clipNames[i / 8], (i % 8) + 1, scales[i], nccs[i], pitch, nf.Width, nf.Height, natBy[i]));
        }

        // Straighten & extend all 8 Idle vertical spears uniformly (+14px matching 30f Combo F01/F30 exact!)
        for (int i = 0; i < 8; i++)
        {
            nativeAll[i] = StraightenAndExtendVerticalSpear(nativeAll[i], 14);
            natBy[i] += 14;
        }

        // 4. Unified cell size matching our 30-frame Combo cell standard (208x136 or slightly wider/taller if plunge arc needs!)
        int maxW = 0, maxH = 0;
        foreach (Bitmap f in nativeAll) { if (f.Width > maxW) maxW = f.Width; if (f.Height > maxH) maxH = f.Height; }
        int cellW = Math.Max(208, ((maxW + 24) / 8) * 8);
        int cellH = Math.Max(144, ((maxH + 10) / 8) * 8);
        int groundY = cellH - 8;
        int basePivotX = (int)(cellW * 0.37);
        Console.WriteLine(string.Format("Unified 40-frame moveset cell: {0}x{1}, groundY={2}, basePivotX={3} (maxNative={4}x{5})",
            cellW, cellH, groundY, basePivotX, maxW, maxH));

        // Natural grounded athletic sprint: planted boots stay flush on groundY=136 (natural head/torso dip comes from bent knees on F02/F06!);
        // only full-stretch glide frames (F04, F08) skim gently 1-2px off the stone floor (ZERO underground sinking, ZERO kangaroo hop!)
        int[] runDy = { 0, 0, 0, -1, 0, 0, 0, -2 };
        // Subtle root-motion X offsets inside DashAttack cell
        int[] dashDx = { -4, +2, +8, +14, +11, +6, +2, 0 };
        // Subtle root-motion X offsets inside JumpAttack cell
        int[] jAtkDx = { -2, +2, +6, +8, +8, +6, +3, 0 };

        List<Bitmap> alignedAll = new List<Bitmap>();
        for (int i = 0; i < 40; i++)
        {
            int clip = i / 8, fIdx = i % 8;
            Bitmap f = nativeAll[i];
            int dx = 0, dy = 0;
            if (clip == 1) dy = runDy[fIdx];
            else if (clip == 2) dx = dashDx[fIdx];
            else if (clip == 4) dx = jAtkDx[fIdx];

            // For airborne frames (Jump F03/F04/F05/F06 and JumpAtk F01/F02/F03), keep boot-aligned inside cell
            // (actual parabolic jump height Y offset is applied by physics / our Showcase GIF renderer so Unity Rigidbody2D owns jump height!)
            Bitmap cell = new Bitmap(cellW, cellH, PixelFormat.Format32bppArgb);
            int ox = (basePivotX + dx) - natHx[i];
            int oy = (groundY + dy) - natBy[i];
            if (ox < 2) ox = 2;
            if (ox + f.Width > cellW - 2) ox = cellW - 2 - f.Width;
            if (oy < 2) oy = 2;
            if (oy + f.Height > cellH - 2) oy = cellH - 2 - f.Height;

            using (Graphics g = Graphics.FromImage(cell))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(f, ox, oy);
            }
            alignedAll.Add(cell);
        }

        // 5. Save all 5 Unity-ready 8-frame Sprite Sheets + Auto _NormalMaps + Individual PNGs
        for (int c = 0; c < 5; c++)
        {
            string cname = clipNames[c];
            string subDir = Path.Combine(animRoot, "Polearm_" + cname + "_8f");
            Directory.CreateDirectory(subDir);
            Bitmap strip = new Bitmap(cellW * 4, cellH * 2, PixelFormat.Format32bppArgb);
            using (Graphics sg = Graphics.FromImage(strip))
            {
                sg.InterpolationMode = InterpolationMode.NearestNeighbor;
                for (int k = 0; k < 8; k++)
                {
                    Bitmap fr = alignedAll[c * 8 + k];
                    fr.Save(Path.Combine(subDir, string.Format("F{0:D2}.png", k + 1)), ImageFormat.Png);
                    sg.DrawImage(fr, (k % 4) * cellW, (k / 4) * cellH);
                }
            }
            string sheetPath = Path.Combine(animRoot, string.Format("CHAR_Hero_E1_Polearm_{0}_8f_Sheet.png", cname));
            strip.Save(sheetPath, ImageFormat.Png);
            using (Bitmap norm = GenerateNormalMap(strip, 2.2f))
                norm.Save(Path.Combine(animRoot, string.Format("CHAR_Hero_E1_Polearm_{0}_8f_Sheet_NormalMap.png", cname)), ImageFormat.Png);
            strip.Dispose();
        }

        // 6. Export Master 5x8 (40-Frame) Contact Sheet + 20px Ruler Scale Audit Strip
        using (Bitmap masterSheet = BuildMaster40Sheet(alignedAll, clipNames, groundY, cellW, cellH))
        {
            masterSheet.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_40f_sheet.png"), ImageFormat.Png);
            masterSheet.Save(Path.Combine(artifactDir, "gate1_spear_moveset_40f_sheet.png"), ImageFormat.Png);
        }
        using (Bitmap auditStrip = BuildMovesetScaleAudit(alignedAll, groundY, cellW, cellH))
        {
            auditStrip.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_scale_audit.png"), ImageFormat.Png);
            auditStrip.Save(Path.Combine(artifactDir, "gate1_spear_moveset_scale_audit.png"), ImageFormat.Png);
        }

        // 7. Load 4 transition bridge frames cleanly from our scale-locked 30-frame Combo (same 3.00 base pitch!)
        //    Combo F02 (70°), F03 (40°) bridge Idle -> Run; Combo F27 (50°), F29 (83°) bridge Stance Reset -> Idle!
        Bitmap bridgeLower1 = LoadAndAdaptBridge(Path.Combine(animRoot, "PolearmCombo30", "F02.png"), cellW, cellH, groundY, basePivotX);
        Bitmap bridgeLower2 = LoadAndAdaptBridge(Path.Combine(animRoot, "PolearmCombo30", "F03.png"), cellW, cellH, groundY, basePivotX);
        Bitmap bridgeRaise1 = LoadAndAdaptBridge(Path.Combine(animRoot, "PolearmCombo30", "F27.png"), cellW, cellH, groundY, basePivotX);
        Bitmap bridgeRaise2 = LoadAndAdaptBridge(Path.Combine(animRoot, "PolearmCombo30", "F29.png"), cellW, cellH, groundY, basePivotX);

        // 8. Export CONTINUOUS LIVE IN-GAME ACTION CHAIN SHOWCASE GIF!
        //    Idle -> Smooth Lower -> Run (2x) -> Dash Attack -> Run -> Full Jump & Land -> Run -> Jump Rise -> SEAMLESS MID-AIR PLUNGE CLEAVE SLAM (with water shockwave!) -> Smooth Raise -> Idle!
        BuildContinuousIngameShowcaseGif(
            alignedAll, bridgeLower1, bridgeLower2, bridgeRaise1, bridgeRaise2,
            groundY, cellW, cellH,
            Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_chain_ingame.gif"),
            Path.Combine(artifactDir, "gate1_spear_moveset_chain_ingame.gif"));

        // 9. Export Isolated Studio Comparison GIF 1 (Idle + Run + Dash Attack side-by-side)
        BuildStudioTrioGif(
            alignedAll, groundY, cellW, cellH,
            Path.Combine(projectRoot, "Docs", "gate1_spear_idle_run_dash_studio.gif"),
            Path.Combine(artifactDir, "gate1_spear_idle_run_dash_studio.gif"));

        // 10. Export Isolated Studio Comparison GIF 2 (Normal Jump vs Seamless Jump -> Mid-Air Plunge Cleave side-by-side with true parabolic height!)
        BuildStudioJumpPairGif(
            alignedAll, groundY, cellW, cellH,
            Path.Combine(projectRoot, "Docs", "gate1_spear_jump_plunge_studio.gif"),
            Path.Combine(artifactDir, "gate1_spear_jump_plunge_studio.gif"));

        bridgeLower1.Dispose(); bridgeLower2.Dispose(); bridgeRaise1.Dispose(); bridgeRaise2.Dispose();
        foreach (Bitmap b in alignedAll) b.Dispose();
        foreach (Bitmap b in nativeAll) b.Dispose();
        foreach (Bitmap b in rawAll) b.Dispose();
        Console.WriteLine("Spear 40-frame complete moveset & seamless showcase pipeline finished cleanly!");
    }

    private static Bitmap LoadAndAdaptBridge(string pngPath, int cellW, int cellH, int groundY, int pivotX)
    {
        Bitmap outB = new Bitmap(cellW, cellH, PixelFormat.Format32bppArgb);
        if (!File.Exists(pngPath)) return outB;
        using (Bitmap src = new Bitmap(pngPath))
        {
            // Combo30 cell has groundY = src.Height - 6, basePivotX = ~76
            int srcGroundY = src.Height - 6;
            int srcPivotX  = (int)(src.Width * 0.37);
            int dx = pivotX - srcPivotX;
            int dy = groundY - srcGroundY;
            using (Graphics g = Graphics.FromImage(outB))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(src, dx, dy);
            }
        }
        return outB;
    }

    private class ShowcaseStep
    {
        public Bitmap Frame;
        public int DelayCs;
        public int JumpY;       // upward pixels above stone floor (positive = higher in air!)
        public int ScrollDx;    // horizontal world scroll per step (px)
        public int ShakePx;     // pixel-safe impact camera shake
        public bool TriggerWave;
        public string StateTag;
    }

    private static void BuildContinuousIngameShowcaseGif(
        List<Bitmap> all40,
        Bitmap bLower1, Bitmap bLower2, Bitmap bRaise1, Bitmap bRaise2,
        int groundY, int cellW, int cellH,
        string projOut, string artOut)
    {
        List<ShowcaseStep> seq = new List<ShowcaseStep>();
        Action<Bitmap, int, int, int, int, bool, string> add = (fr, cs, jy, sdx, shk, wv, tag) =>
        {
            seq.Add(new ShowcaseStep { Frame = fr, DelayCs = cs, JumpY = jy, ScrollDx = sdx, ShakePx = shk, TriggerWave = wv, StateTag = tag });
        };

        // 1. IDLE (8 frames)
        for (int k = 0; k < 8; k++) add(all40[0 + k], 12, 0, 0, 0, false, "IDLE · 持矛待机");
        // Smooth bridge Idle -> Run (lower spear cleanly)
        add(bLower1, 8, 0, 2, 0, false, "IDLE → RUN");
        add(bLower2, 8, 0, 4, 0, false, "IDLE → RUN");

        // 2. RUN (2 full cycles = 16 frames, silky 80ms/frame athletic stride matched to 8px/frame stone scroll!)
        for (int loop = 0; loop < 2; loop++)
            for (int k = 0; k < 8; k++)
                add(all40[8 + k], 8, 0, 8, 0, false, "RUN · 持矛奔跑");

        // 3. DASH ATTACK (8 frames straight out of Run!)
        int[] dashCs  = { 8, 7, 7, 12, 11, 10, 9, 8 };
        int[] dashScr = { 6, 15, 16, 14, 7, 3, 1, 4 };
        int[] dashShk = { 0, 0, 0, 2, 1, 0, 0, 0 };
        for (int k = 0; k < 8; k++)
            add(all40[16 + k], dashCs[k], 0, dashScr[k], dashShk[k], (k == 3), "DASH ATTACK · 冲刺攻击");

        // 4. RUN (1 full cycle = 8 frames recovery sprint)
        for (int k = 0; k < 8; k++) add(all40[8 + k], 8, 0, 8, 0, false, "RUN · 衔接奔跑");

        // 5. FULL JUMP (8 frames with TRUE parabolic height arc!)
        int[] jumpCs  = { 8, 8, 9, 11, 9, 8, 10, 8 };
        int[] jumpY   = { 0, 14, 34, 44, 36, 16, 0, 0 };
        int[] jumpScr = { 4, 8, 8, 8, 8, 8, 2, 4 };
        int[] jumpShk = { 0, 0, 0, 0, 0, 0, 1, 0 };
        for (int k = 0; k < 8; k++)
            add(all40[24 + k], jumpCs[k], jumpY[k], jumpScr[k], jumpShk[k], false, "JUMP · 完整跳跃");

        // 6. SHORT RUN-UP (4 frames)
        for (int k = 0; k < 4; k++) add(all40[8 + k], 8, 0, 8, 0, false, "RUN · 起跳助跑");

        // 7. JUMP TAKEOFF + ASCENT (Jump F01..F04 rising into sky!) -> SEAMLESS MID-AIR BRANCH INTO JUMP PLUNGE CLEAVE!
        for (int k = 0; k < 4; k++)
            add(all40[24 + k], jumpCs[k], jumpY[k], jumpScr[k], 0, false, "JUMP → 空中蓄势");

        // Jump Plunge Cleave (F01 airborne coil at peak -> F02 diving whip -> F03 plunge crescent -> F04 GROUND SLAM + SHOCKWAVE!)
        int[] jAtkCs  = { 12, 8, 8, 13, 14, 11, 10, 9 };
        int[] jAtkY   = { 46, 36, 16, 0, 0, 0, 0, 0 };
        int[] jAtkScr = { 5, 6, 7, 2, 0, 0, 0, 1 };
        int[] jAtkShk = { 0, 0, 0, 3, 2, 0, 0, 0 };
        for (int k = 0; k < 8; k++)
            add(all40[32 + k], jAtkCs[k], jAtkY[k], jAtkScr[k], jAtkShk[k], (k == 3), "JUMP ATTACK · 跳跃下劈");

        // Smooth bridge back to upright Idle
        add(bRaise1, 9, 0, 0, 0, false, "RECOVERY → IDLE");
        add(bRaise2, 10, 0, 0, 0, false, "RECOVERY → IDLE");

        // Render wide Kingdom twilight viewport (nw=264 x nh=206 -> 3x = 792x618!) with scrolling parallax + LIVE water + shockwave!
        int nw = Math.Max(264, cellW + 44);
        int nh = Math.Max(208, cellH + 64);
        int floorY = nh - 44;
        int waterY = floorY + 9;

        List<Bitmap> gifFrames = new List<Bitmap>();
        int[] delays = new int[seq.Count];
        int scrollX = 0;
        int waveAge = 999;

        for (int i = 0; i < seq.Count; i++)
        {
            ShowcaseStep st = seq[i];
            delays[i] = st.DelayCs;
            scrollX += st.ScrollDx;
            if (st.TriggerWave) waveAge = 0;
            else if (waveAge < 20) waveAge++;

            Bitmap s = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);
            // 1. Era 1 Kingdom Twilight Sky
            for (int y = 0; y < waterY; y++)
            {
                double t = y / (double)waterY;
                Color c = t < 0.25 ? Color.FromArgb(255, 0x28, 0x30, 0x58)
                        : (t < 0.50 ? Color.FromArgb(255, 0x4E, 0x43, 0x6A)
                        : (t < 0.76 ? Color.FromArgb(255, 0x82, 0x5A, 0x72)
                        : Color.FromArgb(255, 0xD9, 0x6A, 0x56)));
                for (int x = 0; x < nw; x++) s.SetPixel(x, y, c);
            }
            // Parallax ridges (bg3 @ 0.18x, bg2 @ 0.42x)
            Color bg3 = Color.FromArgb(255, 0x4E, 0x3C, 0x54);
            Color bg2 = Color.FromArgb(255, 0x32, 0x26, 0x36);
            int p3 = (int)(scrollX * 0.18), p2 = (int)(scrollX * 0.42);
            for (int x = 0; x < nw; x++)
            {
                int h3 = (int)(waterY - 58 - Math.Sin((x + p3) * 0.022) * 18 - Math.Cos((x + p3) * 0.05) * 7);
                for (int y = Math.Max(0, h3); y < waterY; y++) s.SetPixel(x, y, bg3);
                int h2 = (int)(waterY - 34 - Math.Sin((x + p2) * 0.038 + 1.2) * 9);
                for (int y = Math.Max(0, h2); y < waterY; y++) s.SetPixel(x, y, bg2);
            }
            // Scrolling Roman stone causeway (1.0x scroll!)
            Color stTop = Color.FromArgb(255, 0x6E, 0x60, 0x5B);
            Color stMid = Color.FromArgb(255, 0x47, 0x3D, 0x40);
            Color stDk  = Color.FromArgb(255, 0x24, 0x1E, 0x24);
            for (int x = 0; x < nw; x++)
            {
                int wx = x + scrollX;
                for (int y = floorY; y < waterY; y++)
                {
                    Color sc = (y <= floorY + 1) ? (((wx % 16) == 0) ? stMid : stTop)
                             : ((y < waterY - 3 && (((wx / 14) + y / 4) % 2 == 0)) ? stMid : stDk);
                    s.SetPixel(x, y, sc);
                }
            }

            // Draw Hero with true parabolic JumpY + pixel-safe impact camera shake!
            int shakeY = (st.ShakePx > 0) ? ((i % 2 == 0) ? st.ShakePx : -st.ShakePx) : 0;
            int heroX = 24;
            int heroY = floorY - groundY - st.JumpY + shakeY;
            using (Graphics g = Graphics.FromImage(s))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.DrawImage(st.Frame, heroX, heroY);
            }

            // Live mirrored pixel water reflection + concentric impact shockwave ring when waveAge < 10!
            double phase = i * 0.42;
            int waveCenterX = heroX + (int)(cellW * 0.56);
            int waveRadius = waveAge * 10 + 8;
            for (int y = waterY; y < nh; y++)
            {
                int depth = y - waterY;
                int srcY = waterY - 1 - (int)(depth * 2.1);
                int waveShift = (int)Math.Round(Math.Sin(depth * 0.52 + phase) * (0.7 + depth * 0.055));
                for (int x = 0; x < nw; x++)
                {
                    int extraDistort = 0;
                    bool ringGlint = false;
                    if (waveAge < 10)
                    {
                        double dxw = (x - waveCenterX) * 0.55;
                        double dyw = (depth - 6) * 2.1;
                        double dist = Math.Sqrt(dxw * dxw + dyw * dyw);
                        if (Math.Abs(dist - waveRadius) < 3.2)
                        {
                            extraDistort = (waveAge < 4) ? 3 : 2;
                            ringGlint = true;
                        }
                    }
                    int sx = Math.Max(0, Math.Min(nw - 1, x + waveShift + extraDistort));
                    Color refl = (srcY >= 0 && srcY < waterY) ? s.GetPixel(sx, srcY) : Color.FromArgb(255, 0x28, 0x30, 0x58);
                    int r = (int)(refl.R * 0.60 + 0x16 * 0.40);
                    int gr = (int)(refl.G * 0.54 + 0x15 * 0.46);
                    int bl = (int)(refl.B * 0.65 + 0x28 * 0.35);
                    if (ringGlint) { r = Math.Min(255, r + 95); gr = Math.Min(255, gr + 65); bl = Math.Min(255, bl + 40); }
                    else if (depth > 1 && (((x + scrollX / 2) * 11 + y * 17) % 131 == 0))
                    { r = 0xE6; gr = 0x9C; bl = 0x82; }
                    s.SetPixel(x, y, Color.FromArgb(255, r, gr, bl));
                }
            }

            // Upscale 3x Nearest-Neighbor cleanly + crisp state badge in top-left corner
            int scale = 3;
            Bitmap scaled = new Bitmap(nw * scale, nh * scale, PixelFormat.Format32bppArgb);
            using (Graphics sg = Graphics.FromImage(scaled))
            {
                sg.InterpolationMode = InterpolationMode.NearestNeighbor;
                sg.PixelOffsetMode   = PixelOffsetMode.Half;
                sg.DrawImage(s, new Rectangle(0, 0, nw * scale, nh * scale));
                sg.FillRectangle(new SolidBrush(Color.FromArgb(165, 0x12, 0x14, 0x1E)), 12, 10, 310, 28);
                using (Font f = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold))
                using (Brush br = new SolidBrush(Color.FromArgb(255, 0xF2, 0xE8, 0xD2)))
                    sg.DrawString(st.StateTag, f, br, 20, 14);
            }
            s.Dispose();
            gifFrames.Add(scaled);
        }

        SaveAnimatedGif(gifFrames, delays, projOut);
        SaveAnimatedGif(gifFrames, delays, artOut);
        foreach (Bitmap b in gifFrames) b.Dispose();
        Console.WriteLine("Saved continuous showcase GIF (" + seq.Count + " frames): " + Path.GetFileName(artOut));
    }

    private static void BuildStudioTrioGif(List<Bitmap> all40, int groundY, int cellW, int cellH, string projOut, string artOut)
    {
        // 16-tick synchronized 2x Studio Trio @ crisp 8cs (12.5 FPS) so Run plays at true athletic speed (2 full loops),
        // Idle breathes calmly (1 full loop @ 160ms/f), and DashAttack holds impact naturally!
        int scale = 2, pad = 12, hdr = 34;
        int bw = cellW * scale, bh = cellH * scale;
        int W = pad * 4 + bw * 3, H = hdr + pad * 2 + bh;
        int[] delays = new int[16];
        for (int t = 0; t < 16; t++) delays[t] = 8;
        int[] idleMap = { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7 };
        int[] runMap  = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 1, 2, 3, 4, 5, 6, 7 };
        int[] dashMap = { 0, 1, 2, 3, 3, 4, 4, 5, 6, 7, 0, 1, 2, 3, 4, 7 };
        int[][] clipMaps = { idleMap, runMap, dashMap };
        string[] titles = { "1. 持矛待机 IDLE (8F)", "2. 持矛奔跑 RUN (8F)", "3. 冲刺攻击 DASH ATTACK (8F)" };

        List<Bitmap> frames = new List<Bitmap>();
        for (int t = 0; t < 16; t++)
        {
            Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode   = PixelOffsetMode.Half;
                g.Clear(Color.FromArgb(255, 0x15, 0x17, 0x20));
                Font fT = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
                Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
                Pen pF = new Pen(Color.FromArgb(255, 0x58, 0x4E, 0x52), 2);
                Pen pB = new Pen(Color.FromArgb(255, 0x35, 0x3C, 0x50), 1);

                for (int c = 0; c < 3; c++)
                {
                    int k = clipMaps[c][t];
                    int x = pad + c * (bw + pad), y = hdr;
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30)), x, y, bw, bh);
                    int gy = y + groundY * scale;
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)), x, gy, bw, y + bh - gy);
                    g.DrawLine(pF, x, gy, x + bw, gy);
                    g.DrawImage(all40[c * 8 + k], new Rectangle(x, y, bw, bh));
                    g.DrawRectangle(pB, x, y, bw, bh);
                    g.DrawString(string.Format("{0}  [{1}/8]", titles[c], k + 1), fT, bC, x + 4, 8);
                }
            }
            frames.Add(b);
        }
        SaveAnimatedGif(frames, delays, projOut);
        SaveAnimatedGif(frames, delays, artOut);
        foreach (Bitmap b in frames) b.Dispose();
    }

    private static void BuildStudioJumpPairGif(List<Bitmap> all40, int groundY, int cellW, int cellH, string projOut, string artOut)
    {
        // 12-frame synchronized 2x Studio Pair comparing:
        // Left: Normal Jump (Jump F01..F08 + 4 beat Run/Idle pause)
        // Right: Seamless Jump Rise (Jump F01..F04) -> Mid-Air Branch into Jump Plunge Cleave (JumpAtk F01..F08)!
        int scale = 2, pad = 12, hdr = 34, extraAirPx = 48;
        int bw = cellW * scale, bh = (cellH + extraAirPx) * scale;
        int W = pad * 3 + bw * 2, H = hdr + pad * 2 + bh;
        int[] delays = { 9, 9, 10, 12, 12, 9, 9, 14, 14, 11, 10, 12 };

        int[] normIdx = { 24, 25, 26, 27, 28, 29, 30, 31, 8, 9, 10, 11 };
        int[] normY   = { 0, 14, 34, 44, 36, 16, 0, 0, 0, 0, 0, 0 };

        int[] plgIdx  = { 24, 25, 26, 27, 32, 33, 34, 35, 36, 37, 38, 39 };
        int[] plgY    = { 0, 14, 34, 44, 46, 36, 16, 0, 0, 0, 0, 0 };

        List<Bitmap> frames = new List<Bitmap>();
        for (int k = 0; k < 12; k++)
        {
            Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode   = PixelOffsetMode.Half;
                g.Clear(Color.FromArgb(255, 0x15, 0x17, 0x20));
                Font fT = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
                Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
                Brush bR = new SolidBrush(Color.FromArgb(255, 0xFF, 0x5A, 0x5E));
                Pen pF = new Pen(Color.FromArgb(255, 0x58, 0x4E, 0x52), 2);
                Pen pB = new Pen(Color.FromArgb(255, 0x35, 0x3C, 0x50), 1);

                // Left: Normal Jump
                int lx = pad, y0 = hdr;
                int floorScreenY = y0 + (extraAirPx + groundY) * scale;
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30)), lx, y0, bw, bh);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)), lx, floorScreenY, bw, y0 + bh - floorScreenY);
                g.DrawLine(pF, lx, floorScreenY, lx + bw, floorScreenY);
                g.DrawImage(all40[normIdx[k]], new Rectangle(lx, y0 + (extraAirPx - normY[k]) * scale, bw, cellH * scale));
                g.DrawRectangle(pB, lx, y0, bw, bh);
                g.DrawString(string.Format("4. 完整跳跃 JUMP (起跳→滞空→落地)  [{0:D2}/12]", k + 1), fT, bC, lx + 4, 8);

                // Right: Jump Rise -> Seamless Mid-Air Plunge Cleave
                int rx = pad * 2 + bw;
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30)), rx, y0, bw, bh);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)), rx, floorScreenY, bw, y0 + bh - floorScreenY);
                g.DrawLine(pF, rx, floorScreenY, rx + bw, floorScreenY);
                int shk = (k == 7) ? 4 : ((k == 8) ? -2 : 0);
                g.DrawImage(all40[plgIdx[k]], new Rectangle(rx, y0 + (extraAirPx - plgY[k]) * scale + shk, bw, cellH * scale));
                g.DrawRectangle(pB, rx, y0, bw, bh);
                string rTag = (k < 4) ? "JUMP 起跳上升" : "→ 空中衔接下劈砸地";
                g.DrawString(string.Format("5. 跳跃攻击 ({0})  [{1:D2}/12]", rTag, k + 1), fT, (k >= 4 && k <= 8) ? bR : bC, rx + 4, 8);
            }
            frames.Add(b);
        }
        SaveAnimatedGif(frames, delays, projOut);
        SaveAnimatedGif(frames, delays, artOut);
        foreach (Bitmap b in frames) b.Dispose();
    }

    private static Bitmap BuildMaster40Sheet(List<Bitmap> all40, string[] clipNames, int groundY, int cellW, int cellH)
    {
        // 8 cols x 5 rows at 1x native? Better: 1x native is 216x144 -> 8*216 = 1728px wide x 5*168 = 840px tall — SUPER CRISP & READABLE!
        int cols = 8, rows = 5, pad = 8, hdr = 58, lbl = 18;
        int W = pad * (cols + 1) + cellW * cols;
        int H = hdr + pad * (rows + 1) + (cellH + lbl) * rows;

        Bitmap sheet = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode   = PixelOffsetMode.Half;
            g.Clear(Color.FromArgb(255, 0x14, 0x16, 0x1E));
            Font fH = new Font("Segoe UI", 16, FontStyle.Bold);
            Font fS = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            Font fL = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
            Brush bM = new SolidBrush(Color.FromArgb(255, 0x9B, 0xA3, 0xB8));
            Brush bR = new SolidBrush(Color.FromArgb(255, 0xE8, 0x4C, 0x52));
            Pen pB = new Pen(Color.FromArgb(255, 0x35, 0x3C, 0x50), 1);
            Pen pG = new Pen(Color.FromArgb(110, 0xD9, 0x6A, 0x56), 1);

            g.DrawString("ERA 1 ROMAN SPEAR MOVESET — 40 SCALE-LOCKED FRAMES (IDLE · RUN · DASH ATTACK · JUMP · JUMP PLUNGE CLEAVE)", fH, bC, 16, 10);
            g.DrawString(string.Format("Cell: {0}×{1} Native Transparent PNG · Rigid F01 Helmet NCC Scale-Locked · Ready for Unity 6 Animator + Auto _NormalMap", cellW, cellH), fS, bM, 16, 36);

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    int x = pad + c * (cellW + pad);
                    int y = hdr + pad + r * (cellH + lbl + pad);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x22, 0x26, 0x32)), x, y, cellW, cellH);
                    g.DrawLine(pG, x, y + groundY, x + cellW, y + groundY);
                    g.DrawImage(all40[idx], x, y);
                    g.DrawRectangle(pB, x, y, cellW, cellH);
                    bool hi = (idx == 19 || idx == 27 || idx == 34 || idx == 35);
                    g.DrawString(string.Format("{0} F{1:D2}", clipNames[r], c + 1), fL, hi ? bR : bC, x + 3, y + cellH + 2);
                }
            }
        }
        return sheet;
    }

    private static Bitmap BuildMovesetScaleAudit(List<Bitmap> all40, int groundY, int cellW, int cellH)
    {
        // Full 16-frame ruler audit: Row 1 = cross-state seams + new Run v2; Row 2 = ALL 8 FRAMES of JumpAttack (F01..F08) side-by-side!
        int[] indices = { 0, 8, 9, 11, 19, 27, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39 };
        string[] tags = { "Idle F01", "RunV3 F01", "RunV3 F02 Down", "RunV3 F04 Stride", "Dash F04 PEAK", "Jump F04 APEX", "Jump F07 Land", "Jump F08 Recov",
                          "JAtk F01 Coil", "JAtk F02 Whip", "JAtk F03 Cleave", "JAtk F04 SLAM", "JAtk F05 HOLD", "JAtk F06 Recoil", "JAtk F07 Lift", "JAtk F08 Reset" };
        int scale = 2, cols = 8, rows = 2;
        int bw = cellW * scale, bh = cellH * scale, pad = 8, hdr = 42, lbl = 20;
        int W = pad * (cols + 1) + bw * cols, H = hdr + pad * (rows + 1) + (bh + lbl) * rows;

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

            g.DrawString("FULL SCALE AUDIT: CROSS-STATE SEAMS (TOP) + ALL 8 JUMP-ATTACK FRAMES F01–F08 (BOTTOM) — 20px RULERS", fH, bC, 16, 10);
            for (int k = 0; k < indices.Length; k++)
            {
                int col = k % cols, row = k / cols;
                int x = pad + col * (bw + pad), y = hdr + pad + row * (bh + lbl + pad);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x22, 0x26, 0x33)), x, y, bw, bh);
                g.DrawLine(pG, x, y + groundY * scale, x + bw, y + groundY * scale);
                for (int dy = 20; dy <= 120; dy += 20)
                    g.DrawLine(pY, x, y + (groundY - dy) * scale, x + bw, y + (groundY - dy) * scale);
                g.DrawImage(all40[indices[k]], new Rectangle(x, y, bw, bh));
                g.DrawRectangle(pBox, x, y, bw, bh);
                bool hi = (indices[k] == 19 || indices[k] == 35 || indices[k] == 36);
                g.DrawString(tags[k], fL, hi ? bR : bC, x + 4, y + bh + 2);
            }
        }
        return b;
    }

    // ==================== SHARED CORE CV & PIXEL UTILITIES ====================

    private static byte[] LockPixels(Bitmap bmp, out int stride)
    {
        BitmapData bd = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        stride = bd.Stride;
        byte[] buf = new byte[stride * bmp.Height];
        Marshal.Copy(bd.Scan0, buf, 0, buf.Length);
        bmp.UnlockBits(bd);
        return buf;
    }

    private static List<Bitmap> ExtractHiResGrid(string jpgPath, int cols, int rows)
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

            bool[,] isBg = new bool[w, h];
            Queue<int> q = new Queue<int>();
            Action<int, int, int> tryEnq = (x, y, th) =>
            {
                if (isBg[x, y]) return;
                int idx = y * stride + x * 4;
                if (Math.Abs(buf[idx + 2] - bgR) + Math.Abs(buf[idx + 1] - bgG) + Math.Abs(buf[idx] - bgB) <= th)
                { isBg[x, y] = true; q.Enqueue((y << 16) | x); }
            };
            for (int x = 0; x < w; x++) { tryEnq(x, 0, 44); tryEnq(x, h - 1, 44); }
            for (int y = 0; y < h; y++) { tryEnq(0, y, 44); tryEnq(w - 1, y, 44); }
            int[] d4x = { -1, 1, 0, 0 }, d4y = { 0, 0, -1, 1 };
            while (q.Count > 0)
            {
                int code = q.Dequeue(); int cx = code & 0xFFFF, cy = code >> 16;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + d4x[k], ny = cy + d4y[k];
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h && !isBg[nx, ny]) tryEnq(nx, ny, 40);
                }
            }
            for (int y = 2; y < h - 2; y += 2)
                for (int x = 2; x < w - 2; x += 2)
                {
                    if (isBg[x, y]) continue;
                    int idx = y * stride + x * 4;
                    if (Math.Abs(buf[idx + 2] - bgR) + Math.Abs(buf[idx + 1] - bgG) + Math.Abs(buf[idx] - bgB) <= 20)
                    {
                        List<int> pkt = new List<int>();
                        Queue<int> pq = new Queue<int>();
                        pq.Enqueue((y << 16) | x); isBg[x, y] = true;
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
                        if (pkt.Count < 35) foreach (int p in pkt) isBg[p & 0xFFFF, p >> 16] = false;
                    }
                }

            int[] rowBounds = new int[rows + 1];
            rowBounds[0] = 0; rowBounds[rows] = h;
            if (rows == 2)
            {
                int bestY = h / 2, minPx = int.MaxValue;
                for (int y = h / 2 - 48; y <= h / 2 + 48; y++)
                {
                    int cnt = 0; for (int x = 0; x < w; x += 2) if (!isBg[x, y]) cnt++;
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
                        int cnt = 0; for (int y = y0; y < y1; y += 2) if (!isBg[x, y]) cnt++;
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
                            if (!isBg[x, y]) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
                    int rw = Math.Max(1, maxX - minX + 1), rh = Math.Max(1, maxY - minY + 1);
                    Bitmap sp = new Bitmap(rw, rh, PixelFormat.Format32bppArgb);
                    BitmapData sbd = sp.LockBits(new Rectangle(0, 0, rw, rh), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    byte[] ob = new byte[sbd.Stride * rh];
                    for (int y = 0; y < rh; y++)
                        for (int x = 0; x < rw; x++)
                        {
                            if (isBg[minX + x, minY + y]) continue;
                            int si = (minY + y) * stride + (minX + x) * 4, di = y * sbd.Stride + x * 4;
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

    private static int MeasureBootBottomNearBody(Bitmap sp, int hx)
    {
        int w = sp.Width, h = sp.Height, stride;
        byte[] buf = LockPixels(sp, out stride);
        int lx = Math.Max(0, hx - 44);
        int rx = Math.Min(w - 1, hx + 26);
        for (int y = h - 1; y >= h / 2; y--)
        {
            int cnt = 0;
            for (int x = lx; x <= rx; x++)
            {
                int i = y * stride + x * 4;
                if (buf[i + 3] < 160) continue;
                int r = buf[i + 2], g = buf[i + 1], b = buf[i];
                bool fiery = (r > 175 && g > 50 && b < 110);
                if (!fiery) cnt++;
            }
            if (cnt >= 3) return y;
        }
        return h - 1;
    }

    private static void MeasureRawHeroGeometry(Bitmap sp, out int crestTopY, out int helmetBotY, out int helmetCenterX, out int bootBotY)
    {
        int w = sp.Width, h = sp.Height, stride;
        byte[] buf = LockPixels(sp, out stride);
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
        int yA = Math.Max(0, (int)(bootBotY * 0.08)), yB = Math.Min(h - 1, (int)(bootBotY * 0.56));
        double[] colScore = new double[w];
        for (int y = yA; y <= yB; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + x * 4;
                if (buf[i + 3] == 0) continue;
                int r = buf[i + 2], g = buf[i + 1], b = buf[i];
                int sat = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                int lum = (r + g + b) / 3;
                if (sat < 34 && lum >= 80 && lum <= 235) colScore[x] += (y < bootBotY * 0.36) ? 2.2 : 1.0;
            }
        int win = Math.Max(4, w / 16), bestX = w / 2; double bestSum = -1;
        for (int x = win; x < w - win; x++)
        {
            double s = 0; for (int dx = -win; dx <= win; dx++) s += colScore[x + dx];
            if (s > bestSum) { bestSum = s; bestX = x; }
        }
        helmetCenterX = bestX;
        int corrHalf = Math.Max(6, (int)(bootBotY * 0.11));
        int lx = Math.Max(0, helmetCenterX - corrHalf), rx = Math.Min(w - 1, helmetCenterX + corrHalf);
        crestTopY = -1; int crestEndY = -1;
        for (int y = 0; y < (int)(bootBotY * 0.45); y++)
        {
            int redCnt = 0;
            for (int x = lx; x <= rx; x++)
            {
                int i = y * stride + x * 4;
                if (buf[i + 3] == 0) continue;
                if (buf[i + 2] > 95 && buf[i + 1] < 58 && buf[i] < 68 && buf[i + 2] > buf[i + 1] * 2) redCnt++;
            }
            if (redCnt >= Math.Max(2, corrHalf / 5)) { if (crestTopY == -1) crestTopY = y; crestEndY = y; }
            else if (crestTopY != -1 && y > crestTopY + Math.Max(4, (int)(bootBotY * 0.05))) break;
        }
        if (crestTopY == -1) crestTopY = (int)(bootBotY * 0.04);
        int searchStart = Math.Max(crestTopY + Math.Max(4, (int)(bootBotY * 0.08)), crestEndY + 1);
        helmetBotY = crestTopY + (int)(bootBotY * 0.24);
        bool sawSilver = false;
        for (int y = searchStart; y < Math.Min(h - 1, crestTopY + (int)(bootBotY * 0.36)); y++)
        {
            int silCnt = 0, redCnt = 0;
            for (int x = lx; x <= rx; x++)
            {
                int i = y * stride + x * 4;
                if (buf[i + 3] == 0) continue;
                int r = buf[i + 2], g = buf[i + 1], b = buf[i];
                int sat = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
                int lum = (r + g + b) / 3;
                if (sat < 35 && lum >= 90 && lum <= 240) silCnt++;
                if (r > 90 && g < 55 && b < 62 && r > g * 2) redCnt++;
            }
            if (silCnt >= Math.Max(2, corrHalf / 5)) sawSilver = true;
            if (sawSilver && redCnt >= Math.Max(2, corrHalf / 4)) { helmetBotY = y; break; }
        }
    }

    private static void MatchHelmetTemplateMultiScale(
        Bitmap target, Bitmap tmpl, double minScale, double maxScale, double stepScale,
        out double bestScale, out int bestCenterX, out int bestCenterY, out double bestScore)
    {
        int tw = target.Width / 2, th = target.Height / 2, tStride;
        byte[] tBuf = LockPixels(target, out tStride);
        float[,] tLum = new float[tw, th], tRed = new float[tw, th];
        bool[,] tMask = new bool[tw, th];
        for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                int i = (y * 2) * tStride + (x * 2) * 4;
                if (tBuf[i + 3] < 128) continue;
                int r = tBuf[i + 2], g = tBuf[i + 1], b = tBuf[i];
                if (r > 205 && g > 75 && b < 110) continue;
                tMask[x, y] = true;
                tLum[x, y] = (r * 0.299f + g * 0.587f + b * 0.114f) / 255f;
                tRed[x, y] = (r > 95 && r > g * 2 && b < 70) ? 1.0f : 0.0f;
            }
        int mStride; byte[] mBuf = LockPixels(tmpl, out mStride);
        int mw0 = tmpl.Width, mh0 = tmpl.Height;
        const int G = 14;
        float[] fx = new float[G * G], fy = new float[G * G], fLum = new float[G * G], fRed = new float[G * G];
        int fCount = 0; double meanLum = 0, meanRed = 0;
        for (int gy = 0; gy < G; gy++)
            for (int gx = 0; gx < G; gx++)
            {
                int sx = (int)((gx + 0.5) * mw0 / G), sy = (int)((gy + 0.5) * mh0 / G);
                int i = sy * mStride + sx * 4;
                if (mBuf[i + 3] < 128) continue;
                int r = mBuf[i + 2], g = mBuf[i + 1], b = mBuf[i];
                float lum = (r * 0.299f + g * 0.587f + b * 0.114f) / 255f;
                float red = (r > 95 && r > g * 2 && b < 70) ? 1.0f : 0.0f;
                fx[fCount] = (sx - mw0 * 0.5f) * 0.5f; fy[fCount] = (sy - mh0 * 0.5f) * 0.5f;
                fLum[fCount] = lum; fRed[fCount] = red; meanLum += lum; meanRed += red; fCount++;
            }
        meanLum /= Math.Max(1, fCount); meanRed /= Math.Max(1, fCount);
        double varLum = 1e-6, varRed = 1e-6;
        for (int k = 0; k < fCount; k++)
        { fLum[k] -= (float)meanLum; varLum += fLum[k] * fLum[k]; fRed[k] -= (float)meanRed; varRed += fRed[k] * fRed[k]; }
        double invStdLum = 1.0 / Math.Sqrt(varLum), invStdRed = 1.0 / Math.Sqrt(varRed);

        bestScale = 1.0; bestCenterX = target.Width / 2; bestCenterY = target.Height / 4; bestScore = -1e9;
        int yMax = Math.Min(th - 6, (int)(th * 0.62));
        for (double s = minScale; s <= maxScale + 1e-6; s += stepScale)
        {
            int marginX = Math.Max(6, (int)(mw0 * 0.20 * s)), marginY = Math.Max(6, (int)(mh0 * 0.20 * s));
            for (int cy = marginY; cy <= yMax; cy += 2)
                for (int cx = marginX; cx < tw - marginX; cx += 2)
                {
                    if (!tMask[cx, cy]) continue;
                    double dotL = 0, dotR = 0, sumL = 0, sumL2 = 0, sumR = 0, sumR2 = 0; int valid = 0;
                    for (int k = 0; k < fCount; k++)
                    {
                        int px = cx + (int)Math.Round(fx[k] * s), py = cy + (int)Math.Round(fy[k] * s);
                        if (px < 0 || px >= tw || py < 0 || py >= th) continue;
                        if (tMask[px, py]) valid++;
                        float tl = tMask[px, py] ? tLum[px, py] : 0f, tr = tMask[px, py] ? tRed[px, py] : 0f;
                        dotL += tl * fLum[k]; dotR += tr * fRed[k]; sumL += tl; sumL2 += tl * tl; sumR += tr; sumR2 += tr * tr;
                    }
                    if (valid < fCount * 0.70) continue;
                    double score = ((dotL * invStdLum) / Math.Sqrt(Math.Max(1e-5, sumL2 - sumL * sumL / fCount))) * 0.65
                                 + ((dotR * invStdRed) / Math.Sqrt(Math.Max(1e-5, sumR2 - sumR * sumR / fCount))) * 0.35;
                    if (score > bestScore) { bestScore = score; bestScale = s; bestCenterX = cx * 2; bestCenterY = cy * 2; }
                }
        }
    }

    private static Bitmap DownsampleToNativePixelGridWithOffsets(Bitmap hiRes, double pitch, out int trimOffX, out int trimOffY)
    {
        int w = hiRes.Width, h = hiRes.Height, stride;
        byte[] buf = LockPixels(hiRes, out stride);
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
        int nw = Math.Max(1, (int)Math.Ceiling((w - pOx) / pitch)), nh = Math.Max(1, (int)Math.Ceiling((h - pOy) / pitch));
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
                if (buf[idx + 3] >= 128) outB.SetPixel(gx, gy, Color.FromArgb(255, buf[idx + 2], buf[idx + 1], buf[idx]));
            }
        }
        List<Point> kill = new List<Point>();
        for (int y = 1; y < nh - 1; y++)
            for (int x = 1; x < nw - 1; x++)
            {
                Color c = outB.GetPixel(x, y); if (c.A == 0) continue;
                if (!(outB.GetPixel(x - 1, y).A == 0 || outB.GetPixel(x + 1, y).A == 0 || outB.GetPixel(x, y - 1).A == 0 || outB.GetPixel(x, y + 1).A == 0)) continue;
                int distBg = Math.Abs(c.R - 59) + Math.Abs(c.G - 63) + Math.Abs(c.B - 73);
                int sat = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                if (distBg < 44 && sat < 20 && c.R > 36) kill.Add(new Point(x, y));
            }
        foreach (Point p in kill) outB.SetPixel(p.X, p.Y, Color.FromArgb(0, 0, 0, 0));

        int minX = nw, maxX = 0, minY = nh, maxY = 0;
        for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
                if (outB.GetPixel(x, y).A > 0) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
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
            { if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; } else if (rx != -1) break; }
            if (rx != -1 && (rx - lx) > 7) { if (y < gauntletTop) gauntletTop = y; gauntletBot = y; }
        }
        int cutY = Math.Max(4, gauntletTop - 4), shRx = -1, shLx = -1;
        for (int x = w - 1; x >= (int)(w * 0.70); x--)
        { if (hero.GetPixel(x, cutY).A > 0) { if (shRx == -1) shRx = x; shLx = x; } else if (shRx != -1) break; }
        if (shRx == -1 || (shRx - shLx) > 7) return hero;

        double targetCenter = (shLx + shRx) * 0.5;
        for (int y = gauntletBot + 1; y < h; y++)
        {
            int rx = -1, lx = -1;
            for (int x = w - 1; x >= (int)(w * 0.72); x--)
            { if (hero.GetPixel(x, y).A > 0) { if (rx == -1) rx = x; lx = x; } else if (rx != -1) break; }
            if (rx == -1 || (rx - lx) > 6 || (lx > 0 && hero.GetPixel(lx - 1, y).A > 0)) continue;
            int shift = (int)Math.Round(targetCenter - (lx + rx) * 0.5); if (shift == 0) continue;
            int span = rx - lx + 1;
            Color[] row = new Color[span];
            for (int i = 0; i < span; i++) { row[i] = hero.GetPixel(lx + i, y); hero.SetPixel(lx + i, y, Color.FromArgb(0, 0, 0, 0)); }
            for (int i = 0; i < span; i++) { int nx = lx + i + shift; if (nx >= 0 && nx < w) hero.SetPixel(nx, y, row[i]); }
        }
        int spearRegionMinX = Math.Max(0, shLx - 6);
        Bitmap tall = new Bitmap(w, h + extraShaftPx, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tall.SetPixel(x, y + extraShaftPx, hero.GetPixel(x, y));
        for (int y = 0; y <= cutY; y++)
            for (int x = spearRegionMinX; x < w; x++)
            { Color c = hero.GetPixel(x, y); if (c.A > 0) { tall.SetPixel(x, y + extraShaftPx, Color.FromArgb(0, 0, 0, 0)); tall.SetPixel(x, y, c); } }
        Color[] shaftSlice = new Color[shRx - shLx + 1];
        for (int i = 0; i < shaftSlice.Length; i++) shaftSlice[i] = hero.GetPixel(shLx + i, cutY);
        for (int y = cutY + 1; y <= cutY + extraShaftPx; y++)
            for (int i = 0; i < shaftSlice.Length; i++) tall.SetPixel(shLx + i, y, shaftSlice[i]);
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
                int idx = y * stride + x * 4; if (buf[idx + 3] == 0) continue;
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
                float hL = x > 0 ? height[x - 1, y] : 0f, hR = x < w - 1 ? height[x + 1, y] : 0f;
                float hU = y > 0 ? height[x, y - 1] : 0f, hD = y < h - 1 ? height[x, y + 1] : 0f;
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
            int pos = 0; outMs.Write(src, 0, 13);
            byte packed = src[10]; pos = 13;
            if ((packed & 0x80) != 0) { int gct = 3 * (1 << ((packed & 0x07) + 1)); outMs.Write(src, pos, gct); pos += gct; }
            byte[] netscape = { 0x21, 0xFF, 0x0B, (byte)'N',(byte)'E',(byte)'T',(byte)'S',(byte)'C',(byte)'A',(byte)'P',(byte)'E',(byte)'2',(byte)'.',(byte)'0', 0x03, 0x01, 0x00, 0x00, 0x00 };
            outMs.Write(netscape, 0, netscape.Length);
            int frameIdx = 0;
            while (pos < src.Length)
            {
                byte intro = src[pos];
                if (intro == 0x3B) { outMs.WriteByte(0x3B); break; }
                else if (intro == 0x21)
                {
                    byte label = src[pos + 1]; int start = pos; pos += 2;
                    while (pos < src.Length) { int sz = src[pos++]; if (sz == 0) break; pos += sz; }
                    if (label != 0xF9 && label != 0xFF) outMs.Write(src, start, pos - start);
                }
                else if (intro == 0x2C)
                {
                    int d = (frameIdx < delaysCs.Length) ? delaysCs[frameIdx] : 10;
                    byte[] gce = { 0x21, 0xF9, 0x04, 0x04, (byte)(d & 0xFF), (byte)((d >> 8) & 0xFF), 0x00, 0x00 };
                    outMs.Write(gce, 0, gce.Length); frameIdx++;
                    int start = pos; byte imgPacked = src[pos + 9]; pos += 10;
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
