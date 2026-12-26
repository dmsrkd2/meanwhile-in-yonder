using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// Skies, sails, clocks, lanterns, firewood and the cat in costume.
    public partial class Painter
    {
        int waterTint, waterGlint;

        static int At(Dictionary<string, int> t, string time, int usual) { int c; return t.TryGetValue(time, out c) ? c : usual; }

        void Halo(double cx, double cy, double r, int color, double k)
        {
            for (int y = (int)(cy - r); y <= cy + r; y++)
                for (int x = (int)(cx - r); x <= cx + r; x++)
                {
                    double q = 1 - Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                    if (q > 0) Dot(x, y, color, Math.Floor(q * q * 6 + Threshold(x & 1023, y & 1023)) / 6 * k);
                }
        }

        void Galaxy()
        {
            Picture g = v.Place.Galaxy;
            if (g == null || v.GalaxyPower <= 0) return;
            double k = Math.Floor(v.GalaxyPower * 24) / 24;
            for (int i = 0; i < g.Px.Length; i++) if (((uint)g.Px[i] >> 24) > 128 && near[i] == 0) Frame[i] = Mix(Frame[i], g.Px[i] & 0xffffff, k);
            for (int i = 0; i < 26; i++)
            {
                int x = (int)(Hash(i, 71) % W), y = 40 + (int)(Hash(i, 37) % 170);
                double b = Math.Sin(v.Seconds * (.8 + i % 5 * .25) + i * 2.1);
                if (b < .2 || near[y * W + x] != 0) continue;
                Dot(x, y, 0xffffff, b * k);
                if (i % 3 != 0) continue;
                Dot(x - 1, y, 0xc8d0ff, b * k * .5); Dot(x + 1, y, 0xc8d0ff, b * k * .5); Dot(x, y - 1, 0xc8d0ff, b * k * .5); Dot(x, y + 1, 0xc8d0ff, b * k * .5);
            }
        }

        /// 0 is a new moon, .5 a full one.
        public static double MoonPhase(DateTime t) { double d = (t.ToUniversalTime() - new DateTime(2000, 1, 6, 18, 14, 0, DateTimeKind.Utc)).TotalDays / 29.530588853; return d - Math.Floor(d); }

        /// The moon of the forest is the one outside the window.
        void Moon()
        {
            double[] m = v.Place.Moon;
            if (m == null || stillNight <= 0) return;
            double k = stillNight * (1 - v.GalaxyPower), phase = MoonPhase(v.Now), edge = Math.Cos(phase * 2 * Math.PI), full = (1 - edge) / 2;
            if (k <= 0) return;
            int r = (int)m[2];
            Halo(m[0], m[1], 26 + 22 * full, 0xe8ecff, .4 * k * full);
            for (int y = -r; y <= r; y++)
            {
                double w = Math.Sqrt(Math.Max(0, r * r + r * .5 - y * y));
                for (int x = -(int)w; x <= w; x++)
                {
                    // the bright side is on the right while it grows
                    bool lit = phase < .5 ? x > w * edge : x < -w * edge;
                    bool spot = (x + 3) * (x + 3) + (y - 2) * (y - 2) < 6 || (x - 3) * (x - 3) + (y + 3) * (y + 3) < 4;
                    Dot((int)m[0] + x, (int)m[1] + y, lit ? spot ? 0xdcdcdc : 0xf8f8ec : 0x4a4c78, lit ? k : k * .5);
                }
            }
        }

        void Floats()
        {
            foreach (FloatDef f in v.Place.Floats)
            {
                double a = v.Seconds / f.Period * Math.PI * 2 + f.X;
                int x0 = M.Round(f.X + Math.Sin(a * .6) * f.Sway), y0 = M.Round(f.Y + Math.Sin(a) * f.Sway);
                for (int y = 0; y < f.Image.H; y++)
                    for (int x = 0; x < f.Image.W; x++)
                    {
                        int c = f.Image.Px[y * f.Image.W + x];
                        if (((uint)c >> 24) > 128) Dot(x0 + x, y0 + y, c & 0xffffff);
                    }
            }
        }

        void Mills()
        {
            foreach (double[] m in v.Place.Mills)
            {
                double cx = m[0], cy = m[1], k = m[2], a0 = v.SailAngle(m);
                bool far = m[4] > 0;
                int step = far ? 1 : 2;
                for (int q = 0; q < 4; q++)
                {
                    double ux = Math.Cos(a0 + q * Math.PI / 2), uy = Math.Sin(a0 + q * Math.PI / 2), vx = -uy, vy = ux;
                    for (int i = 0; i < 36 * k * 2; i++)
                    {
                        double e = i / 2.0;
                        if (e > 6 * k)
                            for (int n = 1; n <= Math.Round(6 * k) * step; n++)
                            {
                                double z = n / (double)step;
                                Dot(M.Round(cx + ux * e + vx * z), M.Round(cy + uy * e + vy * z), far || (int)e % 5 != 0 && (int)Math.Ceiling(z) % 3 != 0 ? 0xfaf2e4 : 0xc0a898, far ? .75 : 1);
                            }
                        Dot(M.Round(cx + ux * e), M.Round(cy + uy * e), far ? 0x7c747c : 0x5a4038);
                    }
                }
                Box(cx - 1, cy - 1, 3, 3, 0x3a3034);
            }
        }

        /// The great clock shows the real time.
        void Dial()
        {
            double[] d = v.Place.Dial;
            if (d == null) return;
            double t = v.Now.TimeOfDay.TotalHours;
            for (int q = 0; q < 7; q++) { double a = t % 1 * 2 * Math.PI; Dot(M.Round(d[0] + Math.Sin(a) * q), M.Round(d[1] - Math.Cos(a) * q), 0x2a2a38); }
            for (int q = 0; q < 5; q++) { double a = t % 12 / 12 * 2 * Math.PI; Dot(M.Round(d[0] + Math.Sin(a) * q), M.Round(d[1] - Math.Cos(a) * q), 0x2a2a38); }
            Dot((int)d[0], (int)d[1], 0xc84048);
        }

        void Wheel()
        {
            double[] w = v.Place.Wheel;
            if (w == null) return;
            for (int i = 0; i < w[3]; i++)
            {
                double a = i * 2 * Math.PI / w[3] + v.Seconds / w[4] * 2 * Math.PI;
                int x = M.Round(w[0] + Math.Cos(a) * w[2]), y = M.Round(w[1] + Math.Sin(a) * w[2]);
                Box(x - 2, y - 1, 5, 4, 0x6a90b0); Box(x - 1, y - 2, 3, 6, 0x9cc4dc); Box(x - 1, y - 1, 2, 2, 0xf0f8fc);
            }
        }

        void Bell()
        {
            double[] b = v.Place.Bell;
            if (b == null || v.BellTime < 0) return;
            int x0 = (int)b[0], y0 = (int)b[1], sky = Frame[(y0 + 1) * W + x0 + 5];
            double swing = Math.Sin(v.BellTime * 9) * Math.Exp(-v.BellTime * .9);
            for (int i = 0; i < 2; i++)
            {
                int x = x0 + i * 8, d = M.Round((i == 0 ? 1 : -1) * swing * 2.4);
                Box(x, y0, 3, 3, sky);
                Box(x + 1, y0 - 1, 1, 1, 0x8a7040);
                Box(x + (d > 0 ? d - 1 : d < 0 ? d + 1 : 0), y0, 3, 1, 0xd8a040);
                Box(x + d, y0 + 1, 3, 2, 0xf0b850);
            }
        }

        /// Wood makes the fire taller and lets it shine further.
        void BigFire(int x, int y)
        {
            double p = v.FirePower - 1;
            if (p < .05) return;
            Halo(x, y - 6, 26 + p * 16, 0xff9444, .28 * Math.Min(1, p));
            int phase = (int)(tick / 7) % 4;
            double s = 1 + p * .55;
            int h = (int)(FireRows.Length * s), w = (int)(9 * s);
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    char c = FireRows[Math.Min(7, (int)(j / s))][Math.Min(8, (int)(i / s))];
                    if (c == '.' || j < s * 2 && (i + phase) % 3 == 0) continue;
                    Dot(x - w / 2 + i + (j < h * .4 ? FireSway[(phase + j / 3) % 4] : 0), y - h - 1 + j, FireColors[c - 'a']);
                }
        }

        void Logs()
        {
            foreach (Log l in v.Logs)
            {
                int x = M.Round(l.Hx), y = M.Round(l.Hy);
                if (l.Fruit) { Box(x - 2, y - 2, 4, 4, 0xf07830); Dot(x - 2, y - 2, 0xffb060); Dot(x - 1, y - 3, 0x5a7040); Dot(x + 1, y + 1, 0xcc5c24); continue; }
                bool up = !l.Lies && (int)(v.Seconds * 9) % 2 == 0;
                if (up) { Box(x - 1, y - 3, 3, 6, 0x8a5c40); Box(x - 1, y - 3, 3, 1, 0xd8ac78); }
                else { Box(x - 3, y - 2, 7, 3, 0x8a5c40); Box(x - 3, y - 2, 7, 1, 0xa87850); Box(x + 3, y - 2, 1, 3, 0xd8ac78); }
            }
        }

        void Lanterns()
        {
            foreach (SkyLantern s in v.Lanterns)
            {
                double far = s.Held ? 0 : M.Clamp((v.Place.Floor - 60 - s.Y) / 200, 0, 1);
                int q = far > .75 ? 1 : far > .35 ? 2 : 3, x = M.Round(s.X), y = M.Round(s.Y);
                double flick = .85 + .15 * Math.Sin(v.Seconds * 7 + s.Drift);
                Halo(x, y, q * 6, 0xff9848, (.15 + .4 * stillNight) * flick);
                Box(x - q, y - q - 1, 2 * q + 1, 2 * q + 2, 0xf89850);
                Box(x - q + 1, y - q, Math.Max(1, 2 * q - 1), 2 * q, 0xffc878);
                Box(x - q + 1, y + q, Math.Max(1, 2 * q - 1), 1, 0xfff0b8);
            }
        }

        void Petals()
        {
            foreach (Petal p in v.Petals) { int x = (int)p.X, y = (int)p.Y; Dot(x, y, p.Color); if (Math.Sin(v.Seconds * 4 + p.P) > 0) Dot(x + 1, y, p.Color); }
            double[] b = v.Place.PetalBox;
            if (b == null) return;
            for (int i = 0; i < 18; i++)
            {
                double t = (v.Seconds * .04 + i * .0713) % 1;
                Dot((int)(b[0] + i * 29 % b[2] - t * 46 + Math.Sin(t * 18 + i) * 4), (int)(b[1] + t * b[3] * .9), i % 2 == 0 ? 0xf4bcd0 : 0xfce0ea, .9);
            }
        }

        void Wind()
        {
            if (v.Wind <= .05 || v.Dog == null) return;
            Person p = v.Dog.Owner;
            for (int i = 0; i < 7; i++)
            {
                double t = (v.Seconds * .9 + i * .37) % 1;
                int x0 = M.Round(p.X + (p.Dir > 0 ? t * 90 - 60 : 60 - t * 90)), y0 = v.Place.Floor - 8 - i * 7 % 41;
                for (int k = 0; k < 13; k++) Dot(x0 + k, y0 - M.Round(2 * Math.Sin(k / 13.0 * 3)), 0xeef4f8, .75 * v.Wind * Math.Sin(t * Math.PI));
            }
        }

        void Mascot(bool behind)
        {
            MascotDef d = v.Place.Mascot;
            if (d == null || double.IsNaN(v.CatPlaceX) || behind != (d.Layer == "air")) return;
            int w = d.Image.W / d.Frames, h = d.Image.H, x0 = (int)v.CatPlaceX, feet = (int)v.MascotFeet, col = v.MascotRests && d.Still ? 0 : (int)(v.MascotTime * d.Fps) % d.Frames;
            // rolling things turn the other way round when they go left
            if (d.Layer == "walk" && d.Frames == 4) col = v.MascotRests ? 0 : (int)(Math.Abs(v.CatPlaceX) / 6) % 4;
            if (d.Last) col = v.MascotRests ? v.MascotTime % 5 > 4.7 ? 4 : 3 : v.MascotStep == 0 ? 0 : v.MascotStep == 2 ? 2 : 1;
            bool flip = v.MascotDir < 0 && !v.MascotRests || d.Last && v.MascotRests;
            if (d.Layer == "ice") Shade(x0, feet, w - 2);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int c = d.Image.Px[y * d.Image.W + col * w + (flip ? w - 1 - x : x)];
                    if (((uint)c >> 24) > 128) Dot(x0 + x, feet - h + 1 + y, d.Last && v.MascotRests ? Mix(c & 0xffffff, 0xffa860, .12) : c & 0xffffff);
                }
            if (!d.Notes || !v.MascotRests) return;
            for (int k = 0; k < 2; k++)
            {
                double q = (tick * .006 + k / 2.0) % 1, a = Math.Min(1, q / .1) * Math.Min(1, (1 - q) / .4);
                int nx = x0 + w + (int)(Math.Sin(q * 8 + k * 3) * 3) + k * 4, ny = feet - 4 - (int)(q * 22);
                Box(nx + 2, ny - 3, 1, 4, 0x5a4468, a); Box(nx + 3, ny - 3, 1, 1, 0x5a4468, a); Box(nx, ny, 2, 2, 0x5a4468, a);
            }
        }

        /// Three pieces on a skewer.
        void Dango(int x, int y, int left)
        {
            int[] c = { 0x8ab870, 0xfbf4e4, 0xf4a8c0 };
            for (int i = 0; i < 9; i++) Dot(x + i, y - i / 2, 0xc89a60);
            for (int i = 0; i < left; i++) Box(x + 1 + i * 3, y - 1 - i - (i > 0 ? 1 : 0), 3, 3, c[i]);
        }

        void Fog(Thing t, EffectDef e)
        {
            double k = 0;
            foreach (Person p in v.People) if (p.State == Doing.Acting && p.Slot != null && p.Slot.Thing == t) k = Math.Max(k, Math.Min(1, p.Time / 14));
            if (k <= 0) return;
            int x0 = t.X + e.X, y0 = v.Place.Floor + e.Y;
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 12; x++)
                    if (Threshold(x0 + x, y0 + y) < k * (.35 + .5 * y / 24)) Dot(x0 + x, y0 + y, 0xf4f8fc, .75);
            if (k < 1) return;
            // somebody drew a heart on the glass
            Dot(x0 + 7, y0 + 7, 0xd06070); Dot(x0 + 9, y0 + 7, 0xd06070); Box(x0 + 7, y0 + 8, 3, 1, 0xd06070); Dot(x0 + 8, y0 + 9, 0xd06070);
        }
    }
}
