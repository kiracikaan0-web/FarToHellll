// FarToHell - Ana karakterin (iskelet) kamp atesinde dinlenme animasyonu.
// Karakteri SkeletonIdle.png'nin stilinde (acik mavi kemik, mavi-gri kalin kontur, iri kafatasi, kirmizi atki,
// altin kavisli kilic) parcalardan yeniden cizer. Tuval 840x680, ayak noktasi idle ile ayni (620, 659).
//
// Sheet (Assets/Sprites/SkeletonRest/SkeletonRest_Sheet.png), 8 sutun x 2 satir:
//   1. satir: Oturma (8 kare)  - kilici one dogru indirip ucunu yere saplar, diz cokup oturur
//   2. satir: Dinlenme (6 kare, dongu) - diz ustunde, kilica dayanmis, nefes alir, atki salinir
//   Kalkma = Oturma'nin tersi (Unity'de ayni kareler ters sirayla)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class RestPoseArt
{
    public const int W = 840, H = 680, Cols = 8;
    public const int SitFrames = 8, RestFrames = 6;
    const float Ground = 660f;

    static readonly Color Outline = Color.FromArgb(103, 141, 173);
    static readonly Color Bone = Color.FromArgb(194, 227, 255);
    static readonly Color BoneShade = Color.FromArgb(163, 210, 250);
    static readonly Color Red = Color.FromArgb(215, 45, 45);
    static readonly Color RedDark = Color.FromArgb(150, 30, 32);
    static readonly Color RedOutline = Color.FromArgb(120, 28, 31);
    static readonly Color Gold = Color.FromArgb(214, 164, 38);
    static readonly Color GoldDark = Color.FromArgb(110, 84, 28);
    static readonly Color Steel = Color.FromArgb(120, 130, 136);
    static readonly Color SteelDark = Color.FromArgb(62, 70, 75);
    static readonly Color Handle = Color.FromArgb(126, 52, 38);
    const float OW = 10f;   // kafatasi kontur kalinligi
    const float LOW = 6.5f; // uzuv/kaburga kontur kalinligi (idle'daki ince kemikler gibi)

    // ---------------- Poz ----------------
    class Pose
    {
        public PointF skull; public float skullRot;
        public PointF neck, chest; public float chestRot;
        public PointF pelvis;
        public PointF fHip, fKnee, fAnkle;   // on bacak (baktigi yon, sol)
        public PointF bHip, bKnee, bAnkle;   // arka bacak
        public PointF fSho, fElb, fHand;     // on kol (kilici tutan)
        public PointF bSho, bElb, bHand;     // arka kol
        public float swordAng;               // kabzadan bicak ucuna yon (derece, y asagi)
        public float scarfSway;

        public Pose Copy() { return (Pose)MemberwiseClone(); }
    }

    static PointF P(float x, float y) { return new PointF(x, y); }

    static Pose Stand()
    {
        Pose p = new Pose();
        // idle (SkeletonIdle_Nefes_Sheet 1. kare) uzerinden olculmus eklem noktalari
        p.skull = P(HeadX, HeadY); p.skullRot = 0;
        p.neck = P(612, 432); p.chest = P(600, 472); p.chestRot = 0;
        p.pelvis = P(620, 535);
        p.fHip = P(597, 547); p.fKnee = P(562, 595); p.fAnkle = P(545, 636);
        p.bHip = P(678, 542); p.bKnee = P(668, 612); p.bAnkle = P(675, 636);
        p.fSho = P(545, 442); p.fElb = P(502, 470); p.fHand = P(GripX, GripY);
        p.bSho = P(692, 405); p.bElb = P(730, 465); p.bHand = P(750, 512);
        p.swordAng = IdleSwordAng;
        return p;
    }

    static Pose Lower()   // yarim cokme, kilic one (yatay)
    {
        Pose p = new Pose();
        p.skull = P(594, 302); p.skullRot = -4;
        p.neck = P(610, 443); p.chest = P(603, 485); p.chestRot = -3;
        p.pelvis = P(628, 562);
        p.fHip = P(605, 572); p.fKnee = P(558, 606); p.fAnkle = P(545, 642);
        p.bHip = P(670, 572); p.bKnee = P(688, 614); p.bAnkle = P(700, 642);
        p.fSho = P(548, 458); p.fElb = P(500, 474); p.fHand = P(470, 450);
        p.bSho = P(675, 428); p.bElb = P(712, 482); p.bHand = P(735, 536);
        p.swordAng = -204;
        return p;
    }

    static Pose Plant()   // kilic yere saplaniyor, arka diz inmek uzere
    {
        Pose p = new Pose();
        p.skull = P(586, 329); p.skullRot = -8;
        p.neck = P(604, 470); p.chest = P(595, 508); p.chestRot = -6;
        p.pelvis = P(618, 578);
        p.fHip = P(600, 588); p.fKnee = P(535, 590); p.fAnkle = P(535, 642);
        p.bHip = P(640, 588); p.bKnee = P(668, 630); p.bAnkle = P(735, 646);
        p.fSho = P(550, 476); p.fElb = P(476, 500); p.fHand = P(400, 462);
        p.bSho = P(650, 466); p.bElb = P(680, 526); p.bHand = P(690, 576);
        p.swordAng = -259;
        return p;
    }

    static Pose Kneel()   // diz ustunde, tek el kilicin kabzasinda, diger kol dizde
    {
        Pose p = new Pose();
        p.skull = P(594, 352); p.skullRot = -10;
        p.neck = P(598, 488); p.chest = P(590, 523); p.chestRot = -8;
        p.pelvis = P(612, 592);
        p.fHip = P(596, 602); p.fKnee = P(525, 588); p.fAnkle = P(530, 642);
        p.bHip = P(632, 600); p.bKnee = P(662, 640); p.bAnkle = P(748, 646);
        // kabza yuzun onunde degil, govdenin onunde ve asagida: el yuzu kapatmasin
        p.fSho = P(548, 492); p.fElb = P(462, 514); p.fHand = P(380, 470);
        p.bSho = P(640, 480); p.bElb = P(602, 548); p.bHand = P(548, 568);
        p.swordAng = -284;
        return p;
    }

    static PointF L(PointF a, PointF b, float t) { return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }
    static float L(float a, float b, float t) { return a + (b - a) * t; }

    static Pose Lerp(Pose a, Pose b, float t)
    {
        Pose p = new Pose();
        p.skull = L(a.skull, b.skull, t); p.skullRot = L(a.skullRot, b.skullRot, t);
        p.neck = L(a.neck, b.neck, t); p.chest = L(a.chest, b.chest, t); p.chestRot = L(a.chestRot, b.chestRot, t);
        p.pelvis = L(a.pelvis, b.pelvis, t);
        p.fHip = L(a.fHip, b.fHip, t); p.fKnee = L(a.fKnee, b.fKnee, t); p.fAnkle = L(a.fAnkle, b.fAnkle, t);
        p.bHip = L(a.bHip, b.bHip, t); p.bKnee = L(a.bKnee, b.bKnee, t); p.bAnkle = L(a.bAnkle, b.bAnkle, t);
        p.fSho = L(a.fSho, b.fSho, t); p.fElb = L(a.fElb, b.fElb, t); p.fHand = L(a.fHand, b.fHand, t);
        p.bSho = L(a.bSho, b.bSho, t); p.bElb = L(a.bElb, b.bElb, t); p.bHand = L(a.bHand, b.bHand, t);
        p.swordAng = L(a.swordAng, b.swordAng, t);
        p.scarfSway = L(a.scarfSway, b.scarfSway, t);
        return p;
    }

    static float Smooth(float x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

    // t: 0 = ayakta, 1 = diz cokmus
    static Pose SitPose(float t)
    {
        Pose[] keys = { Stand(), Lower(), Plant(), Kneel() };
        float[] at = { 0f, 0.4f, 0.7f, 1f };
        for (int i = 0; i < keys.Length - 1; i++)
            if (t <= at[i + 1])
            {
                Pose p = Lerp(keys[i], keys[i + 1], Smooth((t - at[i]) / (at[i + 1] - at[i])));
                p.scarfSway = (float)Math.Sin(t * Math.PI) * 14f;   // inerken atki savrulur
                return p;
            }
        return Kneel();
    }

    static Pose RestPose(int i)
    {
        Pose p = Kneel();
        float s = (float)Math.Sin(2 * Math.PI * i / RestFrames);
        PointF up = P(0, -3.5f * s);
        p.chest = Add(p.chest, up); p.neck = Add(p.neck, up);
        p.skull = Add(p.skull, P(0, -4.5f * s)); p.skullRot += 1.2f * s;
        p.fSho = Add(p.fSho, up); p.bSho = Add(p.bSho, up);
        p.bElb = Add(p.bElb, P(0, -1.5f * s));
        p.scarfSway = 6f * (float)Math.Sin(2 * Math.PI * i / RestFrames + 1.2);
        return p;
    }

    static PointF Add(PointF a, PointF b) { return new PointF(a.X + b.X, a.Y + b.Y); }

    // ---------------- Cizim yardimcilari ----------------
    static Pen RoundPen(Color c, float w)
    {
        Pen p = new Pen(c, w);
        p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
        return p;
    }

    static void Shape(Graphics g, GraphicsPath path, Color fill, Color outline, float ow)
    {
        using (Pen p = RoundPen(outline, ow * 2)) g.DrawPath(p, path);
        using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
    }

    static void Limb(Graphics g, PointF a, PointF b, PointF c, float w)
    {
        using (Pen o = RoundPen(Outline, w + LOW * 2)) g.DrawLines(o, new[] { a, b, c });
        using (Pen f = RoundPen(Bone, w)) g.DrawLines(f, new[] { a, b, c });
        Knob(g, b, w * 0.95f);
    }

    static void Knob(Graphics g, PointF c, float r)
    {
        using (GraphicsPath p = new GraphicsPath()) { p.AddEllipse(c.X - r, c.Y - r, r * 2, r * 2); Shape(g, p, Bone, Outline, LOW); }
    }

    static GraphicsPath Rounded(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void Foot(Graphics g, PointF ankle, int dir)
    {
        // yere basan ayak: topuk bilekte, parmak ucu dir yonunde
        // idle'daki gibi kucuk, burnu yuvarlak kemik ayak
        float toe = dir < 0 ? ankle.X - 52 : ankle.X + 52, heel = dir < 0 ? ankle.X + 12 : ankle.X - 12;
        float top = Ground - 22, bot = Ground - 4;
        PointF[] pts = { P(heel, top), P(ankle.X + (toe - ankle.X) * 0.35f, top), P(toe, bot - 6), P(toe, bot), P(heel, bot) };
        using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(pts); Shape(g, p, Bone, Outline, LOW); }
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

    // ---------------- Govde parcalari ----------------
    static void Pelvis(Graphics g, PointF c)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform(c.X, c.Y);
        using (GraphicsPath p = Rounded(new RectangleF(-40, -20, 80, 38), 16)) Shape(g, p, Bone, Outline, LOW);
        using (SolidBrush b = new SolidBrush(Outline)) { g.FillEllipse(b, -20, -5, 14, 12); g.FillEllipse(b, 4, -5, 14, 12); }
        g.Restore(s);
    }

    static void Ribcage(Graphics g, PointF c, float rot, PointF pelvis)
    {
        // omurga: gogusten lekene
        using (Pen o = RoundPen(Outline, 14 + LOW * 2)) g.DrawLine(o, c, pelvis);
        using (Pen f = RoundPen(Bone, 14)) g.DrawLine(f, c, pelvis);
        GraphicsState s = g.Save();
        g.TranslateTransform(c.X, c.Y); g.RotateTransform(rot);
        float[] ys = { -26, -4, 18 };
        float[] ws = { 104, 94, 78 };
        for (int i = 0; i < ys.Length; i++)
            using (GraphicsPath p = Rounded(new RectangleF(-ws[i] / 2, ys[i], ws[i], 15), 7)) Shape(g, p, Bone, Outline, LOW);
        using (SolidBrush b = new SolidBrush(Bone)) g.FillRectangle(b, -7, -30, 14, 66);
        using (Pen p = RoundPen(Outline, 4)) { g.DrawLine(p, -7, -26, -7, 34); g.DrawLine(p, 7, -26, 7, 34); }
        g.Restore(s);
    }

    static void Scarf(Graphics g, PointF neck, float sway)
    {
        // boyun bandi + arkaya sarkan uc
        PointF[] band = { P(neck.X - 46, neck.Y - 8), P(neck.X + 62, neck.Y - 34), P(neck.X + 78, neck.Y - 8), P(neck.X - 30, neck.Y + 18) };
        PointF[] tail = {
            P(neck.X + 34, neck.Y - 6), P(neck.X + 66, neck.Y - 14),
            P(neck.X + 82 + sway, neck.Y + 56), P(neck.X + 86 + sway * 1.4f, neck.Y + 92),
            P(neck.X + 56 + sway, neck.Y + 70)
        };
        using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(tail); Shape(g, p, Red, RedOutline, 5); }
        using (Pen d = RoundPen(RedDark, 9)) g.DrawLine(d, tail[1].X - 6, tail[1].Y + 10, tail[3].X - 8, tail[3].Y - 14);
        using (GraphicsPath p = new GraphicsPath()) { p.AddPolygon(band); Shape(g, p, Red, RedOutline, 5); }
        using (Pen hi = RoundPen(Color.FromArgb(235, 80, 80), 7)) g.DrawLine(hi, band[0].X + 18, band[0].Y + 2, band[1].X - 18, band[1].Y + 8);
    }

    static void Skull(Graphics g, PointF c, float rot)
    {
        GraphicsState s = g.Save();
        g.TranslateTransform(c.X, c.Y); g.RotateTransform(rot);
        using (GraphicsPath head = new GraphicsPath())
        using (GraphicsPath jaw = Rounded(new RectangleF(-114, 30, 132, 116), 34))
        {
            head.AddEllipse(-142, -134, 284, 270);
            // once ikisinin konturu, sonra dolgu: tek parca gorunur
            using (Pen o = RoundPen(Outline, OW * 2)) { g.DrawPath(o, head); g.DrawPath(o, jaw); }
            using (SolidBrush b = new SolidBrush(BoneShade)) { g.FillPath(b, head); g.FillPath(b, jaw); }
            // acik ana yuz (sag-alt golge kalir)
            using (GraphicsPath light = new GraphicsPath())
            {
                light.AddEllipse(-136, -128, 256, 248);
                GraphicsState s2 = g.Save();
                g.SetClip(head); g.SetClip(jaw, CombineMode.Union);
                using (SolidBrush b = new SolidBrush(Bone)) { g.FillPath(b, light); g.FillRectangle(b, -104, 40, 96, 80); }
                g.Restore(s2);
            }
        }
        using (SolidBrush e = new SolidBrush(Outline))
        {
            g.FillEllipse(e, -96 - 25, 35 - 37, 50, 74);
            g.FillEllipse(e, -13 - 35, 37 - 40, 70, 80);
            g.FillPolygon(e, new[] { P(-66, 90), P(-50, 90), P(-58, 72) });
        }
        using (Pen n = RoundPen(Outline, 10)) g.DrawPolygon(n, new[] { P(-66, 88), P(-50, 88), P(-58, 74) });
        g.Restore(s);
    }

    // ---------------- Kilic ----------------
    static PointF D(float ang) { double r = ang * Math.PI / 180; return P((float)Math.Cos(r), (float)Math.Sin(r)); }

    static void Sword(Graphics g, PointF grip, float ang, bool drawHandleOnly)
    {
        PointF d = D(ang), n = P(-d.Y, d.X);
        PointF guard = P(grip.X + d.X * 44, grip.Y + d.Y * 44);
        PointF pommel = P(grip.X - d.X * 58, grip.Y - d.Y * 58);
        if (!drawHandleOnly)
        {
            // bicak: kavisli pala, ucta centik; yerin altinda kalan kismi kirpilir (saplanmis gorunur)
            const float len = 400f;
            const int seg = 24;
            PointF[] top = new PointF[seg + 1], bot = new PointF[seg + 1], mid = new PointF[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float s = (float)i / seg;
                float curve = 55f * (float)Math.Sin(Math.PI * s * 0.9);
                float w = s < 0.8f ? 30f + 30f * s : (30f + 30f * 0.8f) * (1 - (s - 0.8f) / 0.2f);
                // sirtta iki dis (idle'daki centikli uc)
                if ((s > 0.83f && s < 0.88f) || (s > 0.91f && s < 0.95f)) w *= 0.55f;
                PointF cpt = P(guard.X + d.X * len * s + n.X * curve, guard.Y + d.Y * len * s + n.Y * curve);
                top[i] = P(cpt.X + n.X * w, cpt.Y + n.Y * w);
                bot[i] = P(cpt.X - n.X * w * 0.7f, cpt.Y - n.Y * w * 0.7f);
                mid[i] = P(cpt.X + n.X * w * 0.15f, cpt.Y + n.Y * w * 0.15f);
            }
            using (GraphicsPath blade = new GraphicsPath())
            {
                blade.AddLines(top);
                PointF[] rb = (PointF[])bot.Clone(); Array.Reverse(rb);
                blade.AddLines(rb);
                blade.CloseFigure();
                GraphicsState s = g.Save();
                g.SetClip(new RectangleF(0, 0, W, Ground + 2));
                Shape(g, blade, Steel, SteelDark, 6);
                // altin ic serit
                using (GraphicsPath stripe = new GraphicsPath())
                {
                    PointF[] a = new PointF[seg - 3], b = new PointF[seg - 3];
                    for (int i = 0; i < seg - 3; i++)
                    {
                        a[i] = L(mid[i], top[i], 0.72f);
                        b[i] = L(mid[i], bot[i], 0.55f);
                    }
                    stripe.AddLines(a); Array.Reverse(b); stripe.AddLines(b); stripe.CloseFigure();
                    using (LinearGradientBrush gb = new LinearGradientBrush(guard, P(guard.X + d.X * len, guard.Y + d.Y * len),
                        Color.FromArgb(196, 138, 22), Color.FromArgb(250, 222, 70)))
                        g.FillPath(gb, stripe);
                }
                g.Restore(s);
                // saplandigi yerde toprak catlagi
                if (guard.Y + d.Y * len > Ground + 10)
                {
                    float t = (Ground - guard.Y) / (d.Y * len);
                    if (t > 0 && t < 1)
                    {
                        float gx = guard.X + d.X * len * t + n.X * 46f * (float)Math.Sin(Math.PI * t * 0.9);
                        using (Pen p = RoundPen(Color.FromArgb(70, 40, 30), 5)) { g.DrawLine(p, gx - 40, Ground + 1, gx + 30, Ground + 1); }
                        using (SolidBrush b = new SolidBrush(Color.FromArgb(90, 55, 40)))
                        { g.FillEllipse(b, gx - 46, Ground - 6, 12, 9); g.FillEllipse(b, gx + 26, Ground - 5, 10, 8); }
                    }
                }
            }
        }
        // sap + siper + topuz
        using (Pen o = RoundPen(GoldDark, 34)) g.DrawLine(o, pommel, guard);
        using (Pen f = RoundPen(Handle, 20)) g.DrawLine(f, pommel, guard);
        PointF g1 = P(guard.X + n.X * 40, guard.Y + n.Y * 40), g2 = P(guard.X - n.X * 40, guard.Y - n.Y * 40);
        using (Pen o = RoundPen(GoldDark, 34)) g.DrawLine(o, g1, g2);
        using (Pen f = RoundPen(Gold, 20)) g.DrawLine(f, g1, g2);
        // topuz: siperden kisa, ona paralel altin blok
        PointF p1 = P(pommel.X + n.X * 22, pommel.Y + n.Y * 22), p2 = P(pommel.X - n.X * 22, pommel.Y - n.Y * 22);
        using (Pen o = RoundPen(GoldDark, 34)) g.DrawLine(o, p1, p2);
        using (Pen f = RoundPen(Gold, 20)) g.DrawLine(f, p1, p2);
    }

    // ---------------- Idle'dan kesilen parcalar ----------------
    // Kafatasi+atki ve kilic+on yumruk dogrudan idle'nin 1. karesinden kesilir: oturma, karakterin kendi
    // duruşu/yuzu/kilici ile baslar ve biter (ayri cizilmis bir kafa/kilic gorunmez).
    const float HeadX = 598, HeadY = 282;           // kafatasi merkezi (idle)
    const float GripX = 487, GripY = 525;           // on yumruk / kabza (idle)
    const float IdleSwordAng = -153;                // idle'da sap dogrultusu (topuzdan siperlige)
    static Bitmap idleFrame, headPiece, swordPiece;

    static bool Blueish(Color c) { return c.B - c.R >= 25; }
    static bool Reddish(Color c) { return c.R - c.G >= 45 && c.R - c.B >= 35; }

    static void LoadIdle(string idleSheet)
    {
        using (Bitmap sheet = new Bitmap(idleSheet))
        {
            idleFrame = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(idleFrame))
                g.DrawImage(sheet, new Rectangle(0, 0, W, H), new Rectangle(0, 0, W, H), GraphicsUnit.Pixel);
        }
        headPiece = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        swordPiece = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = idleFrame.GetPixel(x, y);
                if (c.A == 0) continue;
                // kafa: kafatasi elipsi + cene, ustune atki (kirmizi); arka omuz ve boyun kemikleri haric
                float ex = (x - 598f) / 150f, ey = (y - 282f) / 146f;
                bool inSkull = ex * ex + ey * ey <= 1f || (x >= 478 && x <= 640 && y >= 330 && y <= 436);
                bool scarf = Reddish(c) && x > 555 && x < 712 && y > 365 && y < 515;
                if (scarf || (inSkull && !(x > 675 && y > 380 && Blueish(c)) && !(y > 436)))
                { headPiece.SetPixel(x, y, c); continue; }
                // kilic: mavi olmayan (celik/altin/sap) pikseller + kabzayi tutan yumruk
                float dx = x - GripX, dy = y - GripY;
                bool fist = dx * dx + dy * dy <= 34 * 34;
                bool blade = x < 470 && y > 120 && y < 600;
                bool hilt = x >= 470 && x < 575 && y > 470 && y < 600 && !Blueish(c) && !(Reddish(c) && x >= 560);
                if (blade || hilt || fist)
                    swordPiece.SetPixel(x, y, c);
            }
    }

    static void DrawPiece(Graphics g, Bitmap piece, PointF anchorSrc, PointF anchorDst, float rot, bool clipGround)
    {
        GraphicsState s = g.Save();
        if (clipGround) g.SetClip(new RectangleF(0, 0, W, Ground + 2), CombineMode.Intersect);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TranslateTransform(anchorDst.X, anchorDst.Y); g.RotateTransform(rot); g.TranslateTransform(-anchorSrc.X, -anchorSrc.Y);
        g.DrawImage(piece, 0, 0, W, H);
        g.Restore(s);
    }

    // ---------------- Tum karakter ----------------
    static void DrawPose(Graphics g, Pose p)
    {
        if (idleFrame != null) { DrawPoseIdleParts(g, p); return; }
        // arka kol (govdenin arkasinda)
        Limb(g, p.bSho, p.bElb, p.bHand, 13);
        Fist(g, p.bHand, (float)(Math.Atan2(p.bHand.Y - p.bElb.Y, p.bHand.X - p.bElb.X) * 180 / Math.PI) - 90);
        // arka bacak
        Limb(g, p.bHip, p.bKnee, p.bAnkle, 15);
        Foot(g, p.bAnkle, 1);
        Pelvis(g, p.pelvis);
        // on bacak
        Limb(g, p.fHip, p.fKnee, p.fAnkle, 15);
        Foot(g, p.fAnkle, -1);
        Ribcage(g, p.chest, p.chestRot, p.pelvis);
        Scarf(g, p.neck, p.scarfSway);
        Skull(g, p.skull, p.skullRot);
        // kilic, sonra kilici tutan on kol
        Sword(g, p.fHand, p.swordAng, false);
        Limb(g, p.fSho, p.fElb, p.fHand, 13);
        Fist(g, p.fHand, p.swordAng + 90);
    }

    static void DrawPoseIdleParts(Graphics g, Pose p)
    {
        Limb(g, p.bSho, p.bElb, p.bHand, 13);
        Fist(g, p.bHand, (float)(Math.Atan2(p.bHand.Y - p.bElb.Y, p.bHand.X - p.bElb.X) * 180 / Math.PI) - 90);
        Limb(g, p.bHip, p.bKnee, p.bAnkle, 15);
        Foot(g, p.bAnkle, 1);
        Pelvis(g, p.pelvis);
        Limb(g, p.fHip, p.fKnee, p.fAnkle, 15);
        Foot(g, p.fAnkle, -1);
        Ribcage(g, p.chest, p.chestRot, p.pelvis);
        DrawPiece(g, headPiece, P(HeadX, HeadY), p.skull, p.skullRot, false);
        Limb(g, p.fSho, p.fElb, p.fHand, 13);
        DrawPiece(g, swordPiece, P(GripX, GripY), p.fHand, p.swordAng - IdleSwordAng, true);
    }

    // ---------------- OLUM ANIMASYONU: kemikler teker teker dokulur, en son kafatasi duser ----------------
    // Her kemik AYRI ve TAM bir parca: ust kol, on kol, yumruk, her kaburga, omurga, lekene, uyluk, incik, ayak.
    // Kemikler karakterin stilinde (acik mavi dolgu, mavi-gri kontur, iki ucu topuzlu) cizilir; kesik kenar yoktur.
    // Kafatasi+atki ve kilic (kabzayi tutan yumrukla) karakterin kendi cizimindan TAM sekliyle kesilir
    // (kafatasi icinden doldurulup konturuyla birlikte alinir; alttaki kemiklerden parca tasimaz).
    // Her parca sirayla yercekimiyle duser, bir kez seker, yere yatar. Kafatasi havada asili kalir, en son duser ve yuvarlanir.
    // Sheet: Assets/Sprites/SkeletonDeath/SkeletonDeath_Sheet.png, 8 sutun, 15 fps, son kare beklenir.
    public const int DeathFps = 15, DeathFrames = 38, DeathCols = 8;
    const float Gravity = 3200f;   // px/sn^2

    class Part
    {
        public Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        public PointF anchor;                 // parcanin ayaktaki merkezi
        public float delay, restY, finalRot, vx, rotTime = 0.35f, bounce = 16f, roll, rollRot;
        public bool hovers;                   // kafatasi: dusene kadar havada titrer
    }

    static Random deathRng = new Random(1666);
    static float Rnd(float a, float b) { return a + (float)deathRng.NextDouble() * (b - a); }

    static Part NewPart(Action<Graphics> draw)
    {
        Part p = new Part();
        using (Graphics g = Graphics.FromImage(p.bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            draw(g);
        }
        return p;
    }

    // Iki ucu topuzlu tek kemik (karakterin uzuv stili): once tum kontur, sonra dolgu -> tek parca gorunur
    static void DrawBone(Graphics g, PointF a, PointF b, float w)
    {
        float r = w * 0.85f;
        using (Pen o = RoundPen(Outline, w + LOW * 2)) g.DrawLine(o, a, b);
        using (SolidBrush ob = new SolidBrush(Outline))
        {
            g.FillEllipse(ob, a.X - r - LOW, a.Y - r - LOW, (r + LOW) * 2, (r + LOW) * 2);
            g.FillEllipse(ob, b.X - r - LOW, b.Y - r - LOW, (r + LOW) * 2, (r + LOW) * 2);
        }
        using (Pen f = RoundPen(Bone, w)) g.DrawLine(f, a, b);
        using (SolidBrush fb = new SolidBrush(Bone))
        {
            g.FillEllipse(fb, a.X - r, a.Y - r, r * 2, r * 2);
            g.FillEllipse(fb, b.X - r, b.Y - r, r * 2, r * 2);
        }
        // hafif golge serit (idle'daki gibi)
        using (Pen sh = RoundPen(BoneShade, Math.Max(2f, w * 0.28f)))
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len > 1)
            {
                float nx = -dy / len * w * 0.22f, ny = dx / len * w * 0.22f;
                g.DrawLine(sh, a.X + dx * 0.2f + nx, a.Y + dy * 0.2f + ny, a.X + dx * 0.8f + nx, a.Y + dy * 0.8f + ny);
            }
        }
    }

    static PointF Mid(PointF a, PointF b) { return P((a.X + b.X) / 2, (a.Y + b.Y) / 2); }

    /// <summary>Uzun kemigi yere yatirmak icin gereken donme (en yakin yatay yon) + biraz egiklik.</summary>
    static float FlatRot(PointF a, PointF b)
    {
        float ang = (float)(Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI);
        float r = -ang;
        while (r > 90) r -= 180;
        while (r <= -90) r += 180;
        return r + Rnd(-7, 7);
    }

    static Part BonePart(PointF a, PointF b, float w, float delay)
    {
        Part p = NewPart(g => DrawBone(g, a, b, w));
        p.anchor = Mid(a, b);
        p.delay = delay;
        p.finalRot = FlatRot(a, b);
        p.restY = Ground - (w * 0.85f + LOW) + 1;
        p.vx = (p.anchor.X - 612) * 0.45f + Rnd(-25, 25);
        return p;
    }

    // Idle'da cenenin acik renkli icinin en alt satiri (altinda ~11 px kontur, onun altinda kol/kaburga kemikleri)
    const int JawBottom = 428;

    /// <summary>Kafatasi+atki: icinden doldurulup konturuyla birlikte kesilir (alttaki kemiklerden parca almaz).</summary>
    static Bitmap CleanHead()
    {
        bool[,] inside = new bool[W, H];
        // 1) kafatasinin acik renkli icini merkezden doldur (kontur ve goz cukurlari durdurur)
        var st = new System.Collections.Generic.Stack<Point>();
        st.Push(new Point((int)HeadX, (int)HeadY - 60));
        while (st.Count > 0)
        {
            Point q = st.Pop();
            if (q.X < 0 || q.Y < 0 || q.X >= W || q.Y >= H || inside[q.X, q.Y]) continue;
            Color c = idleFrame.GetPixel(q.X, q.Y);
            if (c.A < 200 || c.R < 140) continue;   // kontur / goz / bos
            if (q.Y > JawBottom) continue;           // cenenin ici en fazla buraya kadar (alttaki kemiklere tasmasin)
            inside[q.X, q.Y] = true;
            st.Push(new Point(q.X + 1, q.Y)); st.Push(new Point(q.X - 1, q.Y));
            st.Push(new Point(q.X, q.Y + 1)); st.Push(new Point(q.X, q.Y - 1));
        }
        // 2) satir satir doldur (gozler, burun icerde kalsin)
        bool[,] head = new bool[W, H];
        for (int y = 0; y < H; y++)
        {
            int a = -1, b = -1;
            for (int x = 0; x < W; x++) if (inside[x, y]) { if (a < 0) a = x; b = x; }
            if (a >= 0) for (int x = a; x <= b; x++) head[x, y] = true;
        }
        // 3) konturu ekle: icin 12 px yakinindaki dolu pikseller (kontur ~11 px)
        Bitmap o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        const int R = 12;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = idleFrame.GetPixel(x, y);
                if (c.A == 0) continue;
                bool take = head[x, y];
                if (!take)
                    for (int dy = -R; dy <= R && !take; dy += 2)
                        for (int dx = -R; dx <= R; dx += 2)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (dx * dx + dy * dy > R * R || xx < 0 || yy < 0 || xx >= W || yy >= H) continue;
                            if (head[xx, yy]) { take = true; break; }
                        }
                // atki (kirmizi) da kafayla gider
                if (!take && Reddish(c) && x > 555 && x < 712 && y > 365 && y < 515) take = true;
                if (take && !(y > JawBottom && !Reddish(c) && !head[x, y] && c.R > 140)) o.SetPixel(x, y, c);
            }
        Reoutline(o, 9);
        return o;
    }

    /// <summary>
    /// Kesik kenarlari kapatir: parcanin kenarina (disariya) bu kadar yakin olan acik renkli (kemik dolgusu) piksellere
    /// kontur rengi verir. Boylece kesilen yerde de karakterin kalin mavi-gri konturu olur.
    /// </summary>
    static void Reoutline(Bitmap b, int thick)
    {
        int w = b.Width, h = b.Height;
        bool[,] a = new bool[w, h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) a[x, y] = b.GetPixel(x, y).A > 40;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!a[x, y]) continue;
                Color c = b.GetPixel(x, y);
                if (c.R < 140 || Reddish(c)) continue;   // zaten kontur / goz / atki
                bool edge = false;
                for (int dy = -thick; dy <= thick && !edge; dy++)
                    for (int dx = -thick; dx <= thick; dx++)
                    {
                        if (dx * dx + dy * dy > thick * thick) continue;
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= w || yy >= h || !a[xx, yy]) { edge = true; break; }
                    }
                if (edge) b.SetPixel(x, y, Outline);
            }
    }

    /// <summary>Kilic + onu tutan yumruk (karakterin cizimi): mavi olmayan kilic pikselleri + yumruk cemberi.</summary>
    static Bitmap CleanSword()
    {
        Bitmap o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = idleFrame.GetPixel(x, y);
                if (c.A == 0) continue;
                float dx = x - GripX, dy = y - GripY;
                bool fist = dx * dx + dy * dy <= 36 * 36;
                bool blade = x < 452 && y > 120 && y < 600;   // bu bolgede sadece kilic var: tum pikseller (celik parlamalari dahil)
                bool hilt = x >= 400 && x < 580 && y > 440 && y < 610 && !Blueish(c) && !Reddish(c);
                if (fist || blade || hilt) o.SetPixel(x, y, c);
            }
        return o;
    }

    static Part[] BuildParts()
    {
        Pose s = Stand();
        PointF grip = P(GripX, GripY);
        var list = new System.Collections.Generic.List<Part>();

        // --- arka taraf (govdenin arkasinda cizilir)
        Part bFist = NewPart(g => Fist(g, s.bHand, (float)(Math.Atan2(s.bHand.Y - s.bElb.Y, s.bHand.X - s.bElb.X) * 180 / Math.PI) - 90));
        bFist.anchor = s.bHand; bFist.delay = 0.2f; bFist.finalRot = 90 + Rnd(-10, 10); bFist.restY = Ground - 26; bFist.vx = 60;
        Part bFore = BonePart(s.bElb, s.bHand, 13, 0.27f);
        Part bUpper = BonePart(s.bSho, s.bElb, 13, 0.34f);
        Part bThigh = BonePart(s.bHip, s.bKnee, 15, 0.96f);
        Part bShin = BonePart(s.bKnee, s.bAnkle, 15, 1.04f);
        Part bFoot = NewPart(g => Foot(g, s.bAnkle, 1));
        bFoot.anchor = P(s.bAnkle.X + 20, Ground - 13); bFoot.delay = 1.08f; bFoot.finalRot = 10; bFoot.restY = Ground - 13; bFoot.vx = 30; bFoot.bounce = 8;

        // --- govde
        Part pelvis = NewPart(g => Pelvis(g, s.pelvis));
        pelvis.anchor = s.pelvis; pelvis.delay = 0.88f; pelvis.finalRot = Rnd(-14, -6); pelvis.restY = Ground - 26; pelvis.vx = 8;
        float[] ys = { -26, -4, 18 };
        float[] ws = { 104, 94, 78 };
        Part[] ribs = new Part[3];
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            ribs[i] = NewPart(g =>
            {
                GraphicsState gs = g.Save();
                g.TranslateTransform(s.chest.X, s.chest.Y);
                using (GraphicsPath p = Rounded(new RectangleF(-ws[k] / 2, ys[k], ws[k], 15), 7)) Shape(g, p, Bone, Outline, LOW);
                g.Restore(gs);
            });
            ribs[i].anchor = P(s.chest.X, s.chest.Y + ys[i] + 7.5f);
            ribs[i].delay = 0.55f + i * 0.07f;
            ribs[i].finalRot = Rnd(-12, 12);
            ribs[i].restY = Ground - 15;
            ribs[i].vx = Rnd(-50, 50);
        }
        Part spine = BonePart(P(s.chest.X, s.chest.Y - 30), P(s.pelvis.X - 4, s.pelvis.Y - 14), 13, 0.76f);

        // --- on bacak
        Part fThigh = BonePart(s.fHip, s.fKnee, 15, 0.92f);
        Part fShin = BonePart(s.fKnee, s.fAnkle, 15, 1.0f);
        Part fFoot = NewPart(g => Foot(g, s.fAnkle, -1));
        fFoot.anchor = P(s.fAnkle.X - 20, Ground - 13); fFoot.delay = 1.06f; fFoot.finalRot = -10; fFoot.restY = Ground - 13; fFoot.vx = -30; fFoot.bounce = 8;

        // --- on kol (yumruk kilicla birlikte)
        Part fUpper = BonePart(s.fSho, s.fElb, 13, 0.44f);
        Part fFore = BonePart(s.fElb, grip, 13, 0.37f);

        // --- kilic (yumrukla) ve kafatasi (karakterin cizimi)
        Part sword = new Part { bmp = CleanSword(), anchor = grip, delay = 0.08f, restY = Ground - 30, finalRot = -44, vx = 25, rotTime = 0.5f, bounce = 14 };
        Part head = new Part { bmp = CleanHead(), anchor = P(HeadX, HeadY), delay = 1.35f, restY = Ground - 150, finalRot = 18, vx = -30, bounce = 46, roll = -70, rollRot = -40, hovers = true };

        // cizim sirasi: arkadan one. Kafatasi en ustte (en son duser)
        list.AddRange(new[] { bUpper, bFore, bFist, bThigh, bShin, bFoot, pelvis, spine });
        list.AddRange(ribs);
        list.AddRange(new[] { fThigh, fShin, fFoot, fUpper, fFore, sword, head });
        return list.ToArray();
    }

    static void PartAt(Part p, float t, out PointF pos, out float rot)
    {
        pos = p.anchor; rot = 0;
        // vurulma ani: tum vucut kisa bir sarsilir
        float jolt = t < 0.15f ? (float)Math.Sin(t * 70) * 5f * (1 - t / 0.15f) : 0f;
        const float hover = 26f;
        if (t < p.delay)
        {
            pos = P(p.anchor.X + jolt, p.anchor.Y);
            if (p.hovers)
            {
                // kafatasi: destegi gittikce titreyip hafifce asagi suzulur (havada asili)
                float k = Smooth(t / p.delay);
                pos = P(p.anchor.X + jolt + (float)Math.Sin(t * 38) * 3f * k, p.anchor.Y + hover * k);
                rot = (float)Math.Sin(t * 23) * 2.5f * k;
            }
            return;
        }
        float u = t - p.delay;
        float startY = p.hovers ? p.anchor.Y + hover : p.anchor.Y;
        float h = Math.Max(1f, p.restY - startY);
        float tf = (float)Math.Sqrt(2 * h / Gravity);
        float rt = Math.Max(tf, p.rotTime);
        const float bt = 0.22f;
        float landX = p.anchor.X + p.vx * tf;
        if (u < tf)
        {
            pos = P(p.anchor.X + p.vx * u, startY + 0.5f * Gravity * u * u);
            rot = p.finalRot * Smooth(u / rt);
            return;
        }
        float u2 = u - tf;
        if (u2 < bt)
        {
            pos = P(landX + p.vx * 0.4f * u2, p.restY - p.bounce * (float)Math.Sin(Math.PI * u2 / bt));
            rot = p.finalRot * Smooth(u / rt) + (p.finalRot >= 0 ? 4 : -4) * (float)Math.Sin(Math.PI * u2 / bt);
            return;
        }
        float u3 = u2 - bt;
        float settleX = landX + p.vx * 0.4f * bt;
        float r = Smooth(u3 / 0.45f);   // yuvarlanma (sadece kafatasi)
        pos = P(settleX + p.roll * r, p.restY);
        rot = p.finalRot * Smooth(u / rt) + p.rollRot * r;
    }

    public static void RunDeath(string dir)
    {
        Directory.CreateDirectory(dir);
        string idleSheet = Path.GetFullPath(Path.Combine(dir, "..", "SkeletonIdle", "SkeletonIdle_Nefes_Sheet.png"));
        if (!File.Exists(idleSheet)) { Console.WriteLine("Idle sheet yok: " + idleSheet); return; }
        LoadIdle(idleSheet);
        Part[] parts = BuildParts();
        int rows = (DeathFrames + DeathCols - 1) / DeathCols;
        string path = Path.Combine(dir, "SkeletonDeath_Sheet.png");
        using (Bitmap bmp = new Bitmap(W * DeathCols, H * rows, PixelFormat.Format32bppArgb))
        using (Graphics g = Prep(bmp))
        {
            for (int i = 0; i < DeathFrames; i++)
            {
                float t = (float)i / DeathFps;
                GraphicsState s = g.Save();
                g.TranslateTransform((i % DeathCols) * W, (i / DeathCols) * H);
                g.SetClip(new Rectangle(0, 0, W, H));
                if (i == 0) g.DrawImage(idleFrame, 0, 0, W, H);   // idle'dan kusursuz baslasin
                else
                    foreach (Part p in parts)
                    {
                        PointF pos; float rot;
                        PartAt(p, t, out pos, out rot);
                        DrawPiece(g, p.bmp, p.anchor, pos, rot, true);
                    }
                g.Restore(s);
            }
            bmp.Save(path, ImageFormat.Png);
        }
        Console.WriteLine("Tamam: " + path + "  (" + DeathFrames + " kare, " + DeathFps + " fps, " + ((float)DeathFrames / DeathFps).ToString("0.00") + " sn)");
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
        string path = Path.Combine(dir, "SkeletonRest_Sheet.png");
        string idleSheet = Path.GetFullPath(Path.Combine(dir, "..", "SkeletonIdle", "SkeletonIdle_Nefes_Sheet.png"));
        if (File.Exists(idleSheet)) LoadIdle(idleSheet);
        using (Bitmap bmp = new Bitmap(W * Cols, H * 2, PixelFormat.Format32bppArgb))
        using (Graphics g = Prep(bmp))
        {
            for (int i = 0; i < SitFrames; i++)
            {
                GraphicsState s = g.Save();
                g.TranslateTransform(i * W, 0);
                g.SetClip(new Rectangle(0, 0, W, H));
                // 1. kare: idle'nin kendisi (oturma/kalkma idle'ya kusursuz baglansin)
                if (i == 0 && idleFrame != null) g.DrawImage(idleFrame, 0, 0, W, H);
                else DrawPose(g, SitPose((float)i / (SitFrames - 1)));
                g.Restore(s);
            }
            for (int i = 0; i < RestFrames; i++)
            {
                GraphicsState s = g.Save();
                g.TranslateTransform(i * W, H);
                g.SetClip(new Rectangle(0, 0, W, H));
                DrawPose(g, RestPose(i));
                g.Restore(s);
            }
            bmp.Save(path, ImageFormat.Png);
        }
        Console.WriteLine("Tamam: " + path);

        // Karsilastirma icin ayakta poz (idle ile yan yana bakmak icin)
        string cmp = Path.Combine(dir, "..", "..", "..", "Tools", "ArtGen", "_RestPose_Stand.png");
        using (Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb))
        using (Graphics g = Prep(bmp)) { DrawPose(g, Stand()); bmp.Save(Path.GetFullPath(cmp), ImageFormat.Png); }
    }
}
