using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public enum Doing { Idle, Walking, Acting, Inside, Gift, Collect, RollBall, Stretch, Held, Flying, Flopped, Swimming, Fetch, Leaving, Riding, Scene }

    public class Person : Loose
    {
        public readonly PersonDef Def;
        public double X, TargetX, Time, Length, Wait, Look, SnowHat, Beat, Cheer;
        public int Dir = 1;
        public Doing State = Doing.Idle, Next;
        public ActionDef Action;
        public string LastAction = "";
        public Slot Slot;
        public Ball Ball;
        public bool GoingHome, Fetching, LosesHat, Sledding, Gone;
        /// Pose kept while in the air, and the tool that goes with it.
        public string Frozen = "", Carried = "";
        /// Pose chosen by an action in progress, or empty.
        public string Stance = "";
        public double HatX, HatY, HatVy, VisitUntil, HoldInside, HopY;
        /// 0 nothing, 1 fish, 2 boot.
        public int Catch;
        public double CatchTime;
        public bool Gat;
        /// Runs after a vehicle that took the dog along; stops to look at the sky.
        public bool Running, Gazing;

        public Person(PersonDef def) { Def = def; }
        public bool Seated { get { return State == Doing.Acting && Slot != null && Slot.Def.Seat; } }

        public bool OnBoard { get { return State == Doing.Acting && Slot != null && Slot.Thing.Def.Layer == "water"; } }
        public bool OnBoardOf(Slot s) { return s != null && s.Def.Seat && s.Thing.Def.Travel > 0; }
        public bool Passer { get { return Def.Has("passer"); } }

        /// Row of the feet.
        public int BaseY(Village v)
        {
            if (State == Doing.Held || State == Doing.Flying) return (int)Hy;
            if (State == Doing.Swimming && Time < 3) return v.Place.WaterY + 5;
            if (State == Doing.Riding) { double x, y; v.RideSpot(this, out x, out y); return (int)y; }
            if (State == Doing.Acting && Slot != null && (Slot.Def.Seat || Slot.Thing.Y != 0 || Slot.Def.Indoor))
                return (int)(v.Place.Floor + Slot.Y + (Slot.Def.Seat && Slot.Def.Y > 0 && v.Snow != null ? -v.Snow.Top[M.Clamp((int)Slot.X + 4, 0, Village.W - 1)] : 0));
            return (int)(v.FloorAt(X + 4) + Lane);
        }

        public string Pose
        {
            get
            {
                if (State == Doing.Held) return Frozen != "" ? Frozen : (int)(Time * 5) % 2 == 0 ? "held1" : "held2";
                if (State == Doing.Flying) return Frozen != "" ? Frozen : LosesHat ? "star_bare" : "star";
                if (State == Doing.Flopped) return Time < Up ? (LosesHat ? "flop_bare" : "flop") : LosesHat ? "front_bare" : "stand_front";
                if (State == Doing.Swimming) return Time < 3 ? "swim" : LosesHat ? "front_bare" : "stand_front";
                if (State == Doing.Fetch) return Time < 1 ? "crouch" : "stand_front";
                if (State == Doing.Walking || State == Doing.RollBall) return (int)(Time * (Running ? 9 : Def.Speed > 20 ? 7 : 4)) % 2 == 0 ? "walk1" : "walk2";
                if (Cheer > 0 && State <= Doing.Acting) return Cheer % .8 < .5 ? "arms_up" : "stand";
                if (Look > 0) return Seated || State == Doing.Riding ? "sit_front" : "stand_front";
                if (State == Doing.Scene) return Stance;
                if (State == Doing.Riding && Ride.Def.Rise > 0) return Ride.Dy < -4 && RideTime % 9 > 7 ? "arms_up" : "stand";
                if (State == Doing.Riding) return Ride.Def.Spin == null && !Ride.Stopped && Ride.Def.Travel > 20 && RideTime % 11 > 9 ? "arms_up" : "sit";
                if (State == Doing.Stretch) return Time > .6 && Time < 2.4 ? "arms_up" : "stand";
                if (State == Doing.Gift) return Time > .5 && Time < 1.1 ? "hang" : "stand";
                if (State == Doing.Collect) return "crouch";
                if (State != Doing.Acting) return "stand";
                if (Gazing) return Seated ? "sit" : "stand";
                if (Stance != "") return Stance;
                double t = Time % Action.Cycle;
                foreach (var p in Action.Poses)
                {
                    if (t < p.Value) return p.Key;
                    t -= p.Value;
                }
                return "stand";
            }
        }

        /// When a fallen person gets up.
        public double Up = 2;

        public double Hop { get { return Cheer > 0 && State <= Doing.Acting ? Math.Round(Math.Abs(Math.Sin(Cheer * 8)) * 2) : State == Doing.Acting || State == Doing.Scene ? HopY : State == Doing.Gift && Time > 1.15 && Time < 2.1 ? Math.Round(Math.Abs(Math.Sin((Time - 1.15) * 6.6)) * 3) : 0; } }
    }

    public partial class Village
    {
        public const int MaxWalking = 2;

        double Rnd(double a, double b) { return a + Random.NextDouble() * (b - a); }

        public int WalkingCount
        {
            get
            {
                int n = 0;
                foreach (Person p in People) if (p.State == Doing.Walking && !p.Passer && !p.Fetching && !p.Running) n++;
                return n;
            }
        }

        double hurryUntil;
        int WalkLimit { get { return Seconds < hurryUntil ? 5 : MaxWalking; } }

        public double DoorX
        {
            get
            {
                Thing t = Things.Find(delegate(Thing k) { return !double.IsNaN(k.Def.Home); });
                return t == null ? 0 : t.X + t.Def.Home;
            }
        }

        int Rank(Person p)
        {
            int rank = 0;
            foreach (Person o in People) if (o != p && (o.Def.Late < p.Def.Late || o.Def.Late == p.Def.Late && People.IndexOf(o) < People.IndexOf(p))) rank++;
            return rank;
        }

        /// Whether the clock says this person is in bed. People go in during the half hour before
        /// bedtime and come out during the half hour after waking time.
        bool Bedtime(Person p)
        {
            if (Settings.PreviewTime == "asleep") return true;
            if (Settings.PreviewTime != "" || Settings.SleepAt < 0) return false;
            double share = (Rank(p) + .5) / People.Count, start = Settings.SleepAt - 30 + 30 * share;
            double night = (Settings.WakeAt + 30 * share - start + 2880) % 1440;
            return (Now.TimeOfDay.TotalMinutes - start + 2880) % 1440 < night;
        }

        public bool ShouldSleep(Person p)
        {
            if (!Place.Sleeps) return false;
            if (Seconds < p.HoldInside) return true;
            if (Seconds < p.VisitUntil || Seconds < AwakeUntil) return false;
            return Bedtime(p);
        }

        /// The first look of the day: the door opens and people come out one by one.
        public void StartMorning()
        {
            if (!Place.Sleeps) return;
            foreach (Person p in People)
            {
                if (Seconds >= AwakeUntil && Bedtime(p) || p.Def.Id == ArrivedToday) continue;
                p.HoldInside = Seconds + 5 + 8 * Rank(p);
                p.Slot = null;
                p.State = Doing.Inside;
                p.X = DoorX;
            }
            if (Dog != null) Dog.Place(this);
            lightsOut = LightsOutGoal();
            UpdateLights();
        }

        /// Keeps the village up for a while on the very first run.
        public double AwakeUntil;

        // finding something to do
        class Option
        {
            public double Score, X;
            public ActionDef Action;
            public Slot Slot;
        }

        bool Taken(Slot s, Person by)
        {
            foreach (Person o in People) if (o != by && o.Slot == s && s.Def.Spread == 0) return true;
            return CatsSeat(s);
        }

        bool Crowded(double x, Person by)
        {
            foreach (Person o in People)
                if (o != by && o.State != Doing.Inside && !o.Passer && Math.Abs((o.State == Doing.Walking ? o.TargetX : o.X) - x) < 13) return true;
            return false;
        }

        /// Columns of the path that still need clearing.
        int Buried
        {
            get
            {
                int n = 0;
                for (int x = (int)Place.Clear[0]; x < Place.Clear[1]; x++) if (NeedsClearing(x)) n++;
                return n;
            }
        }

        bool NeedsClearing(int x) { return Snow.H[x] > 2.4 && Math.Abs(x - (Place.Pile[0] + Place.Pile[1]) / 2) > 20; }

        bool Offered(ActionDef a, Slot s, double x)
        {
            if (a.Needs == "snow")
            {
                if (Snow == null) return false;
                if (a.Effect == "shovel" && (Place.Clear.Length < 2 || Buried < 25)) return false;
            }
            else if (a.Needs == "leaves") return Leaves != null && (a.Effect == "romp" ? Leaves.At(Place.Leaves.Pile) > 2 : Leaves.Litter > 14);
            else if (a.Needs != "")
            {
                bool near = false;
                foreach (Thing t in Things) if (t.HasTag(a.Needs) && t.Lit && Math.Abs(t.X - x) < 58) near = true;
                if (!near) return false;
            }
            return true;
        }

        double Score(Person p, ActionDef a, Slot s)
        {
            double like, k = a.Base;
            if (p.Def.Likes.TryGetValue(a.Id, out like)) k *= like;
            else if (a.Skill) return 0;
            if (a.Times.TryGetValue(Phase, out like)) k *= like;
            string phase = Phase, act = Activity == "away" ? "" : Activity;
            double pull = phase == "day" || Settings.PreviewTime != "" ? 3.6 : 2.6;
            if (a.Group != "") k *= a.Group == act ? pull : act == "" ? 1 : .8;
            if (a.Effect == "shovel" && Snow != null) k *= M.Clamp((Snow.Average(Place.Clear[0], Place.Clear[1]) - 2.4) * .35, .05, 2);
            if (a.Id == p.LastAction) k *= .3;
            if (s.Thing.Def.Waits) k *= .25;
            if (a.Id == "guitar" && Settings.GuitarOn) k *= 6;
            if (a.Id == "read" && s.Def.Indoor) k *= p.Def.Has("indoor_reader") ? 1.8 : 1.1;
            return k * Rnd(.8, 1.2);
        }

        Option Decide(Person p)
        {
            var options = new Dictionary<string, Option>();
            foreach (Thing t in Things)
                foreach (Slot s in t.Slots)
                {
                    if (Taken(s, p) || Moving(t)) continue;
                    foreach (string id in s.Def.Actions)
                    {
                        ActionDef a;
                        if (!Lib.Actions.TryGetValue(id, out a)) continue;
                        double x = s.X;
                        if (s.Def.Spread > 0)
                        {
                            bool open = false;
                            for (int i = 0; i < 10 && !open; i++) { x = s.X + Random.NextDouble() * s.Def.Spread; open = !Crowded(x, p); }
                            if (!open) continue;
                        }
                        if (!Offered(a, s, x)) continue;
                        double score = Score(p, a, s);
                        Option old;
                        if (score > 0 && (!options.TryGetValue(id, out old) || old.Score < score)) options[id] = new Option { Score = score, X = x, Action = a, Slot = s };
                    }
                }
            if (options.Count == 0) return null;
            var best = new List<Option>(options.Values);
            best.Sort(delegate(Option a, Option b) { return b.Score.CompareTo(a.Score); });
            if (best.Count > 3) best.RemoveRange(3, best.Count - 3);
            double sum = 0;
            foreach (Option o in best) sum += o.Score * o.Score;
            double pick = Random.NextDouble() * sum;
            foreach (Option o in best) { pick -= o.Score * o.Score; if (pick <= 0) return o; }
            return best[0];
        }

        void Begin(Person p)
        {
            if (p.Action.Effect == "board") { if (Moving(p.Slot.Thing) && p.Slot.Thing.StopLeft < 1) Done(p); else BoardTogether(p, p.Slot.Thing); return; }
            if (p.OnBoardOf(p.Slot) && p.Def.Has("has_dog")) p.Slot.Thing.StopLeft = Math.Min(p.Slot.Thing.StopLeft, 14);
            p.State = Doing.Acting;
            p.Time = p.Beat = p.HopY = 0;
            p.Catch = 0;
            p.Stance = "";
            p.Sledding = false;
            p.Length = Rnd(p.Action.MinSeconds, p.Action.MaxSeconds);
            if (p.Slot != null && (p.Slot.Def.Facing != 0 && p.Slot.Def.Spread == 0)) p.Dir = p.Slot.Facing;
        }

        void Go(Person p, double x, Doing next)
        {
            p.TargetX = M.Clamp(x, 0, W - 10);
            p.Next = next;
            p.State = Doing.Walking;
            p.Time = 0;
            p.Dir = p.TargetX < p.X ? -1 : 1;
        }

        void Take(Person p, Option o)
        {
            p.Slot = o.Slot;
            p.Action = o.Action;
            p.LastAction = o.Action.Id;
        }

        /// Puts a person straight into whatever fits the current time, without walking.
        public void Settle(Person p)
        {
            p.Slot = null;
            p.Ball = null;
            p.GoingHome = p.Fetching = p.LosesHat = p.Hops = p.Running = p.Parasol = false;
            p.Ride = null;
            p.Lane = p.Slide = 0;
            if (p.Passer) { Leave(p); return; }
            if (ShouldSleep(p)) { p.State = Doing.Inside; p.X = DoorX; return; }
            Option o = null;
            if (Place.Home && p.Def.Id == ArrivedToday && Fire != null)
                foreach (Thing t in Things)
                    foreach (Slot s in t.Slots)
                        if (o == null && s.Def.Actions.Contains("warm") && !Taken(s, p)) o = new Option { Action = Lib.Actions["warm"], Slot = s, X = s.X };
            if (o == null) o = Decide(p);
            if (o == null) { p.State = Doing.Idle; p.X = Fire == null ? 200 : Fire.X + 40; p.Wait = 5; return; }
            if (o.Action.Effect == "board") { p.State = Doing.Idle; p.X = o.X; p.Wait = 1; return; }
            Take(p, o);
            p.X = o.X;
            Begin(p);
            p.Time = Random.NextDouble() * p.Length * .7;
        }

        /// Asks people to pick again after the user's activity changed. A choice made by hand works at once.
        public void Nudge(bool now)
        {
            if (now) hurryUntil = Seconds + 12;
            foreach (Person p in People)
                if (p.State == Doing.Acting && p.Action.Group != Activity) p.Length = Math.Min(p.Length, p.Time + (now ? Rnd(.3, 4) : Rnd(2, 40)));
        }

        public void PlayGuitarNow()
        {
            foreach (Person p in People)
                if (p.Def.Likes.ContainsKey("guitar") && p.State == Doing.Acting && p.Action.Id != "guitar") p.Length = Math.Min(p.Length, p.Time + 1);
        }

        /// A snowman without a scarf, or a melting one whose scarf should be kept.
        bool SnowmanErrand(Person p)
        {
            if (Snow == null || !p.Def.Has("gives_scarf") || WalkingCount >= WalkLimit) return false;
            foreach (Ball b in Snow.Balls)
            {
                if (!Snow.IsHead(b)) continue;
                bool give = b.Scarf < 0 && b.Melt == 0 && b.Age > 70, collect = b.Scarf >= 0 && b.Melt > .85;
                if (!give && !collect) continue;
                Ball body = b.On;
                int side = body.X > (Fire == null ? 240 : Fire.X) ? -1 : 1;
                p.Slot = null;
                p.Ball = b;
                Go(p, body.X + side * (body.R + 6) - 4, give ? Doing.Gift : Doing.Collect);
                return true;
            }
            return false;
        }

        bool DailySnowball(Person p)
        {
            if (Snow == null || !p.Def.Has("daily_snowball") || LastSnowTouch == Today || LastHeroBall == Today || Phase != "day" || Hour < 12) return false;
            if (Snow.Average(Place.Clear[0], Place.Clear[1]) < 2 || Random.NextDouble() > .25) return false;
            LastHeroBall = Today;
            p.Slot = null;
            Go(p, Place.Clear[0] + 4, Doing.RollBall);
            return true;
        }

        void Choose(Person p)
        {
            if (p.Passer) { Leave(p); return; }
            if (p.Fetching)
            {
                if (Dog == null || Dog.State == DogDoing.Held) { p.Fetching = false; p.Wait = 1; return; }
                if (Dog.State == DogDoing.Flying) { p.Wait = .2; return; }
                Go(p, Dog.X + (Dog.X > p.X ? -11 : 14), Doing.Fetch);
                return;
            }
            if (WalkingCount >= WalkLimit) { p.Wait = Rnd(1, 3); return; }
            if (SnowmanErrand(p) || DailySnowball(p)) return;
            p.Slot = null;
            Option o = Decide(p);
            if (o == null) { p.Wait = Rnd(3, 8); return; }
            Take(p, o);
            if (Math.Abs(o.X - p.X) < 2) { p.X = o.X; Begin(p); }
            else Go(p, o.X, Doing.Acting);
        }

        void Think(Person p, double dt)
        {
            p.Gazing = Gazing && p.State == Doing.Acting && !p.Slot.Def.Indoor;
            if (p.Gazing) { if (p.Look > 0) p.Look -= dt; return; }
            p.Time += dt;
            if (p.Look > 0) p.Look -= dt;
            if (p.SnowHat > 0) p.SnowHat -= dt;
            double before = p.Time - dt;
            if (Place.Ice > 0 && p.Lane > 0 && (p.State < Doing.Held || p.State == Doing.Fetch) && !(p.State == Doing.Acting && p.Action.Effect == "skate")) { p.Slide = 0; Drift(p, 0, dt); }
            switch (p.State)
            {
                case Doing.Held:
                case Doing.Flying: return;
                case Doing.Scene: return;
                case Doing.Riding: double ride; if (Carry(p, dt, out ride)) p.X = ride; return;
                case Doing.Flopped: if (Sliding(p)) { Glide(p, ref p.X, dt); p.Time = Math.Min(p.Time, 1.2); } p.Up = FlopSeconds + (Soft ? 0 : .8); Flopped(p, before); return;
                case Doing.Swimming: Swim(p, before); return;
                case Doing.Fetch: if (p.Time > 3.2) { p.Fetching = false; Done(p); } else if (Dog != null && Dog.Look <= 0) Dog.Look = .5; return;
            }
            bool bed = ShouldSleep(p);
            if (p.State == Doing.Inside)
            {
                if (bed || WalkingCount >= WalkLimit) return;
                p.X = DoorX;
                p.State = Doing.Stretch;
                p.Time = 0;
                p.Dir = 1;
                p.GoingHome = false;
                p.LastAction = "";
                return;
            }
            if (bed && !p.GoingHome && (WalkingCount < WalkLimit || p.State == Doing.Walking))
            {
                p.Slot = null;
                p.Ball = null;
                p.GoingHome = true;
                Go(p, DoorX, Doing.Inside);
            }
            else if (!bed && p.GoingHome) { p.GoingHome = false; Done(p); }
            switch (p.State)
            {
                case Doing.Walking: Walk(p, dt); break;
                case Doing.Idle: p.Wait -= dt; if (p.Wait <= 0) Choose(p); break;
                case Doing.Stretch: if (p.Time > 3) Done(p); break;
                case Doing.Gift: GiveScarf(p); break;
                case Doing.Collect:
                    if (p.Ball != null && Snow.IsHead(p.Ball) && p.Time > 1.2) { Snow.ReturnScarf(p.Ball); p.Ball = null; }
                    if (p.Time > 2) Done(p);
                    break;
                case Doing.RollBall: RollBall(p, dt); break;
                case Doing.Acting:
                    if (p.Action.Needs != "" && p.Action.Needs != "snow" && p.Action.Needs != "leaves" && !Offered(p.Action, p.Slot, p.X)) { Done(p); break; }
                    if (p.Time > 2 && SnowmanErrand(p)) break;
                    Act(p, dt);
                    if (p.Time > p.Length && !Moving(p.Slot.Thing)) { if (p.Action.Effect == "laundry" && p.Slot.Thing.Def.Toggles) { p.Slot.Thing.Toggled = !p.Slot.Thing.Toggled; LightVersion++; } Done(p); }
                    break;
            }
        }

        void Done(Person p)
        {
            p.State = Doing.Idle;
            p.Time = 0;
            p.Wait = Rnd(.3, 2);
        }

        void Walk(Person p, double dt)
        {
            double step = p.Def.Speed * (p.Next == Doing.Gift || p.Next == Doing.Fetch ? 1.6 : p.Running ? 3.4 : 1) * dt;
            if (Math.Abs(p.TargetX - p.X) <= step)
            {
                p.X = p.TargetX;
                p.Time = 0;
                bool after = p.Running && p.Next == Doing.Idle;
                p.Running = false;
                if (p.Next == Doing.Acting) Begin(p);
                else
                {
                    p.State = p.Next;
                    if (after) { p.Wait = 70; p.Dir = 1; return; }
                    if (p.Next == Doing.Leaving) { p.Gone = true; return; }
                    if (p.Next == Doing.Fetch && Dog != null) p.Dir = Dog.X + 5 > p.X + 4 ? 1 : -1;
                    if (p.Next == Doing.Gift || p.Next == Doing.Collect)
                    {
                        if (p.Ball == null || !Snow.IsHead(p.Ball)) { Done(p); return; }
                        p.Dir = p.Ball.X > p.X ? 1 : -1;
                    }
                    if (p.Next == Doing.RollBall)
                    {
                        p.Dir = 1;
                        p.Ball = Snow.Add(p.X + 11, 0, 2.6);
                        p.Ball.By = p;
                    }
                }
            }
            else { p.Dir = p.TargetX < p.X ? -1 : 1; p.X += p.Dir * step; }
        }

        void GiveScarf(Person p)
        {
            bool ok = p.Ball != null && Snow.IsHead(p.Ball);
            if (ok && p.Time > .9 && p.Ball.Scarf < 0)
            {
                p.Ball.Scarf = Snow.TakeScarf();
                Snow.Puff(p.Ball.X, p.Ball.Y + p.Ball.R, 5, 1);
            }
            if (!ok || p.Time > 2.7) { p.Ball = null; Done(p); }
        }

        void RollBall(Person p, double dt)
        {
            Ball b = p.Ball;
            if (b == null || b == Snow.Held || b.Dead || !Snow.Balls.Contains(b) || p.Time > 9 || p.X > W - 30) { p.Ball = null; Done(p); return; }
            double step = 9 * dt;
            p.X += step;
            b.X = p.X + 7 + b.R;
            b.Vx = b.Vy = 0;
            Snow.Roll(b, step);
            Snow.Level();
            b.Y = Snow.Surface(b.X) - b.R + 1;
        }

        void Act(Person p, double dt)
        {
            string effect = p.Action.Effect;
            if (effect == "shovel")
            {
                p.Beat += dt;
                if (p.Beat < p.Action.Cycle) return;
                p.Beat = 0;
                double pile = (Place.Pile[0] + Place.Pile[1]) / 2;
                int best = -1;
                for (int x = (int)Place.Clear[0]; x < Place.Clear[1]; x++)
                    if (NeedsClearing(x) && (best < 0 || Math.Abs(x - p.X - 4) < Math.Abs(best - p.X - 4))) best = x;
                if (best < 0) { p.Length = Math.Min(p.Length, p.Time + 1); return; }
                p.Dir = best > p.X + 4 ? 1 : -1;
                double reach = best - p.Dir * 8 - 4;
                if (Math.Abs(reach - p.X) > 6 && !Crowded(reach, p)) p.X += Math.Sign(reach - p.X) * Math.Min(3, Math.Abs(reach - p.X));
                double got = Snow.Dig(p.X + 4 + p.Dir * 8, 4, .7, 1.8);
                if (got <= 0) return;
                double left = Snow.Heap(pile, 15, got);
                if (left > 0) Snow.Heap(Place.Clear[1] + 8, 10, left);
                Snow.Puff(p.X + 4 + p.Dir * 9, FloorAt(p.X + 4) - 3, 5, 1.4);
            }
            else if (effect == "snowballs")
            {
                p.Beat += dt;
                if (p.Beat < 4.5) return;
                p.Beat = Rnd(-2, 1);
                Person target = null;
                foreach (Person o in People)
                    if (o != p && o.State != Doing.Inside && o.State < Doing.Held && !o.Seated && !(o.Slot != null && o.Slot.Def.Indoor) && Math.Abs(o.X - p.X) > 18 && Math.Abs(o.X - p.X) < 70) target = o;
                p.Dir = target != null ? (target.X > p.X ? 1 : -1) : Random.Next(2) * 2 - 1;
                Ball b = Snow.Add(p.X + 4 + p.Dir * 5, FloorAt(p.X + 4) - 11, 1.7);
                b.Vx = p.Dir * Rnd(1.3, 1.9);
                b.Vy = -1.5;
                b.By = p;
                b.Tiny = true;
            }
            else if (effect == "laundry") p.X = p.Slot.X + Math.Floor(p.Time / 9) % 3 * 6 - 4;
            else if (effect == "rod") Fish(p, dt);
            else if (effect == "sled") Sled(p);
            else if (effect == "skate") Skate(p, dt);
            else if (effect == "sweep") Sweep(p, dt);
            else if (effect == "romp")
            {
                double t = p.Time % 1.3, old = (p.Time - dt) % 1.3;
                p.HopY = t < .55 ? Math.Round(6 * Math.Sin(t / .55 * Math.PI)) : 0;
                if (old < .55 && t >= .55) Leaves.Burst(p.X + 4, 6, 1.3, 0, .7);
            }
            else if (effect == "puddle")
            {
                double t = p.Time % 1.5, old = (p.Time - dt) % 1.5;
                p.HopY = t < .5 ? Math.Round(5 * Math.Sin(t / .5 * Math.PI)) : 0;
                if (old < .5 && t >= .5) Spray(p.X + 4, FloorAt(p.X + 4), 9, 1.9, WaterBit, 9);
            }
            if (p.Slot != null && (p.Slot.Thing.Def.Range > 0 || p.Slot.Thing.Def.Travel > 0)) p.X = p.Slot.X;
        }

        void Fish(Person p, double dt)
        {
            if (p.Catch > 0)
            {
                p.CatchTime += dt;
                if (p.CatchTime > 4.6) p.Catch = 0;
                return;
            }
            if (p.Beat <= 0) p.Beat = Rnd(100, 520);
            p.Beat -= dt;
            if (p.Beat > 0) return;
            p.Catch = Random.NextDouble() < .05 ? 2 : 1;
            p.CatchTime = 0;
        }

        const double SledRun = 60;

        /// Down the hill sitting, back up on foot with the sled in tow.
        void Sled(Person p)
        {
            double t = p.Time % 11.4, top = p.Slot.X;
            int d = p.Slot.Facing;
            p.Sledding = t > 1.4 && t < 4.4;
            if (t < 1.4) { p.Stance = "sit"; p.Dir = d; p.X = top; }
            else if (t < 4.4)
            {
                double u = (t - 1.4) / 3;
                p.Stance = u < .85 ? "sit" : "arms_up";
                p.Stance = "sit";
                p.X = top + d * SledRun * (u < .7 ? u * u / .7 : 1 - (1 - u) * (1 - u) / .3);
                if (u < .8 && Random.NextDouble() < .3) Spray(p.X + 4 - d * 5, FloorAt(p.X + 4), 1, 1, SnowBit);
            }
            else if (t < 5.4) { p.X = top + d * SledRun; p.Stance = "arms_up"; }
            else
            {
                p.Dir = -d;
                p.Stance = (int)(p.Time * 4) % 2 == 0 ? "walk1" : "walk2";
                p.X = top + d * SledRun * (1 - (t - 5.4) / 6);
            }
        }
    }
}
