using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public static class M
    {
        public static double Clamp(double v, double a, double b) { return v < a ? a : v > b ? b : v; }
        public static int Clamp(int v, int a, int b) { return v < a ? a : v > b ? b : v; }
        public static double Ease(double x, double a, double b)
        {
            double t = Clamp((x - a) / (b - a), 0, 1);
            return t * t * (3 - 2 * t);
        }
        public static int Round(double v) { return (int)Math.Floor(v + .5); }
    }

    public class Ball
    {
        public double X, Y, R, Vx, Vy, Angle, Age;
        public Ball On;
        public int Scarf = -1;
        public bool Tiny, Dead;
        public Person By;
        public long Order;
        /// 0 while whole, 1 when a snowman has melted away.
        public double Melt;
        public double FullR;
    }

    public struct Puff
    {
        public double X, Y, Vx, Vy;
        public int Life, Size;
    }

    /// Snow surface, snowballs and snowmen. Distances are pixels, one Step is 1/60 second.
    public class Snow
    {
        public const int W = 480;
        public const int MaxLoose = 14, MaxSnowmen = 6, Scarves = 12;
        const double AwayTau = 20 * 3600, HereTau = 60 * 3600, SettleTau = 48 * 3600;

        public readonly double[] H = new double[W], Cap = new double[W];
        public readonly int[] Top = new int[W];
        /// Height of the land below the snow.
        public readonly int[] Land = new int[W];
        public readonly List<Ball> Balls = new List<Ball>();
        public readonly List<Puff> Puffs = new List<Puff>();
        public readonly List<int> SpareScarves = new List<int>();
        public int NextScarf;
        public Ball Held;
        public double PointerX, PointerY;
        public Func<Ball, Person> HitTest;
        public Action<Person> OnHit;
        public Action<double> Thud, Crunch;

        readonly PlaceDef place;
        readonly Random random;
        readonly double[] soft = new double[W], temp = new double[W];
        readonly double[] ripple = new double[W];
        long order;
        bool changed = true;

        public Snow(PlaceDef p, Random r)
        {
            place = p;
            random = r;
            for (int x = 0; x < W; x++)
                foreach (double[] b in p.Bumps)
                    if (x > b[0] && x < b[1]) Land[x] = M.Round(b[2] * (.5 - .5 * Math.Cos(2 * Math.PI * (x - b[0]) / (b[1] - b[0]))));
            for (int x = 0; x < W; x++)
            {
                double cut = 0;
                foreach (double[] z in p.Zones)
                    cut = Math.Max(cut, z[2] * Math.Min(M.Ease(x, z[0] - p.Fade / 2, z[0] + p.Fade / 2), 1 - M.Ease(x, z[1] - p.Fade / 2, z[1] + p.Fade / 2)));
                Cap[x] = Math.Max(.4, p.SnowOpen * (1 - cut));
                ripple[x] = 1.4 * Math.Sin(x * .05) + .7 * Math.Sin(x * .17);
                H[x] = Math.Min(Cap[x], 4 + ripple[x]);
            }
            if (p.Pile != null && p.Pile.Length == 2)
                for (int x = (int)p.Pile[0] - 6; x < p.Pile[1] + 6; x++)
                    H[x] = Math.Min(Cap[x], H[x] + 4 * Math.Sin((x - p.Pile[0] + 6) / (p.Pile[1] - p.Pile[0] + 12) * Math.PI));
            Level();
        }

        public bool Busy
        {
            get
            {
                if (Held != null || Puffs.Count > 0) return true;
                foreach (Ball b in Balls)
                    if (b.On == null && (b.Vx != 0 || b.Vy != 0 || b.Y < Surface(b.X) - b.R - .5)) return true;
                return false;
            }
        }

        public double Average(double from, double to)
        {
            double sum = 0;
            for (int x = (int)from; x < to; x++) sum += H[x];
            return sum / (to - from);
        }

        public int Surface(double x)
        {
            int i = M.Clamp(M.Round(x), 0, W - 1);
            return place.Floor - Land[i] - Top[i];
        }
        public double CapAt(double x) { return Cap[M.Clamp((int)x, 0, W - 1)]; }
        public void Touch() { changed = true; }

        /// Snowfall over any span of time, including the days the computer was off.
        public void Fall(double seconds, bool away)
        {
            double grow = 1 - Math.Exp(-seconds / (away ? AwayTau : HereTau)), settle = 1 - Math.Exp(-seconds / SettleTau);
            for (int x = 0; x < W; x++)
            {
                double goal = Math.Min(Cap[x], place.SnowDepth + ripple[x]);
                H[x] += (goal - H[x]) * (H[x] < goal ? grow : settle);
            }
            changed = true;
        }

        public void AddLayer(double amount)
        {
            for (int x = 0; x < W; x++) H[x] = Math.Min(Cap[x], H[x] + amount);
            changed = true;
        }

        void Spread()
        {
            for (int x = 1; x < W - 1; x++) H[x] += (H[x - 1] + H[x + 1] - 2 * H[x]) * .012;
            for (int x = 0; x < W - 1; x++)
            {
                double d = H[x] - H[x + 1];
                if (Math.Abs(d) > 1.3)
                {
                    double m = (Math.Abs(d) - 1.3) * .25 * Math.Sign(d);
                    H[x] -= m;
                    H[x + 1] += m;
                }
                if (H[x] > Cap[x]) H[x] += (Cap[x] - H[x]) * .02;
            }
        }

        /// Turns the smooth height into pixel steps with a little hysteresis.
        public void Level()
        {
            if (!changed) return;
            changed = false;
            Array.Copy(H, soft, W);
            const int R = 4;
            for (int k = 0; k < 2; k++)
            {
                double sum = 0;
                for (int i = -R; i <= R; i++) sum += soft[M.Clamp(i, 0, W - 1)];
                for (int x = 0; x < W; x++)
                {
                    temp[x] = sum / (2 * R + 1);
                    sum += soft[Math.Min(W - 1, x + R + 1)] - soft[Math.Max(0, x - R)];
                }
                Array.Copy(temp, soft, W);
            }
            int p = M.Round(soft[0]);
            for (int x = 0; x < W; x++)
            {
                while (soft[x] - p > .72) p++;
                while (p - soft[x] > .72) p--;
                Top[x] = p;
            }
        }

        public double Dig(double x, double width, double depth, double keep)
        {
            double got = 0;
            for (int i = Math.Max(0, M.Round(x - width)); i <= Math.Min(W - 1, x + width); i++)
            {
                double t = Math.Min(depth, Math.Max(0, H[i] - keep));
                H[i] -= t;
                got += t;
            }
            if (got > 0) changed = true;
            return got;
        }

        /// Puts dug snow around x. Returns what did not fit.
        public double Heap(double x, double width, double amount)
        {
            int from = Math.Max(0, M.Round(x - width)), to = Math.Min(W - 1, M.Round(x + width));
            double total = 0;
            for (int i = from; i <= to; i++) total += Math.Max(0, Cap[i] - H[i]) * (1 - Math.Abs(i - x) / (width + 1));
            if (total <= 0) return amount;
            double share = Math.Min(1, amount / total);
            for (int i = from; i <= to; i++) H[i] += Math.Max(0, Cap[i] - H[i]) * (1 - Math.Abs(i - x) / (width + 1)) * share;
            changed = true;
            return amount - total * share;
        }

        public Ball Carrying(Ball below)
        {
            foreach (Ball b in Balls) if (b.On == below) return b;
            return null;
        }

        /// True for the head of a finished snowman.
        public bool IsHead(Ball b) { return b.On != null && !b.Dead && b != Held && Balls.Contains(b) && Carrying(b) == null; }

        public Ball BallAt(double x, double y)
        {
            Ball best = null;
            double near = 9;
            foreach (Ball b in Balls)
            {
                double d = Math.Sqrt((b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y));
                if (d < b.R + 3 && d / b.R < near) { near = d / b.R; best = b; }
            }
            return best;
        }

        public bool SnowAt(double x, double y)
        {
            return x >= 0 && x < W && y > Surface(x) - 8 && CapAt(x) > 2 && H[M.Clamp((int)x, 0, W - 1)] > .9;
        }

        public void Grab(double x, double y)
        {
            Ball b = BallAt(x, y);
            if (b == null)
            {
                if (!SnowAt(x, y)) return;
                b = Add(x, Surface(x) - 2, 2.6);
                Dig(x, 3, .6, .8);
            }
            if (b.On != null) ReturnScarf(b);
            Ball top = Carrying(b);
            if (top != null) { ReturnScarf(top); top.On = null; }
            Held = b;
            b.On = null;
            b.Age = b.Vx = b.Vy = b.Melt = 0;
            PointerX = x;
            PointerY = y;
        }

        public Ball Add(double x, double y, double r)
        {
            var b = new Ball { X = x, Y = y, R = r, Order = ++order };
            Balls.Add(b);
            return b;
        }

        public void ReturnScarf(Ball b)
        {
            if (b.Scarf >= 0) SpareScarves.Add(b.Scarf);
            b.Scarf = -1;
        }

        public int TakeScarf()
        {
            if (SpareScarves.Count > 0)
            {
                int s = SpareScarves[0];
                SpareScarves.RemoveAt(0);
                return s;
            }
            return NextScarf++ % Scarves;
        }

        public void Release(double vx, double vy)
        {
            if (Held == null) return;
            double heavy = M.Clamp(1.25 - Held.R * .06, .35, 1);
            Held.Vx = M.Clamp(vx * heavy, -5, 5);
            Held.Vy = M.Clamp(vy * heavy, -5, 4);
            Held = null;
        }

        public void Puff(double x, double y, int n, double v)
        {
            for (int i = 0; i < n && Puffs.Count < 300; i++)
                Puffs.Add(new Puff { X = x, Y = y, Vx = (random.NextDouble() - .5) * v, Vy = -random.NextDouble() * v * .8, Life = 26 + random.Next(18), Size = 1 });
        }

        public void Smash(Ball b)
        {
            if (b.Dead) return;
            b.Dead = true;
            if (Held == b) Held = null;
            ReturnScarf(b);
            Ball top = Carrying(b);
            if (top != null) { ReturnScarf(top); top.On = null; }
            int n = M.Round(8 + b.R * b.R * .45);
            for (int i = 0; i < n && Puffs.Count < 300; i++)
            {
                double a = random.NextDouble() * 6.28, d = Math.Sqrt(random.NextDouble()) * b.R;
                Puffs.Add(new Puff
                {
                    X = b.X + Math.Cos(a) * d, Y = b.Y + Math.Sin(a) * d,
                    Vx = Math.Cos(a) * (.3 + random.NextDouble() * 1.1) + b.Vx * .35, Vy = Math.Sin(a) * .7 - random.NextDouble() * 1.3,
                    Life = 34 + random.Next(24), Size = b.R > 5 && random.NextDouble() < .4 ? 2 : 1
                });
            }
            Heap(b.X, b.R * 2.2, b.R * b.R * 2.2);
            if (Thud != null) Thud(M.Clamp(b.R / 9, .4, 1));
        }

        public void Roll(Ball b, double dx)
        {
            b.Angle += dx / b.R;
            double got = Dig(b.X, b.R * .55, Math.Min(.5, Math.Abs(dx) * .16), .8);
            if (got > 0 && b.R < 13) b.R = Math.Min(13, Math.Sqrt(b.R * b.R + got * .8 / Math.PI));
            if (got > .6 && Crunch != null) Crunch(b.R);
        }

        public int SnowmanCount
        {
            get
            {
                int n = 0;
                foreach (Ball b in Balls) if (IsHead(b)) n++;
                return n;
            }
        }

        /// Snowmen beyond the limit melt over a day, oldest first. Spare balls melt in minutes.
        public void MeltExtra(double seconds)
        {
            var heads = new List<Ball>();
            var loose = new List<Ball>();
            foreach (Ball b in Balls)
            {
                if (IsHead(b)) heads.Add(b);
                else if (b.On == null && Carrying(b) == null && !b.Tiny && b != Held) loose.Add(b);
            }
            Comparison<Ball> byAge = delegate(Ball a, Ball b) { return a.Order.CompareTo(b.Order); };
            heads.Sort(byAge);
            loose.Sort(byAge);
            for (int i = 0; i < loose.Count - MaxLoose; i++)
            {
                loose[i].R -= seconds * .04;
                if (loose[i].R < 1.8) loose[i].Dead = true;
            }
            for (int i = 0; i < heads.Count; i++)
            {
                Ball head = heads[i], body = head.On;
                if (head.Melt == 0)
                {
                    if (i >= heads.Count - MaxSnowmen) continue;
                    head.FullR = head.R;
                    body.FullR = body.R;
                }
                head.Melt += seconds / 86400;
                double left = .25 + .75 * Math.Max(0, 1 - head.Melt);
                body.R = Math.Max(2.2, body.FullR * left);
                head.R = Math.Max(1.6, head.FullR * left);
                if (head.Melt < 1) continue;
                ReturnScarf(head);
                head.Dead = body.Dead = true;
            }
            Balls.RemoveAll(delegate(Ball b) { return b.Dead; });
        }

        public void Step()
        {
            Spread();
            changed = true;
            Level();
            for (int n = 0; n < Balls.Count; n++) Move(Balls[n]);
            Balls.RemoveAll(delegate(Ball b) { return b.Dead; });
            for (int i = Puffs.Count - 1; i >= 0; i--)
            {
                Puff p = Puffs[i];
                p.X += p.Vx;
                p.Y += p.Vy;
                p.Vy += .07;
                p.Life--;
                if (p.Life <= 0 || p.Y > place.Floor + 2) Puffs.RemoveAt(i); else Puffs[i] = p;
            }
        }

        void Move(Ball b)
        {
            if (b.Dead) return;
            if (b == Held)
            {
                double k = M.Clamp(.5 - b.R * .022, .18, .45), old = b.X;
                b.X += (M.Clamp(PointerX, b.R, W - b.R) - b.X) * k;
                b.Y += (PointerY - b.Y) * k;
                double floor = Surface(b.X) - b.R + 1;
                if (b.Y >= floor - 1.5)
                {
                    if (b.Y > floor) b.Y = floor;
                    Roll(b, b.X - old);
                }
                return;
            }
            if (b.On != null)
            {
                if (b.On.Dead || !Balls.Contains(b.On)) { ReturnScarf(b); b.On = null; return; }
                Ball t = b.On;
                b.Age++;
                if (b.Melt == 0)
                {
                    double lo = M.Clamp(t.R * .44, 3, 4.6), hi = M.Clamp(t.R * .56, 3.4, 5.6);
                    if (b.R < lo) b.R = Math.Min(lo, b.R + .05);
                    else if (b.R > hi) b.R = Math.Max(hi, b.R - .05);
                }
                b.X = t.X;
                b.Y = t.Y - t.R - b.R + Math.Max(2, b.R * .45);
                b.Vx = b.Vy = 0;
                return;
            }
            b.Vy += .13;
            b.X += b.Vx;
            b.Y += b.Vy;
            if (b.X < b.R) { b.X = b.R; b.Vx *= -.3; }
            if (b.X > W - b.R) { b.X = W - b.R; b.Vx *= -.3; }
            if (Math.Abs(b.Vx) > 1 && b.R < 7 && HitTest != null)
            {
                Person hit = HitTest(b);
                if (hit != null)
                {
                    Puff(b.X, b.Y, 14, 2);
                    b.Dead = true;
                    OnHit(hit);
                    if (Thud != null) Thud(.5);
                    return;
                }
            }
            foreach (Ball t in Balls)
            {
                if (t == b || t == Held || t.On == b || t.Dead) continue;
                double dx = b.X - t.X, dy = b.Y - t.Y, d = Math.Sqrt(dx * dx + dy * dy), m = b.R + t.R - 1;
                if (d >= m) continue;
                bool topped = Carrying(t) != null;
                if (dy < -t.R * .45 && b.R <= t.R * 1.08 && !topped && t.On == null && b.Vy > -.2 && Math.Abs(b.Vx) < 1.8 && b.R > 2.8)
                {
                    b.On = t;
                    b.Age = 0;
                    t.Vx = 0;
                    Puff(b.X, b.Y + b.R, 5, 1);
                    if (Thud != null) Thud(.4);
                    return;
                }
                double p = (m - d) * .5, ux = (dx == 0 ? .1 : dx) / (d == 0 ? 1 : d);
                b.X += ux * p;
                if (!topped && t.On == null) t.X = M.Clamp(t.X - ux * p * .6, t.R, W - t.R);
                b.Vx *= .6;
            }
            double g = Surface(b.X) - b.R + 1;
            if (b.Y <= g) return;
            if (b.Tiny) { Puff(b.X, g, 6, 1.4); b.Dead = true; return; }
            double speed = Math.Sqrt(b.Vx * b.Vx + b.Vy * b.Vy);
            if (b.Vy > (b.R < 5 ? 3.15 : 3.95)) { b.Y = g; Smash(b); return; }
            if (b.R < 5 && speed > 4.1)
            {
                Puff(b.X, g + b.R, M.Round(6 + b.R * 3), 2.2);
                Heap(b.X, 4, b.R * 1.6);
                b.Dead = true;
                if (Thud != null) Thud(.6);
                return;
            }
            if (b.Vy > 1.2 && Thud != null) Thud(M.Clamp(b.R / 14, .2, 1));
            b.Y = g;
            b.Vy = b.Vy > 1.5 ? -b.Vy * .24 : 0;
            b.Vx *= .95;
            if (Math.Abs(b.Vx) < .04) b.Vx = 0; else Roll(b, b.Vx);
        }

        /// Keeps resting balls on the ground when the surface moves under them.
        public void Rest()
        {
            Level();
            foreach (Ball b in Balls)
                if (b.On == null && b != Held && b.Vx == 0 && b.Vy == 0 && !b.Tiny) b.Y = Surface(b.X) - b.R + 1;
            foreach (Ball b in Balls)
                if (b.On != null) { b.X = b.On.X; b.Y = b.On.Y - b.On.R - b.R + Math.Max(2, b.R * .45); }
        }
    }
}
