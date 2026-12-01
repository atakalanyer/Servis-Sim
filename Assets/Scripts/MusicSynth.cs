using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Radyo şarkılarını kodla üretir (ses dosyası gerekmez). Her istasyon farklı bir tür:
/// lo-fi, Anadolu (Hicaz makamı, 9/8), pop, rock, bossa nova. Arka plan iş parçacığında çalışır; Unity API'si kullanmaz.
/// </summary>
public static class MusicSynth
{
    public const int SR = 22050;
    public const int Count = 8;

    public static readonly string[] Stations = { "Arabesk FM 90.1", "Gurbet FM 97.3", "Hicaz Gecesi 102.6", "Rota FM 98.4", "Anadolu Radyo 101.2", "Yaz FM 93.7", "Otoban FM 104.5", "Kahve Radyo 89.9" };
    public static readonly string[] Titles = { "Yalnız Yolcu", "Gurbet Yolları", "Gece Dolmuşu", "Gece Yolu", "Rüzgâr Havası", "Yaz Akşamı", "Dört Şerit", "Pazar Sabahı" };
    public static readonly string[] Genres = { "Arabesk", "Arabesk", "Fantezi", "Lo-fi", "Anadolu", "Pop", "Rock", "Bossa Nova" };

    [ThreadStatic] static uint ns;
    static float Nz()
    {
        if (ns == 0) ns = 2463534242u;
        ns ^= ns << 13; ns ^= ns >> 17; ns ^= ns << 5;
        return (ns & 0xFFFFFF) / (float)0x7FFFFF - 1f;
    }

    static float Hz(float midi) { return 440f * Mathf.Pow(2f, (midi - 69f) / 12f); }
    const float TwoPi = 6.2831853f;
    static float Sn(float f, float t) { return Mathf.Sin(TwoPi * f * t); }

    // ------------------------------------------------------------------ çalgılar (t: notanın yerel zamanı)
    static float Epiano(float f, float t)
    {
        float a = Mathf.Min(1f, t / 0.006f);
        return a * (Sn(f, t) * Mathf.Exp(-t * 2.2f) + 0.45f * Sn(f * 2f, t) * Mathf.Exp(-t * 4f) + 0.1f * Sn(f * 5f, t) * Mathf.Exp(-t * 10f)) * (1f + 0.05f * Sn(5f, t));
    }

    static float Pluck(float f, float t, float decay)
    {
        float a = Mathf.Min(1f, t / 0.002f);
        float s = 0f;
        for (int k = 1; k <= 6; k++) s += (1f / k) * Mathf.Exp(-t * decay * (0.6f + 0.35f * k)) * Sn(f * k * (1f + 0.0006f * k * k), t);
        return a * s * 0.6f;
    }

    static float Pad(float f, float t, float dur)
    {
        float a = Mathf.Min(1f, t / 0.35f) * Mathf.Min(1f, Mathf.Max(0f, (dur - t) / 0.4f));
        return a * (Sn(f, t) + Sn(f * 1.005f, t) + 0.4f * Sn(f * 2f, t) + 0.2f * Sn(f * 3f, t)) * 0.3f;
    }

    static float Bass(float f, float t, float decay)
    {
        float a = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * decay);
        float x = Sn(f, t) + 0.45f * Sn(f * 2f, t) + 0.15f * Sn(f * 3f, t);
        return a * Mathf.Clamp(x * 1.3f, -1f, 1f);
    }

    static float Saw(float f, float t, int harm)
    {
        float s = 0f;
        for (int k = 1; k <= harm; k++) s += Sn(f * k, t) / k;
        return s * 0.55f;
    }

    static float Kick(float t) { return Mathf.Sin(TwoPi * (46f * t + 95f * (1f - Mathf.Exp(-t * 32f)) / 32f)) * Mathf.Exp(-t * 9f); }
    static float Snare(float t) { return (Nz() * 0.6f * Mathf.Exp(-t * 20f) + Sn(190f, t) * 0.5f * Mathf.Exp(-t * 24f)); }
    static float Hat(float t, float decay) { return Nz() * Mathf.Exp(-t * decay) * 0.5f; }
    static float Clap(float t)
    {
        float e = Mathf.Exp(-t * 28f);
        float b = (t % 0.012f) < 0.004f ? 1f : 0.45f;
        return Nz() * e * b * 0.7f;
    }
    static float Dum(float t) { return Mathf.Sin(TwoPi * (92f * t + 55f * (1f - Mathf.Exp(-t * 38f)) / 38f)) * Mathf.Exp(-t * 13f); }
    static float Tek(float t) { return Nz() * Mathf.Exp(-t * 34f) * 0.5f + Sn(1250f, t) * Mathf.Exp(-t * 32f) * 0.3f; }
    static float Rim(float t) { return Sn(1750f, t) * Mathf.Exp(-t * 70f) * 0.5f + Nz() * Mathf.Exp(-t * 90f) * 0.25f; }

    // ------------------------------------------------------------------ karıştırıcı
    class Mix
    {
        public float[] b;
        public Mix(float seconds) { b = new float[(int)(seconds * SR)]; }
        public void Add(float start, float dur, Func<float, float> g, float amp)
        {
            int s0 = (int)(start * SR);
            int n = (int)(dur * SR);
            for (int i = 0; i < n; i++)
            {
                int k = s0 + i;
                if (k < 0) continue;
                if (k >= b.Length) break;
                b[k] += amp * g(i / (float)SR);
            }
        }
    }

    static float[] Finish(Mix m, float echo, float echoTime, float lowpass)
    {
        var b = m.b;
        int d = Mathf.Max(1, (int)(echoTime * SR));
        if (echo > 0f) for (int i = d; i < b.Length; i++) b[i] += b[i - d] * echo;
        float y = 0f;
        if (lowpass > 0f && lowpass < 1f) for (int i = 0; i < b.Length; i++) { y += lowpass * (b[i] - y); b[i] = y; }
        float peak = 0.0001f;
        for (int i = 0; i < b.Length; i++) { float a = Mathf.Abs(b[i]); if (a > peak) peak = a; }
        float g = 0.9f / peak;
        for (int i = 0; i < b.Length; i++) b[i] = (float)Math.Tanh(b[i] * g * 1.15f) * 0.9f;
        int fade = (int)(0.05f * SR);
        for (int i = 0; i < fade && i < b.Length; i++) { float k = i / (float)fade; b[b.Length - 1 - i] *= k; b[i] *= k; }
        return b;
    }

    public static float[] Build(int index)
    {
        ns = 0;
        switch (index)
        {
            case 0: return Arabesk(0);
            case 1: return Arabesk(1);
            case 2: return Arabesk(2);
            case 3: return LoFi();
            case 4: return Anadolu();
            case 5: return Pop();
            case 6: return Rock();
            default: return Bossa();
        }
    }

    static int Pick(uint seed, int n) { seed = seed * 1664525u + 1013904223u; return (int)((seed >> 8) % (uint)n); }


    // ------------------------------------------------------------------ arabesk / fantezi (özgün besteler: hicaz ve nihavent dizileri)
    static float Bow(float f, float t, float dur)
    {
        float a = Mathf.Min(1f, t / 0.07f) * Mathf.Min(1f, Mathf.Max(0f, (dur - t) / 0.12f));
        float vib = 1f + 0.006f * Sn(5.2f, t) * Mathf.Min(1f, t / 0.25f);
        float s = 0f;
        for (int k = 1; k <= 5; k++) s += Sn(f * k * vib, t) / Mathf.Pow(k, 1.1f);
        return a * s * 0.5f;
    }

    static float[] Arabesk(int v)
    {
        float bpm = v == 0 ? 78f : (v == 1 ? 92f : 118f);
        float beat = 60f / bpm, st = beat / 4f, bar = beat * 4f;
        int[][] scales =
        {
            new[] { 62, 63, 66, 67, 69, 70, 72, 74, 75, 78, 79 },   // D hicaz
            new[] { 62, 64, 65, 67, 69, 70, 73, 74, 76, 77, 79 },   // D nihavent
            new[] { 64, 65, 68, 69, 71, 72, 74, 76, 77, 80, 81 }    // E hicaz
        };
        int[] sc = scales[v];
        int[][] mi =
        {
            new[] { 4, 5, 4, 3, 2, 3, 4 },
            new[] { 7, 6, 5, 4, 5, 6, 5, 4, 3 },
            new[] { 5, 4, 3, 2, 1, 0 },
            new[] { 4, 3, 4, 5, 7, 6, 5, 4 }
        };
        int[][] md =
        {
            new[] { 6, 2, 4, 4, 6, 2, 8 },
            new[] { 4, 2, 2, 4, 4, 4, 4, 4, 4 },
            new[] { 4, 4, 4, 4, 8, 8 },
            new[] { 4, 4, 4, 4, 4, 4, 4, 4 }
        };
        int[][] forms =
        {
            new[] { 0, 1, 0, 3, 1, 3, 2, 2 },
            new[] { 3, 0, 1, 0, 3, 1, 2, 2 },
            new[] { 0, 3, 0, 1, 1, 3, 0, 2 }
        };
        int[][] perc =
        {
            new[] { 1, 0, 0, 2, 0, 0, 2, 0, 1, 0, 1, 0, 0, 0, 2, 0 },
            new[] { 1, 0, 0, 0, 0, 2, 0, 0, 1, 0, 0, 2, 0, 0, 2, 3 },
            new[] { 1, 0, 2, 0, 1, 0, 2, 2, 1, 0, 2, 0, 1, 2, 2, 0 }
        };
        int[] chordRoot = { 0, 3, 4, 0 };        // 2 ölçülük armoni: i - iv - v - i (dizi derecesi)
        int phrases = 8, barsPer = 2;
        float total = phrases * barsPer * bar;
        var m = new Mix(total + 3f);
        int[] form = forms[v];
        int[] pr = perc[v];

        for (int p = 0; p < phrases; p++)
        {
            float t0 = p * barsPer * bar;
            int octUp = (v == 1 && p >= 4) ? 12 : 0;
            int mot = form[p];
            // armoni + bas
            for (int b = 0; b < barsPer; b++)
            {
                float tb = t0 + b * bar;
                int ci = chordRoot[(p * barsPer + b) % 4];
                int rootMidi = sc[Mathf.Clamp(ci, 0, sc.Length - 1)] - 24;
                float rf = Hz(rootMidi), tf = Hz(rootMidi + (v == 1 ? 3 : 4)), ff = Hz(rootMidi + 7);
                m.Add(tb, bar, t => Pad(rf * 2f, t, bar) + 0.7f * Pad(ff * 2f, t, bar) + 0.5f * Pad(tf * 4f, t, bar), 0.11f);
                m.Add(tb, beat * 1.9f, t => Bass(rf, t, 3f), 0.34f);
                m.Add(tb + beat * 2f, beat * 1.9f, t => Bass(v == 2 ? ff : rf, t, 3f), 0.28f);
                for (int s2 = 0; s2 < 16; s2++)
                {
                    float ts = tb + s2 * st;
                    if (pr[s2] == 1) m.Add(ts, 0.4f, Dum, 0.62f);
                    else if (pr[s2] == 2) m.Add(ts, 0.2f, Tek, 0.4f);
                    else if (pr[s2] == 3) m.Add(ts, 0.15f, Rim, 0.3f);
                }
            }
            // ezgi: tek sayılı cümleler keman, çift sayılılar saz
            int[] idx = mi[mot]; int[] dur = md[mot];
            float tn = t0;
            for (int n = 0; n < idx.Length; n++)
            {
                float d = dur[n] * st;
                float f = Hz(sc[Mathf.Clamp(idx[n], 0, sc.Length - 1)] + octUp);
                bool keman = (p % 2 == 0);
                float tt = tn;
                if (dur[n] >= 4 && n > 0 && idx[n] != idx[n - 1])
                {
                    float gf = Hz(sc[Mathf.Clamp(idx[n] + 1, 0, sc.Length - 1)] + octUp);
                    m.Add(tt - 0.045f, 0.08f, t => Pluck(gf, t, 16f), 0.25f);
                }
                if (keman) m.Add(tt, d * 1.05f, t => Bow(f, t, d * 1.05f), 0.42f);
                else m.Add(tt, d * 1.4f, t => Pluck(f, t, 2.6f), 0.5f);
                tn += d;
            }
        }
        return Finish(m, 0.3f, 0.32f, 0.6f);
    }

    // ------------------------------------------------------------------ 1) lo-fi
    static float[] LoFi()
    {
        float bpm = 78f, beat = 60f / bpm, bar = beat * 4f;
        int bars = 16;
        var m = new Mix(bars * bar + 2.5f);
        int[][] chords = { new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 48, 55, 59, 64 }, new[] { 55, 59, 62, 65 } };
        int[] roots = { 33, 29, 36, 31 };
        int[] pent = { 57, 60, 62, 64, 67, 69, 72, 74 };
        uint seed = 7;
        for (int bi = 0; bi < bars; bi++)
        {
            float t0 = bi * bar;
            var ch = chords[bi % 4];
            for (int j = 0; j < ch.Length; j++)
            {
                float f = Hz(ch[j]);
                m.Add(t0 + j * 0.018f, 2.6f, t => Epiano(f, t), 0.22f);
            }
            float rf = Hz(roots[bi % 4]);
            m.Add(t0, beat * 1.6f, t => Bass(rf, t, 3.5f), 0.55f);
            m.Add(t0 + beat * 2.5f, beat * 1.2f, t => Bass(rf, t, 4.5f), 0.45f);
            float e8 = beat / 2f;
            for (int s = 0; s < 8; s++)
            {
                float ts = t0 + s * e8 + ((s & 1) == 1 ? e8 * 0.14f : 0f);
                if (s == 0 || s == 5) m.Add(ts, 0.35f, Kick, 0.6f);
                if (s == 2 || s == 6) m.Add(ts, 0.3f, Snare, 0.32f);
                float ha = (s & 1) == 1 ? 0.22f : 0.14f;
                m.Add(ts, 0.08f, t => Hat(t, 60f), ha);
            }
            if (bi >= 2)
            {
                for (int s = 0; s < 8; s++)
                {
                    seed = seed * 1664525u + 1013904223u;
                    if (((seed >> 10) & 3) < 2) continue;
                    int n = pent[(int)((seed >> 16) % (uint)pent.Length)] + 12;
                    float f = Hz(n);
                    m.Add(t0 + s * e8, 1.2f, t => Epiano(f, t), 0.17f);
                }
            }
        }
        // plak çıtırtısı
        for (int i = 0; i < (int)(bars * bar * 5f); i++)
        {
            float ts = Mathf.Abs(Nz()) * bars * bar;
            m.Add(ts, 0.003f, t => Nz() * Mathf.Exp(-t * 900f), 0.05f);
        }
        return Finish(m, 0.28f, 0.34f, 0.35f);
    }

    // ------------------------------------------------------------------ 2) Anadolu (Hicaz, 9/8)
    static float[] Anadolu()
    {
        float e = 0.165f;               // sekizlik
        float bar = e * 9f;
        int bars = 28;
        var m = new Mix(bars * bar + 2.5f);
        int[] dr = { 1, 0, 2, 0, 1, 3, 2, 0, 2 };
        int[] sc = { 62, 63, 66, 67, 69, 70, 72, 74, 75, 78 };
        float dF = Hz(38f), aF = Hz(45f);
        float total = bars * bar;
        m.Add(0f, total, t => (Sn(dF, t) + 0.6f * Sn(aF, t) + 0.25f * Sn(dF * 2f, t)) * (0.7f + 0.3f * Sn(0.25f, t)), 0.12f);
        for (int bi = 0; bi < bars; bi++)
        {
            float t0 = bi * bar;
            for (int s = 0; s < 9; s++)
            {
                float ts = t0 + s * e;
                if (dr[s] == 1) m.Add(ts, 0.4f, Dum, 0.7f);
                else if (dr[s] == 2) m.Add(ts, 0.2f, Tek, 0.45f);
                else if (dr[s] == 3) m.Add(ts, 0.15f, Tek, 0.22f);
            }
            // bağlama ritmi: alçak teller
            float lf = Hz(bi % 8 < 4 ? 50f : 52f);
            m.Add(t0, 0.5f, t => Pluck(lf, t, 5f), 0.3f);
            m.Add(t0 + e * 4f, 0.5f, t => Pluck(lf * 1.5f, t, 5f), 0.22f);
            if (bi >= 2)
            {
                uint seed = (uint)((bi / 4) % 2 == 0 ? 11 : 29);
                int idx = 3;
                int[] starts = { 0, 2, 4, 6 };
                int[] lens = { 2, 2, 2, 3 };
                for (int g = 0; g < 4; g++)
                {
                    seed = seed * 1664525u + 1013904223u + (uint)(bi % 4) * 977u;
                    int step = (int)((seed >> 12) % 5) - 2;
                    if (g == 3) idx = 3;               // cümle karar sesine iner
                    else idx = Mathf.Clamp(idx + step, 0, sc.Length - 1);
                    float f = Hz(sc[idx]);
                    float ts = t0 + starts[g] * e;
                    if (((seed >> 20) & 3) == 0)
                    {
                        float gf = Hz(sc[Mathf.Min(sc.Length - 1, idx + 1)]);
                        m.Add(ts - 0.05f, 0.1f, t => Pluck(gf, t, 14f), 0.3f);
                    }
                    m.Add(ts, lens[g] * e * 1.4f, t => Pluck(f, t, 3.2f), 0.42f);
                }
            }
        }
        return Finish(m, 0.33f, 0.31f, 0.6f);
    }

    // ------------------------------------------------------------------ 3) pop
    static float[] Pop()
    {
        float bpm = 118f, beat = 60f / bpm, bar = beat * 4f;
        int bars = 16;
        var m = new Mix(bars * bar + 2f);
        int[][] ch = { new[] { 60, 64, 67 }, new[] { 59, 62, 67 }, new[] { 57, 60, 64 }, new[] { 60, 65, 69 } };
        int[] roots = { 36, 43, 33, 41 };
        float e8 = beat / 2f, e16 = beat / 4f;
        for (int bi = 0; bi < bars; bi++)
        {
            float t0 = bi * bar;
            var c = ch[bi % 4];
            float rf = Hz(roots[bi % 4]);
            for (int b4 = 0; b4 < 4; b4++)
            {
                m.Add(t0 + b4 * beat, 0.35f, Kick, 0.75f);
                m.Add(t0 + b4 * beat + e8, 0.08f, t => Hat(t, 55f), 0.2f);
                if (b4 == 1 || b4 == 3) m.Add(t0 + b4 * beat, 0.3f, Clap, 0.5f);
            }
            for (int s = 0; s < 8; s++) m.Add(t0 + s * e8, e8 * 0.9f, t => Bass(rf * ((s & 1) == 1 ? 2f : 1f), t, 7f), 0.4f);
            float[] stab = { 0f, 1.5f, 2.5f };
            for (int si = 0; si < stab.Length; si++)
                for (int j = 0; j < c.Length; j++)
                {
                    float f = Hz(c[j]);
                    m.Add(t0 + stab[si] * beat, 0.28f, t => Saw(f, t, 6) * Mathf.Exp(-t * 9f), 0.16f);
                }
            if (bi >= 4)
            {
                int[] pat = { 0, 1, 2, 1, 0, 1, 2, 1, 2, 1, 0, 1, 2, 1, 0, 1 };
                for (int s = 0; s < 16; s++)
                {
                    float f = Hz(c[pat[s] % 3] + 12);
                    m.Add(t0 + s * e16, e16 * 1.8f, t => (Sn(f, t) + 0.3f * Sn(f * 2f, t)) * Mathf.Exp(-t * 11f), 0.2f);
                }
            }
        }
        return Finish(m, 0.25f, beat * 0.75f, 0.9f);
    }

    // ------------------------------------------------------------------ 4) rock
    static float[] Rock()
    {
        float bpm = 128f, beat = 60f / bpm, bar = beat * 4f;
        int bars = 16;
        var m = new Mix(bars * bar + 2f);
        int[] roots = { 40, 36, 43, 38 };
        int[] riff = { 64, 67, 69, 71, 74, 71, 69, 67 };
        float e8 = beat / 2f;
        for (int bi = 0; bi < bars; bi++)
        {
            float t0 = bi * bar;
            int r = roots[bi % 4];
            float f1 = Hz(r + 12), f2 = Hz(r + 19), f3 = Hz(r + 24);
            for (int s = 0; s < 8; s++)
            {
                bool accent = s == 0 || s == 5;
                float dec = accent ? 4f : 9f;
                float ts = t0 + s * e8;
                m.Add(ts, e8 * 1.6f, t =>
                {
                    float x = Sn(f1, t) + 0.7f * Sn(f2, t) + 0.5f * Sn(f3, t) + 0.3f * Sn(f1 * 3f, t);
                    return (float)Math.Tanh(x * 2.6f) * Mathf.Exp(-t * dec) * Mathf.Min(1f, t / 0.003f);
                }, accent ? 0.36f : 0.26f);
                float bf = Hz(r);
                m.Add(ts, e8 * 0.95f, t => Bass(bf, t, 6f), 0.45f);
                m.Add(ts, 0.06f, t => Hat(t, (s & 1) == 1 ? 14f : 50f), (s & 1) == 1 ? 0.2f : 0.12f);
            }
            m.Add(t0, 0.4f, Kick, 0.85f);
            m.Add(t0 + beat * 2f, 0.4f, Kick, 0.85f);
            m.Add(t0 + beat * 2.5f, 0.4f, Kick, 0.7f);
            m.Add(t0 + beat, 0.3f, Snare, 0.5f);
            m.Add(t0 + beat * 3f, 0.3f, Snare, 0.5f);
            if (bi >= 4)
            {
                for (int s = 0; s < 8; s++)
                {
                    if (s % 2 == 1 && (bi % 2 == 0)) continue;
                    float lf = Hz(riff[(s + bi) % riff.Length] + 12);
                    m.Add(t0 + s * e8, e8 * 1.7f, t => (float)Math.Tanh(Saw(lf, t, 5) * 2f) * (1f + 0.04f * Sn(6f, t)) * Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-t * 2.2f), 0.2f);
                }
            }
        }
        return Finish(m, 0.18f, beat * 0.75f, 0.85f);
    }

    // ------------------------------------------------------------------ 5) bossa nova
    static float[] Bossa()
    {
        float bpm = 92f, beat = 60f / bpm, bar = beat * 4f;
        int bars = 16;
        var m = new Mix(bars * bar + 2.5f);
        int[][] ch = { new[] { 57, 60, 64, 65 }, new[] { 55, 59, 62, 65 }, new[] { 55, 59, 64, 67 }, new[] { 55, 61, 64, 67 } };
        int[] roots = { 38, 43, 36, 45 };
        float e8 = beat / 2f;
        int[] comp = { 0, 3, 4, 7 };
        int[] clave = { 0, 3, 6, 10, 12 };
        uint seed = 5;
        for (int bi = 0; bi < bars; bi++)
        {
            float t0 = bi * bar;
            var c = ch[bi % 4];
            for (int ci = 0; ci < comp.Length; ci++)
                for (int j = 0; j < c.Length; j++)
                {
                    float f = Hz(c[j]);
                    m.Add(t0 + comp[ci] * e8 + j * 0.012f, 0.9f, t => Epiano(f, t), 0.17f);
                }
            float rf = Hz(roots[bi % 4]);
            m.Add(t0, beat * 1.4f, t => Bass(rf, t, 3.5f), 0.5f);
            m.Add(t0 + beat * 2f, beat * 1.4f, t => Bass(rf * 1.5f, t, 3.5f), 0.4f);
            for (int s = 0; s < 8; s++) m.Add(t0 + s * e8, 0.1f, t => Hat(t, 28f), (s & 1) == 0 ? 0.16f : 0.1f);
            for (int ci = 0; ci < clave.Length; ci++)
            {
                int step = clave[ci];
                if (bi % 2 == 0 && step >= 8) continue;
                if (bi % 2 == 1 && step < 8) continue;
                m.Add(t0 + (step % 8) * e8, 0.1f, Rim, 0.5f);
            }
            if (bi >= 2)
            {
                for (int s = 0; s < 4; s++)
                {
                    seed = seed * 1664525u + 1013904223u;
                    if (((seed >> 9) & 3) == 0) continue;
                    float f = Hz(c[(int)((seed >> 15) % (uint)c.Length)] + 12);
                    m.Add(t0 + s * beat + (((seed >> 6) & 1) == 0 ? 0f : e8), 1.0f, t => Epiano(f, t), 0.2f);
                }
            }
        }
        return Finish(m, 0.22f, 0.4f, 0.5f);
    }
}
