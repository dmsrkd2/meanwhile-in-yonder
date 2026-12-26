using System;
using System.Collections.Generic;
using System.IO;

namespace Meanwhile.Core
{
    /// An image as 0xAARRGGBB pixels.
    public class Picture
    {
        public readonly int W, H;
        public readonly int[] Px;
        public Picture(int w, int h, int[] px) { W = w; H = h; Px = px; }
    }

    /// Everything the core needs from the platform.
    public interface IPlatform
    {
        Picture LoadPicture(string path);
        void Log(string key, params object[] args);
    }

    public class Placed
    {
        public Picture Image;
        public int X, Y, Frames = 1;
    }

    public class SlotDef
    {
        public double X, Y, Spread;
        public int Facing;
        public bool Seat, Indoor;
        public List<string> Actions;
    }

    public class EffectDef
    {
        public string Kind;
        public int X, Y;
    }

    /// Horses that go round.
    public class SpinDef
    {
        public double Cx, Cy, Rx, Period;
        public int[] Colors;
    }

    /// A looping strip of pictures. The last "Tap" frames play once when it is touched.
    public class ClipDef
    {
        public Picture Grid, Scatter;
        public int X, Y, Frames, Tap, W;
        public double Fps, Stay;
    }

    /// An object type. It lists the actions that people may do with it.
    public class ThingDef
    {
        public string Id, Layer, LitWhen;
        public Placed Sprite, Glow, Off, Front;
        public List<double[]> Lights = new List<double[]>(), OffLights = new List<double[]>();
        public List<SlotDef> Slots = new List<SlotDef>();
        public List<string> Tags = new List<string>();
        public List<EffectDef> Effects = new List<EffectDef>();
        public int Width, LightsOut;
        public double Home = double.NaN, Range, Period, Bob;
        /// The door of the dog's house: from, to and height above its floor.
        public double[] Kennel;
        /// Moving objects cross the whole place at this speed and stop at their own spot.
        public double Travel, StopMin, StopMax;
        public bool Toggles, Driver = true;
        public double AwayMin = 15, AwayMax = 45;
        /// Where passengers may stand: from, to, row, and how far above it a hand may let go.
        public double[] Deck;
        public SpinDef Spin;
        /// How high it rises with passengers, whether it stays until a person gets on, and fixed seats: a person's, then an animal's.
        public double Rise;
        public bool Waits;
        public List<double[]> Seats = new List<double[]>();
    }

    public class ActionDef
    {
        public string Id, Group, Effect, Needs;
        public double Base, MinSeconds, MaxSeconds, Cycle;
        public bool Skill;
        public List<KeyValuePair<string, double>> Poses = new List<KeyValuePair<string, double>>();
        public Dictionary<string, double> Times = new Dictionary<string, double>();
    }

    public class PersonDef
    {
        public string Id;
        public int Row, Arrives, Late;
        public double Speed;
        public Dictionary<string, double> Likes = new Dictionary<string, double>();
        public List<string> Habits;
        public bool Has(string habit) { return Habits.Contains(habit); }
    }

    public class GroundTone
    {
        public int[] Cold = new int[3], Warm = new int[3], Ball = new int[4], BallWarm = new int[4];
    }

    public class PlacedThing
    {
        public ThingDef Def;
        public int X, Y;
        public bool Flip;
    }

    /// Fallen leaves: where they fall from, where they are swept to.
    public class LeavesDef
    {
        public double Pile;
        public double[] Clear, Tree, Start;
        public int[] Colors;
    }

    /// Something that crosses the place now and then.
    public class MoverDef
    {
        public Picture Image;
        public string Layer;
        public double Y, Speed, Min, Max, Bob;
        public int Frames;
        public bool Rare;
        public string Season = "", Label = "";
    }

    /// Something small that hangs in the sky and sways.
    public class FloatDef
    {
        public Picture Image;
        public double X, Y, Sway, Period;
    }

    /// The cat that turns up in every place, dressed for it.
    public class MascotDef
    {
        public Picture Image;
        public string Layer;
        public int Frames, From;
        public double Fps, Speed, Stop, Stay, Y, Bob, Seat;
        /// Still: no movement on its spot. Last: only comes once all the others were met, and sits on the row Seat.
        public bool Still, Notes, Last;
    }

    public class PlaceDef
    {
        public string Id, Name, Folder;
        public int Floor, WaterY, WaterTint;
        public bool Home, Sleeps, HasSnow, Train;
        public List<string> Times, People;
        public List<PlacedThing> Things = new List<PlacedThing>();
        public List<double[]> Bumps = new List<double[]>(), Track = new List<double[]>(), Trees = new List<double[]>(), Zones = new List<double[]>();
        public double SnowOpen, SnowDepth, Fade;
        public double[] Pile, Clear, Fox, Sunrise;
        public string Surface = "stone", NameEn;
        public double RailY, RailMin, RailMax, RailSpeed;
        public double[] Pigeons;
        public bool Rain, Star, PaperBoat, WetStreet;
        public double Hour = 21.5;
        public double[] Cats, Tiger, Couple, Awning;
        public int[] BirdColors;
        public int Glint = 0xbeb4d7;
        public LeavesDef Leaves;
        public List<MoverDef> Movers = new List<MoverDef>();
        public bool Clock;
        public int Ice;
        /// Left edge of the birthday cake.
        public double Cake = double.NaN;
        public double Mirror = .46;
        public string Scene = "";
        public int[] Strays;
        public List<ClipDef> Clips = new List<ClipDef>();
        public List<double[]> Bulbs = new List<double[]>(), Lasers = new List<double[]>();
        public List<List<double[]>> Windows = new List<List<double[]>>();
        public double[] Beacon;
        public Dictionary<string, int[]> BeaconDays = new Dictionary<string, int[]>();
        public Picture Aurora, Galaxy;
        /// Chance of rain in a place that also knows dry evenings.
        public double Showers;
        public bool Raincoat;
        public double[] PetalBox, Blossom, Fruit, Dial, Wheel, Bell, Tower, Moon;
        public List<double[]> Mills = new List<double[]>();
        public List<FloatDef> Floats = new List<FloatDef>();
        public MascotDef Mascot;
        public Dictionary<string, int> Tints = new Dictionary<string, int>(), Glints = new Dictionary<string, int>();
        public Picture AwningCloth, TigerFace;
        public List<string> Passers = new List<string>();
        public double PasserMin, PasserMax;
        public Dictionary<string, GroundTone> Ground = new Dictionary<string, GroundTone>();
        public Dictionary<string, double> Light = new Dictionary<string, double>();
        public Dictionary<string, Picture> Backgrounds = new Dictionary<string, Picture>();
        public Picture Front, Depth, RailTrain;
    }

    /// Pictures of an animal, one row, looked up by pose.
    public class Sheet
    {
        public Picture Image;
        public int W, H;
        public Dictionary<string, int> Poses = new Dictionary<string, int>();
    }

    /// Reads the data folder. A broken file is logged and skipped, never fatal, except for the shared people sheet.
    public class Library
    {
        readonly string root;
        readonly IPlatform platform;
        public readonly Dictionary<string, ActionDef> Actions = new Dictionary<string, ActionDef>();
        public readonly Dictionary<string, PersonDef> People = new Dictionary<string, PersonDef>();
        public readonly List<string> PlaceIds = new List<string>();
        public readonly Dictionary<string, string> PlaceNames = new Dictionary<string, string>();
        public readonly Dictionary<string, int> Poses = new Dictionary<string, int>();
        public readonly Dictionary<string, string> PlaceNamesEn = new Dictionary<string, string>(), Countries = new Dictionary<string, string>(), CountriesEn = new Dictionary<string, string>();
        /// Places that have a cat to meet.
        public readonly List<string> CatPlaces = new List<string>();
        /// How many days after the first a place opens.
        public readonly Dictionary<string, int> Opens = new Dictionary<string, int>();
        public Picture PeopleSheet, Fox, FoxSit, Scatter, Hat;
        public Sheet Dog;
        public ThingDef Suitcase;
        public int Cell;

        public Library(string dataFolder, IPlatform p)
        {
            root = dataFolder;
            platform = p;
            var sheet = Read(PathOf("common", "people.json"));
            Cell = sheet.Int("cell");
            var poses = sheet.Strings("poses");
            for (int i = 0; i < poses.Count; i++) Poses[poses[i]] = i;
            PeopleSheet = p.LoadPicture(PathOf("common", "people.png"));
            Scatter = p.LoadPicture(PathOf("common", "scatter.png"));
            Guard(PathOf("common", "fox.png"), delegate(string f) { Fox = p.LoadPicture(f); });
            Guard(PathOf("common", "fox_sit.png"), delegate(string f) { FoxSit = p.LoadPicture(f); });
            Guard(PathOf("common", "hat.png"), delegate(string f) { Hat = p.LoadPicture(f); });
            Guard(PathOf("common", "dog.json"), delegate(string f)
            {
                Node n = Read(f);
                var d = new Sheet { W = n.Int("width"), H = n.Int("height"), Image = p.LoadPicture(PathOf("common", "dog.png")) };
                var names = n.Strings("poses");
                for (int i = 0; i < names.Count; i++) d.Poses[names[i]] = i;
                Dog = d;
            });
            foreach (Node n in Read(PathOf("common", "actions.json")).Nodes("actions")) AddAction(n);
            foreach (Node n in Read(PathOf("common", "people_list.json")).Nodes("people")) AddPerson(n);
            Suitcase = Thing("suitcase", null);
            var folders = Directory.GetDirectories(PathOf("places"));
            Array.Sort(folders, StringComparer.Ordinal);
            foreach (string folder in folders)
                Guard(Path.Combine(folder, "place.json"), delegate(string f)
                {
                    Node n = Read(f);
                    string id = Path.GetFileName(folder);
                    PlaceNames[id] = n.Str("name", id);
                    PlaceNamesEn[id] = n.Str("nameEn", id);
                    Countries[id] = n.Str("country");
                    CountriesEn[id] = n.Str("countryEn");
                    Opens[id] = n.Int("opens");
                    if (n.Has("mascot") && !n.Sub("mascot").Flag("last")) CatPlaces.Add(id);
                    if (n.Flag("home")) PlaceIds.Insert(0, id); else PlaceIds.Add(id);
                });
        }

        string PathOf(params string[] parts)
        {
            string path = root;
            foreach (string s in parts) path = Path.Combine(path, s);
            return path;
        }

        static Node Read(string path) { return new Node(Json.Parse(File.ReadAllText(path))); }

        bool Guard(string file, Action<string> work)
        {
            try { work(file); return true; }
            catch (Exception e)
            {
                platform.Log("log.bad_file", file.StartsWith(root) ? file.Substring(root.Length + 1) : file, e.Message);
                return false;
            }
        }

        void AddAction(Node n)
        {
            var a = new ActionDef { Id = n.Str("id"), Group = n.Str("group"), Effect = n.Str("effect"), Needs = n.Str("needs"), Base = n.Num("base", 1), Skill = n.Flag("skill") };
            foreach (object o in n.List("poses"))
            {
                var pair = (List<object>)o;
                a.Poses.Add(new KeyValuePair<string, double>((string)pair[0], (double)pair[1]));
                a.Cycle += (double)pair[1];
            }
            double[] m = n.Numbers("minutes");
            a.MinSeconds = m[0] * 60;
            a.MaxSeconds = m[1] * 60;
            Node t = n.Sub("times");
            if (t != null) foreach (string k in t.Keys) a.Times[k] = t.Num(k);
            Actions[a.Id] = a;
        }

        void AddPerson(Node n)
        {
            var p = new PersonDef { Id = n.Str("id"), Row = n.Int("row"), Arrives = n.Int("arrives", 1), Late = n.Int("late"), Speed = n.Num("speed", 14), Habits = n.Strings("habits") };
            Node likes = n.Sub("likes");
            if (likes != null) foreach (string k in likes.Keys) p.Likes[k] = likes.Num(k);
            People[p.Id] = p;
        }

        ThingDef Thing(string id, string placeFolder)
        {
            string folder = placeFolder == null ? null : Path.Combine(placeFolder, "objects");
            if (folder == null || !File.Exists(Path.Combine(folder, id + ".json"))) folder = PathOf("common", "objects");
            ThingDef def = null;
            Guard(Path.Combine(folder, id + ".json"), delegate(string f)
            {
                Node n = Read(f);
                var d = new ThingDef { Id = id, Layer = n.Str("layer", "back"), LitWhen = n.Str("litWhen", "awake"), Width = n.Int("width"), LightsOut = n.Int("lightsOut"), Tags = n.Strings("tags"), Toggles = n.Flag("toggles"), Home = n.Num("home", double.NaN) };
                d.Sprite = Part(n.Sub("sprite"), folder);
                d.Glow = Part(n.Sub("glow"), folder);
                d.Off = Part(n.Sub("off"), folder);
                d.Front = Part(n.Sub("front"), folder);
                foreach (object o in n.List("seats")) d.Seats.Add(Node.Numbers(o));
                foreach (object o in n.List("lights")) d.Lights.Add(Node.Numbers(o));
                foreach (object o in n.List("offLights")) d.OffLights.Add(Node.Numbers(o));
                foreach (Node s in n.Nodes("slots"))
                    d.Slots.Add(new SlotDef { X = s.Num("x"), Y = s.Num("y"), Spread = s.Num("spread"), Facing = s.Int("facing"), Seat = s.Flag("seat"), Indoor = s.Flag("indoor"), Actions = s.Strings("actions") });
                foreach (Node e in n.Nodes("effects"))
                {
                    double[] at = e.Numbers("at");
                    d.Effects.Add(new EffectDef { Kind = e.Str("kind"), X = (int)at[0], Y = (int)at[1] });
                }
                Node m = n.Sub("motion");
                if (m != null) { d.Range = m.Num("range"); d.Period = m.Num("period", 60); d.Bob = m.Num("bob"); d.Travel = m.Num("travel"); d.StopMin = m.Num("stopMin", 120); d.StopMax = m.Num("stopMax", 240); d.AwayMin = m.Num("awayMin", 15); d.AwayMax = m.Num("awayMax", 45); d.Driver = !m.Has("driver") || m.Flag("driver"); d.Rise = m.Num("rise"); d.Waits = m.Flag("waits"); }
                if (n.Has("deck")) d.Deck = n.Numbers("deck");
                if (n.Has("kennel")) d.Kennel = n.Numbers("kennel");
                Node spin = n.Sub("spin");
                if (spin != null) d.Spin = new SpinDef { Cx = spin.Num("cx"), Cy = spin.Num("cy"), Rx = spin.Num("rx"), Period = spin.Num("period", 14), Colors = spin.Strings("colors").ConvertAll<int>(Color).ToArray() };
                def = d;
            });
            return def;
        }

        Placed Part(Node n, string folder)
        {
            if (n == null) return null;
            double[] at = n.Numbers("at");
            return new Placed { Image = platform.LoadPicture(Path.Combine(folder, n.Str("image") + ".png")), X = (int)at[0], Y = (int)at[1], Frames = Math.Max(1, n.Int("frames", 1)) };
        }

        public PlaceDef LoadPlace(string id)
        {
            string folder = PathOf("places", id);
            Node n = Read(Path.Combine(folder, "place.json"));
            var p = new PlaceDef { Id = id, Name = n.Str("name", id), Folder = folder, Floor = n.Int("floor", 300), Home = n.Flag("home"), Sleeps = n.Flag("sleeps"), Times = n.Strings("times"), People = n.Strings("people") };
            p.Surface = n.Str("surface", n.Has("snow") && n.Sub("snow") != null ? "snow" : "stone");
            p.Rain = n.Flag("rain");
            p.Hour = n.Num("hour", 21.5);
            if (n.Has("birdColor")) { var c = n.Strings("birdColor"); p.BirdColors = new[] { Color(c[0]), Color(c[1]) }; }
            Node leaves = n.Sub("leaves");
            if (leaves != null)
                p.Leaves = new LeavesDef { Pile = leaves.Num("pile"), Clear = leaves.Numbers("clear"), Tree = leaves.Numbers("tree"), Start = leaves.Numbers("start"), Colors = leaves.Strings("colors").ConvertAll<int>(Color).ToArray() };
            if (n.Has("awning")) Guard(Path.Combine(folder, "awning.png"), delegate(string f) { p.AwningCloth = platform.LoadPicture(f); p.Awning = n.Numbers("awning"); });
            foreach (Node each in n.Nodes("movers"))
            {
                Node m = each;
                Guard(Path.Combine(folder, m.Str("image") + ".png"), delegate(string f)
                {
                    double[] every = m.Numbers("every");
                    p.Movers.Add(new MoverDef { Image = platform.LoadPicture(f), Layer = m.Str("layer", "far"), Y = m.Num("y", p.Floor), Speed = m.Num("speed", 8), Min = every[0], Max = every[1], Bob = m.Num("bob"), Frames = Math.Max(1, m.Int("frames", 1)), Rare = m.Flag("rare"), Season = m.Str("season"), Label = m.Str("label") });
                });
            }
            p.Clock = n.Flag("clock");
            p.Ice = n.Int("ice");
            p.Mirror = n.Num("mirror", .46);
            p.Scene = n.Str("scene");
            if (n.Has("strays")) p.Strays = Array.ConvertAll<double, int>(n.Numbers("strays"), delegate(double d) { return (int)d; });
            foreach (Node each in n.Nodes("clips"))
            {
                Node q = each;
                string file = Path.Combine(folder, q.Str("image"));
                Guard(file + "_grid.png", delegate(string f)
                {
                    double[] at = q.Numbers("at");
                    var clip = new ClipDef { Grid = platform.LoadPicture(f), Scatter = platform.LoadPicture(file + "_scatter.png"), X = (int)at[0], Y = (int)at[1], Frames = q.Int("frames", 1), Tap = q.Int("tap"), Fps = q.Num("fps", 6), Stay = q.Num("stay") };
                    clip.W = clip.Grid.W / (clip.Frames + clip.Tap);
                    p.Clips.Add(clip);
                });
            }
            foreach (object o in n.List("bulbs")) p.Bulbs.Add(Node.Numbers(o));
            foreach (object o in n.List("lasers")) { var l = (List<object>)o; p.Lasers.Add(new[] { (double)l[0], (double)l[1], Color((string)l[2]) }); }
            foreach (object o in n.List("windows")) { var home = new List<double[]>(); foreach (object w in (List<object>)o) home.Add(Node.Numbers(w)); p.Windows.Add(home); }
            Node beacon = n.Sub("beacon");
            if (beacon != null)
            {
                p.Beacon = beacon.Numbers("at");
                Node days = beacon.Sub("days");
                foreach (string day in days.Keys) p.BeaconDays[day] = days.Strings(day).ConvertAll<int>(Color).ToArray();
            }
            if (n.Flag("aurora")) Guard(Path.Combine(folder, "aurora.png"), delegate(string f) { p.Aurora = platform.LoadPicture(f); });
            if (n.Has("petals")) p.PetalBox = n.Numbers("petals");
            if (n.Has("blossom")) p.Blossom = n.Numbers("blossom");
            if (n.Has("dial")) p.Dial = n.Numbers("dial");
            if (n.Has("wheel")) p.Wheel = n.Numbers("wheel");
            if (n.Has("fruit")) p.Fruit = n.Numbers("fruit");
            if (n.Has("bell")) p.Bell = n.Numbers("bell");
            if (n.Has("tower")) p.Tower = n.Numbers("tower");
            if (n.Has("moon")) p.Moon = n.Numbers("moon");
            p.Showers = n.Num("showers");
            p.Raincoat = n.Flag("raincoat");
            foreach (object o in n.List("mills")) p.Mills.Add(Node.Numbers(o));
            foreach (Node each in n.Nodes("floats"))
            {
                Node q = each;
                Guard(Path.Combine(folder, q.Str("image") + ".png"), delegate(string f)
                {
                    double[] at = q.Numbers("at");
                    p.Floats.Add(new FloatDef { Image = platform.LoadPicture(f), X = at[0], Y = at[1], Sway = q.Num("sway", 2), Period = q.Num("period", 60) });
                });
            }
            if (n.Flag("galaxy")) Guard(Path.Combine(folder, "galaxy.png"), delegate(string f) { p.Galaxy = platform.LoadPicture(f); });
            Node cat = n.Sub("mascot");
            if (cat != null)
                Guard(Path.Combine(folder, "mascot.png"), delegate(string f)
                {
                    p.Mascot = new MascotDef { Image = platform.LoadPicture(f), Layer = cat.Str("layer", "walk"), Frames = Math.Max(1, cat.Int("frames", 1)), Fps = cat.Num("fps", 1), Speed = cat.Num("speed", 9), Stop = cat.Num("stop"), Stay = cat.Num("stay", 40), Y = cat.Num("y"), Seat = cat.Num("seat"), Bob = cat.Num("bob"), Still = cat.Flag("still"), Notes = cat.Flag("notes"), Last = cat.Flag("last"), From = cat.Str("from") == "left" ? -1 : cat.Str("from") == "right" ? 1 : 0 };
                });
            p.WetStreet = n.Flag("wetStreet");
            Node rail = n.Sub("rail");
            if (rail != null)
                Guard(Path.Combine(folder, rail.Str("image") + ".png"), delegate(string f)
                {
                    p.RailTrain = platform.LoadPicture(f);
                    p.RailY = rail.Num("y");
                    p.RailSpeed = rail.Num("speed", 30);
                    double[] every = rail.Numbers("every");
                    p.RailMin = every[0];
                    p.RailMax = every[1];
                });
            Node passers = n.Sub("passers");
            if (passers != null)
            {
                p.Passers = passers.Strings("people");
                double[] every = passers.Numbers("every");
                p.PasserMin = every[0];
                p.PasserMax = every[1];
            }
            if (n.Has("pigeons")) p.Pigeons = n.Numbers("pigeons");
            foreach (Node o in n.Nodes("objects"))
            {
                ThingDef def = Thing(o.Str("use"), folder);
                if (def != null) p.Things.Add(new PlacedThing { Def = def, X = o.Int("x"), Y = o.Int("y"), Flip = o.Flag("flip") });
            }
            foreach (Node b in n.Nodes("bumps")) p.Bumps.Add(new[] { b.Num("from"), b.Num("to"), b.Num("rise") });
            foreach (object o in n.List("track")) p.Track.Add(Node.Numbers(o));
            Node snow = n.Sub("snow");
            if (snow != null)
            {
                p.HasSnow = true;
                p.SnowOpen = snow.Num("open", 15);
                p.SnowDepth = snow.Num("depth", 10);
                p.Fade = snow.Num("fade", 16);
                foreach (object o in snow.List("zones")) p.Zones.Add(Node.Numbers(o));
                p.Pile = snow.Numbers("pile");
                p.Clear = snow.Numbers("clear");
            }
            Node ground = n.Sub("ground");
            if (ground != null)
                foreach (string time in ground.Keys)
                {
                    Node g = ground.Sub(time);
                    var tone = new GroundTone();
                    string[] rows = { "top", "mid", "low" };
                    for (int i = 0; i < 3; i++)
                    {
                        var pair = g.Strings(rows[i]);
                        tone.Cold[i] = Color(pair[0]);
                        tone.Warm[i] = Color(pair[1]);
                    }
                    var ball = g.Strings("ball");
                    var warm = g.Strings("ballWarm");
                    for (int i = 0; i < 4; i++) { tone.Ball[i] = Color(ball[i]); tone.BallWarm[i] = Color(warm[i]); }
                    p.Ground[time] = tone;
                }
            Node light = n.Sub("light");
            if (light != null) foreach (string time in light.Keys) p.Light[time] = light.Num(time, 1);
            Node water = n.Sub("water");
            if (water != null)
            {
                p.WaterY = water.Int("y"); p.WaterTint = Color(water.Str("tint")); p.Glint = Color(water.Str("glint", "beb4d7"));
                Node tints = water.Sub("tints"), glints = water.Sub("glints");
                if (tints != null) foreach (string time in tints.Keys) p.Tints[time] = Color(tints.Str(time));
                if (glints != null) foreach (string time in glints.Keys) p.Glints[time] = Color(glints.Str(time));
            }
            p.Cake = n.Num("cake", double.NaN);
            Node eggs = n.Sub("eggs");
            if (eggs != null)
            {
                p.Train = eggs.Flag("train") && p.Track.Count > 1;
                Node fox = eggs.Sub("fox");
                if (fox != null && Fox != null && FoxSit != null) p.Fox = new[] { fox.Num("from"), fox.Num("to") };
                foreach (object o in eggs.List("trees")) p.Trees.Add(Node.Numbers(o));
                p.Star = eggs.Flag("star");
                p.PaperBoat = eggs.Flag("paperBoat");
                if (eggs.Has("cats")) p.Cats = eggs.Numbers("cats");
                if (eggs.Has("couple")) p.Couple = eggs.Numbers("couple");
                if (eggs.Has("tiger")) Guard(Path.Combine(folder, "tiger.png"), delegate(string f) { p.TigerFace = platform.LoadPicture(f); p.Tiger = eggs.Numbers("tiger"); });
                if (eggs.Has("sunrise")) p.Sunrise = eggs.Numbers("sunrise");
            }
            if (n.Has("front")) Guard(Path.Combine(folder, n.Str("front") + ".png"), delegate(string f) { p.Front = platform.LoadPicture(f); });
            if (File.Exists(Path.Combine(folder, "depth.png"))) Guard(Path.Combine(folder, "depth.png"), delegate(string f) { p.Depth = platform.LoadPicture(f); });
            return p;
        }

        public Picture Background(PlaceDef place, string time, bool scatter)
        {
            string key = time + (scatter ? "_scatter" : "_grid");
            Picture found;
            if (!place.Backgrounds.TryGetValue(key, out found))
                place.Backgrounds[key] = found = platform.LoadPicture(Path.Combine(place.Folder, key + ".png"));
            return found;
        }

        public static int Color(string hex) { return Convert.ToInt32(hex, 16); }
    }
}
