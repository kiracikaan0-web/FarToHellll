// FarToHell - Karakter olum sesi (ozgun). ~2.8 sn:
//  - derin darbe: perdesi dusen alt-bas boom + boguk gurultu vurusu
//  - karanlik, uyumsuz alcak koro/bakir kumesi (D, Eb, A): yavas yukselir, sonra 2 yarim ses asagi "coker"
//  - uzun, boguk magara yankisi; sonda yumusak sonus
// Cikti: Assets/Resources/SFX/Feel/PlayerDeath.wav (GameFeel.PlaySound("PlayerDeath"))
using System;
using System.IO;

public static class DeathSound
{
    const int SR = 44100;
    const double LEN = 2.8;
    static int N;
    static double[] L, R, SL, SRv;
    static Random rng = new Random(13);

    static double Mtof(double m) { return 440.0 * Math.Pow(2.0, (m - 69.0) / 12.0); }
    static double Coef(double fc) { return 1 - Math.Exp(-2 * Math.PI * fc / SR); }
    static double Smooth(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }

    class BP
    {
        double b0, b2, a1, a2, x1, x2, y1, y2;
        public void Set(double f, double q)
        {
            double w = 2 * Math.PI * f / SR, al = Math.Sin(w) / (2 * q), a0 = 1 + al;
            b0 = al / a0; b2 = -al / a0; a1 = -2 * Math.Cos(w) / a0; a2 = (1 - al) / a0;
        }
        public double P(double x)
        {
            double y = b0 * x + b2 * x2 - a1 * y1 - a2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }

    static void Put(int i, double l, double r, double send)
    {
        if (i < 0 || i >= N) return;
        L[i] += l; R[i] += r; SL[i] += l * send; SRv[i] += r * send;
    }

    // Derin darbe
    static void Impact()
    {
        int n = (int)(1.6 * SR);
        double ph = 0, lp1 = 0, lp2 = 0, a = Coef(180);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SR;
            ph += 2 * Math.PI * (28 + 52 * Math.Exp(-t * 9)) / SR;
            double boom = Math.Sin(ph) * Math.Exp(-t * 2.6) * Smooth(t / 0.004);
            double nz = rng.NextDouble() * 2 - 1;
            lp1 += a * (nz - lp1); lp2 += a * (lp1 - lp2);
            double thump = lp2 * 9 * Math.Exp(-t * 14);
            double v = Math.Tanh((boom * 0.9 + thump) * 1.4) * 0.55;
            Put(i, v, v, 0.35);
        }
    }

    // Karanlik koro / bakir kumesi: detune testere + "oh" formantlari, perdesi asagi coker
    static void Choir(double midi, double amp, double pan, double delay)
    {
        int s0 = (int)(delay * SR), n = (int)((LEN - delay) * SR);
        double[] det = { -0.12, 0.0, 0.11 };
        for (int d = 0; d < det.Length; d++)
        {
            double ph = rng.NextDouble();
            BP f1 = new BP(), f2 = new BP(); f1.Set(420, 5); f2.Set(820, 6);
            double lp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR;
                // 0.35 sn'den sonra 2 yarim ses asagi kayar (coker)
                double fall = -2.0 * Smooth((t - 0.35) / 1.6);
                double vib = 0.06 * Math.Sin(2 * Math.PI * 4.2 * t + d);
                double f = Mtof(midi + det[d] + fall + vib);
                ph += f / SR; if (ph >= 1) ph -= 1;
                double x = 2 * ph - 1;
                double cut = Coef(1400 - 900 * Smooth(t / 2.2));
                lp += cut * (x - lp);
                double v = f1.P(lp) + 0.45 * f2.P(lp) + lp * 0.18;
                double env = Smooth(t / 0.18) * (t < 1.4 ? 1.0 : 1 - Smooth((t - 1.4) / (LEN - delay - 1.45)));
                double a = (pan + 1) * Math.PI / 4;
                Put(s0 + i, v * env * amp * Math.Cos(a), v * env * amp * Math.Sin(a), 0.6);
            }
        }
    }

    // Uzak, dusuk metal tinisi (darbe aninda)
    static void Toll()
    {
        double[] ratio = { 1, 1.51, 2.23, 2.74 };
        double[] am = { 1, .5, .3, .2 };
        double f0 = Mtof(38);
        int n = (int)(2.4 * SR);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / SR, l = 0, r = 0;
            for (int p = 0; p < ratio.Length; p++)
            {
                double g = am[p] * Math.Exp(-t * (0.9 + p * 0.5));
                l += g * Math.Sin(2 * Math.PI * (f0 * ratio[p] - 0.3) * t);
                r += g * Math.Sin(2 * Math.PI * (f0 * ratio[p] + 0.3) * t);
            }
            double e = Smooth(t / 0.01) * 0.12;
            Put(i, l * e, r * e, 0.7);
        }
    }

    static double[] Reverb(double[] input, int spread)
    {
        int[] cd = { 1557, 1617, 1491, 1422, 1277, 1356, 1188, 1116 };
        int[] ad = { 556, 441, 341, 225 };
        double fb = 0.88, damp = 0.45, g = 0.5;
        double[][] cb = new double[cd.Length][]; int[] ci = new int[cd.Length]; double[] cf = new double[cd.Length];
        for (int c = 0; c < cd.Length; c++) cb[c] = new double[cd[c] + spread];
        double[][] ab = new double[ad.Length][]; int[] ai = new int[ad.Length];
        for (int c = 0; c < ad.Length; c++) ab[c] = new double[ad[c] + spread];
        double[] o = new double[N];
        for (int i = 0; i < N; i++)
        {
            double x = input[i] * 0.1, s = 0;
            for (int c = 0; c < cd.Length; c++)
            {
                double y = cb[c][ci[c]];
                cf[c] = y * (1 - damp) + cf[c] * damp;
                cb[c][ci[c]] = x + cf[c] * fb;
                if (++ci[c] >= cb[c].Length) ci[c] = 0;
                s += y;
            }
            for (int c = 0; c < ad.Length; c++)
            {
                double bo = ab[c][ai[c]];
                double ov = -s + bo;
                ab[c][ai[c]] = s + bo * g;
                if (++ai[c] >= ab[c].Length) ai[c] = 0;
                s = ov;
            }
            o[i] = s;
        }
        return o;
    }

    // ---------------- ERKEK CIGLIGI (formant sentezi) ----------------
    // Ses telleri kaynagi (titresimli, puruzlu darbe dizisi) + agiz rezonanslari ("aaa" -> olurken "ooo"),
    // nefes gurultusu, girtlak hirilti (alt harmonik), hafif distorsiyon. Perde: hizla cigliga cikar, kirilip
    // asagi duser, sonda hiriltili inleme ile soner.
    const double ScreamLen = 2.6;

    // perde konturu (Hz)
    static double ScreamPitch(double t)
    {
        if (t < 0.07) return 150 + (245 - 150) * Smooth(t / 0.07);            // ani cikis
        if (t < 0.55) return 245 + 30 * Smooth((t - 0.07) / 0.48);            // ciglik tepeye
        if (t < 0.7) return 275 - 25 * Smooth((t - 0.55) / 0.15);             // kirilma
        if (t < 1.35) return 250 - 120 * Smooth((t - 0.7) / 0.65);            // asagi dusus
        return 130 - 55 * Smooth((t - 1.35) / 0.4);                           // hiriltili inleme (~75 Hz)
    }

    // genlik zarfi
    static double ScreamAmp(double t)
    {
        double a = Smooth(t / 0.04);
        if (t > 0.9) a *= 1 - 0.45 * Smooth((t - 0.9) / 0.5);
        if (t > 1.45) a *= 1 - Smooth((t - 1.45) / 0.45);
        return a;
    }

    public static void RunScream(string path)
    {
        N = (int)(ScreamLen * SR);
        L = new double[N]; R = new double[N]; SL = new double[N]; SRv = new double[N];

        // formantlar: "aa" (ciglik) -> "oh" (inleme)
        double[] fA = { 760, 1220, 2560, 3500, 4300 }, fO = { 520, 880, 2450, 3300, 4100 };
        double[] bw = { 100, 120, 160, 220, 280 };
        double[] gain = { 1.0, 0.62, 0.38, 0.2, 0.1 };
        BP[] res = new BP[5];
        for (int k = 0; k < 5; k++) res[k] = new BP();
        BP breath = new BP(); breath.Set(2400, 0.8);

        double phase = 0, cyclePitch = ScreamPitch(0), cycleAmp = 1, prevSrc = 0;
        int cycle = 0;
        double vibPh = 0;
        int nVoice = (int)(1.9 * SR);
        for (int i = 0; i < nVoice; i++)
        {
            double t = (double)i / SR;
            // her ses teli cevriminde titreme (jitter) ve genlik oynamasi (shimmer)
            vibPh += 2 * Math.PI * (5.5 + 2 * Math.Sin(t * 3)) / SR;
            double f = cyclePitch * (1 + 0.012 * Math.Sin(vibPh));
            phase += f / SR;
            if (phase >= 1)
            {
                phase -= 1; cycle++;
                double jitter = t > 1.35 ? 0.06 : 0.018;
                cyclePitch = ScreamPitch(t) * (1 + (rng.NextDouble() * 2 - 1) * jitter);
                cycleAmp = 1 + (rng.NextDouble() * 2 - 1) * (t > 1.35 ? 0.35 : 0.1);
                // girtlak hiriltisi: ciglik tepesinde ve sonda cift cevrimler zayif (alt harmonik)
                bool rough = (t > 0.15 && t < 0.75) || t > 1.2;
                if (rough && cycle % 2 == 1) cycleAmp *= 0.6;
            }
            // glottal darbe: acik faz yumusak tepe, kapanma keskin (parlak, sert ses)
            double p = phase;
            double src = p < 0.62 ? Math.Pow(Math.Sin(Math.PI * p / 0.62 * 0.5), 2) : Math.Max(0, 1 - (p - 0.62) / 0.06);
            double dsrc = (src - prevSrc) * 20;   // turev: daha cok ust harmonik (agizdan cikan ses)
            prevSrc = src;
            double glot = dsrc * cycleAmp;
            // nefes: ses teli cevrimiyle modulasyonlu gurultu
            double nz = breath.P(rng.NextDouble() * 2 - 1) * (0.35 + 0.65 * src) * (t < 0.08 || t > 1.3 ? 0.9 : 0.45);

            // formantlari zamana gore "aa" -> "oh"
            if ((i & 31) == 0)
            {
                double m = Smooth((t - 0.8) / 0.8);
                for (int k = 0; k < 5; k++)
                {
                    double fk = fA[k] + (fO[k] - fA[k]) * m;
                    fk *= 1 + 0.04 * Math.Sin(t * 7 + k);   // agiz hareketi
                    res[k].Set(fk, fk / bw[k]);
                }
            }
            double v = 0, exc = glot + nz * 0.6;
            for (int k = 0; k < 5; k++) v += res[k].P(exc) * gain[k];
            v = Math.Tanh(v * 2.2) * ScreamAmp(t);   // ciglik sertligi
            double pan = 0.08 * Math.Sin(t * 2);
            Put(i, v * (1 - pan) * 0.5, v * (1 + pan) * 0.5, 0.32);
        }

        // altta boguk, kisa bir darbe (yere yigilma)
        int n2 = (int)(0.9 * SR), s0 = (int)(1.25 * SR);
        double ph = 0;
        for (int i = 0; i < n2; i++)
        {
            double t = (double)i / SR;
            ph += 2 * Math.PI * (40 + 40 * Math.Exp(-t * 12)) / SR;
            double b = Math.Sin(ph) * Math.Exp(-t * 4) * Smooth(t / 0.005) * 0.18;
            Put(s0 + i, b, b, 0.2);
        }

        double[] wl = Reverb(SL, 0), wr = Reverb(SRv, 23);
        double[] ol = new double[N], or_ = new double[N];
        double peak = 0, hp1 = 0, hp2 = 0, aHp = Coef(90);
        for (int i = 0; i < N; i++)
        {
            double l = L[i] + wl[i] * 0.9, r = R[i] + wr[i] * 0.9;
            hp1 += aHp * (l - hp1); hp2 += aHp * (r - hp2);   // cok alcak ugultuyu kes
            double end = (double)(N - i) / SR, fade = end < 0.3 ? Smooth(end / 0.3) : 1;
            ol[i] = (l - hp1 * 0.5) * fade; or_[i] = (r - hp2 * 0.5) * fade;
            peak = Math.Max(peak, Math.Max(Math.Abs(ol[i]), Math.Abs(or_[i])));
        }
        WriteWav(path, ol, or_, 0.9 / peak);
        Console.WriteLine("Tamam: " + path + "  (" + ScreamLen + " sn)");
    }

    static void WriteWav(string path, double[] ol, double[] or_, double g)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            int dataLen = N * 4;
            w.Write(new char[] { 'R', 'I', 'F', 'F' }); w.Write(36 + dataLen);
            w.Write(new char[] { 'W', 'A', 'V', 'E' });
            w.Write(new char[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)2);
            w.Write(SR); w.Write(SR * 4); w.Write((short)4); w.Write((short)16);
            w.Write(new char[] { 'd', 'a', 't', 'a' }); w.Write(dataLen);
            for (int i = 0; i < N; i++)
            {
                w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, ol[i] * g)) * 32767));
                w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, or_[i] * g)) * 32767));
            }
        }
    }

    // Onceki koro/darbe versiyonu
    public static void Run(string path)
    {
        N = (int)(LEN * SR);
        L = new double[N]; R = new double[N]; SL = new double[N]; SRv = new double[N];

        Impact();
        Toll();
        // D2, Eb3 (kucuk ikili: gerilim), A2 ve D3: karanlik, uyumsuz kume
        Choir(38, 0.05, 0.0, 0.0);
        Choir(45, 0.035, -0.4, 0.03);
        Choir(50, 0.03, 0.35, 0.05);
        Choir(51, 0.022, 0.1, 0.08);

        double[] wl = Reverb(SL, 0), wr = Reverb(SRv, 23);
        double[] ol = new double[N], or_ = new double[N];
        double peak = 0, aHi = Coef(5000), fl = 0, fr = 0;
        for (int i = 0; i < N; i++)
        {
            fl += aHi * (L[i] + wl[i] * 1.2 - fl);
            fr += aHi * (R[i] + wr[i] * 1.2 - fr);
            double end = (double)(N - i) / SR, fade = end < 0.35 ? Smooth(end / 0.35) : 1;
            ol[i] = Math.Tanh(fl * 1.3) * fade; or_[i] = Math.Tanh(fr * 1.3) * fade;
            peak = Math.Max(peak, Math.Max(Math.Abs(ol[i]), Math.Abs(or_[i])));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            int dataLen = N * 4;
            w.Write(new char[] { 'R', 'I', 'F', 'F' }); w.Write(36 + dataLen);
            w.Write(new char[] { 'W', 'A', 'V', 'E' });
            w.Write(new char[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)2);
            w.Write(SR); w.Write(SR * 4); w.Write((short)4); w.Write((short)16);
            w.Write(new char[] { 'd', 'a', 't', 'a' }); w.Write(dataLen);
            double g = 0.9 / peak;
            for (int i = 0; i < N; i++)
            {
                w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, ol[i] * g)) * 32767));
                w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, or_[i] * g)) * 32767));
            }
        }
        Console.WriteLine("Tamam: " + path + "  (" + LEN + " sn)");
    }
}
