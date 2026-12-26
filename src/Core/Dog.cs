using System;

namespace Meanwhile.Core
{
    public enum DogDoing { Sit, Walk, Run, Nap, Inside, Held, Flying, Buried, Shake, Swim, Aboard, Riding, Slide, Scene }

    /// Stays with its owner, runs after what is thrown.
    public class Dog : Loose
    {
        public readonly Person Owner;
        public double X, Time, Look, GoalX, Mood;
        public int Dir = 1;
        public DogDoing State = DogDoing.Sit;
        Loose chasedPerson;
        Ball chasedBall;
        /// Pose, hop and depth while a scene is played.
        public string Act = "sit";
        public double HopY, Sink;
        /// Seconds of joy left after seeing the owner again.
        public double Greet;
        /// On a ride with the owner, so they get off together.
        public bool WithOwner;
        /// Seconds it stays in its own house during the day.
        public double Stay;
        bool slid, homing, happy;
        double chaseTime, side = -1, wander;

        public Dog(Person owner) { Owner = owner; }

        public void Go(DogDoing s) { State = s; Time = 0; }

        public string Pose
        {
            get
            {
                int beat = (int)(Time * 7) % 2;
                switch (State)
                {
                    case DogDoing.Walk: return (int)(Time * 9) % 2 == 0 ? "walk1" : "walk2";
                    case DogDoing.Run: return (int)(Time * 6) % 2 == 0 ? "run1" : "run2";
                    case DogDoing.Nap: return Look > 0 ? "front" : "nap";
                    case DogDoing.Held: return (int)(Time * 4) % 2 == 0 ? "held1" : "held2";
                    case DogDoing.Flying: return beat == 0 ? "fly1" : "fly2";
                    case DogDoing.Buried: return "front";
                    case DogDoing.Shake: return (int)(Time * 10) % 2 == 0 ? "shake1" : "shake2";
                    case DogDoing.Swim: return Time < 2.6 ? "front" : (int)(Time * 10) % 2 == 0 ? "shake1" : "shake2";
                }
                if (State == DogDoing.Scene) return Act;
                if (State == DogDoing.Riding && (Ride.Def.Rise > 0 || Ride.Def.Seats.Count > 0)) return RideTime % 5 > 4 ? "tilt" : "front";
                if (Greet > 0 && State == DogDoing.Sit) return (int)(Greet * 8) % 2 == 0 ? "wag" : "sit";
                if ((State == DogDoing.Riding && Ride.Def.Layer == "water" && !Ride.Stopped) || State == DogDoing.Aboard && Owner.Slot != null && !Owner.Slot.Thing.Stopped) return (int)(Time * 3) % 2 == 0 ? "paws1" : "paws2";
                if (Look > 0) return "front";
                return Time % 9 < 1.6 && (int)(Time * 6) % 2 == 0 ? "wag" : "sit";
            }
        }

        public double Hop { get { return State == DogDoing.Scene ? HopY : Greet > 0 && State == DogDoing.Sit ? Math.Abs(Math.Sin(Greet * 6)) * 3 : State == DogDoing.Shake && Time < .35 ? 3 * Math.Sin(Time / .35 * Math.PI) : 0; } }

        public void Chase(Loose p) { if (State == DogDoing.Riding || State == DogDoing.Slide) return; chasedPerson = p; chasedBall = null; Stay = chaseTime = 0; slid = homing = false; }
        public void Chase(Ball b) { if (State == DogDoing.Inside || State >= DogDoing.Aboard) return; chasedBall = b; chasedPerson = null; chaseTime = 0; homing = false; }

        public double FeetY(Village v)
        {
            if (State == DogDoing.Held || State == DogDoing.Flying) return Hy;
            if (State == DogDoing.Aboard) return Owner.BaseY(v);
            if (State == DogDoing.Riding) { double x, y; v.RideSpot(this, out x, out y); return y; }
            if (State == DogDoing.Swim && Time < 2.6) return v.Place.WaterY + 5;
            return v.FloorAt(X + 5) + Lane - (v.Snow == null ? 0 : 1) + (State == DogDoing.Scene ? Sink : 0) + (State == DogDoing.Buried ? v.Leaves != null ? Math.Max(0, 5 - v.Leaves.At(X + 5)) : 4 : 0);
        }

        public void Lift(Village v)
        {
            Hx = X;
            Hy = FeetY(v);
            chasedBall = null;
            chasedPerson = null;
            Look = Lane = Slide = HopY = Sink = 0;
            Turn = 0;
            Ride = null;
            homing = happy = false;
            Hops = WithOwner = ToWater = false;
            Go(DogDoing.Held);
        }

        public void Land(Village v)
        {
            X = Hx;
            if (Hops) { Hops = false; Go(DogDoing.Sit); Mood = 3; return; }
            if (Vx != 0) Dir = Vx < 0 ? -1 : 1;
            if (ToIce)
            {
                Lane = v.Place.Ice - v.Place.Floor;
                Slide = Vx * 40;
                Go(DogDoing.Slide);
                return;
            }
            if (ToWater)
            {
                v.Spray(X + 5, v.Place.WaterY + 3, 16, 2, Village.WaterBit, 8);
                Go(DogDoing.Swim);
            }
            else if (v.Snow != null && v.Snow.Top[M.Clamp((int)X + 5, 0, Village.W - 1)] > 2)
            {
                v.Spray(X + 5, v.FloorAt(X + 5) - 1, 16, 1.7, Village.SnowBit, 9);
                Go(DogDoing.Buried);
            }
            else if (v.Leaves != null && v.Leaves.At(X + 5) > 2.2)
            {
                v.Leaves.Burst(X + 5, 6, 2, 0, 1.6);
                Go(DogDoing.Buried);
            }
            else Go(DogDoing.Shake);
        }

        public void Place(Village v)
        {
            chasedBall = null;
            chasedPerson = null;
            homing = happy = false;
            Stay = 0;
            Ride = null;
            Lane = Slide = 0;
            Hops = WithOwner = false;
            if (Owner.State == Doing.Inside) { X = v.DogDoorX; Go(DogDoing.Inside); return; }
            Pick(v);
            X = GoalX;
            Go(DogDoing.Sit);
            Mood = 20;
        }

        /// A free spot next to the owner.
        void Pick(Village v)
        {
            double best = 1e9;
            foreach (int s in new[] { -Owner.Dir, Owner.Dir, -2 * Owner.Dir, 2 * Owner.Dir })
            {
                double x = Owner.X + s * 11 - 1, cost = (s * Owner.Dir > 0 ? .5 : 0) + (Math.Abs(s) > 1 ? 1 : 0);
                foreach (Person p in v.People) if (p != Owner && p.State != Doing.Inside && Math.Abs(p.X - x) < 9) cost += 2;
                if (v.Fire != null && Math.Abs(v.Fire.X - x - 5) < 10) cost += 5;
                if (x < 0 || x > Village.W - 14) cost += 9;
                if (cost < best) { best = cost; side = s; }
            }
            GoalX = M.Clamp(Owner.X + side * 11 - 1, 0, Village.W - 14);
        }

        public void Update(Village v, double dt)
        {
            double before = Time;
            if (State == DogDoing.Run && v.Leaves != null && v.Leaves.At(X + 5) > 1.5 && v.Random.NextDouble() < dt * 6) v.Leaves.Burst(X + 5, 4, 1.3, Dir * .6, .8);
            Time += dt;
            if (Look > 0) Look -= dt;
            if (Greet > 0) Greet -= dt;
            switch (State)
            {
                case DogDoing.Held:
                case DogDoing.Scene:
                case DogDoing.Flying: return;
                case DogDoing.Riding: double ride; if (v.CarryDog(dt, out ride)) X = ride; return;
                case DogDoing.Slide:
                    v.GlideDog(dt);
                    if ((int)(before * 6) != (int)(Time * 6)) Dir = -Dir;
                    if (Math.Abs(Slide) < 6) { Slide = 0; Go(DogDoing.Sit); Look = 1.8; }
                    return;
                case DogDoing.Buried:
                    if (Time > 1.7)
                    {
                        if (v.Leaves != null) v.Leaves.Burst(X + 5, 6, 1.7, 0, 1.5); else v.Spray(X + 5, v.FloorAt(X + 5) - 3, 10, 1.4, Village.SnowBit, 8);
                        Go(DogDoing.Shake);
                    }
                    return;
                case DogDoing.Shake:
                    if ((int)(before * 7) != (int)(Time * 7) && Time < .9) v.Spray(X + 5, FeetY(v) - 4, 3, 1.4, v.Place.Surface == "snow" ? Village.SnowBit : v.Leaves != null ? 0xe8b03c : Village.DustBit, 7);
                    if (Time > 1.1) { Go(DogDoing.Sit); Look = 1; happy = true; Mood = 0; }
                    return;
                case DogDoing.Swim:
                    if (Time > 2.6 && (int)(before * 8) != (int)(Time * 8)) v.Spray(X + 5, FeetY(v) - 4, 3, 1.6, Village.WaterBit, 7);
                    if (Time > 3.8) { Go(DogDoing.Sit); happy = true; Mood = 0; }
                    return;
                case DogDoing.Inside:
                    if (Owner.State == Doing.Inside || (Stay -= dt) > 0) return;
                    if (v.Kennel == null) X = Owner.X - 3; else happy = true;
                    homing = false;
                    Go(DogDoing.Sit);
                    Mood = 0;
                    return;
            }
            double lane = Owner.State == Doing.Flying && Owner.ToIce && chasedPerson != null ? v.Place.Ice - v.Place.Floor : Owner.State < Doing.Held || chasedPerson != null || Owner.State == Doing.Fetch ? Owner.Lane : 0;
            if (Lane != lane) v.DriftDog(lane, State == DogDoing.Run ? dt * 2.5 : dt);
            if (Owner.OnBoard)
            {
                if (State == DogDoing.Aboard || Math.Abs(Owner.X - X) < 26) { if (State != DogDoing.Aboard) Go(DogDoing.Aboard); X = Owner.Slot.Thing.Stopped ? Owner.X - 11 : Owner.X + 9; Dir = 1; return; }
            }
            else if (State == DogDoing.Aboard) Go(DogDoing.Sit);

            bool chasing = false;
            // sitting, it waits until what it follows is this far off
            double fast = 0, patience = 4, watched = 0;
            if (chasedPerson != null)
            {
                Person p = chasedPerson as Person;
                chaseTime += dt;
                if (p.State == Doing.Flying || p.State == Doing.Flopped || p.State == Doing.Swimming)
                {
                    chasing = true;
                    fast = 74;
                    patience = p.State == Doing.Flying ? 14 : 2;
                    double x = p.MillTime > 0 ? v.Place.Mills[v.Place.Mills.Count - 1][0] + 26 : p.State == Doing.Flying ? p.Hx : p.X;
                    watched = x + 4;
                    GoalX = M.Clamp(x > X ? x - 12 : x + 12, 0, Village.W - 14);
                    if (p.State == Doing.Flopped && Math.Abs(GoalX - X) < 2 && v.Place.Surface != "snow" && p.Time > 1.2) X = GoalX + ((int)(Time * 5) % 2 == 0 ? Dir : 0);
                }
                else chasedPerson = null;
            }
            else if (chasedBall != null)
            {
                chaseTime += dt;
                if (chasedBall.Dead || chasedBall == v.Snow.Held || chaseTime > 9 || !v.Snow.Balls.Contains(chasedBall)) { chasedBall = null; Mood = 1.5; }
                else
                {
                    chasing = true;
                    fast = 62;
                    patience = 8;
                    double gap = chasedBall.R + 7;
                    watched = chasedBall.X;
                    GoalX = M.Clamp(chasedBall.X > X + 5 ? chasedBall.X - gap - 5 : chasedBall.X + gap - 5, 0, Village.W - 14);
                }
            }
            if (!chasing)
            {
                Mood -= dt;
                bool walking = Owner.State == Doing.Walking || Owner.State == Doing.RollBall;
                if (Owner.State == Doing.Inside || homing)
                {
                    GoalX = v.DogDoorX;
                    if (Math.Abs(GoalX - X) < 3) { X = GoalX; Stay = homing ? 50 + v.Random.NextDouble() * 90 : 0; homing = false; Go(DogDoing.Inside); return; }
                }
                else if (Owner.Sledding) GoalX = Owner.X + 12;
                else if (walking) GoalX = Owner.X - Owner.Dir * 12 - 1;
                else if (Owner.State != Doing.Held && Owner.State != Doing.Flying && Mood <= 0)
                {
                    Pick(v);
                    wander = 0;
                    Mood = 25 + v.Random.NextDouble() * 50;
                    double luck = v.Random.NextDouble();
                    if (happy) { }
                    else if (v.Kennel != null && v.Random.NextDouble() < (v.Phase == "night" ? .12 : .05)) { homing = true; return; }
                    else if (State == DogDoing.Nap || luck < .3 && Owner.State == Doing.Acting && !Owner.Fetching) { if (State != DogDoing.Nap && Math.Abs(GoalX - X) < 2) { Go(DogDoing.Nap); return; } }
                    else if (luck < .55) { wander = (v.Random.NextDouble() - .5) * 60; Mood = 6 + v.Random.NextDouble() * 5; }
                    GoalX = M.Clamp(GoalX + wander, 0, Village.W - 14);
                }
                else if (Owner.State == Doing.Acting && wander == 0 && Math.Abs(Owner.X + side * 11 - 1 - GoalX) > 6) GoalX = M.Clamp(Owner.X + side * 11 - 1, 0, Village.W - 14);
            }
            double d = GoalX - X, far = Math.Abs(d);
            if (!chasing && !homing && (Owner.State == Doing.Walking || Owner.State == Doing.RollBall))
            {
                // in step with the owner, a little faster while catching up
                double pace = Owner.Def.Speed * (Owner.Next == Doing.Gift || Owner.Next == Doing.Fetch ? 1.6 : 1);
                if (d * Owner.Dir < 0 && far < 40)
                {
                    if (State == DogDoing.Nap || State == DogDoing.Walk || State == DogDoing.Run) Go(DogDoing.Sit);
                    Dir = Owner.X > X ? 1 : -1;
                    return;
                }
                bool late = far > 34 || State == DogDoing.Run && far > 8;
                if (State != (late ? DogDoing.Run : DogDoing.Walk)) Go(late ? DogDoing.Run : DogDoing.Walk);
                Dir = d == 0 ? Owner.Dir : Math.Sign(d);
                X += Math.Sign(d) * Math.Min(far, (late ? pace + 30 : pace + 5) * dt);
                return;
            }
            if (happy && Math.Abs(Owner.X - X) < 24 && State <= DogDoing.Nap && far < 3)
            {
                happy = false;
                Go(DogDoing.Sit);
                Greet = 2.6;
                Dir = Owner.X > X ? 1 : -1;
                return;
            }
            if (far < 1.2)
            {
                if (State == DogDoing.Walk || State == DogDoing.Run)
                {
                    Go(DogDoing.Sit);
                    Dir = chasedPerson == null && chasedBall == null ? (Owner.X > X ? 1 : -1) : Dir;
                }
                return;
            }
            if (State == DogDoing.Nap || State == DogDoing.Sit) { if (far < patience) { if (chasing && State == DogDoing.Sit) Dir = watched > X + 5 ? 1 : -1; return; } }
            bool run = fast > 0 || far > 34 || State == DogDoing.Run && far > 6;
            DogDoing gait = run ? DogDoing.Run : DogDoing.Walk;
            if (State != gait) Go(gait);
            Dir = d < 0 ? -1 : 1;
            // on ice it cannot stop in time
            if (chasedPerson != null && !slid && v.Place.Ice > 0 && Owner.State == Doing.Flopped && Lane > 5 && far < 24 && State == DogDoing.Run) { slid = true; Slide = Dir * 78; chasedPerson = null; Go(DogDoing.Slide); return; }
            X += Dir * Math.Min(far, (fast > 0 ? Math.Min(fast, 8 + far * 4) : run ? 44 : 17) * dt);
        }
    }

    public partial class Village
    {
        public Dog Dog;

        /// Its own house, with a bone over the door.
        public Thing Kennel { get { return Things.Find(delegate(Thing t) { return t.Def.Kennel != null; }); } }
        public int KennelFloor { get { Placed s = Kennel.Def.Sprite; return Place.Floor + s.Y + s.Image.H - 1; } }
        /// Where the dog goes at bedtime.
        public double DogDoorX { get { Thing k = Kennel; return k == null ? DoorX : k.X + (k.Def.Kennel[0] + k.Def.Kennel[1]) / 2 - 6; } }

        internal bool CarryDog(double dt, out double x) { return Carry(Dog, dt, out x); }
        internal void GlideDog(double dt) { Glide(Dog, ref Dog.X, dt); }
        internal void DriftDog(double goal, double dt) { Drift(Dog, goal, dt); }

        void RefreshDog()
        {
            Person owner = Lib.Dog == null ? null : People.Find(delegate(Person p) { return p.Def.Has("has_dog"); });
            if (owner == null) Dog = null;
            else if (Dog == null || Dog.Owner != owner) Dog = new Dog(owner);
        }

        public bool DogAt(double x, double y)
        {
            if (Dog == null || dogHeld) return false;
            if (Dog.State == DogDoing.Inside)
            {
                Thing k = Kennel;
                return k != null && x > k.X + k.Def.Kennel[0] && x < k.X + k.Def.Kennel[1] && y < KennelFloor + 1 && y > KennelFloor - k.Def.Kennel[2];
            }
            double b = Dog.State == DogDoing.Buried ? FloorAt(Dog.X + 5) : Dog.FeetY(this);
            return x > Dog.X - 1 && x < Dog.X + 12 && y > b - 9 && y < b + 1;
        }
    }
}
