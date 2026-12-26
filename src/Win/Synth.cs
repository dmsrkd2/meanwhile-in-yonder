using System;
using System.Collections.Generic;

namespace Meanwhile.Win
{
    /// Makes every sound from noise and plucked strings. No recordings.
    class Synth
    {
        public const int Rate = 32000, Choices = 4, Fx = 4, Rainy = 3;
        const int BedSeconds = 11;

        class Voice { public float[] L, R; public int At; public double Gain; public int Bus; }

        class Biquad
        {
            double b0, b1, b2, a1, a2, x1, x2, y1, y2;
            public static Biquad Low(double f, double q) { var b = new Biquad(); b.Set(f, q); return b; }
            public void Set(double f, double qDb)
            {
                double w = 2 * Math.PI * f / Rate, c = Math.Cos(w), al = Math.Sin(w) / (2 * Math.Pow(10, qDb / 20)), a0 = 1 + al;
                b1 = (1 - c) / a0; b0 = b2 = b1 / 2; a1 = -2 * c / a0; a2 = (1 - al) / a0;
            }
            public static Biquad Band(double f, double q)
            {
                double w = 2 * Math.PI * f / Rate, c = Math.Cos(w), al = Math.Sin(w) / (2 * q), a0 = 1 + al;
                return new Biquad { b0 = al / a0, b1 = 0, b2 = -al / a0, a1 = -2 * c / a0, a2 = (1 - al) / a0 };
            }
            public double Run(double x)
            {
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        public static readonly string[] Buses = { "fire", "wind", "guitar", "rain", "fx" };
        static readonly double[] BusLevel = { .8, .55, .5, .55, .5 };
        static readonly int[][] Chords = { new[] { 48, 55, 59, 64, 67 }, new[] { 45, 52, 55, 60, 64 }, new[] { 41, 48, 52, 57, 60 }, new[] { 43, 50, 55, 59, 64 } };
        static readonly int[][] Patterns = { new[] { 0, 2, 3, 4, 3, 2 }, new[] { 0, 2, 4, 3, 2, 3 }, new[] { 0, 1, 3, 4, 2, 3 } };

        readonly Random random = new Random();
        readonly double[] goal = new double[Choices + 1], gain = new double[Choices + 1];
        readonly List<Voice> voices = new List<Voice>();
        readonly Dictionary<int, Voice> strings = new Dictionary<int, Voice>();
        float[][] fire, wind, air, rain;
        double airGain = .27, airGoal = .27, master = .5, masterGoal = .5;
        int bedAt, guitarWait, bar, untilCrack = Rate, untilDrip = Rate, sinceCrunch;
        double shower = 1, showerGoal = 1;
        double[] hallRe, hallIm;

        public void Level(int bus, bool on) { lock (voices) goal[bus] = on ? BusLevel[bus] : 0; }
        public void Volume(double v) { lock (voices) masterGoal = v; }

        public bool Silent
        {
            get
            {
                lock (voices)
                {
                    for (int i = 0; i < Choices; i++) if (goal[i] > 0 || gain[i] > .001) return false;
                    return true;
                }
            }
        }

        double Noise() { return random.NextDouble() * 2 - 1; }

        /// Seamless stereo noise bed through a low-pass filter.
        float[][] Bed(bool brown, double cut, double level)
        {
            int n = Rate * BedSeconds, fade = Rate;
            var bed = new float[2][];
            for (int c = 0; c < 2; c++)
            {
                var a = new double[n + fade];
                double p0 = 0, p1 = 0, p2 = 0, b = 0;
                Biquad low = Biquad.Low(cut, .3);
                for (int i = 0; i < a.Length; i++)
                {
                    double w = Noise(), v;
                    if (brown) { b = (b + .02 * w) / 1.02; v = b * 3.2; }
                    else
                    {
                        p0 = .99765 * p0 + w * .099046;
                        p1 = .963 * p1 + w * .2965164;
                        p2 = .57 * p2 + w * 1.0526913;
                        v = (p0 + p1 + p2 + w * .1848) * .16;
                    }
                    a[i] = low.Run(v) * level;
                }
                bed[c] = new float[n];
                for (int i = 0; i < n; i++) bed[c][i] = (float)(i < fade ? a[i] * Math.Sqrt(i / (double)fade) + a[n + i] * Math.Sqrt(1 - i / (double)fade) : a[i]);
            }
            return bed;
        }

        static float[][] Add(float[][] a, float[][] b)
        {
            for (int c = 0; c < 2; c++) for (int i = 0; i < a[c].Length; i++) a[c][i] += b[c][i];
            return a;
        }

        void Burst(int bus, double f, double q, double level, double seconds)
        {
            int n = (int)((seconds + .03) * Rate);
            var s = new float[n];
            Biquad band = Biquad.Band(f, q);
            double fall = Math.Log(.0001 / Math.Max(level, .001)) / (seconds * Rate);
            for (int i = 0; i < n; i++) s[i] = (float)(band.Run(Noise()) * level * Math.Exp(fall * i));
            lock (voices) if (voices.Count < 40) voices.Add(new Voice { L = s, R = s, Gain = 1, Bus = bus });
        }

        public void Crunch(double r)
        {
            if (sinceCrunch < Rate * 7 / 100 || Silent) return;
            sinceCrunch = 0;
            Burst(Fx, 900 - r * 35 + random.NextDouble() * 300, 1, .16, .05);
        }

        public void Thud(double v) { if (!Silent) Burst(Fx, 260, 1, .6 * v, .12); }

        // plucked string with a small hall
        static void Fft(double[] re, double[] im, bool inverse)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = 2 * Math.PI / len * (inverse ? 1 : -1);
                int half = len / 2;
                var wr = new double[half];
                var wi = new double[half];
                for (int k = 0; k < half; k++) { wr[k] = Math.Cos(ang * k); wi[k] = Math.Sin(ang * k); }
                for (int i = 0; i < n; i += len)
                    for (int k = 0; k < half; k++)
                    {
                        int a = i + k, b = a + half;
                        double xr = re[b] * wr[k] - im[b] * wi[k], xi = re[b] * wi[k] + im[b] * wr[k];
                        re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                    }
            }
            if (inverse) for (int i = 0; i < n; i++) { re[i] /= n; im[i] /= n; }
        }

        const int HallSize = 262144;

        /// Left and right impulse responses packed as one complex signal.
        void MakeHall()
        {
            int len = (int)(Rate * 2.4);
            hallRe = new double[HallSize];
            hallIm = new double[HallSize];
            double l = 0, r = 0, power = 0;
            for (int i = 0; i < len; i++)
            {
                l = .72 * l + .28 * Noise();
                r = .72 * r + .28 * Noise();
                double k = Math.Pow(1 - i / (double)len, 3);
                hallRe[i] = l * k;
                hallIm[i] = r * k;
                power += hallRe[i] * hallRe[i] + hallIm[i] * hallIm[i];
            }
            double scale = .00125 * 44100 / Rate / Math.Sqrt(power / (2 * len)) * .55;
            for (int i = 0; i < len; i++) { hallRe[i] *= scale; hallIm[i] *= scale; }
            Fft(hallRe, hallIm, false);
        }

        Voice Pluck(int midi)
        {
            double f = 440 * Math.Pow(2, (midi - 69) / 12.0);
            int n = (int)Math.Round(Rate / f), len = (int)(Rate * 4.2), total = (int)(Rate * 6.2);
            // the loop holds whole samples only, so it is read a little faster or slower to be in tune
            double read = (n + .5) * f / Rate;
            var d = new double[len + len / 20];
            double p = 0, q = 0, mean = 0, max = 0;
            for (int k = 0; k < 3; k++) for (int i = 0; i < n; i++) { p = .84 * p + .16 * Noise(); q = .7 * q + .3 * p; d[i] = q; }
            for (int i = 0; i < n; i++) mean += d[i] / n;
            for (int i = 0; i < n; i++) { d[i] -= mean; max = Math.Max(max, Math.Abs(d[i])); }
            for (int i = 0; i < n; i++) d[i] /= max == 0 ? 1 : max;
            for (int i = n; i < d.Length; i++) d[i] = .4988 * (d[i - n] + d[Math.Max(0, i - n - 1)]);
            var re = new double[HallSize];
            var im = new double[HallSize];
            Biquad low = Biquad.Low(1300, .2);
            for (int i = 0; i < len; i++)
            {
                if (i % 32 == 0) low.Set(1300 * Math.Pow(520 / 1300.0, Math.Min(1, i / (1.6 * Rate))), .2);
                int whole = (int)(i * read);
                double part = i * read - whole, x = d[whole] * (1 - part) + d[whole + 1] * part;
                re[i] = low.Run(x * Math.Pow(1 - i / (double)len, 1.3)) * Math.Min(1, i / (.014 * Rate));
            }
            var dry = (double[])re.Clone();
            Fft(re, im, false);
            for (int i = 0; i < HallSize; i++)
            {
                double a = re[i] * hallRe[i] - im[i] * hallIm[i], b = re[i] * hallIm[i] + im[i] * hallRe[i];
                re[i] = a;
                im[i] = b;
            }
            Fft(re, im, true);
            var v = new Voice { L = new float[total], R = new float[total] };
            for (int i = 0; i < total; i++) { v.L[i] = (float)(dry[i] + re[i]); v.R[i] = (float)(dry[i] + im[i]); }
            return v;
        }

        int Ready { get { return (fire == null ? 0 : 1) + (wind == null ? 0 : 1) + (strings.Count == 0 ? 0 : 1) + (rain == null ? 0 : 1); } }

        /// Slow work, done on the sound thread before a sound starts.
        void Prepare()
        {
            int before = Ready;
            if (goal[0] > 0 && fire == null) fire = Add(Bed(true, 420, .5), Bed(false, 1500, .13));
            if (goal[1] > 0 && wind == null) { air = Bed(false, 2400, 1); wind = Bed(true, 900, .55); }
            if (goal[2] > 0 && strings.Count == 0)
            {
                MakeHall();
                foreach (int[] c in Chords) foreach (int m in c) if (!strings.ContainsKey(m)) strings[m] = Pluck(m);
                hallRe = hallIm = null;
            }
            if (goal[Rainy] > 0 && rain == null) rain = Add(Bed(false, 3000, .55), Bed(true, 700, .22));
            if (Ready != before) GC.Collect();
        }

        void Strum(int frames)
        {
            guitarWait -= frames;
            if (guitarWait > 0) return;
            guitarWait += (int)(.62 * Rate);
            int i = bar % 6;
            int[] chord = Chords[bar / 6 % 4], pattern = Patterns[bar / 12 % 3];
            bar++;
            if (i > 0 && random.NextDouble() > .74) return;
            Voice s = strings[chord[pattern[i]]];
            lock (voices) voices.Add(new Voice { L = s.L, R = s.R, Gain = (i > 0 ? .34 : .46) * (.8 + random.NextDouble() * .25), Bus = 2, At = -random.Next(Rate / 55) });
        }

        /// Fills interleaved 16-bit stereo.
        public void Fill(short[] to)
        {
            Prepare();
            int frames = to.Length / 2;
            if (goal[2] > 0) Strum(frames);
            untilCrack -= frames;
            if (goal[0] > 0 && untilCrack <= 0)
            {
                untilCrack = (int)(-Math.Log(1 - random.NextDouble()) * .33 * Rate);
                Burst(0, 900 + random.NextDouble() * 3200, 1.5, (random.NextDouble() < .12 ? .55 : .16) + random.NextDouble() * .16, .012 + random.NextDouble() * .045);
            }
            untilDrip -= frames;
            if (goal[Rainy] > 0 && untilDrip <= 0)
            {
                untilDrip = (int)(-Math.Log(1 - random.NextDouble()) * .16 * Rate);
                Burst(Rainy, 700 + random.NextDouble() * 2600, 7, .18 + random.NextDouble() * .22, .02 + random.NextDouble() * .04);
            }
            // the rain slowly grows and eases
            if (random.NextDouble() < frames / (Rate * 14.0)) showerGoal = .6 + random.NextDouble() * .55;
            if (random.Next(150) == 0) airGoal = .27 + random.NextDouble() * .06;
            sinceCrunch += frames;
            lock (voices)
            {
                double slew = 1 - Math.Exp(-1.0 / (.9 * Rate));
                gain[Fx] = BusLevel[Fx];
                int n = Rate * BedSeconds;
                for (int i = 0; i < frames; i++)
                {
                    for (int b = 0; b < Choices; b++) gain[b] += (goal[b] - gain[b]) * slew;
                    master += (masterGoal - master) * slew * 4;
                    airGain += (airGoal - airGain) * slew * .15;
                    double l = 0, r = 0;
                    if (fire != null) { l += fire[0][bedAt] * gain[0]; r += fire[1][bedAt] * gain[0]; }
                    if (wind != null) { l += (wind[0][bedAt] + air[0][bedAt] * airGain) * gain[1]; r += (wind[1][bedAt] + air[1][bedAt] * airGain) * gain[1]; }
                    shower += (showerGoal - shower) * slew * .12;
                    if (rain != null) { l += rain[0][bedAt] * gain[Rainy] * shower; r += rain[1][bedAt] * gain[Rainy] * shower; }
                    if (++bedAt == n) bedAt = 0;
                    for (int k = voices.Count - 1; k >= 0; k--)
                    {
                        Voice v = voices[k];
                        int at = v.At++;
                        if (at < 0) continue;
                        if (at >= v.L.Length) { voices.RemoveAt(k); continue; }
                        double g = v.Gain * gain[v.Bus];
                        l += v.L[at] * g;
                        r += v.R[at] * g;
                    }
                    to[i * 2] = Soft(l * master);
                    to[i * 2 + 1] = Soft(r * master);
                }
            }
        }

        static short Soft(double x)
        {
            double a = Math.Abs(x);
            if (a > .5) x = Math.Sign(x) * (.5 + .45 * Math.Tanh((a - .5) / .45));
            return (short)(x * 32000);
        }
    }
}
