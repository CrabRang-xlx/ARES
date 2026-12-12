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
        string[] idlePaths,       // [IdleA, IdleB, IdleC]
        string[] runPaths,        // [Run12A, Run12B, Run12C]
        string[] dashPaths,       // [DashA, DashB, DashMid]
        string[] jumpPaths,       // [JumpA, JumpB, JumpMid]
        string[] jumpAtkPaths,    // [JumpAtkA, JumpAtkB, JumpAtkMid]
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

        // 2. Extract ALL 60 raw high-res frames across the 5 clips (15 sheets x 4 frames = 60 frames!)
        const int FPC = 12; // Permanent DEC-009 studio standard: ALL animations >= 12 frames!
        const int TOTAL = 60;
        string[] clipNames = { "Idle", "Run", "DashAttack", "Jump", "JumpAttack" };
        string[][] allSheetTriples = { idlePaths, runPaths, dashPaths, jumpPaths, jumpAtkPaths };

        List<Bitmap> rawSheets = new List<Bitmap>();
        for (int c = 0; c < 5; c++)
        {
            for (int p = 0; p < 3; p++)
            {
                List<Bitmap> four = ExtractHiResGrid(allSheetTriples[c][p], 2, 2);
                rawSheets.AddRange(four);
            }
        }
        if (rawSheets.Count != TOTAL) throw new Exception("Expected 60 frames, got " + rawSheets.Count);

        // 3. Multi-Scale Rigid Helmet NCC Template Matching on ALL 60 raw sheet frames (same basePitchF01 = 3.00 as 30f Combo!)
        double basePitchF01 = 3.00;
        double[] rawScales = new double[TOTAL];
        double[] rawNccs   = new double[TOTAL];
        int[] rawHx0       = new int[TOTAL];
        int[] rawHy0       = new int[TOTAL];

        for (int i = 0; i < TOTAL; i++)
        {
            double bestS, bestNcc; int bestCx, bestCy;
            MatchHelmetTemplateMultiScale(rawSheets[i], helmetTmpl, 0.78, 1.38, 0.02, out bestS, out bestCx, out bestCy, out bestNcc);
            rawScales[i] = bestS; rawNccs[i] = bestNcc; rawHx0[i] = bestCx; rawHy0[i] = bestCy;
        }
        helmetTmpl.Dispose();

        // NCC-confidence stabilization per 4-frame sheet (15 sheets total)
        for (int q = 0; q < 15; q++)
        {
            double wSum = 0, sSum = 0;
            for (int k = 0; k < 4; k++)
            {
                int idx = q * 4 + k;
                double w = Math.Pow(Math.Max(0.1, rawNccs[idx]), 4.0);
                wSum += w; sSum += rawScales[idx] * w;
            }
            double qConf = sSum / wSum;
            for (int k = 0; k < 4; k++)
            {
                int idx = q * 4 + k;
                if (rawNccs[idx] < 0.78)
                {
                    double alpha = Math.Max(0.0, (rawNccs[idx] - 0.50) / 0.28);
                    rawScales[idx] = rawScales[idx] * (alpha * 0.4) + qConf * (1.0 - alpha * 0.4);
                }
            }
        }

        // Proven sheet-slot surgical scale locks (applied on raw sheet indices BEFORE playback interleaving!)
        // 1. Run12 Ink A/B/C (raw 12..23): lock ALL 12 Run frames 1:1 to each other AND to Idle/Dash/Jump (0% jump at F07->F08!)
        for (int k = 12; k <= 15; k++) rawScales[k] *= 0.925;
        for (int k = 16; k <= 18; k++) rawScales[k] *= 0.935;
        rawScales[19] *= 0.985;
        for (int k = 20; k <= 23; k++) rawScales[k] *= 0.975;
        // 2. Dash A[3] PEAK (raw 27)
        rawScales[27] = Math.Max(rawScales[27], (rawScales[24] + rawScales[25] + rawScales[26]) / 3.0);
        // 3. Jump A (raw 36..39) & Jump Mid ascent (raw 44..45)
        for (int k = 36; k <= 39; k++) rawScales[k] *= 1.035;
        rawScales[44] *= 1.04;
        rawScales[45] *= 1.04;
        // 4. JumpAttack A (raw 48..51), B[0] HOLD (raw 52), and Mid (raw 56..59)
        rawScales[48] *= 1.10;
        rawScales[49] *= 1.035;
        rawScales[50] *= 1.035;
        rawScales[51] *= 1.07;
        rawScales[52] = (rawScales[53] + rawScales[54] + rawScales[55]) / 3.0;
        rawScales[56] *= 1.08;
        rawScales[57] *= 1.05;
        rawScales[58] *= 1.05;
        rawScales[59] *= 1.06;

        // Playback interleaving map (maps final 0..59 clip playback order -> raw sheet index 0..59!)
        int[] order = {
            // Idle (0..11): A0..3, B0..3, C0..3
             0,  1,  2,  3,  4,  5,  6,  7,  8,  9, 10, 11,
            // Run (12..23): Run12A 0..3, Run12B 0..3, Run12C 0..3 (true 6 frames/step!)
            12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23,
            // DashAttack (24..35): A0, M0, A1, A2, M1, A3(PEAK), M2(BURST), B0, B1, M3, B2, B3
            24, 32, 25, 26, 33, 27, 34, 28, 29, 35, 30, 31,
            // Jump (36..47): A0, J0, A1, A2, J1, A3(APEX), B0, J2, B1, B2(LAND), J3, B3
            36, 44, 37, 38, 45, 39, 40, 46, 41, 42, 47, 43,
            // JumpAttack (48..59): A0(Coil), P0(Ignite), A1(Whip), P1(Mid), P2(Dive), A2(Cleave), A3(SLAM), B0(HOLD), B1(Wrench), B2(Lift), P3(Settle), B3(Ready)
            48, 56, 49, 57, 58, 50, 51, 52, 53, 54, 59, 55
        };

        List<Bitmap> nativeAll = new List<Bitmap>();
        int[] natHx = new int[TOTAL];
        int[] natBy = new int[TOTAL];
        for (int i = 0; i < TOTAL; i++)
        {
            int srcIdx = order[i];
            double pitch = basePitchF01 * rawScales[srcIdx];
            int trimX, trimY;
            Bitmap nf = DownsampleToNativePixelGridWithOffsets(rawSheets[srcIdx], pitch, out trimX, out trimY);
            natHx[i] = Math.Max(4, Math.Min(nf.Width - 5, (int)Math.Round(rawHx0[srcIdx] / pitch) - trimX));
            natBy[i] = MeasureBootBottomNearBody(nf, natHx[i]);
            nativeAll.Add(nf);
            Console.WriteLine(string.Format("  {0}_F{1:D2} (raw#{2:D2}): scale={3:F3} (ncc={4:F3}) pitch={5:F2} -> native={6}x{7} (bootY={8})",
                clipNames[i / FPC], (i % FPC) + 1, srcIdx, rawScales[srcIdx], rawNccs[srcIdx], pitch, nf.Width, nf.Height, natBy[i]));
        }

        // Enhance Near (bright silver) vs Far (shadowed charcoal) leg contrast on Run F05..F08 (indices 16..19)
        // where Far Left Leg swings & lands in FRONT while Near Right Leg extends & kicks BACK!
        for (int idx = 16; idx <= 19; idx++)
            ApplyFarFrontLegShadow(nativeAll[idx], natHx[idx]);

        // Straighten & extend Idle F01 vertical spear (+14px matching 30f Combo F01/F30 exact!)
        // Note: Idle F01..F12 will be synthesized strictly from locked Idle F01 below (ZERO scale wobble / ZERO body growing!)
        nativeAll[0] = StraightenAndExtendVerticalSpear(nativeAll[0], 14);
        natBy[0] += 14;

        // 4. Unified cell size matching our 30-frame Combo cell standard
        int maxW = 0, maxH = 0;
        foreach (Bitmap f in nativeAll) { if (f.Width > maxW) maxW = f.Width; if (f.Height > maxH) maxH = f.Height; }
        int cellW = Math.Max(208, ((maxW + 24) / 8) * 8);
        int cellH = Math.Max(144, ((maxH + 10) / 8) * 8);
        int groundY = cellH - 8;
        int basePivotX = (int)(cellW * 0.37);
        Console.WriteLine(string.Format("Unified 60-frame moveset cell: {0}x{1}, groundY={2}, basePivotX={3} (maxNative={4}x{5})",
            cellW, cellH, groundY, basePivotX, maxW, maxH));

        // Natural grounded 12-frame athletic sprint: all 10 grounded frames flush on groundY=136; only F06 & F12 full airborne stretch skim -2px!
        int[] runDy  = { 0, 0, 0, 0, 0, -2, 0, 0, 0, 0, 0, -2 };
        int[] dashDx = { -4, -1, +3, +7, +11, +15, +13, +10, +7, +4, +2, 0 };
        int[] jAtkDx = { -2, 0, +2, +4, +6, +7, +8, +8, +6, +4, +2, 0 };

        List<Bitmap> alignedAll = new List<Bitmap>();
        for (int i = 0; i < TOTAL; i++)
        {
            int clip = i / FPC, fIdx = i % FPC;
            Bitmap f = nativeAll[i];
            int dx = 0, dy = 0;
            if (clip == 1) dy = runDy[fIdx];
            else if (clip == 2) dx = dashDx[fIdx];
            else if (clip == 4) dx = jAtkDx[fIdx];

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

        // Replace Idle F01..F12 (indices 0..11) with ZERO-SCALE-DRIFT locked-armor Idle + subtle 1px inhale + silky 12f wind-rippling crimson cloak!
        Bitmap lockedIdleF01 = (Bitmap)alignedAll[0].Clone();
        List<Bitmap> crispIdle12 = SynthesizeZeroDriftIdle12(lockedIdleF01);
        for (int k = 0; k < FPC; k++)
        {
            alignedAll[k].Dispose();
            alignedAll[k] = crispIdle12[k];
        }
        lockedIdleF01.Dispose();

        // Replace Run F01..F12 (indices 12..23) losslessly with GPT-6.3-astra's dedicated 12-frame pixel-crafted Run
        // (exact 1:1 native pixel copy padded into unified cellW x cellH, helmetX 81.5 -> basePivotX, groundY=136 exact!)
        string gpt63RunDir = Path.Combine(animRoot, "Polearm_Run_12f_Gpt63");
        if (Directory.Exists(gpt63RunDir) && File.Exists(Path.Combine(gpt63RunDir, "F01.png")))
        {
            int shiftX = basePivotX - 81;
            int shiftY = groundY - 136;
            for (int k = 0; k < FPC; k++)
            {
                string srcPath = Path.Combine(gpt63RunDir, string.Format("F{0:D2}.png", k + 1));
                using (Bitmap gSrc = new Bitmap(srcPath))
                {
                    Bitmap padded = new Bitmap(cellW, cellH, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(padded))
                    {
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.DrawImage(gSrc, shiftX, shiftY);
                    }
                    alignedAll[FPC + k].Dispose();
                    alignedAll[FPC + k] = padded;
                }
            }
            Console.WriteLine("Integrated GPT-6.3-astra 12f Run losslessly (shiftX=" + shiftX + ", shiftY=" + shiftY + ")!");
        }

        // 5. Save all 5 Unity-ready 12-frame Sprite Sheets (4x3 grid) + Auto _NormalMaps + Individual PNGs
        for (int c = 0; c < 5; c++)
        {
            string cname = clipNames[c];
            string subDir = Path.Combine(animRoot, "Polearm_" + cname + "_12f");
            Directory.CreateDirectory(subDir);
            Bitmap strip = new Bitmap(cellW * 4, cellH * 3, PixelFormat.Format32bppArgb);
            using (Graphics sg = Graphics.FromImage(strip))
            {
                sg.InterpolationMode = InterpolationMode.NearestNeighbor;
                for (int k = 0; k < FPC; k++)
                {
                    Bitmap fr = alignedAll[c * FPC + k];
                    fr.Save(Path.Combine(subDir, string.Format("F{0:D2}.png", k + 1)), ImageFormat.Png);
                    sg.DrawImage(fr, (k % 4) * cellW, (k / 4) * cellH);
                }
            }
            string sheetPath = Path.Combine(animRoot, string.Format("CHAR_Hero_E1_Polearm_{0}_12f_Sheet.png", cname));
            strip.Save(sheetPath, ImageFormat.Png);
            using (Bitmap norm = GenerateNormalMap(strip, 2.2f))
                norm.Save(Path.Combine(animRoot, string.Format("CHAR_Hero_E1_Polearm_{0}_12f_Sheet_NormalMap.png", cname)), ImageFormat.Png);
            strip.Dispose();
        }

        // 6. Export Master 5x12 (60-Frame) Contact Sheet + 24-Frame 20px Ruler Scale Audit Strip
        using (Bitmap masterSheet = BuildMaster60Sheet(alignedAll, clipNames, groundY, cellW, cellH))
        {
            masterSheet.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_60f_sheet.png"), ImageFormat.Png);
            masterSheet.Save(Path.Combine(artifactDir, "gate1_spear_moveset_60f_sheet.png"), ImageFormat.Png);
        }
        using (Bitmap auditStrip = BuildMovesetScaleAudit(alignedAll, groundY, cellW, cellH))
        {
            auditStrip.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_scale_audit.png"), ImageFormat.Png);
            auditStrip.Save(Path.Combine(artifactDir, "gate1_spear_moveset_scale_audit.png"), ImageFormat.Png);
        }

        // 7. Load 4 transition bridge frames cleanly from our scale-locked 30-frame Combo
        Bitmap bridgeLower1 = LoadAndAdaptBridge(Path.Combine(animRoot, "PolearmCombo30", "F02.png"), cellW, cellH, groundY, basePivotX);
        Bitmap bridgeLower2 = LoadAndAdaptBridge(Path.Combine(animRoot, "PolearmCombo30", "F03.png"), cellW, cellH, groundY, basePivotX);
        Bitmap bridgeRaise1 = LoadAndAdaptBridge(Path.Combine(animRoot, "PolearmCombo30", "F27.png"), cellW, cellH, groundY, basePivotX);
        Bitmap bridgeRaise2 = LoadAndAdaptBridge(Path.Combine(animRoot, "PolearmCombo30", "F29.png"), cellW, cellH, groundY, basePivotX);

        // 8. Export CONTINUOUS LIVE IN-GAME ACTION CHAIN SHOWCASE GIF (60-frame high-FPS moveset!)
        BuildContinuousIngameShowcaseGif(
            alignedAll, bridgeLower1, bridgeLower2, bridgeRaise1, bridgeRaise2,
            groundY, cellW, cellH,
            Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_chain_ingame.gif"),
            Path.Combine(artifactDir, "gate1_spear_moveset_chain_ingame.gif"));

        // 9. Export Isolated Studio Comparison GIF 1 (Idle 12f | Run 12f @ 16.7 FPS | Dash Attack 12f)
        BuildStudioTrioGif(
            alignedAll, groundY, cellW, cellH,
            Path.Combine(projectRoot, "Docs", "gate1_spear_idle_run_dash_studio.gif"),
            Path.Combine(artifactDir, "gate1_spear_idle_run_dash_studio.gif"));

        // 10. Export Isolated Studio Comparison GIF 2 (Normal Jump 12f vs Jump Rise -> Seamless Mid-Air Plunge Cleave 12f)
        BuildStudioJumpPairGif(
            alignedAll, groundY, cellW, cellH,
            Path.Combine(projectRoot, "Docs", "gate1_spear_jump_plunge_studio.gif"),
            Path.Combine(artifactDir, "gate1_spear_jump_plunge_studio.gif"));

        bridgeLower1.Dispose(); bridgeLower2.Dispose(); bridgeRaise1.Dispose(); bridgeRaise2.Dispose();
        foreach (Bitmap b in alignedAll) b.Dispose();
        foreach (Bitmap b in nativeAll) b.Dispose();
        foreach (Bitmap b in rawSheets) b.Dispose();
        Console.WriteLine("Spear 60-frame (5x12f) complete moveset & high-FPS showcase pipeline finished cleanly!");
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

        // 1. IDLE (12 frames @ 100ms/f calm silky breathing)
        for (int k = 0; k < 12; k++) add(all40[0 + k], 10, 0, 0, 0, false, "IDLE · 持矛待机 (12F)");
        // Smooth bridge Idle -> Run (lower spear cleanly)
        add(bLower1, 6, 0, 2, 0, false, "IDLE → RUN");
        add(bLower2, 6, 0, 4, 0, false, "IDLE → RUN");

        // 2. RUN (2 full 12f cycles = 24 frames @ 60ms/f = 16.7 FPS! 5px/frame = 30px/step exact grounded speed!)
        for (int loop = 0; loop < 2; loop++)
            for (int k = 0; k < 12; k++)
                add(all40[12 + k], 6, 0, 5, 0, false, "RUN · 持矛奔跑 (12F · 16.7FPS)");

        // 3. DASH ATTACK (12 frames straight out of Run!)
        int[] dashCs  = { 6, 6, 6, 6, 6, 10, 9, 7, 7, 7, 6, 6 };
        int[] dashScr = { 5, 8, 12, 13, 14, 12, 8, 5, 3, 2, 2, 4 };
        int[] dashShk = { 0, 0, 0, 0, 0, 2, 1, 0, 0, 0, 0, 0 };
        for (int k = 0; k < 12; k++)
            add(all40[24 + k], dashCs[k], 0, dashScr[k], dashShk[k], (k == 5), "DASH ATTACK · 冲刺攻击 (12F)");

        // 4. RUN (1 full 12f cycle recovery sprint)
        for (int k = 0; k < 12; k++) add(all40[12 + k], 6, 0, 5, 0, false, "RUN · 衔接奔跑 (12F)");

        // 5. FULL JUMP (12 frames with TRUE parabolic height arc!)
        int[] jumpCs  = { 6, 6, 6, 7, 7, 9, 7, 6, 6, 8, 7, 6 };
        int[] jumpY   = { 0, 6, 18, 32, 42, 46, 42, 32, 16, 0, 0, 0 };
        int[] jumpScr = { 4, 6, 6, 6, 6, 6, 6, 6, 6, 2, 2, 4 };
        int[] jumpShk = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0 };
        for (int k = 0; k < 12; k++)
            add(all40[36 + k], jumpCs[k], jumpY[k], jumpScr[k], jumpShk[k], false, "JUMP · 完整跳跃 (12F)");

        // 6. SHORT RUN-UP (6 frames = 1 clean half-stride)
        for (int k = 0; k < 6; k++) add(all40[12 + k], 6, 0, 5, 0, false, "RUN · 起跳助跑 (12F)");

        // 7. JUMP TAKEOFF + ASCENT (Jump F01..F06 rising into peak!) -> SEAMLESS MID-AIR BRANCH INTO 12-FRAME JUMP PLUNGE CLEAVE!
        for (int k = 0; k < 6; k++)
            add(all40[36 + k], jumpCs[k], jumpY[k], jumpScr[k], 0, false, "JUMP → 空中蓄势 (12F)");

        // Jump Plunge Cleave (12f: F01 Coil -> F02 Ignite -> F03 Whip -> F04 Mid -> F05 Dive -> F06 Cleave -> F07 SLAM + SHOCKWAVE -> F08 HOLD -> F09..F12 Recovery!)
        int[] jAtkCs  = { 7, 6, 6, 6, 6, 6, 11, 12, 8, 7, 7, 7 };
        int[] jAtkY   = { 46, 45, 38, 28, 16, 6, 0, 0, 0, 0, 0, 0 };
        int[] jAtkScr = { 4, 4, 5, 5, 5, 4, 2, 0, 0, 0, 0, 1 };
        int[] jAtkShk = { 0, 0, 0, 0, 0, 0, 3, 2, 0, 0, 0, 0 };
        for (int k = 0; k < 12; k++)
            add(all40[48 + k], jAtkCs[k], jAtkY[k], jAtkScr[k], jAtkShk[k], (k == 6), "JUMP ATTACK · 跳跃下劈 (12F)");

        // Smooth bridge back to upright Idle
        add(bRaise1, 8, 0, 0, 0, false, "RECOVERY → IDLE");
        add(bRaise2, 8, 0, 0, 0, false, "RECOVERY → IDLE");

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
        // 24-tick synchronized 2x Studio Trio @ crisp 6cs (16.7 FPS!) so Run plays 2 full silky 12f cycles,
        // Idle breathes smoothly (1 full 12f cycle @ 120ms/f), and DashAttack bursts cleanly with impact hold!
        int scale = 2, pad = 12, hdr = 34;
        int bw = cellW * scale, bh = cellH * scale;
        int W = pad * 4 + bw * 3, H = hdr + pad * 2 + bh;
        int[] delays = new int[24];
        for (int t = 0; t < 24; t++) delays[t] = 6;
        int[] idleMap = { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11 };
        int[] runMap  = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
        int[] dashMap = { 0, 1, 2, 3, 4, 5, 5, 6, 6, 7, 8, 9, 10, 11, 11, 0, 1, 2, 3, 4, 5, 6, 9, 11 };
        int[][] clipMaps = { idleMap, runMap, dashMap };
        string[] titles = { "1. 持矛待机 IDLE (12F)", "2. 持矛奔跑 RUN (12F · 16.7FPS)", "3. 冲刺攻击 DASH ATTACK (12F)" };

        List<Bitmap> frames = new List<Bitmap>();
        for (int t = 0; t < 24; t++)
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
                    g.DrawImage(all40[c * 12 + k], new Rectangle(x, y, bw, bh));
                    g.DrawRectangle(pB, x, y, bw, bh);
                    g.DrawString(string.Format("{0}  [{1:D2}/12]", titles[c], k + 1), fT, bC, x + 4, 8);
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
        // 18-tick synchronized 2x Studio Pair @ crisp 6-7cs (~15-16.7 FPS!):
        // Left: Normal Jump (12f) + 6f Run stride
        // Right: Jump Rise (6f) -> Seamless Mid-Air Branch into 12f Jump Plunge Cleave!
        int scale = 2, pad = 12, hdr = 34, extraAirPx = 48;
        int bw = cellW * scale, bh = (cellH + extraAirPx) * scale;
        int W = pad * 3 + bw * 2, H = hdr + pad * 2 + bh;
        int[] delays  = { 6, 6, 6, 7, 7, 8, 7, 6, 6, 6, 6, 6, 11, 12, 8, 7, 7, 7 };

        int[] normIdx = { 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 12, 13, 14, 15, 16, 17 };
        int[] normY   = { 0, 6, 18, 32, 42, 46, 42, 32, 16, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        int[] plgIdx  = { 36, 37, 38, 39, 40, 41, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59 };
        int[] plgY    = { 0, 6, 18, 32, 42, 46, 46, 45, 38, 28, 16, 6, 0, 0, 0, 0, 0, 0 };

        List<Bitmap> frames = new List<Bitmap>();
        for (int k = 0; k < 18; k++)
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

                // Left: Normal Jump 12f
                int lx = pad, y0 = hdr;
                int floorScreenY = y0 + (extraAirPx + groundY) * scale;
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30)), lx, y0, bw, bh);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)), lx, floorScreenY, bw, y0 + bh - floorScreenY);
                g.DrawLine(pF, lx, floorScreenY, lx + bw, floorScreenY);
                g.DrawImage(all40[normIdx[k]], new Rectangle(lx, y0 + (extraAirPx - normY[k]) * scale, bw, cellH * scale));
                g.DrawRectangle(pB, lx, y0, bw, bh);
                g.DrawString(string.Format("4. 完整跳跃 JUMP (12F)  [{0:D2}/18]", k + 1), fT, bC, lx + 4, 8);

                // Right: Jump Rise (6f) -> Seamless Mid-Air Plunge Cleave (12f)
                int rx = pad * 2 + bw;
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30)), rx, y0, bw, bh);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)), rx, floorScreenY, bw, y0 + bh - floorScreenY);
                g.DrawLine(pF, rx, floorScreenY, rx + bw, floorScreenY);
                int shk = (k == 12) ? 4 : ((k == 13) ? -2 : 0);
                g.DrawImage(all40[plgIdx[k]], new Rectangle(rx, y0 + (extraAirPx - plgY[k]) * scale + shk, bw, cellH * scale));
                g.DrawRectangle(pB, rx, y0, bw, bh);
                string rTag = (k < 6) ? "JUMP 起跳上升" : "→ 空中衔接下劈砸地 (12F)";
                g.DrawString(string.Format("5. 跳跃攻击 ({0})  [{1:D2}/18]", rTag, k + 1), fT, (k >= 6 && k <= 13) ? bR : bC, rx + 4, 8);
            }
            frames.Add(b);
        }
        SaveAnimatedGif(frames, delays, projOut);
        SaveAnimatedGif(frames, delays, artOut);
        foreach (Bitmap b in frames) b.Dispose();
    }

    private static Bitmap BuildMaster60Sheet(List<Bitmap> all60, string[] clipNames, int groundY, int cellW, int cellH)
    {
        // 12 cols x 5 rows = 60 frames!
        int cols = 12, rows = 5, pad = 6, hdr = 58, lbl = 18;
        int W = pad * (cols + 1) + cellW * cols;
        int H = hdr + pad * (rows + 1) + (cellH + lbl) * rows;

        Bitmap sheet = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode   = PixelOffsetMode.Half;
            g.Clear(Color.FromArgb(255, 0x14, 0x16, 0x1E));
            Font fH = new Font("Segoe UI", 18, FontStyle.Bold);
            Font fS = new Font("Segoe UI", 10f, FontStyle.Regular);
            Font fL = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
            Brush bM = new SolidBrush(Color.FromArgb(255, 0x9B, 0xA3, 0xB8));
            Brush bR = new SolidBrush(Color.FromArgb(255, 0xE8, 0x4C, 0x52));
            Pen pB = new Pen(Color.FromArgb(255, 0x35, 0x3C, 0x50), 1);
            Pen pG = new Pen(Color.FromArgb(110, 0xD9, 0x6A, 0x56), 1);

            g.DrawString("ERA 1 ROMAN SPEAR MOVESET — 60 SCALE-LOCKED FRAMES (ALL CLIPS >= 12F · 16.7 FPS HIGH-SMOOTHNESS STANDARD)", fH, bC, 16, 10);
            g.DrawString(string.Format("Cell: {0}×{1} Native Transparent PNG · 5 Clips × 12 Frames (+ 30F Combo = 90F Total) · Rigid F01 Helmet NCC Scale-Locked", cellW, cellH), fS, bM, 16, 36);

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    int x = pad + c * (cellW + pad);
                    int y = hdr + pad + r * (cellH + lbl + pad);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x22, 0x26, 0x32)), x, y, cellW, cellH);
                    g.DrawLine(pG, x, y + groundY, x + cellW, y + groundY);
                    g.DrawImage(all60[idx], x, y);
                    g.DrawRectangle(pB, x, y, cellW, cellH);
                    bool hi = (idx == 29 || idx == 30 || idx == 41 || idx == 53 || idx == 54 || idx == 55);
                    g.DrawString(string.Format("{0} F{1:D2}", clipNames[r], c + 1), fL, hi ? bR : bC, x + 3, y + cellH + 2);
                }
            }
        }
        return sheet;
    }

    private static Bitmap BuildMovesetScaleAudit(List<Bitmap> all60, int groundY, int cellW, int cellH)
    {
        // 24-frame 20px ruler audit: Row 1 = ALL 12 FRAMES of Run 12f (F01..F12); Row 2 = Key Cross-State Seams & New In-Betweens!
        int[] indices = { 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23,
                           0, 11, 28, 29, 30, 41, 45, 49, 51, 54, 55, 58 };
        string[] tags = { "Run12 F01", "Run12 F02", "Run12 F03 Down", "Run12 F04", "Run12 F05", "Run12 F06 Glide",
                          "Run12 F07", "Run12 F08", "Run12 F09 Down", "Run12 F10", "Run12 F11", "Run12 F12 Glide",
                          "Idle F01", "Idle F12", "Dash F05 Mid", "Dash F06 PEAK", "Dash F07 Burst", "Jump F06 APEX",
                          "Jump F10 Land", "JAtk F02 Ign", "JAtk F04 Mid", "JAtk F07 SLAM", "JAtk F08 HOLD", "JAtk F11 Settle" };
        int scale = 1, cols = 12, rows = 2;
        int bw = cellW * scale, bh = cellH * scale, pad = 6, hdr = 42, lbl = 18;
        int W = pad * (cols + 1) + bw * cols, H = hdr + pad * (rows + 1) + (bh + lbl) * rows;

        Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.Clear(Color.FromArgb(255, 0x16, 0x18, 0x22));
            Font fH = new Font("Segoe UI", 14, FontStyle.Bold);
            Font fL = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
            Brush bR = new SolidBrush(Color.FromArgb(255, 0xFF, 0x52, 0x58));
            Pen pG = new Pen(Color.FromArgb(160, 0x4C, 0xD9, 0x64), 1);
            Pen pY = new Pen(Color.FromArgb(100, 0xFF, 0xCC, 0x44), 1);
            Pen pBox = new Pen(Color.FromArgb(255, 0x3A, 0x42, 0x58), 1);

            g.DrawString("24-FRAME 20px RULER AUDIT: ALL 12 GPT-6.3 RUN FRAMES F01–F12 (TOP) + CROSS-STATE SEAMS (BOTTOM)", fH, bC, 16, 10);
            for (int k = 0; k < indices.Length; k++)
            {
                int col = k % cols, row = k / cols;
                int x = pad + col * (bw + pad), y = hdr + pad + row * (bh + lbl + pad);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x22, 0x26, 0x33)), x, y, bw, bh);
                g.DrawLine(pG, x, y + groundY * scale, x + bw, y + groundY * scale);
                for (int dy = 20; dy <= 120; dy += 20)
                    g.DrawLine(pY, x, y + (groundY - dy) * scale, x + bw, y + (groundY - dy) * scale);
                g.DrawImage(all60[indices[k]], new Rectangle(x, y, bw, bh));
                g.DrawRectangle(pBox, x, y, bw, bh);
                bool hi = (indices[k] == 29 || indices[k] == 54 || indices[k] == 55);
                g.DrawString(tags[k], fL, hi ? bR : bC, x + 3, y + bh + 2);
            }
        }
        return b;
    }

    // ==================== SHARED CORE CV & PIXEL UTILITIES ====================

    private static void ApplyFarFrontLegShadow(Bitmap sp, int hx)
    {
        // Gently shadow the forward Far Left Leg (right of body center, below leather skirt) on Run F05..F08
        // so Near Bright-Silver Right Leg (trailing back) vs Far Dark-Shadowed Left Leg (landing front) reads cleanly across all 12 frames!
        int w = sp.Width, h = sp.Height;
        int yStart = (int)(h * 0.62);
        int xSplit = hx - 2;
        for (int y = yStart; y < h; y++)
        {
            for (int x = Math.Max(0, xSplit); x < Math.Min(w, hx + 46); x++)
            {
                Color c = sp.GetPixel(x, y);
                if (c.A < 128) continue;
                int sat = Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B));
                int lum = (c.R + c.G + c.B) / 3;
                // Only shadow cool neutral steel/silver armor pixels (leave dark outlines & leather boots natural)
                if (sat < 38 && lum > 55)
                {
                    int nr = Math.Max(22, (int)(c.R * 0.66));
                    int ng = Math.Max(24, (int)(c.G * 0.68));
                    int nb = Math.Max(28, (int)(c.B * 0.74));
                    sp.SetPixel(x, y, Color.FromArgb(c.A, nr, ng, nb));
                }
            }
        }
    }

    private static List<Bitmap> SynthesizeZeroDriftIdle12(Bitmap f01)
    {
        // 100% ZERO-SCALE-DRIFT Idle 12f:
        // - Locked armored body, legs, boots, and planted vertical spear directly from f01 (0.00% growing/shrinking!)
        // - Upper torso & helmet only do a subtle, dignified 1px vertical inhale rise on F04..F08 (0 -> -1px -> 0)
        // - Crimson cloak, helmet plume tip & spear tassel animate with a silky, strictly periodic 12-frame travelling wind wave!
        int w = f01.Width, h = f01.Height;
        bool[,] isCloak = new bool[w, h];
        // Locate crimson cloak region cleanly to the left of the steel armor (x in [14..73], y in [48..126])
        for (int y = 48; y <= 126 && y < h; y++)
        {
            for (int x = 14; x <= 73 && x < w; x++)
            {
                Color c = f01.GetPixel(x, y);
                if (c.A < 128) continue;
                bool isRed = (c.R > 48 && c.R > c.G * 1.45 && c.R > c.B * 1.25);
                if (isRed) isCloak[x, y] = true;
            }
        }
        // Include dark outline & inner cloak lining pixels strictly belonging to the crimson cloak (left of x <= 71, not bright silver armor)
        bool[,] cloakWithOutline = (bool[,])isCloak.Clone();
        // Expand 3 iterations across dark lining pixels (lum <= 58) connected to red cloak so inner trailing hem shadows move solidly with cloak!
        for (int pass = 0; pass < 3; pass++)
        {
            bool[,] next = (bool[,])cloakWithOutline.Clone();
            for (int y = 48; y <= 127 && y < h; y++)
            {
                for (int x = 13; x <= 70 && x < w; x++)
                {
                    if (cloakWithOutline[x, y]) continue;
                    Color c = f01.GetPixel(x, y);
                    if (c.A < 128) continue;
                    int lum = (c.R + c.G + c.B) / 3;
                    if (lum > 62) continue;
                    // Do not touch boots at very bottom-right (x >= 56 && y >= 122)
                    if (x >= 56 && y >= 122) continue;
                    bool adj = false;
                    for (int dy = -1; dy <= 1 && !adj; dy++)
                        for (int dx = -1; dx <= 1 && !adj; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && nx < w && ny >= 0 && ny < h && cloakWithOutline[nx, ny]) adj = true;
                        }
                    if (adj) next[x, y] = true;
                }
            }
            cloakWithOutline = next;
        }

        int[] breathDy = { 0, 0, 0, -1, -1, -1, -1, -1, 0, 0, 0, 0 };
        List<Bitmap> outFrames = new List<Bitmap>();

        for (int k = 0; k < 12; k++)
        {
            Bitmap fr = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            double ph = (2.0 * Math.PI * k) / 12.0;
            int bDy = breathDy[k];

            // 1. Render silky periodic 12-frame wind-rippling crimson cloak FIRST (behind locked armor!)
            bool[,] drawnCloak = new bool[w, h];
            for (int y = 46; y <= 130 && y < h; y++)
            {
                for (int x = 8; x <= 74 && x < w; x++)
                {
                    double s = Math.Max(0.0, Math.Min(1.0, (y - 49.0) / 74.0));
                    double u = Math.Max(0.0, Math.Min(1.0, (73.0 - x) / 52.0));
                    double wave = Math.Sin(s * 4.4 - ph);
                    double dx = wave * (4.4 * s * Math.Pow(u, 0.52));
                    double dy = Math.Cos(s * 4.4 - ph) * (2.5 * s * u) + bDy * (1.0 - s);
                    int sx = (int)Math.Round(x - dx);
                    int sy = (int)Math.Round(y - dy);
                    if (sx < 0 || sx >= w || sy < 0 || sy >= h) continue;
                    if (!cloakWithOutline[sx, sy]) continue;

                    Color c = f01.GetPixel(sx, sy);
                    // Subtle travelling cloth-fold highlight/shadow strictly on red interior pixels
                    if (isCloak[sx, sy] && c.R > 65 && c.R > c.G * 1.6)
                    {
                        double fold = Math.Cos(s * 4.4 - ph) * s * u;
                        int delta = (fold > 0.24) ? +14 : ((fold < -0.24) ? -14 : 0);
                        if (delta != 0)
                        {
                            c = Color.FromArgb(255,
                                Math.Max(32, Math.Min(215, c.R + delta)),
                                Math.Max(8,  Math.Min(70,  c.G + delta / 4)),
                                Math.Max(12, Math.Min(82,  c.B + delta / 4)));
                        }
                    }
                    fr.SetPixel(x, y, c);
                    drawnCloak[x, y] = true;
                }
            }
            // Crisp 1px dark outline seal on any exposed outer cloak edge (zero ragged gaps!)
            for (int y = 47; y <= 129 && y < h - 1; y++)
            {
                for (int x = 9; x <= 73 && x < w - 1; x++)
                {
                    if (!drawnCloak[x, y]) continue;
                    Color c = fr.GetPixel(x, y);
                    if (c.R <= 52) continue; // already dark outline
                    bool edge = !(drawnCloak[x - 1, y] && drawnCloak[x + 1, y] && drawnCloak[x, y - 1] && drawnCloak[x, y + 1]);
                    if (edge && x < 70)
                        fr.SetPixel(x, y, Color.FromArgb(255, 0x16, 0x10, 0x16));
                }
            }

            // 2. Composite 100% LOCKED ARMOR, LEGS, BOOTS, AND VERTICAL SPEAR cleanly ON TOP!
            //    - Spear (x >= 95) & Lower Body (y >= 78) stay 100% stationary (0px drift!)
            //    - Upper Torso + Helmet (y <= 77, x in [62..94]) shift ONLY by bDy (0 or -1px)
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (cloakWithOutline[x, y]) continue;
                    Color c = f01.GetPixel(x, y);
                    if (c.A < 128) continue;

                    // Subtle 1px wind flutter on hanging crimson spear tassel (y=33..42, x=98..106)
                    if (x >= 98 && x <= 106 && y >= 33 && y <= 42 && c.R > 85 && c.R > c.G * 1.8)
                    {
                        int tdx = (Math.Sin(ph) > 0.35) ? -1 : 0;
                        int tx = Math.Max(0, Math.Min(w - 1, x + tdx));
                        fr.SetPixel(tx, y, c);
                        continue;
                    }

                    // Stationary spear shaft/blade (x >= 95) and grounded waist/skirt/legs/boots (y >= 78)
                    if (x >= 95 || y >= 78)
                    {
                        fr.SetPixel(x, y, c);
                    }
                    else
                    {
                        // Upper torso & helmet: gentle 0 / -1px vertical inhale ONLY (0% scale drift, zero detached helmet crest slit!)
                        int ty = Math.Max(0, y + bDy);
                        fr.SetPixel(x, ty, c);
                        // Seal the 1px belt seam at y=77 when torso rises by -1px
                        if (bDy == -1 && y == 77)
                            fr.SetPixel(x, 77, c);
                    }
                }
            }
            outFrames.Add(fr);
        }
        return outFrames;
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
        int lx = Math.Max(0, hx - 54);
        int rx = Math.Min(w - 1, hx + 28);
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
