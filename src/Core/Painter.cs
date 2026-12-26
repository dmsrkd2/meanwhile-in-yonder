using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// Paints a village into a 480x320 frame. Row 300 is the floor, screens show the lower part.
    public partial class Painter
    {
        public const int W = 480, H = 320;
        const int Ink = 0x2a2438;
        public readonly int[] Frame = new int[W * H];
        public bool Scatter;
        public double HoverX = double.NaN;
        public bool SignLit;
        /// How strongly the signpost glows by itself, before it was ever opened.
        public double SignCalls;

        static readonly double[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        static readonly string[] FireRows = { "....a....", "....a....", "...ab....", "..aabba..", "..abcba..", ".abbccba.", ".abcccba.", "..bcdcb.." };
        static readonly int[] FireColors = { 0xe2572f, 0xf58a3a, 0xfcc95a, 0xfff3c0 };
        static readonly int[] FireSway = { 0, 1, 0, -1 };
        static readonly int[][] Scarves =
        {
            new[] { 0xb8433f }, new[] { 0x4f7a86 }, new[] { 0xd8a24c }, new[] { 0x6f8f5c }, new[] { 0x8a6aa0 }, new[] { 0xc86a4a, 0xf0dcc0 },
            new[] { 0x3f5a8a, 0xe4e0ee }, new[] { 0xc87a94 }, new[] { 0x4a6a54, 0xd8a24c }, new[] { 0xe4d8c4 }, new[] { 0x7a4a3c, 0xc86a7a }, new[] { 0x2f6f74, 0xf0dcc0 }
        };

        struct Flake { public double X, Y, V, P; public bool Big; }

        readonly Library lib;
        readonly int[] still = new int[W * H];
        readonly byte[] near = new byte[W * H];
        readonly Dictionary<string, int[]> composed = new Dictionary<string, int[]>();
        readonly Flake[] flakes = new Flake[95];
        readonly int[] cold = new int[3], warm = new int[3], ball = new int[4], ballWarm = new int[4];
        readonly double[] glow = new double[W];
        string stillKey = "";
        Village v;
        double tick, night, stillNight;

        public Painter(Library l, Random random)
        {
            lib = l;
            for (int i = 0; i < flakes.Length; i++)
                flakes[i] = new Flake { X = random.NextDouble() * W, Y = random.NextDouble() * H, V = .18 + random.NextDouble() * .3, P = random.NextDouble() * 6, Big = random.NextDouble() < .13 };
        }

        public static int Mix(int a, int b, double k)
        {
            if (k <= 0) return a;
            if (k >= 1) return b;
            int q = (int)(k * 256), r = (a >> 16) & 255, g = (a >> 8) & 255, l = a & 255;
            r += (((b >> 16) & 255) - r) * q >> 8;
            g += (((b >> 8) & 255) - g) * q >> 8;
            l += ((b & 255) - l) * q >> 8;
            return r << 16 | g << 8 | l;
        }

        // still layer
        double Threshold(int x, int y)
        {
            if (Scatter) return (lib.Scatter.Px[(y % lib.Scatter.H) * lib.Scatter.W + x % lib.Scatter.W] & 255) / 256.0;
            return Bayer[(y & 3) * 4 + (x & 3)] / 16;
        }

        void Paste(int[] to, Picture p, int x0, int y0, bool block)
        {
            for (int y = Math.Max(0, -y0); y < p.H && y0 + y < H; y++)
                for (int x = Math.Max(0, -x0); x < p.W && x0 + x < W; x++)
                {
                    int c = p.Px[y * p.W + x];
                    if (((uint)c >> 24) < 128) continue;
                    int at = (y0 + y) * W + x0 + x;
                    to[at] = c & 0xffffff;
                    if (block) near[at] = 1;
                }
        }

        static bool On(Thing t) { return t.Lit && (t.Toggled || !t.HasTag("lamp")); }
        /// Boxes and piles that stand on top of the snow.
        static bool OnSnow(Thing t) { return t.HasTag("wood") || t.HasTag("lanterns"); }
        static bool Still(Thing t) { return t.Def.Layer == "back" && t.Def.Sprite != null && !OnSnow(t); }

        /// Background, objects and dithered light for one time of day.
        int[] Compose(string time)
        {
            int[] done;
            if (composed.TryGetValue(time, out done)) return done;
            var a = new int[W * H];
            Picture bg = lib.Background(v.Place, time, Scatter);
            for (int i = 0; i < a.Length; i++) a[i] = bg.Px[i] & 0xffffff;
            foreach (Thing t in v.Things)
            {
                if (!Still(t)) continue;
                Placed part = (!t.Lit || !t.Toggled) && t.Def.Off != null ? t.Def.Off : t.Def.Sprite;
                Paste(a, part.Image, t.X + part.X, v.Place.Floor + t.Y + part.Y, true);
            }
            double power;
            if (!v.Place.Light.TryGetValue(time, out power)) power = 1;
            var light = new double[W * H];
            foreach (Thing t in v.Things)
                foreach (double[] l in On(t) ? t.Def.Lights : t.Def.OffLights)
                {
                    double cx = t.X + l[0], cy = v.Place.Floor + t.Y + l[1], r = l[2];
                    for (int y = Math.Max(0, (int)(cy - r)); y < Math.Min(H, cy + r + 1); y++)
                        for (int x = Math.Max(0, (int)(cx - r)); x < Math.Min(W, cx + r + 1); x++)
                        {
                            double dx = x - cx, dy = (y - cy) * 1.25, k = (1 - Math.Sqrt(dx * dx + dy * dy) / r) * l[3];
                            if (k > light[y * W + x]) light[y * W + x] = k;
                        }
                }
            for (int i = 0; i < a.Length; i++)
            {
                double q = Math.Floor(light[i] * power * 5 + Threshold(i % W, i / W) * .9) / 5;
                if (q <= 0) continue;
                double r = (a[i] >> 16) & 255, g = (a[i] >> 8) & 255, b = a[i] & 255, dark = 1.15 - (r + g + b) / 765;
                r += q * 1.15 * (r * .6 + 16) * dark;
                g += q * .55 * (g * .6 + 16) * dark;
                b += q * .12 * (b * .6 + 16) * dark - q * 16;
                a[i] = (int)M.Clamp(r, 0, 255) << 16 | (int)M.Clamp(g, 0, 255) << 8 | (int)M.Clamp(b, 0, 255);
            }
            foreach (Thing t in v.Things)
                if (Still(t) && On(t) && t.Def.Glow != null) Paste(a, t.Def.Glow.Image, t.X + t.Def.Glow.X, v.Place.Floor + t.Y + t.Def.Glow.Y, false);
            composed[time] = a;
            return a;
        }

        int composedLights = -1;
        string composedFor = "";

        void PrepareStill()
        {
            string owner = v.Place.Id + Scatter;
            if (composedFor != owner || composedLights != v.LightVersion)
            {
                composed.Clear();
                Array.Clear(near, 0, near.Length);
                if (v.Place.Depth != null) for (int i = 0; i < near.Length; i++) near[i] = (byte)((v.Place.Depth.Px[i] & 255) < 50 ? 1 : (v.Place.Depth.Px[i] & 255) < 150 ? 2 : 0);
                composedFor = owner;
                composedLights = v.LightVersion;
                stillKey = "";
            }
            string from, to;
            double k = v.Blend(out from, out to);
            if (v.Place.Showers > 0 && v.Wet > 0) { to = "rain"; k = Math.Floor(v.Wet * 30) / 30; }
            string key = from + to + k;
            if (key == stillKey) return;
            stillKey = key;
            int[] a = Compose(from), b = Compose(to);
            for (int i = 0; i < still.Length; i++) still[i] = Mix(a[i], b[i], k);
            waterTint = Mix(At(v.Place.Tints, from, v.Place.WaterTint), At(v.Place.Tints, to, v.Place.WaterTint), k);
            waterGlint = Mix(At(v.Place.Glints, from, v.Place.Glint), At(v.Place.Glints, to, v.Place.Glint), k);
            stillNight = (from == "night" ? 1 - k : 0) + (to == "night" ? k : 0);
            night = from == "day" ? to == "day" ? 0 : k : to == "day" ? 1 - k : 1;
            GroundTone g, h;
            if (!v.Place.Ground.TryGetValue(from, out g) || !v.Place.Ground.TryGetValue(to, out h)) return;
            for (int i = 0; i < 3; i++) { cold[i] = Mix(g.Cold[i], h.Cold[i], k); warm[i] = Mix(g.Warm[i], h.Warm[i], k); }
            for (int i = 0; i < 4; i++) { ball[i] = Mix(g.Ball[i], h.Ball[i], k); ballWarm[i] = Mix(g.BallWarm[i], h.BallWarm[i], k); }
        }

        // small drawing helpers
        public void Dot(int x, int y, int c) { if (x >= 0 && x < W && y >= 0 && y < H) Frame[y * W + x] = c; }
        public void Dot(int x, int y, int c, double a) { if (x >= 0 && x < W && y >= 0 && y < H) Frame[y * W + x] = Mix(Frame[y * W + x], c, a); }
        public void Box(double x, double y, int w, int h, int c) { int x0 = M.Round(x), y0 = M.Round(y); for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) Dot(x0 + i, y0 + j, c); }
        public void Box(double x, double y, int w, int h, int c, double a) { int x0 = M.Round(x), y0 = M.Round(y); for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) Dot(x0 + i, y0 + j, c, a); }

        public void Paint(Village village, double dt)
        {
            v = village;
            tick = v.Seconds * 60;
            PrepareStill();
            Array.Copy(still, Frame, Frame.Length);
            Aurora();
            Galaxy();
            Moon();
            Floats();
            Windows();
            Clips();
            Lasers();
            Bulbs();
            Beacon();
            Dial();
            Wheel();
            Mills();
            Bell();
            Sun();
            Train();
            RailTrain();
            Star();
            Tiger();
            Movers("far");
            Mascot(true);
            Awning();
            TreeLights();
            Effects("smoke");
            Effects("sled");
            Fox();
            Thing fire = v.Fire;
            double power = fire == null ? 0 : fire.Lit ? 1 : .25, reach = 92 + (v.FirePower - 1) * 26;
            for (int x = 0; x < W; x++)
            {
                double y = v.Snow == null ? 0 : v.Snow.Top[x] * 1.2, dx = fire == null ? 999 : x - fire.X;
                glow[x] = M.Clamp(1 - Math.Sqrt(dx * dx + y * y) / reach, 0, 1) * Math.Max(power, Math.Min(1, v.FirePower - 1));
            }
            foreach (Thing t in v.Things) if (OnSnow(t)) Paste(Frame, t.Def.Sprite.Image, t.X + t.Def.Sprite.X, v.Place.Floor + v.Rest(t) + t.Def.Sprite.Y, false);
            Kennel();
            foreach (Thing t in v.Things) if (t.Def.Spin != null) Carousel(t);
            foreach (Thing t in v.Things) if (t.Def.Layer == "air") Vehicle(t);
            Movers("walk");
            Couple();
            Cake();
            foreach (Cat c in v.Cats) if (c.State <= CatDoing.Walk) StrayCat(c);
            foreach (Person p in v.People) if (p.Lane < 4 && OnGround(p)) Person(p);
            foreach (Person p in v.People) if (p.Lane >= 4 && OnGround(p)) { Shade(p.X, p.BaseY(v), 9); Person(p); }
            if (v.Dog != null && v.Dog.State != DogDoing.Held && v.Dog.State != DogDoing.Flying && v.Dog.State != DogDoing.Aboard && v.Dog.State != DogDoing.Riding && !(v.Dog.State == DogDoing.Swim && v.Dog.Time < 2.6)) { if (v.Dog.Lane >= 4) Shade(v.Dog.X, (int)v.Dog.FeetY(v), 10); Dog(); }
            foreach (Thing t in v.Things) if (t.Def.Layer == "ride") Vehicle(t);
            if (v.Place.Mascot != null && v.Place.Mascot.Layer == "walk") Mascot(false);
            foreach (Thing t in v.Things) foreach (EffectDef e in t.Def.Effects) if (e.Kind == "fog") Fog(t, e);
            Birds();
            Newcomer();
            Effects("fire");
            if (v.Snow != null) Ground();
            if (v.Leaves != null) Leaves();
            if (v.Place.Mascot != null && v.Place.Mascot.Layer == "lane") Mascot(false);
            foreach (Thing t in v.Things) if (t.Def.Layer == "front") Paste(Frame, t.Def.Sprite.Image, t.X + t.Def.Sprite.X, v.Place.Floor + t.Y + t.Def.Sprite.Y, false);
            foreach (Person p in v.People) if (p.State == Doing.Acting && p.Action.Effect == "rod") Rod(p);
            if (v.Snow != null) Balls();
            if (v.Place.WetStreet) WetStreet();
            else if (v.Place.WaterTint != 0) Water();
            Movers("water");
            Movers("ice");
            if (v.Place.Mascot != null && v.Place.Mascot.Layer == "ice") Mascot(false);
            foreach (Thing t in v.Things) if (t.Def.Layer == "street") Vehicle(t);
            PaperBoat();
            foreach (Person p in v.People) if (p.State == Doing.Swimming && p.Time < 3) Person(p);
            if (v.Dog != null && v.Dog.State == DogDoing.Swim && v.Dog.Time < 2.6) Dog();
            if (v.Place.Rain || v.Wet > 0) Rain(dt);
            Petals();
            Wind();
            if (v.Snow != null) Flakes(dt);
            if (v.Leaves != null) foreach (Leaf l in v.Leaves.Air) Box((int)l.X, (int)l.Y, Math.Sin(l.Turn * 1.7) > -.2 ? 2 : 1, 1, l.Color);
            Logs();
            Lanterns();
            foreach (Bit b in v.Bits) Dot((int)b.X, (int)b.Y, b.Color);
            foreach (Person p in v.People) { if (InAir(p)) Person(p); if (p.LosesHat) Hat(p); }
            if (v.Dog != null && (v.Dog.State == DogDoing.Held || v.Dog.State == DogDoing.Flying)) Dog();
            foreach (Cat c in v.Cats) if (c.State == CatDoing.Held || c.State == CatDoing.Flying) StrayCat(c);
            if (SignLit) LightSign(.28);
            else if (SignCalls > 0) LightSign(SignCalls);
        }

        static bool OnWater(Person p) { return p.OnBoard; }
        static bool OnGround(Person p) { return !OnWater(p) && !InAir(p) && p.State != Doing.Riding && !(p.State == Doing.Swimming && p.Time < 3); }
        static bool InAir(Person p) { return p.State == Doing.Held || p.State == Doing.Flying; }

        void Sun()
        {
            if (!v.Sunrise) return;
            double up = M.Clamp((v.Hour - 6.4) / 2.4, 0, 1);
            int cx = (int)v.Place.Sunrise[0];
            double cy = v.Place.Sunrise[1] + 12 - up * 46;
            for (int y = Math.Max(0, (int)cy - 40); y < Math.Min(H, cy + 40); y++)
                for (int x = cx - 60; x < cx + 60; x++)
                {
                    if (x < 0 || x >= W || near[y * W + x] != 0) continue;
                    double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d < 9.4) Dot(x, y, 0xfff4d8);
                    else if (d < 40) { double k = Math.Floor((1 - (d - 9) / 31) * 5 + Threshold(x, y)) / 5; Dot(x, y, 0xffe2b0, k * .6); }
                }
        }

        double TrackY(double x)
        {
            List<double[]> t = v.Place.Track;
            for (int i = 1; i < t.Count; i++)
                if (x <= t[i][0]) return t[i - 1][1] + (t[i][1] - t[i - 1][1]) * M.Clamp((x - t[i - 1][0]) / (t[i][0] - t[i - 1][0]), 0, 1);
            return t[t.Count - 1][1];
        }

        void Train()
        {
            if (double.IsNaN(v.TrainX)) return;
            int head = (int)v.TrainX;
            bool day = v.Phase == "day";
            for (int i = 0; i < 66; i++)
            {
                int x = head - i, car = i % 13;
                if (x < 0 || x >= W || car == 12) continue;
                int y = (int)TrackY(x);
                for (int j = 0; j < 5; j++)
                {
                    if (i == 0 && j < 2) continue;
                    int at = (y - 4 + j) * W + x;
                    if (near[at] == 1) continue;
                    bool window = j == 1 && car % 3 != 2 && car > 0 && i > 2;
                    int c = window ? 0xf2c878 : j == 0 ? 0x5a5a7c : 0x2c2c4a;
                    Frame[at] = day ? Mix(Frame[at], c, .5) : c;
                }
            }
            for (int k = 1; k < 9; k++)
            {
                int x = head + k;
                if (x < 0 || x >= W) continue;
                int at = ((int)TrackY(x) - 2) * W + x;
                if (near[at] != 1) Frame[at] = Mix(Frame[at], 0xffe8a8, .55 - k * .06);
            }
        }

        void TreeLights()
        {
            if (!v.TreeLights) return;
            int[] colors = { 0xffd98a, 0xe8846a, 0xffd98a, 0x9cc8d8 };
            int n = 0;
            Thing house = v.Kennel;
            foreach (double[] t in v.Place.Trees)
            {
                int h = (int)t[1], top = v.Place.Floor - h;
                for (int j = 6; j < h - 4; j += 4)
                {
                    int w = Math.Min((int)(j % 7 * .9) + 1 + j / 7, h / 4 + 1), x = (int)t[0] + (int)(w * .8 * Math.Sin(j * 1.9));
                    double a = .62 + .38 * Math.Sin(v.Seconds * .9 + n * 2.1);
                    if (house != null && Math.Abs(x - house.X - 12) < 14 && top + j > v.KennelFloor - 23) { n++; continue; }
                    Dot(x, top + j, colors[n++ % 4], a);
                    Dot(x - 1, top + j, 0xf0a860, a * .16);
                    Dot(x + 1, top + j, 0xf0a860, a * .16);
                    Dot(x, top + j - 1, 0xf0a860, a * .16);
                    Dot(x, top + j + 1, 0xf0a860, a * .16);
                }
                Dot((int)t[0], top - 1, 0xffecb8);
            }
        }

        void Effects(string kind)
        {
            foreach (Thing t in v.Things)
                foreach (EffectDef e in t.Def.Effects)
                {
                    if (e.Kind != kind) continue;
                    if (kind == "sled")
                    {
                        if (!v.People.Exists(delegate(Person p) { return p.State == Doing.Acting && p.Slot != null && p.Slot.Thing == t; })) Sled(t.X + e.X, (int)v.FloorAt(t.X + e.X + 5));
                        continue;
                    }
                    double x = t.X + t.Dx + e.X, y = v.Place.Floor + t.Y + t.Dy + e.Y;
                    if (kind == "smoke" && t.Lit)
                        for (int i = 0; i < 9; i++)
                        {
                            double z = (i + tick * .012) % 9;
                            Box(x + Math.Sin(z * .8 + tick * .004) * 1.8 + z * .3, y - z * 3.2, 2, 2, night > .5 ? 0xa8a6c8 : 0xf0eeea, .5 * (1 - z / 9) * Math.Min(1, z * 2));
                        }
                    else if (kind == "fire") { BigFire((int)x, (int)y); if (v.FirePower < 1.05 || !t.Lit) Fire((int)x, (int)y, t.Lit || v.FirePower > 1.05); }
                    else if (kind == "lantern") Lantern((int)x, (int)y);
                }
        }

        void Fire(int x, int y, bool lit)
        {
            int phase = (int)(tick / 8) % 4;
            if (!lit)
            {
                for (int k = 0; k < 4; k++) Box(x - 3 + k * 2, y - 2 - k % 2, 2, 1, ((int)(tick / 50) + k) % 2 == 0 ? 0xe2572f : 0xa83e30);
                return;
            }
            for (int j = 0; j < FireRows.Length; j++)
            {
                if (j == 0 && phase % 2 == 1) continue;
                for (int i = 0; i < 9; i++)
                    if (FireRows[j][i] != '.') Dot(x - 4 + i + (j < 3 ? FireSway[phase] : 0), y - 10 + j, FireColors[FireRows[j][i] - 'a']);
            }
            for (int k = 0; k < 3; k++)
            {
                double q = (tick * .008 + k / 3.0) % 1;
                Box(x + Math.Sin(q * 7 + k * 2) * 3, y - 11 - q * 18, 1, 1, q < .7 ? 0xf5a04a : 0xa8644a, q < .7 ? 1 : .6);
            }
        }

        void Lantern(int cx, int cy)
        {
            for (int y = cy - 16; y <= cy + 16; y++)
                for (int x = cx - 20; x <= cx + 20; x++)
                {
                    double k = 1 - Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / 20;
                    if (k > 0) Dot(x, y, 0xffb860, k * k * .5);
                }
            Box(cx - 1, cy - 2, 3, 3, 0xffdc8a);
        }

        void Fox()
        {
            if (double.IsNaN(v.FoxX)) return;
            Picture f = v.FoxSits ? lib.FoxSit : lib.Fox;
            int x0 = (int)v.FoxX, y0 = (int)v.FloorAt(x0 + 6) - f.H + 1;
            bool step = !v.FoxSits && (int)(tick / 9) % 2 == 0;
            for (int y = 0; y < f.H; y++)
                for (int x = 0; x < f.W; x++)
                {
                    int c = f.Px[y * f.W + (v.FoxDir > 0 ? x : f.W - 1 - x)];
                    if (((uint)c >> 24) < 128 || step && y == f.H - 1 && x % 4 < 2) continue;
                    c &= 0xffffff;
                    if (c == Ink && (int)(tick / 10) % 23 == 0) c = 0xb8602e;
                    Dot(x0 + x, y0 + y, Mix(c, 0x3a3658, night * .3 * (1 - glow[M.Clamp(x0, 0, W - 1)])));
                }
        }

        void Newcomer()
        {
            if (v.ArrivedToday == "" || v.Snow == null || v.Fire == null) return;
            for (int x = W - 4, i = 0; x > v.Fire.X + 44; x -= 5, i++)
                if (v.Snow.CapAt(x) > 2) { Dot(x, v.Snow.Surface(x) - 1, 0, 0); marks.Add(x); }
            Placed s = lib.Suitcase == null ? null : lib.Suitcase.Sprite;
            int at = v.Fire.X + 39;
            if (s != null) Paste(Frame, s.Image, at + s.X, (int)v.FloorAt(at + 3) + s.Y + 1, false);
        }
        readonly List<int> marks = new List<int>();

        // people
        void Person(Person p)
        {
            if (p.State == Doing.Inside) return;
            int col;
            string pose = p.Pose;
            if (!lib.Poses.TryGetValue(pose, out col)) return;
            int feet = p.BaseY(v), x0 = M.Round(p.X), y0 = feet - 16 - (int)p.Hop;
            bool party = v.Party && p.Turn == 0 && !p.Gat && !p.LosesHat && Upright(pose);
            bare = party;
            Figure(p.Def.Row, col, x0, y0, p.Dir, p.Turn, p.Gat);
            bare = false;
            if (party) PartyHat(p, col, x0, y0);
            Umbrella(p, x0, feet);
            if (p.State == Doing.Scene && pose == "doze") Rising(p, x0, feet, true);
            if (v.Dumplings > 0 && p.State == Doing.Scene) Dango(x0 + 6, y0 + (pose == "sip" ? 9 : 12), v.Dumplings);
            if (v.Baguette == 1 && p.State == Doing.Scene) Bread(p.Dir > 0 ? x0 + 6 : x0 - 6, feet - 7, v.BaguetteSize);
            if (InAir(p) && p.Carried == "notes") Rising(p, x0, feet, false);
            if (p.State == Doing.Flopped && p.Frozen == "read" && p.Time < p.Up + .5) { Box(x0 + (p.Dir < 0 ? -6 : 13), feet, 5, 1, 0xf4efe4); Dot(x0 + (p.Dir < 0 ? -4 : 15), feet, 0x8a7a6a); }
            if (p.SnowHat > 0) Box(x0 + 1, feet - (p.Def.Has("small") && !p.Seated ? 9 : 10), v.Leaves != null ? 3 : 4, 1, v.Leaves != null ? v.Place.Leaves.Colors[0] : 0xf4f6ff);
            if (p.State != Doing.Acting || p.Gazing) return;
            if (p.Look > 0 || p.Cheer > 0) return;
            double beat = p.Time % p.Action.Cycle;
            Func<int, int, int> at = delegate(int dx, int w) { return p.Dir < 0 ? x0 + 8 - dx - w : x0 + dx; };
            switch (p.Action.Effect)
            {
                case "hammer":
                    if (pose == "stand")
                    {
                        Box(at(7, 5), feet - 5, 5, 1, 0x6a4a3a);
                        Box(at(11, 2), feet - 6, 2, 3, 0x9a9eb8);
                        if (beat < .3) { Dot(at(15, 1), feet - 11, 0xffe0a0); Dot(at(18, 1), feet - 12, 0xfcc95a); }
                    }
                    break;
                case "chop":
                    if (pose == "chop_down")
                    {
                        double q = beat - (p.Action.Cycle - .5);
                        Box(at(8, 1) - q * 14 * p.Dir * -1, feet - 8 + q * q * 30, 1, 2, 0xc49a6c);
                        Box(at(12, 1) + q * 12 * p.Dir, feet - 8 + q * q * 30, 1, 2, 0xa47e5e);
                    }
                    else { Box(at(9, 2), feet - 7, 2, 3, 0xa47e5e); Dot(at(9, 1), feet - 7, 0xc49a6c); }
                    break;
                case "brush":
                    if (pose == "hang") Dot(at(9, 1), feet - 9, (int)(p.Time / 9) % 3 == 0 ? 0xf0c070 : (int)(p.Time / 9) % 3 == 1 ? 0xc88a88 : 0x6a6a9a);
                    Box(at(0, 3), feet - 5, 3, 2, 0x94603c);
                    Dot(at(0, 1), feet - 5, 0xc8433c);
                    Dot(at(1, 1), feet - 5, 0xe8b04c);
                    break;
                case "sweep":
                    int push = pose == "stand" ? 0 : 3;
                    for (int i = 0; i < 9; i++) Dot(at(6 + push * i / 9 + i / 3, 1), feet - 9 + i, 0xa87c4c);
                    Box(at(8 + push, 4), feet - 1, 4, 2, 0xd8b060);
                    Dot(at(8 + push, 1), feet - 1, 0xb08a48);
                    break;
                case "pole":
                    double reach = Math.Sin(p.Time * 2.2) * 1.5;
                    for (int i = 0; i < 26; i++) Box(at(7, 1) + (i * .32 + reach * i / 26) * p.Dir, feet - 9 - i, 1, 1, 0xb08a5c);
                    double drop = p.Time % 14;
                    if (drop < .9 && p.Time > 13) Box(at(15, 3), feet - 33 + drop * drop * 38, 3, 3, 0xe8702c);
                    else if (p.Time > 14) for (int i = 0; i < Math.Min(4, (int)(p.Time / 14)); i++) { Box(at(13 + i * 4, 3), feet - 3, 3, 3, 0xe8702c); Dot(at(14 + i * 4, 1), feet - 4, 0x5c6c3c); }
                    break;
                case "oar":
                    double sway = Math.Sin(p.Time * 1.4) * 3;
                    for (int i = 0; i < 19; i++) Box(x0 + 6 + i * .55 + sway * i / 19, feet - 7 + i, 1, 1, 0xb08a5c);
                    break;
                case "sled":
                    bool towed = pose != "sit";
                    Sled(towed ? x0 + (p.Dir > 0 ? -13 : 10) : x0 - 1, towed ? (int)v.FloorAt(x0 + (p.Dir > 0 ? -8 : 15)) : (int)v.FloorAt(x0 + 4));
                    if (towed) for (int i = 0; i < 4; i++) Dot(p.Dir > 0 ? x0 - 3 + i : x0 + 9 - i, feet - 2 - i / 2, 0x6a4a3a);
                    break;
                case "steam":
                    for (int i = 0; i < 3; i++)
                    {
                        double z = (tick * .011 + i * .33) % 1;
                        Dot(at(6, 1) + (int)Math.Round(Math.Sin(z * 6 + i) * 1.2), feet - 8 - (int)(z * 8), 0xe8e4f0, .7 * (1 - z));
                    }
                    break;
                case "notes":
                case "zzz":
                    Rising(p, x0, feet, p.Action.Effect == "zzz");
                    break;
            }
        }

        void Figure(int row, int col, int x0, int y0, int dir) { Figure(row, col, x0, y0, dir, 0, false); }

        /// Leaves out the figure's own hat, where the paper one goes.
        bool bare;

        /// The red cap becomes a black horsehair hat with a wide brim.
        void Figure(int row, int col, int x0, int y0, int dir, int turn, bool gat)
        {
            int cell = lib.Cell, stride = lib.PeopleSheet.W;
            int[] px = lib.PeopleSheet.Px;
            Head head = bare ? HeadOf(row, col) : new Head();
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    if (head.Hatted && y < head.Base && Math.Abs(x - head.X) < 4) continue;
                    int c = px[(row * cell + y) * stride + col * cell + x];
                    if (((uint)c >> 24) <= 128) continue;
                    int dx = dir < 0 ? 11 - x : x - 4, dy = y, k = c & 0xffffff;
                    if (turn > 0)
                    {
                        // about the middle of the crouching body
                        int a = dx - 4, b = dy - 11;
                        for (int q = 0; q < turn; q++) { int h = a; a = -b; b = h; }
                        dx = a + 4;
                        dy = b + 11;
                    }
                    if (gat && (k == 0xc8433c || k == 0xa4362f || k == 0xa43631))
                    {
                        Dot(x0 + dx, y0 + dy, 0x2a2834);
                        if (k != 0xc8433c) { Dot(x0 + dx - 2, y0 + dy, 0x2a2834); Dot(x0 + dx + 2, y0 + dy, 0x2a2834); }
                        continue;
                    }
                    Dot(x0 + dx, y0 + dy, k);
                }
        }

        void Rising(Person p, int x0, int feet, bool z)
        {
            if (p.Look > 0) return;
            int color = z ? (night > .5 ? 0xc9cee8 : 0x7c86a0) : night > .5 ? 0xffecba : 0x684846;
            for (int k = 0; k < 2; k++)
            {
                double q = (tick * .0055 + k / 2.0) % 1, a = Math.Min(1, q / .1) * Math.Min(1, (1 - q) / .4) * .85;
                double x = x0 + (p.Dir < 0 ? -2 : 8) + Math.Sin(q * 8 + k * 3) * 2.4 + (k > 0 ? 4 : -1), y = feet - 15 - 20 * (1 - Math.Pow(1 - q, 1.6));
                if (z) { Box(x, y, 3, 1, color, a); Box(x + 1, y + 1, 1, 1, color, a); Box(x, y + 2, 3, 1, color, a); }
                else { Box(x + 2, y - 3, 1, 4, color, a); Box(x + 3, y - 3, 1, 1, color, a); Box(x, y, 2, 2, color, a); Box(x + 2, y + 1, 1, 1, color, a); }
            }
        }

        void Rod(Person p)
        {
            int feet = p.BaseY(v), x0 = M.Round(p.X), y = feet - 6, water = v.Place.Floor + 4 + (int)Math.Round(Math.Sin(p.Time * 1.8) * .7);
            if (p.Catch > 0) { Catch(p, x0, y, v.Place.Floor + 4); return; }
            for (int i = 0; i < 15; i++) Box(x0 + 8 + i, y - i * .45, 1, 1, 0xa88a60);
            for (int j = y - 6; j < water; j++) Dot(x0 + 23, j, night > .5 ? 0x9aa2c4 : 0x6c7488, .8);
            Box(x0 + 22, water, 2, 1, 0xe2573c);
        }

        // snow
        void Ground()
        {
            for (int x = 0; x < W; x++)
            {
                int y = v.Snow.Surface(x);
                double n = glow[x];
                int top = Mix(cold[0], warm[0], n), mid = Mix(cold[1], warm[1], n * .75), low = Mix(cold[2], warm[2], n * .7);
                for (int j = y, at = y * W + x; j < H; j++, at += W) Frame[at] = j < y + 2 ? top : j < y + 9 ? mid : low;
                if (x * 7 % 11 < 2) Dot(x, y + 4 + x * 5 % 7, Mix(mid, top, .55));
            }
            foreach (int x in marks) { int y = v.Snow.Surface(x); Dot(x, y, Mix(cold[1], cold[2], .6)); Dot(x + 1, y, Mix(cold[1], cold[2], .6)); }
            marks.Clear();
            if (double.IsNaN(HoverX) || v.Snow.Held != null) return;
            int hx = M.Round(HoverX), hy = v.Snow.Surface(hx);
            Box(hx - 3, hy - 1, 7, 1, Mix(cold[0], 0xffffff, .5));
            Box(hx - 1, hy - 2, 3, 1, Mix(cold[0], 0xffffff, .85));
        }

        void Balls()
        {
            var sorted = new List<Ball>(v.Snow.Balls);
            sorted.Sort(delegate(Ball a, Ball b) { return b.Y.CompareTo(a.Y); });
            foreach (Ball b in sorted) Ball(b);
            foreach (Ball b in sorted) if (v.Snow.IsHead(b)) Snowman(b);
            foreach (Puff p in v.Snow.Puffs) Box((int)p.X, (int)p.Y, p.Size, p.Size, 0xf0f2fb);
        }

        void Ball(Ball b)
        {
            Thing fire = v.Fire;
            int r = Math.Max(2, M.Round(b.R)), light = fire == null || b.X < fire.X ? 1 : -1, cx = M.Round(b.X), cy = M.Round(b.Y);
            double n = glow[M.Clamp(cx, 0, W - 1)], q = r * r + r * .75;
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                {
                    if (x * x + y * y > q) continue;
                    double dx = x - light * r * .32, dy = y + r * .36, d = Math.Sqrt(dx * dx + dy * dy) / r;
                    int k = d > 1.12 ? 0 : d > .84 ? 1 : d > .42 ? 2 : 3;
                    Dot(cx + x, cy + y, Mix(ball[k], ballWarm[k], k < 2 ? n * .8 : n));
                }
            if (r > 4 && b.On == null && v.Snow.Carrying(b) == null)
                for (int i = 0; i < 3; i++)
                    Box(cx + Math.Cos(b.Angle + i * 2.1) * r * .55, cy + Math.Sin(b.Angle + i * 2.1) * r * .55, 2, 1, Mix(ball[1], ballWarm[1], n * .8));
        }

        void Snowman(Ball b)
        {
            Ball m = b.On;
            int r = Math.Max(2, M.Round(b.R)), body = M.Round(m.R), x = M.Round(b.X), y = M.Round(b.Y), my = M.Round(m.Y), eye = y - (r > 4 ? 1 : 0);
            for (int s = -1; s <= 1; s += 2)
            {
                int ax = x + s * (body - 1), len = Math.Max(4, M.Round(body * .7));
                for (int i = 0; i < len; i++) Box(ax + s * i, my - 1 - M.Round(i * .7), 1, 1, 0x5a4038);
                Box(ax + s * (len - 2), my - 2 - M.Round((len - 2) * .7), 1, 1, 0x5a4038);
                Box(ax + s * len, my - 1 - M.Round((len - 2) * .7), 1, 1, 0x5a4038);
            }
            if (r > 4) { Box(x - 2, eye - 1, 1, 2, Ink); Box(x + 2, eye - 1, 1, 2, Ink); Box(x, eye + 1, 3, 1, 0xe8843c); }
            else { Dot(x - 1, eye, Ink); Dot(x + 1, eye, Ink); Box(x, eye + 1, 2, 1, 0xe8843c); }
            if (body > 6) for (int i = 0; i < (body > 9 ? 3 : 2); i++) Dot(x, my - M.Round(body * .32) + i * Math.Max(3, M.Round(body * .32)), Ink);
            if (b.Scarf < 0) return;
            int[] c = Scarves[b.Scarf % Scarves.Length];
            int w = M.Round(r * .8), sy = y + r - 1, tail = Math.Max(3, M.Round(body * .42));
            Box(x - w, sy, w * 2 + 1, 2, c[0]);
            Box(x - w, sy + 2, 3, tail, c[0]);
            if (c.Length > 1)
            {
                for (int i = -w + 1; i <= w; i += 3) Box(x + i, sy, 1, 2, c[1]);
                Box(x - w, sy + 3, 3, 1, c[1]);
                if (tail > 4) Box(x - w, sy + 5, 3, 1, c[1]);
            }
            Dot(x - w, sy + 2 + tail, c[0]);
            Dot(x - w + 2, sy + 2 + tail, c[0]);
            Box(x - w + 3, sy + 1, w * 2 - 2, 1, 0x1a1428, .22);
        }

        void Flakes(double dt)
        {
            int count = 40 + (int)(55 * (.5 + .5 * Math.Sin(v.Now.DayOfYear * 5.1 + v.Now.TimeOfDay.TotalHours * .9)));
            double step = Math.Min(dt, .2) * 60;
            for (int i = 0; i < flakes.Length; i++)
            {
                Flake f = flakes[i];
                f.Y += f.V * step;
                f.X += Math.Sin(tick * .012 + f.P) * .12 * step;
                if (f.X < 0) f.X += W;
                if (f.X >= W) f.X -= W;
                if (f.Y >= v.Snow.Surface(f.X)) { f.Y = -5; f.X = (f.X * 7.31 + 113.7 + i) % W; }
                flakes[i] = f;
                if (i >= count || Sheltered(f.X, f.Y)) continue;
                Box((int)f.X, (int)f.Y, f.Big ? 2 : 1, f.Big ? 2 : 1, 0xf2f4fc, f.Big ? .95 : .7);
            }
        }

        bool Sheltered(double x, double y)
        {
            if (y < v.Place.Floor - 20) return false;
            foreach (Thing t in v.Things)
                foreach (Slot s in t.Slots)
                    if (s.Def.Indoor && t.Def.Sprite != null && x > t.X + 1 && x < t.X + t.Def.Sprite.Image.W - 9) return true;
            return false;
        }

        // water
        void Water()
        {
            int top = v.Place.WaterY, tint = waterTint;
            double t = v.Seconds * 1.4;
            for (int y = H - 1; y >= top; y--)
            {
                int d = y - top, from = Math.Max(0, (int)(top - 5 - d * 2.7));
                double amp = .6 + d * .13, keep = .62 - .012 * d;
                for (int x = 0; x < W; x++)
                {
                    int sx = M.Clamp(x + (int)Math.Round(amp * Math.Sin(d * 1.5 + x * .05 + t) + amp * .5 * Math.Sin(d * .7 - x * .09 - t)), 0, W - 1);
                    int c = Mix(tint, Frame[from * W + sx], keep);
                    if (d % 2 == 0 && Math.Sin(x * .21 + d * 2.1 + t) + Math.Sin(x * .083 - d * 1.3 - t) > 1.45) c = Mix(c, waterGlint, .25);
                    if (d == 0) c = Mix(c, 0, .4);
                    Frame[y * W + x] = c;
                }
            }
            if (v.Place.Front != null) Paste(Frame, v.Place.Front, 0, 0, false);
            foreach (Thing thing in v.Things)
            {
                if (thing.Def.Layer != "water") continue;
                Placed s = thing.Def.Sprite;
                foreach (Person p in v.People) if (OnWater(p) && p.Slot.Thing == thing && !p.Slot.Def.Seat) Person(p);
                Paste(Frame, s.Image, thing.X + (int)thing.Dx + s.X, v.Place.Floor + thing.Y + (int)thing.Dy + s.Y, false);
                foreach (Person p in v.People) if (OnWater(p) && p.Slot.Thing == thing && p.Slot.Def.Seat) Person(p);
                if (v.Dog != null && v.Dog.State == DogDoing.Aboard && v.Dog.Owner.Slot != null && v.Dog.Owner.Slot.Thing == thing) Dog();
                Riders(thing);
            }
            Effects("lantern");
        }

        /// The float dips, then the line comes up with something on it.
        void Catch(Person p, int x0, int y, int hole)
        {
            double t = p.CatchTime, up = M.Ease(t, 1, 1.7);
            int tip = y - (t > 1 ? 9 : 6), line = night > .5 ? 0x9aa2c4 : 0x6c7488;
            for (int i = 0; i < 15; i++) Box(x0 + 8 + i, y - i * (t > 1 ? .65 : .45), 1, 1, 0xa88a60);
            int end = t < 1 ? hole + (int)(t * 12) % 2 + 1 : (int)(hole - up * (hole - tip - 7)), sway = t > 1.7 ? (int)Math.Round(Math.Sin(t * 7) * Math.Max(0, 3.4 - t)) : 0;
            for (int j = tip; j < end; j++) Dot(x0 + 23 + (j > (tip + end) / 2 ? sway / 2 : 0), j, line, .8);
            if (t < 1) { Box(x0 + 21, hole, 5, 1, 0xd8ecf8, .5); return; }
            int fx = x0 + 23 + sway, flap = (int)(t * 8) % 2;
            if (p.Catch == 1)
            {
                Box(fx - 1, end, 3, 4, 0xb8c8d8);
                Box(fx, end, 1, 5, 0x8aa4bc);
                Dot(fx + 1, end + 1, Ink);
                Box(fx - 1 + flap, end + 5, 2, 1, 0xb8c8d8);
            }
            else { Box(fx - 1, end, 2, 4, 0x6a4a38); Box(fx - 1, end + 4, 4, 2, 0x5a3c30); Box(fx - 1, end, 2, 1, 0x8a6a54); }
            if (t < 2 && flap == 0) { Dot(fx - 3, hole - 2, 0xd8ecf8); Dot(fx + 3, hole - 3, 0xd8ecf8); }
        }

        void Sled(int x, int feet)
        {
            Box(x, feet - 2, 11, 1, 0xc49a6c);
            Box(x + 1, feet - 1, 10, 1, 0x8a5a44);
            Dot(x + 11, feet - 3, 0x8a5a44);
        }

        static readonly int[] UmbrellaColors = { 0x5a5a8a, 0xc89a4c, 0x4a7a6a, 0xa85a78, 0x7a5a8a, 0x4a6a8a, 0xb87a4a };

        void Umbrella(Person p, int x0, int feet)
        {
            if (!v.Raining || InAir(p) && !p.Parasol || p.State == Doing.Scene && v.Scene == "dango" || p.State == Doing.Riding || p.State == Doing.Flopped || p.State == Doing.Swimming || p.Slot != null && p.State == Doing.Acting && (p.Slot.Def.Indoor || p.Slot.Def.Seat)) return;
            if (p.State == Doing.Acting && p.Action.Effect == "puddle") return;
            int color = p.Def.Has("has_dog") ? 0xb8433f : UmbrellaColors[p.Def.Row % UmbrellaColors.Length], y = feet - 1 - (int)p.Hop - (p.Def.Has("small") ? 1 : 2);
            int[] w = { 2, 5, 7, 8 };
            for (int j = 0; j < 4; j++) Box(x0 + 4 - w[j], y - 13 + j, 2 * w[j] + 1, 1, j < 3 ? color : Ink);
            Box(x0 + 4, y - 15, 1, 2, Ink);
            for (int q = -5; q <= 5; q += 5) Dot(x0 + 4 + q, y - 11, 0xf0dcc0);
        }

        void Stamp(Picture image, int sx, int w, int h, int x0, int y0, bool flip, int below)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int c = image.Px[y * image.W + sx + (flip ? w - 1 - x : x)];
                    if (((uint)c >> 24) > 128 && y0 + y < below) Dot(x0 + x, y0 + y, c & 0xffffff);
                }
        }

        void Dog()
        {
            Dog d = v.Dog;
            int col;
            if (d.State == DogDoing.Inside || !lib.Dog.Poses.TryGetValue(d.Pose, out col)) return;
            double x = d.State == DogDoing.Held || d.State == DogDoing.Flying ? d.Hx : d.X;
            int feet = (int)d.FeetY(v) - (int)Math.Round(d.Hop), x0 = M.Round(x) - 1;
            bool dips = d.State == DogDoing.Swim && d.Time < 2.6;
            int below = d.State == DogDoing.Buried ? (int)v.FloorAt(d.X + 5) : dips ? v.Place.WaterY + 4 : H;
            if (d.State == DogDoing.Scene && d.Sink > 0) below = (int)v.FloorAt(d.X + 5);
            if (d.Turn > 0) { Tumble(lib.Dog.Image, col * lib.Dog.W, lib.Dog.W, lib.Dog.H, x0, feet - lib.Dog.H + 1, d.Turn); return; }
            if (v.Place.Raincoat && v.Raining && !dips) { Coat(col, x0, feet - lib.Dog.H + 1, d.Dir < 0); if (d.State == DogDoing.Scene || d.Greet > 0) DogThings(d, x0, feet); return; }
            Stamp(lib.Dog.Image, col * lib.Dog.W, lib.Dog.W, lib.Dog.H, x0, feet - lib.Dog.H + 1 + (dips ? (int)Math.Round(Math.Sin(d.Time * 5)) : 0), d.Dir < 0, below);
            if (!dips) DogPartyHat(d, col, x0, feet, below);
            if (d.State == DogDoing.Scene || d.Greet > 0) DogThings(d, x0, feet);
            if (d.State == DogDoing.Nap && d.Look <= 0 || d.State == DogDoing.Scene && d.Act == "nap" && v.Scene == "doze")
            {
                double q = d.Time * .3 % 1;
                Box(x0 + (d.Dir < 0 ? 1 : 10) + Math.Sin(q * 7), feet - 7 - q * 10, 2, 1, night > .5 ? 0xc9cee8 : 0x7c86a0, .8 * (1 - q));
            }
        }

        /// Looks out of its own house, or sleeps with its chin on the doorstep.
        void Kennel()
        {
            Thing k = v.Kennel;
            int col;
            if (k == null || v.Dog == null || v.Dog.State != DogDoing.Inside || !lib.Dog.Poses.TryGetValue("front", out col)) return;
            Sheet s = lib.Dog;
            bool asleep = v.Dog.Owner.State == Doing.Inside && v.Dog.Look <= 0;
            int from = k.X + (int)k.Def.Kennel[0], to = k.X + (int)k.Def.Kennel[1], floor = Math.Min(v.KennelFloor, (int)v.FloorAt((from + to) / 2) - 1), x0 = (from + to) / 2 - 6, eyes = -1;
            int down = asleep ? v.Seconds % 4 < 2 ? 2 : 3 : 0;
            for (int y = 0; y < s.H; y++)
                for (int x = 0; x < s.W; x++)
                {
                    int c = s.Image.Px[y * s.Image.W + col * s.W + x], px = x0 + x, py = floor - s.H + 1 + y + down;
                    if (((uint)c >> 24) <= 128) continue;
                    c &= 0xffffff;
                    if (((c >> 16) & 255) + ((c >> 8) & 255) + (c & 255) < 300 && eyes < 0) eyes = y;
                    if (asleep && y == eyes && ((c >> 16) & 255) < 110) c = 0xc4b4bc;
                    if (px >= from && px < to && py <= floor) Dot(px, py, c);
                }
            if (!asleep) return;
            double q = v.Seconds * .3 % 1;
            Box(to - 1 + Math.Sin(q * 7), floor - 9 - q * 10, 2, 1, 0xc9cee8, .8 * (1 - q));
        }

        void Coat(int col, int x0, int y0, bool flip)
        {
            Sheet s = lib.Dog;
            int last = s.H - 1;
            for (int y = 0; y < s.H; y++) for (int x = 0; x < s.W; x++) if (((uint)s.Image.Px[y * s.Image.W + col * s.W + x] >> 24) > 128) last = y;
            for (int y = 0; y < s.H; y++)
                for (int x = 0; x < s.W; x++)
                {
                    int c = s.Image.Px[y * s.Image.W + col * s.W + (flip ? s.W - 1 - x : x)];
                    if (((uint)c >> 24) <= 128) continue;
                    c &= 0xffffff;
                    if (y >= last - 3 && y < last && ((c >> 16) & 255) + ((c >> 8) & 255) + (c & 255) > 560) c = ((c >> 16) & 255) > 230 ? 0xf4c83c : 0xd8a02c;
                    Dot(x0 + x, y0 + y, c);
                }
        }

        void Hat(Person p) { if (lib.Hat != null) Stamp(lib.Hat, 0, lib.Hat.W, lib.Hat.H, (int)p.HatX, (int)p.HatY, false, H); }

        void Birds()
        {
            int[] own = v.Place.BirdColors;
            int body = own != null ? own[0] : 0x9c9ab4, wing = own != null ? own[1] : 0xd8d6e4, head = own != null ? own[0] : 0x5c6a88;
            foreach (Bird b in v.Birds)
            {
                int x = (int)b.X, y = (int)(v.FloorAt(b.X) + b.Y), f = b.Dir;
                if (b.Flying)
                {
                    bool up = (int)(tick / 5 + b.HomeX) % 2 == 0;
                    Box(x - 1, y - 2, 3, 1, own != null ? body : 0xb0aec4);
                    Box(x - 1, up ? y - 4 : y - 1, 2, up ? 2 : 1, wing);
                    Dot(x + 2 * f, y - 2, 0x6a6888);
                    continue;
                }
                Box(x - 1, y - 2, 3, 2, body);
                if (own != null) Dot(x, y - 1, wing);
                Dot(x - 2 * f, y - 1, own != null ? body : 0x74728e);
                Dot(x + (b.Pecking ? 2 : 1) * f, b.Pecking ? y - 1 : y - 3, head);
                Dot(x, y, 0xc88a6a);
            }
        }

        void RailTrain()
        {
            if (double.IsNaN(v.RailX)) return;
            Picture t = v.Place.RailTrain;
            int x0 = (int)v.RailX, y0 = (int)v.Place.RailY - t.H;
            for (int y = 0; y < t.H; y++)
                for (int x = Math.Max(0, -x0); x < t.W && x0 + x < W; x++)
                {
                    int c = t.Px[y * t.W + (v.RailDir > 0 ? t.W - 1 - x : x)], at = (y0 + y) * W + x0 + x;
                    if (((uint)c >> 24) > 128 && near[at] != 1) Frame[at] = c & 0xffffff;
                }
            int nose = v.RailDir > 0 ? x0 + t.W : x0 - 1;
            for (int k = 0; k < 16; k++)
            {
                int x = nose + k * v.RailDir;
                if (x < 0 || x >= W) continue;
                for (int j = -k / 6; j <= k / 6; j++) if (near[(y0 + 5 + j) * W + x] != 1) Dot(x, y0 + 5 + j, 0xffe8a8, .5 * (1 - k / 16.0));
            }
        }

        static readonly string[] Paper = { "...a....", "..aab...", "aaaabbbb", ".aaabbb.", "..cccc.." };

        void PaperBoat()
        {
            if (double.IsNaN(v.PaperX)) return;
            int x0 = (int)v.PaperX, y0 = v.Place.WaterY + 2 + (int)Math.Round(Math.Sin(v.PaperX * .35));
            for (int y = 0; y < Paper.Length; y++)
                for (int x = 0; x < 8; x++)
                {
                    char c = Paper[y][x];
                    if (c != '.') Dot(x0 + x, y0 + y, c == 'a' ? 0xf2ead8 : c == 'b' ? 0xb8aec0 : 0x8a86a8, c == 'c' ? .4 : 1);
                }
        }

        void Star()
        {
            if (v.StarTime < 0) return;
            double t = v.StarTime / 1.3;
            for (int i = 0; i < 16; i++)
            {
                double u = t - i * .012;
                if (u > 0) Dot((int)(v.StarX + u * 90), (int)(150 + u * 34), 0xfff8e0, Math.Sin(t * Math.PI) * (1 - i / 16.0));
            }
        }

        static uint Hash(int a, int b) { uint h = (uint)(a * 73856093 ^ b * 19349663); h ^= h >> 13; h *= 0x5bd1e995; return h ^ h >> 15; }

        void Leaves()
        {
            int[] c = v.Place.Leaves.Colors;
            double[] heights = v.Leaves.H;
            for (int x = 0; x < W; x++)
            {
                double h = heights[x];
                if (h < .02) continue;
                int full = (int)h;
                if (full > 0) for (int j = -2; j <= full; j++) Dot(x, v.Place.Floor - j, j == full ? c[1] : c[Hash(x / 2, j) % (uint)c.Length]);
                if (Hash(x, 7) % 100 < (h - full) * 100) Dot(x, full > 0 ? v.Place.Floor - full - 1 : v.Place.Floor + (int)(Hash(x, 3) % 4), c[Hash(x, 5) % (uint)c.Length]);
            }
        }

        void Movers(string layer)
        {
            foreach (Mover m in v.Movers)
            {
                if (m.Def.Layer != layer || double.IsNaN(m.X)) continue;
                Picture t = m.Def.Image;
                int w = t.W / m.Def.Frames, x0 = (int)m.X, y0 = (layer == "walk" ? (int)v.FloorAt(m.X + w / 2) + 1 : (int)Math.Round(m.Def.Y + m.Bob)) - t.H, col = m.Def.Frames > 1 ? (int)(tick / 11) % m.Def.Frames : 0;
                for (int y = 0; y < t.H; y++)
                    for (int x = Math.Max(0, -x0); x < w && x0 + x < W; x++)
                    {
                        int c = t.Px[y * t.W + col * w + (m.Dir > 0 ? x : w - 1 - x)], at = (y0 + y) * W + x0 + x;
                        if (((uint)c >> 24) > 128 && y0 + y < H && (layer != "far" || near[at] != 1)) Frame[at] = c & 0xffffff;
                    }
                if (layer != "water") continue;
                for (int x = Math.Max(1, x0 + 2); x < Math.Min(W - 1, x0 + w - 2); x++)
                    for (int j = 0; j < 8 && y0 + t.H + j < H; j++)
                    {
                        int from = y0 + t.H - 1 - j * 2;
                        if ((x + j * 3 + (int)(tick / 14)) % 7 < 3) Dot(x, y0 + t.H + j, Frame[from * W + x], .5 - j * .05);
                    }
            }
        }

        void Awning()
        {
            Picture a = v.Place.AwningCloth;
            if (a == null) return;
            int x0 = (int)v.Place.Awning[0], y0 = (int)(v.Place.Floor + v.Place.Awning[2]) - a.H + 3;
            for (int x = 0; x < a.W; x++)
            {
                int sag = (int)Math.Round(v.AwningDip * 3 * Math.Sin(Math.PI * x / a.W));
                for (int y = 0; y < a.H; y++) { int c = a.Px[y * a.W + x]; if (((uint)c >> 24) > 128) Dot(x0 + x, y0 + y + sag, c & 0xffffff); }
            }
        }

        void Tiger()
        {
            Picture t = v.Place.TigerFace;
            if (t == null || v.TigerUp <= 0) return;
            int w = t.W / 3, x0 = (int)v.Place.Tiger[0], bottom = (int)v.Place.Tiger[1], shown = (int)Math.Round(t.H * v.TigerUp), col = v.TigerUp < 1 ? 0 : v.Seconds % 5 < .3 ? 2 : 1;
            for (int y = 0; y < shown; y++)
                for (int x = 0; x < w; x++) { int c = t.Px[y * t.W + col * w + x]; if (((uint)c >> 24) > 128) Dot(x0 + x, bottom - shown + y, c & 0xffffff); }
        }

        /// Fur, shade, white, darkest, eyes.
        static readonly int[][] Furs =
        {
            new[] { 0xfbf6ee, 0xe0d4d0, 0xffffff, 0xc8bcbc, 0x4a8ac0 }, new[] { 0xeaa45c, 0xc87838, 0xfbeedc, 0x8a4c28, 0x4a8a4c }, new[] { 0x5a5260, 0x3a3444, 0xe8e0e0, 0x2a2434, 0xe8c84c },
            new[] { 0xb8b0b4, 0x8c8490, 0xf0ecec, 0x5c5460, 0x4a8a4c }, new[] { 0xf0dcc0, 0xc8a07c, 0xfff8ec, 0x7a5440, 0x4a8ac0 }, new[] { 0x8a6a54, 0x64483a, 0xf0e0d0, 0x3c2a24, 0xe8c84c }
        };
        static readonly string[] CatSit = { "...o...o", "...oo.oo", "...ooooo", "...oeoeo", "...owpwo", "k.oowww.", "o.oodoo.", "ooooooo.", ".ooowowo" };
        static readonly string[] CatWalk1 = { "k.........o...o", "o.........oo.oo", "o.........ooooo", ".ooodoodoooeoeo", "..ooooooooowpwo", "..owwwwwwoo....", "..oo.o..oo.o...", "..o..o..o..o..." };
        static readonly string[] CatWalk2 = { "k.........o...o", "o.........oo.oo", "o.........ooooo", ".ooodoodoooeoeo", "..ooooooooowpwo", "..owwwwwwoo....", "...ooo...ooo...", "...o.o...o.o..." };

        void Furry(string[] rows, int x0, int bottom, int dir, int[] f, int below)
        {
            int w = rows[0].Length;
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < w; x++)
                {
                    char k = rows[y][dir > 0 ? x : w - 1 - x];
                    int row = bottom - rows.Length + 1 + y;
                    if (k != '.' && row < below) Dot(x0 + x, row, k == 'o' ? f[0] : k == 'd' ? f[1] : k == 'w' ? f[2] : k == 'k' ? f[3] : k == 'e' ? f[4] : 0xe88a90);
                }
        }

        static readonly string[] CatLand = { ".........o...o", "k........oo.oo", "o........ooooo", ".oooooooooeoeo", ".oooooooooowpw", "oww.oo..oww.ww" };
        static readonly string[] CatLeap = { "...........o...o", "k..........oo.oo", "o..........ooooo", "oo..ooooooooeoeo", ".oooodoodooowpwo", "...oooooooowoo..", "..ooowwwwwoo.oo.", ".ww...........ww" };
        static readonly string[] CatFall = { "...o...o", "...oo.oo", "...ooooo", "...oeoeo", "...owpwo", "k.oowww.", "o.oodoo.", "ooooooo.", ".oo..oo.", "w......w" };
        /// Carried: legs tucked in, tail around the paws. The ears are drawn on their own.
        static readonly string[] CatLoaf = { "....ooooo.", "....oeoeo.", "....owpwo.", "..oooowoo.", ".oodoowwoo", "ooooooowoo", "ooooooooo.", ".kkkooww.." };
        static readonly string[] CatEars = { "....o...o.", "....oo.oo." };

        void StrayCat(Cat c)
        {
            int x0 = (int)c.X, feet = (int)v.CatFeet(c);
            int[] fur = Furs[c.Coat % Furs.Length];
            if (c.State == CatDoing.Held)
            {
                bool other = c.Squirms && (int)(c.Time * 11) % 2 == 0;
                Furry(CatEars, x0 - 6 + (c.Squirms ? other ? 1 : -1 : c.Lag), feet - 8, 1, fur, H);
                Furry(CatLoaf, x0 - 6 + (other ? 1 : 0), feet, 1, fur, H);
                if (c.Time % 3 < .2) { Dot(x0 - 1, feet - 6, fur[1]); Dot(x0 + 1, feet - 6, fur[1]); }
                if ((int)(c.Time * 1.3) % 4 == 0) Dot(x0 - 6, feet, fur[3]);
                return;
            }
            if (c.State == CatDoing.Flying)
            {
                int dir = c.Vx < 0 ? -1 : 1;
                if (c.Vy < 1.7) Furry(CatLeap, x0 - 4, feet, dir, fur, H); else Furry(CatFall, x0, feet, dir, fur, H);
                return;
            }
            if (c.Lane >= 4) Shade(c.X, feet, 8);
            if (c.Crouch > 0) { Furry(CatLand, x0 - 3, feet, c.Dir, fur, H); return; }
            if (c.State == CatDoing.Walk) { Furry((int)(tick / 8) % 2 == 0 ? CatWalk1 : CatWalk2, x0 - 3, feet, c.Dir, fur, H); return; }
            Furry(CatSit, x0, feet, c.Dir, fur, H);
            // a blink, and the tip of the tail
            if (c.Time % 6 < .22) { Dot(c.Dir > 0 ? x0 + 4 : x0 + 3, feet - 5, fur[1]); Dot(c.Dir > 0 ? x0 + 6 : x0 + 1, feet - 5, fur[1]); }
            if ((int)(c.Time * 1.3 + c.Coat) % 4 == 0) { Dot(c.Dir > 0 ? x0 : x0 + 7, feet - 4, fur[3]); }
        }

        void Couple()
        {
            double t = v.CoupleTime;
            if (t < 0) return;
            PersonDef a, b;
            if (!lib.People.TryGetValue("date_a", out a) || !lib.People.TryGetValue("date_b", out b)) return;
            double walk = (W + 14 - v.Place.Couple[0]) / 10, here = t - walk;
            bool still = here > 0 && t < Village.CoupleStay, asks = v.Kneels && still && here > 18 && here < 36, joy = v.Kneels && still && here > 25 && here < 31;
            string step = (int)(t * 4) % 2 == 0 ? "walk1" : "walk2";
            int x = M.Round(v.CoupleX), feet = (int)v.FloorAt(x + 4), gap = still ? 11 : 10, away = t < walk ? -1 : 1;
            Figure(a.Row, lib.Poses[!still ? step : joy ? "arms_up" : "stand"], x, feet - 16 - (joy && (int)(t * 5) % 2 == 0 ? 2 : 0), still ? here > 12 ? 1 : -1 : away);
            Figure(b.Row, lib.Poses[!still ? step : asks ? "crouch" : "stand"], x + gap, feet - 16, still ? -1 : away);
            if (!still || here < 27) return;
            double q = (here * .16) % 1;
            int hx = x + 8 + (int)Math.Round(Math.Sin(q * 6) * 1.5), hy = (int)(feet - 18 - q * 12);
            if (!v.Kneels && here % 18 > 6) return;
            double k = Math.Min(1, (1 - q) * 2);
            Dot(hx - 1, hy, 0xe86078, k); Dot(hx + 1, hy, 0xe86078, k); Box(hx - 1, hy + 1, 3, 1, 0xe86078, k); Dot(hx, hy + 2, 0xe86078, k);
        }

        void LightSign(double strength)
        {
            foreach (Thing t in v.Things)
            {
                if (!t.HasTag("menu") || t.Def.Sprite == null) continue;
                Placed s = t.Def.Sprite;
                for (int y = 0; y < s.Image.H; y++)
                    for (int x = 0; x < s.Image.W; x++)
                        if (((uint)s.Image.Px[y * s.Image.W + x] >> 24) > 128 && v.Place.Floor + t.Y + s.Y + y < v.FloorAt(t.X)) Dot(t.X + s.X + x, v.Place.Floor + t.Y + s.Y + y, 0xffe0a0, strength);
            }
        }

        // rain
        struct Drop { public double X, Y, V; }
        readonly Drop[] drops = new Drop[170];

        void Rain(double dt)
        {
            double fall = Math.Min(dt, .2), share = v.Place.Rain ? 1 : v.Wet;
            for (int i = 0; i < drops.Length * share; i++)
            {
                Drop d = drops[i];
                if (d.V == 0) d = new Drop { X = i * 97.3 % W, Y = i * 53.7 % H, V = 150 + i * 31 % 70 };
                d.Y += d.V * fall;
                d.X -= d.V * fall * .22;
                double end = v.Place.Floor - 4 + i * 7 % 22;
                if (d.Y > end) { d.Y = -i % 40; d.X = (d.X * 5.13 + 71.9 + i) % (W + 70); }
                if (d.X < 0) d.X += W;
                drops[i] = d;
                for (int k = 0; k < 5; k++) Dot((int)d.X - k / 3, (int)d.Y + k, 0xc8cde6, .3);
            }
            for (int i = 0; i < 26 * share; i++)
            {
                double t = v.Seconds * 1.6 + i * .37;
                int n = (int)t, x = (n * 7919 + i * 1361) % W, y = v.Place.Floor + 3 + (n * 31 + i * 17) % 16;
                double q = t - n;
                if (q < .3) Dot(x, y, 0xe4e6f4, .6);
                else if (q < .7) { Dot(x - 1, y, 0xd7d7eb, .4); Dot(x + 1, y, 0xd7d7eb, .4); }
            }
        }

        /// Wet stones mirror what stands on them.
        void WetStreet()
        {
            int top = v.Place.WaterY;
            for (int y = H - 1; y >= top; y--)
            {
                int d = y - top, from = Math.Max(0, (int)(top - 2 - d * 2.3));
                double keep = v.Place.Mirror - d * .011;
                for (int x = 0; x < W; x++)
                {
                    int sx = M.Clamp(x + (int)Math.Round((.7 + d * .06) * Math.Sin(d * 1.7 + x * .06 + tick * .01)), 0, W - 1);
                    Frame[y * W + x] = Mix(Frame[y * W + x], Frame[from * W + sx], keep);
                }
            }
        }
    }
}
