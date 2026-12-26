// Oh, you came in through the back door.
// Everything rare is in here. Please don't tell the others.

using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// One entry of the test menu.
    public class Trial
    {
        public string Name;
        public Action Run;
    }

    /// Calls every rare thing of a place at once, for the checks.
    public partial class Village
    {
        public void LuckForTest(double dt) { TrainX = CatPlaceX = double.NaN; foreach (Mover m in Movers) { m.X = double.NaN; m.Wait = 1; } UpdateLuck(dt); }

        string pendingScene;
        double pendingLeft;

        partial void ForgetTrial() { pendingScene = ""; }
        partial void RetryTrial(double dt) { if (pendingScene != "" && ((pendingLeft -= dt) < 0 || TryScene(pendingScene))) pendingScene = ""; }

        public List<Trial> Trials()
        {
            var all = new List<Trial>();
            Action<string, Action> add = delegate(string name, Action run) { all.Add(new Trial { Name = name, Run = run }); };
            if (Place.Mascot != null) add(Place.Mascot.Last ? "CAT BY FIRE" : "CAT", delegate { CallMascot(true); });
            foreach (string s in Place.Scene.Split(','))
            {
                string scene = s;
                if (scene != "" && scene != "tram") add(SceneNames.ContainsKey(scene) ? SceneNames[scene] : scene.ToUpperInvariant(), delegate { AskScene(scene); });
            }
            if (Place.Scene == "tram")
            {
                add("HE RIDES", delegate { TramTrial(true); });
                add("DOG RIDES", delegate { TramTrial(false); });
                add("RUN AFTER IT", delegate
                {
                    Thing t = Things.Find(delegate(Thing q) { return q.Def.Travel > 20; });
                    if (Scene == "chase") return;
                    foreach (Loose l in Passengers(t)) return;
                    runNow = t.Stopped = true;
                    t.Dx = 0;
                    t.StopLeft = .5;
                });
            }
            foreach (MoverDef m in Place.Movers) if (m.Rare) { add(m.Label == "" ? "GUEST" : m.Label, CallGuest); break; }
            if (Place.Galaxy != null) add("STAR NIGHT", CallGalaxy);
            if (Tagged("wood") != null) add("FIREWOOD", delegate { var l = new Log { Hx = Tagged("wood").X + 7, Hy = Place.Floor - 9 }; Logs.Add(l); ThrowIntoFire(l); });
            if (Tagged("lanterns") != null) add("SKY LANTERN", delegate { Lanterns.Add(new SkyLantern { X = Tagged("lanterns").X + 6, Y = Place.Floor - 12, Drift = Rnd(0, 6) }); });
            if (Things.Exists(delegate(Thing t) { return t.HasTag("lamp"); })) add("LAMPS", delegate { foreach (Thing t in Things) if (t.HasTag("lamp")) t.Toggled = !t.Toggled; LightVersion++; });
            if (Place.Trees.Count > 0) add("SHAKE TREE", delegate { ShakeSnow(Place.Trees[Random.Next(2) * 2]); });
            if (Place.Train) add("NIGHT TRAIN", delegate { CallTrain(true); });
            if (Place.Fox != null) add("FOX", CallFox);
            if (Leaves != null) add("GINKGO", delegate { DropLeaves(46); });
            if (Place.Fruit != null) add("PERSIMMON", DropFruit);
            if (Place.Tiger != null) add("TIGER", CallTiger);
            if (Place.Couple != null) { add("COUPLE", delegate { CallCouple(false); }); add("PROPOSAL", delegate { CallCouple(true); }); }
            if (Place.Cats != null) add("MANY CATS", CallCats);
            if (Place.PaperBoat) add("PAPER BOAT", CallPaperBoat);
            if (Place.Star) add("FALLING STAR", CallStar);
            if (Place.Showers > 0) add("RAIN", delegate { CallRain(wetGoal == 0); });
            if (Place.Blossom != null) add("INTO THE TREE", delegate { Toss((Place.Blossom[0] + Place.Blossom[2]) / 2 + 44, Place.Blossom[1] - 4, -1.3, -.6); });
            if (Place.Mills.Count > 0) add("ON THE SAILS", delegate { Toss(Place.Mills[Place.Mills.Count - 1][0] + 70, Place.Mills[Place.Mills.Count - 1][1] - 6, -1.6, -1); });
            if (Place.Rain) add("UMBRELLA FALL", delegate { Toss(210, 120, .5, -1); });
            if (Place.Bell != null) add("BELL", Ring);
            if (Place.Lasers.Count > 0) add("LASERS", delegate { LaserTime = 25; });
            if (Place.Aurora != null) add("AURORA", CallAurora);
            return all;
        }

        static readonly Dictionary<string, string> SceneNames = new Dictionary<string, string>
        {
            { "doze", "NAP TOGETHER" }, { "boat", "GONDOLA" }, { "roll", "ROLL DOWN" }, { "petal", "PETAL HUNT" }, { "gat", "HORSEHAIR HAT" }, { "cat", "CAT AND DOG" }, { "slide", "ICE SLIDE" }, { "bike", "BICYCLE" }, { "shelter", "PHONE BOX" }, { "gust", "GUST OF WIND" }
        };

        /// Tries to begin a scene for a while, because the two may be busy.
        void AskScene(string name) { pendingScene = name; pendingLeft = 40; }

        bool TryScene(string name)
        {
            if (Dog == null || Scene != "") return false;
            Person p = Dog.Owner;
            if (p.State == Doing.Inside || p.State >= Doing.Held && p.State != Doing.Leaving) return false;
            if (p.OnBoard && Moving(p.Slot.Thing)) return false;
            if (name == "cat")
            {
                Cat c = Cats.Find(delegate(Cat q) { return q.Resident; });
                if (c == null || c.State > CatDoing.Walk) return true;
                if (c.State != CatDoing.Sit || c.X < 50 || c.X > W - 70 || Math.Abs(c.X - p.X) >= 230) { c.X = c.Seat = M.Clamp(p.X + (p.X > 240 ? -70 : 70), 60, W - 80); c.State = CatDoing.Sit; c.Wait = 60; }
            }
            p.Slot = null;
            p.Ball = null;
            p.Look = 0;
            p.Fetching = p.Running = false;
            p.State = Doing.Idle;
            p.Wait = 1;
            p.X = M.Clamp(p.X, 12, W - 34);
            if (Dog.State > DogDoing.Nap) return false;
            hurryUntil = Seconds + 3;
            if (name == "shelter" || name == "bike" || name == "balloon" || name == "carousel")
                foreach (Person q in People)
                    if (q != p && q.Slot != null && q.Slot.Def.Actions.Contains(name == "shelter" || name == "carousel" ? name : "board") && q.State <= Doing.Acting) { q.Slot = null; Done(q); q.Wait = 6; }
            if (!CallScene(name)) return false;
            if (p.State == Doing.Walking) p.Running = true;
            return true;
        }

        void TramTrial(bool owner)
        {
            Thing t = Things.Find(delegate(Thing q) { return q.Def.Travel > 20; });
            if (t == null || Dog == null || Dog.Owner.State == Doing.Riding || Dog.State == DogDoing.Riding || Dog.State > DogDoing.Nap || Dog.Owner.State >= Doing.Held) return;
            t.Dx = 0;
            t.Stopped = true;
            Person p = Dog.Owner;
            p.Slot = null;
            if (p.State != Doing.Idle) Done(p);
            p.Wait = 5;
            p.X = t.X + 24;
            Dog.X = t.X + 34;
            Loose l = owner ? (Loose)p : Dog;
            l.Hx = t.X + 26;
            l.Hy = Place.Floor + t.Y + t.Def.Deck[2];
            Board(l, t);
            t.StopLeft = 2.5;
        }

        /// Somebody who is not the hero flies in from the given spot.
        void Toss(double x, double y, double vx, double vy)
        {
            var free = People.FindAll(delegate(Person q) { return !q.Passer && !q.OnBoard && q.State < Doing.Held && q.State != Doing.Inside; });
            if (free.Count == 0) return;
            Person p = free[free.Count - 1];
            Lift(p);
            HeldPerson = null;
            p.Frozen = "";
            p.Hx = p.X = x;
            p.Hy = y;
            Throw(p, vx, vy);
            p.State = Doing.Flying;
            p.Time = 0;
        }
    }
}
