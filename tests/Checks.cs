using System;
using System.Collections.Generic;
using System.IO;
using Meanwhile.Core;

/// Runs the items of the checklist that need no real desktop.
static class Checks
{
    static int failed;
    static void Expect(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; }

    static Village Make(Library lib, string id, Settings s, DateTime at, int seed)
    {
        var v = new Village(lib.LoadPlace(id), lib, s, new Random(seed)) { Now = at, DaysUsed = 60 };
        v.Populate();
        return v;
    }

    static int Main(string[] args)
    {
        var plat = new TestPlatform();
        var lib = new Library("data", plat);
        if (args.Length > 0 && args[0] == "month") MonthLong(lib);
        if (args.Length == 0 || args[0] != "fast") ActivityRatio(lib);
        SaveAndLoad(lib);
        ThreeDays(lib);
        Melting(lib);
        FirstDays(lib);
        Throwing(lib);
        Waking(lib);
        Choosing(lib);
        ClockHands();
        Fishing(lib);
        DogStays(lib);
        DogKeepsStep(lib);
        Guests(lib);
        CalmChase(lib);
        Rides(lib);
        ScenesPlay(lib);
        CatsLand(lib);
        Travels(lib);
        ToysWork(lib);
        RunsAfterTram(lib);
        DogsHouse(lib);
        LooksUp(lib);
        HatsOnIce(lib);
        LandsLate(lib);
        Birthdays(lib);
        RareThings(lib);
        SnowOnTheBoard();
        CatsAreMet(lib);
        TrialsRun(lib);
        NewPlace(plat);
        Broken(plat);
        Expect(plat.Lines.Count == 0, "no unexpected log lines " + string.Join(" | ", plat.Lines));
        Console.WriteLine(failed == 0 ? "ALL OK" : failed + " FAILED");
        return failed;
    }

    static void MonthLong(Library lib)
    {
        var set = new Settings();
        var start = new DateTime(2026, 12, 24, 14, 0, 0);
        Village v = Make(lib, "forest", set, start, 7);
        var rnd = new Random(9);
        var painter = new Painter(lib, new Random(1));
        int clash = 0, over = 0, stuck = 0, bad = 0, nightOut = 0, dayIn = 0, close = 0, samples = 0, maxBalls = 0, maxMen = 0;
        double shortest = 1e9;
        const double dt = .5;
        string[] acts = { "watch", "make", "rest", "away" };
        DateTime now = start;
        var kinds = new Dictionary<string, int>();
        var starts = new Dictionary<string, int>();
        for (long i = 0; i < 30L * 86400 * 2; i++)
        {
            now = now.AddSeconds(dt);
            v.Update(dt, now);
            if (i % 3600 == 0) v.Activity = acts[rnd.Next(4)];
            if (i % 172800 == 0 && i > 0) v.NewDay(false);
            if (i % 43200 == 7200 && now.Hour >= 9)
            {
                double x = 290 + rnd.Next(90);
                Ball body = v.Snow.Add(x, 260, 7 + rnd.NextDouble() * 4), head = v.Snow.Add(x, 240, 4.5);
                head.On = body;
                v.Snow.Add(rnd.Next(480), 200, 3);
            }
            if (v.WalkingCount > Village.MaxWalking) over++;
            maxBalls = Math.Max(maxBalls, v.Snow.Balls.Count);
            for (int a = 0; a < v.People.Count; a++)
            {
                Person p = v.People[a];
                if (double.IsNaN(p.X) || p.X < -1 || p.X > 480) bad++;
                if (p.State == Doing.Walking && p.Time > 60) stuck++;
                if (p.State == Doing.Idle && p.Time > 120) stuck++;
                if (p.State == Doing.Acting && p.Time > p.Length + 5) stuck++;
                if (p.State == Doing.Acting && p.Time == 0) { int k; starts.TryGetValue(p.Action.Id, out k); starts[p.Action.Id] = k + 1; }
                if (p.Slot == null || p.Slot.Def.Spread > 0) continue;
                for (int b = a + 1; b < v.People.Count; b++) if (v.People[b].Slot == p.Slot) clash++;
            }
            if (i % 120 != 0) continue;
            double h = now.TimeOfDay.TotalHours;
            if (h > .6 && h < 5.9 && !v.Everybody(Doing.Inside)) nightOut++;
            if (h > 7.7 && h < 23.9 && v.People.Exists(delegate(Person p) { return p.State == Doing.Inside; })) dayIn++;
            foreach (double s in v.Snow.H) if (double.IsNaN(s) || s < 0 || s > 40) bad++;
            maxMen = Math.Max(maxMen, v.Snow.SnowmanCount);
            foreach (Person p in v.People)
                if (p.State == Doing.Acting) { samples++; int n; kinds.TryGetValue(p.Action.Id, out n); kinds[p.Action.Id] = n + 1; }
            if (i % 86400 == 0) painter.Paint(v, .06);
            for (int a = 0; a < v.People.Count; a++) for (int b = a + 1; b < v.People.Count; b++)
                if (v.People[a].State == Doing.Acting && v.People[b].State == Doing.Acting) { double d = Math.Abs(v.People[a].X - v.People[b].X); shortest = Math.Min(shortest, d); if (d < 7) close++; }
        }
        Expect(clash == 0 && over == 0 && stuck == 0 && bad == 0, "30 days: slot clashes " + clash + ", over two walking " + over + ", stuck " + stuck + ", bad numbers " + bad);
        Expect(nightOut == 0 && dayIn == 0, "all inside after bedtime, all outside in the morning (" + nightOut + ", " + dayIn + ")");
        Expect(close < samples / 200, "people standing in each other: " + close + " of " + samples);
        var names = new List<string>();
        foreach (var k in kinds) names.Add(k.Key + " " + (100 * k.Value / samples) + "%");
        Expect(kinds.Count >= 13, "actions seen " + kinds.Count + ": " + string.Join(", ", names));
        var often = new List<string>();
        foreach (var k in starts) often.Add(k.Key + " " + (k.Value / 30.0).ToString("0.0"));
        Console.WriteLine("      starts per day: " + string.Join(", ", often) + "; snow " + v.Snow.Average(334, 384).ToString("0.0"));
        int bare = 0;
        foreach (Ball b in v.Snow.Balls) if (v.Snow.IsHead(b) && b.Scarf < 0) bare++;
        Expect(maxBalls < 60, "most balls " + maxBalls + ", most snowmen " + maxMen + ", without scarf " + bare);
    }

    static void ActivityRatio(Library lib)
    {
        foreach (string act in new[] { "make", "watch", "rest" })
        {
            var share = new Dictionary<string, double>();
            foreach (string mood in new[] { "away", act })
            {
                Village v = Make(lib, "forest", new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 10, 0, 0), 3);
                v.Activity = mood;
                int hit = 0, all = 0;
                for (int i = 0; i < 86400 * 3; i++)
                {
                    v.Update(1, v.Now.AddSeconds(1));
                    foreach (Person p in v.People) if (p.State == Doing.Acting) { all++; if (p.Action.Group == act) hit++; }
                }
                share[mood] = 100.0 * hit / all;
            }
            Expect(share[act] > share["away"] * 1.25, act + ": " + share["away"].ToString("0") + "% -> " + share[act].ToString("0") + "%");
        }
    }

    static void SaveAndLoad(Library lib)
    {
        var at = new DateTime(2026, 12, 28, 15, 0, 0);
        Village v = Make(lib, "forest", new Settings(), at, 4);
        double drop = v.FloorAt(300);
        v.Press(300, drop + 2);
        Expect(v.Snow.Held != null, "snow can be grabbed");
        for (int i = 0; i < 900; i++) { v.Snow.PointerX = 330 + 45 * Math.Sin(i * .05); v.Snow.PointerY = 300; v.Update(1 / 30.0, v.Now.AddSeconds(1 / 30.0)); }
        Ball body = v.Snow.Held;
        v.Snow.Release(0, 0);
        Ball head = v.Snow.Add(body.X, body.Y - body.R - 9, 5);
        for (int i = 0; i < 9000 && head.Scarf < 0; i++) v.Update(1 / 30.0, v.Now.AddSeconds(1 / 30.0));
        Expect(body.R > 5 && head.On == body && head.Scarf >= 0, "rolled ball " + body.R.ToString("0.0") + ", became a snowman with scarf " + head.Scarf);
        for (int i = 0; i < 300; i++) v.Update(1 / 30.0, v.Now.AddSeconds(1 / 30.0));
        string text = Json.Write(v.Save());
        Village w = new Village(lib.LoadPlace("forest"), lib, new Settings(), new Random(8)) { Now = v.Now };
        w.Load(new Node(Json.Parse(text)));
        w.Populate();
        bool same = w.Snow.Balls.Count == v.Snow.Balls.FindAll(delegate(Ball b) { return !b.Tiny; }).Count && w.DaysUsed == v.DaysUsed;
        Ball h2 = w.Snow.Balls.Find(delegate(Ball b) { return w.Snow.IsHead(b); });
        double diff = 0;
        for (int x = 0; x < 480; x++) diff = Math.Max(diff, Math.Abs(w.Snow.H[x] - v.Snow.H[x]));
        Expect(same && h2 != null && h2.Scarf == head.Scarf && Math.Abs(h2.X - head.X) < .1 && diff < .01, "snowman, scarf and snow survive a restart");
        v.Press(h2.X, h2.Y);
        Expect(v.Snow.Held == head && head.Scarf < 0 && v.Snow.SpareScarves.Count == 1, "taking the head off keeps the scarf for later");
        v.Snow.Release(0, 0);
        v.Update(.1, v.Now);
        v.Press(head.X, head.Y);
        Expect(head.Dead, "double click breaks a ball");
    }

    static void ThreeDays(Library lib)
    {
        Village v = Make(lib, "forest", new Settings(), new DateTime(2026, 12, 28, 15, 0, 0), 4);
        for (int x = 0; x < 480; x++) v.Snow.H[x] = Math.Min(v.Snow.Cap[x], 2);
        v.Snow.Touch();
        double before = v.Snow.Average(340, 380);
        v.Skip(8 * 3600);
        double night = v.Snow.Average(340, 380);
        v.Skip(64 * 3600);
        double three = v.Snow.Average(340, 380);
        Expect(night - before > 1.5 && night < 6 && three > 7.5 && three < 12, "snow depth " + before.ToString("0.0") + " -> one night " + night.ToString("0.0") + " -> three days " + three.ToString("0.0"));
        double inside = v.Snow.Average(74, 110);
        Expect(inside < 3, "doors and windows stay free: " + inside.ToString("0.0"));
    }

    static void Melting(Library lib)
    {
        Village v = Make(lib, "forest", new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 9, 0, 0), 4);
        for (int i = 0; i < 7; i++) { Ball b = v.Snow.Add(285 + i * 15, 280, 7), h = v.Snow.Add(285 + i * 15, 268, 4.5); h.On = b; h.Age = 100; }
        for (int i = 0; i < 1200; i++) v.Update(1, v.Now.AddSeconds(1));
        int used = v.Snow.NextScarf;
        for (int i = 0; i < 90000; i++) v.Update(1, v.Now.AddSeconds(1));
        Expect(used == 7 && v.Snow.SnowmanCount == 6 && v.Snow.SpareScarves.Count == 1, "seventh snowman: " + v.Snow.SnowmanCount + " remain, spare scarves " + v.Snow.SpareScarves.Count);
        Ball b2 = v.Snow.Add(330, 280, 7), h2 = v.Snow.Add(330, 268, 4.5);
        h2.On = b2; h2.Age = 100;
        for (int i = 0; i < 600; i++) v.Update(1, v.Now.AddSeconds(1));
        Expect(h2.Scarf == 0 && v.Snow.NextScarf == 7, "the old scarf goes to the next snowman");
    }

    static void FirstDays(Library lib)
    {
        var v = new Village(lib.LoadPlace("forest"), lib, new Settings(), new Random(1)) { Now = new DateTime(2026, 12, 24, 15, 0, 0) };
        v.NewDay(true);
        v.Populate();
        var counts = new List<int>();
        for (int d = 1; d <= 50; d++)
        {
            counts.Add(v.People.Count);
            v.NewDay(false);
            v.RefreshPeople();
        }
        Expect(counts[0] == 1 && counts[5] == 1 && counts[6] == 2 && counts[19] == 3 && counts[34] == 4 && counts[49] == 5, "people arrive on days 1, 7, 20, 35, 50");
        var w = new Village(lib.LoadPlace("forest"), lib, new Settings { PreviewEveryone = true }, new Random(1)) { Now = v.Now };
        w.Populate();
        int all = w.People.Count;
        w.Settings.PreviewEveryone = false;
        w.RefreshPeople();
        Expect(all == 5 && w.People.Count == 1, "preview guests come and go");
    }

    static void Throwing(Library lib)
    {
        foreach (string id in lib.PlaceIds)
        {
            Village v = Make(lib, id, new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 11);
            var rnd = new Random(5);
            int bad = 0, late = 0, landed = 0, wet = 0, bare = 0, dogs = 0;
            var since = new Dictionary<Person, double>();
            double dogSince = 0;
            for (int i = 0; i < 30 * 3600; i++)
            {
                if (i % 150 == 0)
                {
                    bool dog = rnd.Next(4) == 0 && v.Dog != null;
                    var out_ = v.People.FindAll(delegate(Person p) { return !p.Passer && p.State < Doing.Held && p.X > 5 && p.X < 470; });
                    if (out_.Count > 0 || dog)
                    {
                        Person t = out_.Count > 0 ? out_[rnd.Next(out_.Count)] : null;
                        if (dog) v.Press(v.Dog.X + 5, v.Dog.FeetY(v) - 3); else v.Press(t.X + 4, t.BaseY(v) - 5);
                        double x = rnd.Next(480), y = rnd.Next(4) == 0 ? 316 : 180 + rnd.Next(110);
                        for (int k = 0; k < 20; k++) { v.Drag(x, y); v.Update(1 / 30.0, v.Now.AddSeconds(1 / 30.0)); }
                        v.Release((rnd.NextDouble() - .5) * 9, (rnd.NextDouble() - .7) * 7);
                    }
                }
                v.Update(1 / 30.0, v.Now.AddSeconds(1 / 30.0));
                foreach (Person p in v.People)
                {
                    if (double.IsNaN(p.X) || double.IsNaN(p.Hx) || !p.OnBoard && p.State != Doing.Riding && (p.X < -20 || p.X > 560)) { if (bad++ < 3) Console.WriteLine("  " + p.Def.Id + " " + p.State + " " + p.X); }
                    bool busy = p.State >= Doing.Held && p.State <= Doing.Swimming;
                    if (p.State == Doing.Flopped && p.Time < .034) landed++;
                    if (p.State == Doing.Swimming && p.Time < .034) wet++;
                    if (p.LosesHat && p.State == Doing.Flying && p.Time < .034) bare++;
                    double at;
                    if (!busy) since[p] = v.Seconds;
                    else if (since.TryGetValue(p, out at) && v.Seconds - at > 22) late++;
                }
                if (v.Dog == null) continue;
                if (v.Dog.State == DogDoing.Flying && v.Dog.Time < .034) dogs++;
                if (double.IsNaN(v.Dog.X) || v.Dog.State != DogDoing.Aboard && v.Dog.State != DogDoing.Riding && (v.Dog.X < -90 || v.Dog.X > 560)) { if (bad++ < 3) Console.WriteLine("  dog " + v.Dog.State + " " + v.Dog.X); }
                if (v.Dog.State < DogDoing.Held || v.Dog.State >= DogDoing.Aboard) dogSince = v.Seconds; else if (v.Seconds - dogSince > 22) late++;
            }
            Expect(bad == 0 && late == 0 && landed > 50 && !v.Holding, id + ": " + landed + " falls, " + wet + " into water, hat lost " + bare + ", dog thrown " + dogs + ", bad " + bad + ", never got up " + late);
        }
    }

    static void Run(Village v, double seconds) { for (double t = 0; t < seconds; t += 1 / 15.0) v.Update(1 / 15.0, v.Now.AddSeconds(1 / 15.0)); }

    static void Waking(Library lib)
    {
        Village v = Make(lib, "forest", new Settings(), new DateTime(2026, 12, 28, 11, 0, 0), 3);
        v.StartMorning();
        bool all = v.Everybody(Doing.Inside);
        Run(v, 8);
        int first = v.People.FindAll(delegate(Person p) { return p.State != Doing.Inside; }).Count;
        Run(v, 80);
        Expect(all && first >= 1 && first < 5 && !v.People.Exists(delegate(Person p) { return p.State == Doing.Inside; }), "first look of the day: inside, then one by one (" + first + " after 8 s), then all out");
        v = Make(lib, "forest", new Settings(), new DateTime(2026, 12, 28, 3, 0, 0), 3);
        v.StartMorning();
        Run(v, 60);
        bool still = v.Everybody(Doing.Inside);
        v.Press(90, 285);
        v.Release(0, 0);
        Run(v, 15);
        int visitors = v.People.FindAll(delegate(Person p) { return p.State != Doing.Inside; }).Count;
        bool dog = v.Dog.State != DogDoing.Inside;
        Run(v, 150);
        Expect(still && visitors == 1 && dog && v.Everybody(Doing.Inside) && v.Dog.State == DogDoing.Inside, "a knock at 3 am brings out only the owner and the dog, then they go back");
        var set = new Settings { SleepAt = 23 * 60 + 17, WakeAt = 8 * 60 + 41 };
        v = Make(lib, "forest", set, new DateTime(2026, 12, 28, 23, 18, 0), 3);
        bool early = v.Everybody(Doing.Inside);
        v = Make(lib, "forest", set, new DateTime(2026, 12, 28, 8, 40, 0), 3);
        bool asleep = v.Everybody(Doing.Inside);
        v = Make(lib, "forest", set, new DateTime(2026, 12, 28, 9, 12, 0), 3);
        Expect(early && asleep && !v.People.Exists(delegate(Person p) { return p.State == Doing.Inside; }), "bedtime 23:17 and waking time 8:41 are followed to the minute");
    }

    static void Choosing(Library lib)
    {
        Village v = Make(lib, "forest", new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 6);
        v.Activity = "make";
        Run(v, 600);
        int before = v.People.FindAll(delegate(Person p) { return p.State == Doing.Acting && p.Action.Group == "rest"; }).Count;
        v.Activity = "rest";
        v.Nudge(true);
        var changed = new HashSet<Person>();
        for (int i = 0; i < 6 * 15; i++) { Run(v, 1 / 15.0); foreach (Person p in v.People) if (p.State != Doing.Acting) changed.Add(p); }
        Run(v, 40);
        int after = v.People.FindAll(delegate(Person p) { return p.State == Doing.Acting && p.Action.Group == "rest"; }).Count;
        Expect(changed.Count + before >= 5 && after > before, "choosing rest by hand: " + changed.Count + " of 5 stop within 6 s, resting " + before + " -> " + after);
    }

    static void ClockHands()
    {
        var set = new Settings();
        var b = new Board(set) { Changed = delegate { } };
        var rows = new List<BoardRow>();
        for (int i = 0; i < 4; i++) rows.Add(new BoardRow { Icon = "place", Text = "X", Click = delegate { b.Show("sleep"); } });
        b.Pages["main"] = rows;
        b.Toggle(286, 300);
        b.Show("sleep");
        double cx = 0, cy = 0;
        // the dial sits in the middle of the right panel
        int bottom = 273, sub = 250 + 57;
        cx = sub + 33; cy = bottom - 90 + 27;
        Func<double, double[]> at = delegate(double minute) { double a = minute / 60 * 2 * Math.PI; return new[] { cx + Math.Sin(a) * 18, cy - Math.Cos(a) * 18 }; };
        double[] p = at(30);
        b.Press(p[0], p[1]);
        for (int m = 30; m <= 60 + 47; m++) { p = at(m); b.Drag(p[0], p[1]); }
        b.Release();
        int forward = set.SleepAt;
        p = at(47);
        b.Press(p[0], p[1]);
        for (int m = 47; m >= -60 - 12; m--) { p = at(m); b.Drag(p[0], p[1]); }
        b.Release();
        Expect(forward == 107 && set.SleepAt == 1440 + 107 - 119, "the long hand sets single minutes and carries the hour: 01:47, then " + set.SleepAt / 60 + ":" + (set.SleepAt % 60).ToString("00"));
        b.Press(sub + 20, bottom - 37 + 22 + 4);
        bool off = set.SleepAt < 0;
        b.Press(sub + 20, bottom - 37 + 22 + 4);
        Expect(off && set.SleepAt == 1428, "no sleep can be switched on and off again");
    }

    static void RunsAfterTram(Library lib)
    {
        Village v = Make(lib, "hongkong", new Settings { PreviewTime = "night" }, new DateTime(2026, 12, 28, 21, 0, 0), 8);
        int runs = 0, back = 0, lost = 0;
        for (int n = 0; n < 40; n++)
        {
            for (int i = 0; i < 100 && v.Scene != ""; i++) Run(v, 1);
            v.Trials().Find(delegate(Trial q) { return q.Name == "RUN AFTER IT"; }).Run();
            Run(v, 1.5);
            if (v.Scene != "chase") { Run(v, 40); continue; }
            runs++;
            bool off = false, left = false;
            for (int i = 0; i < 140 && v.Scene == "chase"; i++) { Run(v, .7); bool it = v.Dog.State == DogDoing.Scene, he = v.Dog.Owner.State == Doing.Scene; if (it && v.Dog.X > 480 || he && v.Dog.Owner.X > 480) off = true; if (off && (it && v.Dog.X < 100 || he && v.Dog.Owner.X < 100)) left = true; }
            if (off && left) back++; else if (v.Dog.Owner.State == Doing.Riding) runs--;
            if (v.Scene == "chase" || v.Dog.X < 0 || v.Dog.X > 466 || v.Dog.Owner.X < 0 || v.Dog.Owner.X > 470) lost++;
            Run(v, 30);
        }
        Expect(runs > 10 && back == runs && lost == 0, "hongkong: ran after the tram " + runs + " times, off the right edge and in from the left " + back + ", lost " + lost);
    }

    static void DogsHouse(Library lib)
    {
        Village v = Make(lib, "forest", new Settings(), new DateTime(2026, 12, 28, 23, 0, 0), 5);
        int day = 0, visits = 0; bool was = false;
        for (int i = 0; i < 4 * 3600 * 5; i++)
        {
            v.Update(.2, v.Now.AddSeconds(.2));
            bool now = v.Dog.State == DogDoing.Inside && v.Dog.Owner.State != Doing.Inside;
            if (now) day++;
            if (now && !was) visits++;
            was = now;
        }
        bool sleeps = v.Dog.State == DogDoing.Inside && Math.Abs(v.Dog.X - v.DogDoorX) < 1 && v.Everybody(Doing.Inside), there = v.DogAt(v.DogDoorX + 6, v.KennelFloor - 3);
        v.Press(v.DogDoorX + 6, v.KennelFloor - 3);
        bool holds = v.Holding;
        v.Release(0, 0);
        Expect(sleeps && there && holds, "the dog sleeps in its own house and can be patted there; earlier visits " + visits + ", " + day / 5 + " s");
        v = Make(lib, "holland", new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 5);
        double worst = 0; int greets = 0;
        for (int n = 0; n < 80; n++)
        {
            Run(v, 5);
            if (v.Dog.State > DogDoing.Nap) continue;
            v.Press(v.Dog.X + 5, v.Dog.FeetY(v) - 3);
            double[] m = v.Place.Mills[v.Place.Mills.Count - 1];
            for (int k = 0; k < 25; k++) { v.Drag(m[0] + 40, m[1] - 6); Run(v, .033); }
            v.Release(-3, -1);
            for (int k = 0; k < 150; k++) { Run(v, .1); worst = Math.Max(worst, v.Dog.MillTime); if (v.Dog.Greet > 2) { greets++; break; } }
        }
        Expect(worst == 0 && greets > 20, "holland: the sails never take the dog, it ran back happily " + greets + " times");
    }

    /// A short look at the village on each of a few days.
    static void RareThings(Library lib)
    {
        foreach (int minutes in new[] { 4, 8, 15 })
        {
            int two = 0, runs = 300;
            for (int n = 0; n < runs; n++)
            {
                var set = new Settings { PreviewTime = "day" };
                Village v = Make(lib, "forest", set, new DateTime(2026, 12, 28, 13, 0, 0), n);
                for (int day = 1; day <= 2; day++)
                {
                    set.Days = day;
                    for (int s = 0; s < minutes * 60; s++) v.LuckForTest(1);
                }
                if (set.Found) two++;
            }
            Console.WriteLine("     " + minutes + " minutes a day by daylight: " + two * 100 / runs + "% saw something within two days");
            if (minutes == 8) Expect(two > runs * .85, "forest: most people see something rare within two days");
        }
        double seconds = 0;
        int seen = 0;
        var later = new Settings { PreviewTime = "day", Found = true, Days = 9 };
        Village w = Make(lib, "forest", later, new DateTime(2026, 12, 28, 13, 0, 0), 3);
        for (; seen < 400; seconds++) { double q = later.Quiet; w.LuckForTest(1); if (later.Quiet < q) seen++; }
        double mean = seconds / seen / 60;
        Expect(mean > 8 && mean < 20, "forest: later on something rare about every " + mean.ToString("0") + " minutes in sight");
        var away = new Settings { Found = false, Days = 5 };
        Village z = Make(lib, "forest", away, new DateTime(2026, 12, 28, 13, 0, 0), 3);
        z.Watched = false;
        for (int s = 0; s < 9000; s++) z.LuckForTest(1);
        Expect(away.Quiet == 0 && !away.Found, "forest: nothing rare is spent while nobody looks");
    }

    static void Birthdays(Library lib)
    {
        Func<string, DateTime, int, Village> on = delegate(string place, DateTime at, int seed) { Village q = Make(lib, place, new Settings { BirthMonth = 2, BirthDay = 14, SleepAt = -1 }, at, seed); q.Visible = true; return q; };
        var bad = new List<string>();
        foreach (string id in lib.PlaceIds)
        {
            Village v = on(id, new DateTime(2027, 2, 14, 20, 30, 0), 4);
            Run(v, 5);
            if (!v.Party || !v.Cake || !v.Candles) { bad.Add(id + " no cake"); continue; }
            foreach (Thing t in v.Things) if (t.Def.Sprite != null && t.Def.Layer == "front" && t.X + t.Def.Sprite.X < v.Place.Cake + 9 && t.X + t.Def.Sprite.X + t.Def.Sprite.Image.W > v.Place.Cake && t.Y == 0 && t.Def.Sprite.Image.W < 60) bad.Add(id + " hidden by " + t.Def.Id);
            v.Press(v.Place.Cake + 4, v.FloorAt(v.Place.Cake + 4) - 8);
            v.Release(0, 0);
            Run(v, .5);
            if (v.Candles || !v.Cake) bad.Add(id + " still lit");
            if (!on(id, new DateTime(2027, 2, 14, 0, 0, 0), 4).Candles) bad.Add(id + " no cake at midnight");
            if (on(id, new DateTime(2027, 2, 13, 23, 59, 59), 4).Party) bad.Add(id + " a day early");
            if (!on(id, new DateTime(2027, 2, 15, 10, 0, 0), 4).HatLeft || on(id, new DateTime(2027, 2, 16, 10, 0, 0), 4).HatLeft) bad.Add(id + " hat");
        }
        Expect(bad.Count == 0, "birthday: cake, candles and the hat of the next day in " + lib.PlaceIds.Count + " places" + (bad.Count > 0 ? ": " + string.Join(", ", bad.ToArray()) : ""));
        Village night = Make(lib, "forest", new Settings { BirthMonth = 2, BirthDay = 14, SleepAt = 1380, PreviewEveryone = true }, new DateTime(2027, 2, 13, 23, 50, 0), 3);
        night.Visible = true;
        bool slept = night.Everybody(Doing.Inside);
        Run(night, 1200);
        int up = night.People.FindAll(delegate(Person p) { return p.State != Doing.Inside; }).Count;
        bool lit = night.Candles;
        night.BlowCandles();
        Run(night, 2400);
        Expect(slept && up == night.People.Count && lit && night.Everybody(Doing.Inside), "birthday: everybody gets up at midnight and goes back to bed after the candles, " + up + " of " + night.People.Count);
        int blown = 0, before = 0;
        for (int s = 0; s < 6; s++)
        {
            Village v = on(s % 2 == 0 ? "forest" : "paris", new DateTime(2027, 2, 14, 21, 30, 0), s);
            for (int i = 0; i < 1750 * 5; i++) { v.Update(.2, v.Now.AddSeconds(.2)); }
            if (!v.Candles) before++;
            for (int i = 0; i < 1800 * 5; i++) { v.Update(.2, v.Now.AddSeconds(.2)); }
            if (!v.Candles) blown++;
        }
        Expect(before == 0 && blown == 6, "birthday: the candles nobody touched are blown out after ten, " + blown + " of 6");
        var leap = new Settings { BirthMonth = 2, BirthDay = 29 };
        Expect(Make(lib, "forest", leap, new DateTime(2027, 2, 28, 20, 0, 0), 1).Party && !Make(lib, "forest", leap, new DateTime(2028, 2, 28, 20, 0, 0), 1).Party && Make(lib, "forest", leap, new DateTime(2028, 3, 1, 2, 0, 0), 1).Party, "birthday: the 29th of February is kept on the 28th in other years, and lasts until five in the morning");
        Village paris = Make(lib, "paris", new Settings(), new DateTime(2027, 2, 14, 20, 30, 0), 2);
        paris.Visible = true;
        Run(paris, 3);
        Expect(paris.CoupleTime >= 0 && paris.Kneels, "paris: he asks on the evening of the 14th of February");
    }

    static void SnowOnTheBoard()
    {
        var set = new Settings();
        int saves = 0, trips = 0;
        var b = new Board(set) { Changed = delegate { saves++; } };
        b.Pages["main"] = new List<BoardRow> { new BoardRow { Icon = "place", Text = "X", Click = delegate { } } };
        var rows = new List<BoardRow>();
        for (int i = 0; i < 6; i++) rows.Add(new BoardRow { Text = "PLACE " + i, Snow = i % 2, Click = delegate { trips++; } });
        b.Pages["place"] = rows;
        b.Toggle(286, 300);
        b.Show("place");
        int bottom = 273, sub = 250 + 57;
        for (int i = 0; i < 6; i++) { b.Press(sub + 20, bottom - 6 * 13 - 4 + i * 13 + 6); b.Update(.05); b.Paint(); }
        Expect(trips == 3, "board: places under snow stay shut, " + trips + " of 6 opened");
        b.Show("birthday");
        int top = bottom - 81;
        b.Press(sub + 80, top + 8);
        b.Press(sub + 5 + 6 * 11 + 5, top + 16 + 10 + 5);
        bool chosen = set.BirthMonth == 2 && set.BirthDay == 14 && saves == 1;
        b.Paint();
        b.Press(sub + 20, bottom - 9);
        Expect(chosen && set.BirthDay == 0, "board: a birthday can be chosen and taken back");
    }

    static void LandsLate(Library lib)
    {
        int tried = 0, ran = 0;
        for (int s = 0; s < 8; s++)
        {
            Village v = Make(lib, "hongkong", new Settings { PreviewTime = "night" }, new DateTime(2026, 12, 28, 22, 0, 0), s);
            Run(v, 6);
            v.Trials().Find(delegate(Trial q) { return q.Name == "DOG RIDES"; }).Run();
            Thing tram = v.Things.Find(delegate(Thing q) { return q.Def.Travel > 20; });
            Person p = v.Dog.Owner;
            for (int i = 0; i < 900 && !(v.Dog.State == DogDoing.Riding && tram.Stopped); i++) Run(v, .033);
            tram.StopLeft = 99;
            v.Press(p.X + 4, p.BaseY(v) - 5);
            for (int i = 0; i < 10; i++) { v.Drag(80, 230); Run(v, .033); }
            if (v.HeldPerson != p) { v.Release(0, 0); continue; }
            tried++;
            tram.StopLeft = .1;
            Run(v, .7);
            v.Release(1, 0);
            bool chased = false;
            for (int i = 0; i < 600; i++) { Run(v, .033); chased |= v.Scene == "chase"; }
            if (chased) ran++;
        }
        Expect(tried > 4 && ran == tried, "hongkong: runs after the tram once he has landed, " + ran + " of " + tried);
    }

    static void HatsOnIce(Library lib)
    {
        Village v = Make(lib, "iceland", new Settings { PreviewTime = "night" }, new DateTime(2026, 12, 28, 22, 0, 0), 5);
        Person p = v.Dog.Owner;
        int falls = 0, bare = 0;
        for (int n = 0; n < 150; n++)
        {
            Run(v, 8);
            if (p.State >= Doing.Held) continue;
            v.Press(p.X + 4, p.BaseY(v) - 5);
            for (int i = 0; i < 15; i++) { v.Drag(p.X + 4, 225); Run(v, .033); }
            if (v.HeldPerson != p) { v.Release(0, 0); continue; }
            v.Release(n % 2 == 0 ? 6 : -6, -4);
            if (!p.ToIce) continue;
            falls++;
            if (p.LosesHat) bare++;
        }
        Expect(falls > 80 && bare == 0, "iceland: hat stays on when " + falls + " times thrown onto the ice");
    }

    static void LooksUp(Library lib)
    {
        Village v = Make(lib, "iceland", new Settings(), new DateTime(2026, 12, 28, 22, 0, 0), 5);
        v.CallAurora();
        Run(v, 12);
        int looking = v.People.FindAll(delegate(Person p) { return p.Gazing; }).Count, all = v.People.Count;
        double power = v.AuroraPower;
        Run(v, 50);
        Expect(looking >= all - 1 && power > .9 && !v.Gazing, "iceland: " + looking + " of " + all + " look at the aurora, then go on");
    }

    static void Fishing(Library lib)
    {
        Village v = Make(lib, "forest", new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 6);
        v.Activity = "watch";
        int fish = 0, boots = 0;
        double hours = 0;
        for (int i = 0; i < 3600 * 40; i++)
        {
            v.Update(1, v.Now.AddSeconds(1));
            foreach (Person p in v.People)
                if (p.State == Doing.Acting && p.Action.Id == "fish") { hours += 1 / 3600.0; if (p.Catch > 0 && p.CatchTime == 0) { if (p.Catch == 1) fish++; else boots++; } }
        }
        Expect(fish > 10 && boots > 0 && boots < fish / 3, "in " + hours.ToString("0") + " hours of fishing: " + fish + " fish, " + boots + " boots");
    }

    static Thing Find(Village v, Predicate<Thing> f) { return v.Things.Find(f); }

    static void Rides(Library lib)
    {
        foreach (string id in new[] { "venice", "hongkong", "newyork" })
        {
            Village v = Make(lib, id, new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 31);
            Thing t = Find(v, delegate(Thing k) { return k.Def.Deck != null; });
            int on = 0, tries = 0, off = 0, out_ = 0;
            for (int n = 0; n < 40; n++)
            {
                for (int i = 0; i < 600 && !(t.Stopped && (t.Def.Travel == 0 || t.StopLeft > 5)); i++) Run(v, 1);
                Person p = v.People.Find(delegate(Person q) { return !q.Passer && q.State < Doing.Held && !q.OnBoard && !q.Def.Likes.ContainsKey("row"); });
                bool dog = n % 3 == 2 && v.Dog.State <= DogDoing.Nap;
                if (p == null && !dog) { Run(v, 5); continue; }
                Loose who = dog ? (Loose)v.Dog : p;
                if (dog) v.Press(v.Dog.X + 5, v.Dog.FeetY(v) - 3); else v.Press(p.X + 4, p.BaseY(v) - 5);
                double x = t.X + (t.Def.Deck[0] + t.Def.Deck[1]) / 2, y = v.Place.Floor + t.Y + t.Def.Deck[2] - 26;
                for (int i = 0; i < 30; i++) { v.Drag(x, y); Run(v, .033); }
                if (dog ? v.Dog.State != DogDoing.Held : p.State != Doing.Held) { v.Release(0, 0); Run(v, 5); continue; }
                tries++;
                v.Release(0, 0);
                Run(v, 1.2);
                if (who.Ride != t) continue;
                on++;
                bool gone = false;
                for (int i = 0; i < 400 && who.Ride == t; i++) { Run(v, 1); double a, b; if (who.Ride == t) { v.RideSpot(who, out a, out b); if (a > 480 || a < -14) gone = true; } }
                if (who.Ride == null) off++;
                if (gone) out_++;
                Run(v, 6);
            }
            Expect(on >= tries * .9 && tries > 15 && off == on && (t.Def.Travel == 0 || out_ == on), id + ": put on board " + on + " of " + tries + ", went out of sight and back " + out_ + ", got off again " + off);
        }
        Village ice = Make(lib, "iceland", new Settings(), new DateTime(2026, 12, 28, 13, 0, 0), 31);
        double sum = 0; int throws = 0, back = 0, dogs = 0;
        for (int n = 0; n < 40; n++)
        {
            Person p = ice.People[0];
            for (int i = 0; i < 60 && (p.State >= Doing.Held || p.Lane > 0); i++) Run(ice, 1);
            if (p.State >= Doing.Held) continue;
            ice.Press(p.X + 4, p.BaseY(ice) - 5);
            for (int i = 0; i < 30; i++) { ice.Drag(200, 250); Run(ice, .033); }
            ice.Release(1.8, -1);
            while (p.State == Doing.Flying) Run(ice, .1);
            double x = p.X; bool slid = false;
            for (int i = 0; i < 40; i++) { Run(ice, .1); if (ice.Dog.State == DogDoing.Slide) slid = true; }
            throws++; sum += Math.Abs(p.X - x); if (slid) dogs++;
            for (int i = 0; i < 120 && p.Lane > 0; i++) Run(ice, 1);
            if (p.Lane == 0) back++;
        }
        Expect(throws > 20 && sum / throws > 30 && dogs > 0 && back >= throws * .8, "iceland: slides " + (sum / throws).ToString("0") + " columns on average, dog slid too " + dogs + " of " + throws + ", back on the snow " + back);
    }

    static void ScenesPlay(Library lib)
    {
        foreach (string id in lib.PlaceIds)
        {
            Village v = Make(lib, id, new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 77);
            string scene = v.Place.Scene;
            bool by = scene == "carousel" || scene == "tram" || scene == "boat" || scene == "balloon" || scene == "bike";
            int seen = 0, whole = 0, cut = 0, stuck = 0;
            double first = -1, length = 0;
            string last = "";
            bool aboard = false;
            for (int i = 0; i < 3600 * 6 * 10; i++)
            {
                v.Update(.1, v.Now.AddSeconds(.1));
                bool on = by ? v.Dog.State == DogDoing.Riding || v.Dog.State == DogDoing.Aboard || scene == "tram" && v.Dog.Owner.State == Doing.Riding : v.Scene != "";
                if (on && !aboard) { seen++; if (first < 0) first = v.Seconds; length = 0; }
                length += .1;
                if (!by && on && length > 91) stuck++;
                if (!by && !on && aboard) { if (length > 6) whole++; }
                aboard = on;
                if (!by && on && i % 977 == 0) { v.Press(v.Dog.X + 5, v.Dog.FeetY(v) - 3); v.Drag(v.Dog.X + 30, 250); Run(v, .3); v.Release(1, -1); cut++; Run(v, .2); if (v.Scene != "") stuck++; aboard = false; }
                last = v.Scene;
            }
            Expect(seen >= 12 && stuck == 0 && first < 400 && (by || whole > 8), id + ": " + scene + " seen " + seen + " times in 6 hours, first after " + first.ToString("0") + " s, played to the end " + whole + ", interrupted by hand " + cut + ", stuck " + stuck);
        }
    }

    static void CatsLand(Library lib)
    {
        foreach (string id in lib.PlaceIds)
        {
            Village v = Make(lib, id, new Settings(), new DateTime(2026, 12, 28, 13, 0, 0), 12);
            if (v.Cats.Count == 0) continue;
            int n = v.Cats.Count, thrown = 0, bad = 0, wet = 0;
            var rnd = new Random(4);
            for (int i = 0; i < 300; i++)
            {
                Cat c = v.Cats[rnd.Next(v.Cats.Count)];
                Run(v, 4);
                if (c.State > CatDoing.Walk || v.DogAt(c.X + 3, v.CatFeet(c) - 3)) continue;
                v.Press(c.X + 3, v.CatFeet(c) - 3);
                double y = i % 4 == 0 ? 316 : 200;
                for (int k = 0; k < 20; k++) { v.Drag(40 + rnd.Next(400), y); Run(v, .033); }
                if (c.State != CatDoing.Held) { v.Release(0, 0); continue; }
                v.Release((rnd.NextDouble() - .5) * 7, -rnd.NextDouble() * 4);
                thrown++;
                for (int k = 0; k < 60 && c.State == CatDoing.Flying; k++) Run(v, .1);
                if (c.State == CatDoing.Flying || double.IsNaN(c.X)) bad++;
                if (v.CatFeet(c) > v.FloorAt(c.X + 4) + 30) wet++;
            }
            int left = 0, tries = 0;
            double least = 99, most = 0;
            for (int i = 0; i < 150; i++)
            {
                Cat c = v.Cats[rnd.Next(v.Cats.Count)];
                Run(v, 4);
                if (c.State > CatDoing.Walk || v.DogAt(c.X + 3, v.CatFeet(c) - 3)) continue;
                v.Press(c.X + 3, v.CatFeet(c) - 3);
                v.Drag(240, 200);
                if (c.State != CatDoing.Held) { v.Release(0, 0); continue; }
                tries++;
                double t = 0;
                for (int k = 0; k < 300 && c.State == CatDoing.Held; k++) { t = c.Time; v.Drag(240, 200); v.Update(1 / 30.0, v.Now.AddSeconds(1 / 30.0)); }
                least = Math.Min(least, t);
                most = Math.Max(most, t);
                if (!v.Holding) left++;
                v.Drag(260, 210);
                v.Release(1, -1);
                Run(v, 3);
                if (c.State > CatDoing.Walk && c.State != CatDoing.Riding) bad++;
            }
            Expect(tries > 12 && left == tries && least > 2.8 && most < 5.1, id + ": a cat leaves the hand by itself after " + least.ToString("0.0") + " to " + most.ToString("0.0") + " s, " + left + " of " + tries);
            Expect(bad == 0 && thrown > 100 && v.Cats.FindAll(delegate(Cat c) { return c.Resident; }).Count == n && !v.Holding, id + ": cats thrown " + thrown + ", into water " + wet + ", all still there " + v.Cats.Count);
        }
    }

    static void Travels(Library lib)
    {
        foreach (string id in lib.PlaceIds)
        {
            if (id == "forest") continue;
            Village v = Make(lib, id, new Settings(), new DateTime(2026, 12, 28, 13, 0, 0), 17);
            int bad = 0, clash = 0, most = 0;
            var used = new HashSet<string>();
            for (int i = 0; i < 86400 * 3 * 2; i++)
            {
                v.Update(.5, v.Now.AddSeconds(.5));
                if (i % 172800 == 0 && i > 0) v.NewDay(false);
                most = Math.Max(most, v.People.Count);
                var slots = new HashSet<Slot>();
                foreach (Person p in v.People)
                {
                    if (double.IsNaN(p.X) || p.State == Doing.Walking && p.Time > 120) bad++;
                    if (p.State != Doing.Acting) continue;
                    used.Add(p.Action.Id);
                    if (p.Slot != null && p.Slot.Def.Spread <= 0 && !slots.Add(p.Slot)) clash++;
                }
            }
            if (v.Leaves != null) { double sum = 0; foreach (double h in v.Leaves.H) sum += h; Expect(sum > 60 && sum < 900 && v.Leaves.At(v.Place.Leaves.Pile) > 3, id + ": leaves on the ground " + sum.ToString("0") + ", heap " + v.Leaves.At(v.Place.Leaves.Pile).ToString("0.0") + ", loose " + v.Leaves.Litter.ToString("0")); }
            Expect(bad == 0 && clash == 0, id + " for 3 days: bad " + bad + ", clashes " + clash + ", most people " + most + ", seen " + string.Join(" ", new List<string>(used).ToArray()));
        }
    }

    static void CalmChase(Library lib)
    {
        foreach (string id in lib.PlaceIds)
        {
            Village v = Make(lib, id, new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 21);
            Person owner = v.Dog.Owner;
            var rnd = new Random(3);
            int worst = 0, total = 0, throws = 0, near = 0;
            for (int n = 0; n < 200; n++)
            {
                Run(v, 6);
                if (owner.State >= Doing.Held || owner.OnBoard || owner.State == Doing.Inside) continue;
                v.Press(owner.X + 4, owner.BaseY(v) - 5);
                if (!v.Holding) continue;
                double x = owner.X + 4;
                for (int k = 0; k < 30; k++) { v.Drag(x + rnd.Next(3) - 1, 240 - k * 3); v.Update(1 / 30.0, v.Now.AddSeconds(1 / 30.0)); }
                v.Release((rnd.NextDouble() - .5) * (n % 2 == 0 ? .1 : 1.6), -4);
                if (owner.State != Doing.Flying) continue;
                throws++;
                int turns = 0, dir = v.Dog.Dir, moved = 0;
                DogDoing gait = v.Dog.State;
                double last = v.Dog.X;
                while (owner.State == Doing.Flying || owner.State == Doing.Flopped && owner.Time < 1)
                {
                    v.Update(1 / 30.0, v.Now.AddSeconds(1 / 30.0));
                    int step = Math.Sign(Math.Round(v.Dog.X - last, 3));
                    if (step != 0 && moved != 0 && step != moved) turns++;
                    if (step != 0) moved = step;
                    if (v.Dog.Dir != dir) { turns++; dir = v.Dog.Dir; }
                    if (v.Dog.State != gait) { turns++; gait = v.Dog.State; }
                    last = v.Dog.X;
                }
                worst = Math.Max(worst, turns);
                total += turns;
                if (Math.Abs(v.Dog.X - owner.X) < 20) near++;
                Run(v, 12);
            }
            Expect(worst <= (v.Place.Ice > 0 ? 14 : v.Place.Mills.Count > 0 || v.Raining ? 14 : 11) && throws > 25, id + ": " + throws + " throws straight up, dog turns at most " + worst + ", " + (total / (double)throws).ToString("0.0") + " on average, beside its owner afterwards " + near);
        }
    }

    static void DogKeepsStep(Library lib)
    {
        foreach (string id in lib.PlaceIds)
        {
            Village v = Make(lib, id, new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 4);
            if (Environment.GetEnvironmentVariable("NOSCENE") != null) v.Place.Scene = "";
            int walks = 0, sits = 0; bool on = false; DogDoing last = v.Dog.State;
            for (int i = 0; i < 15 * 3600 * 4; i++)
            {
                v.Update(1 / 15.0, v.Now.AddSeconds(1 / 15.0));
                bool w = v.Dog.Owner.State == Doing.Walking;
                if (w && !on) walks++;
                if (w && on && v.Dog.State == DogDoing.Sit && last != DogDoing.Sit) sits++;
                on = w; last = v.Dog.State;
            }
            Expect(sits <= walks, id + ": " + walks + " walks together, dog sat down " + sits + " times on the way");
        }
    }

    static void Guests(Library lib)
    {
        Village b = Make(lib, "bukchon", new Settings(), new DateTime(2026, 12, 28, 13, 0, 0), 4);
        double up = 0; b.CallTiger(); for (int i = 0; i < 15 * 30; i++) { Run(b, 1 / 15.0); up = Math.Max(up, b.TigerUp); }
        double before = 0, after = 0; foreach (double h in b.Leaves.H) before += h;
        for (int i = 0; i < 900 && (b.CanTouch(118, 298) || b.Leaves.At(118) < 3); i++) Run(b, 2); before = 0; foreach (double h in b.Leaves.H) before += h; foreach (Leaf l in b.Leaves.Air) before += .5; b.Press(118, 298); bool held = b.Leaves.Held; for (int x = 118; x < 180; x += 3) { b.Drag(x, 298); Run(b, .03); } b.Release(2.5, -1);
        int air = b.Leaves.Air.Count; Run(b, 20); foreach (Leaf l in b.Leaves.Air) after += .5; foreach (double h in b.Leaves.H) after += h;
        Expect(up == 1 && b.TigerUp == 0 && held && air > 5 && Math.Abs(after - before) < 25, "bukchon: rare guest comes and goes, leaves can be pushed and thrown (" + held + ", " + air + " in the air, " + before.ToString("0") + " -> " + after.ToString("0") + ")");
        Village s = Make(lib, "santorini", new Settings(), new DateTime(2026, 12, 28, 13, 0, 0), 4);
        s.CallCats(); int most = 0; for (int i = 0; i < 300; i++) { Run(s, 1); most = Math.Max(most, s.Cats.Count); }
        Expect(most == 8 && s.Cats.Count == 2, "santorini: rare guests come and go");
        Village p = Make(lib, "paris", new Settings(), new DateTime(2026, 12, 28, 13, 0, 0), 4);
        p.CallCouple(true); Run(p, 100); bool gone = p.CoupleTime < 0; int bounces = 0;
        for (int n = 0; n < 60; n++)
        {
            Person t = p.People[0]; if (t.State >= Doing.Held) { Run(p, 5); continue; }
            p.Press(t.X + 4, t.BaseY(p) - 5); for (int i = 0; i < 30; i++) { p.Drag(88, 190); Run(p, .033); }
            p.Release(0, 0); bool dip = false; for (int i = 0; i < 90; i++) { Run(p, .033); dip |= p.AwningDip > 0; } if (dip) bounces++; Run(p, 6);
        }
        Expect(gone && bounces > 30, "paris: rare guests come and go, awning bounced " + bounces);
        foreach (string id in lib.PlaceIds)
        {
            Village v = Make(lib, id, new Settings(), new DateTime(2026, 12, 28, 13, 0, 0), 4);
            Thing sign = v.Things.Find(delegate(Thing t) { return t.HasTag("menu"); });
            Expect(sign != null && sign.X == 286, id + ": signpost in its usual spot");
        }
    }

    static void DogStays(Library lib)
    {
        foreach (string id in lib.PlaceIds)
        {
            Village v = Make(lib, id, new Settings { PreviewTime = "day" }, new DateTime(2026, 12, 28, 13, 0, 0), 8);
            double far = 0, longest = 0, runs = 0;
            int n = 0;
            for (int i = 0; i < 15 * 3600 * 2; i++)
            {
                v.Update(1 / 15.0, v.Now.AddSeconds(1 / 15.0));
                double d = Math.Abs(v.Dog.X - v.Dog.Owner.X);
                n++;
                if (v.Dog.Owner.State == Doing.Riding && v.Dog.State != DogDoing.Riding || v.Dog.State == DogDoing.Inside || v.Scene == "chase") longest = 0;
                else if (d > 45) { far++; longest++; } else longest = 0;
                if (v.Dog.State == DogDoing.Run) runs++;
                if (longest > 15 * 30) { Expect(false, id + ": the dog lost its owner, " + v.Dog.State + " " + v.Dog.X + " / " + v.Dog.Owner.State + " " + v.Dog.Owner.X); return; }
            }
            Expect(far / n < .2, id + ": dog away from its owner " + (100 * far / n).ToString("0") + "% of the time, running " + (100 * runs / n).ToString("0") + "%");
        }
    }

    static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(from)) Copy(d, Path.Combine(to, Path.GetFileName(d)));
    }

    static void NewPlace(TestPlatform plat)
    {
        string root = Path.Combine(Path.GetTempPath(), "meanwhile-newplace");
        if (Directory.Exists(root)) Directory.Delete(root, true);
        Copy("data", root);
        Directory.Move(root + "/places/venice", root + "/places/somewhere");
        var lib = new Library(root, plat);
        Village v = Make(lib, "somewhere", new Settings(), new DateTime(2026, 12, 28, 3, 0, 0), 2);
        var painter = new Painter(lib, new Random(1));
        bool rowed = false;
        for (int i = 0; i < 90000; i++) { v.Update(1, v.Now.AddSeconds(1)); if (v.People.Exists(delegate(Person p) { return p.State == Doing.Acting && p.Action.Id == "row"; })) rowed = true; }
        painter.Paint(v, .1);
        Expect(rowed && v.People.FindAll(delegate(Person p) { return !p.Passer; }).Count == 6 && lib.PlaceIds.Contains("somewhere"), "a renamed place folder works without touching code");
    }

    static void ToysWork(Library lib)
    {
        var night = new Settings { PreviewTime = "night" };
        Village v = Make(lib, "forest", night, new DateTime(2026, 12, 28, 21, 0, 0), 3);
        v.Press(171, v.FloorAt(174) - 5); v.Release(0, 0); Run(v, 3);
        double fed = v.FirePower;
        v.Press(171, v.FloorAt(174) - 5); for (int i = 0; i < 20; i++) { v.Drag(236, 262); v.Update(1 / 30.0, v.Now); } v.Release(0, 0); Run(v, 2);
        double twice = v.FirePower;
        Run(v, 200);
        Expect(fed > 1.8 && twice > 2.7 && v.FirePower == 1, "wood feeds the fire: " + fed.ToString("0.0") + ", " + twice.ToString("0.0") + ", then it burns down");
        v.Press(171, v.FloorAt(174) - 5); for (int i = 0; i < 20; i++) { v.Drag(120, 250); v.Update(1 / 30.0, v.Now); } v.Release(0, 0); Run(v, 3);
        Expect(v.Logs.Count == 1 && v.Logs[0].Lies, "a dropped log lies on the ground");
        v.Press(390, v.FloorAt(390) - 5); v.Release(0, 0); int up = v.Lanterns.Count; Run(v, 90);
        Expect(up == 1 && v.Lanterns.Count == 0, "a sky lantern leaves over the top");
        Thing lamp = v.Things.Find(delegate(Thing t) { return t.HasTag("lamp") && t.X > 300; }); int look = v.LightVersion;
        v.Press(lamp.X, 283); v.Release(0, 0);
        Expect(!lamp.Toggled && v.LightVersion == look + 1, "a lamp can be switched by hand");
        double before = v.Snow.Average(0, 26); v.Press(12, 262); v.Release(0, 0);
        Expect(v.Snow.Average(0, 26) > before, "a shaken tree drops its snow");
        int nights = 0; string days = "";
        var real = new Village(lib.LoadPlace("forest"), lib, new Settings(), new Random(2));
        for (int d = 0; d < 70; d++) { real.Now = new DateTime(2026, 12, 24, 22, 0, 0).AddDays(d); if (real.StarNight) { nights++; days += real.Now.ToString(" M-d"); } }
        Expect(nights >= 9 && nights <= 11, "star nights in ten weeks: " + nights + " on" + days);
        v.CallGalaxy(); Run(v, 40);
        Expect(v.GalaxyPower == 1 && v.Gazing && v.Lanterns.Count > 0, "everybody stops and looks at the stars");
        v = Make(lib, "hongkong", new Settings(), new DateTime(2026, 12, 28, 21, 0, 0), 5);
        foreach (string who in new[] { "DOG RIDES", "HE RIDES" })
        {
            string name = who; bool ran = false, met = false;
            v.Trials().Find(delegate(Trial t) { return t.Name == name; }).Run();
            for (int i = 0; i < 160 * 15; i++) { v.Update(1 / 15.0, v.Now.AddSeconds(1 / 15.0)); ran |= v.Scene == "chase"; met |= v.Dog.Greet > 0; }
            Expect(ran && met, who + ": the other one runs after the tram, and they meet again");
        }
        v = Make(lib, "cappadocia", new Settings(), new DateTime(2026, 12, 28, 21, 0, 0), 5);
        Thing b = v.Things.Find(delegate(Thing t) { return t.Def.Rise > 0; }); double top = 0; bool off = false;
        v.Trials().Find(delegate(Trial t) { return t.Name == "BALLOON"; }).Run();
        for (int i = 0; i < 90 * 15; i++) { v.Update(1 / 15.0, v.Now.AddSeconds(1 / 15.0)); top = Math.Min(top, b.Dy); off |= top < -100 && b.Stopped && v.Dog.Owner.State != Doing.Riding && v.Dog.State != DogDoing.Riding; }
        Expect(top < -100 && off, "the balloon rises " + -top + " and lets them off again");
    }

    static void CatsAreMet(Library lib)
    {
        var set = new Settings(); var at = new DateTime(2026, 12, 28, 21, 0, 0);
        Village v = Make(lib, "paris", set, at, 3);
        v.Visible = false; v.CallMascot(false); Run(v, 60);
        int hidden = set.Met.Count; v.Visible = true; v.Activity = "away"; v.CallMascot(false); Run(v, 60);
        int away = set.Met.Count; v.Activity = "rest"; v.CallMascot(true); Run(v, 60);
        int test = set.Met.Count; v.CallMascot(false); Run(v, 20);
        Expect(hidden == 0 && away == 0 && test == 0 && set.Met.Count == 1, "a cat counts only when it was really seen");
        foreach (string id in lib.CatPlaces) if (!set.Met.Contains(id)) set.Met.Add(id);
        v = Make(lib, "forest", set, at, 3); bool same = false, next = false;
        Run(v, 3000); same = !double.IsNaN(v.CatPlaceX);
        v = Make(lib, "forest", set, at.AddDays(1), 3);
        for (int i = 0; i < 9000 && !next; i++) { Run(v, 1); next = v.MascotRests; }
        Expect(lib.CatPlaces.Count == 12 && !same && next, "after all twelve, the cat comes to the fire on a later evening");
    }

    static void TrialsRun(Library lib)
    {
        var painter = new Painter(lib, new Random(1)); int n = 0;
        foreach (string id in lib.PlaceIds)
        {
            Village v = Make(lib, id, new Settings { PreviewTime = "night" }, new DateTime(2026, 12, 28, 21, 0, 0), 4);
            for (int round = 0; round < 2; round++)
                foreach (Trial t in v.Trials()) { t.Run(); n++; Run(v, 9); painter.Paint(v, .06); }
            Run(v, 200);
            Expect(v.People.TrueForAll(delegate(Person p) { return p.State != Doing.Held && p.State != Doing.Flying && p.State != Doing.Scene || v.Scene != ""; }), id + ": every test entry runs and leaves nobody stuck");
        }
        Console.WriteLine("      " + n + " entries called");
    }

    static void Broken(TestPlatform plat)
    {
        string root = Path.Combine(Path.GetTempPath(), "meanwhile-newplace");
        File.WriteAllText(root + "/common/objects/stump.json", "{ broken");
        File.WriteAllText(root + "/common/fox.png", "nope");
        File.WriteAllText(root + "/places/somewhere/place.json", "[]");
        var quiet = new TestPlatform();
        var lib = new Library(root, quiet);
        Village v = Make(lib, "forest", new Settings(), new DateTime(2026, 12, 28, 15, 0, 0), 2);
        for (int i = 0; i < 5000; i++) v.Update(1, v.Now.AddSeconds(1));
        new Painter(lib, new Random(1)).Paint(v, .1);
        Expect(v.People.Count == 5 && !v.Things.Exists(delegate(Thing t) { return t.Def.Id == "stump"; }) && quiet.Lines.Count == 3, "broken files are skipped and logged: " + string.Join(" | ", quiet.Lines));
    }
}
