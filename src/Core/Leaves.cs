using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public class Leaf
    {
        public double X, Y, Vx, Vy, Turn;
        public int Color;
    }

    /// Fallen leaves on the ground, in heaps and in the air. Heights are in pixels per column.
    public class Leaves
    {
        const int W = Village.W;
        public const double PerLeaf = .5;
        public readonly LeavesDef Def;
        public readonly double[] H = new double[W];
        public readonly List<Leaf> Air = new List<Leaf>();
        public bool Held, Moved;
        readonly Random random;
        readonly double floor;
        double next, handX;

        public Leaves(LeavesDef def, double floorY, Random r)
        {
            Def = def;
            floor = floorY;
            random = r;
            for (int x = (int)def.Start[0]; x < def.Start[1]; x++) H[x] = r.NextDouble() < .55 ? r.NextDouble() * 1.1 : 0;
            Heap(def.Pile, 15, 115);
        }

        double Rnd(double a, double b) { return a + random.NextDouble() * (b - a); }
        int Color { get { return Def.Colors[random.Next(Def.Colors.Length)]; } }
        public double At(double x) { return H[M.Clamp((int)x, 0, W - 1)]; }
        public bool Busy { get { return Held || Air.Exists(delegate(Leaf l) { return Math.Abs(l.Vx) + Math.Abs(l.Vy) > 1.1; }); } }

        /// Leaves lying loose, away from the heap.
        public double Litter
        {
            get
            {
                double n = 0;
                for (int x = (int)Def.Clear[0]; x < Def.Clear[1]; x++) if (Loose(x)) n += H[x];
                return n;
            }
        }

        public bool Loose(int x) { return Math.Abs(x - Def.Pile) > 17 && H[x] > .3; }

        public void Heap(double at, int half, double amount)
        {
            double sum = 0;
            for (int i = -half; i <= half; i++) sum += half + 1 - Math.Abs(i);
            for (int i = -half; i <= half; i++) H[M.Clamp((int)at + i, 0, W - 1)] += amount * (half + 1 - Math.Abs(i)) / sum;
        }

        double Take(double at, int half, double most)
        {
            double got = 0;
            for (int x = Math.Max(0, (int)at - half); x <= Math.Min(W - 1, (int)at + half); x++) { double q = Math.Min(H[x], most); H[x] -= q; got += q; }
            return got;
        }

        /// Leaves fly up from the ground around x.
        public int Burst(double at, int half, double power, double vx, double most)
        {
            double got = Take(at, half, most);
            int n = Math.Min(46, (int)(got / PerLeaf));
            for (int i = 0; i < n; i++)
                Air.Add(new Leaf { X = at + Rnd(-half, half), Y = floor - 1 - At(at), Vx = vx + Rnd(-1, 1) * power * .8, Vy = -Rnd(.3, 1) * power, Turn = Rnd(0, 6), Color = Color });
            if (got > n * PerLeaf) Heap(at, half, got - n * PerLeaf);
            return n;
        }

        /// One leaf from the tree.
        public void Fall(double x, double y) { Air.Add(new Leaf { X = x, Y = y, Vx = Rnd(-.7, .7), Vy = Rnd(.05, .8), Turn = Rnd(0, 6), Color = Color }); }

        /// One stroke of the broom. True when something moved.
        public bool Sweep(double at, int dir)
        {
            double got = Take(at, 4, 1.8);
            if (got < .2) return false;
            Heap(M.Clamp(at + dir * 10, 6, W - 7), 5, got);
            for (int i = 0; i < 2; i++) Air.Add(new Leaf { X = at + dir * 6, Y = floor - 2, Vx = dir * Rnd(.3, .9), Vy = -Rnd(.3, .8), Turn = Rnd(0, 6), Color = Color });
            H[M.Clamp((int)at + dir * 10, 0, W - 1)] = Math.Max(0, At(at + dir * 10) - 2 * PerLeaf);
            return true;
        }

        public bool Under(double x, double y) { return Math.Abs(y - floor + Math.Min(6, At(x)) * .5) < 6 + At(x) * .5 && Near(x) > .8; }

        double Near(double x)
        {
            double n = 0;
            for (int i = -4; i <= 4; i++) n += At(x + i);
            return n;
        }

        public void Grab(double x) { Held = true; Moved = false; handX = x; }

        /// The hand pushes leaves along the ground.
        public void Push(double x)
        {
            while (Held && Math.Abs(x - handX) >= 2)
            {
                int dir = x > handX ? 1 : -1;
                double got = Take(handX, 4, 1.6);
                handX += dir * 2;
                if (got > 0) { Heap(M.Clamp(handX + dir * 4, 5, W - 6), 4, got); Moved = true; }
            }
        }

        public void Release(double vx, double vy)
        {
            if (!Held) return;
            Held = false;
            double speed = Math.Sqrt(vx * vx + vy * vy);
            if (!Moved && speed < .5) Burst(handX, 6, 1.5, 0, 2);
            else if (speed > 1) Burst(handX + Math.Sign(vx) * 4, 7, M.Clamp(speed * .8, .8, 2.8), M.Clamp(vx * .5, -1.8, 1.8), 6);
        }

        public void Step(double dt, bool visible)
        {
            next -= dt;
            if (next < 0)
            {
                next = Rnd(.8, 3.6);
                if (Air.Count < 90) Air.Add(new Leaf { X = Rnd(Def.Tree[0], Def.Tree[1]), Y = Rnd(Def.Tree[2], Def.Tree[3]), Vy = .1, Turn = Rnd(0, 6), Color = Color });
            }
            double steps = Math.Min(dt, .2) * 60;
            for (int i = Air.Count - 1; i >= 0; i--)
            {
                Leaf l = Air[i];
                l.Turn += .05 * steps;
                double drag = Math.Pow(.955, steps);
                l.Vx = l.Vx * drag + Math.Sin(l.Turn) * .018 * steps;
                l.Vy = l.Vy > .34 ? l.Vy * drag : l.Vy + .035 * steps;
                l.X = M.Clamp(l.X + l.Vx * steps, 0, W - 1);
                l.Y += l.Vy * steps;
                if (l.Y < floor - At(l.X) || l.Vy < 0) continue;
                H[(int)l.X] += PerLeaf;
                Air.RemoveAt(i);
            }
            // the wind takes loose leaves sooner than the heap
            double keep = Math.Exp(-dt / 700), kept = Math.Exp(-dt / 5000);
            for (int x = 0; x < W; x++) H[x] *= Math.Abs(x - Def.Pile) > 20 ? keep : kept;
            // slopes settle
            for (int pass = 0; pass < 2; pass++)
                for (int x = 1; x < W; x++)
                {
                    double d = H[x] - H[x - 1];
                    if (Math.Abs(d) <= 1.1) continue;
                    double m = (Math.Abs(d) - 1.1) * .45 * Math.Sign(d);
                    H[x] -= m;
                    H[x - 1] += m;
                }
        }
    }
}
