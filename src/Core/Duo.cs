using System;

namespace Meanwhile.Core
{
    /// Small scenes that the dog and its owner play together, a while after somebody comes to look.
    public partial class Village
    {
        /// Name of the running scene, or empty.
        public string Scene = "";
        public double SceneTime, SceneStep, AuroraPower;
        /// Marks drawn above the dog: ? or a heart.
        public string DogMark = "";
        public bool DogPetal;
        /// Whose mouth or hand the baguette is in: 0 nobody, 1 owner, 2 dog. Size shrinks as it is eaten.
        public int Baguette, BaguetteSize;
        double sceneWait = 50, auroraGoal, auroraRest, gatUntil;
        Cat sceneCat;

        void StartScenes()
        {
            Scene = "";
            sceneWait = Rnd(30, 60);
            if (Place.Aurora != null) { Gazing = false; gazeLeft = 0; auroraRest = 60; }
            ClearProps();
        }

        void ClearProps()
        {
            DogMark = "";
            DogPetal = false;
            Baguette = Dumplings = 0;
            Wind = 0;
            sceneCat = null;
            if (Dog == null) return;
            Dog.HopY = Dog.Sink = Dog.Turn = 0;
            Dog.Owner.HopY = Dog.Owner.Turn = 0;
            Dog.Owner.Stance = "";
        }

        bool FreeForScene(Person p)
        {
            return Dog != null && p.X > 10 && p.X < W - 30 && !p.OnBoard && !p.GoingHome && !p.Fetching && !p.LosesHat && p.Look <= 0 && p.Lane < 1 && (p.State == Doing.Acting || p.State == Doing.Idle) && Dog.State <= DogDoing.Nap && !Holding && !ShouldSleep(p);
        }

        /// Starts the scene of this place, for the clock and for the tests.
        public bool CallScene(string name)
        {
            if (Dog == null || Scene != "" || !FreeForScene(Dog.Owner)) return false;
            Person p = Dog.Owner;
            if (name.Contains(",")) { string[] any = name.Split(','); name = any[Random.Next(any.Length)]; }
            if (name == "gust" && !Raining) return false;
            if (name == "carousel" || name == "tram" || name == "boat" || name == "balloon" || name == "bike" || name == "shelter") return SendTo(p, name == "boat" ? "ride" : name == "tram" || name == "balloon" || name == "bike" ? "board" : name);
            if (name == "cat")
            {
                sceneCat = Cats.Find(delegate(Cat c) { return c.State == CatDoing.Sit && c.X > 50 && c.X < W - 70 && Math.Abs(c.X - p.X) < 230; });
                if (sceneCat == null) return false;
            }
            if (name == "dango")
                foreach (Person q in People) if (q != p && q.State <= Doing.Acting && q.X > 306 && q.X < 346 && !q.Passer) { q.Slot = null; q.Ball = null; Done(q); Go(q, q.X < 326 ? 236 : 372, Doing.Idle); }
            if (name == "doze" && Snow != null && Random.Next(2) == 0 && Snow.Top[M.Clamp((int)Dog.X + 5, 0, W - 1)] > 4.5) name = "burrow";
            p.State = Doing.Scene;
            p.Slot = null;
            p.Ball = null;
            p.Stance = "stand";
            p.Time = 0;
            Dog.Go(DogDoing.Scene);
            Dog.Act = "sit";
            Scene = name;
            SceneTime = SceneStep = 0;
            sceneMark = 0;
            return true;
        }
        double sceneMark;

        /// The owner walks over to something that offers the action.
        bool SendTo(Person p, string action)
        {
            foreach (Thing t in Things)
                foreach (Slot s in t.Slots)
                {
                    if (!s.Def.Actions.Contains(action) || Taken(s, p) || Moving(t) || WalkingCount >= WalkLimit) continue;
                    p.Slot = s;
                    p.Action = Lib.Actions[action];
                    p.LastAction = action;
                    Go(p, s.X, Doing.Acting);
                    return true;
                }
            return false;
        }

        void EndScene()
        {
            Scene = "";
            ClearProps();
            if (Dog.Owner.State == Doing.Scene) Done(Dog.Owner);
            if (Dog.State == DogDoing.Scene) Dog.Go(DogDoing.Sit);
            auroraGoal = 0;
        }

        /// Moves someone on foot; true on arrival.
        bool Step(Person p, double x, double speed, double dt)
        {
            double d = x - p.X;
            if (Math.Abs(d) < .6) { p.Stance = "stand"; return true; }
            p.Dir = d < 0 ? -1 : 1;
            p.X += p.Dir * Math.Min(Math.Abs(d), speed * dt);
            p.Stance = (int)(p.Time * (speed > 30 ? 8 : 5)) % 2 == 0 ? "walk1" : "walk2";
            return false;
        }

        bool Trot(double x, double speed, double dt)
        {
            double d = x - Dog.X;
            if (Math.Abs(d) < .6) return true;
            Dog.Dir = d < 0 ? -1 : 1;
            Dog.X += Dog.Dir * Math.Min(Math.Abs(d), speed * dt);
            Dog.Act = speed > 30 ? (int)(Dog.Time * 7) % 2 == 0 ? "run1" : "run2" : (int)(Dog.Time * 9) % 2 == 0 ? "walk1" : "walk2";
            return false;
        }

        void Next() { SceneStep++; sceneMark = SceneTime; }

        /// A bright one, for which everybody stops and looks up.
        public void CallAurora() { auroraGoal = 1; auroraRest = 0; AuroraPower = Math.Max(AuroraPower, .5); }

        void UpdateScenes(double dt)
        {
            if (Place.Aurora != null)
            {
                if (gazeLeft > 0)
                {
                    auroraGoal = 1;
                    if ((gazeLeft -= dt) <= 0) { Gazing = false; auroraGoal = .2; }
                }
                else if (auroraRest > 0) auroraRest -= dt;
                else if (AuroraPower > .55 && Visible) { Gazing = true; gazeLeft = 40; auroraRest = 420; }
                if (gazeLeft <= 0 && Scene == "" && Random.NextDouble() < dt / 200) auroraGoal = Random.NextDouble() < .3 ? .8 : 0;
                AuroraPower += (auroraGoal - AuroraPower) * Math.Min(1, dt * .5);
            }
            if (Dog == null || Place.Scene == "") return;
            Person p = Dog.Owner;
            if (p.Gat && Seconds > gatUntil && Scene == "" && p.State == Doing.Acting) p.Gat = false;
            if (Scene == "")
            {
                if (!Visible) return;
                sceneWait -= dt;
                if (sceneWait > 0) return;
                sceneWait = CallScene(Place.Scene) ? Rnd(240, 480) : 3;
                return;
            }
            SceneTime += dt;
            if (Scene == "chase") { ChaseTram(p, SceneTime - sceneMark, dt); return; }
            if (p.State != Doing.Scene || Dog.State != DogDoing.Scene || SceneTime > 90) { EndScene(); return; }
            double t = SceneTime - sceneMark;
            int side = p.X > Dog.X ? -1 : 1;
            switch (Scene)
            {
                case "doze":
                    if (SceneStep == 0) { p.Stance = t < 1.6 ? "arms_up" : "sit"; if (t > 2.4) Next(); }
                    else if (SceneStep == 1) { p.Stance = "doze"; if (t > 1.5 && Trot(M.Clamp(p.X + (side > 0 ? 6 : -9), 0, W - 14), 16, dt)) { Dog.Act = "nap"; Dog.Dir = -side; Next(); } }
                    else { p.Stance = "doze"; Dog.Act = t > 24 ? "front" : "nap"; if (t > 25.5) EndScene(); }
                    break;
                case "burrow":
                    p.Dir = Dog.X > p.X ? 1 : -1;
                    if (SceneStep == 0)
                    {
                        Dog.Act = (int)(t * 8) % 2 == 0 ? "bow" : "stand";
                        if (Random.NextDouble() < dt * 12) Spray(Dog.X + 5, FloorAt(Dog.X + 5) - 2, 3, 1.6, SnowBit, 6);
                        Dog.Sink = Math.Min(6, t * 3);
                        if (t > 2.2) Next();
                    }
                    else if (SceneStep == 1) { Dog.Act = "front"; Dog.Sink = t % 4 > 3.4 ? 5 : 6; p.Stance = t > 5 ? "crouch" : "stand"; if (t > 11) { Next(); Spray(Dog.X + 5, FloorAt(Dog.X + 5) - 3, 18, 1.9, SnowBit, 9); } }
                    else { Dog.Sink = 0; Dog.Act = (int)(t * 10) % 2 == 0 ? "shake1" : "shake2"; p.Stance = "arms_up"; if (t > 1.6) EndScene(); }
                    break;
                case "roll": Roll(p, t, dt); break;
                case "petal":
                    if (SceneStep == 0) { Dog.Dir = 1; Dog.Act = Dog.HopY > 1 ? "paws1" : "stand"; Dog.HopY = Math.Max(0, 7 * Math.Sin(t % 1.4 / .6 * Math.PI)) * (t % 1.4 < .6 ? 1 : 0); if (Dog.HopY > 0) Dog.X = M.Clamp(Dog.X + 11 * dt, 0, W - 14); if (t > 5.4) Next(); }
                    else if (SceneStep == 1) { Dog.HopY = 0; Dog.Act = "sit"; DogPetal = t > 1; if (t > 1.2) Dog.Act = "front"; if (t > 3) { p.Dir = Dog.X > p.X ? 1 : -1; } if (t > 11) { DogPetal = false; Next(); } }
                    else { Dog.Act = (int)(t * 10) % 2 == 0 ? "shake1" : "shake2"; if (t > 1) EndScene(); }
                    break;
                case "gat": Gat(p, t, dt); break;
                case "cat": Snub(p, t, dt); break;
                case "baguette": Bread(p, t, dt); break;
                case "slide": SlideAndLook(p, t, dt); break;
                case "gust": Gust(p, t, dt); break;
                case "candles": BlowOut(p, t, dt); break;
                case "dango": Dango(p, t, dt); break;
                default: EndScene(); break;
            }
        }

        void Roll(Person p, double t, double dt)
        {
            double top = 366, end = 440;
            if (Place.Bumps.Count > 0) { top = (Place.Bumps[0][0] + Place.Bumps[0][1]) / 2; end = Place.Bumps[0][1] + 8; }
            if (SceneStep == 0) { bool a = Step(p, top, 30, dt), b = Trot(top - 14, 34, dt); if (b) Dog.Act = "sit"; if (a && b) Next(); }
            else if (SceneStep == 1) { p.Dir = Dog.Dir = 1; p.Stance = "arms_up"; Dog.Act = "wag"; if (t > 1.2) Next(); }
            else if (SceneStep == 2)
            {
                double u = Math.Min(1, t / 2.6), go = u * u * (3 - 2 * u);
                p.X = top + (end - top) * go;
                Dog.X = top - 14 + (end - top - 2) * Math.Min(1, go * 1.02);
                p.Stance = "crouch";
                Dog.Act = "nap";
                p.Turn = Dog.Turn = (int)(go * 11) % 4;
                if (Random.NextDouble() < dt * 16) Spray(p.X + 4, FloorAt(p.X + 4), 2, 1.5, SnowBit, 9);
                if (u >= 1) { p.Turn = Dog.Turn = 0; Next(); }
            }
            else
            {
                p.Stance = t < 1 ? "flop" : t < 2.6 ? "arms_up" : "stand";
                Dog.Act = t < 1 ? "nap" : t < 2.4 ? (int)(t * 10) % 2 == 0 ? "shake1" : "shake2" : "wag";
                if (t > 1 && t < 2.2 && Random.NextDouble() < dt * 14) { Spray(Dog.X + 5, FloorAt(Dog.X + 5) - 4, 2, 1.6, SnowBit, 7); Spray(p.X + 4, FloorAt(p.X + 4) - 9, 2, 1.4, SnowBit, 7); }
                if (t > 5) EndScene();
            }
        }

        void Gat(Person p, double t, double dt)
        {
            int side = p.X > Dog.X ? -1 : 1;
            if (SceneStep == 0)
            {
                p.Dir = -side;
                if (p.Gat || t > 1) { if (!p.Gat) Spray(p.X + 4, FloorAt(p.X + 4) - 14, 12, 1.2, 0xe8e4f0, 9); p.Gat = true; gatUntil = Seconds + 260; Next(); }
            }
            else if (SceneStep == 1) { if (t > .8) p.Stance = "stand_front"; if (Math.Abs(Dog.X - p.X) < 21 ? Trot(M.Clamp(p.X + side * 24, 0, W - 14), 18, dt) : true) { Dog.Dir = -side; Next(); } }
            else if (SceneStep == 2) { p.Stance = "stand_front"; Dog.Dir = -side; Dog.Act = t % 2 < 1.1 ? "tilt" : "front"; DogMark = t > .6 && t < 4.2 ? "?" : ""; if (t > 5) { DogMark = ""; Next(); } }
            else if (SceneStep == 3) { p.Dir = side; p.Stance = "stand"; if (Trot(p.X + (side > 0 ? 9 : -13), 9, dt)) { Dog.Dir = -side; Dog.Act = (int)(t * 5) % 2 == 0 ? "stand" : "bow"; if (t > 3.6) Next(); } }
            else { p.Stance = t < 3 ? "crouch" : "stand"; Dog.Act = (int)(t * 8) % 2 == 0 ? "wag" : "sit"; Dog.HopY = t < 2 ? Math.Abs(Math.Sin(t * 7)) * 3 : 0; DogMark = t < 3.4 ? "heart" : ""; if (t > 5) EndScene(); }
        }

        void Snub(Person p, double t, double dt)
        {
            Cat c = sceneCat;
            if (c == null || c.State > CatDoing.Walk || !Cats.Contains(c)) { EndScene(); return; }
            c.Wait = 12;
            int side = Dog.X < c.X ? -1 : 1;
            if (SceneStep == 0 || SceneStep == 2)
            {
                if (SceneStep == 2 && c.State == CatDoing.Walk) return;
                if (Trot(c.X + (side < 0 ? -15 : 9), 42, dt)) { Dog.Dir = -side; Next(); }
            }
            else if (SceneStep == 1 || SceneStep == 3)
            {
                Dog.Dir = -side;
                Dog.Act = (int)(t * 4) % 2 == 0 ? "bow" : "stand";
                Dog.HopY = t % 1.2 < .4 ? 3 : 0;
                c.Dir = -side;
                if (t < 2.6) return;
                Dog.HopY = 0;
                Dog.Act = "sit";
                if (SceneStep == 1) { double away = c.X - side * 26; Stroll(c, away < 20 || away > W - 40 ? c.X : away, 16); }
                Next();
            }
            else
            {
                Dog.Act = t < 1.5 ? "tilt" : "sit";
                double seat = Dog.X + (side < 0 ? -10 : 14);
                if (Step(p, M.Clamp(seat, 0, W - 12), 24, dt)) { p.Dir = Dog.Dir; p.Stance = "sit"; if (sceneRest == 0) sceneRest = SceneTime; if (SceneTime - sceneRest > 12) { sceneRest = 0; EndScene(); } }
                else sceneRest = 0;
            }
        }
        double sceneRest;

        void Bread(Person p, double t, double dt)
        {
            if (SceneStep == 0) { Baguette = 1; BaguetteSize = 9; p.Stance = t % 2 < .8 ? "sip" : "stand"; Dog.Act = "sit"; Dog.Dir = p.X > Dog.X ? 1 : -1; if (t > 4) { p.Dir = Dog.Dir; Next(); } }
            else if (SceneStep == 1) { p.Stance = "stand"; if (Trot(p.X + (p.X > Dog.X ? -9 : 7), 20, dt)) { Baguette = 2; Next(); runX = Dog.X < 240 ? Dog.X + 110 : Dog.X - 110; } }
            else if (SceneStep < 5)
            {
                if (SceneStep == 2 && t < .7) { p.Stance = "stand_front"; Trot(runX, 62, dt); return; }
                bool there = Trot(runX, 62, dt);
                Step(p, Dog.X, 40, dt);
                if (there) { Next(); runX = M.Clamp(runX + (SceneStep % 2 == 1 ? -1 : 1) * Math.Sign(runX - 240) * 130, 20, W - 40); }
            }
            else if (SceneStep == 5) { Dog.Act = (int)(t * 5) % 2 == 0 ? "sit" : "bow"; BaguetteSize = Math.Max(3, 9 - (int)t); if (Step(p, Dog.X + (p.X > Dog.X ? 14 : -11), 34, dt)) { p.Stance = "crouch"; p.Dir = Dog.X > p.X ? 1 : -1; if (t > 6.5) Next(); } }
            else { Baguette = 0; Dog.Act = "wag"; DogMark = "heart"; p.Stance = "crouch"; if (t > 2.6) EndScene(); }
        }
        double runX;

        void SlideAndLook(Person p, double t, double dt)
        {
            double low = Place.Ice - Place.Floor;
            if (SceneStep == 0)
            {
                Drift(p, low, dt); Drift(Dog, low - 1, dt);
                double far = p.X < 250 ? 1 : -1;
                bool a = Step(p, p.X + far * 20, 46, dt), b = Trot(p.X - far * 26, 58, dt);
                if (t > 1.5) { p.Slide = far * 100; Next(); }
            }
            else if (SceneStep == 1)
            {
                p.Stance = t < .35 ? "arms_up" : "flop";
                Glide(p, ref p.X, dt);
                Drift(p, low, dt); Drift(Dog, low - 1, dt);
                if (t < 1.1) { Trot(p.X, 66, dt); Dog.Slide = Dog.Dir * 84; }
                else { Glide(Dog, ref Dog.X, dt); Dog.Act = "sit"; Dog.Dir = Sliding(Dog) && (int)(t * 6) % 2 == 0 ? -1 : 1; }
                if (t > 1.2 && !Sliding(p) && !Sliding(Dog)) { p.Slide = Dog.Slide = 0; Next(); }
            }
            else if (SceneStep == 2) { p.Stance = t < 1.4 ? "sit_front" : "arms_up"; Dog.Act = t < 1.4 ? "front" : "wag"; if (t > 2.8) Next(); }
            else if (SceneStep == 3) { auroraGoal = 1; p.Stance = "sit"; if (Trot(M.Clamp(p.X + (Dog.X < p.X ? -12 : 11), 0, W - 14), 16, dt)) { Dog.Dir = p.Dir; Dog.Act = "sit"; if (t > 17) EndScene(); } }
        }
    }
}
