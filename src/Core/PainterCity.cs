using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// Lights, vehicles and small props of the travel places.
    public partial class Painter
    {
        void Aurora()
        {
            Picture a = v.Place.Aurora;
            if (a == null) return;
            double power = v.AuroraPower;
            for (int x = 0; x < W; x++)
            {
                double wave = .5 + .5 * Math.Sin(x * .035 + v.Seconds * .5) * Math.Sin(x * .013 - v.Seconds * .31), k = wave * .22 + power * (.35 + .4 * wave);
                if (k < .03) continue;
                for (int y = 0, at = x; y < v.Place.Floor; y++, at += W)
                {
                    int c = a.Px[at], q = (c >> 24) & 255;
                    if (q < 8) continue;
                    double m = k * q / 200;
                    int f = Frame[at], r = ((f >> 16) & 255) + (int)(((c >> 16) & 255) * m), g = ((f >> 8) & 255) + (int)(((c >> 8) & 255) * m), b = (f & 255) + (int)((c & 255) * m);
                    Frame[at] = Math.Min(r, 255) << 16 | Math.Min(g, 255) << 8 | Math.Min(b, 255);
                }
            }
        }

        /// Late at night the houses of the valley go dark one by one.
        void Windows()
        {
            List<List<double[]>> all = v.Place.Windows;
            if (all.Count == 0) return;
            double h = v.Now.TimeOfDay.TotalHours, late = h >= 22.5 ? (h - 22.5) / 4 : h < 5.5 ? Math.Min(1, (h + 1.5) / 4) : h < 7 ? (7 - h) / 1.5 : 0;
            int limit = (int)(late * 88);
            for (int i = 0; i < all.Count; i++)
                if (Hash(i, 31) % 100 < limit) foreach (double[] w in all[i]) Box(w[0], w[1], (int)w[2], (int)w[3], 0x3a2c54);
        }

        void Clips()
        {
            foreach (Village.Clip c in v.Clips)
            {
                ClipDef d = c.Def;
                Picture p = Scatter ? d.Scatter : d.Grid;
                int f = c.Tapped >= 0 ? d.Frames + (int)(c.Tapped * d.Fps) % d.Tap : (int)(v.Seconds * d.Fps) % d.Frames;
                for (int y = 0; y < p.H; y++) for (int x = 0; x < d.W; x++) Dot(d.X + x, d.Y + y, p.Px[y * p.W + f * d.W + x] & 0xffffff);
            }
        }

        /// Every evening at eight, for ten minutes.
        void Lasers()
        {
            if (v.Place.Lasers.Count == 0 || v.LaserTime <= 0 && (v.Now.Hour != 20 || v.Now.Minute >= 10)) return;
            for (int i = 0; i < v.Place.Lasers.Count; i++)
            {
                double[] l = v.Place.Lasers[i];
                double a = -Math.PI / 2 + .6 * Math.Sin(v.Seconds * (.5 + i * .07) + i * 1.7);
                for (int q = 8; q < 190; q++)
                {
                    int x = (int)(l[0] + Math.Cos(a) * q), y = (int)(l[1] + Math.Sin(a) * q);
                    if (y < 0) break;
                    double k = .7 * (1 - q / 190.0);
                    if (x >= 0 && x < W && near[y * W + x] == 1) continue;
                    Dot(x, y, (int)l[2], k);
                    Dot(x + 1, y, (int)l[2], k * .45);
                }
            }
        }

        /// The lights on the bridge come on one after another at dusk.
        void Bulbs()
        {
            int n = v.Place.Bulbs.Count;
            if (n == 0) return;
            double h = v.Hour, share = h >= 9 && h < 17.3 ? 0 : h >= 17.3 && h < 18.3 ? h - 17.3 : h >= 7 && h < 9 ? Math.Max(0, 8 - h) : 1;
            if (v.Settings.PreviewTime == "dusk") share = 1;
            for (int i = 0; i < n * share; i++)
            {
                int x = (int)v.Place.Bulbs[i][0], y = (int)v.Place.Bulbs[i][1];
                double k = .8 + .2 * Math.Sin(v.Seconds * 1.1 + i * 2.3);
                Dot(x, y, 0xfff0c0, k);
                Dot(x - 1, y, 0xffc870, k * .35); Dot(x + 1, y, 0xffc870, k * .35); Dot(x, y - 1, 0xffc870, k * .35); Dot(x, y + 1, 0xffc870, k * .35);
            }
        }

        /// The top of the tower wears the colours of the day.
        void Beacon()
        {
            int[] colors;
            double[] b = v.Place.Beacon;
            if (b == null || v.Phase == "day" || !v.Place.BeaconDays.TryGetValue(v.Now.Month + "-" + v.Now.Day, out colors)) return;
            for (int y = 0; y < b[3]; y++)
                for (int x = -9; x < b[2] + 9; x++)
                {
                    int px = (int)b[0] + x, py = (int)b[1] + y, at = py * W + px;
                    if (px < 0 || px >= W) continue;
                    int c = Frame[at], color = colors[(int)(y * colors.Length / b[3])], lum = ((c >> 16) & 255) + ((c >> 8) & 255) + (c & 255);
                    if (x >= 0 && x < b[2] && lum > 560) Frame[at] = Mix(color, 0xffffff, .2);
                    else { double d = 1 - Math.Abs(x - b[2] / 2) / (b[2] / 2 + 9); Frame[at] = Mix(c, color, d * .3 * Math.Sin(Math.PI * y / b[3])); }
                }
        }

        static readonly string[] Horse = { ".......hh.", "......hhhh", "o..rrohh.h", "ohhhhhhh..", "ohhhhhhh..", ".h.h..h.h.", ".h......h." };

        void Carousel(Thing t)
        {
            SpinDef s = t.Def.Spin;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < s.Colors.Length; i++)
                {
                    double a = v.SpinAngle(t, i), c = Math.Cos(a);
                    if (c >= 0 != (pass == 1)) continue;
                    int cx = M.Round(t.X + s.Cx + Math.Sin(a) * s.Rx), feet = M.Round(v.Place.Floor + t.Y + s.Cy + 3 + v.SpinBob(i)) - (pass == 0 ? 2 : 0), dir = pass == 1 ? 1 : -1;
                    double dim = pass == 0 ? .35 : 0;
                    Box(cx, v.Place.Floor + t.Y - 23, 1, 21 - (pass == 0 ? 2 : 0), Mix(0xe8b04c, 0x8a6a5a, dim));
                    for (int y = 0; y < Horse.Length; y++)
                        for (int x = 0; x < 10; x++)
                        {
                            char k = Horse[y][dir > 0 ? x : 9 - x];
                            if (k != '.') Dot(cx - 4 + x, feet - Horse.Length + y, Mix(k == 'r' ? 0xd8504c : k == 'o' ? 0x5a4038 : s.Colors[i], 0x6a5058, dim));
                        }
                    foreach (Person p in v.People) if (p.State == Doing.Riding && p.Ride == t && (int)p.RideAt == i) { p.Dir = dir; Person(p); }
                    if (v.Dog != null && v.Dog.State == DogDoing.Riding && v.Dog.Ride == t && (int)v.Dog.RideAt == i) { v.Dog.Dir = dir; Dog(); }
                    foreach (Cat q in v.Cats) if (q.State == CatDoing.Riding && q.Ride == t && (int)q.RideAt == i) { q.Dir = dir; StrayCat(q); }
                }
        }

        void Riders(Thing t)
        {
            foreach (Person p in v.People) if (p.State == Doing.Riding && p.Ride == t) Person(p);
            if (v.Dog != null && v.Dog.State == DogDoing.Riding && v.Dog.Ride == t) Dog();
            foreach (Cat c in v.Cats) if (c.State == CatDoing.Riding && c.Ride == t) StrayCat(c);
        }

        void Vehicle(Thing t)
        {
            Placed s = t.Def.Sprite;
            int x0 = t.X + (int)t.Dx, y0 = v.Place.Floor + t.Y + (int)t.Dy;
            int wide = s.Image.W / s.Frames, col = s.Frames > 1 ? (int)(Math.Abs(t.Dx) / 4) % s.Frames : 0;
            Stamp(s.Image, col * wide, wide, s.Image.H, x0 + s.X, y0 + s.Y, false, H);
            Riders(t);
            if (t.Def.Front != null) Paste(Frame, t.Def.Front.Image, x0 + t.Def.Front.X, y0 + t.Def.Front.Y, false);
            foreach (EffectDef e in t.Def.Effects)
            {
                int x = x0 + e.X, y = y0 + e.Y;
                if (e.Kind == "spark" && !t.Stopped && (int)(tick / 5) % 23 == 0) { Box(x - 1, y - 1, 3, 2, 0xd8f8ff); Dot(x - 3, y + 1, 0xa0f0ff); Dot(x + 3, y, 0xa0f0ff); }
                if (e.Kind == "burner" && !t.Stopped && v.Seconds % 5 < 1.6)
                {
                    int tall = 4 + (int)(tick / 5) % 2;
                    Halo(x, y, 18, 0xffc060, .35);
                    for (int q = 0; q < tall; q++) Box(x - (q < 2 ? 1 : 0), y - q, q < 2 ? 3 : 1, 1, q < 2 ? 0xfff3c0 : 0xfcc95a);
                }
                if (e.Kind != "headlight") continue;
                for (int q = 0; q < 26; q++) for (int j = -1 - q / 5; j <= 1 + q / 4; j++) Dot(x + q, y + j, 0xfff0b0, .4 * (1 - q / 26.0) * ((q + j) % 2 == 0 ? 1 : .6));
            }
        }

        void Shade(double x, int feet, int w) { Box(x + 1, feet + 1, w, 1, 0x10204a, .4); }

        void Bread(int x, int y, int size) { Box(x, y, size, 2, 0xd89848); Box(x, y, size, 1, 0xf0c078); for (int i = 1; i < size; i += 3) Dot(x + i, y, 0xb87434); }

        void DogThings(Dog d, int x0, int feet)
        {
            int nose = d.Dir > 0 ? x0 + 10 : x0 + 3;
            if (v.Baguette == 2) Bread(nose - v.BaguetteSize / 2, feet - 4, v.BaguetteSize);
            if (v.DogPetal) { Box(x0 + 5, feet - 6, 2, 1, 0xf4b4cc); Dot(x0 + 6, feet - 7, 0xf8d0e0); }
            int mx = x0 + 6, my = feet - 16 + (int)(tick / 24) % 2;
            if (v.DogMark == "?") { Box(mx, my, 3, 1, 0xfff4d0); Dot(mx + 3, my + 1, 0xfff4d0); Box(mx + 1, my + 2, 2, 1, 0xfff4d0); Dot(mx + 1, my + 3, 0xfff4d0); Dot(mx + 1, my + 5, 0xfff4d0); }
            else if (v.DogMark == "heart") { Dot(mx, my + 1, 0xe86078); Dot(mx + 2, my + 1, 0xe86078); Box(mx, my + 2, 3, 1, 0xe86078); Dot(mx + 1, my + 3, 0xe86078); }
        }

        void Tumble(Picture image, int sx, int w, int h, int x0, int y0, int turn)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int c = image.Px[y * image.W + sx + x];
                    if (((uint)c >> 24) <= 128) continue;
                    int a = x - w / 2, b = y - h + 3;
                    for (int q = 0; q < turn; q++) { int k = a; a = -b; b = k; }
                    Dot(x0 + w / 2 + a, y0 + h - 1 - (turn == 1 ? 3 : turn == 2 ? 1 : 6) + b, c & 0xffffff);
                }
        }
    }
}
