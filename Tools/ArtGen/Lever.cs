// FarToHell - Manivela sprite'i (kapali / acik).
// Oyundaki stil: duz cizgi-film, kalin koyu kahve kontur, tas renkleri. Sade: suslemesiz.
// Kapali/acik farki sadece kolun yonu (sol/sag).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class LeverArt
{
    const int W = 320, H = 320;
    static readonly Color Outline = Color.FromArgb(88, 60, 42);
    static readonly Color StoneLight = Color.FromArgb(184, 172, 160);
    static readonly Color StoneMid = Color.FromArgb(142, 130, 120);
    static readonly Color StoneDark = Color.FromArgb(112, 102, 94);
    static readonly Color Iron = Color.FromArgb(92, 84, 82);
    static readonly Color IronHi = Color.FromArgb(132, 122, 118);
    static readonly Color Bone = Color.FromArgb(226, 216, 198);
    static readonly Color BoneShade = Color.FromArgb(196, 184, 164);
    const float OW = 6f;

    static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
    {
        GraphicsPath p = new GraphicsPath();
        float d = r * 2;
        p.AddArc(x, y, d, d, 180, 90);
        p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void FillOutlined(Graphics g, GraphicsPath p, Color fill)
    {
        using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
        using (Pen pen = new Pen(Outline, OW)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, p); }
    }

    static void Draw(string path, bool on)
    {
        using (Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            DrawArm(g, 160, 238, on ? 35 : -35);
            DrawBase(g);

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bmp.Save(path, ImageFormat.Png);
        }
        Console.WriteLine("Tamam: " + path);
    }

    // Kol: (px,py) donme noktasi, aci dikeyden derece (+ = saga)
    static void DrawArm(Graphics g, float px, float py, double angDeg)
    {
            double ang = angDeg * Math.PI / 180;
            float len = 160;
            float ex = px + (float)(Math.Sin(ang) * len), ey = py - (float)(Math.Cos(ang) * len);

            // --- demir kol (kontur + dolgu + parlama cizgisi)
            using (Pen p = new Pen(Outline, 26)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; g.DrawLine(p, px, py, ex, ey); }
            using (Pen p = new Pen(Iron, 14)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; g.DrawLine(p, px, py, ex, ey); }
            float nx = (float)Math.Cos(ang) * -3f, ny = (float)Math.Sin(ang) * -3f;
            using (Pen p = new Pen(IronHi, 4)) { p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; g.DrawLine(p, px + nx, py + ny - 40, ex + nx, ey + ny + 20); }

            // --- kemik topuz
            using (GraphicsPath k = new GraphicsPath())
            {
                k.AddEllipse(ex - 25, ey - 25, 50, 50);
                FillOutlined(g, k, Bone);
            }
            using (SolidBrush b = new SolidBrush(BoneShade)) g.FillPie(b, ex - 22, ey - 22, 44, 44, 20, 140);
            using (Pen pen = new Pen(Outline, OW)) g.DrawEllipse(pen, ex - 25, ey - 25, 50, 50);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(245, 240, 228))) g.FillEllipse(b, ex - 14, ey - 15, 12, 9);
    }

    // Taban: tas blok + kenar + kubbe + civiler (320x320 tuvalde, donme noktasi 160,238)
    static void DrawBase(Graphics g)
    {
            // --- alt tas blok
            using (GraphicsPath slab = RoundRect(50, 252, 220, 46, 10)) FillOutlined(g, slab, StoneDark);
            // --- ust tas kenar
            using (GraphicsPath lip = RoundRect(36, 238, 248, 22, 10)) FillOutlined(g, lip, StoneLight);

            // --- kubbe (kolun dibini ortuyor)
            using (GraphicsPath dome = new GraphicsPath())
            {
                dome.AddArc(76, 168, 168, 148, 180, 180);
                dome.CloseFigure();
                FillOutlined(g, dome, StoneMid);
            }
            // --- blok uzerindeki civiler
            using (SolidBrush b = new SolidBrush(Iron))
            using (Pen pen = new Pen(Outline, 3f))
            {
                float[] bx = { 72, 248 };
                foreach (float x in bx) { g.FillEllipse(b, x - 7, 268, 14, 14); g.DrawEllipse(pen, x - 7, 268, 14, 14); }
            }
    }

    // ---------------- ACILMA ANIMASYONU ----------------
    // 24 fps, 15 kare (0.583 sn). Kol acisi (dikeyden, + = saga):
    //   0.00-0.08 sn : geriye esneme  (-35 -> -40)
    //   0.08-0.40 sn : hizlanarak savrulma, hedefi asma (-40 -> +43)
    //   0.40 sn      : "tak" anı (Unity'de ses + sarsinti burada)
    //   0.40-0.58 sn : sekerek yerine oturma (+43 -> +35)
    public const int Fps = 24, Frames = 15;
    public const double ImpactTime = 0.40;

    static double OutQuad(double x) { return 1 - (1 - x) * (1 - x); }
    static double InQuad(double x) { return x * x; }
    static double OutBack(double x) { const double c = 1.6; double y = x - 1; return 1 + (c + 1) * y * y * y + c * y * y; }
    static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

    static double OpenAngle(double t)
    {
        if (t < 0.08) return Lerp(-35, -40, OutQuad(t / 0.08));
        if (t < ImpactTime) return Lerp(-40, 43, InQuad((t - 0.08) / (ImpactTime - 0.08)));
        return Lerp(43, 35, OutBack(Math.Min((t - ImpactTime) / 0.18, 1.0)));
    }

    // Sheet: 1. satir acilma (kapali -> acik), 2. satir kapanma (acik -> kapali). Her kare 320x320.
    static void DrawSheet(string path)
    {
        using (Bitmap bmp = new Bitmap(W * Frames, H * 2, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < Frames; i++)
                {
                    double a = OpenAngle((double)i / Fps);
                    if (row == 1) a = -a; // kapanma: ayni hareket ters yone
                    g.ResetTransform();
                    g.TranslateTransform(i * W, row * H);
                    g.SetClip(new Rectangle(0, 0, W, H));
                    DrawArm(g, 160, 238, a);
                    DrawBase(g);
                    g.ResetClip();
                }
            bmp.Save(path, ImageFormat.Png);
        }
        Console.WriteLine("Tamam: " + path);
    }

    // Unity'deki pivot (ManivelaSetup.cs kullanir): (0.5, 19/320) = tabanin alt kenari
    public static void Run(string dir)
    {
        Draw(Path.Combine(dir, "Manivela_Kapali.png"), false);
        Draw(Path.Combine(dir, "Manivela_Acik.png"), true);
        DrawSheet(Path.Combine(dir, "Manivela_Acilma_Sheet.png"));
    }
}
