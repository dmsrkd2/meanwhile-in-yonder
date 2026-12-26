using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public enum CatDoing { Sit, Walk, Held, Flying, Riding }

    public class Cat : Loose
    {
        public double X, Seat, Time, Wait = 20;
        public int Coat, Dir = 1;
        /// Lives here, or only came to look.
        public bool Resident, Leaving;
        public CatDoing State = CatDoing.Walk;
        public double Speed = 14, Crouch;
        /// Seconds it puts up with a hand.
        public double Patience;
        /// Had enough, and trots off after landing.
        public bool Fled;
        public bool Squirms { get { return State == CatDoing.Held && Time > Patience - 1; } }
        /// How the ears trail behind while it is carried.
        public int Lag;
    }

    public partial class Village
    {
        public readonly List<Cat> Cats = new List<Cat>();
        Cat heldCat, pressedCat;
        double catsTime = -1;
        int catsCome;

        public void CallCats() { if (Place.Cats != null) { catsTime = 0; catsCome = 0; } }

        void StartCats()
        {
            Cats.Clear();
            heldCat = pressedCat = null;
            catsTime = -1;
            if (Place.Strays == null) return;
            foreach (int coat in Place.Strays)
            {
                double x = Rnd(50, W - 80);
                Cats.Add(new Cat { X = x, Seat = x, Coat = coat, Resident = true, State = CatDoing.Sit, Wait = Rnd(10, 50), Dir = Random.Next(2) * 2 - 1 });
            }
        }

        public double CatFeet(Cat c)
        {
            if (c.State == CatDoing.Held || c.State == CatDoing.Flying) return c.Hy;
            if (c.State != CatDoing.Riding) return FloorAt(c.X + 4) + c.Lane;
            double x, y;
            RideSpot(c, out x, out y);
            return y;
        }

        Cat CatAt(double x, double y)
        {
            foreach (Cat c in Cats)
            {
                double b = CatFeet(c);
                if (c.State != CatDoing.Held && c.State != CatDoing.Flying && x > c.X - 3 && x < c.X + 11 && y > b - 9 && y < b + 2) return c;
            }
            return null;
        }

        void LiftCat(Cat c)
        {
            heldCat = c;
            c.Hx = c.X;
            c.Hy = CatFeet(c);
            c.Ride = null;
            c.Lane = c.Slide = c.Crouch = 0;
            c.State = CatDoing.Held;
            c.Time = 0;
            c.Patience = Rnd(3, 5);
            c.Fled = false;
        }

        /// Cats come down on their feet and act as if nothing had happened.
        void LandCat(Cat c)
        {
            c.X = c.Hx;
            c.Time = 0;
            if (c.Vx != 0) c.Dir = c.Vx < 0 ? -1 : 1;
            if (c.ToIce) { c.Lane = Place.Ice - Place.Floor; c.Slide = c.Vx * 34; }
            if (!c.Hops) { Spray(c.X + 5, FloorAt(c.X + 5) + c.Lane - 1, 3, .9, GroundBit, 7); c.Crouch = .35; }
            c.Hops = false;
            c.State = CatDoing.Sit;
            c.Wait = Rnd(2.5, 5);
            // still full of speed, it runs on for a few steps
            if (!c.ToIce && Math.Abs(c.Vx) > 1.4) Stroll(c, c.X + c.Vx * 13, 62);
            else if (c.Fled) Stroll(c, c.X + c.Dir * Rnd(30, 55), 34);
            c.Fled = false;
        }

        void Stroll(Cat c, double x, double speed)
        {
            c.Seat = M.Clamp(x, 10, W - 24);
            c.Speed = speed;
            c.State = CatDoing.Walk;
            c.Time = 0;
        }

        void UpdateCats(double dt)
        {
            if (Place.Cats != null) Gather(dt);
            Cat freed = null;
            foreach (Cat c in Cats)
            {
                c.Time += dt;
                if (c.Crouch > 0) c.Crouch -= dt;
                switch (c.State)
                {
                    case CatDoing.Held: if (c.Time > c.Patience) { freed = c; } continue;
                    case CatDoing.Flying: continue;
                    case CatDoing.Riding: double x; if (Carry(c, dt, out x)) c.X = x; continue;
                }
                if (Sliding(c)) { Glide(c, ref c.X, dt); continue; }
                Drift(c, 0, dt);
                bool scared = Scene == "" && Dog != null && Dog.State == DogDoing.Run && Math.Abs(Dog.X - c.X) < 20;
                foreach (Person p in People) if (p.State == Doing.Flopped && p.Time < .2 && Math.Abs(p.X - c.X) < 40) scared = true;
                int away = Dog != null && c.X > Dog.X ? 1 : -1;
                if (!c.Resident && !c.Leaving && (scared || catsTime > 170 + c.Coat * 5)) { c.Leaving = true; c.Seat = (scared ? away : c.Coat % 2 == 0 ? 1 : -1) > 0 ? W + 30 : -40; c.Speed = scared ? 60 : 20; c.State = CatDoing.Walk; }
                else if (c.Resident && scared && c.Speed < 50) Stroll(c, c.X + away * 70, 60);
                if (c.State == CatDoing.Sit)
                {
                    if (!c.Resident || (c.Wait -= dt) > 0) continue;
                    Stroll(c, c.X + (Random.Next(2) * 2 - 1) * Rnd(25, 110), 13);
                    continue;
                }
                double far = c.Seat - c.X;
                c.Dir = far < 0 ? -1 : 1;
                c.X += c.Dir * Math.Min(Math.Abs(far), c.Speed * dt);
                if (Math.Abs(c.Seat - c.X) > .1) continue;
                c.State = CatDoing.Sit;
                c.Speed = 13;
                c.Time = 0;
                c.Wait = Rnd(20, 90);
                if (!c.Resident) c.Dir = c.Coat % 3 == 1 ? -1 : 1;
            }
            if (freed != null) { LetCatGo((freed.X > W - 110 ? -1 : freed.X < 110 ? 1 : Random.Next(2) * 2 - 1) * Rnd(.55, .8), -1.2); freed.Fled = true; }
            Cats.RemoveAll(delegate(Cat c) { return c.Leaving && c.State == CatDoing.Walk && (c.X < -14 || c.X > W + 4); });
        }

        void Gather(double dt)
        {
            if (catsTime < 0) return;
            catsTime += dt;
            if (catsCome < 6 && catsTime > 2 + catsCome * 11)
            {
                bool left = catsCome % 2 == 0;
                Cats.Add(new Cat { X = left ? -12 : W, Dir = left ? 1 : -1, Seat = Place.Cats[0] + catsCome * Place.Cats[1], Coat = catsCome, Speed = 26 });
                catsCome++;
            }
            if (catsTime > 60 && !Cats.Exists(delegate(Cat c) { return !c.Resident; })) catsTime = -1;
        }
    }
}
