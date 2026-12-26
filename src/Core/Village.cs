using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public class Settings
    {
        /// Minutes after midnight, or -1 for never.
        public int SleepAt = 30, WakeAt = 420;
        /// "" follows the clock, otherwise dawn, day, dusk, night or asleep.
        public string PreviewTime = "";
        public bool PreviewEveryone, GuitarOn;
        /// Places whose cat was really seen, and the day of the last meeting.
        public readonly List<string> Met = new List<string>();
        public string MetDay = "";
        /// 0 when nobody told. The day whose candles are out.
        public int BirthMonth, BirthDay;
        public string CakeDay = "";
        /// Whether anything rare was seen yet, and the seconds in sight since the last time.
        public bool Found;
        public double Quiet;
        public int Days = 1;
    }

    /// An object standing in a place.
    public class Thing
    {
        public ThingDef Def;
        public int X, Y;
        public bool Flip, Lit = true, Toggled, Stopped = true;
        public double StopLeft, AwayLeft;
        public double Dx, Dy;
        public Slot[] Slots;
        public bool HasTag(string tag) { return Def.Tags.Contains(tag); }
    }

    public class Slot
    {
        public Thing Thing;
        public SlotDef Def;
        public double X { get { return Thing.X + Thing.Dx + (Thing.Flip ? Thing.Def.Width - Def.X - 8 : Def.X); } }
        public double Y { get { return Thing.Y + Thing.Dy + Def.Y; } }
        public int Facing { get { return Thing.Flip ? -Def.Facing : Def.Facing; } }
    }

    /// One place with its people, objects and snow. Knows nothing about Windows or about which place it is.
    public partial class Village
    {
        public const int W = 480;
        public readonly PlaceDef Place;
        public readonly Library Lib;
        public readonly Settings Settings;
        public readonly List<Thing> Things = new List<Thing>();
        public readonly List<Person> People = new List<Person>();
        public readonly Snow Snow;
        public readonly Leaves Leaves;
        public readonly Random Random;
        public DateTime Now;
        public string Activity = "watch";
        public bool Visible = true;
        public int DaysUsed = 1;
        public string ArrivedToday = "", LastSnowTouch = "", LastHeroBall = "";
        public double Seconds;
        /// Changes when the still background has to be painted again.
        public int LightVersion;
        public Action<string> Arrived;

        readonly List<Thing> lamps = new List<Thing>();
        double lightTimer, slowTimer;
        int lightsOut;

        public Village(PlaceDef place, Library lib, Settings settings, Random random)
        {
            Place = place;
            Lib = lib;
            Settings = settings;
            Random = random;
            foreach (PlacedThing p in place.Things)
            {
                var t = new Thing { Def = p.Def, X = p.X, Y = p.Y, Flip = p.Flip, Toggled = true };
                t.Slots = new Slot[p.Def.Slots.Count];
                for (int i = 0; i < t.Slots.Length; i++) t.Slots[i] = new Slot { Thing = t, Def = p.Def.Slots[i] };
                Things.Add(t);
                if (p.Def.LightsOut > 0) lamps.Add(t);
            }
            lamps.Sort(delegate(Thing a, Thing b) { int c = a.Def.LightsOut.CompareTo(b.Def.LightsOut); return c != 0 ? c : a.X.CompareTo(b.X); });
            if (place.Leaves != null) Leaves = new Leaves(place.Leaves, place.Floor, random);
            if (place.HasSnow)
            {
                Snow = new Snow(place, random);
                Snow.HitTest = PersonHit;
                Snow.OnHit = delegate(Person p) { if (p.State >= Doing.Held && p.State <= Doing.Swimming) return; p.Look = 2.2; p.SnowHat = 11; };
            }
        }

        public string Today { get { return Now.ToString("yyyy-MM-dd"); } }

        public double Hour
        {
            get
            {
                if (!Place.Sleeps && !Place.Clock) return Place.Hour;
                switch (Settings.PreviewTime)
                {
                    case "dawn": return 7.6;
                    case "day": return 13;
                    case "dusk": return 18.3;
                    case "night": return 21.5;
                    case "asleep": return 2.5;
                }
                return Now.TimeOfDay.TotalHours;
            }
        }

        public string Phase
        {
            get
            {
                double h = Hour;
                return h < 6 || h >= 20 ? "night" : h < 9 ? "dawn" : h < 17 ? "day" : "dusk";
            }
        }

        /// The two backgrounds to mix and how far along the change is.
        public double Blend(out string from, out string to)
        {
            double h = Hour;
            from = to = Phase;
            if (Settings.PreviewTime != "" || Place.Times.Count < 4) return 0;
            object[,] edges = { { 6.0, "night", "dawn" }, { 9.0, "dawn", "day" }, { 17.0, "day", "dusk" }, { 20.0, "dusk", "night" } };
            for (int i = 0; i < 4; i++)
            {
                double u = (h - (double)edges[i, 0] + .5);
                if (u < 0 || u >= 1) continue;
                from = (string)edges[i, 1];
                to = (string)edges[i, 2];
                return Math.Floor(u * 30) / 30;
            }
            return 0;
        }

        public void Populate()
        {
            People.Clear();
            foreach (string id in Place.People)
            {
                PersonDef def;
                if (!Lib.People.TryGetValue(id, out def)) continue;
                if (Place.Home && !Settings.PreviewEveryone && def.Arrives > DaysUsed) continue;
                People.Add(new Person(def));
            }
            StartExtras();
            foreach (Person p in People) Settle(p);
            RefreshDog();
            if (Dog != null) Dog.Place(this);
            lightsOut = LightsOutGoal();
            UpdateLights();
        }

        /// Adds people who are new since the last call, removes preview guests.
        public void RefreshPeople()
        {
            if (!Place.Home) return;
            People.RemoveAll(delegate(Person p) { return p.Def.Arrives > DaysUsed && !Settings.PreviewEveryone; });
            RefreshDog();
            foreach (string id in Place.People)
            {
                PersonDef def;
                if (!Lib.People.TryGetValue(id, out def) || People.Exists(delegate(Person p) { return p.Def.Id == id; })) continue;
                if (!Settings.PreviewEveryone && def.Arrives > DaysUsed) continue;
                var person = new Person(def);
                People.Add(person);
                Settle(person);
            }
        }

        /// Everyone goes at once to where the current time of day wants them.
        public void Resettle()
        {
            foreach (Person p in People) { p.HoldInside = p.VisitUntil = 0; Settle(p); }
            if (Dog != null) Dog.Place(this);
        }

        public void NewDay(bool first)
        {
            if (!first) DaysUsed++;
            ArrivedToday = "";
            foreach (string id in Place.People)
            {
                PersonDef def;
                if (Lib.People.TryGetValue(id, out def) && def.Arrives == DaysUsed && DaysUsed > 1)
                {
                    ArrivedToday = id;
                    if (Arrived != null) Arrived(id);
                }
            }
        }

        public bool NewcomerTomorrow
        {
            get
            {
                foreach (string id in Place.People)
                {
                    PersonDef def;
                    if (Place.Home && Lib.People.TryGetValue(id, out def) && def.Arrives == DaysUsed + 1) return true;
                }
                return false;
            }
        }

        public double FloorAt(double x)
        {
            double y = Place.Floor;
            foreach (double[] b in Place.Bumps)
                if (x > b[0] && x < b[1]) y -= Math.Floor(b[2] * Math.Sin(Math.PI * (x - b[0]) / (b[1] - b[0])));
            return Snow == null ? y : Snow.Surface(x);
        }

        /// Lets a long gap pass at once: snow falls, people are wherever they would be now.
        public void Skip(double seconds)
        {
            if (Snow != null)
            {
                Snow.Fall(seconds, true);
                Snow.MeltExtra(seconds);
                Snow.Rest();
            }
            StartExtras();
            foreach (Person p in People) Settle(p);
            RefreshDog();
            if (Dog != null) Dog.Place(this);
            lightsOut = LightsOutGoal();
            UpdateLights();
        }

        public void Update(double dt, DateTime now)
        {
            Now = now;
            Seconds += dt;
            foreach (Thing t in Things)
                if (t.Def.Range > 0)
                {
                    double a = Seconds / t.Def.Period * Math.PI * 2;
                    t.Dx = Math.Round(Math.Sin(a) * t.Def.Range);
                    t.Dy = Math.Round(Math.Sin(Seconds * 1.4) * t.Def.Bob);
                }
            if (Snow != null)
            {
                if (Snow.Busy)
                {
                    stepDebt = Math.Min(stepDebt + dt * 60, 12);
                    while (stepDebt >= 1) { Snow.Step(); stepDebt--; }
                }
                else foreach (Ball b in Snow.Balls) b.Age += dt * 60;
                slowTimer += dt;
                if (slowTimer > 5)
                {
                    Snow.Fall(slowTimer, Activity == "away");
                    Snow.MeltExtra(slowTimer);
                    if (!Snow.Busy) Snow.Rest();
                    slowTimer = 0;
                }
                Snow.Level();
            }
            if (Leaves != null) Leaves.Step(dt, Visible);
            UpdateHandling(dt);
            foreach (Person p in People) Think(p, dt);
            UpdateScenes(dt);
            UpdateTogether(dt);
            if (Dog != null) Dog.Update(this, dt);
            UpdateExtras(dt);
            lightTimer += dt;
            int goal = LightsOutGoal();
            if (goal != lightsOut && lightTimer > (Settings.PreviewTime != "" || goal < lightsOut ? 1.5 : 9))
            {
                lightTimer = 0;
                lightsOut += Math.Sign(goal - lightsOut);
            }
            UpdateLights();
            UpdateEggs(dt);
            UpdateToys(dt);
            UpdateBirthday(dt);
            UpdateLuck(dt);
            UpdateMascot(dt);
        }
        double stepDebt;

        /// Lights go out one by one as people go in; the last ones after everybody is inside.
        int LightsOutGoal()
        {
            if (!Place.Sleeps || People.Count == 0) return 0;
            int home = 0;
            foreach (Person p in People) if (p.State == Doing.Inside) home++;
            return home == People.Count ? lamps.Count : (int)((double)home / People.Count * Math.Max(0, lamps.Count - 2));
        }

        void UpdateLights()
        {
            for (int i = 0; i < lamps.Count; i++)
            {
                bool lit = i >= lightsOut && (lamps[i].Def.LitWhen != "dark" || Phase != "day");
                if (lit != lamps[i].Lit) { lamps[i].Lit = lit; LightVersion++; }
            }
        }

        public Thing Fire { get { return Things.Find(delegate(Thing t) { return t.HasTag("fire"); }); } }

        Person PersonHit(Ball b)
        {
            foreach (Person p in People)
                if (p.State != Doing.Inside && p.State < Doing.Held && p != b.By && !(p.Slot != null && p.Slot.Def.Indoor) && Math.Abs(b.X - p.X - 4) < b.R + 3 && b.Y > FloorAt(p.X + 4) - 14) return p;
            return null;
        }

        public Person PersonAt(double x, double y)
        {
            foreach (Person p in People)
            {
                double b = p.BaseY(this);
                if (!p.Gone && p.State != Doing.Inside && (p.State < Doing.Held || p.State > Doing.Swimming) && Math.Abs(x - p.X - 4) < 6 && y > b - 15 && y < b) return p;
            }
            return null;
        }

        // pointer
        public bool CanGrab(double x, double y) { return CanTouch(x, y) || Leaves != null && Leaves.Under(x, y) || Snow != null && (Snow.BallAt(x, y) != null || Snow.SnowAt(x, y)); }

        Ball tapped;
        double tappedAt;

        /// Returns true when something was taken into the hand.
        public bool Press(double x, double y)
        {
            Ball ball = Snow == null ? null : Snow.BallAt(x, y);
            if (ball == null)
            {
                if (PressPerson(x, y)) return true;
                if (Leaves != null && Leaves.Under(x, y)) { Leaves.Grab(x); return true; }
                if (Snow == null) return false;
            }
            else if ((DogAt(x, y) || MascotAt(x, y)) && PressPerson(x, y)) return true;
            else if (ball == tapped && Seconds - tappedAt < .45)
            {
                tapped = null;
                Snow.Smash(ball);
                return false;
            }
            Snow.Grab(x, y);
            tapped = Snow.Held;
            tappedAt = Seconds;
            if (Snow.Held != null) LastSnowTouch = Today;
            return Snow.Held != null;
        }

        // saving
        public Dictionary<string, object> Save()
        {
            var o = new Dictionary<string, object>();
            o["days"] = (double)DaysUsed;
            o["arrived"] = ArrivedToday;
            o["touched"] = LastSnowTouch;
            o["heroBall"] = LastHeroBall;
            o["foxStage"] = (double)FoxStage;
            o["foxDay"] = foxDay;
            if (Snow == null) return o;
            var h = new List<object>();
            foreach (double v in Snow.H) h.Add(v);
            o["snow"] = h;
            var balls = new List<object>();
            var kept = Snow.Balls.FindAll(delegate(Ball b) { return !b.Tiny && !b.Dead; });
            foreach (Ball b in kept)
            {
                var n = new Dictionary<string, object>();
                n["x"] = b.X;
                n["y"] = b.Y;
                n["r"] = b.R;
                n["on"] = (double)(b.On == null ? -1 : kept.IndexOf(b.On));
                n["scarf"] = (double)b.Scarf;
                n["melt"] = b.Melt;
                n["full"] = b.FullR;
                balls.Add(n);
            }
            o["balls"] = balls;
            var spare = new List<object>();
            foreach (int s in Snow.SpareScarves) spare.Add((double)s);
            o["spareScarves"] = spare;
            o["nextScarf"] = (double)Snow.NextScarf;
            return o;
        }

        public void Load(Node n)
        {
            DaysUsed = Math.Max(1, n.Int("days", 1));
            ArrivedToday = n.Str("arrived");
            LastSnowTouch = n.Str("touched");
            LastHeroBall = n.Str("heroBall");
            FoxStage = n.Int("foxStage");
            foxDay = n.Str("foxDay");
            if (Snow == null) return;
            double[] h = n.Numbers("snow");
            if (h.Length == W) for (int x = 0; x < W; x++) Snow.H[x] = M.Clamp(h[x], 0, 40);
            Snow.Touch();
            var links = new List<int>();
            foreach (Node b in n.Nodes("balls"))
            {
                Ball ball = Snow.Add(M.Clamp(b.Num("x"), 0, W), b.Num("y"), M.Clamp(b.Num("r", 3), 1.6, 13));
                ball.Scarf = b.Int("scarf", -1);
                ball.Melt = b.Num("melt");
                ball.FullR = b.Num("full");
                ball.Age = 999;
                links.Add(b.Int("on", -1));
            }
            for (int i = 0; i < links.Count; i++) if (links[i] >= 0 && links[i] < links.Count && links[i] != i) Snow.Balls[i].On = Snow.Balls[links[i]];
            foreach (double s in n.Numbers("spareScarves")) Snow.SpareScarves.Add((int)s);
            Snow.NextScarf = n.Int("nextScarf");
            Snow.Rest();
        }
    }
}
