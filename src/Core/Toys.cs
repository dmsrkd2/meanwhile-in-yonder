using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// A piece of firewood or a persimmon. Hx and Hy are its middle.
    public class Log : Loose
    {
        public double Time;
        public bool Lies, Fruit;
    }

    public class SkyLantern
    {
        public double X, Y, Time, Drift;
        public bool Held;
    }

    public class Petal
    {
        public double X, Y, Vy, P;
        public int Color;
    }

    /// Things that answer to a touch: fire and wood, lamps, lanterns, trees, bells, sails.
    public partial class Village
    {
        public readonly List<Log> Logs = new List<Log>();
        public readonly List<SkyLantern> Lanterns = new List<SkyLantern>();
        public readonly List<Petal> Petals = new List<Petal>();
        /// 1 is the usual fire, wood makes it grow up to 3.
        public double FirePower = 1;
        public double BellTime = -1, LaserTime, MillTurn, Wind;
        double millSpeed = .2;
        Log heldLog;
        SkyLantern heldLantern;
        double toyX, toyY;
        bool toyMoved;

        // weather
        /// How far it has clouded over, 0 to 1, in places where it only rains now and then.
        public double Wet;
        double wetGoal, weatherLeft;
        public bool Raining { get { return Place.Rain || Wet > .5; } }
        public void CallRain(bool on) { wetGoal = on ? 1 : 0; weatherLeft = 1800; }

        void StartToys()
        {
            Logs.Clear();
            Lanterns.Clear();
            Petals.Clear();
            heldLog = null;
            heldLantern = null;
            FirePower = 1;
            BellTime = -1;
            ForgetTrial();
            Wet = wetGoal = Place.Showers > 0 && Random.NextDouble() < Place.Showers ? 1 : 0;
            weatherLeft = Rnd(1500, 3000);
            StartMascot();
        }

        Thing Tagged(string tag) { return Things.Find(delegate(Thing t) { return t.HasTag(tag); }); }

        /// How far something is lifted by the snow below it.
        public int Rest(Thing t) { return (int)FloorAt(t.X + t.Def.Width / 2.0) - Place.Floor + 1; }

        bool OnThing(Thing t, double x, double y) { return t != null && t.Def.Sprite != null && x > t.X + t.Def.Sprite.X - 2 && x < t.X + t.Def.Sprite.X + t.Def.Sprite.Image.W + 2 && y > Place.Floor + Rest(t) + t.Def.Sprite.Y - 3 && y < FloorAt(x) + 2; }

        Log LogAt(double x, double y) { return Logs.Find(delegate(Log l) { return l.Lies && Math.Abs(l.Hx - x) < 6 && Math.Abs(l.Hy - y) < 5; }); }

        Thing LampAt(double x, double y)
        {
            foreach (Thing t in Things) if (t.HasTag("lamp") && t.Lit && Math.Abs(x - t.X) < 4 && y > Place.Floor - 22 && y < Place.Floor - 6) return t;
            return null;
        }

        double[] TreeAt(double x, double y)
        {
            if (Snow == null) return null;
            foreach (double[] t in Place.Trees) if (y > Place.Floor - t[1] && y < Place.Floor - 8 && Math.Abs(x - t[0]) < 2 + (y - Place.Floor + t[1]) * .26) return t;
            return null;
        }

        /// What can be touched here, or empty.
        string ToyAt(double x, double y)
        {
            if (LogAt(x, y) != null || OnThing(Tagged("wood"), x, y)) return "wood";
            if (OnThing(Tagged("lanterns"), x, y)) return "lantern";
            if (LampAt(x, y) != null) return "lamp";
            if (TramAt(x, y) != null) return "tram";
            if (CakeAt(x, y)) return "cake";
            Thing fire = Fire;
            if (fire != null && Math.Abs(x - fire.X) < 5 && y > Place.Floor - 13 && y < Place.Floor - 1) return "fire";
            double[] b = Place.Bell;
            if (b != null && x > b[0] - 5 && x < b[0] + 16 && y > b[1] - 9 && y < b[1] + 6) return "bell";
            b = Place.Tower;
            if (b != null && (Phase == "night" || Phase == "dusk") && y > b[1] && y < b[2] && Math.Abs(x - b[0]) < 3 + b[3] * Math.Pow((y - b[1]) / (b[2] - b[1]), 2.4)) return "tower";
            b = Place.Blossom;
            if (b != null && InBlossom(x, y)) return "blossom";
            if (Leaves != null && InGinkgo(x, y)) return "ginkgo";
            b = Place.Fruit;
            if (b != null && x > b[0] && x < b[2] && y > b[1] && y < b[3]) return "fruit";
            return TreeAt(x, y) != null ? "tree" : "";
        }

        Thing TramAt(double x, double y) { return Things.Find(delegate(Thing t) { return t.Def.Travel > 20 && !t.Def.Driver && t.Stopped && x > t.X && x < t.X + t.Def.Width && y > Place.Floor + t.Y + t.Def.Deck[2] && y < Place.Floor + t.Y; }); }

        bool InBlossom(double x, double y)
        {
            double[] b = Place.Blossom;
            double u = (x - (b[0] + b[2]) / 2) / (b[2] - b[0]) * 2, w = (y - (b[1] + b[3]) / 2) / (b[3] - b[1]) * 2;
            return u * u + w * w < 1;
        }

        bool InGinkgo(double x, double y)
        {
            double[] t = Leaves.Def.Tree;
            double u = (x - (t[0] + t[1]) / 2) / (t[1] - t[0]) * 1.6, w = (y - (t[2] + t[3]) / 2 + 5) / (t[3] - t[2]) * 1.2;
            return u * u + w * w < 1;
        }

        int ToyTop
        {
            get
            {
                double top = Place.Floor;
                foreach (double[] t in Place.Trees) top = Math.Min(top, Place.Floor - t[1]);
                if (Place.Bell != null) top = Math.Min(top, Place.Bell[1] - 9);
                if (Place.Tower != null) top = Math.Min(top, Place.Tower[1]);
                if (Place.Blossom != null) top = Math.Min(top, Place.Blossom[1]);
                if (Leaves != null) top = Math.Min(top, Leaves.Def.Tree[2] - 22);
                if (Place.Fruit != null) top = Math.Min(top, Place.Fruit[1]);
                if (Place.Mascot != null && Place.Mascot.Layer == "air") top = Math.Min(top, Place.Mascot.Y - 20);
                return (int)top;
            }
        }

        public bool HeldToy { get { return heldLog != null || heldLantern != null; } }
        bool ToysBusy { get { return Petals.Count > 0 || BellTime >= 0 || Logs.Exists(delegate(Log l) { return !l.Lies; }) || Dog != null && Dog.Greet > 0; } }

        void PressToy(string toy, double x, double y)
        {
            toyX = x;
            toyY = y;
            toyMoved = false;
            if (toy == "wood")
            {
                heldLog = LogAt(x, y);
                if (heldLog == null) { if (Logs.Count > 7) Logs.RemoveAt(0); Logs.Add(heldLog = new Log()); }
                heldLog.Hx = x;
                heldLog.Hy = y;
                heldLog.Lies = false;
                heldLog.Time = 0;
            }
            else if (toy == "lantern")
            {
                if (Lanterns.Count > 13) return;
                Lanterns.Add(heldLantern = new SkyLantern { X = x, Y = y, Held = true, Drift = Rnd(0, 6) });
            }
            else if (toy == "lamp") { Thing t = LampAt(x, y); t.Toggled = !t.Toggled; LightVersion++; }
            else if (toy == "tram") { TramAt(x, y).StopLeft = .3; runNow = Random.Next(2) == 0; }
            else if (toy == "cake") BlowCandles();
            else if (toy == "fire") Sparks(9);
            else if (toy == "bell") Ring();
            else if (toy == "tower") { if (StarTime < 0) StarTime = 0; StarX = Rnd(212, 236); }
            else if (toy == "blossom") DropPetals(x, y, 12, 9);
            else if (toy == "ginkgo") DropLeaves(46);
            else if (toy == "fruit") DropFruit();
            else if (toy == "tree") ShakeSnow(TreeAt(x, y));
        }

        void DragToy(double x, double y)
        {
            if (Math.Abs(x - toyX) + Math.Abs(y - toyY) > 4) toyMoved = true;
            if (heldLog != null) { heldLog.Hx = x; heldLog.Hy = Math.Min(y, FloorAt(x) - 1); }
            if (heldLantern != null) { heldLantern.X = x; heldLantern.Y = Math.Min(y, Place.Floor - 3); }
        }

        void ReleaseToy(double vx, double vy)
        {
            if (heldLog != null)
            {
                if (toyMoved || Fire == null) Throw(heldLog, vx, vy);
                else ThrowIntoFire(heldLog);
                heldLog = null;
            }
            if (heldLantern == null) return;
            heldLantern.Held = false;
            heldLantern.Time = 0;
            heldLantern = null;
        }

        /// A plain click sends the piece of wood over by itself.
        void ThrowIntoFire(Log l)
        {
            if (Fire == null) return;
            double steps = 46;
            l.Vx = (Fire.X - l.Hx) / steps;
            l.Vy = (Place.Floor - 7 - l.Hy) / steps - Gravity * steps / 2;
        }

        void Sparks(int n)
        {
            for (int i = 0; i < n && Bits.Count < 300; i++)
                Bits.Add(new Bit { X = Fire.X + Rnd(-3, 3), Y = Place.Floor - 8, Vx = Rnd(-.35, .35), Vy = -Rnd(1, 2.4), Life = 26 + Random.Next(26), Color = i % 3 == 0 ? 0xfff3c0 : i % 3 == 1 ? 0xfcc95a : 0xf58a3a });
        }

        void Feed()
        {
            FirePower = Math.Min(3, FirePower + 1);
            Sparks(26);
            MakeSound(.35);
            foreach (Person p in People) if (p.State == Doing.Acting && Math.Abs(p.X - Fire.X) < 46 && p.Look <= 0) p.Look = 1.5;
            if (Dog != null && Dog.State <= DogDoing.Nap) Dog.Look = 1.8;
        }

        void StepLogs()
        {
            for (int i = Logs.Count - 1; i >= 0; i--)
            {
                Log l = Logs[i];
                if (l == heldLog || l.Lies) continue;
                l.Vy += Gravity;
                l.Hx += l.Vx;
                l.Hy += l.Vy;
                if (l.Hx < 4 || l.Hx > W - 4) { l.Vx = -l.Vx * .5; l.Hx = M.Clamp(l.Hx, 4, W - 4); }
                if (Fire != null && Math.Abs(l.Hx - Fire.X) < 7 && l.Hy > Place.Floor - 12 && l.Vy > 0) { Logs.RemoveAt(i); Feed(); continue; }
                double low = FloorAt(l.Hx) - 1;
                if (l.Hy < low || l.Vy < 0) continue;
                l.Hy = low;
                if (l.Vy > 1.2) { Spray(l.Hx, low, 6, 1.2, GroundBit, 7); l.Vy *= -.3; l.Vx *= .5; }
                else { l.Lies = true; l.Time = 0; l.Vx = l.Vy = 0; }
            }
        }

        // the bell tower
        void Ring()
        {
            BellTime = 0;
            foreach (Person p in People) if (p.State == Doing.Acting && p.Look <= 0 && Random.Next(2) == 0) p.Look = 1.6;
            foreach (Bird b in Birds) if (!b.Flying) { b.Flying = true; b.Dir = b.HomeX > 240 ? 1 : -1; b.Vx = b.Dir * Rnd(34, 60); b.Vy = -Rnd(28, 52); b.Y = 0; birdsAway = 16; }
        }

        // trees
        void ShakeSnow(double[] t)
        {
            for (int i = 0; i < 6; i++)
            {
                double u = Rnd(.25, .95);
                Spray(t[0], Place.Floor - t[1] * (1 - u), 7, .8, SnowBit, t[1] * .5 * u);
            }
            Snow.Heap(M.Clamp(t[0], 8, W - 8), 13, 9);
        }

        void DropLeaves(int n)
        {
            double[] t = Leaves.Def.Tree;
            for (int i = 0; i < n && Leaves.Air.Count < 170; i++) Leaves.Fall(Rnd(t[0], t[1]), Rnd(t[2] - 8, t[3]));
        }

        void ShakeGinkgo(Loose l)
        {
            if (!InGinkgo(l.Hx + 4, l.Hy - 6) || l.Hy > Leaves.Def.Tree[3] + 6) return;
            l.Caught = true;
            l.Vx *= .5;
            l.Vy *= .5;
            DropLeaves(90);
        }

        /// One or two persimmons come loose.
        void DropFruit()
        {
            double[] b = Place.Fruit;
            for (int n = Random.Next(2); n >= 0; n--)
            {
                if (Logs.Count > 9) Logs.RemoveAt(0);
                Logs.Add(new Log { Hx = Rnd(b[0] + 5, b[2] - 5), Hy = Rnd(b[1] + 12, b[3] - 4), Vx = Rnd(-.25, .25), Fruit = true });
            }
        }

        static readonly int[] Pinks = { 0xfce0ea, 0xf4bcd0, 0xdc94b4 };

        void DropPetals(double x, double y, int n, double spread)
        {
            for (int i = 0; i < n && Petals.Count < 260; i++) Petals.Add(new Petal { X = x + Rnd(-spread, spread), Y = y + Rnd(-spread * .4, spread * .5), Vy = Rnd(9, 20), P = Rnd(0, 6), Color = Pinks[Random.Next(3)] });
        }

        void ShakeTree(Loose l)
        {
            if (!InBlossom(l.Hx + 4, l.Hy - 6)) return;
            l.Caught = true;
            l.Vx *= .35;
            l.Vy *= .35;
            double[] b = Place.Blossom;
            DropPetals(l.Hx + 4, l.Hy - 4, 50, 16);
            DropPetals((b[0] + b[2]) / 2, (b[1] + b[3]) / 2 + 6, 110, (b[2] - b[0]) * .42);
            MakeSound(.3);
        }

        // sails
        public double SailAngle(double[] m) { return m[3] + MillTurn * (m[5] > 0 ? 30 / m[5] : 1) * (m[4] > 0 ? .8 : 1); }

        void CatchBySail(Loose l)
        {
            double[] m = Place.Mills[Place.Mills.Count - 1];
            double dx = l.Hx + 4 - m[0], dy = l.Hy - 6 - m[1], d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 9 || d > 36 * m[2] - 3) return;
            double a = Math.Atan2(dy, dx), best = 9;
            for (int q = 0; q < 4; q++)
            {
                double off = a - SailAngle(m) - q * Math.PI / 2;
                off -= Math.Round(off / (2 * Math.PI)) * 2 * Math.PI;
                if (Math.Abs(off) < Math.Abs(best)) { best = off; l.MillSail = q; }
            }
            // the free space between two sails is wide, so the nearest one always takes hold
            l.Caught = true;
            l.MillArm = Math.Max(d, 26);
            l.MillTime = 3.4;
            MakeSound(.4);
        }

        void Whirl(Loose l)
        {
            double[] m = Place.Mills[Place.Mills.Count - 1];
            l.MillTime -= 1 / 60.0;
            millSpeed = Math.Min(3.1, millSpeed + .03);
            double a = SailAngle(m) + l.MillSail * Math.PI / 2, x = m[0] + Math.Cos(a) * l.MillArm - 4, y = m[1] + Math.Sin(a) * l.MillArm + 7;
            l.Hx += (x - l.Hx) * .3;
            l.Hy += (y - l.Hy) * .3;
            // lets go while the sail moves up and to the right
            if (l.MillTime > 0 && !(l.MillTime < .9 && Math.Sin(a) < -.3 && Math.Cos(a) < .1)) return;
            if (l.MillTime > -1.6 && l.MillTime <= 0 && !(Math.Sin(a) < -.3 && Math.Cos(a) < .1)) { l.MillTime = Math.Max(l.MillTime, .02); return; }
            l.MillTime = 0;
            l.Vx = 3;
            l.Vy = -2.2;
        }

        /// An umbrella opens on the way down.
        void Float(Loose l)
        {
            if (l.Vy < .5 || l.Hy > Place.Floor - 24 && !l.Parasol) return;
            l.Parasol = true;
            l.Vy = Math.Min(l.Vy, Math.Max(.42, l.Vy * .86));
            l.Vx = l.Vx * .985 + Math.Sin(Seconds * 2.6) * .016;
        }

        void UpdateToys(double dt)
        {
            if (Place.Showers > 0)
            {
                weatherLeft -= dt;
                if (weatherLeft < 0) { weatherLeft = Rnd(1500, 3000); wetGoal = Random.NextDouble() < Place.Showers ? 1 : 0; }
                Wet += Math.Sign(wetGoal - Wet) * Math.Min(Math.Abs(wetGoal - Wet), dt / 14);
            }
            if (Place.Mills.Count > 0)
            {
                bool rides = People.Exists(delegate(Person p) { return p.MillTime > 0; });
                if (!rides) millSpeed += (.2 - millSpeed) * Math.Min(1, dt * .5);
                MillTurn += millSpeed * dt;
            }
            if (FirePower > 1) FirePower = Math.Max(1, FirePower - dt / 80);
            if (BellTime >= 0 && (BellTime += dt) > 3.2) BellTime = -1;
            if (LaserTime > 0) LaserTime -= dt;
            foreach (Log l in Logs) l.Time += dt;
            Logs.RemoveAll(delegate(Log l) { return l.Lies && l.Time > 240 && l != heldLog; });
            foreach (SkyLantern s in Lanterns)
            {
                s.Time += dt;
                if (s.Held) continue;
                s.Y -= Math.Min(9, 3 + s.Time * 2) * dt;
                s.X += Math.Sin(s.Time * .4 + s.Drift) * 2.4 * dt + 1.1 * dt;
            }
            Lanterns.RemoveAll(delegate(SkyLantern s) { return s.Y < -12; });
            for (int i = Petals.Count - 1; i >= 0; i--)
            {
                Petal p = Petals[i];
                p.Y += p.Vy * dt;
                p.X += (Math.Sin(Seconds * 2 + p.P) * 7 - 4) * dt;
                if (p.Y > Place.Floor + 1 + p.P * 2) Petals.RemoveAt(i);
            }
            UpdateSky(dt);
            RetryTrial(dt);
        }

        // the night of stars
        /// Once a week or so the whole sky opens.
        public double GalaxyPower;
        public bool Gazing;
        double gazeLeft, nextLantern, galaxyForced;
        string gazedOn = "";

        public bool StarNight
        {
            get
            {
                if (Place.Galaxy == null) return false;
                if (galaxyForced > 0) return true;
                if (Phase != "night" || Settings.PreviewTime != "") return false;
                double h = Now.TimeOfDay.TotalHours;
                int day = (int)(Now.AddHours(-12).Date - new DateTime(2026, 1, 1)).TotalDays;
                return (h >= 20.75 || h < 5) && Pick7(day / 7) == day % 7;
            }
        }
        /// One evening of each week, a different one every time.
        static int Pick7(int week) { return (int)((uint)(week * 73856093 ^ week * 7919 + 40503) >> 3) % 7; }

        public void CallGalaxy() { galaxyForced = 240; gazedOn = ""; }

        void UpdateSky(double dt)
        {
            if (Place.Galaxy == null) return;
            if (galaxyForced > 0) galaxyForced -= dt;
            double goal = StarNight ? 1 : 0;
            GalaxyPower += Math.Sign(goal - GalaxyPower) * Math.Min(Math.Abs(goal - GalaxyPower), dt / 9);
            if (Gazing)
            {
                gazeLeft -= dt;
                nextLantern -= dt;
                Thing box = Tagged("lanterns");
                if (box != null && nextLantern < 0 && gazeLeft > 8) { nextLantern = Rnd(5, 9); Lanterns.Add(new SkyLantern { X = Fire == null ? box.X : Rnd(Fire.X - 60, box.X), Y = Place.Floor - 14, Drift = Rnd(0, 6) }); }
                if (gazeLeft < 0 || goal == 0) Gazing = false;
                return;
            }
            string night = Now.AddHours(-12).ToString("yyyy-MM-dd");
            if (GalaxyPower < .6 || gazedOn == night || !Visible || People.TrueForAll(delegate(Person p) { return p.State == Doing.Inside || p.GoingHome; })) return;
            gazedOn = night;
            Gazing = true;
            gazeLeft = 80;
            nextLantern = 12;
        }

        // vehicles
        /// The balloon goes up, looks around and comes down on the same spot.
        void RiseAndFall(Thing t, double dt)
        {
            const double Up = 17, Stay = 26, Down = 15;
            if (t.Stopped)
            {
                t.Dy = 0;
                t.Dx = 0;
                if (!HasPerson(t)) { t.StopLeft = 5; return; }
                t.StopLeft -= dt;
                if (t.StopLeft < 0) { t.Stopped = false; t.AwayLeft = 0; }
                return;
            }
            t.AwayLeft += dt;
            double s = t.AwayLeft, k = s < Up ? M.Ease(s, 0, Up) : s < Up + Stay ? 1 : 1 - M.Ease(s, Up + Stay, Up + Stay + Down);
            t.Dy = -t.Def.Rise * k + (k > .9 ? Math.Round(Math.Sin(s * .7) * 2) : 0);
            t.Dx = 30 * k * Math.Sin(s / (Up + Stay + Down) * Math.PI * 2);
            foreach (Loose l in Passengers(t)) l.RideLap = true;
            if (s > Up + Stay + Down) { t.Stopped = true; t.Dx = t.Dy = 0; t.StopLeft = 5; }
        }

        double reunite;

        Thing runAfter;
        Thing lateFor;
        bool runHe, runDog, runNow;

        /// Whoever is left behind runs after the tram, off the edge and in again on the other side.
        void Departed(Thing t)
        {
            bool now = runNow;
            runNow = false;
            lateFor = null;
            if (Dog == null || Scene != "") return;
            Person p = Dog.Owner;
            bool he = p.State == Doing.Riding && p.Ride == t, it = Dog.State == DogDoing.Riding && Dog.Ride == t;
            bool canHe = p.State < Doing.Held && p.State != Doing.Inside && !p.OnBoard && !p.GoingHome && !ShouldSleep(p), canDog = Dog.State <= DogDoing.Nap;
            if (he == it && (he || !canHe || !canDog || !now && (Random.NextDouble() > .15 || Math.Abs(Dog.X - t.X - 30) > 170))) return;
            if (he && !canDog || it && !canHe) { lateFor = t; return; }
            runAfter = t;
            t.AwayLeft = Rnd(4, 9);
            runHe = !he;
            runDog = !it;
            if (runHe)
            {
                p.Slot = null;
                p.Ball = null;
                p.Fetching = p.Running = false;
                p.Look = 0;
                p.State = Doing.Scene;
                p.Time = 0;
            }
            if (runDog) Dog.Go(DogDoing.Scene);
            Scene = "chase";
            SceneTime = SceneStep = sceneMark = 0;
        }

        /// Whoever was in the air when the other one left starts running after landing.
        void ChaseLate()
        {
            Thing t = lateFor;
            if (t == null) return;
            if (t.Stopped || t.Dx < 0 || t.X + t.Dx > W - 40) lateFor = null; else Departed(t);
        }

        void ChaseTram(Person p, double t, double dt)
        {
            Thing tram = runAfter;
            bool a = true, b = true;
            if (runHe && p.State != Doing.Scene || runDog && Dog.State != DogDoing.Scene || SceneTime > 120)
            {
                if (runHe && p.State == Doing.Scene) p.X = M.Clamp(p.X, 4, W - 20);
                if (runDog && Dog.State == DogDoing.Scene) Dog.X = M.Clamp(Dog.X, 4, W - 20);
                EndScene();
                return;
            }
            double tail = tram.X + tram.Dx;
            if (SceneStep == 0)
            {
                // it leaves before they notice
                if (runHe) { p.Stance = t < .7 ? "stand" : "arms_up"; p.Dir = tail + 20 > p.X ? 1 : -1; p.HopY = t > .7 ? Math.Abs(Math.Sin((t - .7) * 9)) * 2 : 0; }
                if (runDog) { Dog.Act = t < .7 ? "sit" : "stand"; Dog.Dir = tail + 20 > Dog.X ? 1 : -1; Dog.HopY = t > .5 ? Math.Abs(Math.Sin((t - .5) * 9)) * 3 : 0; }
                if (t > 1.3) { p.HopY = runHe ? 0 : p.HopY; Dog.HopY = 0; Next(); }
            }
            else if (SceneStep == 1)
            {
                RunBehind(p, tail >= W ? W + 14 + 40 : tail, t, dt);
                a = !runHe || p.X >= W + 13;
                b = !runDog || Dog.X >= W + 13;
                if (a && b) Next();
            }
            else if (SceneStep == 2)
            {
                if (!tram.Stopped && (tram.Dx > 0 || tail < 30)) return;
                if (runHe) p.X = -14;
                if (runDog) Dog.X = -14;
                Next();
            }
            else if (!tram.Stopped) RunBehind(p, tail, t, dt);
            else
            {
                if (runHe) a = Step(p, tram.X + 12, 44, dt);
                if (runDog) b = Trot(tram.X + 28, 48, dt);
                if (!a || !b) return;
                EndScene();
                if (runHe) p.Wait = 9;
                if (runHe && runDog) { Dog.Greet = 3; Dog.Dir = -1; } else reunite = 1;
            }
        }

        /// Never quite catches up. Whoever stands further on lets it pass first.
        void RunBehind(Person p, double tail, double t, double dt)
        {
            double near = tail - 20 - 6 * (1 + Math.Sin(t * .9)), dog = Math.Min(W + 14, near), he = Math.Min(W + 14, runDog ? near - 17 : near);
            if (runDog)
            {
                if (Dog.X < dog) Trot(dog, 54, dt);
                else if (Dog.X < W) { Dog.Act = (int)(t * 8) % 2 == 0 ? "wag" : "sit"; Dog.Dir = Dog.X > tail + 30 ? -1 : 1; }
            }
            if (!runHe) return;
            if (p.X < he) Step(p, he, 52, dt);
            else if (p.X < W) { p.Stance = "stand"; p.Dir = p.X > tail + 30 ? -1 : 1; }
        }

        void ComingBack(Thing t)
        {
            if (Dog == null || Dog.State != DogDoing.Riding || Dog.Ride != t) return;
            Person p = Dog.Owner;
            if (p.State != Doing.Idle && p.State != Doing.Acting) return;
            p.Slot = null;
            p.Running = true;
            Go(p, t.X + 14, Doing.Idle);
        }

        /// The two are glad to see each other again.
        void UpdateTogether(double dt)
        {
            if (reunite <= 0 || Dog == null) return;
            Person p = Dog.Owner;
            if (p.State >= Doing.Held && p.State != Doing.Scene || Dog.State > DogDoing.Nap) return;
            if (Dog.State == DogDoing.Run && Dog.Greet <= 0 && Math.Abs(Dog.X - p.X) > 40) return;
            if (p.State == Doing.Idle && p.Wait > 3 && Math.Abs(Dog.X - p.X) < 90) p.Wait = 3;
            if (Math.Abs(Dog.X - p.X) > 19) { Dog.Mood = Math.Min(Dog.Mood, 0); return; }
            reunite = 0;
            Dog.Greet = 4;
            Dog.Dir = p.X > Dog.X ? 1 : -1;
            if (p.State == Doing.Idle) p.Dir = -Dog.Dir;
        }

        // scenes
        /// Size of the skewer in the hand; whether the last piece went to the dog.
        public int Dumplings;
        partial void ForgetTrial();
        partial void RetryTrial(double dt);

        void Gust(Person p, double t, double dt)
        {
            if (SceneStep == 0)
            {
                p.Stance = "stand";
                Wind = Math.Min(1, t);
                Dog.Act = "sit";
                if (t < 1) p.Dir = p.X < 250 ? 1 : -1;
                if (t > 1.6) Next();
            }
            else if (SceneStep == 1)
            {
                double up = t < 4.6 ? M.Ease(t, 0, 1.5) : 1 - M.Ease(t, 4.6, 6.4);
                p.HopY = Math.Round(up * 25 + (up > .9 ? Math.Sin(t * 4) * 2 : 0));
                p.X = M.Clamp(p.X + p.Dir * 17 * dt * (up > .1 ? 1 : 0), 8, W - 22);
                p.Stance = up > .12 ? (int)(t * 5) % 2 == 0 ? "held1" : "held2" : "stand";
                Wind = up;
                Trot(p.X - p.Dir * 9, 46, dt);
                if (Math.Abs(Dog.X - p.X + p.Dir * 9) < 1) { Dog.Dir = p.Dir; Dog.Act = (int)(t * 6) % 2 == 0 ? "bow" : "stand"; Dog.HopY = t % .8 < .3 ? 4 : 0; }
                if (t > 6.4) { p.HopY = Dog.HopY = 0; Next(); }
            }
            else
            {
                Wind = Math.Max(0, .4 - t * .4);
                p.HopY = 0;
                Dog.HopY = t < 1.6 ? Math.Abs(Math.Sin(t * 7)) * 3 : 0;
                p.Dir = Dog.X > p.X ? 1 : -1;
                Dog.Dir = -p.Dir;
                p.Stance = t < 1.4 ? "stand_front" : "crouch";
                Dog.Act = (int)(t * 8) % 2 == 0 ? "wag" : "sit";
                DogMark = t > .8 && t < 3.4 ? "heart" : "";
                if (t > 4.6) EndScene();
            }
        }

        void Dango(Person p, double t, double dt)
        {
            double seat = 320;
            if (SceneStep == 0)
            {
                bool a = Step(p, seat, 30, dt), b = Trot(seat + 15, 34, dt);
                if (b) { Dog.Dir = -1; Dog.Act = "sit"; }
                if (a && b) { p.HopY = Dog.HopY = 4; Dumplings = 3; Next(); }
                return;
            }
            p.Dir = 1;
            Dog.Dir = -1;
            p.HopY = Dog.HopY = 4;
            if (SceneStep == 1)
            {
                double bite = t % 5;
                p.Stance = bite > 3.4 && bite < 4.4 ? "sip" : "sit";
                Dog.Act = bite > 2 && bite < 4.6 ? "tilt" : "sit";
                DogMark = t > 11 && t < 13 ? "?" : "";
                Dumplings = 3 - (int)((t + 1) / 5);
                if (t > 13) { Dumplings = 1; Next(); }
            }
            else if (SceneStep == 2) { p.Stance = "sit"; Dog.Act = "sit"; if (t > 1.6) { Dumplings = 0; Next(); } }
            else { p.Stance = "sit"; Dog.Act = (int)(t * 8) % 2 == 0 ? "wag" : "sit"; Dog.HopY = 4 + (t < 2 ? Math.Abs(Math.Sin(t * 7)) * 3 : 0); DogMark = t < 3.4 ? "heart" : ""; if (t > 5) EndScene(); }
        }
    }
}
