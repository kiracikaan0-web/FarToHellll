// Bir WAV'in (16 bit PCM) perdesini yari ses cinsinden degistirir (yeniden ornekleme: ses tizlesince biraz da kisalir).
// Kullanim: Tools/MusicGen/pitch-death.ps1 -semitones 2
using System;
using System.IO;

public static class PitchShift
{
    public static void Run(string inPath, string outPath, double semitones)
    {
        byte[] b = File.ReadAllBytes(inPath);
        int ch = BitConverter.ToInt16(b, 22), rate = BitConverter.ToInt32(b, 24), bits = BitConverter.ToInt16(b, 34);
        if (bits != 16) throw new Exception("Sadece 16 bit WAV destekleniyor.");
        int data = 12;   // 'data' parcasini bul
        while (data < b.Length - 8 && !(b[data] == 'd' && b[data + 1] == 'a' && b[data + 2] == 't' && b[data + 3] == 'a'))
            data += 8 + BitConverter.ToInt32(b, data + 4);
        int len = BitConverter.ToInt32(b, data + 4), start = data + 8;
        int frames = len / (2 * ch);
        double[][] s = new double[ch][];
        for (int c = 0; c < ch; c++)
        {
            s[c] = new double[frames];
            for (int i = 0; i < frames; i++) s[c][i] = BitConverter.ToInt16(b, start + (i * ch + c) * 2) / 32768.0;
        }

        double ratio = Math.Pow(2, semitones / 12.0);
        int outFrames = (int)(frames / ratio);
        using (BinaryWriter w = new BinaryWriter(File.Create(outPath)))
        {
            int dataLen = outFrames * ch * 2;
            w.Write(new char[] { 'R', 'I', 'F', 'F' }); w.Write(36 + dataLen);
            w.Write(new char[] { 'W', 'A', 'V', 'E' });
            w.Write(new char[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)ch);
            w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(new char[] { 'd', 'a', 't', 'a' }); w.Write(dataLen);
            for (int i = 0; i < outFrames; i++)
            {
                double pos = i * ratio;
                int i1 = (int)pos; double f = pos - i1;
                for (int c = 0; c < ch; c++)
                {
                    // Catmull-Rom (yumusak, cizirtisiz ara deger)
                    double p0 = S(s[c], i1 - 1), p1 = S(s[c], i1), p2 = S(s[c], i1 + 1), p3 = S(s[c], i1 + 2);
                    double v = p1 + 0.5 * f * (p2 - p0 + f * (2 * p0 - 5 * p1 + 4 * p2 - p3 + f * (3 * (p1 - p2) + p3 - p0)));
                    w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, v)) * 32767));
                }
            }
        }
        Console.WriteLine("Tamam: " + outPath + "  (" + (semitones >= 0 ? "+" : "") + semitones + " yarim ses, " +
                          ((double)frames / rate).ToString("0.00") + " sn -> " + ((double)outFrames / rate).ToString("0.00") + " sn)");
    }

    static double S(double[] a, int i) { return a[Math.Max(0, Math.Min(a.Length - 1, i))]; }
}
