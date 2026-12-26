using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public class Bird
    {
        public double X, Y, HomeX, Vx, Vy, Wait;
        public int Dir = 1;
        public bool Flying, Pecking;
    }

    /// Things that belong to travel places: boats, trains on rails, passers-by, pigeons.
    public partial class Village
    {
        public readonly List<Bird> Birds = new List<Bird>();
        public double RailX = double.NaN, StarTime = -1, StarX, PaperX = double.NaN;
        public int RailDir = 1;
        double railWait, passerWait, birdsAway;

        bool Moving(Thing t) { return t.Def.Travel > 0 && (!t.Stopped || t.StopLeft < (t.Def.Driver ? 12 : 3)); }

        void StartExtras()
        {
            People.RemoveAll(delegate(Person p) { return p.Passer; });
            RailX = double.NaN;
            StartGuests();
            StartToys();
            railWait = Rnd(12, 40);
            passerWait = Rnd(4, 20);
            Birds.Clear();
            if (Place.Pigeons != null)
                for (int i = 0; i < Place.Pigeons[2]; i++)
                {
                    double x = Rnd(Place.Pigeons[0], Place.Pigeons[1]);
                    Birds.Add(new Bird { X = x, HomeX = x, Dir = Random.Next(2) * 2 - 1, Wait = Rnd(0, 2) });
                }
            foreach (Thing t in Things)
                if (t.Def.Travel > 0) { t.Dx = 0; t.Stopped = true; t.StopLeft = Rnd(25, 70); }
        }

        void Leave(Person p)
        {
            p.State = Doing.Walking;
            p.Next = Doing.Leaving;
            p.Time = 0;
            p.TargetX = p.Dir < 0 ? -16 : W + 8;
        }

        void UpdateExtras(double dt)
        {
            People.RemoveAll(delegate(Person p) { return p.Gone; });
            foreach (Thing t in Things) if (t.Def.Rise > 0) RiseAndFall(t, dt); else if (t.Def.Travel > 0) Sail(t, dt);
            ChaseLate();
            if (Place.RailTrain != null) Rail(dt);
            if (Place.Passers.Count > 0) SendPasser(dt);
            if (Birds.Count > 0) UpdateBirds(dt);
            UpdateGuests(dt);
            if (Place.PaperBoat)
            {
                if (!double.IsNaN(PaperX)) { PaperX += dt * 5; if (PaperX > W) PaperX = double.NaN; }
            }
            if (Place.Star && (!Place.Clock && !Place.Sleeps || Phase == "night") || StarTime >= 0)
            {
                if (StarTime >= 0) { StarTime += dt; if (StarTime > 1.3) StarTime = -1; }
                else if (Visible && Random.NextDouble() < dt / 900) CallStar();
            }
        }

        public void CallPaperBoat() { PaperX = -8; }
        public void CallStar() { StarTime = 0; StarX = Rnd(60, 380); }

        /// A boat waits at its place, leaves over the right edge and comes back from the left.
        void Sail(Thing t, double dt)
        {
            t.Dy = Math.Round(Math.Sin(Seconds * 1.4) * t.Def.Bob);
            if (t.Stopped)
            {
                bool rower = !t.Def.Driver, coming = false;
                if (t.Def.Waits && !HasPerson(t)) { t.StopLeft = 4; return; }
                foreach (Person p in People)
                {
                    if (p.Slot == null || p.Slot.Thing != t) continue;
                    if (p.State == Doing.Walking) coming = true;
                    if (p.State == Doing.Acting && p.Action.Effect == "oar") rower = true;
                }
                if (!rower && Passengers(t).GetEnumerator().MoveNext())
                    foreach (Person p in People) if (p.Def.Likes.ContainsKey("row") && p.State == Doing.Acting) { p.Length = Math.Min(p.Length, p.Time + 1); hurryUntil = Seconds + 5; }
                if (!rower) { t.StopLeft = Math.Max(t.StopLeft, 20); return; }
                t.StopLeft -= dt;
                if (t.StopLeft <= 0 && !coming) { t.Stopped = false; t.AwayLeft = Rnd(t.Def.AwayMin, t.Def.AwayMax); if (!t.Def.Driver && !t.Def.Waits) Departed(t); }
                return;
            }
            double x = t.X + t.Dx;
            if (x > W + 6)
            {
                t.AwayLeft -= dt;
                if (t.AwayLeft < 0) { t.Dx = -70 - t.X; ComingBack(t); }
                return;
            }
            double speed = t.Def.Travel, left = -t.Dx;
            if (left > 0 && left < 24) speed *= .35 + .65 * left / 24;
            t.Dx += speed * dt;
            if (left > 0 && t.Dx >= 0) { t.Dx = 0; t.Stopped = true; t.StopLeft = Rnd(t.Def.StopMin, t.Def.StopMax); }
        }

        bool HasPerson(Thing t) { foreach (Loose l in Passengers(t)) if (l is Person) return true; return false; }

        void Rail(double dt)
        {
            if (double.IsNaN(RailX))
            {
                railWait -= dt;
                if (railWait > 0) return;
                RailDir = Random.Next(2) * 2 - 1;
                RailX = RailDir > 0 ? -Place.RailTrain.W : W;
                return;
            }
            RailX += RailDir * Place.RailSpeed * dt;
            if (RailX > W + 2 || RailX < -Place.RailTrain.W - 2) { RailX = double.NaN; railWait = Rnd(Place.RailMin, Place.RailMax); }
        }

        void SendPasser(double dt)
        {
            passerWait -= dt;
            if (passerWait > 0) return;
            passerWait = Rnd(Place.PasserMin, Place.PasserMax);
            int n = 0;
            foreach (Person p in People) if (p.Passer) n++;
            if (n >= 3) return;
            PersonDef def;
            string id = Place.Passers[Random.Next(Place.Passers.Count)];
            if (!Lib.People.TryGetValue(id, out def) || !def.Has("passer") || People.Exists(delegate(Person p) { return p.Def == def; })) return;
            var walker = new Person(def) { Dir = Random.Next(2) * 2 - 1 };
            walker.X = walker.Dir > 0 ? -12 : W + 4;
            Leave(walker);
            People.Add(walker);
        }

        bool Scares(Bird b)
        {
            foreach (Person p in People)
                if (p.State == Doing.Walking && Math.Abs(p.X + 4 - b.X) < 9 || p.State == Doing.Flying && Math.Abs(p.Hx + 4 - b.X) < 26 || p.State == Doing.Flopped && p.Time < .2 && Math.Abs(p.X + 4 - b.X) < 40) return true;
            return Dog != null && Dog.State == DogDoing.Run && Math.Abs(Dog.X + 5 - b.X) < 22 || !double.IsNaN(PointerX) && Math.Abs(PointerX - b.X) < 9;
        }

        void UpdateBirds(double dt)
        {
            bool scared = false;
            foreach (Bird b in Birds) if (!b.Flying && Scares(b)) scared = true;
            if (scared)
            {
                birdsAway = Rnd(14, 40);
                int side = Random.Next(2) * 2 - 1;
                foreach (Bird b in Birds)
                    if (!b.Flying) { b.Flying = true; b.Dir = side; b.Vx = side * Rnd(34, 60); b.Vy = -Rnd(28, 52); b.Y = 0; }
            }
            bool back = birdsAway > 0 && (birdsAway -= dt) <= 0;
            foreach (Bird b in Birds)
            {
                if (b.Flying && b.Vy < 0)
                {
                    b.X += b.Vx * dt;
                    b.Y += b.Vy * dt;
                    if (back) { b.Dir = b.X > b.HomeX ? -1 : 1; b.X = b.HomeX - b.Dir * 90; b.Y = -70 - Rnd(0, 20); b.Vy = 1; }
                }
                else if (b.Flying)
                {
                    double far = b.HomeX - b.X;
                    b.X += Math.Sign(far) * Math.Min(Math.Abs(far), 34 * dt);
                    b.Y = -Math.Abs(b.HomeX - b.X) * .8;
                    if (Math.Abs(b.HomeX - b.X) < .5) { b.Flying = false; b.Y = 0; b.Wait = Rnd(.5, 2); }
                }
                else
                {
                    b.Wait -= dt;
                    if (b.Wait > 0) continue;
                    b.Pecking = !b.Pecking;
                    b.Wait = b.Pecking ? Rnd(.15, .4) : Rnd(.4, 2.6);
                    if (Random.NextDouble() < .3) { b.Dir = Random.Next(2) * 2 - 1; b.X = M.Clamp(b.X + b.Dir * 2, Place.Pigeons[0], Place.Pigeons[1]); b.HomeX = b.X; }
                }
            }
        }
    }
}
