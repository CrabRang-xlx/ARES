using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// Unified 60-Frame (5 x 12f) Native-Pixel Roman Spear Animator for EpochOfWar
// Combines GPT-6.3's zero-flicker inverse-sampled native-pixel rig, analytic boot grounding,
// and material-space 8-tone travelling-wave cloth shading with heavier sculpted Roman armor plates
// and pure pixel-art combat VFX across ALL 5 clips: Idle, Run, DashAttack, Jump, JumpAttack.
public static class UnifiedSpearMoveset
{
    public const int W = 232, H = 144, Ground = 136, PivotX = 86;
    const double D = Math.PI / 180.0;

    // Unified 16-bit dark-fantasy pixel palette (100% consistent across all 60 frames!)
    const int Ink = 0x080811;
    static readonly int[] Steel = {
        Ink, 0x10111c, 0x1b1c29, 0x2a2e3c, 0x41495a, 0x566477,
        0x728393, 0x92a4b1, 0xb1c2ce, 0xd4e2e9, 0xf6fbff
    };
    static readonly int[] SteelDim = { 0, 1, 1, 2, 2, 3, 3, 4, 5, 6, 7 };
    static readonly int[] Leather = { 0x0f090f, 0x211419, 0x331d1c, 0x492a24, 0x663b2e, 0x966047, 0xd39362 };
    static readonly int[] Wine = {
        0x1d0613, 0x330817, 0x4b0a1c, 0x650d21, 0x811125, 0x9c182b, 0xb72032, 0xd13741
    };
    // Pure crisp pixel-art fiery combat VFX ramp (dark crimson -> bright orange -> hot gold -> incandescent white)
    static readonly int[] Fire = { 0x3a0812, 0x8c161e, 0xd9381e, 0xf57422, 0xffbe3b, 0xfff5cc };
    // Crisp stone dust ramp
    static readonly int[] Dust = { 0x2a2d3a, 0x565b6c, 0x8a8f9e, 0xc4c8d4 };

    const byte PNone = 0, PCape = 1, PTorso = 2, PCrest = 3, PFoot = 4, PRod = 5, PVfx = 6;

    static int R(double n) { return (int)Math.Floor(n + 0.5); }
    static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
    static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

    sealed class Cell
    {
        public int[,] rgb = new int[W, H];
        public byte[,] part = new byte[W, H];
        public int headX, headTopY;

        public void P(int x, int y, int c, byte k = PNone)
        {
            if (x < 0 || x >= W || y < 0 || y >= H) return;
            rgb[x, y] = c;
            part[x, y] = k;
        }

        public void Outline(byte k, int c, bool onlyEmpty = false)
        {
            List<int> pts = new List<int>();
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    if (part[x, y] == k) continue;
                    if (onlyEmpty && rgb[x, y] != 0) continue;
                    if (part[x - 1, y] == k || part[x + 1, y] == k || part[x, y - 1] == k || part[x, y + 1] == k)
                        pts.Add((y << 16) | x);
                }
            foreach (int code in pts) P(code & 0xFFFF, code >> 16, c, PNone);
        }

        public void Seal()
        {
            bool[,] done = new bool[W, H];
            int[] offsets = { -1, 1, W, -W };
            for (int i = 0; i < W * H; i++)
            {
                int sx = i % W, sy = i / W;
                if (rgb[sx, sy] != 0 || done[sx, sy]) continue;
                List<int> area = new List<int>();
                area.Add(i); done[sx, sy] = true;
                bool touchesBorder = (sx == 0 || sx == W - 1 || sy == 0 || sy == H - 1);
                for (int j = 0; j < area.Count; j++)
                {
                    int u = area[j], ux = u % W, uy = u / W;
                    foreach (int step in offsets)
                    {
                        int v = u + step;
                        if (v < 0 || v >= W * H) continue;
                        int vx = v % W, vy = v / W;
                        if (Math.Abs(vx - ux) > 1 || done[vx, vy] || rgb[vx, vy] != 0) continue;
                        if (vx == 0 || vx == W - 1 || vy == 0 || vy == H - 1) touchesBorder = true;
                        area.Add(v); done[vx, vy] = true;
                    }
                }
                if (!touchesBorder && area.Count <= 5)
                    foreach (int v in area) P(v % W, v / W, Ink, PNone);
            }
        }

        public Bitmap ToBitmap()
        {
            Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            BitmapData bd = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            byte[] buf = new byte[bd.Stride * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int c = rgb[x, y];
                    if (c == 0) continue;
                    int i = y * bd.Stride + x * 4;
                    buf[i] = (byte)(c & 0xFF);
                    buf[i + 1] = (byte)((c >> 8) & 0xFF);
                    buf[i + 2] = (byte)((c >> 16) & 0xFF);
                    buf[i + 3] = 255;
                }
            Marshal.Copy(buf, 0, bd.Scan0, buf.Length);
            b.UnlockBits(bd);
            return b;
        }
    }

    // ==================== HEAVY SCULPTED ROMAN ARMOR PLATES (UPGRADED VOLUME OVER GPT-6.3) ====================
    // Heavier muscular Roman cuisse thigh (14px wide -> fuller heroic silhouette!)
    static readonly string[] HeavyThigh = {
        "..00111111100.",
        ".011222333210.",
        "0112334445320.",
        "01bccdcddcb10.",
        "0122334556310.",
        "0112345667420.",
        "0112345678520.",
        "0112345788520.",
        ".012346788510.",
        ".01bccdddcb10.",
        ".012345677410.",
        ".012346788510.",
        ".012457899610.",
        "..02356898510.",
        "..0134677640..",
        "..0123455420..",
        "..01bccddcb0..",
        "..0112334210..",
        "...01122210...",
        "....001100...."
    };

    // Sculpted anatomical Roman greave (12px wide with curved calf muscle back & blazing vertical front shin crest!)
    static readonly string[] HeavyShin = {
        "...00111100.",
        "..011233210.",
        ".01bbccddb0.",
        "01234567860.",
        "01245678970.",
        "01356789A80.",
        "0136789AA90.",
        "0136789AA90.",
        "01357899A80.",
        "01246789970.",
        ".0135689870.",
        ".0135689860.",
        ".0134678860.",
        ".0124578750.",
        ".0123568740.",
        "..01bcddcb0.",
        "..013578630.",
        "..012456420.",
        "..01123320..",
        "...001110..."
    };

    // Winged Roman poleyn knee-cop (11x11 sculpted steel!)
    static readonly string[] HeavyKnee = {
        "...00000...",
        "..01357620.",
        ".013689A80.",
        "012579AA90.",
        "0124689A80.",
        "0113578970.",
        "0012467750.",
        ".012356520.",
        ".00123420..",
        "..001210...",
        "....000...."
    };

    // Heavy iron-shod Roman caliga/sabaton boot (17x9 solid mass with armored vamp & thick flat sole!)
    static readonly string[] HeavyBoot = {
        "..000000.........",
        "..0235430........",
        "01bccddc310......",
        "01bddcb25760.....",
        "01bcc01368A830...",
        "01bcb024689A8640.",
        "01abb013568998760",
        "00111001234567650",
        "00000000011122300"
    };

    // Layered segmented Roman manica arm plates (12px bicep + 11px flared gauntlet vambrace!)
    static readonly string[] HeavyBicep = {
        "..001122100.",
        ".0124567630.",
        "0135789A850.",
        "01234456420.",
        "01122234310.",
        "01356789740.",
        "024689AA850.",
        "01346786420.",
        ".012233210..",
        ".01bccdcb0..",
        "..01234210..",
        "...001100..."
    };

    static readonly string[] HeavyVambrace = {
        "..00122210.",
        ".013567850.",
        "0134667750.",
        "0123578980.",
        "0124689AA0.",
        "0124689AA0.",
        "0124578980.",
        ".013578860.",
        ".012467640.",
        "..0123320..",
        "..01bceb0..",
        "...00000..."
    };

    static readonly string[] HeavyGlove = {
        "..000000..",
        ".02579960.",
        "01489AA850",
        "0247889850",
        "0135645420",
        "0012322210",
        ".01110210.",
        "..000000.."
    };

    static readonly string[] HeavyFrontGrip = {
        "..000000..",
        ".03578670.",
        "0123329750",
        "0258982530",
        "0578986420",
        "0356654210",
        ".01233210.",
        "..000000.."
    };

    // Sculpted heavy 3-tier Roman shoulder pauldron (18x15 unobstructed!)
    static readonly string[] HeavyPauldron = {
        "....000000000.....",
        "..00246789A8630...",
        ".013689AAAA97520..",
        "01357899876543210.",
        "01223344332211110.",
        "01467899A98754210.",
        "025789AAA98764310.",
        "01345666554332110.",
        "01222333222111100.",
        "0135678898764310..",
        ".02467899875420...",
        ".0123445543310....",
        "..00112222100.....",
        "....0000000......."
    };

    // Sculpted heavy Roman steel breastplate + 3 subtle articulated lower lorica lames (directional front-lit, ZERO zebra stripes!)
    static readonly string[] HeavyCuirass = {
        ".....0000000000000......",
        "...0023445566654210.....",
        "..012345678898764210....",
        ".0123456789AAA975320....",
        ".012346789AAAA986420....",
        "0122356789AAAA9864210...",
        "01223567899AA98753210...",
        "012234567889987643210...",
        "011223456788876542110...",
        "011223456778765432100...",
        "011122344566554321100...",
        "01223456788987653210....",
        "01223456789998754210....",
        "01122345567766532100....",
        ".012234567888764320.....",
        ".012234567888764320.....",
        ".011223445665542100.....",
        ".01223456788765320......",
        ".01223456777654310......",
        "..011234566654210.......",
        "..011234566543210.......",
        "..011234555432100.......",
        "..0bccddddedddccb0......",
        "..0bcbcbbdfedbcbb0......",
        "...00000000000000......."
    };

    // Sharp leaf-blade Roman spearhead (24x9)
    static readonly string[] SpearBlade = {
        "...................0000.",
        ".............0000009A70.",
        ".......00000089AAAA840..",
        "....000689AAAAA98640....",
        ".00056999876544420......",
        "02432334566665310.......",
        ".00011112222100.........",
        "....000000000..........."
    };

    // Cached 1:1 locked Corinthian Helmet + Crimson Plume harvested directly from our approved hero!
    static int[,] HelmetRgb;
    static byte[,] HelmetPart;
    static int HelmW, HelmH, HelmPivotX, HelmPivotY; // pivot = neck/chin socket!

    static int Paint(char ch, bool far)
    {
        if (ch >= 'a') return Leather[ch - 'a'];
        int idx = (ch == 'A') ? 10 : (ch - '0');
        return Steel[far ? SteelDim[idx] : idx];
    }

    static int QuantizeColor(Color p)
    {
        if (p.R > 165 && p.G > 90 && p.B < 110) return p.G >= 150 ? 0xfab968 : 0xcc7637;
        if (p.R > p.B * 1.25 && p.R > 28) return Wine[Clamp(R((p.R - 27) / 26.0), 0, 7)];
        return Steel[Clamp(R((p.B - 10) / 24.0), 0, 10)];
    }

    static void LoadLockedHelmet(string gpt63F01Path)
    {
        using (Bitmap src = new Bitmap(gpt63F01Path))
        {
            // Exact unobstructed 1:1 Corinthian helmet & crimson crest box in Polearm_Run_12f_Gpt63/F01.png (216x144):
            // x in [66..95], y in [39..66]
            int x0 = 66, y0 = 39, x1 = 95, y1 = 66;
            HelmW = x1 - x0 + 1;
            HelmH = y1 - y0 + 1;
            HelmetRgb = new int[HelmW, HelmH];
            HelmetPart = new byte[HelmW, HelmH];
            for (int j = 0; j < HelmH; j++)
                for (int i = 0; i < HelmW; i++)
                {
                    int sx = x0 + i, sy = y0 + j;
                    if (sy >= 62 && sx < 70) continue; // exclude top of cloak behind neck
                    Color p = src.GetPixel(sx, sy);
                    if (p.A < 128) continue;
                    int col = QuantizeColor(p);
                    if (sy >= 55 && sy <= 61 && sx >= 85 && sx <= 89) col = 0x04040a; // pitch-black visor!
                    HelmetRgb[i, j] = col;
                    HelmetPart[i, j] = (sy < 50 && p.R > p.B * 1.3) ? PCrest : PTorso;
                }
            // Neck anchor inside Helmet box: center X = 15 (x=81), bottom Y = 26 (y=65)
            HelmPivotX = 15;
            HelmPivotY = 26;
        }
    }

    static void StampHelmet(Cell b, int neckX, int neckY, double tiltDeg = 0.0)
    {
        if (Math.Abs(tiltDeg) < 2.0)
        {
            // Strict 1:1 pixel-exact stamp (0.00% resampling distortion for Idle, Run, Jump!)
            int ox = neckX - HelmPivotX, oy = neckY - HelmPivotY;
            int minY = H;
            for (int j = 0; j < HelmH; j++)
                for (int i = 0; i < HelmW; i++)
                {
                    int c = HelmetRgb[i, j];
                    if (c == 0) continue;
                    b.P(ox + i, oy + j, c, HelmetPart[i, j]);
                    if (HelmetPart[i, j] == PCrest && oy + j < minY) minY = oy + j;
                }
            b.headX = neckX;
            b.headTopY = minY;
        }
        else
        {
            double rad = tiltDeg * D, co = Math.Cos(rad), si = Math.Sin(rad);
            int minY = H;
            for (int dy = -HelmH - 4; dy <= 6; dy++)
                for (int dx = -HelmW; dx <= HelmW; dx++)
                {
                    int si2 = R(HelmPivotX + dx * co + dy * si);
                    int sj2 = R(HelmPivotY + dy * co - dx * si);
                    if (si2 < 0 || si2 >= HelmW || sj2 < 0 || sj2 >= HelmH) continue;
                    int c = HelmetRgb[si2, sj2];
                    if (c == 0) continue;
                    b.P(neckX + dx, neckY + dy, c, HelmetPart[si2, sj2]);
                    if (HelmetPart[si2, sj2] == PCrest && neckY + dy < minY) minY = neckY + dy;
                }
            b.headX = neckX;
            b.headTopY = minY;
        }
    }

    static void Stamp(Cell b, string[] map, int cx, int cy, bool far, byte k = PNone)
    {
        for (int j = 0; j < map.Length; j++)
            for (int i = 0; i < map[j].Length; i++)
                if (map[j][i] != '.')
                    b.P(cx + i - map[j].Length / 2, cy + j - map.Length / 2, Paint(map[j][i], far), k);
    }

    static void StampRotated(Cell b, string[] map, int cx, int cy, double deg, bool far, byte k = PNone)
    {
        double rad = deg * D, co = Math.Cos(rad), si = Math.Sin(rad);
        int mh = map.Length, mw = map[0].Length;
        int radLim = Math.Max(mw, mh) / 2 + 4;
        for (int dy = -radLim; dy <= radLim; dy++)
            for (int dx = -radLim; dx <= radLim; dx++)
            {
                int col = R(mw * 0.5 + dx * co + dy * si);
                int row = R(mh * 0.5 + dy * co - dx * si);
                if (row < 0 || row >= mh || col < 0 || col >= map[row].Length) continue;
                char ch = map[row][col];
                if (ch != '.') b.P(cx + dx, cy + dy, Paint(ch, far), k);
            }
    }

    // Inverse-mapped native-pixel limb segment (ZERO blur, ZERO Mixels!)
    static void Segment(Cell b, string[] map, int x0, int y0, int x1, int y1, bool far, byte k = PNone)
    {
        double dx = x1 - x0, dy = y1 - y0, len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1.0) return;
        int pad = 9;
        for (int y = Math.Min(y0, y1) - pad; y <= Math.Max(y0, y1) + pad; y++)
            for (int x = Math.Min(x0, x1) - pad; x <= Math.Max(x0, x1) + pad; x++)
            {
                double u = ((x - x0) * dx + (y - y0) * dy) / (len * len);
                if (u < 0 || u > 1) continue;
                string row = map[Clamp(R(u * (map.Length - 1)), 0, map.Length - 1)];
                int i = R(((x - x0) * dy - (y - y0) * dx) / len + (row.Length - 1) * 0.5);
                if (i >= 0 && i < row.Length && row[i] != '.')
                    b.P(x, y, Paint(row[i], far), k);
            }
    }

    // Analytic boot-bottom solver: computes exact lowest rotated pixel offset of HeavyBoot so sole kisses Ground=136!
    static int SolveBootPixels(double rollDeg, bool far, out List<int[]> pixels)
    {
        double co = Math.Cos(rollDeg * D), si = Math.Sin(rollDeg * D);
        int bottom = -20;
        pixels = new List<int[]>();
        for (int j = -14; j <= 15; j++)
            for (int i = -14; i <= 16; i++)
            {
                int col = R(4 + i * co + j * si);
                int row = R(2 + j * co - i * si);
                if (row < 0 || row >= HeavyBoot.Length || col < 0 || col >= HeavyBoot[row].Length) continue;
                char ch = HeavyBoot[row][col];
                if (ch == '.') continue;
                pixels.Add(new[] { i, j, Paint(ch, far) });
                if (j > bottom) bottom = j;
            }
        return bottom;
    }

    static void DrawHeavyLeg(Cell b, int hx, int hy, int kx, int ky, int ax, int ay, double bootRollDeg, bool far, bool groundSnap, int groundTargetY)
    {
        List<int[]> bootPx;
        int bottom = SolveBootPixels(bootRollDeg, far, out bootPx);
        int ankleY = groundSnap ? (groundTargetY - bottom) : ay;
        Segment(b, HeavyThigh, hx, hy, kx, ky, far);
        Segment(b, HeavyShin, kx, ky, ax, ankleY, far);
        Stamp(b, HeavyKnee, kx, ky, far);
        foreach (int[] p in bootPx) b.P(ax + p[0], ankleY + p[1], p[2], PFoot);
    }

    // Heavy layered Roman leather pteruges war-skirt + crimson under-tunic glimpse + armored belt/tasset!
    static void DrawHeavySkirt(Cell b, int px, int py, double swing, double leanDeg)
    {
        string[] tab = {
            "0111110", "0cdddc0", "0deedc0", "0deedc0", "0cdddc0", "0cdddc0",
            "0cdddc0", "0cdedc0", "0cdeed0", "0cffec0", ".0cbb0.", ".00000."
        };
        // Crimson Roman military under-tunic visible subtly behind flying leather strips
        for (int y = py + 2; y <= py + 15; y++)
            for (int x = px - 12; x <= px + 11; x++)
                if (b.rgb[x, y] == 0)
                    b.P(x, y, Wine[y < py + 9 ? 3 : 2], PTorso);

        int leanShift = R(leanDeg * 0.14);
        for (int i = 3; i >= -3; i--)
        {
            int x = px + i * 4 - 1, y = py + 1;
            double fan = (i - 0.25) * 2.5 - 1.8 - leanShift * 0.4;
            int dx = R(fan + 3.2 * swing * (i <= 0 ? 1 : -1));
            int lift = R(0.036 * dx * dx + 0.55 * Math.Abs(i));
            Segment(b, tab, x, y - 1, x + dx, y + 16 - lift, false, PTorso);
        }
        // Armored belt & segmented fauld rim
        Stamp(b, new[]{
            "..000000000000000000000..",
            ".01233444554554556665210.",
            "0135678889876655667542100",
            "0011222223332234454321000",
            "0bccddddedddedddedddccba0",
            "0bcbccbcbccdfedcbcbccbba0",
            ".0000000000bccb000000000."
        }, px + 1, py, false, PTorso);
        // Side hip tasset plate
        Stamp(b, new[]{
            "..0011222220",
            ".01357898630",
            "013679AA860.",
            "0012355530..",
            "..0000000..."
        }, px - 6, py + 4, false, PTorso);
    }

    // ==================== UNIFIED 8-TONE TRAVELLING-WAVE CLOTH PHYSICS ENGINE ====================
    // Mode 1: Noble regal hanging Idle cloak (sweeps generously back-left matching iconic Idle silhouette + silky travelling folds!)
    static void DrawIdleMantle(Cell b, double t, int sx, int sy)
    {
        int lenY = 76;
        for (int dy = 0; dy <= lenY; dy++)
        {
            double s = dy / (double)lenY;
            int y = sy + dy;
            double w = t - 5.0 * s;
            double drift = 2.0 * t - 3.4 * s + 0.8;
            double backReach = 14.0 + 49.0 * Math.Pow(s, 0.80) + s * (4.2 * Math.Sin(w) + 1.8 * Math.Sin(drift));
            double frontEdge = sx - 1.0 - 4.0 * s + 1.4 * s * Math.Sin(w - 1.1);
            double leftEdge = sx - backReach;
            if (s > 0.87)
            {
                double cut = (s - 0.87) / 0.13;
                leftEdge += cut * 14.0 + Math.Sin(w) * 2.5 * cut;
            }
            int x0 = Math.Max(4, R(leftEdge));
            int x1 = Math.Min(sx + 2, R(frontEdge));
            if (x1 <= x0) continue;

            for (int x = x0; x <= x1; x++)
            {
                double u = (x - leftEdge) / Math.Max(1.0, frontEdge - leftEdge);
                double wave = Math.Sin(u * 8.8 - s * 5.6 + t) + 0.45 * Math.Sin(u * 4.8 - s * 3.0 + 2.0 * t);
                int c = 3;
                if (wave > 0.72) c = 6;
                else if (wave > 0.28) c = 5;
                else if (wave > -0.18) c = 4;
                else if (wave > -0.62) c = 2;
                else c = 1;
                if (u < 0.16 && s < 0.75) c = Math.Min(7, c + 1);
                if (s > 0.82 && u < 0.45) c = Math.Max(1, c - 1);
                if (u > 0.82) c = Math.Max(1, c - 1);
                b.P(x, y, Wine[c], PCape);
            }
        }
        b.Outline(PCape, 0x1c0815);
    }

    // Mode 2: Generalized streaming battle cloak for Run, DashAttack, Jump, JumpAttack!
    // droopPx: positive = trails lower (ascent/standing), negative = whips HIGH UPWARD above shoulders (falling/slam!)
    // stretchPx: horizontal reach behind shoulder (Run=76, Dash=92, Jump=68, Slam=74)
    static void DrawStreamingMantle(Cell b, double t, int sx, int sy, double stretchPx, double droopPx, double waveAmp, double whipPhase)
    {
        int xMin = Math.Max(2, R(sx - stretchPx));
        for (int x = xMin; x <= sx; x++)
        {
            double u = (sx - x) / Math.Max(1.0, stretchPx); // 0 at shoulder -> 1 at trailing tail
            double w = 2.0 * t - 5.9 * u + whipPhase;
            double drift = t - 3.9 * u - 0.7;
            double a = Math.Sin(w), d = Math.Sin(drift);
            double top = sy + 1.0 + droopPx * Math.Pow(u, 0.85) + 12.0 * (1.0 - Math.Exp(-3.6 * u))
                       + u * (waveAmp * a + (waveAmp * 0.48) * d) + 1.2 * Math.Sin(w - 1.0) * u;
            double depth = 15.0 + 16.0 * Math.Sin(2.15 * u) + 2.2 * u * Math.Cos(w - 0.6) + 2.0 * d * u
                         + (waveAmp * 0.45) * u * Math.Sin(w - 1.45);
            double fold = 0.21 + 0.10 * Math.Sin(5.2 * u - 2.0 * t + 0.3) + 0.055 * d;
            double lip = fold + 0.24 + 0.052 * Math.Sin(w + 1.0);
            double ridge = lip + 0.18 + 0.08 * Math.Sin(w - 2.2);

            int yStart = Clamp(R(top), 2, H - 3);
            int yEnd = Clamp(R(top + depth), yStart, H - 3);
            for (int y = yStart; y <= yEnd; y++)
            {
                double v = (y - top) / Math.Max(1.0, depth);
                double wind = Math.Cos(2.0 * t - 5.9 + whipPhase) + 0.5 * Math.Sin(t + 0.8);
                double end = xMin + 2.2 + 1.1 * Math.Sin(t + 0.5) + 17.0 * v - 1.8 * Math.Sin(v * 6.1 + 0.1)
                           + wind * (1.0 + 4.0 * v) + 2.2 * Math.Sin(v * 11.2 - 1.0) * Math.Sin(Math.PI * v);
                if (x < Math.Max(2, R(end))) continue;

                int c = 2;
                double shade = Math.Sin(w + 0.4) + 0.45 * d;
                if (v < fold)
                {
                    c = v > fold * (0.75 + 0.34 * shade) ? 4 : 5;
                    if (v < fold * (0.34 + 0.42 * shade)) c = 6;
                    if (y == yStart && shade > 0.82) c = 7;
                    if (v < fold * 0.23 && u < 0.36) c = 6;
                }
                else if (v < lip)
                {
                    c = (v < fold + 0.065 || u < 0.18) ? 1 : 2;
                    if (v > lip - 0.052 && shade < -0.2) c = 3;
                }
                else if (v < ridge)
                {
                    c = v < lip + (ridge - lip) * (0.42 - 0.53 * shade) ? 4 : 3;
                    if (v < lip - 0.022 - 0.059 * shade) c = 5;
                }
                else
                {
                    c = v < ridge + 0.08 ? 2 : 1;
                    if (v > ridge + 0.115 && v < 0.95 + 0.035 * d) c = 3;
                    if (v > ridge + 0.082 && v < ridge + 0.128 - 0.048 * shade) c = 4;
                    if (v > 0.945) c = 2;
                }
                if (u < 0.36 && v > 0.04 + u * 1.05 && v < 0.18 + u * 0.66) c = 1;
                if (u > 0.13 && u < 0.55 && v > lip - 0.07 * Math.Sin((u - 0.13) * 7.48) && v < lip) c = 4;
                if (u < 0.22 && v > 0.21 + u * 1.2) c = Math.Max(1, c - 1);
                if (u > 0.76 && x <= R(end) + 1 && v > 0.26) c = Math.Max(1, c - 1);
                b.P(x, y, Wine[c], PCape);
            }
        }
        b.Outline(PCape, 0x1c0815);
    }

    // ==================== 360° ROTATABLE RULER-STRAIGHT WAR SPEAR ====================
    // angleDeg: 0° = pointing RIGHT (+X), +90° = straight UP (-Y), -45° = pointing DOWN-RIGHT (+X, +Y), +150° = pointing UP-LEFT (-X, -Y)
    static void DrawSpearAnyAngle(
        Cell b, double gripX, double gripY, double angleDeg,
        double backLen, double frontLen, int frameIdx,
        bool drawFrontHand, double frontHandDist, bool drawBackHand,
        bool groundedVerticalIdle = false)
    {
        double rad = angleDeg * D;
        double ux = Math.Cos(rad), uy = -Math.Sin(rad); // unit vector toward spear tip!
        double nx = -uy, ny = ux;                       // perpendicular left normal

        // 1. Ruler-straight wooden shaft (5px total thickness: Ink | LightWood | MidWood | DarkWood | Ink)
        double shaftStart = -backLen;
        double shaftEnd = frontLen - 16.0;
        if (groundedVerticalIdle)
        {
            // Strict integer-vertical 90.0° shaft for Idle (zero diagonal aliasing!)
            int sx = R(gripX);
            int yTop = Clamp(R(gripY - shaftEnd), 4, H - 2);
            int yBot = Ground;
            for (int y = yTop; y <= yBot; y++)
            {
                b.P(sx - 2, y, Ink, PRod);
                b.P(sx - 1, y, Leather[4], PRod);
                b.P(sx, y, Leather[3], PRod);
                b.P(sx + 1, y, 0x190f15, PRod);
                b.P(sx + 2, y, Ink, PRod);
            }
        }
        else
        {
            int x0 = Clamp(R(Math.Min(gripX + ux * shaftStart, gripX + ux * shaftEnd)) - 5, 1, W - 2);
            int x1 = Clamp(R(Math.Max(gripX + ux * shaftStart, gripX + ux * shaftEnd)) + 5, 1, W - 2);
            int y0 = Clamp(R(Math.Min(gripY + uy * shaftStart, gripY + uy * shaftEnd)) - 5, 1, H - 2);
            int y1 = Clamp(R(Math.Max(gripY + uy * shaftStart, gripY + uy * shaftEnd)) + 5, 1, H - 2);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double rx = x - gripX, ry = y - gripY;
                    double along = rx * ux + ry * uy;
                    if (along < shaftStart || along > shaftEnd) continue;
                    double perp = rx * nx + ry * ny;
                    int band = R(perp);
                    if (band < -2 || band > 2) continue;
                    int tone = along < shaftStart + 9 ? 1 : (along < -6 ? 2 : 3);
                    int col = (band == -2 || band == 2) ? Ink : (band == -1 ? Leather[tone + 1] : (band == 0 ? Leather[tone] : 0x190f15));
                    b.P(x, y, col, PRod);
                }
        }

        // 2. Iron butt-spike (sauroter)
        if (!groundedVerticalIdle)
        {
            double bx = gripX + ux * (shaftStart + 1), by = gripY + uy * (shaftStart + 1);
            StampRotated(b, new[]{
                ".....0000", "...005870", ".0069A530", "036654310", "00111100.", "..0000..."
            }, R(bx), R(by), -angleDeg, false, PRod);
        }

        // 3. Cold-steel leaf spearhead (rotated cleanly to exact angleDeg!)
        double bladeCenter = frontLen - 9.0;
        double blx = gripX + ux * bladeCenter, bly = gripY + uy * bladeCenter;
        if (groundedVerticalIdle)
        {
            // Razor-crisp vertical leaf spearhead at top of 90° shaft
            string[] vBlade = {
                "...00...", "..08A0..", "..07A90.", ".068AA70", ".058AA60", ".0479950",
                "03578840", "02467730", "02356620", ".013430.", ".012210.", "..0000.."
            };
            Stamp(b, vBlade, R(gripX), Clamp(R(gripY - frontLen + 5), 6, H - 10), false, PRod);
        }
        else
        {
            StampRotated(b, SpearBlade, R(blx), R(bly), -angleDeg, false, PRod);
        }

        // 4. Crimson cloth collar & fluttering double-ribbon tassel right below spearhead!
        double tDist = frontLen - 21.0;
        int tx = R(gripX + ux * tDist), ty = R(gripY + uy * tDist);
        double flutter = Math.Sin(frameIdx * 60.0 * D - 0.8);
        int prev = tx;
        int tLen = groundedVerticalIdle ? 10 : 12;
        for (int j = 0; j < tLen; j++)
        {
            double windDir = groundedVerticalIdle ? (0.35 + 0.18 * Math.Sin(frameIdx * 30.0 * D)) : (0.55 + 0.24 * flutter);
            int x = tx - R(j * windDir + 1.2 * Math.Sin(j * 0.45 + frameIdx * 60.0 * D) * j / 10.0);
            int y = ty + 1 + j;
            for (int n = Math.Min(x, prev); n <= Math.Max(x, prev); n++)
                b.P(n, y, Wine[j < 5 ? 5 : 3], PRod);
            if (j < tLen - 2) { b.P(x - 1, y, Wine[0], PRod); b.P(x + 1, y, Wine[2], PRod); }
            prev = x;
            if (j < 7 && !groundedVerticalIdle)
            {
                int lx = tx - 1 - j, ly = ty + 1 + R(j * (0.72 + 0.2 * flutter));
                b.P(lx, ly + 1, Wine[1], PRod);
                b.P(lx, ly, Wine[j < 4 ? 5 : 3], PRod);
            }
        }
        // Crimson knot wrapping spear collar
        for (int j = -2; j <= 2; j++)
            for (int i = -2; i <= 2; i++)
                if (i * i + j * j <= 5)
                    b.P(tx + i, ty + j, Wine[j <= -1 ? 5 : (j == 0 ? 3 : 1)], PRod);

        // 5. Gauntlets gripping the shaft
        if (drawFrontHand)
        {
            int fx = R(gripX + ux * frontHandDist), fy = R(gripY + uy * frontHandDist);
            Stamp(b, HeavyFrontGrip, fx, fy, false, PTorso);
        }
        if (drawBackHand)
            Stamp(b, HeavyGlove, R(gripX), R(gripY), false, PTorso);
    }

    // ==================== UNIFIED POSE RIG COMPOSER ====================
    struct HeroPose
    {
        public int PelvisX, PelvisY;
        public double TorsoLeanDeg; // 0 = vertical upright, + = leaning forward right, - = arched back
        public double HeadTiltDeg;
        public int ShoulderTwist;
        public double SkirtSwing;
        // Near Right Leg (foreground bright silver) & Far Left Leg (background shadowed steel)
        public int NearKX, NearKY, NearAX, NearAY; public double NearBootRoll; public bool NearGround; public int NearGroundY;
        public int FarKX, FarKY, FarAX, FarAY;     public double FarBootRoll;  public bool FarGround;  public int FarGroundY;
        // Back (Near Right) & Front (Far Left) hand targets + elbow hints + Spear orientation
        public int BackHandX, BackHandY, BackElbowDx, BackElbowDy;
        public int FrontHandX, FrontHandY, FrontElbowDx, FrontElbowDy;
        public double SpearAngleDeg, SpearBackLen, SpearFrontLen;
        public bool DrawFrontHand, DrawBackHand, IdleVerticalSpear;
        // Cloak mode
        public bool IdleHangingCloak;
        public double CloakTime, CloakStretch, CloakDroop, CloakAmp, CloakWhipPhase;
        public int FrameIdx;
    }

    static Cell RenderHeroPose(HeroPose p)
    {
        Cell b = new Cell();
        double leanRad = p.TorsoLeanDeg * D;
        int torsoLen = 25;
        int shCenterX = p.PelvisX + R(Math.Sin(leanRad) * torsoLen);
        int shCenterY = p.PelvisY - R(Math.Cos(leanRad) * torsoLen);
        int torsoMidX = (p.PelvisX + shCenterX) / 2;
        int torsoMidY = (p.PelvisY + shCenterY) / 2;
        int neckX = shCenterX + R(Math.Sin(leanRad) * 6.0) + 1;
        int neckY = shCenterY - R(Math.Cos(leanRad) * 4.0) + 1;

        int nearShX = shCenterX - 3 + p.ShoulderTwist;
        int nearShY = shCenterY + 3;
        int farShX = shCenterX + 7 - p.ShoulderTwist;
        int farShY = shCenterY + 4;

        // 1. Crimson Cloak (drawn BEHIND everything!)
        if (p.IdleHangingCloak)
            DrawIdleMantle(b, p.CloakTime, nearShX - 4, nearShY - 4);
        else
            DrawStreamingMantle(b, p.CloakTime, nearShX - 2, nearShY - 6, p.CloakStretch, p.CloakDroop, p.CloakAmp, p.CloakWhipPhase);

        // 2. Far Left Leg (dark shadowed steel — BEHIND skirt & near leg!)
        DrawHeavyLeg(b, p.PelvisX + 2, p.PelvisY, p.FarKX, p.FarKY, p.FarAX, p.FarAY, p.FarBootRoll, true, p.FarGround, p.FarGroundY);

        // 3. Near Right Leg (bright cold silver — FOREGROUND!)
        DrawHeavyLeg(b, p.PelvisX - 1, p.PelvisY, p.NearKX, p.NearKY, p.NearAX, p.NearAY, p.NearBootRoll, false, p.NearGround, p.NearGroundY);

        // 4. Far Left Arm (reaching for front spear grip)
        if (p.DrawFrontHand)
        {
            int fElbX = (farShX + p.FrontHandX) / 2 + p.FrontElbowDx;
            int fElbY = (farShY + p.FrontHandY) / 2 + p.FrontElbowDy;
            Segment(b, HeavyBicep, farShX, farShY, fElbX, fElbY, true);
            Stamp(b, new[]{ "..01123310.", ".0145665410", "01235454310", "01234333110", ".011222110." }, farShX + 2, farShY + 2, true);
            Segment(b, HeavyVambrace, fElbX, fElbY, p.FrontHandX, p.FrontHandY, true);
            Stamp(b, new[]{ "..00000.", ".0135650", "01246740", "00123420", ".011110.", "..0000.." }, fElbX, fElbY, true);
        }

        // 5. Heavy Sculpted Lorica Segmentata Cuirass + Locked 1:1 Corinthian Helmet!
        StampRotated(b, HeavyCuirass, torsoMidX + 1, torsoMidY + 1, p.TorsoLeanDeg * 0.65, false, PTorso);
        // Crimson scarf/neck collar & gold clasp brooch
        for (int j = -2; j <= 3; j++)
            for (int i = -6; i <= 7; i++)
                if (i * i + j * j * 4 <= 46)
                    b.P(shCenterX + i, shCenterY + j + 1, Wine[j < 0 ? 5 : 3], PTorso);
        StampHelmet(b, neckX, neckY, p.HeadTiltDeg);

        // 6. Heavy 7-Tab Bronze-Studded Leather Pteruges War-Skirt
        DrawHeavySkirt(b, p.PelvisX, p.PelvisY, p.SkirtSwing, p.TorsoLeanDeg);

        // 7. Near Right Arm (layered manica + flared vambrace + heavy 3-tier Roman pauldron + gold brooch!)
        int bElbX = (nearShX + p.BackHandX) / 2 + p.BackElbowDx;
        int bElbY = (nearShY + p.BackHandY) / 2 + p.BackElbowDy;
        Segment(b, HeavyBicep, nearShX, nearShY, bElbX, bElbY, false);
        StampRotated(b, HeavyPauldron, nearShX - 1, nearShY, p.TorsoLeanDeg * 0.35, false, PTorso);
        int broochX = nearShX + 8, broochY = nearShY + 2;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
                b.P(broochX + i, broochY + j, Math.Abs(i) + Math.Abs(j) == 2 ? 0x783420 : (j == 1 ? 0xb6552c : (i == 0 ? 0xffc16a : 0xdb803e)), PTorso);
        Segment(b, HeavyVambrace, bElbX, bElbY, p.BackHandX, p.BackHandY, false);
        Stamp(b, new[]{ "..0000..", ".0367620", "02587530", "03663210", "0254210.", ".01110.." }, bElbX, bElbY, false);

        // 8. Ruler-Straight 1.8x Roman War Spear + Gauntlets
        double fDist = Math.Sqrt(Math.Pow(p.FrontHandX - p.BackHandX, 2) + Math.Pow(p.FrontHandY - p.BackHandY, 2));
        DrawSpearAnyAngle(b, p.BackHandX, p.BackHandY, p.SpearAngleDeg, p.SpearBackLen, p.SpearFrontLen, p.FrameIdx,
            p.DrawFrontHand, fDist, p.DrawBackHand, p.IdleVerticalSpear);

        b.Seal();
        return b;
    }

    // ==================== PURE PIXEL-ART COMBAT VFX HELPERS (ZERO BLUR / ZERO MIXELS) ====================
    static void DrawPixelDisc(Cell b, int cx, int cy, int rad, int col)
    {
        for (int dy = -rad; dy <= rad; dy++)
            for (int dx = -rad; dx <= rad; dx++)
                if (dx * dx + dy * dy <= rad * rad)
                    b.P(cx + dx, cy + dy, col, PVfx);
    }

    static void DrawSpeedStreaks(Cell b, int xCenter, int yCenter, int count, int len, int seed)
    {
        for (int i = 0; i < count; i++)
        {
            int sy = yCenter - 28 + ((i * 19 + seed * 7) % 56);
            int sx = xCenter - ((i * 13 + seed * 11) % 34);
            int sl = len + ((i * 7) % 14);
            for (int x = sx - sl; x <= sx; x++)
            {
                double t = (x - (sx - sl)) / (double)Math.Max(1, sl);
                int c = t > 0.75 ? Fire[4] : (t > 0.35 ? Fire[2] : Fire[1]);
                b.P(x, sy, c, PVfx);
            }
        }
    }

    // Razor-sharp piercing fiery arrowhead lance-wave (Dead Cells style — NO round cotton-ball blob!)
    static void DrawDashFlameCone(Cell b, int tipX, int tipY, double intensity, int f)
    {
        int backLen = R(24 + 28 * intensity);
        int fwdLen = R(10 + 12 * intensity);
        double wingMax = 5.0 + 11.0 * intensity;
        for (int dx = -backLen; dx <= fwdLen; dx++)
        {
            double distFromNose = fwdLen - dx;
            double u = distFromNose / (double)(backLen + fwdLen); // 0 at piercing needle tip -> 1 at trailing wings
            // Sleek swept-back chevron/arrowhead contour!
            double outerY = Math.Pow(u, 0.58) * wingMax;
            double innerHollow = (u > 0.42) ? Math.Pow((u - 0.42) / 0.58, 1.15) * (wingMax * 0.62) : 0.0;
            for (int dy = -R(outerY + 2); dy <= R(outerY + 2); dy++)
            {
                double ay = Math.Abs(dy);
                double wisp = 1.4 * Math.Sin(dx * 0.55 + f * 2.1 + (dy > 0 ? 0.7 : -0.7));
                if (ay > outerY + wisp * u) continue;
                if (ay < innerHollow - 1.5 && u > 0.50) continue; // hollow split trailing fire wings!
                double heat = (1.0 - u * 0.62) * (1.0 - (ay / Math.Max(1.0, outerY)) * 0.55);
                int fi = heat > 0.72 ? 5 : (heat > 0.50 ? 4 : (heat > 0.32 ? 3 : (heat > 0.18 ? 2 : 1)));
                b.P(tipX + dx, tipY + dy, Fire[fi], PVfx);
            }
        }
        // Razor incandescent piercing needle along center axis
        for (int dx = -8; dx <= fwdLen + 2; dx++)
            b.P(tipX + dx, tipY, Fire[dx > fwdLen - 6 ? 5 : 4], PVfx);
    }

    // Iconic vertical fiery sonic shock-ring burst (DashAttack F06 PEAK & F07 SHATTER!)
    static void DrawDashShockRing(Cell b, int cx, int cy, double rx, double ry, bool shatter, int f)
    {
        for (int deg = 0; deg < 360; deg += 2)
        {
            if (shatter && ((deg / 24) % 2 == 0)) continue;
            double rad = deg * D;
            double x = cx + Math.Cos(rad) * rx;
            double y = cy + Math.Sin(rad) * ry;
            int thick = shatter ? 1 : 2;
            for (int dy = -thick; dy <= thick; dy++)
                for (int dx = -thick; dx <= thick; dx++)
                {
                    int d2 = dx * dx + dy * dy;
                    if (d2 > thick * thick + 1) continue;
                    int fi = d2 == 0 ? (shatter ? 4 : 5) : (d2 <= 1 ? (shatter ? 3 : 4) : 2);
                    b.P(R(x) + dx, R(y) + dy, Fire[fi], PVfx);
                }
        }
        for (int k = 0; k < (shatter ? 14 : 8); k++)
        {
            double a = (k * 37 + f * 29) * D;
            double rMul = shatter ? (1.12 + (k % 3) * 0.20) : (0.9 + (k % 2) * 0.22);
            int sx = R(cx + Math.Cos(a) * rx * rMul);
            int sy = R(cy + Math.Sin(a) * ry * rMul);
            b.P(sx, sy, Fire[k % 2 == 0 ? 5 : 3], PVfx);
            b.P(sx - 1, sy, Fire[2], PVfx);
        }
    }

    // Sleek, razor-sharp tapering Dead-Cells-style pixel-art fiery crescent smear arc (ZERO fat banana stripes!)
    static void DrawCrescentSmear(Cell b, double cx, double cy, double rOuter, double maxThick, double startDeg, double endDeg, int f)
    {
        int xMin = Clamp(R(cx - rOuter) - 3, 2, W - 3);
        int xMax = Clamp(R(cx + rOuter) + 3, 2, W - 3);
        int yMin = Clamp(R(cy - rOuter) - 3, 2, H - 3);
        int yMax = Clamp(R(cy + rOuter) + 3, 2, H - 3);
        double span = Math.Max(1.0, startDeg - endDeg);
        for (int y = yMin; y <= yMax; y++)
            for (int x = xMin; x <= xMax; x++)
            {
                double dx = x - cx, dy = -(y - cy);
                double dist = Math.Sqrt(dx * dx + dy * dy);
                if (dist < rOuter - maxThick - 3 || dist > rOuter + 2) continue;
                double ang = Math.Atan2(dy, dx) / D;
                if (ang > startDeg || ang < endDeg) continue;
                double progress = (startDeg - ang) / span; // 0 = wispy sharp tail, 1 = blazing spearhead leading edge!
                // Smooth tapered sickle thickness: 1px at tail -> maxThick near 88% -> sharp tip at 100%
                double taper = Math.Sin(Math.Pow(progress, 0.70) * Math.PI * 0.92);
                double localThick = Math.Max(1.0, maxThick * taper);
                double rIn = rOuter - localThick;
                if (dist < rIn || dist > rOuter) continue;
                double radial = (dist - rIn) / localThick; // 0 inner crimson edge -> 1 razor-hot outer cutting edge!
                int fi;
                if (radial > 0.84 && progress > 0.45) fi = 5;       // incandescent razor leading edge!
                else if (radial > 0.62 && progress > 0.25) fi = 4;  // blazing gold core
                else if (radial > 0.38 && progress > 0.12) fi = 3;  // vivid fiery orange
                else if (radial > 0.16) fi = 2;                     // crimson-orange body
                else fi = 1;                                        // deep blood-crimson inner edge
                b.P(x, y, Fire[fi], PVfx);
            }
        // Crisp detached fiery ember streaks trailing cleanly behind outer edge
        for (int k = 0; k < 12; k++)
        {
            double a = Lerp(endDeg + 4, startDeg - 2, (k + 0.35) / 12.0) * D;
            double rr = rOuter + 1.5 + (k % 3) * 2.2;
            int ex = R(cx + Math.Cos(a) * rr), ey = R(cy - Math.Sin(a) * rr);
            b.P(ex, ey, Fire[k % 2 == 0 ? 4 : 2], PVfx);
            if (k % 2 == 0) b.P(ex - R(Math.Sin(a) * 2), ey - R(Math.Cos(a) * 2), Fire[1], PVfx);
        }
    }

    // Jagged asymmetric fiery ground-slam crater burst & stone debris (NO round rising-sun dome!)
    static void DrawCraterBurst(Cell b, int ix, int iy, double power, int f)
    {
        if (power > 0.35)
        {
            // Razor-hot ground shockwave flash line kissing Ground=136
            int halfW = R(24 * power);
            for (int dx = -halfW; dx <= halfW; dx++)
            {
                double u = Math.Abs(dx) / (double)Math.Max(1, halfW);
                int fi = u < 0.35 ? 5 : (u < 0.65 ? 4 : (u < 0.85 ? 3 : 2));
                b.P(ix + dx, iy, Fire[fi], PVfx);
                if (u < 0.72) b.P(ix + dx, iy - 1, Fire[Math.Max(2, fi - 1)], PVfx);
                if (u < 0.42) b.P(ix + dx, iy - 2, Fire[4], PVfx);
            }
            // Jagged asymmetric upward explosive flame spikes & shock-shards
            double[] rayAngs = { 16, 34, 55, 78, 104, 132, 158 };
            double[] rayMuls = { 1.15, 0.85, 1.35, 1.10, 0.95, 1.25, 0.90 };
            for (int r = 0; r < rayAngs.Length; r++)
            {
                double a = rayAngs[r] * D;
                double rayLen = (16 + (r % 2) * 7) * rayMuls[r] * power;
                for (double s = 0; s <= rayLen; s += 0.7)
                {
                    double u = s / Math.Max(1.0, rayLen);
                    int px = R(ix + Math.Cos(a) * s);
                    int py = Clamp(R(iy - Math.Sin(a) * s), 10, iy);
                    int thick = u < 0.32 ? 2 : (u < 0.65 ? 1 : 0);
                    int fi = u < 0.28 ? 5 : (u < 0.56 ? 4 : (u < 0.80 ? 3 : 2));
                    for (int ox = -thick; ox <= thick; ox++)
                        b.P(px + ox, py, Fire[Math.Max(1, fi - Math.Abs(ox))], PVfx);
                }
            }
        }
        // Flying embers & crisp stone rubble chunks
        int shards = R(14 * power) + 4;
        for (int k = 0; k < shards; k++)
        {
            double a = (14 + k * (152.0 / Math.Max(1, shards))) * D;
            double dist = (12 + (k * 9 % 22)) * (1.28 - power * 0.30);
            int px = R(ix + Math.Cos(a) * dist * 1.28);
            int py = Clamp(R(iy - Math.Sin(a) * dist), 18, Ground);
            if (k % 3 == 0)
            {
                b.P(px, py, Dust[2], PVfx); b.P(px + 1, py, Dust[1], PVfx); b.P(px, py + 1, Dust[0], PVfx);
            }
            else
            {
                b.P(px, py, Fire[k % 2 == 0 ? 4 : 2], PVfx);
            }
        }
    }

    // Crisp pixel dust puffs for Jump landing & Dash skid brake
    static void DrawDustPuff(Cell b, int cx, int cy, double spread, double size)
    {
        for (int k = 0; k < 5; k++)
        {
            int ox = R((k - 2) * spread);
            int oy = -R(Math.Abs(2 - k) * 0.8 + (k % 2) * 2.0 * size);
            int rad = Math.Max(1, R((2.5 - Math.Abs(k - 2) * 0.45) * size));
            DrawPixelDisc(b, cx + ox, cy + oy, rad, Dust[k % 2 == 0 ? 2 : 1]);
            if (rad >= 2) b.P(cx + ox, cy + oy - 1, Dust[3], PVfx);
        }
    }

    // ==================== 5 x 12 = 60 FRAME CLIP CHOREOGRAPHERS ====================

    // 1. IDLE (12f): Rock-solid upright Roman guard (0.00% scale drift, 1px gentle inhale, 8-tone hanging wind cloak!)
    static Cell[] BuildIdle12()
    {
        Cell[] res = new Cell[12];
        int[] breath = { 0, 0, 0, -1, -1, -1, -1, -1, 0, 0, 0, 0 };
        for (int f = 0; f < 12; f++)
        {
            int dy = breath[f];
            HeroPose p = new HeroPose
            {
                PelvisX = PivotX - 4, PelvisY = 92 + dy,
                TorsoLeanDeg = 0.0, HeadTiltDeg = 0.0, ShoulderTwist = 0, SkirtSwing = 0.0,
                // Grounded heroic wide-balanced guard stance (boots 100% locked at y=136!)
                FarKX = PivotX - 11, FarKY = 112, FarAX = PivotX - 16, FarAY = 130, FarBootRoll = 0, FarGround = true, FarGroundY = Ground,
                NearKX = PivotX + 2, NearKY = 112, NearAX = PivotX + 4, NearAY = 130, NearBootRoll = 0, NearGround = true, NearGroundY = Ground,
                // Right gauntlet grips tall vertical 90° spear shaft firmly in front of torso
                BackHandX = PivotX + 19, BackHandY = 74 + dy, BackElbowDx = -5, BackElbowDy = 7,
                DrawBackHand = true, DrawFrontHand = false, IdleVerticalSpear = true,
                SpearAngleDeg = 90.0, SpearBackLen = 62, SpearFrontLen = 66,
                IdleHangingCloak = true, CloakTime = f * 30.0 * D, FrameIdx = f
            };
            res[f] = RenderHeroPose(p);
        }
        return res;
    }

    // 2. RUN (12f): Upgraded heavy-armored GPT-6.3 biomechanics (true 6f-offset leg crossover, 25px double-wave cloak, 136px exact grounding!)
    static Cell[] BuildRun12()
    {
        // Proven 12-frame single-leg gait (identical smooth rhythmic arcs as GPT-6.3, tuned cleanly to heavy sculpted Roman greaves!)
        int[] bob = { 0, +2, +2, 0, -2, -2 };
        int[] kx = { 15, 14, 8, 0, -9, -14, -14, -4, 10, 18, 22, 21 };
        int[] ky = { 17, 17, 20, 21, 20, 18, 18, 20, 18, 12, 10, 13 };
        int[] ax = { 20, 9, -1, -13, -24, -31, -34, -26, -12, 2, 17, 26 };
        int[] ay = { 0, 0, 0, 0, 0, 0, 114, 109, 109, 116, 120, 125 };
        double[] roll = { -10, 0, 0, 16, 38, 52, 62, 66, 56, 34, 4, -14 };

        Cell[] res = new Cell[12];
        for (int f = 0; f < 12; f++)
        {
            double t = f * 30.0 * D;
            double swing = -Math.Cos(t - 0.20);
            int dy = bob[f % 6];
            int px = PivotX - 10 + R(0.6 * Math.Sin(t * 2.0 + 0.2));
            int py = 93 + dy;
            int nearIdx = f, farIdx = (f + 6) % 12;
            double spAng = 13.5 + 1.7 * Math.Sin(t - 0.4) + 0.7 * Math.Sin(2.0 * t - 1.2);
            int bHandX = px + 3 + R(4.8 * swing);
            int bHandY = py - 4 + R(1.2 * Math.Sin(t - 0.7) - 0.8 * Math.Cos(2.0 * t));
            int fHandX = bHandX + 35;
            int fHandY = bHandY - R(35.0 * Math.Tan(spAng * D));

            HeroPose p = new HeroPose
            {
                PelvisX = px, PelvisY = py,
                TorsoLeanDeg = 16.0 + 1.6 * Math.Cos(2.0 * t - 0.4),
                HeadTiltDeg = 0.0,
                ShoulderTwist = R(1.5 * swing),
                SkirtSwing = Math.Cos((f - 1) * 30.0 * D),

                NearKX = px + kx[nearIdx], NearKY = py + ky[nearIdx],
                NearAX = px + ax[nearIdx], NearAY = ay[nearIdx],
                NearBootRoll = roll[nearIdx], NearGround = (nearIdx < 6), NearGroundY = Ground - (nearIdx == 5 ? 2 : 0),

                FarKX = px + kx[farIdx], FarKY = py + ky[farIdx],
                FarAX = px + ax[farIdx], FarAY = ay[farIdx],
                FarBootRoll = roll[farIdx], FarGround = (farIdx < 6), FarGroundY = Ground - (farIdx == 5 ? 2 : 0),

                BackHandX = bHandX, BackHandY = bHandY, BackElbowDx = -11 + R(2.0 * swing), BackElbowDy = 5,
                FrontHandX = fHandX, FrontHandY = fHandY, FrontElbowDx = -4, FrontElbowDy = 9,
                DrawBackHand = true, DrawFrontHand = true, IdleVerticalSpear = false,
                SpearAngleDeg = spAng, SpearBackLen = 62, SpearFrontLen = 122,

                IdleHangingCloak = false, CloakTime = t, CloakStretch = 74, CloakDroop = 4, CloakAmp = 8.4, CloakWhipPhase = 0.42,
                FrameIdx = f
            };
            res[f] = RenderHeroPose(p);
        }
        return res;
    }

    // 3. DASH ATTACK (12f): Seamless sprint-to-supersonic fiery spear thrust + vertical shock-ring burst + skidding brake!
    static Cell[] BuildDashAttack12()
    {
        // F01 Coil -> F02 Launch -> F03 Surge -> F04 Ignite -> F05 LanceCone -> F06 PEAK RING -> F07 SHATTER SKID -> F08-F09 Brake -> F10-F12 Recover
        // Centered cleanly so F06 blazing lance + full vertical shock-ring never touch right border x=232!
        int[] pelDx   = { -14, -10, -5, -1,  +2,  +4,  +2,   0, -2, -5, -7, -9 };
        int[] pelY    = { 99, 98, 96, 95,  94,  93,  94,  96, 97, 96, 94, 93 };
        double[] lean = { 24, 28, 30, 31,  30,  28,  24,  20, 18, 17, 16, 16 };
        double[] spA  = {  6,  2,  0,  0,   0,   0,   0,   0,  1,  6, 11, 13 };
        int[] bHandDx = { -8, -4, +2, +8, +14, +20, +18, +12, +8, +6, +4, +3 };
        int[] bHandDy = { -3, -4, -5, -7,  -8,  -9,  -8,  -6, -5, -4, -4, -4 };
        double[] spF  = { 108, 112, 114, 116, 118, 120, 118, 118, 118, 120, 122, 122 };
        // Near & Far leg stride: deep push -> huge horizontal lunge -> front-boot skid brake -> recovery step
        int[] nKX = { +14, +18, +22, +24, +24, +23, +20, +16, +14, +13, +14, +15 };
        int[] nKY = { +15, +14, +14, +14, +14, +15, +16, +17, +17, +17, +17, +17 };
        int[] nAX = { +12, +16, +22, +28, +31, +33, +31, +26, +22, +19, +18, +19 };
        double[] nR = { 0, -4, -8, -10, -12, -14, -18, -14, -8, -4, -2, -6 };
        int[] fKX = { -12, -16, -20, -22, -23, -22, -18, -15, -13, -10, -9, -12 };
        int[] fKY = { +17, +16, +15, +15, +15, +16, +17, +18, +18, +18, +18, +18 };
        int[] fAX = { -22, -28, -34, -38, -40, -39, -34, -28, -23, -18, -16, -22 };
        double[] fR = { 28, 36, 44, 48, 48, 44, 34, 24, 16, 10, 14, 24 };

        Cell[] res = new Cell[12];
        for (int f = 0; f < 12; f++)
        {
            int px = PivotX - 8 + pelDx[f], py = pelY[f];
            int bHx = px + bHandDx[f], bHy = py + bHandDy[f];
            double ang = spA[f];
            int fHx = bHx + R(34 * Math.Cos(ang * D));
            int fHy = bHy - R(34 * Math.Sin(ang * D));
            double cStretch = (f >= 2 && f <= 6) ? 90 : (f <= 9 ? 80 : 74);
            double cDroop = (f >= 2 && f <= 6) ? -4 : (f <= 8 ? -8 : 2);
            double cAmp = (f >= 3 && f <= 6) ? 3.8 : 7.8;

            HeroPose p = new HeroPose
            {
                PelvisX = px, PelvisY = py,
                TorsoLeanDeg = lean[f], HeadTiltDeg = 0, ShoulderTwist = (f >= 3 && f <= 6) ? 2 : 0,
                SkirtSwing = (f >= 2 && f <= 6) ? -1.1 : 0.4,
                NearKX = px + nKX[f], NearKY = py + nKY[f], NearAX = px + nAX[f], NearAY = 128, NearBootRoll = nR[f], NearGround = true, NearGroundY = Ground,
                FarKX = px + fKX[f], FarKY = py + fKY[f], FarAX = px + fAX[f], FarAY = 128, FarBootRoll = fR[f], FarGround = true, FarGroundY = Ground,
                BackHandX = bHx, BackHandY = bHy, BackElbowDx = (f >= 4 && f <= 6) ? -4 : -10, BackElbowDy = (f >= 4 && f <= 6) ? 3 : 5,
                FrontHandX = fHx, FrontHandY = fHy, FrontElbowDx = -3, FrontElbowDy = 6,
                DrawBackHand = true, DrawFrontHand = true, IdleVerticalSpear = false,
                SpearAngleDeg = ang, SpearBackLen = 58, SpearFrontLen = spF[f],
                IdleHangingCloak = false, CloakTime = f * 36.0 * D, CloakStretch = cStretch, CloakDroop = cDroop, CloakAmp = cAmp, CloakWhipPhase = 0.2,
                FrameIdx = f
            };
            Cell c = RenderHeroPose(p);

            // Pure crisp pixel-art Dash VFX layered cleanly over/around spear & boots!
            int tipX = R(bHx + Math.Cos(ang * D) * (spF[f] - 6));
            int tipY = R(bHy - Math.Sin(ang * D) * (spF[f] - 6));
            if (f >= 1 && f <= 6) DrawSpeedStreaks(c, px - 22, py - 14, f >= 3 ? 7 : 4, f >= 4 ? 22 : 13, f);
            if (f == 3) DrawDashFlameCone(c, tipX, tipY, 0.50, f);
            if (f == 4) DrawDashFlameCone(c, tipX, tipY, 0.90, f);
            if (f == 5) { DrawDashFlameCone(c, tipX, tipY, 0.95, f); DrawDashShockRing(c, tipX - 24, tipY, 10, 24, false, f); }
            if (f == 6) { DrawDashFlameCone(c, tipX, tipY, 0.45, f); DrawDashShockRing(c, tipX - 22, tipY, 13, 27, true, f); }
            if (f == 7)
            {
                // Tiny lingering spear embers
                for (int k = 0; k < 5; k++) c.P(tipX - 8 + k * 4, tipY + (k % 2 == 0 ? -2 : 2), Fire[k % 2 == 0 ? 4 : 2], PVfx);
            }
            // Skidding heel sparks & dust puffs on heavy brake (F06-F09)
            if (f >= 6 && f <= 8)
            {
                int fx = px + nAX[f] + 4;
                DrawDustPuff(c, px + fAX[f] - 4, Ground - 1, 3.0, f == 6 ? 1.0 : 0.7);
                for (int k = 0; k < (f == 6 ? 6 : 3); k++)
                    c.P(fx - 4 - k * 3, Ground - 1 - (k % 3) * 2, Fire[k % 2 == 0 ? 5 : 3], PVfx);
            }
            res[f] = c;
        }
        return res;
    }

    // 4. JUMP (12f): True athletic crouch -> toe launch -> tucked ascent -> buoyant apex -> cape-up descent -> dust landing -> rebound!
    static Cell[] BuildJump12()
    {
        // Note: Unity Rigidbody2D & Showcase GIF own airborne parabolic JumpY height! Inside the 232x144 cell, boots stay cleanly aligned near Ground=136.
        int[] pelY    = { 102, 95, 91, 90, 91, 92, 93, 93, 92, 101, 97, 94 };
        double[] lean = { 23, 18, 15, 13, 12, 13, 15, 16, 14, 22, 19, 16 };
        double[] spA  = {  4, 14, 20, 23, 22, 20, 16, 12,  8, -4,  5, 13 };
        double[] cDrp = { 12, 16, 22, 20, 12,  2, -10, -20, -28, -14,  0,  4 };
        double[] cStr = { 64, 68, 66, 66, 68, 72,  70,  68,  66,  72, 74, 74 };

        // Legs: F01 squat -> F02 toe-extend -> F03-F06 high tucked knee climb/apex -> F07-F09 reach down for landing -> F10-F12 squat & stand
        int[] nKX = { +15, +16, +20, +21, +20, +19, +17, +15, +14, +16, +15, +14 };
        int[] nKY = { +14, +13, +10,  +9, +10, +12, +14, +16, +17, +14, +16, +17 };
        int[] nAX = { +14, +10, +14, +15, +16, +17, +18, +19, +19, +18, +17, +16 };
        int[] nAY = { 130, 124, 118, 117, 119, 123, 126, 129, 130, 130, 130, 130 };
        double[] nR = { 0, 26, 22, 16, 10, 4, -4, -10, -12, 0, 0, -4 };

        int[] fKX = { -10,  -8,  -8, -10, -11, -10,  -8,  -7,  -8, -12, -10, -11 };
        int[] fKY = { +16, +18, +18, +16, +15, +16, +17, +17, +17, +16, +17, +18 };
        int[] fAX = { -16, -16, -18, -20, -21, -20, -18, -17, -18, -20, -18, -19 };
        int[] fAY = { 130, 130, 130, 130, 130, 130, 130, 130, 130, 130, 130, 130 };
        double[] fR = { 14, 34, 42, 46, 40, 32, 22, 14, 8, 12, 8, 14 };

        Cell[] res = new Cell[12];
        for (int f = 0; f < 12; f++)
        {
            int px = PivotX - 8, py = pelY[f];
            double ang = spA[f];
            int bHx = px + 3, bHy = py - 5;
            int fHx = bHx + R(34 * Math.Cos(ang * D));
            int fHy = bHy - R(34 * Math.Sin(ang * D));
            bool grounded = (f == 0 || f >= 9);

            HeroPose p = new HeroPose
            {
                PelvisX = px, PelvisY = py,
                TorsoLeanDeg = lean[f], HeadTiltDeg = (f >= 2 && f <= 5) ? -3 : ((f >= 7 && f <= 8) ? 3 : 0),
                ShoulderTwist = (f >= 2 && f <= 5) ? 1 : -1,
                SkirtSwing = (f >= 2 && f <= 6) ? -0.9 : ((f >= 7 && f <= 8) ? 1.1 : 0.2),

                NearKX = px + nKX[f], NearKY = py + nKY[f], NearAX = px + nAX[f], NearAY = nAY[f], NearBootRoll = nR[f],
                NearGround = grounded, NearGroundY = Ground,
                FarKX = px + fKX[f], FarKY = py + fKY[f], FarAX = px + fAX[f], FarAY = (f >= 2 && f <= 7) ? 123 : 130, FarBootRoll = fR[f],
                FarGround = grounded || f == 1 || f == 8, FarGroundY = Ground,

                BackHandX = bHx, BackHandY = bHy, BackElbowDx = -10, BackElbowDy = 5,
                FrontHandX = fHx, FrontHandY = fHy, FrontElbowDx = -3, FrontElbowDy = 8,
                DrawBackHand = true, DrawFrontHand = true, IdleVerticalSpear = false,
                SpearAngleDeg = ang, SpearBackLen = 60, SpearFrontLen = 120,
                IdleHangingCloak = false, CloakTime = f * 30.0 * D, CloakStretch = cStr[f], CloakDroop = cDrp[f], CloakAmp = 7.5, CloakWhipPhase = 0.6,
                FrameIdx = f
            };
            Cell c = RenderHeroPose(p);
            if (f == 9) { DrawDustPuff(c, px + fAX[f] - 6, Ground - 1, 3.6, 1.15); DrawDustPuff(c, px + nAX[f] + 10, Ground - 1, 3.6, 1.15); }
            if (f == 10) { DrawDustPuff(c, px + fAX[f] - 10, Ground - 2, 4.4, 0.72); DrawDustPuff(c, px + nAX[f] + 14, Ground - 2, 4.4, 0.72); }
            res[f] = c;
        }
        return res;
    }

    // 5. JUMP ATTACK (12f): Seamless mid-air overhead coil -> sleek Dead-Cells fiery crescent plunge cleave -> CRATER SLAM -> wrench-out reset!
    static Cell[] BuildJumpAttack12()
    {
        // Strictly monotonic clockwise spear angle, ALL blades & smears safely inside [y=8..136, x=8..224] (ZERO clipping!):
        double[] spA  = { 142,  92,  42,  -4, -26, -40, -43, -39, -26, -12,  +2, +13 };
        int[] pelY    = {  94,  94,  94,  95,  96,  97, 102, 101,  98,  96,  94,  93 };
        double[] lean = {  -4,   4,  15,  22,  27,  30,  31,  28,  23,  19,  17,  16 };
        double[] cDrp = { -16, -20, -24, -28, -30, -32, -26, -16,  -8,  -2,  +2,  +4 };

        int[] bHxOff  = { -10,  -3,  +4,  +9, +10,  +9,  +7,  +6,  +4,  +3,  +3,  +3 };
        int[] bHyOff  = { -20, -22, -20, -14,  -9,  -6,  -3,  -3,  -5,  -6,  -5,  -4 };
        double[] fSep = {  24,  24,  26,  30,  32,  32,  32,  32,  32,  33,  34,  34 };

        // Athletic tucked aerial legs on F01..F06 -> wide heavy planted slam stance on F07..F08 -> smooth rising recovery F09..F12
        int[] nKX = { +18, +19, +20, +21, +20, +19, +20, +19, +17, +16, +15, +15 };
        int[] nKY = { +10, +10, +11, +12, +13, +15, +14, +14, +15, +16, +17, +17 };
        int[] nAX = { +13, +14, +16, +18, +20, +22, +25, +24, +22, +20, +18, +18 };
        double[] nR = { 18, 16, 12, 6, -2, -8, 0, 0, 0, 0, -2, -4 };

        int[] fKX = { -11, -12, -13, -14, -15, -15, -18, -17, -15, -13, -12, -12 };
        int[] fKY = { +14, +14, +14, +14, +15, +16, +15, +15, +16, +17, +17, +18 };
        int[] fAX = { -20, -22, -24, -26, -27, -28, -32, -31, -27, -23, -20, -20 };
        double[] fR = { 44, 42, 38, 34, 28, 22, 22, 20, 14, 10, 10, 14 };

        Cell[] res = new Cell[12];
        for (int f = 0; f < 12; f++)
        {
            int px = PivotX - 8 + (f >= 6 && f <= 8 ? 4 : (f >= 3 ? 2 : 0));
            int py = pelY[f];
            double ang = spA[f];
            int bHx = px + bHxOff[f], bHy = py + bHyOff[f];
            int fHx = bHx + R(fSep[f] * Math.Cos(ang * D));
            int fHy = bHy - R(fSep[f] * Math.Sin(ang * D));
            // Keep spear tip strictly inside cell top (y >= 8) during overhead spin and kissing Ground=136 on impact!
            double spFront = (f == 1) ? 62.0 : ((f == 0 || f == 2) ? 86.0 : ((f >= 6 && f <= 8) ? Math.Min(108.0, (Ground - bHy) / Math.Max(0.25, Math.Sin(-ang * D))) : 104.0));
            double spBack = (f <= 2) ? 46.0 : 54.0;
            bool airborne = (f <= 5);

            HeroPose p = new HeroPose
            {
                PelvisX = px, PelvisY = py,
                TorsoLeanDeg = lean[f], HeadTiltDeg = (f <= 1) ? -5 : ((f >= 5 && f <= 7) ? 6 : 0),
                ShoulderTwist = (f <= 1) ? -2 : ((f >= 4 && f <= 7) ? 2 : 0),
                SkirtSwing = (f <= 5) ? -1.0 : ((f <= 7) ? 1.2 : 0.3),

                NearKX = px + nKX[f], NearKY = py + nKY[f], NearAX = px + nAX[f], NearAY = airborne ? 118 : 130, NearBootRoll = nR[f],
                NearGround = !airborne, NearGroundY = Ground,
                FarKX = px + fKX[f], FarKY = py + fKY[f], FarAX = px + fAX[f], FarAY = airborne ? 123 : 130, FarBootRoll = fR[f],
                FarGround = !airborne || f == 5, FarGroundY = Ground,

                BackHandX = bHx, BackHandY = bHy, BackElbowDx = (f <= 2) ? -6 : -9, BackElbowDy = (f <= 2) ? 7 : 4,
                FrontHandX = fHx, FrontHandY = fHy, FrontElbowDx = (f <= 2) ? 5 : -2, FrontElbowDy = (f <= 2) ? 6 : 7,
                DrawBackHand = true, DrawFrontHand = true, IdleVerticalSpear = false,
                SpearAngleDeg = ang, SpearBackLen = spBack, SpearFrontLen = spFront,
                IdleHangingCloak = false, CloakTime = f * 32.0 * D, CloakStretch = 70, CloakDroop = cDrp[f], CloakAmp = 7.2, CloakWhipPhase = 0.8,
                FrameIdx = f
            };
            Cell c = RenderHeroPose(p);

            // Sleek Dead-Cells-style razor-sharp fiery crescent & jagged crater burst!
            int tipX = R(bHx + Math.Cos(ang * D) * (spFront - 4));
            int tipY = R(bHy - Math.Sin(ang * D) * (spFront - 4));
            if (f == 1)
            {
                DrawPixelDisc(c, tipX, tipY, 4, Fire[3]);
                DrawPixelDisc(c, tipX, tipY, 2, Fire[5]);
                for (int k = 0; k < 6; k++) c.P(tipX - 6 + k * 3, tipY - 3 + (k % 3) * 3, Fire[k % 2 == 0 ? 4 : 2], PVfx);
            }
            else if (f == 2) DrawCrescentSmear(c, px + 4, py - 14, 72, 10, 128, 38, f);
            else if (f == 3) DrawCrescentSmear(c, px + 6, py - 10, 86, 12, 92, -8, f);
            else if (f == 4) DrawCrescentSmear(c, px + 6, py - 8, 92, 12, 56, -28, f);
            else if (f == 5) DrawCrescentSmear(c, px + 6, py - 6, 96, 13, 30, -44, f);
            else if (f == 6) { DrawCraterBurst(c, Clamp(tipX, 110, W - 26), Ground, 1.18, f); DrawDustPuff(c, px + fAX[f] - 6, Ground - 1, 3.0, 0.9); }
            else if (f == 7) DrawCraterBurst(c, Clamp(tipX, 110, W - 26), Ground, 0.90, f);
            else if (f == 8) DrawCraterBurst(c, Clamp(tipX, 110, W - 26), Ground, 0.36, f);
            else if (f == 9) DrawCraterBurst(c, Clamp(tipX, 110, W - 26), Ground, 0.18, f);
            res[f] = c;
        }
        return res;
    }

    // Native seamless 2-frame transition bridge frames (Idle 90° <-> Run +13°) from the EXACT SAME Unified Rig!
    static Cell BuildTransitionBridge(double spearAngDeg, double leanDeg, double cloakDroop, int f)
    {
        int px = PivotX - 8, py = 93;
        int bHx = px + 6, bHy = py - 8;
        int fHx = bHx + R(30 * Math.Cos(spearAngDeg * D));
        int fHy = bHy - R(30 * Math.Sin(spearAngDeg * D));
        HeroPose p = new HeroPose
        {
            PelvisX = px, PelvisY = py, TorsoLeanDeg = leanDeg, HeadTiltDeg = 0, ShoulderTwist = 0, SkirtSwing = 0,
            NearKX = px + 10, NearKY = py + 18, NearAX = px + 14, NearAY = 130, NearBootRoll = 0, NearGround = true, NearGroundY = Ground,
            FarKX = px - 10, FarKY = py + 18, FarAX = px - 14, FarAY = 130, FarBootRoll = 8, FarGround = true, FarGroundY = Ground,
            BackHandX = bHx, BackHandY = bHy, BackElbowDx = -8, BackElbowDy = 6,
            FrontHandX = fHx, FrontHandY = fHy, FrontElbowDx = -3, FrontElbowDy = 8,
            DrawBackHand = true, DrawFrontHand = true, IdleVerticalSpear = false,
            SpearAngleDeg = spearAngDeg, SpearBackLen = 60, SpearFrontLen = 114,
            IdleHangingCloak = (spearAngDeg > 58), CloakTime = f * 40.0 * D, CloakStretch = 70, CloakDroop = cloakDroop, CloakAmp = 6.5, CloakWhipPhase = 0.4,
            FrameIdx = f
        };
        return RenderHeroPose(p);
    }

    // ==================== MAIN PIPELINE ENTRY POINT ====================
    public static void Run(string projectRoot, string artifactDir)
    {
        string animRoot = Path.Combine(projectRoot, "Assets", "Art", "Era1", "Hero", "Anim");
        string lockedHelmetSrc = Path.Combine(animRoot, "Polearm_Run_12f_Gpt63", "F01.png");
        LoadLockedHelmet(lockedHelmetSrc);

        string[] clipNames = { "Idle", "Run", "DashAttack", "Jump", "JumpAttack" };
        Cell[][] clips = { BuildIdle12(), BuildRun12(), BuildDashAttack12(), BuildJump12(), BuildJumpAttack12() };

        List<Bitmap> all60 = new List<Bitmap>();
        for (int c = 0; c < 5; c++)
        {
            string cname = clipNames[c];
            string subDir = Path.Combine(animRoot, "Polearm_" + cname + "_12f");
            Directory.CreateDirectory(subDir);
            Bitmap sheet = new Bitmap(W * 4, H * 3, PixelFormat.Format32bppArgb);
            using (Graphics sg = Graphics.FromImage(sheet))
            {
                sg.InterpolationMode = InterpolationMode.NearestNeighbor;
                string report = cname + ": ";
                for (int k = 0; k < 12; k++)
                {
                    Bitmap fr = clips[c][k].ToBitmap();
                    all60.Add(fr);
                    fr.Save(Path.Combine(subDir, string.Format("F{0:D2}.png", k + 1)), ImageFormat.Png);
                    sg.DrawImage(fr, (k % 4) * W, (k / 4) * H);

                    int sole = 0;
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                            if (clips[c][k].part[x, y] == PFoot && y > sole) sole = y;
                    report += string.Format("F{0:D2}={1}/{2} ", k + 1, clips[c][k].headTopY, sole);
                }
                Console.WriteLine(report);
            }
            string sheetPath = Path.Combine(animRoot, string.Format("CHAR_Hero_E1_Polearm_{0}_12f_Sheet.png", cname));
            sheet.Save(sheetPath, ImageFormat.Png);
            using (Bitmap norm = GenerateNormalMap(sheet, 2.2f))
                norm.Save(Path.Combine(animRoot, string.Format("CHAR_Hero_E1_Polearm_{0}_12f_Sheet_NormalMap.png", cname)), ImageFormat.Png);
            sheet.Dispose();
        }

        // Export 60f Master Sheet + 24f 20px Ruler Audit
        using (Bitmap master = BuildMaster60Sheet(all60, clipNames))
        {
            master.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_60f_sheet.png"), ImageFormat.Png);
            master.Save(Path.Combine(artifactDir, "gate1_spear_moveset_60f_sheet.png"), ImageFormat.Png);
        }
        using (Bitmap audit = BuildScaleAudit24(all60))
        {
            audit.Save(Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_scale_audit.png"), ImageFormat.Png);
            audit.Save(Path.Combine(artifactDir, "gate1_spear_moveset_scale_audit.png"), ImageFormat.Png);
        }

        // Dedicated 2x Standalone Heavy-Armored Run 12f GIF (top = in-place, bottom = 5px/f scrolling flagstones!)
        BuildStandaloneRunGif(clips[1],
            Path.Combine(projectRoot, "Docs", "gate1_spear_run12_gpt63_preview.gif"),
            Path.Combine(artifactDir, "gate1_spear_run12_gpt63_preview.gif"));

        // Seamless native transition bridges
        Bitmap brLower1 = BuildTransitionBridge(64, 6, 12, 1).ToBitmap();
        Bitmap brLower2 = BuildTransitionBridge(32, 12, 6, 2).ToBitmap();
        Bitmap brRaise1 = BuildTransitionBridge(36, 10, 8, 3).ToBitmap();
        Bitmap brRaise2 = BuildTransitionBridge(68, 4, 14, 4).ToBitmap();

        // 100-frame Live Kingdom Twilight In-Game Showcase GIF + Studio Trio GIF + Studio Jump/Plunge Pair GIF
        BuildContinuousIngameShowcaseGif(all60, brLower1, brLower2, brRaise1, brRaise2,
            Path.Combine(projectRoot, "Docs", "gate1_spear_moveset_chain_ingame.gif"),
            Path.Combine(artifactDir, "gate1_spear_moveset_chain_ingame.gif"));
        BuildStudioTrioGif(all60,
            Path.Combine(projectRoot, "Docs", "gate1_spear_idle_run_dash_studio.gif"),
            Path.Combine(artifactDir, "gate1_spear_idle_run_dash_studio.gif"));
        BuildStudioJumpPairGif(all60,
            Path.Combine(projectRoot, "Docs", "gate1_spear_jump_plunge_studio.gif"),
            Path.Combine(artifactDir, "gate1_spear_jump_plunge_studio.gif"));

        brLower1.Dispose(); brLower2.Dispose(); brRaise1.Dispose(); brRaise2.Dispose();
        foreach (Bitmap b in all60) b.Dispose();
        Console.WriteLine("Unified 60-frame heavy-armored native-pixel Spear Moveset pipeline finished cleanly!");
    }

    // ==================== SHOWCASE & AUDIT RENDERERS ====================
    static Bitmap BuildMaster60Sheet(List<Bitmap> all60, string[] clipNames)
    {
        int cols = 12, rows = 5, pad = 6, hdr = 58, lbl = 18;
        int sw = pad * (cols + 1) + W * cols, sh = hdr + pad * (rows + 1) + (H + lbl) * rows;
        Bitmap sheet = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.Clear(Color.FromArgb(255, 0x14, 0x16, 0x1E));
            Font fH = new Font("Segoe UI", 18, FontStyle.Bold);
            Font fS = new Font("Segoe UI", 10f, FontStyle.Regular);
            Font fL = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
            Brush bM = new SolidBrush(Color.FromArgb(255, 0x9B, 0xA3, 0xB8));
            Brush bR = new SolidBrush(Color.FromArgb(255, 0xE8, 0x4C, 0x52));
            Pen pB = new Pen(Color.FromArgb(255, 0x35, 0x3C, 0x50), 1);
            Pen pG = new Pen(Color.FromArgb(120, 0x4C, 0xD9, 0x64), 1);

            g.DrawString("ERA 1 ROMAN SPEAR MOVESET — 60 UNIFIED NATIVE-PIXEL FRAMES (HEAVY ARMOR + CONTINUOUS KINEMATICS + 8-TONE WAVE CLOAK)", fH, bC, 16, 10);
            g.DrawString("Cell: 232×144 Native Transparent PNG · 0% Scale Drift · 100% Unified Palette · Ready for Unity 6 + Auto _NormalMap", fS, bM, 16, 36);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    int x = pad + c * (W + pad), y = hdr + pad + r * (H + lbl + pad);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x22, 0x26, 0x32)), x, y, W, H);
                    g.DrawLine(pG, x, y + Ground, x + W, y + Ground);
                    g.DrawImage(all60[idx], x, y);
                    g.DrawRectangle(pB, x, y, W, H);
                    bool hi = (idx == 29 || idx == 30 || idx == 41 || idx == 53 || idx == 54 || idx == 55);
                    g.DrawString(string.Format("{0} F{1:D2}", clipNames[r], c + 1), fL, hi ? bR : bC, x + 3, y + H + 2);
                }
        }
        return sheet;
    }

    static Bitmap BuildScaleAudit24(List<Bitmap> all60)
    {
        int[] indices = {
            12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23,
             0,  6, 28, 29, 30, 41, 45, 49, 51, 54, 55, 58
        };
        string[] tags = {
            "Run F01", "Run F02", "Run F03 Down", "Run F04", "Run F05", "Run F06 Glide",
            "Run F07", "Run F08", "Run F09 Down", "Run F10", "Run F11", "Run F12 Glide",
            "Idle F01", "Idle F07", "Dash F05 Cone", "Dash F06 RING", "Dash F07 Skid", "Jump F06 APEX",
            "Jump F10 Land", "JAtk F02 Ign", "JAtk F04 Arc", "JAtk F07 SLAM", "JAtk F08 HOLD", "JAtk F11 Lift"
        };
        int cols = 12, rows = 2, pad = 6, hdr = 42, lbl = 18;
        int sw = pad * (cols + 1) + W * cols, sh = hdr + pad * (rows + 1) + (H + lbl) * rows;
        Bitmap b = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.Clear(Color.FromArgb(255, 0x16, 0x18, 0x22));
            Font fH = new Font("Segoe UI", 14, FontStyle.Bold);
            Font fL = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
            Brush bR = new SolidBrush(Color.FromArgb(255, 0xFF, 0x52, 0x58));
            Pen pG = new Pen(Color.FromArgb(170, 0x4C, 0xD9, 0x64), 1);
            Pen pY = new Pen(Color.FromArgb(100, 0xFF, 0xCC, 0x44), 1);
            Pen pBox = new Pen(Color.FromArgb(255, 0x3A, 0x42, 0x58), 1);
            g.DrawString("24-FRAME 20px RULER AUDIT: ALL 12 UNIFIED HEAVY-ARMOR RUN FRAMES (TOP) + ALL 4 OTHER CLIPS SEAMS (BOTTOM)", fH, bC, 16, 10);
            for (int k = 0; k < indices.Length; k++)
            {
                int col = k % cols, row = k / cols;
                int x = pad + col * (W + pad), y = hdr + pad + row * (H + lbl + pad);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x22, 0x26, 0x33)), x, y, W, H);
                g.DrawLine(pG, x, y + Ground, x + W, y + Ground);
                for (int dy = 20; dy <= 120; dy += 20) g.DrawLine(pY, x, y + Ground - dy, x + W, y + Ground - dy);
                g.DrawImage(all60[indices[k]], x, y);
                g.DrawRectangle(pBox, x, y, W, H);
                bool hi = (indices[k] == 29 || indices[k] == 54 || indices[k] == 55);
                g.DrawString(tags[k], fL, hi ? bR : bC, x + 3, y + H + 2);
            }
        }
        return b;
    }

    static int RunBackdrop(int x, int y, int shift)
    {
        if (y < 137) return y == 136 ? 0x455061 : 0x242a3b;
        int u = (x + shift) % 60;
        if (y == 137) return (u == 3 || u == 28 || u == 45) ? 0x1b1c29 : 0x717987;
        if (y == 138) return (u == 3 || u == 28 || u == 45) ? 0x1b1c29 : 0x40485b;
        if (y == 139 && u % 15 < 5) return 0x343d50;
        if (y == 141 && (u == 6 || u == 7 || u == 17 || u == 49)) return 0x394056;
        return 0x1e2230;
    }

    static void BuildStandaloneRunGif(Cell[] run12, string projOut, string artOut)
    {
        int gw = W * 2, gh = H * 4 + 4;
        Dictionary<int, byte> index = new Dictionary<int, byte>();
        List<int> colors = new List<int>();
        List<byte[]> rasters = new List<byte[]>();
        for (int f = 0; f < 12; f++)
        {
            byte[] data = new byte[gw * gh];
            for (int y = 0; y < gh / 2; y++)
                for (int x = 0; x < W; x++)
                {
                    int py = y < H ? y : y - H - 2;
                    int c = py < 0 ? Ink : run12[f].rgb[x, py];
                    if (c == 0) c = RunBackdrop(x, py, y < H ? 0 : 5 * f);
                    if (!index.ContainsKey(c)) { index.Add(c, checked((byte)colors.Count)); colors.Add(c); }
                    int n = 2 * (y * gw + x);
                    data[n] = data[n + 1] = data[n + gw] = data[n + gw + 1] = index[c];
                }
            rasters.Add(data);
        }
        foreach (string path in new[] { projOut, artOut })
        {
            using (BinaryWriter g = new BinaryWriter(File.Create(path)))
            {
                g.Write(Encoding.ASCII.GetBytes("GIF89a")); g.Write((ushort)gw); g.Write((ushort)gh);
                g.Write(new byte[] { 247, 0, 0 });
                for (int i = 0; i < 256; i++)
                {
                    int c = i < colors.Count ? colors[i] : 0;
                    g.Write((byte)(c >> 16)); g.Write((byte)(c >> 8)); g.Write((byte)c);
                }
                g.Write(new byte[] { 33, 255, 11 });
                g.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0")); g.Write(new byte[] { 3, 1, 0, 0, 0 });
                foreach (byte[] data in rasters)
                {
                    g.Write(new byte[] { 33, 249, 4, 4, 6, 0, 0, 0, 44, 0, 0, 0, 0 });
                    g.Write((ushort)gw); g.Write((ushort)gh); g.Write(new byte[] { 0, 8 });
                    List<byte> bytes = new List<byte>(); int bits = 0, buffer = 0;
                    Action<int> put = code => { buffer |= code << bits; bits += 9; while (bits >= 8) { bytes.Add((byte)buffer); buffer >>= 8; bits -= 8; } };
                    Dictionary<int, int> dict = new Dictionary<int, int>(); int start = data[0]; put(256);
                    for (int i = 1; i < data.Length; i++)
                    {
                        int k = (start << 8) + data[i], v;
                        if (dict.TryGetValue(k, out v)) { start = v; continue; }
                        put(start); dict.Add(k, 258 + dict.Count); start = data[i];
                        if (dict.Count == 250) { put(256); dict.Clear(); }
                    }
                    put(start); put(257); if (bits > 0) bytes.Add((byte)buffer);
                    byte[] a = bytes.ToArray();
                    for (int i = 0; i < a.Length; i += 255) { int cnt = Math.Min(255, a.Length - i); g.Write((byte)cnt); g.Write(a, i, cnt); }
                    g.Write((byte)0);
                }
                g.Write((byte)59);
            }
        }
    }

    class ShowcaseStep { public Bitmap Frame; public int DelayCs, JumpY, ScrollDx, ShakePx; public bool TriggerWave; public string Tag; }

    static void BuildContinuousIngameShowcaseGif(List<Bitmap> all60, Bitmap bL1, Bitmap bL2, Bitmap bR1, Bitmap bR2, string projOut, string artOut)
    {
        List<ShowcaseStep> seq = new List<ShowcaseStep>();
        Action<Bitmap, int, int, int, int, bool, string> add = (fr, cs, jy, sdx, shk, wv, tag) =>
            seq.Add(new ShowcaseStep { Frame = fr, DelayCs = cs, JumpY = jy, ScrollDx = sdx, ShakePx = shk, TriggerWave = wv, Tag = tag });

        for (int k = 0; k < 12; k++) add(all60[0 + k], 10, 0, 0, 0, false, "IDLE · 持矛待机 (12F)");
        add(bL1, 6, 0, 2, 0, false, "IDLE → RUN");
        add(bL2, 6, 0, 4, 0, false, "IDLE → RUN");
        for (int lp = 0; lp < 2; lp++)
            for (int k = 0; k < 12; k++)
                add(all60[12 + k], 6, 0, 5, 0, false, "RUN · 重甲持矛奔跑 (12F · 16.7FPS)");

        int[] dCs = { 6, 6, 6, 6, 6, 10, 9, 7, 7, 7, 6, 6 };
        int[] dScr = { 5, 8, 12, 13, 14, 12, 8, 5, 3, 2, 2, 4 };
        int[] dShk = { 0, 0, 0, 0, 0, 2, 1, 0, 0, 0, 0, 0 };
        for (int k = 0; k < 12; k++) add(all60[24 + k], dCs[k], 0, dScr[k], dShk[k], k == 5, "DASH ATTACK · 冲刺爆环 (12F)");

        for (int k = 0; k < 12; k++) add(all60[12 + k], 6, 0, 5, 0, false, "RUN · 衔接奔跑 (12F)");

        int[] jCs = { 6, 6, 6, 7, 7, 9, 7, 6, 6, 8, 7, 6 };
        int[] jY = { 0, 6, 18, 32, 42, 46, 42, 32, 16, 0, 0, 0 };
        int[] jScr = { 4, 6, 6, 6, 6, 6, 6, 6, 6, 2, 2, 4 };
        int[] jShk = { 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0 };
        for (int k = 0; k < 12; k++) add(all60[36 + k], jCs[k], jY[k], jScr[k], jShk[k], false, "JUMP · 完整跳跃 (12F)");

        for (int k = 0; k < 6; k++) add(all60[12 + k], 6, 0, 5, 0, false, "RUN · 起跳助跑 (12F)");
        for (int k = 0; k < 6; k++) add(all60[36 + k], jCs[k], jY[k], jScr[k], 0, false, "JUMP → 空中蓄势");

        int[] pCs = { 7, 6, 6, 6, 6, 6, 11, 12, 8, 7, 7, 7 };
        int[] pY = { 46, 45, 38, 28, 16, 6, 0, 0, 0, 0, 0, 0 };
        int[] pScr = { 4, 4, 5, 5, 5, 4, 2, 0, 0, 0, 0, 1 };
        int[] pShk = { 0, 0, 0, 0, 0, 0, 3, 2, 0, 0, 0, 0 };
        for (int k = 0; k < 12; k++) add(all60[48 + k], pCs[k], pY[k], pScr[k], pShk[k], k == 6, "JUMP ATTACK · 空中下劈砸地 (12F)");

        add(bR1, 7, 0, 0, 0, false, "RECOVERY → IDLE");
        add(bR2, 7, 0, 0, 0, false, "RECOVERY → IDLE");

        int nw = W + 44, nh = H + 64, floorY = nh - 44, waterY = floorY + 9;
        List<Bitmap> gifFrames = new List<Bitmap>();
        int[] delays = new int[seq.Count];
        int scrollX = 0, waveAge = 999;

        for (int i = 0; i < seq.Count; i++)
        {
            ShowcaseStep st = seq[i];
            delays[i] = st.DelayCs;
            scrollX += st.ScrollDx;
            if (st.TriggerWave) waveAge = 0;
            else if (waveAge < 20) waveAge++;

            Bitmap s = new Bitmap(nw, nh, PixelFormat.Format32bppArgb);
            for (int y = 0; y < waterY; y++)
            {
                double t = y / (double)waterY;
                Color c = t < 0.25 ? Color.FromArgb(255, 0x28, 0x30, 0x58)
                        : (t < 0.50 ? Color.FromArgb(255, 0x4E, 0x43, 0x6A)
                        : (t < 0.76 ? Color.FromArgb(255, 0x82, 0x5A, 0x72)
                        : Color.FromArgb(255, 0xD9, 0x6A, 0x56)));
                for (int x = 0; x < nw; x++) s.SetPixel(x, y, c);
            }
            Color bg3 = Color.FromArgb(255, 0x4E, 0x3C, 0x54), bg2 = Color.FromArgb(255, 0x32, 0x26, 0x36);
            int p3 = (int)(scrollX * 0.18), p2 = (int)(scrollX * 0.42);
            for (int x = 0; x < nw; x++)
            {
                int h3 = (int)(waterY - 58 - Math.Sin((x + p3) * 0.022) * 18 - Math.Cos((x + p3) * 0.05) * 7);
                for (int y = Math.Max(0, h3); y < waterY; y++) s.SetPixel(x, y, bg3);
                int h2 = (int)(waterY - 34 - Math.Sin((x + p2) * 0.038 + 1.2) * 9);
                for (int y = Math.Max(0, h2); y < waterY; y++) s.SetPixel(x, y, bg2);
            }
            Color stTop = Color.FromArgb(255, 0x6E, 0x60, 0x5B), stMid = Color.FromArgb(255, 0x47, 0x3D, 0x40), stDk = Color.FromArgb(255, 0x24, 0x1E, 0x24);
            for (int x = 0; x < nw; x++)
            {
                int wx = x + scrollX;
                for (int y = floorY; y < waterY; y++)
                    s.SetPixel(x, y, (y <= floorY + 1) ? (((wx % 16) == 0) ? stMid : stTop) : ((y < waterY - 3 && (((wx / 14) + y / 4) % 2 == 0)) ? stMid : stDk));
            }
            int shakeY = st.ShakePx > 0 ? ((i % 2 == 0) ? st.ShakePx : -st.ShakePx) : 0;
            int heroX = 24, heroY = floorY - Ground - st.JumpY + shakeY;
            using (Graphics g = Graphics.FromImage(s)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImage(st.Frame, heroX, heroY); }

            double phase = i * 0.42;
            int waveCx = heroX + (int)(W * 0.56), waveRad = waveAge * 10 + 8;
            for (int y = waterY; y < nh; y++)
            {
                int depth = y - waterY, srcY = waterY - 1 - (int)(depth * 2.1);
                int wShift = (int)Math.Round(Math.Sin(depth * 0.52 + phase) * (0.7 + depth * 0.055));
                for (int x = 0; x < nw; x++)
                {
                    int exD = 0; bool ring = false;
                    if (waveAge < 10)
                    {
                        double dxw = (x - waveCx) * 0.55, dyw = (depth - 6) * 2.1;
                        if (Math.Abs(Math.Sqrt(dxw * dxw + dyw * dyw) - waveRad) < 3.2) { exD = waveAge < 4 ? 3 : 2; ring = true; }
                    }
                    int sx = Clamp(x + wShift + exD, 0, nw - 1);
                    Color refl = (srcY >= 0 && srcY < waterY) ? s.GetPixel(sx, srcY) : Color.FromArgb(255, 0x28, 0x30, 0x58);
                    int r = (int)(refl.R * 0.60 + 0x16 * 0.40), gr = (int)(refl.G * 0.54 + 0x15 * 0.46), bl = (int)(refl.B * 0.65 + 0x28 * 0.35);
                    if (ring) { r = Math.Min(255, r + 95); gr = Math.Min(255, gr + 65); bl = Math.Min(255, bl + 40); }
                    else if (depth > 1 && (((x + scrollX / 2) * 11 + y * 17) % 131 == 0)) { r = 0xE6; gr = 0x9C; bl = 0x82; }
                    s.SetPixel(x, y, Color.FromArgb(255, r, gr, bl));
                }
            }
            int sc = 3;
            Bitmap scaled = new Bitmap(nw * sc, nh * sc, PixelFormat.Format32bppArgb);
            using (Graphics sg = Graphics.FromImage(scaled))
            {
                sg.InterpolationMode = InterpolationMode.NearestNeighbor;
                sg.PixelOffsetMode = PixelOffsetMode.Half;
                sg.DrawImage(s, new Rectangle(0, 0, nw * sc, nh * sc));
                sg.FillRectangle(new SolidBrush(Color.FromArgb(170, 0x12, 0x14, 0x1E)), 12, 10, 355, 28);
                using (Font f = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold))
                using (Brush br = new SolidBrush(Color.FromArgb(255, 0xF2, 0xE8, 0xD2)))
                    sg.DrawString(st.Tag, f, br, 20, 14);
            }
            s.Dispose();
            gifFrames.Add(scaled);
        }
        SaveAnimatedGifWpf(gifFrames, delays, projOut);
        SaveAnimatedGifWpf(gifFrames, delays, artOut);
        foreach (Bitmap b in gifFrames) b.Dispose();
    }

    static void BuildStudioTrioGif(List<Bitmap> all60, string projOut, string artOut)
    {
        int scale = 2, pad = 12, hdr = 34, bw = W * scale, bh = H * scale;
        int gw = pad * 4 + bw * 3, gh = hdr + pad * 2 + bh;
        int[] delays = new int[24]; for (int t = 0; t < 24; t++) delays[t] = 6;
        int[] idleMap = { 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11 };
        int[] runMap = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 };
        int[] dashMap = { 0, 1, 2, 3, 4, 5, 5, 6, 6, 7, 8, 9, 10, 11, 11, 0, 1, 2, 3, 4, 5, 6, 9, 11 };
        int[][] maps = { idleMap, runMap, dashMap };
        string[] titles = { "1. 持矛待机 IDLE (12F 统一骨架)", "2. 重甲持矛奔跑 RUN (12F · 16.7FPS)", "3. 冲刺攻击 DASH (12F 统一骨架)" };

        List<Bitmap> frames = new List<Bitmap>();
        for (int t = 0; t < 24; t++)
        {
            Bitmap b = new Bitmap(gw, gh, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.Clear(Color.FromArgb(255, 0x15, 0x17, 0x20));
                Font fT = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
                Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
                Pen pF = new Pen(Color.FromArgb(255, 0x58, 0x4E, 0x52), 2);
                Pen pB = new Pen(Color.FromArgb(255, 0x35, 0x3C, 0x50), 1);
                for (int c = 0; c < 3; c++)
                {
                    int k = maps[c][t], x = pad + c * (bw + pad), y = hdr;
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30)), x, y, bw, bh);
                    int gy = y + Ground * scale;
                    g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)), x, gy, bw, y + bh - gy);
                    g.DrawLine(pF, x, gy, x + bw, gy);
                    g.DrawImage(all60[c * 12 + k], new Rectangle(x, y, bw, bh));
                    g.DrawRectangle(pB, x, y, bw, bh);
                    g.DrawString(string.Format("{0}  [{1:D2}/12]", titles[c], k + 1), fT, bC, x + 4, 8);
                }
            }
            frames.Add(b);
        }
        SaveAnimatedGifWpf(frames, delays, projOut);
        SaveAnimatedGifWpf(frames, delays, artOut);
        foreach (Bitmap b in frames) b.Dispose();
    }

    static void BuildStudioJumpPairGif(List<Bitmap> all60, string projOut, string artOut)
    {
        int scale = 2, pad = 12, hdr = 34, extraAir = 48, bw = W * scale, bh = (H + extraAir) * scale;
        int gw = pad * 3 + bw * 2, gh = hdr + pad * 2 + bh;
        int[] delays = { 6, 6, 6, 7, 7, 8, 7, 6, 6, 6, 6, 6, 11, 12, 8, 7, 7, 7 };
        int[] nIdx = { 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 12, 13, 14, 15, 16, 17 };
        int[] nY = { 0, 6, 18, 32, 42, 46, 42, 32, 16, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        int[] pIdx = { 36, 37, 38, 39, 40, 41, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59 };
        int[] pY = { 0, 6, 18, 32, 42, 46, 46, 45, 38, 28, 16, 6, 0, 0, 0, 0, 0, 0 };

        List<Bitmap> frames = new List<Bitmap>();
        for (int k = 0; k < 18; k++)
        {
            Bitmap b = new Bitmap(gw, gh, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.Clear(Color.FromArgb(255, 0x15, 0x17, 0x20));
                Font fT = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
                Brush bC = new SolidBrush(Color.FromArgb(255, 0xEC, 0xE2, 0xCC));
                Brush bR = new SolidBrush(Color.FromArgb(255, 0xFF, 0x5A, 0x5E));
                Pen pF = new Pen(Color.FromArgb(255, 0x58, 0x4E, 0x52), 2);
                Pen pB = new Pen(Color.FromArgb(255, 0x35, 0x3C, 0x50), 1);

                int lx = pad, rx = pad * 2 + bw, y0 = hdr, floorScr = y0 + (extraAir + Ground) * scale;
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30)), lx, y0, bw, bh);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)), lx, floorScr, bw, y0 + bh - floorScr);
                g.DrawLine(pF, lx, floorScr, lx + bw, floorScr);
                g.DrawImage(all60[nIdx[k]], new Rectangle(lx, y0 + (extraAir - nY[k]) * scale, bw, H * scale));
                g.DrawRectangle(pB, lx, y0, bw, bh);
                g.DrawString(string.Format("4. 完整跳跃 JUMP (12F 统一骨架)  [{0:D2}/18]", k + 1), fT, bC, lx + 4, 8);

                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x20, 0x24, 0x30)), rx, y0, bw, bh);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 0x2B, 0x26, 0x2C)), rx, floorScr, bw, y0 + bh - floorScr);
                g.DrawLine(pF, rx, floorScr, rx + bw, floorScr);
                int shk = (k == 12) ? 4 : ((k == 13) ? -2 : 0);
                g.DrawImage(all60[pIdx[k]], new Rectangle(rx, y0 + (extraAir - pY[k]) * scale + shk, bw, H * scale));
                g.DrawRectangle(pB, rx, y0, bw, bh);
                string rTag = k < 6 ? "JUMP 起跳上升" : "→ 空中衔接下劈砸地 (12F)";
                g.DrawString(string.Format("5. 跳跃攻击 ({0})  [{1:D2}/18]", rTag, k + 1), fT, (k >= 6 && k <= 13) ? bR : bC, rx + 4, 8);
            }
            frames.Add(b);
        }
        SaveAnimatedGifWpf(frames, delays, projOut);
        SaveAnimatedGifWpf(frames, delays, artOut);
        foreach (Bitmap b in frames) b.Dispose();
    }

    static Bitmap GenerateNormalMap(Bitmap src, float strength)
    {
        int w = src.Width, h = src.Height;
        Bitmap dst = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        float[,] ht = new float[w, h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = src.GetPixel(x, y);
                ht[x, y] = c.A < 128 ? 0f : (0.299f * c.R + 0.587f * c.G + 0.114f * c.B) / 255f + 0.35f;
            }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (src.GetPixel(x, y).A < 128) { dst.SetPixel(x, y, Color.FromArgb(0, 128, 128, 255)); continue; }
                float l = ht[Math.Max(0, x - 1), y], r = ht[Math.Min(w - 1, x + 1), y];
                float t = ht[x, Math.Max(0, y - 1)], bt = ht[x, Math.Min(h - 1, y + 1)];
                float nx = (l - r) * strength, ny = (bt - t) * strength, nz = 1.0f;
                float inv = 1f / (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                dst.SetPixel(x, y, Color.FromArgb(255,
                    Clamp((int)((nx * inv * 0.5f + 0.5f) * 255f), 0, 255),
                    Clamp((int)((ny * inv * 0.5f + 0.5f) * 255f), 0, 255),
                    Clamp((int)((nz * inv * 0.5f + 0.5f) * 255f), 0, 255)));
            }
        return dst;
    }

    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
    static void SaveAnimatedGifWpf(List<Bitmap> frames, int[] delaysCs, string path)
    {
        var enc = new System.Windows.Media.Imaging.GifBitmapEncoder();
        foreach (Bitmap bmp in frames)
        {
            IntPtr hBmp = bmp.GetHbitmap();
            try
            {
                var bs = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                    hBmp, IntPtr.Zero, System.Windows.Int32Rect.Empty,
                    System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bs));
            }
            finally { DeleteObject(hBmp); }
        }
        using (MemoryStream ms = new MemoryStream())
        {
            enc.Save(ms);
            byte[] raw = PatchGifLoopAndDelays(ms.ToArray(), delaysCs);
            File.WriteAllBytes(path, raw);
        }
    }

    static byte[] PatchGifLoopAndDelays(byte[] src, int[] delaysCs)
    {
        List<byte> outB = new List<byte>(src.Length + 64);
        int p = 0;
        for (int i = 0; i < 13 && p < src.Length; i++) outB.Add(src[p++]);
        if ((src[10] & 0x80) != 0)
        {
            int gct = 3 * (1 << ((src[10] & 0x07) + 1));
            for (int i = 0; i < gct && p < src.Length; i++) outB.Add(src[p++]);
        }
        // Inject NETSCAPE2.0 infinite loop block
        outB.AddRange(new byte[] { 0x21, 0xFF, 0x0B, (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E', (byte)'2', (byte)'.', (byte)'0', 0x03, 0x01, 0x00, 0x00, 0x00 });
        int fIdx = 0;
        while (p < src.Length)
        {
            byte b = src[p];
            if (b == 0x21)
            {
                byte lbl = src[p + 1];
                if (lbl == 0xF9 && p + 7 < src.Length)
                {
                    int cs = fIdx < delaysCs.Length ? delaysCs[fIdx] : 8;
                    outB.Add(0x21); outB.Add(0xF9); outB.Add(0x04); outB.Add(src[p + 3]);
                    outB.Add((byte)(cs & 0xFF)); outB.Add((byte)((cs >> 8) & 0xFF));
                    outB.Add(src[p + 6]); outB.Add(src[p + 7]);
                    p += 8; continue;
                }
                outB.Add(src[p++]); outB.Add(src[p++]);
                while (p < src.Length) { int sz = src[p]; outB.Add(src[p++]); if (sz == 0) break; for (int i = 0; i < sz && p < src.Length; i++) outB.Add(src[p++]); }
            }
            else if (b == 0x2C)
            {
                if (outB.Count < 8 || outB[outB.Count - 8] != 0x21 || outB[outB.Count - 7] != 0xF9)
                {
                    int cs = fIdx < delaysCs.Length ? delaysCs[fIdx] : 8;
                    outB.AddRange(new byte[] { 0x21, 0xF9, 0x04, 0x04, (byte)(cs & 0xFF), (byte)((cs >> 8) & 0xFF), 0x00, 0x00 });
                }
                fIdx++;
                byte packed = src[p + 9];
                for (int i = 0; i < 10 && p < src.Length; i++) outB.Add(src[p++]);
                if ((packed & 0x80) != 0)
                {
                    int lct = 3 * (1 << ((packed & 0x07) + 1));
                    for (int i = 0; i < lct && p < src.Length; i++) outB.Add(src[p++]);
                }
                outB.Add(src[p++]); // LZW min code size
                while (p < src.Length) { int sz = src[p]; outB.Add(src[p++]); if (sz == 0) break; for (int i = 0; i < sz && p < src.Length; i++) outB.Add(src[p++]); }
            }
            else if (b == 0x3B) { outB.Add(0x3B); break; }
            else outB.Add(src[p++]);
        }
        return outB.ToArray();
    }
}
