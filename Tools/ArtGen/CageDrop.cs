// FarToHell - Demir hucreden iskeletlerin dusmesi (tek seferlik animasyon).
// Zincirle asili dikdortgen demir hucre; alttaki kapak (sol mentesesi uzerinde) asagi acilir,
// icindeki iskeletler sirayla donerek duser, yere carpinca kemiklerine dagilip yigin olur; bos hucre sallanir.
// Iskeletler oyundaki dusman iskeleti (Skeleton2) stilinde: sicak kemik rengi, kahverengi kontur, kizgin goz.
// Sheet: Cols x Rows kare, her kare W x H. Ayak/zemin cizgisi: GroundY.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

public static class CageDropArt
{
    public const int W = 720, H = 1080, Frames = 32, Cols = 8;
    public const float Fps = 20f;
    public const float GroundY = 1040f;

    // renkler
    static readonly Color BoneC = Color.FromArgb(247, 221, 170);
    static readonly Color BoneShade = Color.FromArgb(230, 192, 138);
    static readonly Color BoneOut = Color.FromArgb(140, 106, 68);
    static readonly Color Iron = Color.FromArgb(62, 60, 70);
    static readonly Color IronLight = Color.FromArgb(112, 110, 124);
    static readonly Color IronDark = Color.FromArgb(24, 22, 28);
    static readonly Color Rust = Color.FromArgb(120, 52, 34);
    const float BOW = 5f;

    // hucre olculeri (yerel: asma noktasi 0,0)
    const float AnchorX = 360, AnchorY = 0;
    const float CL = -165, CR = 165, CT = 120, CB = 470;   // ic kutu (asma noktasina gore)
    const float OpenT = 0.40f;                             // kapagin acilmaya basladigi an (sn)

    static PointF P(float x, float y) { return new PointF(x, y); }
    static Pen RP(Color c, float w) { Pen p = new Pen(c, w); p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; return p; }
    static void Shape(Graphics g, GraphicsPath path, Color fill, Color outl, float ow)
    {
        using (Pen p = RP(outl, ow * 2)) g.DrawPath(p, path);
        using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
    }
    static GraphicsPath Rounded(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }
    static Color A(Color c, float a) { return Color.FromArgb(Math.Max(0, Math.Min(255, (int)(255 * a))), c.R, c.G, c.B); }

    // ---------------- Iskelet parcalari (yerel koordinat) ----------------
    static void Bone(Graphics g, PointF a, PointF b, float w)
    {
        using (Pen o = RP(BoneOut, w + BOW * 2)) g.DrawLine(o, a, b);
        using (Pen f = RP(BoneC, w)) g.DrawLine(f, a, b);
        foreach (PointF e in new[] { a, b })
            using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(e.X - w * 0.75f, e.Y - w * 0.75f, w * 1.5f, w * 1.5f); Shape(g, p, BoneC, BoneOut, BOW * 0.8f); }
    }
    static void Limb(Graphics g, PointF a, PointF b, PointF c, float w)
    {
        using (Pen o = RP(BoneOut, w + BOW * 2)) g.DrawLines(o, new[] { a, b, c });
        using (Pen f = RP(BoneC, w)) g.DrawLines(f, new[] { a, b, c });
        using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(b.X - w * 0.8f, b.Y - w * 0.8f, w * 1.6f, w * 1.6f); Shape(g, p, BoneC, BoneOut, BOW * 0.8f); }
        using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(c.X - w * 0.9f, c.Y - w * 0.9f, w * 1.8f, w * 1.8f); Shape(g, p, BoneC, BoneOut, BOW * 0.8f); }
    }
    static void Skull(Graphics g, float glow)
    {
        using (GraphicsPath head = new GraphicsPath())
        using (GraphicsPath jaw = Rounded(new RectangleF(-30, 10, 44, 30), 9))
        {
            head.AddEllipse(-42, -40, 84, 74);
            using (Pen o = RP(BoneOut, BOW * 2)) { g.DrawPath(o, head); g.DrawPath(o, jaw); }
            using (SolidBrush b = new SolidBrush(BoneC)) { g.FillPath(b, head); g.FillPath(b, jaw); }
        }
        using (SolidBrush b = new SolidBrush(BoneShade)) { g.FillEllipse(b, 14, -30, 12, 8); g.FillEllipse(b, 22, -18, 7, 6); }
        // kizgin, egik goz cukurlari
        using (SolidBrush e = new SolidBrush(BoneOut))
        {
            g.FillPolygon(e, new[] { P(-32, -2), P(-12, 4), P(-14, 14), P(-30, 12) });
            g.FillPolygon(e, new[] { P(-2, 4), P(16, -4), P(18, 10), P(0, 14) });
            g.FillPolygon(e, new[] { P(-13, 22), P(-7, 22), P(-10, 16) });
        }
        if (glow > 0)
            using (SolidBrush r = new SolidBrush(A(Color.FromArgb(255, 70, 40), glow)))
            { g.FillEllipse(r, -24, 4, 7, 7); g.FillEllipse(r, 6, 3, 7, 7); }
        using (Pen t = RP(BoneOut, 3)) { g.DrawLine(t, -20, 32, -20, 38); g.DrawLine(t, -11, 32, -11, 38); g.DrawLine(t, -2, 32, -2, 38); }
    }
    static void Ribs(Graphics g)
    {
        using (Pen o = RP(BoneOut, 10 + BOW * 2)) g.DrawLine(o, 0, -30, 0, 30);
        using (Pen f = RP(BoneC, 10)) g.DrawLine(f, 0, -30, 0, 30);
        float[] ys = { -24, -10, 4 }; float[] ws = { 58, 52, 42 };
        for (int i = 0; i < 3; i++) using (GraphicsPath p = Rounded(new RectangleF(-ws[i] / 2, ys[i], ws[i], 11), 5)) Shape(g, p, BoneC, BoneOut, BOW * 0.8f);
    }
    static void Pelvis(Graphics g)
    {
        using (GraphicsPath p = Rounded(new RectangleF(-24, -10, 48, 22), 9)) Shape(g, p, BoneC, BoneOut, BOW * 0.8f);
        using (SolidBrush b = new SolidBrush(BoneOut)) { g.FillEllipse(b, -13, -3, 9, 8); g.FillEllipse(b, 4, -3, 9, 8); }
    }

    // Butun iskelet. Yerel orijin: gogus ortasi. pose: 0 = hucrede (kollar parmaklikta), 1 = dusuyor (kollar havada)
    static void Skeleton(Graphics g, PointF at, float rot, float sc, float pose, float t, int seed, float glow)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform(at.X, at.Y); g.RotateTransform(rot); g.ScaleTransform(sc, sc);
        float flail = (float)Math.Sin(t * 22 + seed) * 14 * pose;
        // kollar: hucrede yukari tutunur, duserken savrulur
        PointF ls = P(-26, -22), rs = P(26, -22);
        PointF le = Lerp(P(-44, -52), P(-58, -30 + flail), pose), lh = Lerp(P(-40, -92), P(-82, -62 - flail), pose);
        PointF re = Lerp(P(44, -52), P(58, -34 - flail), pose), rh = Lerp(P(40, -92), P(84, -70 + flail), pose);
        PointF lhip = P(-11, 44), rhip = P(11, 44);
        PointF lk = Lerp(P(-16, 78), P(-34, 70 + flail * 0.5f), pose), la = Lerp(P(-16, 112), P(-30, 106), pose);
        PointF rk = Lerp(P(16, 78), P(30, 62 - flail * 0.5f), pose), ra = Lerp(P(16, 112), P(46, 84), pose);
        Limb(g, rs, re, rh, 9);
        Limb(g, rhip, rk, ra, 10);
        GraphicsState s2 = g.Save(); g.TranslateTransform(0, 44); Pelvis(g); g.Restore(s2);
        Limb(g, lhip, lk, la, 10);
        Ribs(g);
        s2 = g.Save(); g.TranslateTransform(-4, -66); g.RotateTransform(-6 + 6 * pose); Skull(g, glow); g.Restore(s2);
        Limb(g, ls, le, lh, 9);
        g.Restore(s);
    }
    static PointF Lerp(PointF a, PointF b, float t) { return P(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }

    // ---------------- Hucre ----------------
    static void Chain(Graphics g, float len)
    {
        for (float y = 6; y < len; y += 26)
        {
            bool side = ((int)(y / 26)) % 2 == 0;
            RectangleF r = side ? new RectangleF(-9, y, 18, 32) : new RectangleF(-3, y, 6, 32);
            using (GraphicsPath p = Rounded(r, 8))
            {
                using (Pen o = RP(IronDark, side ? 13 : 12)) g.DrawPath(o, p);
                using (Pen f = RP(Iron, side ? 6 : 6)) g.DrawPath(f, p);
            }
        }
    }
    static void IronBar(Graphics g, PointF a, PointF b, float w)
    {
        using (Pen o = RP(IronDark, w + 8)) g.DrawLine(o, a, b);
        using (Pen f = RP(Iron, w)) g.DrawLine(f, a, b);
        using (Pen h = RP(IronLight, Math.Max(2, w * 0.22f))) g.DrawLine(h, a.X - w * 0.22f, a.Y + 3, b.X - w * 0.22f, b.Y - 3);
    }
    static void Rivet(Graphics g, float x, float y)
    {
        using (SolidBrush o = new SolidBrush(IronDark)) g.FillEllipse(o, x - 7, y - 7, 14, 14);
        using (SolidBrush f = new SolidBrush(IronLight)) g.FillEllipse(f, x - 4, y - 5, 8, 8);
    }
    static void CageBack(Graphics g)
    {
        using (SolidBrush b = new SolidBrush(Color.FromArgb(150, 18, 12, 14))) g.FillRectangle(b, CL, CT, CR - CL, CB - CT);
        for (int i = 0; i < 7; i++)
        {
            float x = CL + 24 + i * (CR - CL - 48) / 6f;
            using (Pen o = RP(Color.FromArgb(160, 30, 26, 32), 8)) g.DrawLine(o, x + 10, CT, x + 10, CB);
        }
    }
    static void CageFront(Graphics g)
    {
        // dikey parmakliklar
        for (int i = 0; i < 7; i++) { float x = CL + 24 + i * (CR - CL - 48) / 6f; IronBar(g, P(x, CT), P(x, CB), 10); }
        // cerceve: ust, orta kusak, yan dikmeler
        IronBar(g, P(CL, CT), P(CL, CB), 18); IronBar(g, P(CR, CT), P(CR, CB), 18);
        IronBar(g, P(CL, CT), P(CR, CT), 20); IronBar(g, P(CL, CT + 170), P(CR, CT + 170), 12);
        IronBar(g, P(CL, CB), P(CL + 30, CB), 18); IronBar(g, P(CR - 30, CB), P(CR, CB), 18);
        // pas lekeleri
        using (SolidBrush r = new SolidBrush(Color.FromArgb(150, Rust))) { g.FillEllipse(r, CL - 6, CT + 210, 10, 26); g.FillEllipse(r, CR - 4, CT + 60, 9, 20); g.FillEllipse(r, CL + 120, CT - 6, 22, 8); }
        foreach (float x in new[] { CL, CR }) { Rivet(g, x, CT); Rivet(g, x, CT + 170); Rivet(g, x, CB); }
        Rivet(g, 0, CT);
        // asma halkasi ve ust bag
        using (Pen o = RP(IronDark, 14)) g.DrawEllipse(o, -20, CT - 46, 40, 40);
        using (Pen f = RP(Iron, 7)) g.DrawEllipse(f, -20, CT - 46, 40, 40);
        IronBar(g, P(-60, CT), P(0, CT - 10), 8); IronBar(g, P(60, CT), P(0, CT - 10), 8);
    }
    // alt kapak: sol mentese (CL+30, CB) etrafinda doner. ang: 0 = kapali, 90 = asagi sarkmis
    static void Hatch(Graphics g, float ang)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform(CL + 30, CB); g.RotateTransform(ang);
        float len = CR - CL - 60;
        using (GraphicsPath p = Rounded(new RectangleF(0, -10, len, 22), 5)) Shape(g, p, Iron, IronDark, 5);
        using (Pen h = RP(IronLight, 3)) g.DrawLine(h, 8, -4, len - 8, -4);
        for (int i = 1; i < 4; i++) using (Pen o = RP(IronDark, 4)) g.DrawLine(o, len * i / 4f, -8, len * i / 4f, 10);
        Rivet(g, 0, 0); Rivet(g, len - 8, 0);
        // kilit dili (sag uc)
        using (GraphicsPath p = Rounded(new RectangleF(len - 6, -6, 22, 14), 4)) Shape(g, p, IronLight, IronDark, 4);
        g.Restore(s);
    }

    // ---------------- Fizik ----------------
    class Body
    {
        public PointF pos, vel; public float rot, av, sc = 1f, release; public int seed; public bool falling, broken; public float brokeAt;
        public PointF home;
    }
    class Part
    {
        public int kind;   // 0 kafa, 1 gogus, 2 leken, 3 kol, 4 bacak
        public PointF pos, vel; public float rot, av, r; public bool rest; public float bornAt;
    }
    class Dust { public PointF at; public float born, size; }

    static List<Body> bodies; static List<Part> parts; static List<Dust> dust;

    static void Setup()
    {
        Random rnd = new Random(11);
        bodies = new List<Body>(); parts = new List<Part>(); dust = new List<Dust>();
        // arka sira (daha yukarida, arkada), on sira (kapagin ustunde)
        float[,] spots = { { -105, 260 }, { 0, 245 }, { 105, 262 }, { -60, 345 }, { 55, 340 }, { 0, 360 } };
        float[] rel = { 0.22f, 0.30f, 0.26f, 0.02f, 0.06f, 0.0f };
        for (int i = 0; i < 6; i++)
        {
            Body b = new Body();
            b.home = P(AnchorX + spots[i, 0], AnchorY + spots[i, 1]);
            b.pos = b.home; b.seed = i * 7 + 3; b.sc = 0.92f + 0.1f * (float)rnd.NextDouble();
            b.release = OpenT + 0.08f + rel[i];
            b.vel = P((float)(rnd.NextDouble() - 0.5) * 140, 180);
            b.av = (float)(rnd.NextDouble() - 0.5) * 520;
            b.rot = (float)(rnd.NextDouble() - 0.5) * 16;
            bodies.Add(b);
        }
    }

    const float G = 3900f;
    static void Step(float t, float dt, Random rnd)
    {
        foreach (Body b in bodies)
        {
            if (b.broken) continue;
            if (!b.falling) { if (t >= b.release) b.falling = true; else continue; }
            b.vel = P(b.vel.X, b.vel.Y + G * dt);
            b.pos = P(b.pos.X + b.vel.X * dt, b.pos.Y + b.vel.Y * dt);
            b.rot += b.av * dt;
            if (b.pos.Y + 105 * b.sc >= GroundY)
            {
                b.broken = true; b.brokeAt = t;
                Break(b, t, rnd);
                dust.Add(new Dust { at = P(b.pos.X, GroundY), born = t, size = 90 });
            }
        }
        foreach (Part p in parts)
        {
            if (p.rest) continue;
            p.vel = P(p.vel.X, p.vel.Y + G * dt);
            p.pos = P(p.pos.X + p.vel.X * dt, p.pos.Y + p.vel.Y * dt);
            p.rot += p.av * dt;
            if (p.pos.Y + p.r >= GroundY)
            {
                p.pos = P(p.pos.X, GroundY - p.r);
                if (Math.Abs(p.vel.Y) > 260) dust.Add(new Dust { at = P(p.pos.X, GroundY), born = t, size = 34 });
                p.vel = P(p.vel.X * 0.55f, -p.vel.Y * 0.32f);
                p.av *= 0.5f;
                if (Math.Abs(p.vel.Y) < 90) { p.vel = P(p.vel.X * 0.6f, 0); }
                if (Math.Abs(p.vel.X) < 15 && p.vel.Y == 0) { p.rest = true; p.rot = Settle(p); }
            }
            p.pos = P(Math.Max(30, Math.Min(W - 30, p.pos.X)), p.pos.Y);
        }
    }
    static float Settle(Part p)
    {
        // yatay dursun (uzun kemikler), kafa hafif yan
        if (p.kind == 0) return p.rot % 360 > 180 ? -14 : 12;
        float r = p.rot % 180; if (r < 0) r += 180;
        return r < 45 || r > 135 ? (p.kind >= 3 ? 90 : 0) : (p.kind >= 3 ? 90 : 0);
    }
    static void Break(Body b, float t, Random rnd)
    {
        float sc = b.sc;
        int[] kinds = { 0, 1, 2, 3, 3, 4, 4 };
        float[] rs = { 38, 26, 14, 10, 10, 11, 11 };
        foreach (int k in new[] { 0, 1, 2, 3, 4, 5, 6 })
        {
            Part p = new Part();
            p.kind = kinds[k]; p.r = rs[k] * sc; p.bornAt = t;
            float ox = (float)(rnd.NextDouble() - 0.5) * 60;
            p.pos = P(b.pos.X + ox, GroundY - p.r - 4);
            float up = kinds[k] == 0 ? 720 : 380 + (float)rnd.NextDouble() * 420;
            p.vel = P(b.vel.X * 0.35f + (float)(rnd.NextDouble() - 0.5) * 520, -up);
            p.rot = b.rot + (float)rnd.NextDouble() * 60; p.av = (float)(rnd.NextDouble() - 0.5) * 1100;
            parts.Add(p);
        }
    }

    static void DrawPart(Graphics g, Part p, float sc, float glow)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform(p.pos.X, p.pos.Y); g.RotateTransform(p.rot); g.ScaleTransform(sc, sc);
        switch (p.kind)
        {
            case 0: Skull(g, glow); break;
            case 1: Ribs(g); break;
            case 2: Pelvis(g); break;
            case 3: Bone(g, P(0, -26), P(0, 26), 9); break;
            case 4: Bone(g, P(0, -30), P(0, 30), 10); break;
        }
        g.Restore(s);
    }

    // hucre salinimi (derece): kapak acilmadan once titrer, acilinca tekmeyle sallanir ve soner
    static float Sway(float t)
    {
        if (t < OpenT - 0.2f) return 1.2f * (float)Math.Sin(t * 9);
        if (t < OpenT) return 3.2f * (float)Math.Sin(t * 70) + 1.2f * (float)Math.Sin(t * 9);
        float u = t - OpenT;
        return -7f * (float)Math.Sin(u * 7.5f) * (float)Math.Exp(-u * 1.6f);
    }
    static float HatchAngle(float t)
    {
        if (t < OpenT) return 0;
        float u = t - OpenT;
        if (u < 0.12f) return 100f * (u / 0.12f) * (u / 0.12f);
        return 90f + 10f * (float)Math.Cos((u - 0.12f) * 18) * (float)Math.Exp(-(u - 0.12f) * 4.5f);
    }

    static void DrawFrame(Graphics g, float t)
    {
        float sway = Sway(t);
        // hucre + icindekiler (asma noktasi etrafinda doner)
        GraphicsState s = g.Save();
        g.TranslateTransform(AnchorX, AnchorY); g.RotateTransform(sway);
        Chain(g, CT - 44);
        CageBack(g);
        // hucreden henuz cikmamis dusen bedenler: on parmakliklarin arkasinda kalsin
        g.TranslateTransform(-AnchorX, -AnchorY);
        foreach (Body b in bodies)
            if (b.falling && !b.broken && b.pos.Y < AnchorY + CB + 30)
                Skeleton(g, b.pos, b.rot, b.sc, Math.Min(1, (t - b.release) / 0.18f), t, b.seed, 1f);
        g.TranslateTransform(AnchorX, AnchorY);
        // henuz dusmeyen iskeletler (hucrenin yerel uzayinda, kapak acilinca hafif kayarlar)
        g.TranslateTransform(-AnchorX, -AnchorY);
        foreach (Body b in bodies)
        {
            if (b.falling) continue;
            float jit = t < OpenT ? (float)Math.Sin(t * 40 + b.seed) * (t > OpenT - 0.2f ? 4 : 1.5f) : 0;
            Skeleton(g, P(b.home.X + jit, b.home.Y), b.rot + jit, b.sc * 0.98f, 0f, t, b.seed, 1f);
        }
        g.TranslateTransform(AnchorX, AnchorY);
        CageFront(g);
        Hatch(g, HatchAngle(t));
        if (t >= OpenT && t < OpenT + 0.1f)   // kilit kopma kivilcimi
            using (Pen p = RP(Color.FromArgb(230, 255, 210, 120), 4))
                for (int i = 0; i < 6; i++) { double a = (-20 + i * 30) * Math.PI / 180; g.DrawLine(p, CR - 30, CB, CR - 30 + (float)Math.Cos(a) * 40, CB + (float)Math.Sin(a) * 40); }
        g.Restore(s);

        // yerdeki kemikler (dusen bedenlerin arkasinda)
        foreach (Part p in parts)
            DrawPart(g, p, 1f, p.kind == 0 ? Math.Max(0, 1 - (t - p.bornAt) * 1.5f) : 0);
        // dusen bedenler
        foreach (Body b in bodies)
        {
            if (!b.falling || b.broken || b.pos.Y < AnchorY + CB + 30) continue;
            float pose = Math.Min(1, (t - b.release) / 0.18f);
            // hucrenin donme etkisini at (dunyaya gecis): dusmeye basladigi yer zaten dunya koordinati
            Skeleton(g, b.pos, b.rot, b.sc, pose, t, b.seed, 1f);
        }
        // toz
        foreach (Dust d in dust)
        {
            float a = (t - d.born) / 0.5f; if (a < 0 || a > 1) continue;
            for (int i = 0; i < 5; i++)
            {
                float ox = (i - 2) * d.size * 0.42f * (0.6f + a), r = d.size * (0.35f + 0.5f * a) * (i == 2 ? 1.2f : 0.8f);
                using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(150 * (1 - a)), 120, 96, 80)))
                    g.FillEllipse(b, d.at.X + ox - r, d.at.Y - r * 0.9f - a * 20, r * 2, r * 1.4f);
            }
        }
    }

    // ================= OYUN ICI PARCALAR (gercek fizikle dusme) =================
    // Hucre_Arka / Hucre_On: 400x520, asma noktasi ust orta (pivot 0.5, 1). Hucre_Kapak: 320x40, mentese (20,20).
    // Iskelet_Sheet: 5 kare 280x280 (0 = hucrede, 1-4 = dusus/savrulma), orijin (140,130) = gogus.
    // Kemik_Sheet: 6 kare 120x120 ortali (0 kafatasi isikli, 1 kafatasi sonuk, 2 kaburga, 3 leken, 4 kol, 5 bacak).
    public const int CageCW = 400, CageCH = 520, SkW = 280, SkH = 280, SkOX = 140, SkOY = 130, PartS = 120;

    public static void RunPieces(string dir)
    {
        Save(dir, "Hucre_Arka.png", CageCW, CageCH, g => { g.TranslateTransform(CageCW / 2f, 0); CageBack(g); });
        Save(dir, "Hucre_On.png", CageCW, CageCH, g => { g.TranslateTransform(CageCW / 2f, 0); Chain(g, CT - 44); CageFront(g); });
        Save(dir, "Hucre_Kapak.png", 320, 40, g => { g.TranslateTransform(20 - (CL + 30), 20 - CB); Hatch(g, 0); });
        float[] ts = { 0f, 0f, 0.0714f, 0.1428f, 0.2142f };
        Save(dir, "Iskelet_Sheet.png", SkW * ts.Length, SkH, g =>
        {
            for (int i = 0; i < ts.Length; i++)
                Skeleton(g, P(i * SkW + SkOX, SkOY), 0, 1f, i == 0 ? 0f : 1f, ts[i], 0, 1f);
        });
        Save(dir, "Kemik_Sheet.png", PartS * 6, PartS, g =>
        {
            for (int i = 0; i < 6; i++)
            {
                GraphicsState s = g.Save();
                g.TranslateTransform(i * PartS + PartS / 2f, PartS / 2f);
                switch (i)
                {
                    case 0: Skull(g, 1f); break;
                    case 1: Skull(g, 0f); break;
                    case 2: Ribs(g); break;
                    case 3: Pelvis(g); break;
                    case 4: Bone(g, P(0, -26), P(0, 26), 9); break;
                    case 5: Bone(g, P(0, -30), P(0, 30), 10); break;
                }
                g.Restore(s);
            }
        });
    }

    /// <summary>Hucredeki 6 iskeletin yerleri (asma noktasina gore px, y asagi) ve olcekleri.</summary>
    public static readonly float[,] Spots = { { -105, 260 }, { 0, 245 }, { 105, 262 }, { -60, 345 }, { 55, 340 }, { 0, 360 } };

    static void Save(string dir, string name, int w, int h, Action<Graphics> draw)
    {
        using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            draw(g);
            bmp.Save(System.IO.Path.Combine(dir, name), ImageFormat.Png);
        }
    }

    /// <summary>Hucrenin zinciriyle ayni, dikey dosenebilir zincir parcasi (30x52 px, iki halka).</summary>
    public static string RunChain(string outPath)
    {
        using (Bitmap bmp = new Bitmap(30, 52, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            g.TranslateTransform(15, 0);
            // dar halka iki kez: ust ve alt kenardan tasip birlessin (dosemede kesintisiz)
            foreach (float y in new[] { -20f, 32f })
                using (GraphicsPath p = Rounded(new RectangleF(-3, y, 6, 32), 3))
                { using (Pen o = RP(IronDark, 12)) g.DrawPath(o, p); using (Pen f = RP(Iron, 6)) g.DrawPath(f, p); }
            using (GraphicsPath p = Rounded(new RectangleF(-9, 6, 18, 32), 8))
            { using (Pen o = RP(IronDark, 13)) g.DrawPath(o, p); using (Pen f = RP(Iron, 6)) g.DrawPath(f, p); }
            bmp.Save(outPath, ImageFormat.Png);
        }
        return outPath;
    }

    public static string Run(string outPath)
    {
        Setup();
        Random rnd = new Random(5);
        int rows = (Frames + Cols - 1) / Cols;
        using (Bitmap bmp = new Bitmap(W * Cols, H * rows, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            float t = 0; const float dt = 1f / 600f;
            for (int i = 0; i < Frames; i++)
            {
                float ft = i / Fps;
                while (t < ft) { Step(t, dt, rnd); t += dt; }
                GraphicsState s = g.Save();
                g.TranslateTransform((i % Cols) * W, (i / Cols) * H);
                g.SetClip(new Rectangle(0, 0, W, H));
                DrawFrame(g, ft);
                g.Restore(s);
            }
            bmp.Save(outPath, ImageFormat.Png);
        }
        return outPath;
    }
}
