// FarToHell - Tabut sprite'i (ayakta duran, onden gorunus).
// Oyundaki stil: duz cizgi-film, kalin koyu kahve kontur, sade renkler.
// Koyu kizil ahsap, ic kapak paneli, ahsap damarlari, demir kusaklar ve percinler, pirinc isim plakasi.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class CoffinArt
{
    const int W = 300, H = 560;
    static readonly Color Outline = Color.FromArgb(88, 60, 42);
    static readonly Color WoodFrame = Color.FromArgb(92, 50, 40);
    static readonly Color WoodPanel = Color.FromArgb(122, 68, 52);
    static readonly Color WoodHi = Color.FromArgb(146, 88, 66);
    static readonly Color Grain = Color.FromArgb(100, 54, 42);
    static readonly Color Iron = Color.FromArgb(92, 84, 82);
    static readonly Color IronHi = Color.FromArgb(132, 122, 118);
    static readonly Color Brass = Color.FromArgb(184, 146, 78);
    static readonly Color BrassHi = Color.FromArgb(214, 182, 112);
    const float OW = 6f;

    // Tabut altigeni: ust kenar, omuz, alt kenar
    static PointF[] Hex(float inset)
    {
        return new PointF[] {
            new PointF(96 + inset * 0.6f, 22 + inset),
            new PointF(204 - inset * 0.6f, 22 + inset),
            new PointF(272 - inset, 150),
            new PointF(222 - inset * 0.7f, 538 - inset),
            new PointF(78 + inset * 0.7f, 538 - inset),
            new PointF(28 + inset, 150),
        };
    }

    static void Outlined(Graphics g, GraphicsPath p, Color fill, float w)
    {
        using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
        using (Pen pen = new Pen(Outline, w)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, p); }
    }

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

    static void Rivet(Graphics g, float x, float y, float r)
    {
        using (SolidBrush b = new SolidBrush(IronHi)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
        using (Pen pen = new Pen(Outline, 2.5f)) g.DrawEllipse(pen, x - r, y - r, r * 2, r * 2);
    }

    // y yuksekliginde, dis altigenin sol/sag kenari (yaklasik)
    static float EdgeX(float y, bool left)
    {
        PointF[] h = Hex(0);
        PointF a, b;
        if (y < 150) { a = left ? h[0] : h[1]; b = left ? h[5] : h[2]; }
        else { a = left ? h[5] : h[2]; b = left ? h[4] : h[3]; }
        float t = (y - a.Y) / (b.Y - a.Y);
        return a.X + (b.X - a.X) * t;
    }

    static void IronBand(Graphics g, float y, float h)
    {
        float l = Math.Max(EdgeX(y, true), EdgeX(y + h, true)) - 2, r = Math.Min(EdgeX(y, false), EdgeX(y + h, false)) + 2;
        PointF[] band = {
            new PointF(EdgeX(y, true) - 3, y), new PointF(EdgeX(y, false) + 3, y),
            new PointF(EdgeX(y + h, false) + 3, y + h), new PointF(EdgeX(y + h, true) - 3, y + h)
        };
        using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(band); Outlined(g, p, Iron, 4.5f); }
        using (Pen hi = new Pen(IronHi, 3f)) g.DrawLine(hi, EdgeX(y + 5, true) + 4, y + 6, EdgeX(y + 5, false) - 4, y + 6);
        int n = 4;
        for (int i = 0; i < n; i++)
        {
            float x = l + 14 + (r - l - 28) * i / (n - 1);
            Rivet(g, x, y + h / 2 + 1, 4.5f);
        }
    }

    // Kapak (tabutun on yuzu): kapaliyken gorunen her sey
    static void DrawLid(Graphics g)
    {
        {
            // --- dis govde (koyu cerceve)
            using (GraphicsPath outer = new GraphicsPath()) { outer.AddPolygon(Hex(0)); Outlined(g, outer, WoodFrame, OW); }

            // --- ic kapak paneli
            using (GraphicsPath panel = new GraphicsPath())
            {
                panel.AddPolygon(Hex(20));
                using (SolidBrush b = new SolidBrush(WoodPanel)) g.FillPath(b, panel);

                // ahsap damarlari + sol kenar parlamasi (panelin icine kirpilmis)
                GraphicsState st = g.Save();
                g.SetClip(panel);
                using (SolidBrush hi = new SolidBrush(WoodHi))
                    g.FillPolygon(hi, new PointF[] { new PointF(60, 150), new PointF(110, 40), new PointF(128, 40), new PointF(84, 150), new PointF(110, 520), new PointF(96, 520) });
                Random rng = new Random(7);
                using (Pen gp = new Pen(Grain, 3f)) { gp.StartCap = LineCap.Round; gp.EndCap = LineCap.Round;
                    float[] xs = { 128, 162, 196, 226 };
                    foreach (float x0 in xs)
                    {
                        PointF[] pts = new PointF[12];
                        for (int i = 0; i < pts.Length; i++)
                        {
                            float y = 50 + i * 44;
                            pts[i] = new PointF(x0 + (float)Math.Sin(i * 0.9 + x0) * 5 + (float)(rng.NextDouble() * 3), y);
                        }
                        g.DrawCurve(gp, pts, 0.5f);
                    }
                    // budak
                    g.DrawEllipse(gp, 178, 378, 18, 30);
                    g.DrawEllipse(gp, 183, 386, 8, 14);
                }
                g.Restore(st);
                using (Pen pen = new Pen(Outline, 4f)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, panel); }
            }

            // --- demir kusaklar
            IronBand(g, 196, 24);
            IronBand(g, 438, 24);

            // --- ust kose demirleri
            PointF[] hx = Hex(0);
            for (int s = 0; s < 2; s++)
            {
                PointF c = s == 0 ? hx[0] : hx[1];
                float dx = s == 0 ? 1 : -1;
                PointF[] cap = { new PointF(c.X - 4 * dx, c.Y - 4), new PointF(c.X + 34 * dx, c.Y - 4),
                                 new PointF(c.X + 26 * dx, c.Y + 16), new PointF(c.X - 4 * dx - 9 * dx, c.Y + 26) };
                using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(cap); Outlined(g, p, Iron, 4.5f); }
                Rivet(g, c.X + 10 * dx, c.Y + 8, 4f);
            }

            // --- pirinc isim plakasi
            using (GraphicsPath plate = RoundRect(112, 290, 76, 40, 7))
            {
                Outlined(g, plate, Brass, 4.5f);
            }
            using (Pen hi = new Pen(BrassHi, 3f)) g.DrawLine(hi, 120, 298, 180, 298);
            using (Pen ln = new Pen(Color.FromArgb(130, 98, 50), 3f)) { ln.StartCap = LineCap.Round; ln.EndCap = LineCap.Round;
                g.DrawLine(ln, 126, 310, 174, 310); g.DrawLine(ln, 132, 320, 168, 320); }
            Rivet(g, 118, 310, 3f);
            Rivet(g, 182, 310, 3f);
        }
    }

    // ---------------- ACIK TABUT ----------------
    static readonly Color Lining = Color.FromArgb(70, 18, 24);
    static readonly Color LiningHi = Color.FromArgb(104, 30, 38);
    static readonly Color LidBack = Color.FromArgb(78, 42, 34);

    // Govde: kenar cercevesi + kadife kapli ic
    static void DrawBody(Graphics g)
    {
        using (GraphicsPath outer = new GraphicsPath()) { outer.AddPolygon(Hex(0)); Outlined(g, outer, WoodFrame, OW); }
        using (GraphicsPath inner = new GraphicsPath())
        {
            inner.AddPolygon(Hex(16));
            using (SolidBrush b = new SolidBrush(Lining)) g.FillPath(b, inner);
            GraphicsState st = g.Save();
            g.SetClip(inner);
            // kapitone kadife: capraz cizgiler + dugmeler
            using (Pen p = new Pen(LiningHi, 3f))
            {
                for (int k = -12; k < 20; k++)
                {
                    float x = k * 46;
                    g.DrawLine(p, x, 0, x + 560, 560);
                    g.DrawLine(p, x + 560, 0, x, 560);
                }
            }
            using (SolidBrush btn = new SolidBrush(Color.FromArgb(132, 44, 50)))
                for (int r = 0; r < 14; r++)
                    for (int c = 0; c < 8; c++)
                    {
                        float x = c * 46 + (r % 2 == 0 ? 0 : 23), y = r * 23 * 2 * 0.5f * 2;
                        g.FillEllipse(btn, x - 3.5f, y - 3.5f, 7, 7);
                    }
            // ust ve sol kenarda ic golge
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(120, 20, 6, 8)))
            {
                g.FillRectangle(sh, 0, 0, 300, 70);
                g.FillRectangle(sh, 0, 0, 62, 560);
            }
            g.Restore(st);
            using (Pen pen = new Pen(Outline, 4f)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, inner); }
        }
    }

    // Kapagin arka yuzu (acilinca gorunur): sade koyu ahsap + iki kusak izi
    static void DrawLidBack(Graphics g)
    {
        using (GraphicsPath outer = new GraphicsPath()) { outer.AddPolygon(Hex(0)); Outlined(g, outer, LidBack, OW); }
        using (GraphicsPath inner = new GraphicsPath())
        {
            inner.AddPolygon(Hex(22));
            using (SolidBrush b = new SolidBrush(WoodFrame)) g.FillPath(b, inner);
            using (Pen pen = new Pen(Outline, 3.5f)) g.DrawPath(pen, inner);
        }
        using (Pen pen = new Pen(Outline, 3f))
        {
            g.DrawLine(pen, EdgeX(208, true) + 8, 208, EdgeX(208, false) - 8, 208);
            g.DrawLine(pen, EdgeX(450, true) + 8, 450, EdgeX(450, false) - 8, 450);
        }
    }

    // ---------------- ACILMA ANIMASYONU ----------------
    // Kapak sol kenarindan (mentese) kapi gibi acilir. Tuval 520x560, tabut 220 px saga kaydirilmis
    // (acik kapak sola tasar). Unity pivotu: tabutun alt ortasi = (370/520, 19/560).
    public const int SheetW = 520, Frames = 8, Fps = 16;
    const float OffX = 220, HingeX = 28;

    static void DrawFrame(Graphics g, float ox, float oy, double deg)
    {
        DrawFrame(g, ox, oy, deg, true, true);
    }

    // body: tabutun ici (karakterin arkasinda), lid: kapak (karakter icerideyken onunde)
    static void DrawFrame(Graphics g, float ox, float oy, double deg, bool body, bool lid)
    {
        GraphicsState s0 = g.Save();
        g.TranslateTransform(ox + OffX, oy);
        if (body && (deg > 0.5 || !lid)) DrawBody(g);
        if (!lid) { g.Restore(s0); return; }
        double c = Math.Cos(deg * Math.PI / 180);
        GraphicsState s1 = g.Save();
        // menteseye gore yatay olcek: cos>0 on yuz, cos<0 arka yuz (aynalanmis)
        float sx = (float)c;
        if (Math.Abs(sx) < 0.03f) sx = sx < 0 ? -0.03f : 0.03f;
        g.TranslateTransform(HingeX, 0);
        g.ScaleTransform(sx, 1f);
        g.TranslateTransform(-HingeX, 0);
        if (c >= 0) DrawLid(g); else DrawLidBack(g);
        g.Restore(s1);
        g.Restore(s0);
    }

    static double OpenDeg(int i)
    {
        double x = (double)i / (Frames - 1);
        return 125 * (1 - (1 - x) * (1 - x));   // hizli baslar, yavaslayarak acilir
    }

    static Graphics Prep(Bitmap bmp)
    {
        Graphics g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);
        return g;
    }

    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir);

        // Tek parca kapali tabut (dekor icin)
        string path = Path.Combine(dir, "Tabut.png");
        using (Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        using (Graphics g = Prep(bmp)) { DrawLid(g); bmp.Save(path, ImageFormat.Png); }
        Console.WriteLine("Tamam: " + path);

        // Acik tabut (tek kare onizleme)
        path = Path.Combine(dir, "Tabut_Acik.png");
        using (Bitmap bmp = new Bitmap(SheetW, H, PixelFormat.Format32bppArgb))
        using (Graphics g = Prep(bmp)) { DrawFrame(g, 0, 0, OpenDeg(Frames - 1)); bmp.Save(path, ImageFormat.Png); }
        Console.WriteLine("Tamam: " + path);

        // Ic katman: tabutun ici, hep karakterin arkasinda (kapak ayni tuvalde, ayni pivotla ustune biner)
        path = Path.Combine(dir, "Tabut_Ic.png");
        using (Bitmap bmp = new Bitmap(SheetW, H, PixelFormat.Format32bppArgb))
        using (Graphics g = Prep(bmp)) { DrawFrame(g, 0, 0, 0, true, false); bmp.Save(path, ImageFormat.Png); }
        Console.WriteLine("Tamam: " + path);

        // Kapak sheet'i (sadece kapak): 1. satir acilma, 2. satir kapanma (acilmanin tersi)
        path = Path.Combine(dir, "Tabut_Acilma_Sheet.png");
        using (Bitmap bmp = new Bitmap(SheetW * Frames, H * 2, PixelFormat.Format32bppArgb))
        using (Graphics g = Prep(bmp))
        {
            for (int i = 0; i < Frames; i++)
            {
                DrawFrame(g, i * SheetW, 0, OpenDeg(i), false, true);
                DrawFrame(g, i * SheetW, H, OpenDeg(Frames - 1 - i), false, true);
            }
            bmp.Save(path, ImageFormat.Png);
        }
        Console.WriteLine("Tamam: " + path);
    }
}
