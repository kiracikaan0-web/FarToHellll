// FarToHell - Ana karakterin (iskelet) yurume dongusu, ornek ureticisi.
// Kafa+atki ve kilic+on yumruk idle'nin 1. karesinden kesilir (karakterin kendi yuzu/kilici);
// bacaklar iki kemikli IK ile (kalca-diz-bilek), kollar omuz+dirsekten insan yurumesi gibi zit fazda sallanir.
// Tuval 840x680, ayak noktasi idle ile ayni. Karakter sola bakar (on = sol).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class WalkCycleArt
{
    public const int W = 840, H = 680;
    const float Ground = 660f;
    const float AnkleY = 636f;

    static readonly Color Outline = Color.FromArgb(103, 141, 173);
    static readonly Color Bone = Color.FromArgb(194, 227, 255);
    static readonly Color BoneShade = Color.FromArgb(163, 210, 250);
    const float LOW = 6.5f;

    // idle olculeri
    const float HeadX = 598, HeadY = 282, GripX = 487, GripY = 525, IdleSwordAng = -153;
    static readonly PointF Pelvis0 = new PointF(620, 535);

    public class Style
    {
        public string Name = "A";
        public int Frames = 12;
        public float Stride = 34;        // ayagin kalcadan one/arkaya en fazla gidisi (px)
        public float Lift = 26;          // salinan ayagin yerden kalkisi
        public float Bob = 6;            // govde inip kalkma
        public float Lean = -3;          // kafa one egim (derece)
        public float BackArm = 34;       // arka kol salinimi (derece)
        public float SwordArm = 22;      // kilic kolu salinimi (derece)
        public float SwordFollow = 0.35f; // kilicin kolu ne kadar takip ettigi
        public float ElbowBend = 22;     // one gelen kolda dirsek bukulmesi
        public float HeadBob = 1f;       // kafanin govdeye gore ek salinimi
        public float Stance = 0.55f;     // adimin yerde gecen orani
    }

    static PointF P(float x, float y) { return new PointF(x, y); }
    static PointF Add(PointF a, PointF b) { return new PointF(a.X + b.X, a.Y + b.Y); }
    static PointF Rot(PointF v, float deg)
    {
        double r = deg * Math.PI / 180; float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
        return P(v.X * c - v.Y * s, v.X * s + v.Y * c);   // ekran koordinatinda: + = saat yonu (asagi bakan vektor sola doner = one)
    }
    static float Smooth(float x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

    // ---------------- Idle parcalari ----------------
    static Bitmap headPiece, swordPiece;
    static bool Blueish(Color c) { return c.B - c.R >= 25; }
    static bool Reddish(Color c) { return c.R - c.G >= 45 && c.R - c.B >= 35; }

    static void LoadIdle(string idleSheet)
    {
        Bitmap idle = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        using (Bitmap sheet = new Bitmap(idleSheet))
        using (Graphics g = Graphics.FromImage(idle))
            g.DrawImage(sheet, new Rectangle(0, 0, W, H), new Rectangle(0, 0, W, H), GraphicsUnit.Pixel);
        headPiece = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        swordPiece = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = idle.GetPixel(x, y);
                if (c.A == 0) continue;
                float ex = (x - 598f) / 150f, ey = (y - 282f) / 146f;
                bool inSkull = ex * ex + ey * ey <= 1f || (x >= 478 && x <= 640 && y >= 330 && y <= 436);
                bool scarf = Reddish(c) && x > 555 && x < 712 && y > 365 && y < 515;
                if (scarf || (inSkull && !(x > 675 && y > 380 && Blueish(c)) && !(y > 436)))
                { headPiece.SetPixel(x, y, c); continue; }
                float dx = x - GripX, dy = y - GripY;
                bool fist = dx * dx + dy * dy <= 34 * 34;
                bool blade = x < 470 && y > 120 && y < 600;
                bool hilt = x >= 470 && x < 575 && y > 470 && y < 600 && !Blueish(c) && !(Reddish(c) && x >= 560);
                if (blade || hilt || fist) swordPiece.SetPixel(x, y, c);
            }
        idle.Dispose();
    }

    static void DrawPiece(Graphics g, Bitmap piece, PointF src, PointF dst, float rot)
    {
        GraphicsState s = g.Save();
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TranslateTransform(dst.X, dst.Y); g.RotateTransform(rot); g.TranslateTransform(-src.X, -src.Y);
        g.DrawImage(piece, 0, 0, W, H);
        g.Restore(s);
    }

    // ---------------- Cizim yardimcilari ----------------
    static Pen RoundPen(Color c, float w)
    {
        Pen p = new Pen(c, w); p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; return p;
    }
    static void Shape(Graphics g, GraphicsPath path, Color fill, Color outline, float ow)
    {
        using (Pen p = RoundPen(outline, ow * 2)) g.DrawPath(p, path);
        using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
    }
    static void Knob(Graphics g, PointF c, float r)
    {
        using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(c.X - r, c.Y - r, r * 2, r * 2); Shape(g, p, Bone, Outline, LOW); }
    }
    static void Limb(Graphics g, PointF a, PointF b, PointF c, float w)
    {
        using (Pen o = RoundPen(Outline, w + LOW * 2)) g.DrawLines(o, new[] { a, b, c });
        using (Pen f = RoundPen(Bone, w)) g.DrawLines(f, new[] { a, b, c });
        Knob(g, b, w * 0.95f);
    }
    static GraphicsPath Rounded(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    // ayak: bilekte doner (tilt: + = burun asagi/topuk yukari degil; ekranda saat yonu)
    static void Foot(Graphics g, PointF ankle, int dir, float tilt)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform(ankle.X, ankle.Y); g.RotateTransform(tilt);
        float toe = dir * 52, heel = -dir * 12;
        PointF[] pts = { P(heel, 2), P(toe * 0.35f, 2), P(toe, 14), P(toe, 20), P(heel, 20) };
        using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(pts); Shape(g, p, Bone, Outline, LOW); }
        g.Restore(s);
    }
    static void Fist(Graphics g, PointF c, float ang)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform(c.X, c.Y); g.RotateTransform(ang);
        using (GraphicsPath p = Rounded(new RectangleF(-23, -21, 46, 42), 12)) Shape(g, p, Bone, Outline, LOW);
        using (SolidBrush b = new SolidBrush(BoneShade)) g.FillRectangle(b, 6, -13, 10, 26);
        using (Pen p = RoundPen(Outline, 5)) g.DrawLine(p, -7, -12, -7, 5);
        g.Restore(s);
    }
    static void Pelvis(Graphics g, PointF c, float rot)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform(c.X, c.Y); g.RotateTransform(rot);
        using (GraphicsPath p = Rounded(new RectangleF(-40, -20, 80, 38), 16)) Shape(g, p, Bone, Outline, LOW);
        using (SolidBrush b = new SolidBrush(Outline)) { g.FillEllipse(b, -20, -5, 14, 12); g.FillEllipse(b, 4, -5, 14, 12); }
        g.Restore(s);
    }
    static void Ribcage(Graphics g, PointF c, float rot, PointF pelvis)
    {
        using (Pen o = RoundPen(Outline, 14 + LOW * 2)) g.DrawLine(o, c, pelvis);
        using (Pen f = RoundPen(Bone, 14)) g.DrawLine(f, c, pelvis);
        GraphicsState s = g.Save();
        g.TranslateTransform(c.X, c.Y); g.RotateTransform(rot);
        float[] ys = { -26, -4, 18 }; float[] ws = { 104, 94, 78 };
        for (int i = 0; i < ys.Length; i++)
            using (GraphicsPath p = Rounded(new RectangleF(-ws[i] / 2, ys[i], ws[i], 15), 7)) Shape(g, p, Bone, Outline, LOW);
        using (SolidBrush b = new SolidBrush(Bone)) g.FillRectangle(b, -7, -30, 14, 66);
        using (Pen p = RoundPen(Outline, 4)) { g.DrawLine(p, -7, -26, -7, 34); g.DrawLine(p, 7, -26, 7, 34); }
        g.Restore(s);
    }

    // ---------------- IK ----------------
    // kalca H, bilek A; diz one (sola) bukulur
    static PointF Knee(PointF h, PointF a, float l1, float l2)
    {
        float dx = a.X - h.X, dy = a.Y - h.Y;
        float d = (float)Math.Sqrt(dx * dx + dy * dy);
        d = Math.Max(1f, Math.Min(d, l1 + l2 - 0.5f));
        float baseAng = (float)Math.Atan2(dy, dx);
        float cosA = (l1 * l1 + d * d - l2 * l2) / (2 * l1 * d);
        float alpha = (float)Math.Acos(Math.Max(-1, Math.Min(1, cosA)));
        PointF k1 = P(h.X + l1 * (float)Math.Cos(baseAng + alpha), h.Y + l1 * (float)Math.Sin(baseAng + alpha));
        PointF k2 = P(h.X + l1 * (float)Math.Cos(baseAng - alpha), h.Y + l1 * (float)Math.Sin(baseAng - alpha));
        return k1.X < k2.X ? k1 : k2;
    }

    // u: adim fazi [0,1). 0 = ayak onde yere basar. Donus: bilek konumu + ayak egimi
    static void FootPath(Style st, float hipX, float u, out PointF ankle, out float tilt)
    {
        u = u - (float)Math.Floor(u);
        if (u < st.Stance)
        {
            float w = u / st.Stance;   // yerde: onden arkaya kayar (karakter sola giderken)
            ankle = P(hipX - st.Stride + 2 * st.Stride * w, AnkleY);
            // basarken topuk once deger (burun hafif yukari), cikarken topuk kalkar
            tilt = w < 0.15f ? 8f * (1 - w / 0.15f) : (w > 0.8f ? -14f * (w - 0.8f) / 0.2f : 0f);
        }
        else
        {
            float w = (u - st.Stance) / (1 - st.Stance);   // havada: arkadan one
            float e = Smooth(w);
            ankle = P(hipX + st.Stride - 2 * st.Stride * e, AnkleY - st.Lift * (float)Math.Sin(Math.PI * w));
            tilt = -14f * (1 - w) * (1 - w) + 8f * w * w;   // topuk yukari -> burun yukari (yere hazirlanir)
        }
    }

    static void Arm(PointF sho, PointF upper0, PointF fore0, float swing, float bend, out PointF elb, out PointF hand)
    {
        PointF up = Rot(upper0, swing);
        elb = Add(sho, up);
        PointF fo = Rot(fore0, swing + bend);
        hand = Add(elb, fo);
    }

    static void DrawFrame(Graphics g, Style st, int i)
    {
        float u = (float)i / st.Frames;
        double ph = 2 * Math.PI * u;
        float bob = st.Bob * (float)Math.Cos(2 * ph - 0.5);              // iki adimda bir in-cik
        float sway = (float)Math.Cos(ph);                               // +1: on bacak onde
        PointF pelvis = P(Pelvis0.X, Pelvis0.Y + bob);
        float pelvisRot = 2.5f * sway;

        // bacaklar
        PointF fHip = Add(pelvis, P(-23, 12)), bHip = Add(pelvis, P(58, 7));
        PointF fA, bA; float fT, bT;
        FootPath(st, fHip.X - 30, u, out fA, out fT);
        FootPath(st, bHip.X - 5, u + 0.5f, out bA, out bT);
        const float L1 = 60, L2 = 54;
        PointF fK = Knee(fHip, fA, L1, L2), bK = Knee(bHip, bA, L1, L2);

        // govde: govde hafif one egik, omuzlar kalcaya zit doner
        float headBob = bob * 0.8f + st.HeadBob * (float)Math.Cos(2 * ph - 1.3);
        PointF chest = Add(pelvis, P(-20 - 1.5f * sway, -63));
        PointF skull = P(HeadX - 2 + 2f * sway * 0.5f, HeadY + headBob);
        float skullRot = st.Lean + 1.2f * (float)Math.Sin(2 * ph);
        PointF fSho = P(545 - 3 * sway, 442 + bob * 0.9f), bSho = P(692 + 3 * sway, 405 + bob * 0.9f);

        // kollar: arka kol on bacakla zit (on bacak onde iken arka kol onde), kilic kolu tersine
        float sB = sway, sF = -sway;
        PointF bElb, bHand, fElb, fHand;
        Arm(bSho, P(38, 60), P(20, 47), st.BackArm * sB, st.ElbowBend * Math.Max(0, sB) + 4, out bElb, out bHand);
        Arm(fSho, P(-43, 28), P(-15, 55), st.SwordArm * sF, st.ElbowBend * 0.6f * Math.Max(0, sF), out fElb, out fHand);
        float swordAng = IdleSwordAng + st.SwordFollow * (st.SwordArm * sF + st.ElbowBend * 0.6f * Math.Max(0, sF));

        // cizim sirasi: arka kol, arka bacak, leken, on bacak, gogus, kafa, kilic kolu, kilic
        Limb(g, bSho, bElb, bHand, 13);
        Fist(g, bHand, (float)(Math.Atan2(bHand.Y - bElb.Y, bHand.X - bElb.X) * 180 / Math.PI) - 90);
        Limb(g, bHip, bK, bA, 15); Foot(g, bA, -1, bT);
        Pelvis(g, pelvis, pelvisRot);
        Limb(g, fHip, fK, fA, 15); Foot(g, fA, -1, fT);
        Ribcage(g, chest, -1.5f * sway, pelvis);
        DrawPiece(g, headPiece, P(HeadX, HeadY), skull, skullRot);
        Limb(g, fSho, fElb, fHand, 13);
        DrawPiece(g, swordPiece, P(GripX, GripY), fHand, swordAng - IdleSwordAng);
    }

    // ================= SALDIRI =================
    // Kareler 1440x980 (eski saldiri sheet'iyle ayni pivot): idle koordinatlari (+300, +160) kaydirilarak cizilir.
    public const int AW = 1440, AH = 980;
    const float AOX = 300, AOY = 160;

    class AF
    {
        public float hx, hy, sword;          // kabza (yumruk) ve kilic acisi (sapin dogrultusu, ekran derecesi)
        public float px, py;                 // leken kaymasi
        public float lean;                   // kafa egimi
        public float fFoot, bFoot;           // ayak x (bilek)
        public float backArm;                // arka kol salinimi
        public float smearFrom = float.NaN;  // savrulma izinin basladigi kilic acisi
        public float smearAlpha = 1f;
        public bool impact, behind;
        public AF(float hx, float hy, float sword, float px, float py, float lean, float fFoot, float bFoot, float backArm)
        { this.hx = hx; this.hy = hy; this.sword = sword; this.px = px; this.py = py; this.lean = lean; this.fFoot = fFoot; this.bFoot = bFoot; this.backArm = backArm; }
        public AF Smear(float from, float a) { smearFrom = from; smearAlpha = a; return this; }
        public AF Hit() { impact = true; return this; }
        public AF Back() { behind = true; return this; }
    }

    // 1. vurus: tepeden one-asagi kesis. 8 kare, 24 fps; vurus 5. karede (0.17 sn)
    static AF[] OverheadCut()
    {
        return new[] {
            new AF(590, 350, -75, 4, 6, 3, 545, 675, -10).Back(),
            new AF(635, 305, -40, 10, 10, 6, 548, 680, -25).Back(),
            new AF(575, 300, -105, 2, 4, 2, 535, 675, -5).Smear(-40, 0.55f).Back(),
            new AF(415, 345, -168, -14, 8, -6, 505, 680, 25).Smear(-55, 1f),
            new AF(430, 470, -207, -24, 18, -10, 478, 685, 38).Smear(-95, 1f).Hit(),
            new AF(440, 495, -222, -24, 20, -10, 478, 685, 35).Smear(-160, 0.5f),
            new AF(465, 505, -195, -14, 12, -6, 495, 682, 18).Smear(-215, 0.15f),
            new AF(482, 520, -165, -4, 4, -2, 535, 677, 4),
        };
    }

    // 2. vurus: asagidan yukari, one dogru yukselen kesis. 8 kare, 24 fps
    static AF[] RisingCut()
    {
        return new[] {
            new AF(575, 480, -20, 6, 12, 3, 540, 678, -20),
            new AF(600, 495, -8, 10, 16, 5, 545, 682, -30),
            new AF(515, 500, 140, 0, 14, 0, 525, 680, -5).Smear(-8, 0.6f),
            new AF(460, 480, 180, -14, 10, -6, 500, 682, 22).Smear(40, 1f),
            new AF(430, 420, 218, -24, 6, -11, 476, 686, 36).Smear(110, 1f).Hit(),
            new AF(445, 395, 238, -24, 4, -12, 476, 686, 34).Smear(170, 0.5f),
            new AF(468, 445, 222, -14, 6, -6, 495, 682, 16).Smear(225, 0.15f),
            new AF(484, 515, 210, -4, 3, -2, 535, 677, 4),
        };
    }

    static PointF ArmIK(ref PointF sho, PointF hand, float l1, float l2)
    {
        float dx = hand.X - sho.X, dy = hand.Y - sho.Y, d = (float)Math.Sqrt(dx * dx + dy * dy);
        float max = l1 + l2 - 1f;
        if (d > max) { float k = (d - max) / d; sho = P(sho.X + dx * k, sho.Y + dy * k); dx = hand.X - sho.X; dy = hand.Y - sho.Y; d = max; }
        float baseAng = (float)Math.Atan2(dy, dx);
        float cosA = (l1 * l1 + d * d - l2 * l2) / (2 * l1 * d);
        float a = (float)Math.Acos(Math.Max(-1, Math.Min(1, cosA)));
        PointF e1 = P(sho.X + l1 * (float)Math.Cos(baseAng + a), sho.Y + l1 * (float)Math.Sin(baseAng + a));
        PointF e2 = P(sho.X + l1 * (float)Math.Cos(baseAng - a), sho.Y + l1 * (float)Math.Sin(baseAng - a));
        return e1.Y > e2.Y ? e1 : e2;   // dirsek asagida
    }

    // savrulma izi: kabza etrafinda, from -> to acisi arasinda hilal; kilice yakin taraf parlak, kuyruk soner
    static void Swoosh(Graphics g, PointF hub, float from, float to, float alpha)
    {
        const float rIn = 230, rOut = 470;
        from += BladeOff; to += BladeOff;   // kilic kavisli: bicagin gorunen dogrultusu sapa gore ~18 derece kayik
        float span = to - from;
        // ayri katmana opak cizilir (dilimler ust uste binip serit olusturmasin), sonra sahneye konur
        float ox = hub.X - rOut - 8, oy = hub.Y - rOut - 8; int sz = (int)(rOut * 2 + 16);
        using (Bitmap layer = new Bitmap(sz, sz, PixelFormat.Format32bppArgb))
        {
            using (Graphics lg = Graphics.FromImage(layer))
            {
                lg.SmoothingMode = SmoothingMode.None;   // kenar yumusatma dilimler arasinda cizgi birakiyor
                lg.CompositingMode = CompositingMode.SourceCopy;
                PointF c = P(hub.X - ox, hub.Y - oy);
                int n = 90;
                for (int i = 0; i < n; i++)
                {
                    float t0 = (float)i / n, t1 = (float)(i + 1) / n;
                    float a0 = from + span * t0, a1 = Math.Min(1f, t1 + 0.012f) * span + from;
                    float inner = rIn + (rOut - rIn) * (0.8f - 0.62f * t1);   // kuyrukta ince, kilicin yaninda kalin
                    float fade = (float)Math.Pow(t1, 1.6) * alpha;
                    float mid = rOut - (rOut - inner) * 0.5f;
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        p.AddPolygon(new[] { Polar(c, inner, a0), Polar(c, mid, a0), Polar(c, mid, a1), Polar(c, inner, a1) });
                        using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(185 * fade), 205, 40, 36))) lg.FillPath(b, p);
                    }
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        p.AddPolygon(new[] { Polar(c, mid, a0), Polar(c, rOut, a0), Polar(c, rOut, a1), Polar(c, mid, a1) });
                        using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(235 * fade), 255, 232, 180))) lg.FillPath(b, p);
                    }
                }
            }
            g.DrawImage(layer, ox, oy, sz, sz);
        }
        // dis kenarda ince beyaz cizgi (son kisim)
        using (Pen pn = RoundPen(Color.FromArgb((int)(235 * alpha), 255, 255, 245), 6))
        {
            int m = 24; PointF[] arc = new PointF[m];
            for (int i = 0; i < m; i++) arc[i] = Polar(hub, rOut + 1, from + span * (0.45f + 0.55f * i / (m - 1)));
            g.DrawLines(pn, arc);
        }
    }

    static PointF Polar(PointF c, float r, float deg)
    {
        double a = deg * Math.PI / 180; return P(c.X + r * (float)Math.Cos(a), c.Y + r * (float)Math.Sin(a));
    }

    static void ImpactSpark(Graphics g, PointF at)
    {
        for (int i = 0; i < 7; i++)
        {
            float a = -150 + i * 32; PointF s = Polar(at, 18, a), e = Polar(at, 58 + (i % 2) * 24, a);
            using (Pen pn = RoundPen(Color.FromArgb(230, 255, 240, 200), 7)) g.DrawLine(pn, s, e);
            using (Pen pn = RoundPen(Color.FromArgb(200, 225, 60, 45), 3)) g.DrawLine(pn, s, e);
        }
    }

    static void DrawAttackFrame(Graphics g, AF f)
    {
        PointF pelvis = P(Pelvis0.X + f.px, Pelvis0.Y + f.py);
        PointF fHip = Add(pelvis, P(-23, 12)), bHip = Add(pelvis, P(58, 7));
        PointF fA = P(f.fFoot, AnkleY), bA = P(f.bFoot, AnkleY);
        const float L1 = 60, L2 = 54;
        PointF fK = Knee(fHip, fA, L1, L2), bK = Knee(bHip, bA, L1, L2);
        float lean = f.lean;
        PointF skull = P(HeadX + f.px * 1.3f, HeadY + f.py * 0.9f);
        PointF chest = Add(pelvis, P(-20 + f.px * 0.3f, -63));
        PointF fSho = P(545 + f.px * 1.1f, 442 + f.py * 0.9f), bSho = P(692 + f.px * 1.1f, 405 + f.py * 0.9f);
        PointF hand = P(f.hx, f.hy);
        PointF fElb = ArmIK(ref fSho, hand, 54, 58);
        PointF bElb, bHand;
        Arm(bSho, P(38, 60), P(20, 47), f.backArm, 10 + Math.Max(0, f.backArm) * 0.5f, out bElb, out bHand);

        Limb(g, bSho, bElb, bHand, 13);
        Fist(g, bHand, (float)(Math.Atan2(bHand.Y - bElb.Y, bHand.X - bElb.X) * 180 / Math.PI) - 90);
        Limb(g, bHip, bK, bA, 15); Foot(g, bA, -1, 0);
        Pelvis(g, pelvis, -f.px * 0.15f);
        Limb(g, fHip, fK, fA, 15); Foot(g, fA, -1, 0);
        Ribcage(g, chest, f.lean * 0.5f, pelvis);
        if (f.behind) { SwordArm(g, f, fSho, fElb, hand); DrawPiece(g, headPiece, P(HeadX, HeadY), skull, lean); }
        else { DrawPiece(g, headPiece, P(HeadX, HeadY), skull, lean); SwordArm(g, f, fSho, fElb, hand); }
        if (f.impact) ImpactSpark(g, Polar(hand, 430, f.sword + BladeOff));
    }

    const float BladeOff = 18f;

    static void SwordArm(Graphics g, AF f, PointF fSho, PointF fElb, PointF hand)
    {
        GraphicsState s = g.Save();
        g.SetClip(new RectangleF(-AOX, -AOY, AW, Ground + 10 + AOY), CombineMode.Intersect);
        if (!float.IsNaN(f.smearFrom)) Swoosh(g, hand, f.smearFrom, f.sword, f.smearAlpha);
        Limb(g, fSho, fElb, hand, 13);
        DrawPiece(g, swordPiece, P(GripX, GripY), hand, f.sword - IdleSwordAng);
        g.Restore(s);
    }

    public static string RunAttack(string idleSheet, string outPath, int kind)
    {
        if (headPiece == null) LoadIdle(idleSheet);
        AF[] fr = kind == 0 ? OverheadCut() : RisingCut();
        using (Bitmap bmp = new Bitmap(AW * fr.Length, AH, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            for (int i = 0; i < fr.Length; i++)
            {
                GraphicsState s = g.Save();
                g.TranslateTransform(i * AW + AOX, AOY);
                g.SetClip(new Rectangle(-(int)AOX, -(int)AOY, AW, AH));
                DrawAttackFrame(g, fr[i]);
                g.Restore(s);
            }
            bmp.Save(outPath, ImageFormat.Png);
        }
        return outPath;
    }

    public static string Run(string idleSheet, string outPath, Style st)
    {
        if (headPiece == null) LoadIdle(idleSheet);
        using (Bitmap bmp = new Bitmap(W * st.Frames, H, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            for (int i = 0; i < st.Frames; i++)
            {
                GraphicsState s = g.Save();
                g.TranslateTransform(i * W, 0);
                g.SetClip(new Rectangle(0, 0, W, H));
                DrawFrame(g, st, i);
                g.Restore(s);
            }
            bmp.Save(outPath, ImageFormat.Png);
        }
        return outPath;
    }
}
