using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// A speck of snow, dust or water.
    public struct Bit
    {
        public double X, Y, Vx, Vy;
        public int Life, Color;
    }

    /// Something that can be lifted and thrown. Hx and Hy are the feet.
    public class Loose
    {
        public double Hx, Hy, Vx, Vy;
        public bool ToWater, ToIce;
        /// Rows below the usual floor, out on the ice, and the speed there.
        public double Lane, Slide;
        /// The vehicle, the spot on it, and whether it has been out of sight since.
        public Thing Ride;
        public double RideAt, RideTime, RideLength;
        public bool RideLap, Hops;
        /// Quarter turns, for rolling downhill.
        public int Turn;
        /// Caught by the sails: seconds left on them, distance from the hub, and which sail. Once per flight.
        public double MillTime, MillArm;
        public int MillSail;
        public bool Caught;
        /// An open umbrella slows the fall.
        public bool Parasol;
    }

    /// Lifting, throwing and landing.
    public partial class Village
    {
        const double Gravity = .1, FlopSeconds = 2;
        public const int SnowBit = 0xf0f2fb, DustBit = 0xb8a8a8, WaterBit = 0xb8d4ec;

        public readonly List<Bit> Bits = new List<Bit>();
        public Person HeldPerson;
        public double HandX, HandY;
        Person pressed;
        bool pressedDog, dogHeld;
        double pressX, pressY, handDebt;

        public bool Holding { get { return HeldPerson != null || dogHeld || pressed != null || pressedDog || heldCat != null || pressedCat != null || HeldToy || Snow != null && Snow.Held != null || Leaves != null && Leaves.Held; } }

        /// True while something flies or is held, so that it is drawn more often.
        public bool Lively
        {
            get
            {
                if (Holding || ToysBusy || Snow != null && Snow.Busy || Leaves != null && Leaves.Busy || AwningDip > 0) return true;
                foreach (Thing t in Things) if (t.Def.Travel > 20 && !t.Stopped && t.X + t.Dx < W) return true;
                foreach (Cat c in Cats) if (c.State == CatDoing.Flying || Sliding(c)) return true;
                if (Scene == "baguette" || Scene == "slide" || Scene == "roll" || Scene == "gust") return true;
                foreach (Person p in People) if (p.State >= Doing.Flying && p.State <= Doing.Swimming) return true;
                return Dog != null && (Dog.State == DogDoing.Flying || Dog.State == DogDoing.Shake || Dog.State == DogDoing.Run || Dog.State == DogDoing.Slide);
            }
        }

        public void Spray(double x, double y, int n, double v, int color, double width = 4)
        {
            for (int i = 0; i < n && Bits.Count < 300; i++)
                Bits.Add(new Bit { X = x + (Random.NextDouble() - .5) * width, Y = y, Vx = (Random.NextDouble() - .5) * v, Vy = -(.2 + Random.NextDouble()) * v * .7, Life = 24 + Random.Next(22), Color = color });
        }

        /// Snow and leaves break a fall.
        bool Soft { get { return Place.Surface == "snow" || Place.Surface == "leaves"; } }
        int GroundBit { get { return Place.Surface == "snow" ? SnowBit : Place.Surface == "leaves" ? 0xe8b03c : Place.Surface == "wet" ? WaterBit : DustBit; } }

        void StepBits(int steps)
        {
            for (int i = Bits.Count - 1; i >= 0; i--)
            {
                Bit b = Bits[i];
                b.X += b.Vx * steps;
                b.Y += b.Vy * steps;
                b.Vy += .07 * steps;
                b.Life -= steps;
                if (b.Life <= 0) Bits.RemoveAt(i); else Bits[i] = b;
            }
        }

        /// Something other than snow is under the pointer.
        public bool CanTouch(double x, double y) { return DogAt(x, y) || CatAt(x, y) != null || PersonAt(x, y) != null || HouseAt(x, y) || ClipAt(x, y) != null || ToyAt(x, y) != ""; }

        bool HouseAt(double x, double y)
        {
            if (!Place.Sleeps || People.Count == 0 || People[0].State != Doing.Inside) return false;
            foreach (Thing t in Things)
                if (!double.IsNaN(t.Def.Home) && t.Def.Sprite != null && x > t.X && x < t.X + t.Def.Sprite.Image.W - 8 && y < Place.Floor && y > Place.Floor - 40) return true;
            return false;
        }

        /// Lets the owner and the dog come out for a moment in the middle of the night.
        void Knock()
        {
            foreach (Person p in People)
                if (p.State == Doing.Inside && p.Def.Has("has_dog")) { p.VisitUntil = Seconds + 80; p.HoldInside = 0; }
        }

        bool PressPerson(double x, double y)
        {
            if (MascotAt(x, y)) { MascotHop = .6; return true; }
            if (DogAt(x, y)) pressedDog = true;
            else if ((pressedCat = CatAt(x, y)) != null) { }
            else
            {
                pressed = PersonAt(x, y);
                if (pressed == null)
                {
                    Clip clip = ClipAt(x, y);
                    if (clip != null) { clip.Tapped = 0; return true; }
                    string toy = ToyAt(x, y);
                    if (toy != "") { PressToy(toy, x, y); return true; }
                    if (!HouseAt(x, y)) return false;
                    Knock();
                    return true;
                }
            }
            pressX = HandX = x;
            pressY = HandY = y;
            return true;
        }

        /// Moves whatever the hand holds.
        public void Drag(double x, double y)
        {
            HandX = x;
            HandY = y;
            if (Snow != null) { Snow.PointerX = x; Snow.PointerY = y; }
            if (Leaves != null && Leaves.Held) { Leaves.Push(x); return; }
            if (HeldToy) { DragToy(x, y); return; }
            if (Math.Abs(x - pressX) < 3 && Math.Abs(y - pressY) < 3) return;
            if (pressed != null) { Lift(pressed); pressed = null; }
            if (pressedDog) { pressedDog = false; dogHeld = true; Dog.Lift(this); }
            if (pressedCat != null) { LiftCat(pressedCat); pressedCat = null; }
        }

        void Lift(Person p)
        {
            string pose = p.Pose;
            p.Frozen = p.State == Doing.Acting && p.Look <= 0 && p.Action.Effect != "skate" && p.Action.Poses.Count > 0 && p.Action.Poses[0].Key != "stand" && p.Action.Id != "gaze" ? pose : "";
            p.Carried = p.Frozen == "" ? "" : p.Action.Effect;
            p.Hx = p.X;
            p.Hy = p.BaseY(this);
            p.Vx = p.Vy = p.Lane = p.Slide = p.HopY = 0;
            p.Turn = 0;
            p.Hops = false;
            p.Ride = null;
            p.Stance = "";
            p.Slot = null;
            p.Ball = null;
            p.Running = p.Parasol = false;
            p.Look = 0;
            p.GoingHome = false;
            p.ToWater = false;
            p.State = Doing.Held;
            p.Time = 0;
            HeldPerson = p;
        }

        /// Lets go. The speed is in pixels per sixtieth of a second.
        public void Release(double vx, double vy)
        {
            if (HeldToy) { ReleaseToy(vx, vy); return; }
            if (pressed != null) { pressed.Look = 1.9; pressed = null; }
            if (pressedDog) { pressedDog = false; Dog.Look = 2.4; }
            if (pressedCat != null) { pressedCat.Wait = Math.Max(pressedCat.Wait, 4); pressedCat.Dir = -pressedCat.Dir; pressedCat = null; }
            if (heldCat != null) LetCatGo(vx, vy);
            if (HeldPerson != null)
            {
                Person p = HeldPerson;
                HeldPerson = null;
                Throw(p, vx, vy);
                double speed = Math.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy);
                p.ToWater = OverWater(p);
                p.ToIce = ForIce(p);
                Thing deck = speed < 2 ? DeckAt(p, p.Hy, 7) : null;
                if (deck != null && Board(p, deck)) { if (Leaves != null) Leaves.Release(0, 0); return; }
                if (speed < .8 && !p.ToWater && !p.ToIce && p.Hy > FloorAt(p.Hx + 4) - 16) { PutDown(p); return; }
                p.LosesHat = p.ToIce ? false : p.Def.Has("loses_hat") && p.Frozen == "" ? speed > 2.6 && Random.NextDouble() < .3 : p.Def.Has("loses_hat") && speed > 3.6 && Random.NextDouble() < .15;
                if (p.LosesHat) p.Frozen = p.Carried = "";
                p.HatX = p.Hx + 1;
                p.HatY = p.Hy - 11;
                p.HatVy = Math.Min(-.4, p.Vy * 1.1);
                p.State = Doing.Flying;
                p.Time = 0;
                if (p.Def.Has("has_dog") && Dog != null) Dog.Chase(p);
            }
            if (dogHeld)
            {
                dogHeld = false;
                Throw(Dog, vx, vy);
                Dog.ToWater = OverWater(Dog);
                Dog.ToIce = ForIce(Dog);
                Dog.Hops = Dog.WithOwner = false;
                Dog.Go(DogDoing.Flying);
                Thing deck = DeckAt(Dog, Dog.Hy, 7);
                if (deck != null && Board(Dog, deck)) return;
                Person owner = Dog.Owner;
                if (Math.Abs(Dog.Vx) > 1 && owner.State == Doing.Acting || owner.State == Doing.Idle && Math.Abs(Dog.Vx) > 1) { owner.Slot = null; owner.Fetching = true; owner.State = Doing.Idle; owner.Wait = .6; owner.Look = .6; }
            }
            if (Leaves != null) Leaves.Release(vx, vy);
            if (Snow != null && Snow.Held != null)
            {
                Ball b = Snow.Held;
                Snow.Release(vx, vy);
                if (Dog != null && Math.Abs(b.Vx) > .9) Dog.Chase(b);
            }
        }

        static void Throw(Loose p, double vx, double vy)
        {
            p.Vx = M.Clamp(vx, -3.8, 3.8);
            p.Vy = M.Clamp(vy, -4.2, 3);
            p.Caught = p.Parasol = false;
            p.MillTime = 0;
        }

        bool OverWater(Loose p) { return Place.WaterY > 0 && !Place.WetStreet && p.Hy > Place.WaterY + 3; }

        /// Whatever is really thrown comes down on the ice in front.
        bool ForIce(Loose p) { return Place.Ice > 0 && (Math.Abs(p.Vx) + Math.Abs(p.Vy) > .8 || p.Hy > Place.Floor + 4); }

        double Bottom(Loose p, double x) { return p.ToIce ? Place.Ice : p.ToWater ? Place.WaterY + 9 : FloorAt(x); }

        /// The hand pulls softly; people do not go below the ground, only into open water.
        void Follow(Loose p, double lift)
        {
            p.Hx += (M.Clamp(HandX - 4, 0, W - 12) - p.Hx) * .35;
            p.Hy += (HandY + lift - p.Hy) * .35;
            double low = Place.WaterY > 0 && !Place.WetStreet ? Place.WaterY + 12 : Place.Ice > 0 ? Place.Ice : FloorAt(p.Hx + 4);
            if (p.Hy > low) p.Hy = low;
        }

        /// One sixtieth of a second of flight. True on landing.
        bool Fly(Loose p)
        {
            if (p.MillTime > 0) { Whirl(p); return false; }
            if (p is Cat) p.Vy = Math.Min(2.6, p.Vy + Gravity * .85);
            else p.Vy += Gravity;
            if (Raining && p is Person) Float(p);
            p.Hx += p.Vx;
            p.Hy += p.Vy;
            if (p.Hx < 0) { p.Hx = 0; p.Vx *= -.4; }
            if (p.Hx > W - 12) { p.Hx = W - 12; p.Vx *= -.4; }
            Bounce(p);
            if (!p.Caught) { if (Place.Mills.Count > 0 && p is Person) CatchBySail(p); if (Place.Blossom != null) ShakeTree(p); if (Place.Leaves != null) ShakeGinkgo(p); }
            Thing deck = p.Vy > 0 ? DeckAt(p, p.Hy - p.Vy, 0) : null;
            if (deck != null && Board(p, deck)) return false;
            double low = Bottom(p, p.Hx + 4);
            if (p.Hy < low || p.Vy < 0) return false;
            p.Hy = low;
            return true;
        }

        /// A cloth awning throws people back up and lets them roll off its edge.
        void Bounce(Loose p)
        {
            double[] a = Place.Awning;
            if (a == null || p.Vy < .9) return;
            double y = Place.Floor + a[2], x = p.Hx + 5;
            if (x < a[0] || x > a[1] || p.Hy < y || p.Hy - p.Vy >= y) return;
            p.Hy = y;
            p.Vy = -Math.Min(p.Vy * .7, 3);
            p.Vx = p.Vx * .8 + (x > (a[0] + a[1]) / 2 ? .5 : -.5);
            AwningDip = 1;
            MakeSound(.45);
        }

        void LetCatGo(double vx, double vy)
        {
            Cat c = heldCat;
            heldCat = null;
            // as far as the hand sends it, but always as a leap
            Throw(c, vx * 1.1, Math.Min(vy * 1.05, -.6));
            c.Hx = M.Clamp(c.Hx - 6, 0, W - 14);
            c.Hops = c.ToWater = false;
            c.ToIce = ForIce(c);
            c.State = CatDoing.Flying;
            c.Time = 0;
            Thing deck = DeckAt(c, c.Hy, 7);
            if (deck != null) Board(c, deck);
        }

        void UpdateHandling(double dt)
        {
            handDebt = Math.Min(handDebt + dt * 60, 60);
            int steps = (int)handDebt;
            handDebt -= steps;
            if (steps == 0) return;
            StepBits(steps);
            for (int i = 0; i < steps; i++)
            {
                if (HeldPerson != null) { Follow(HeldPerson, 9); HeldPerson.X = HeldPerson.Hx; }
                if (Logs.Count > 0) StepLogs();
                if (dogHeld) Follow(Dog, 5);
                if (heldCat != null)
                {
                    double was = heldCat.Hx;
                    Follow(heldCat, 8);
                    heldCat.Lag = Math.Abs(heldCat.Hx - was) < .5 ? 0 : heldCat.Hx > was ? -1 : 1;
                    heldCat.X = heldCat.Hx;
                }
                foreach (Cat c in Cats)
                {
                    if (c.State != CatDoing.Flying) continue;
                    bool down = Fly(c);
                    c.X = c.Hx;
                    if (down) LandCat(c);
                }
                foreach (Person p in People)
                {
                    if (p.State != Doing.Flying) continue;
                    bool down = Fly(p);
                    p.X = p.Hx;
                    if (down) Land(p);
                }
                if (Dog != null && Dog.State == DogDoing.Flying && Fly(Dog)) Dog.Land(this);
                foreach (Person p in People) if (p.LosesHat) DropHat(p);
            }
        }

        void Land(Person p)
        {
            p.X = p.Hx;
            p.Time = 0;
            if (p.Hops) { p.Hops = false; p.Frozen = ""; Done(p); return; }
            if (p.Vx != 0) p.Dir = p.Vx < 0 ? -1 : 1;
            if (p.Parasol) { p.Parasol = false; p.Frozen = ""; p.State = Doing.Idle; p.Wait = 2.5; p.Look = 1.4; return; }
            if (p.ToWater)
            {
                p.State = Doing.Swimming;
                Spray(p.X + 4, Place.WaterY + 3, 26, 2.4, WaterBit, 8);
                MakeSound(.7);
                return;
            }
            p.State = Doing.Flopped;
            if (p.ToIce) { p.Lane = Place.Ice - Place.Floor; p.Slide = p.Vx * 40; }
            double y = FloorAt(p.X + 4) + p.Lane;
            if (Leaves != null && Leaves.At(p.X + 5) > .8) Leaves.Burst(p.X + 5, 9, 2.6, p.Vx * .25, 9);
            else Spray(p.X + 5, y - 1, Place.Surface == "snow" ? 24 : 9, 2, GroundBit, 11);
            if (Snow != null) { double got = Snow.Dig(p.X + 5, 5, .8, .8); Snow.Heap(p.X + 5, 11, got); }
            MakeSound(.6);
        }

        public Action<double> Thump;
        /// Signs and other pictures that answer to a touch.
        public class Clip { public ClipDef Def; public double Tapped = -1; }
        public readonly List<Clip> Clips = new List<Clip>();
        Clip ClipAt(double x, double y) { return Clips.Find(delegate(Clip c) { return c.Def.Tap > 0 && x >= c.Def.X && x < c.Def.X + c.Def.W && y >= c.Def.Y && y < c.Def.Y + c.Def.Grid.H; }); }
        /// Highest row that answers to the pointer.
        public int TouchTop { get { int top = Place.Floor - 46; foreach (Clip c in Clips) if (c.Def.Tap > 0) top = Math.Min(top, c.Def.Y); foreach (Thing t in Things) if (t.Def.Deck != null) top = Math.Min(top, Place.Floor + t.Y + (int)t.Def.Deck[2] - 18); return Math.Min(top, ToyTop); } }
        void MakeSound(double k) { if (Thump != null) Thump(k); }

        /// The hat sails down slowly and waits above the head until its owner stands up.
        void DropHat(Person p)
        {
            if (p.State == Doing.Flying) p.HatX += p.Vx * .8;
            else p.HatX += (p.X + 2 - p.HatX) * .06;
            p.HatVy = Math.Min(.75, p.HatVy + .05);
            double head = (p.State == Doing.Flying ? Place.Floor + 40 : FloorAt(p.X + 4)) - 12;
            p.HatY = Math.Min(head, p.HatY + p.HatVy);
            if (p.State != Doing.Flying && p.State != Doing.Flopped && p.State != Doing.Swimming && p.HatY >= head - 1) p.LosesHat = false;
        }

        void Flopped(Person p, double before)
        {
            double up = FlopSeconds + (Soft ? 0 : .8);
            if (before < up && p.Time >= up && Soft && !p.LosesHat) p.SnowHat = .8;
            if (before < up + .8 && p.Time >= up + .8) Spray(p.X + 4, FloorAt(p.X + 4) + p.Lane - (Soft ? 11 : 5), 9, 1.2, GroundBit, 7);
            if (p.Time > up + 1.9 && !(p.LosesHat && p.Time < up + 6)) { p.LosesHat = false; Done(p); }
        }

        void Swim(Person p, double before)
        {
            if ((int)(before * 2) != (int)(p.Time * 2) && p.Time < 3) Spray(p.X + 4, Place.WaterY + 4, 3, 1, WaterBit, 9);
            if (before < 3 && p.Time >= 3) Spray(p.X + 4, Place.Floor - 3, 8, 1, WaterBit, 7);
            if (p.Time > 3.6 && p.Time < 5.4 && (int)(before * 8) != (int)(p.Time * 8)) Spray(p.X + 4, Place.Floor - 8, 3, 1.5, WaterBit, 7);
            if (p.Time > 6 && !(p.LosesHat && p.Time < 9)) { p.LosesHat = false; Done(p); }
        }

        /// Set down gently: do whatever this spot is good for.
        void PutDown(Person p)
        {
            p.X = p.Hx;
            p.Time = 0;
            Option best = null;
            foreach (Thing t in Things)
                foreach (Slot s in t.Slots)
                {
                    if (Taken(s, p) || Moving(t)) continue;
                    bool here = s.Def.Spread > 0 ? p.X >= s.X && p.X <= s.X + s.Def.Spread : Math.Abs(s.X - p.X) < 11;
                    if (!here) continue;
                    foreach (string id in s.Def.Actions)
                    {
                        ActionDef a;
                        if (!Lib.Actions.TryGetValue(id, out a) || a.Id == "stroll" || !Offered(a, s, s.X)) continue;
                        double k = Score(p, a, s) * (s.Def.Spread > 0 ? .02 : 1);
                        if (k > 0 && (best == null || k > best.Score)) best = new Option { Score = k, Action = a, Slot = s, X = s.Def.Spread > 0 ? p.X : s.X };
                    }
                }
            if (best == null) { p.State = Doing.Idle; p.Wait = 4; p.Look = 1.2; return; }
            Take(p, best);
            p.X = best.X;
            Begin(p);
        }
    }
}
