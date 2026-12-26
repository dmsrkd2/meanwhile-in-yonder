using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// Being carried by a boat, a tram or a carousel. Anybody dropped on a deck stays on it.
    public partial class Village
    {
        /// Where a passenger is right now: left edge and row of the feet.
        public void RideSpot(Loose l, out double x, out double y)
        {
            Thing t = l.Ride;
            if (t.Def.Spin != null)
            {
                double a = SpinAngle(t, l.RideAt);
                x = t.X + t.Def.Spin.Cx + Math.Sin(a) * t.Def.Spin.Rx - 4;
                y = Place.Floor + t.Y + t.Def.Spin.Cy - 1 + SpinBob(l.RideAt);
                return;
            }
            if (t.Def.Seats.Count > 0)
            {
                double[] seat = t.Def.Seats[(int)l.RideAt];
                x = t.X + t.Dx + seat[0];
                y = Place.Floor + t.Y + t.Dy + seat[1];
                return;
            }
            x = t.X + t.Dx + l.RideAt;
            y = Place.Floor + t.Y + t.Dy + t.Def.Deck[l is Person || t.Def.Deck.Length < 5 ? 2 : 4];
        }

        public double SpinAngle(Thing t, double seat) { return (Seconds / t.Def.Spin.Period + seat / t.Def.Spin.Colors.Length) * Math.PI * 2; }
        public double SpinBob(double seat) { return Math.Round(Math.Sin(Seconds * 2.4 + seat * 1.9) * 1.6); }

        IEnumerable<Loose> Passengers(Thing t)
        {
            foreach (Person p in People) if (p.State == Doing.Riding && p.Ride == t) yield return p;
            if (Dog != null && Dog.State == DogDoing.Riding && Dog.Ride == t) yield return Dog;
            foreach (Cat c in Cats) if (c.State == CatDoing.Riding && c.Ride == t) yield return c;
        }

        /// A deck under something that falls from row "from", or lies within reach of a hand that lets go.
        Thing DeckAt(Loose l, double from, double reach)
        {
            if (l.Hops) return null;
            foreach (Thing t in Things)
            {
                double[] d = t.Def.Deck;
                if (d == null) continue;
                double x = l.Hx + 5 - t.X - t.Dx, y = Place.Floor + t.Y + t.Dy + d[2];
                if (x < d[0] || x > d[1]) continue;
                // a boat lies below the quay, so its passengers are caught before they reach the ground
                double top = t.Def.Layer == "water" ? Math.Min(y, Place.Floor - 1) : y;
                if (t.Def.Spin != null ? l.Hy > y - d[3] && FreeSeat(t) >= 0 : from <= y + reach && l.Hy >= top - reach) return t;
            }
            return null;
        }

        int FreeSeat(Thing t)
        {
            int best = -1;
            double front = -2;
            for (int i = 0; i < t.Def.Spin.Colors.Length; i++)
            {
                bool taken = false;
                foreach (Loose l in Passengers(t)) if ((int)l.RideAt == i) taken = true;
                double near = Math.Cos(SpinAngle(t, i));
                if (!taken && near > front) { front = near; best = i; }
            }
            return best;
        }

        bool Board(Loose l, Thing t)
        {
            if (t.Def.Spin != null)
            {
                int seat = FreeSeat(t);
                if (seat < 0) return false;
                l.RideAt = seat;
            }
            else if (t.Def.Seats.Count > 0)
            {
                int seat = l is Person ? 0 : 1;
                foreach (Loose o in Passengers(t)) if (o != l && (int)o.RideAt == seat) return false;
                l.RideAt = seat;
            }
            else if (l == Dog && t.Def.Layer == "water") l.RideAt = t.Def.Deck[1] - 3;
            else l.RideAt = M.Clamp(l.Hx - t.X - t.Dx, t.Def.Deck[0], t.Def.Deck[1] - 8);
            l.Ride = t;
            l.RideTime = l.Lane = l.Slide = 0;
            l.RideLength = Rnd(45, 90);
            l.RideLap = l.ToWater = l.ToIce = false;
            var p = l as Person;
            var c = l as Cat;
            if (p != null) { p.State = Doing.Riding; p.Time = 0; p.Slot = null; p.Look = 0; p.GoingHome = false; }
            else if (c != null) { c.State = CatDoing.Riding; c.Time = 0; }
            else Dog.Go(DogDoing.Riding);
            if (t.Def.Travel > 0 && t.Def.Driver) t.StopLeft = Math.Min(t.StopLeft, 5);
            return true;
        }

        /// The owner steps on by himself and the dog comes along.
        void BoardTogether(Person p, Thing t)
        {
            p.Hx = p.X;
            if (!Board(p, t)) { Done(p); return; }
            if (t.Def.Layer == "street" || Dog == null || Dog.Owner != p || Math.Abs(Dog.X - p.X) > 60 || Dog.State > DogDoing.Nap) return;
            Dog.Hx = p.X + (p.RideAt - 12 < t.Def.Deck[0] ? 11 : -12);
            Dog.WithOwner = Board(Dog, t);
        }

        void HopOff(Loose l)
        {
            double x, y;
            RideSpot(l, out x, out y);
            l.Hx = M.Clamp(x, 0, W - 14);
            l.Hy = y;
            l.Vx = 0;
            l.Vy = -1.5;
            l.Hops = true;
            l.Ride = null;
            l.ToWater = l.ToIce = false;
            var p = l as Person;
            var c = l as Cat;
            if (p != null) { p.State = Doing.Flying; p.Time = 0; p.Frozen = "arms_up"; p.Carried = ""; p.LosesHat = false; }
            else if (c != null) { c.State = CatDoing.Flying; c.Time = 0; }
            else Dog.Go(DogDoing.Flying);
        }

        /// Keeps a passenger in place. False once the ride is over.
        bool Carry(Loose l, double dt, out double x)
        {
            Thing t = l.Ride;
            l.RideTime += dt;
            double y;
            RideSpot(l, out x, out y);
            if (x > W || x < -14) l.RideLap = true;
            bool over = t.Def.Spin != null ? l.RideTime > l.RideLength : t.Stopped && (l.RideLap || l.RideTime > 240);
            if (t.Def.Waits && t.Stopped && l.RideTime > 24 && !(l is Person)) over = true;
            if (l == Dog && Dog.WithOwner) over = Dog.Owner.State != Doing.Riding;
            if (!over || x < 0 || x > W - 14) return true;
            HopOff(l);
            return false;
        }

        // ice
        /// Lets something slide on after it came down on the ice.
        void Glide(Loose l, ref double x, double dt)
        {
            x += l.Slide * dt;
            l.Slide *= Math.Exp(-dt * .95);
            if (x < 2) { x = 2; l.Slide = Math.Abs(l.Slide) * .6; }
            if (x > W - 16) { x = W - 16; l.Slide = -Math.Abs(l.Slide) * .6; }
            if (Math.Abs(l.Slide) > 14 && Random.NextDouble() < dt * 14) Spray(x + 5, Place.Ice, 1, 1, SnowBit);
        }

        bool Sliding(Loose l) { return Math.Abs(l.Slide) > 6; }

        void Drift(Loose l, double goal, double dt)
        {
            double d = goal - l.Lane;
            l.Lane += Math.Sign(d) * Math.Min(Math.Abs(d), 11 * dt);
        }

        void Skate(Person p, double dt)
        {
            Drift(p, Place.Ice - Place.Floor - 1, dt);
            p.Beat -= dt;
            double t = p.Time % 47;
            if (t > 45) { p.Stance = "flop"; Glide(p, ref p.X, dt); return; }
            if (p.Beat <= 0) { p.Beat = Rnd(3, 8); if (p.Time > 1) p.Dir = -p.Dir; }
            if (p.X < 40) p.Dir = 1;
            if (p.X > W - 60) p.Dir = -1;
            p.Slide += (p.Dir * 24 - p.Slide) * Math.Min(1, dt * 1.6);
            p.X += p.Slide * dt;
            p.Stance = p.Time % 1.5 < .55 ? "walk1" : "stand";
        }
    }
}
