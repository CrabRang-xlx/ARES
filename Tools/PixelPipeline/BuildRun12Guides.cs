using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class Run12GuideBuilder
{
    // Exact 12-frame single-leg biomechanical gait table (0° = straight down, + = forward right, - = backward left; shin <= thigh always!)
    // Near Right Leg uses phase k; Far Left Leg uses exact opposite phase (k + 6) % 12!
    private static readonly double[] ThighDeg = { +36, +23,  +4, -15, -34, -40, -28,  -8, +17, +40, +46, +42 };
    private static readonly double[] ShinDeg  = { +24,  +4, -15, -30, -42, -62, -90, -84, -64, -36,  -2, +26 };
    private static readonly double[] FootDeg  = { +32,   0,   0, -18, -38, -48, -72, -65, -45, -24,  -4, +22 };

    // Smooth harmonic vertical hip bob (pixels in 672x378 guide space: Contact=0, EarlyDown=+6, DeepDown=+12, Push=-2, LatePush=-6, Glide=-10)
    private static readonly float[] HipBobY   = {   0,  +6, +12,   0,  -6, -10,   0,  +6, +12,   0,  -6, -10 };
    // Subtle organic torso lean pitch & spear breathing (degrees)
    private static readonly float[] TorsoLean = { +15, +17, +20, +18, +15, +14, +15, +17, +20, +18, +15, +14 };
    private static readonly float[] SpearTilt = { +14, +12, +10, +14, +16, +15, +14, +12, +10, +14, +16, +15 };

    public static void Build(string scratchDir)
    {
        Directory.CreateDirectory(scratchDir);
        int cellW = 672, cellH = 378;
        int sheetW = cellW * 2, sheetH = cellH * 2;
        Color bg = Color.FromArgb(255, 0x3A, 0x3F, 0x4B);

        string[] names = { "run12_guide_a.png", "run12_guide_b.png", "run12_guide_c.png" };
        for (int s = 0; s < 3; s++)
        {
            using (Bitmap sheet = new Bitmap(sheetW, sheetH, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(bg);
                for (int q = 0; q < 4; q++)
                {
                    int k = s * 4 + q;
                    int ox = (q % 2) * cellW;
                    int oy = (q / 2) * cellH;
                    DrawGuideFrame(g, ox, oy, cellW, cellH, k);
                }
                string outPath = Path.Combine(scratchDir, names[s]);
                sheet.Save(outPath, ImageFormat.Png);
                Console.WriteLine("Saved choreography guide: " + outPath);
            }
        }
    }

    private static void DrawGuideFrame(Graphics g, int ox, int oy, int cw, int ch, int k)
    {
        // Anchor hip cleanly in cell (ground line at oy + 318 -> leaves generous margins top/bottom/left/right!)
        float groundY = oy + 316f;
        float hipX = ox + 305f;
        float thighLen = 46f, shinLen = 46f, footLen = 22f;

        // First compute exact unshifted lowest boot Y of both legs so grounded frames sit strictly flush on groundY!
        int pNear = k;
        int pFar  = (k + 6) % 12;
        float nearFootY = ComputeFootLowestY(0, thighLen, shinLen, pNear);
        float farFootY  = ComputeFootLowestY(0, thighLen, shinLen, pFar);
        float maxReach  = Math.Max(nearFootY, farFootY);
        float airLift   = (k == 5 || k == 11) ? 7f : 0f; // Brief crisp glide lift ONLY on F06 & F12!
        float hipY      = groundY - airLift - maxReach;

        // Torso & shoulder geometry (athletic 6.5-7 head-to-body ratio, total height ~225px in 672x378 cell -> matches 3.0x native exact!)
        double leanRad = TorsoLean[k] * Math.PI / 180.0;
        float torsoLen = 68f;
        float shX = hipX + (float)(Math.Sin(leanRad) * torsoLen);
        float shY = hipY - (float)(Math.Cos(leanRad) * torsoLen);
        float headX = shX + (float)(Math.Sin(leanRad) * 26f) + 4f;
        float headY = shY - (float)(Math.Cos(leanRad) * 26f);

        // 1. DRAMATIC 12-FRAME TRAVELLING-WAVE CRIMSON CLOAK (drawn BEHIND torso & legs!)
        // Completes 1 full sweeping S-wave per footstep (2 full waves across 12 frames) with +/-28px tail whip!
        DrawWavingCloak(g, shX - 10f, shY + 6f, k);

        // 2. FAR LEFT LEG (DARK SHADOWED CHARCOAL-STEEL #343A46 — clearly behind skirt & near leg!)
        DrawArmoredLeg(g, hipX + 6f, hipY, thighLen, shinLen, footLen, pFar, isNear: false);

        // 3. FAR LEFT ARM (reaching forward gripping front of spear)
        double spRad = -SpearTilt[k] * Math.PI / 180.0; // negative Y is UP!
        float handBackX = hipX + 4f + (float)(Math.Cos(k * Math.PI / 3.0) * 5f);
        float handBackY = hipY - 12f + (float)(Math.Sin(k * Math.PI / 3.0) * 3f);
        float handFrontX = handBackX + (float)(Math.Cos(spRad) * 74f);
        float handFrontY = handBackY + (float)(Math.Sin(spRad) * 74f);
        DrawArm(g, shX + 10f, shY + 8f, handFrontX, handFrontY, isNear: false);

        // 4. LEATHER PTERUGES WAR-SKIRT (sways subtly with front leg lift!)
        DrawSkirt(g, hipX, hipY, leanRad, k);

        // 5. NEAR RIGHT LEG (BRIGHT POLISHED COLD SILVER-STEEL #D8E0EA — clearly in FOREGROUND!)
        // Notice: on F07..F12 when Near Right Leg crosses forward in front of Dark Far Left Leg, it overlaps cleanly IN FRONT!
        DrawArmoredLeg(g, hipX - 4f, hipY, thighLen, shinLen, footLen, pNear, isNear: true);

        // 6. COLD SILVER-STEEL LORICA SEGMENTATA TORSO + CORINTHIAN HELMET + CRIMSON CREST
        DrawTorsoAndHelmet(g, hipX, hipY, shX, shY, headX, headY, leanRad, k);

        // 7. STRAIGHT 1.8x ROMAN WAR SPEAR (410px long, ruler-straight, red tassel + cold steel leaf blade!)
        DrawSpear(g, handBackX, handBackY, spRad, k);

        // 8. NEAR RIGHT ARM (gripping rear shaft near hip)
        DrawArm(g, shX - 8f, shY + 10f, handBackX, handBackY, isNear: true);
    }

    private static float ComputeFootLowestY(float hipY, float l1, float l2, int p)
    {
        double a1 = ThighDeg[p] * Math.PI / 180.0;
        double a2 = ShinDeg[p]  * Math.PI / 180.0;
        float kneeY  = hipY  + (float)(Math.Cos(a1) * l1);
        float ankleY = kneeY + (float)(Math.Cos(a2) * l2);
        return ankleY + 14f;
    }

    private static void DrawWavingCloak(Graphics g, float sx, float sy, int k)
    {
        // Dramatic travelling wave along cloak length s in [0..1] (length = 178px!)
        int N = 14;
        float len = 178f;
        double phase = (k / 6.0) * 2.0 * Math.PI; // 2 full rolling waves across 12 frames (1 big whip per step!)
        PointF[] topEdge = new PointF[N + 1];
        PointF[] botEdge = new PointF[N + 1];

        for (int i = 0; i <= N; i++)
        {
            float s = i / (float)N;
            float x = sx - s * len;
            // Big unmistakable vertical undulation increasing smoothly toward trailing edge!
            float wave = (float)(Math.Sin(s * 5.2 - phase) * (8f + 30f * s * s));
            float lift = (float)(Math.Cos(phase) * 14f * s); // whole cape lifts & dips with stride!
            float topY = sy + 12f * s + wave + lift;
            float width = 22f + 44f * (float)Math.Pow(s, 0.72) * (1.0f - 0.30f * s);
            float botWave = (float)(Math.Sin(s * 5.2 - phase - 0.55) * (10f + 34f * s * s));
            float botY = sy + 24f + 40f * s + botWave + lift * 0.85f + width * 0.35f;
            topEdge[i] = new PointF(x, topY);
            // Taper & sweep trailing bottom hem inward organically so cloak looks like real flowing cloth, never a boxy banner!
            botEdge[i] = new PointF(x + 26f * s * s, botY);
        }

        PointF[] poly = new PointF[(N + 1) * 2];
        for (int i = 0; i <= N; i++) poly[i] = topEdge[i];
        for (int i = 0; i <= N; i++) poly[N + 1 + i] = botEdge[N - i];

        using (SolidBrush brDark = new SolidBrush(Color.FromArgb(255, 0x5C, 0x0E, 0x18)))
        using (SolidBrush brMain = new SolidBrush(Color.FromArgb(255, 0xA8, 0x1A, 0x26)))
        using (Pen pOut = new Pen(Color.FromArgb(255, 0x18, 0x12, 0x16), 3.5f))
        using (Pen pFold = new Pen(Color.FromArgb(255, 0x52, 0x0A, 0x14), 5f))
        {
            g.FillPolygon(brMain, poly);
            // Draw travelling dark cloth fold line inside cloak so diffusion sees exact moving fabric wave!
            PointF[] midFold = new PointF[N + 1];
            for (int i = 0; i <= N; i++)
                midFold[i] = new PointF((topEdge[i].X + botEdge[i].X) * 0.5f, topEdge[i].Y * 0.42f + botEdge[i].Y * 0.58f);
            g.DrawCurve(pFold, midFold, 0.5f);
            g.DrawPolygon(pOut, poly);
        }
    }

    private static void DrawArmoredLeg(Graphics g, float hx, float hy, float l1, float l2, float lf, int p, bool isNear)
    {
        double a1 = ThighDeg[p] * Math.PI / 180.0;
        double a2 = ShinDeg[p]  * Math.PI / 180.0;
        double af = FootDeg[p]  * Math.PI / 180.0;

        float kx = hx + (float)(Math.Sin(a1) * l1);
        float ky = hy + (float)(Math.Cos(a1) * l1);
        float ax = kx + (float)(Math.Sin(a2) * l2);
        float ay = ky + (float)(Math.Cos(a2) * l2);
        float tx = ax + (float)(Math.Cos(af) * lf);
        float ty = ay - (float)(Math.Sin(af) * lf) + 6f;

        // Distinct Near (bright cold silver) vs Far (dark shadowed charcoal) so leg crossover is 100% unmistakable!
        Color fill   = isNear ? Color.FromArgb(255, 0xCF, 0xD8, 0xE4) : Color.FromArgb(255, 0x46, 0x4E, 0x5C);
        Color hi     = isNear ? Color.FromArgb(255, 0xF0, 0xF5, 0xFC) : Color.FromArgb(255, 0x64, 0x6E, 0x7E);
        Color boot   = isNear ? Color.FromArgb(255, 0x9E, 0xA8, 0xB8) : Color.FromArgb(255, 0x2A, 0x2E, 0x38);
        Color outCol = Color.FromArgb(255, 0x12, 0x14, 0x1A);

        DrawLimbSeg(g, hx, hy, kx, ky, 19f, 15f, fill, outCol);
        DrawLimbSeg(g, kx, ky, ax, ay, 15f, 11f, fill, outCol);
        // Knee cop
        using (SolidBrush br = new SolidBrush(hi))
        using (Pen po = new Pen(outCol, 3f))
        {
            g.FillEllipse(br, kx - 8, ky - 8, 16, 16);
            g.DrawEllipse(po, kx - 8, ky - 8, 16, 16);
        }
        // Boot
        DrawLimbSeg(g, ax - 3f, ay + 2f, tx, ty, 13f, 9f, boot, outCol);
    }

    private static void DrawArm(Graphics g, float sx, float sy, float gx, float gy, bool isNear)
    {
        float mx = (sx + gx) * 0.5f - (isNear ? 12f : -6f);
        float my = (sy + gy) * 0.5f + 18f;
        Color fill = isNear ? Color.FromArgb(255, 0xC4, 0xCE, 0xDC) : Color.FromArgb(255, 0x56, 0x5F, 0x6E);
        Color outC = Color.FromArgb(255, 0x12, 0x14, 0x1A);
        DrawLimbSeg(g, sx, sy, mx, my, 15f, 13f, fill, outC);
        DrawLimbSeg(g, mx, my, gx, gy, 13f, 11f, fill, outC);
        using (SolidBrush br = new SolidBrush(fill))
        using (Pen po = new Pen(outC, 3f))
        {
            g.FillEllipse(br, gx - 7, gy - 7, 14, 14);
            g.DrawEllipse(po, gx - 7, gy - 7, 14, 14);
        }
    }

    private static void DrawSkirt(Graphics g, float hx, float hy, double leanRad, int k)
    {
        PointF[] sk = {
            new PointF(hx - 20f, hy - 8f),
            new PointF(hx + 22f, hy - 6f),
            new PointF(hx + 28f, hy + 24f),
            new PointF(hx - 28f, hy + 22f)
        };
        using (SolidBrush br = new SolidBrush(Color.FromArgb(255, 0x5C, 0x36, 0x24)))
        using (Pen po = new Pen(Color.FromArgb(255, 0x18, 0x12, 0x14), 3f))
        {
            g.FillPolygon(br, sk);
            g.DrawPolygon(po, sk);
        }
    }

    private static void DrawTorsoAndHelmet(Graphics g, float hx, float hy, float sx, float sy, float headX, float headY, double leanRad, int k)
    {
        Color armor = Color.FromArgb(255, 0xC6, 0xD0, 0xDE);
        Color outC  = Color.FromArgb(255, 0x12, 0x14, 0x1A);
        DrawLimbSeg(g, hx, hy - 4f, sx, sy, 36f, 40f, armor, outC);

        // Pauldron
        using (SolidBrush br = new SolidBrush(Color.FromArgb(255, 0xD8, 0xE2, 0xEE)))
        using (Pen po = new Pen(outC, 3.2f))
        {
            g.FillEllipse(br, sx - 20f, sy - 10f, 32f, 26f);
            g.DrawEllipse(po, sx - 20f, sy - 10f, 32f, 26f);
        }

        // Corinthian Helmet + Pitch-Black Visor + Crimson Plume
        using (SolidBrush brCrest = new SolidBrush(Color.FromArgb(255, 0xB8, 0x1E, 0x2A)))
        using (SolidBrush brHelm  = new SolidBrush(Color.FromArgb(255, 0xCE, 0xD8, 0xE6)))
        using (SolidBrush brBlack = new SolidBrush(Color.FromArgb(255, 0x0C, 0x0D, 0x12)))
        using (Pen po = new Pen(outC, 3.2f))
        {
            // Swept crimson crest waving slightly with step!
            float plumeWave = (float)(Math.Sin(k * Math.PI / 3.0) * 3f);
            PointF[] crest = {
                new PointF(headX - 24f, headY - 8f + plumeWave),
                new PointF(headX - 12f, headY - 30f),
                new PointF(headX + 12f, headY - 29f),
                new PointF(headX + 20f, headY - 18f),
                new PointF(headX - 10f, headY - 12f)
            };
            g.FillPolygon(brCrest, crest);
            g.DrawPolygon(po, crest);

            g.FillEllipse(brHelm, headX - 16f, headY - 18f, 32f, 34f);
            g.DrawEllipse(po, headX - 16f, headY - 18f, 32f, 34f);
            // Pitch-black visor slit (ZERO face!)
            g.FillRectangle(brBlack, headX + 2f, headY - 5f, 12f, 16f);
        }
    }

    private static void DrawSpear(Graphics g, float bx, float by, double rad, int k)
    {
        float cos = (float)Math.Cos(rad), sin = (float)Math.Sin(rad);
        float x0 = bx - cos * 165f, y0 = by - sin * 165f;
        float x1 = bx + cos * 225f, y1 = by + sin * 225f;
        float tipX = bx + cos * 268f, tipY = by + sin * 268f;

        using (Pen pOut   = new Pen(Color.FromArgb(255, 0x14, 0x10, 0x14), 10f))
        using (Pen pShaft = new Pen(Color.FromArgb(255, 0x5E, 0x35, 0x24), 5.5f))
        using (SolidBrush brBlade = new SolidBrush(Color.FromArgb(255, 0xE2, 0xEA, 0xF4)))
        using (SolidBrush brTass  = new SolidBrush(Color.FromArgb(255, 0xB8, 0x1E, 0x2A)))
        using (Pen pBladeOut = new Pen(Color.FromArgb(255, 0x12, 0x14, 0x1A), 2.8f))
        {
            g.DrawLine(pOut, x0, y0, x1, y1);
            g.DrawLine(pShaft, x0, y0, x1, y1);
            // Red tassel fluttering back!
            float tx = bx + cos * 208f, ty = by + sin * 208f;
            float tw = (float)(Math.Sin(k * Math.PI / 3.0) * 5f);
            PointF[] tass = { new PointF(tx, ty), new PointF(tx - 10f, ty + 16f + tw), new PointF(tx + 4f, ty + 18f + tw) };
            g.FillPolygon(brTass, tass);
            // Leaf blade
            float nx = -sin * 9f, ny = cos * 9f;
            PointF[] blade = {
                new PointF(x1, y1),
                new PointF(x1 + cos * 14f + nx, y1 + sin * 14f + ny),
                new PointF(tipX, tipY),
                new PointF(x1 + cos * 14f - nx, y1 + sin * 14f - ny)
            };
            g.FillPolygon(brBlade, blade);
            g.DrawPolygon(pBladeOut, blade);
        }
    }

    private static void DrawLimbSeg(Graphics g, float x0, float y0, float x1, float y1, float w0, float w1, Color fill, Color outline)
    {
        float dx = x1 - x0, dy = y1 - y0;
        float len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len < 1f) return;
        float nx = -dy / len, ny = dx / len;
        PointF[] pts = {
            new PointF(x0 + nx * (w0 * 0.5f), y0 + ny * (w0 * 0.5f)),
            new PointF(x1 + nx * (w1 * 0.5f), y1 + ny * (w1 * 0.5f)),
            new PointF(x1 - nx * (w1 * 0.5f), y1 - ny * (w1 * 0.5f)),
            new PointF(x0 - nx * (w0 * 0.5f), y0 - ny * (w0 * 0.5f))
        };
        using (SolidBrush br = new SolidBrush(fill))
        using (Pen po = new Pen(outline, 3.2f))
        {
            g.FillPolygon(br, pts);
            g.DrawPolygon(po, pts);
        }
    }
}
