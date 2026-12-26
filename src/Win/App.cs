using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Meanwhile.Core;

namespace Meanwhile.Win
{
    /// Words shown to the user. One file per language in the data folder.
    static class Words
    {
        static Node table, english;
        public static bool Korean;
        public static void Load(string file, string englishFile)
        {
            table = new Node(Json.Parse(File.ReadAllText(file)));
            english = new Node(Json.Parse(File.ReadAllText(englishFile)));
        }
        public static string Get(string key, params object[] args) { return From(table, key, args); }
        /// The log is always in English.
        public static string InEnglish(string key, params object[] args) { return From(english, key, args); }
        static string From(Node words, string key, object[] args)
        {
            string s = words == null ? key : words.Str(key, key);
            try { return args.Length == 0 ? s : string.Format(s, args); }
            catch (FormatException) { return s; }
        }
    }

    class Files : IPlatform
    {
        public readonly string Home, LogFile, SaveFile;

        public Files(string home)
        {
            Home = home;
            Directory.CreateDirectory(home);
            LogFile = Path.Combine(home, "log.txt");
            SaveFile = Path.Combine(home, "save.json");
            try
            {
                if (File.Exists(LogFile) && new FileInfo(LogFile).Length > 300000)
                {
                    string old = Path.Combine(home, "log.old.txt");
                    File.Delete(old);
                    File.Move(LogFile, old);
                }
            }
            catch (IOException) { }
        }

        public void Log(string key, params object[] args)
        {
            try { lock (this) File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + Words.InEnglish(key, args) + Environment.NewLine, new System.Text.UTF8Encoding(true)); }
            catch (IOException) { }
        }

        public Picture LoadPicture(string path)
        {
            using (var source = new Bitmap(path))
            using (var b = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb))
            {
                source.SetResolution(b.HorizontalResolution, b.VerticalResolution);
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(source, new Rectangle(0, 0, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
                }
                var px = new int[b.Width * b.Height];
                BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(d.Scan0, px, 0, px.Length);
                b.UnlockBits(d);
                return new Picture(b.Width, b.Height, px);
            }
        }

        public Node ReadSave()
        {
            foreach (string f in new[] { SaveFile, SaveFile + ".bak" })
            {
                if (!File.Exists(f)) continue;
                try { return new Node(Json.Parse(File.ReadAllText(f))); }
                catch (Exception) { Log("log.saved_bad"); }
            }
            return null;
        }

        public void WriteSave(string text)
        {
            string next = SaveFile + ".new";
            using (var s = new FileStream(next, FileMode.Create))
            {
                byte[] b = new System.Text.UTF8Encoding(false).GetBytes(text);
                s.Write(b, 0, b.Length);
                s.Flush(true);
            }
            if (File.Exists(SaveFile))
            {
                File.Copy(SaveFile, SaveFile + ".bak", true);
                File.Delete(SaveFile);
            }
            File.Move(next, SaveFile);
        }
    }

    /// Hidden window that receives messages from the mouse hook and Windows itself.
    class Mailbox : NativeWindow
    {
        public Action<Message> Posted;
        public Action Ending;

        public Mailbox() { CreateHandle(new CreateParams { Caption = "Meanwhile mailbox", Style = unchecked((int)0x80000000), ExStyle = 0x80 }); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x11) { m.Result = new IntPtr(1); return; }
            else if (m.Msg == 0x16 && m.WParam != IntPtr.Zero && Ending != null) Ending();
            else if (m.Msg >= 0x8000 && m.Msg < 0x8010 && Posted != null) { Posted(m); return; }
            base.WndProc(ref m);
        }
    }

    partial class App : ApplicationContext
    {
        static readonly double[] Volumes = { .5, 1, 1.8 };

        readonly Files files;
        readonly Library lib;
        readonly Painter painter;
        readonly DesktopLayer layer;
        readonly Pointer pointer;
        readonly Mailbox mail = new Mailbox();
        readonly Activity activity;
        readonly Speaker speaker;
        readonly Board board;
        readonly BoardWindow boardWindow;
        IntPtr boardFront;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Settings settings = new Settings();
        readonly Random random = new Random();
        readonly Dictionary<string, Village> villages = new Dictionary<string, Village>();
        readonly Dictionary<string, DateTime> left = new Dictionary<string, DateTime>();
        readonly Dictionary<string, object> saved = new Dictionary<string, object>();
        readonly bool[] sounds = new bool[Synth.Choices];
        Village village, home;
        DateTime lastNow, lastSave, nextAttach, lastStats;
        bool modeChanged;
        string mode = "", lastDay = "", lastActivity = "watch";
        int volume = 2, frames, statFrames;
        bool signSeen, paused, covered, closing;
        double lastFrame, lastSlow, movedAt;
        TimeSpan statCpu;
        Pt hoverAt;
        struct Trail { public double T, X, Y; }
        readonly List<Trail> trail = new List<Trail>();

        public App(Files f, string dataFolder, bool plain)
        {
            files = f;
            lib = new Library(dataFolder, files);
            painter = new Painter(lib, random);
            DateTime now = DateTime.Now;
            Node save = files.ReadSave();
            string place = "";
            DateTime seen = now;
            signSeen = save != null;
            if (save != null)
            {
                Node s = save.Sub("settings");
                if (s != null)
                {
                    settings.SleepAt = s.Int("sleepAt", 30);
                    settings.WakeAt = M.Clamp(s.Int("wakeAt", 420), 0, 1439);
                    painter.Scatter = s.Flag("scatter");
                    mode = s.Str("activity");
                    signSeen = s.Flag("signSeen", true);
                    volume = M.Clamp(s.Int("volume", 2), 1, 3);
                    for (int i = 0; i < Synth.Choices; i++) sounds[i] = s.Flag(Synth.Buses[i]);
                    sounds[3] |= s.Flag("downpour");
                    foreach (string id in s.Strings("met")) if (lib.CatPlaces.Contains(id)) settings.Met.Add(id);
                    settings.MetDay = s.Str("metDay");
                    settings.BirthMonth = M.Clamp(s.Int("birthMonth"), 0, 12);
                    settings.BirthDay = settings.BirthMonth == 0 ? 0 : M.Clamp(s.Int("birthDay"), 0, 31);
                    settings.CakeDay = s.Str("cakeDay");
                    settings.Found = s.Flag("found");
                    settings.Quiet = Math.Max(0, s.Num("quiet", 0));
                    allOpen = s.Flag("allOpen", true);
                    visited.AddRange(s.Strings("visited"));
                }
                place = save.Str("place");
                lastDay = save.Str("day");
                DateTime.TryParse(save.Str("seen"), CultureInfo.InvariantCulture, DateTimeStyles.None, out seen);
                Node v = save.Sub("villages");
                if (v != null) foreach (string id in v.Keys) saved[id] = v.Raw(id);
            }
            settings.GuitarOn = sounds[2];
            home = Open(lib.PlaceIds[0], now);
            bool first = lastDay == "";
            if (first) { home.NewDay(true); home.AwakeUntil = 1800; }
            bool morning = lastDay != DayOf(now);
            if (!first && morning) home.NewDay(false);
            lastDay = DayOf(now);
            home.Populate();
            if (save != null && seen < now) home.Skip((now - seen).TotalSeconds);
            if (morning) { home.StartMorning(); LookForNew(); }
            files.Log("log.start", WindowsBuild(), home.DaysUsed);
            village = place != "" && place != home.Place.Id && lib.PlaceIds.Contains(place) && Buried(place) <= 0 ? Travel(place, now) : home;
            lastNow = lastSave = lastStats = now;

            activity = new Activity(Path.Combine(Path.Combine(dataFolder, "common"), "activity.json"));
            mail.Ending = delegate { Save(); };
            mail.Posted = OnPosted;
            SystemEvents.SessionSwitch += OnSession;
            speaker = new Speaker(delegate(int e) { files.Log("log.sound_fail", e); });
            speaker.Synth.Volume(Volumes[volume - 1]);
            for (int i = 0; i < Synth.Choices; i++) speaker.Synth.Level(i, sounds[i]);
            speaker.Wake();

            layer = new DesktopLayer(painter.Frame, plain, delegate(string k, object[] a) { files.Log(k, a); });
            painter.Paint(village, 0);
            if (!layer.Attach()) nextAttach = now.AddSeconds(3); else layer.Show();
            pointer = new Pointer(mail.Handle);
            if (pointer.Error != 0) files.Log("log.hook_fail", pointer.Error);
            board = new Board(settings) { Changed = Save };
            try { if (Startup.FollowFolder()) files.Log("log.autostart"); }
            catch (Exception e) { files.Log("log.error", e.Message); }
            FillBoard();
            boardWindow = new BoardWindow(board) { Pressed = board.Press, Dragged = board.Drag, Released = board.Release };
            BuildMenu();
            statCpu = Process.GetCurrentProcess().TotalProcessorTime;
            timer.Interval = 66;
            timer.Tick += delegate { Tick(); };
            timer.Start();
        }

        static string WindowsBuild()
        {
            try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")) return k.GetValue("ProductName") + " " + k.GetValue("CurrentBuild") + "." + k.GetValue("UBR"); }
            catch (Exception) { return "?"; }
        }

        static string DayOf(DateTime t) { return t.AddHours(-5).ToString("yyyy-MM-dd"); }

        void OnSession(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock) activity.Locked = true;
            if (e.Reason == SessionSwitchReason.SessionUnlock) activity.Locked = false;
        }

        // places
        Village Open(string id, DateTime now)
        {
            Village v;
            if (villages.TryGetValue(id, out v)) return v;
            v = new Village(lib.LoadPlace(id), lib, settings, random) { Now = now };
            if (saved.ContainsKey(id))
                try { v.Load(new Node(saved[id])); }
                catch (Exception) { files.Log("log.saved_bad"); }
            v.Thump = delegate(double k) { speaker.Synth.Thud(k); };
            v.Arrived = delegate(string who) { files.Log("log.arrive", Words.InEnglish("person." + who)); };
            if (v.Snow != null)
            {
                v.Snow.Thud = delegate(double k) { speaker.Synth.Thud(k); };
                v.Snow.Crunch = delegate(double k) { speaker.Synth.Crunch(k); };
            }
            villages[id] = v;
            return v;
        }

        Village Travel(string id, DateTime now)
        {
            bool known = villages.ContainsKey(id);
            Village v = Open(id, now);
            v.Now = now;
            DateTime at;
            if (!known) v.Populate();
            else if (left.TryGetValue(id, out at) && now > at) v.Skip((now - at).TotalSeconds);
            v.Activity = lastActivity;
            return v;
        }

        // places that are not open yet lie under snow
        /// Everything stays open for whoever had the village before the snow came.
        bool allOpen;
        readonly List<string> visited = new List<string>();
        const double Thaw = 5;

        double Buried(string id)
        {
            int days = home.DaysUsed - 1;
            bool all = allOpen;
            ShiftDays(ref days, ref all);
            return all ? 0 : M.Clamp((lib.Opens[id] - days) / Thaw, 0, 1);
        }

        bool IsNew(string id) { return lib.Opens[id] > 0 && !allOpen && Buried(id) <= 0 && !visited.Contains(id); }

        /// The signpost calls again on a morning when a place has opened.
        void LookForNew() { if (lib.PlaceIds.Exists(delegate(string id) { return lib.Opens[id] == home.DaysUsed - 1 && IsNew(id); })) signSeen = false; }

        void GoTo(string id)
        {
            if (!visited.Contains(id)) visited.Add(id);
            if (id == village.Place.Id) return;
            DateTime now = DateTime.Now;
            left[village.Place.Id] = now;
            village.Release(0, 0);
            CloseBoard();
            village = Travel(id, now);
            files.Log("log.place", PlaceLabel(id, false));
            Save();
            Refresh();
        }

        // saving
        void Save()
        {
            var s = new Dictionary<string, object>();
            s["sleepAt"] = (double)settings.SleepAt;
            s["wakeAt"] = (double)settings.WakeAt;
            s["scatter"] = painter.Scatter;
            s["activity"] = mode;
            s["signSeen"] = signSeen;
            s["volume"] = (double)volume;
            s["met"] = settings.Met.ConvertAll<object>(delegate(string id) { return id; });
            s["metDay"] = settings.MetDay;
            s["birthMonth"] = (double)settings.BirthMonth;
            s["birthDay"] = (double)settings.BirthDay;
            s["cakeDay"] = settings.CakeDay;
            s["found"] = settings.Found;
            s["quiet"] = Math.Round(settings.Quiet);
            s["allOpen"] = allOpen;
            s["visited"] = visited.ConvertAll<object>(delegate(string id) { return id; });
            for (int i = 0; i < Synth.Choices; i++) s[Synth.Buses[i]] = sounds[i];
            var v = new Dictionary<string, object>(saved);
            foreach (var p in villages) if (p.Value.Place.Home) v[p.Key] = p.Value.Save();
            var o = new Dictionary<string, object>();
            o["version"] = 1.0;
            o["place"] = village.Place.Id;
            o["day"] = lastDay;
            DateTime seen = village == home || !left.ContainsKey(home.Place.Id) ? DateTime.Now : left[home.Place.Id];
            o["seen"] = seen.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
            o["settings"] = s;
            o["villages"] = v;
            try { files.WriteSave(Json.Write(o)); }
            catch (Exception e) { files.Log("log.error", e.Message); }
            lastSave = DateTime.Now;
        }

        // pointer
        void OnPosted(Message m)
        {
            int message = m.Msg;
            if (closing || pointer == null) return;
            if (message == Pointer.Moved) { pointer.Seen(); UpdateHover(); }
            if (message == Pointer.Clicked) HandleClicks();
            if (message == Pointer.Elsewhere && !boardWindow.Contains(new Pt(m.WParam.ToInt32(), m.LParam.ToInt32()))) CloseBoard();
        }

        void Disarm()
        {
            pointer.Arm(false, new Pt());
            painter.HoverX = village.PointerX = board.HoverX = double.NaN;
            painter.SignLit = false;
        }

        void UpdateHover()
        {
            Pt p;
            if (!Native.GetCursorPos(out p) || !layer.Attached) return;
            double x = layer.View.X(p.X), y = layer.View.Y(p.Y);
            Snow snow = village.Snow;
            if (pointer.Holding)
            {
                village.Drag(x, y);
                double t = clock.Elapsed.TotalSeconds;
                trail.Add(new Trail { T = t, X = x, Y = y });
                while (trail.Count > 2 && (t - trail[0].T > .12 || trail.Count > 12)) trail.RemoveAt(0);
                return;
            }
            if (paused || covered || p.X < 0 || p.X >= layer.View.Width || p.Y < 0 || p.Y >= layer.View.Height) { Disarm(); return; }
            bool onBoard = boardWindow.Contains(p), onSign = !onBoard && SignAt(x, y);
            bool can = !onBoard && (onSign || village.CanGrab(x, y)) && layer.IsDesktop(p) && !DesktopLayer.IsIcon(p);
            if (p.X != hoverAt.X || p.Y != hoverAt.Y) movedAt = clock.Elapsed.TotalSeconds;
            hoverAt = p;
            pointer.Arm(can, p);
            village.PointerX = y > village.Place.Floor - 40 ? x : double.NaN;
            board.HoverX = onBoard ? x : double.NaN;
            board.HoverY = y;
            painter.SignLit = can && onSign;
            painter.HoverX = can && !onSign && snow != null && !village.CanTouch(x, y) && snow.BallAt(x, y) == null ? x : double.NaN;
        }

        void HandleClicks()
        {
            Pointer.Click c;
            while (pointer.Next(out c))
            {
                double x = layer.View.X(c.At.X), y = layer.View.Y(c.At.Y);
                if (c.Down)
                {
                    trail.Clear();
                    if (SignAt(x, y)) ToggleBoard();
                    else { CloseBoard(); village.Press(x, y); }
                    painter.HoverX = double.NaN;
                    if (timer.Interval != 33) timer.Interval = 33;
                    continue;
                }
                double vx = 0, vy = 0;
                if (trail.Count > 1 && clock.Elapsed.TotalSeconds - trail[trail.Count - 1].T < .1)
                {
                    Trail a = trail[0], b = trail[trail.Count - 1];
                    double dt = Math.Max(.016, b.T - a.T) * 60;
                    vx = (b.X - a.X) / dt;
                    vy = (b.Y - a.Y) / dt;
                }
                village.Release(vx, vy);
            }
        }

        // frame
        void Refresh()
        {
            layer.FullRedraw = true;
            if (paused && layer.Attached) { painter.Paint(village, 0); layer.Show(); }
        }

        void Tick()
        {
            if (closing) return;
            double t = clock.Elapsed.TotalSeconds, dt = t - lastFrame;
            lastFrame = t;
            DateTime now = DateTime.Now;
            double gap = (now - lastNow).TotalSeconds;
            lastNow = now;
            if (t - lastSlow >= 1) { lastSlow = t; Slow(now); }
            if (gap > 120) { village.Now = now; village.Skip(gap); dt = 0; }
            if (paused) { SetPace(1000); return; }
            village.Visible = !covered && layer.Attached;
            village.Watched = Win.Activity.IdleSeconds < 90;
            settings.Days = home.DaysUsed;
            DateTime shown = now;
            ShiftDate(ref shown);
            village.Update(Math.Min(dt, 2), shown);
            if (covered || !layer.Attached) { SetPace(1000); return; }
            if (pointer.Holding) UpdateHover();
            else
            {
                Pt p;
                if (Native.GetCursorPos(out p) && p.Y > zone && (p.X != hoverAt.X || p.Y != hoverAt.Y || frames % 8 == 0)) UpdateHover();
                else if (p.Y <= zone && !double.IsNaN(village.PointerX)) Disarm();
            }
            bool open = board.Open;
            board.Update(dt);
            if (open && !board.Open) ShowBoard(); else boardWindow.Sync(layer.View);
            painter.SignCalls = signSeen ? 0 : Math.Max(0, .34 * Math.Sin(t * 2.1));
            painter.Paint(village, dt);
            if (uncovered > 0) { uncovered--; layer.FullRedraw = true; }
            layer.Show();
            frames++;
            SetPace(pointer.Holding || village.Lively || t - movedAt < 1 && (!double.IsNaN(painter.HoverX) || !double.IsNaN(board.HoverX)) ? 33 : 66);
        }
        int zone, uncovered;

        /// Rows above the zone are not watched. It grows while the wooden menu is open.
        void RaiseZone()
        {
            int top = village.TouchTop;
            if (board.Open) top = Math.Min(top, board.Top - 4);
            zone = layer.View.Top + top * layer.View.Scale;
            pointer.Watch(covered || paused ? int.MaxValue : zone);
        }

        void ToggleBoard()
        {
            FillBoard();
            board.Ceiling = Math.Max(0, -layer.View.Top / layer.View.Scale);
            if (!signSeen) { signSeen = true; Save(); }
            board.Toggle(SignX, village.Place.Floor);
            boardFront = Native.GetForegroundWindow();
            RaiseZone();
            ShowBoard();
        }

        void CloseBoard()
        {
            if (!board.Open) return;
            board.Close();
            RaiseZone();
            ShowBoard();
        }

        void ShowBoard()
        {
            boardWindow.Sync(layer.View);
            pointer.Listen = board.Open;
            uncovered = 3;
        }

        Thing Sign { get { return village.Things.Find(delegate(Thing t) { return t.HasTag("menu"); }); } }
        int SignX { get { Thing t = Sign; return t == null ? 240 : t.X; } }

        bool SignAt(double x, double y)
        {
            Thing t = Sign;
            if (t == null || t.Def.Sprite == null) return false;
            double left = t.X + t.Def.Sprite.X, top = village.Place.Floor + t.Y + t.Def.Sprite.Y;
            return x >= left - 1 && x < left + t.Def.Sprite.Image.W + 1 && y >= top - 1 && y < village.FloorAt(t.X) - 2 && village.PersonAt(x, y) == null;
        }

        void Choose(string kind) { mode = kind; modeChanged = true; Save(); }

        void ToggleSound(int bus)
        {
            sounds[bus] = !sounds[bus];
            speaker.Synth.Level(bus, sounds[bus]);
            speaker.Wake();
            if (bus == 2)
            {
                settings.GuitarOn = sounds[2];
                if (sounds[2]) village.PlayGuitarNow();
            }
            Save();
        }

        void SetVolume(int level) { volume = level; speaker.Synth.Volume(Volumes[level - 1]); Save(); }

        void TryGoTo(string id)
        {
            try { GoTo(id); }
            catch (Exception e) { files.Log("log.bad_file", id, e.Message); }
        }

        // extra pages of a private build
        partial void AddPages(List<string[]> pages);
        partial void Refill(string page);
        partial void ShiftDate(ref DateTime now);
        partial void ShiftDays(ref int days, ref bool all);
        partial void ExtraCommand(string[] words, string line);

        void FillBoard()
        {
            var main = new List<BoardRow>();
            var pages = new List<string[]> { new[] { "place", "TRAVEL", "place" }, new[] { "sound", "SOUND", "sound" }, new[] { "now", "MOOD", "now" }, new[] { "sleep", "BEDTIME", "sleep" }, new[] { "settings", "SETTINGS", "gear" } };
            AddPages(pages);
            foreach (string[] q in pages)
            {
                string page = q[0];
                main.Add(new BoardRow { Icon = q[2], Text = q[1], Click = delegate { Refill(page); board.Show(page); RaiseZone(); }, On = delegate { return board.ShowsPage(page) || page == "settings" && (board.ShowsPage("about") || board.ShowsPage("birthday")); } });
            }
            board.Pages["main"] = main;
            var places = new List<BoardRow>();
            foreach (string id in lib.PlaceIds)
            {
                string place = id;
                places.Add(new BoardRow { Text = lib.PlaceNamesEn[id].ToUpperInvariant(), More = lib.CountriesEn[id].ToUpperInvariant(), Snow = Buried(id), New = delegate { return IsNew(place); }, Click = delegate { TryGoTo(place); }, On = delegate { return village.Place.Id == place; } });
            }
            board.Pages["place"] = places;
            var sound = new List<BoardRow>();
            for (int i = 0; i < Synth.Choices; i++)
            {
                int bus = i;
                sound.Add(new BoardRow { Text = Synth.Buses[i].ToUpperInvariant(), Click = delegate { ToggleSound(bus); }, On = delegate { return sounds[bus]; } });
            }
            string[] levels = { "SOFT", "MIDDLE", "LOUD" };
            for (int i = 1; i <= 3; i++)
            {
                int level = i;
                sound.Add(new BoardRow { Icon = "v" + i, Text = levels[i - 1], Click = delegate { SetVolume(level); }, On = delegate { return volume == level; } });
            }
            board.Pages["sound"] = sound;
            var now = new List<BoardRow>();
            string[] kinds = { "", "make", "watch", "rest" }, moods = { "AUTO", "BUSY", "QUIET", "COZY" };
            for (int i = 0; i < kinds.Length; i++)
            {
                string kind = kinds[i];
                now.Add(new BoardRow { Text = moods[i], Click = delegate { Choose(kind); }, On = delegate { return mode == kind; } });
            }
            board.Pages["now"] = now;
            bool starts = false;
            try { starts = Startup.On; }
            catch (Exception e) { files.Log("log.error", e.Message); }
            board.Pages["settings"] = new List<BoardRow>
            {
                new BoardRow { Icon = "dots", Label = delegate { return painter.Scatter ? "DOTS SCATTER" : "DOTS GRID"; }, Click = delegate { Dither(!painter.Scatter); } },
                new BoardRow { Text = "START WITH PC", Click = delegate { try { Startup.Turn(!starts); starts = Startup.On; } catch (Exception e) { files.Log("log.error", e.Message); } }, On = delegate { return starts; } },
                new BoardRow { Icon = "cake", Text = "BIRTHDAY", Click = delegate { board.Show("birthday"); RaiseZone(); } },
                new BoardRow { Icon = "place", Text = "ABOUT", Click = delegate { board.Show("about"); RaiseZone(); } },
                new BoardRow { Icon = "quit", Text = "QUIT", Click = Quit }
            };
            var about = new List<BoardRow>();
            foreach (string line in new[] { "MEANWHILE IN YONDER", "A SMALL VILLAGE BEHIND YOUR ICONS.", "NOTHING TO DO. JUST LOOK IN SOMETIMES.", "CLICK, DRAG, THROW." }) about.Add(new BoardRow { Text = line, Note = true });
            board.Pages["about"] = about;
        }

        void SetPace(int ms) { if (timer.Interval != ms) timer.Interval = ms; }

        void Slow(DateTime now)
        {
            string guess = activity.Tick();
            bool chosen = modeChanged;
            modeChanged = false;
            string act = mode != "" && guess != "away" ? mode : guess;
            if (act != lastActivity)
            {
                lastActivity = village.Activity = act;
                village.Nudge(chosen);
            }
            village.Activity = act;
            if (DayOf(now) != lastDay)
            {
                lastDay = DayOf(now);
                home.Now = now;
                home.NewDay(false);
                home.RefreshPeople();
                LookForNew();
            }
            if (!layer.Attached)
            {
                if (now >= nextAttach) { nextAttach = now.AddSeconds(10); if (layer.Attach()) Refresh(); }
            }
            else if (!View.Measure().Same(layer.View)) { files.Log("log.resize"); if (!layer.Attach()) nextAttach = now.AddSeconds(3); Refresh(); }
            else if (!layer.Healthy()) { files.Log("log.reattach"); if (!layer.Attach()) nextAttach = now.AddSeconds(3); Refresh(); }
            bool was = covered;
            covered = !layer.Plain && layer.Covered();
            if (covered && !was) Disarm();
            if (board.Open && (covered || !layer.Attached || Native.GetForegroundWindow() != boardFront)) CloseBoard();
            if (was && !covered) { layer.FullRedraw = true; SetPace(66); }
            RaiseZone();
            if ((now - lastSave).TotalMinutes >= 5) Save();
            if ((now - lastStats).TotalMinutes >= 60) Stats(now);
        }

        public void Stats(DateTime now)
        {
            using (Process me = Process.GetCurrentProcess())
            {
                double span = Math.Max(1, (now - lastStats).TotalSeconds);
                files.Log("log.stats", ((frames - statFrames) / span).ToString("0.0"), ((me.TotalProcessorTime - statCpu).TotalSeconds / span * 100).ToString("0.0"),
                    Math.Max(me.PrivateMemorySize64, me.WorkingSet64) / 1048576, Words.InEnglish("act." + lastActivity));
                statCpu = me.TotalProcessorTime;
            }
            statFrames = frames;
            lastStats = now;
        }

        // menu
        ToolStripMenuItem Item(string key, Action click, Func<bool> check)
        {
            var i = new ToolStripMenuItem(Words.Get(key));
            if (click != null) i.Click += delegate { click(); };
            i.Tag = check;
            return i;
        }

        static void Mark(ToolStripItemCollection items)
        {
            foreach (ToolStripItem i in items)
            {
                var m = i as ToolStripMenuItem;
                if (m == null) continue;
                var check = m.Tag as Func<bool>;
                if (check != null) m.Checked = check();
                Mark(m.DropDownItems);
            }
        }

        ToolStripMenuItem Group(string key, params ToolStripItem[] items)
        {
            ToolStripMenuItem g = Item(key, null, null);
            g.DropDownItems.AddRange(items);
            return g;
        }

        ToolStripMenuItem SoundItem(int bus)
        {
            return Item("menu.sound." + Synth.Buses[bus], delegate { ToggleSound(bus); }, delegate { return sounds[bus]; });
        }

        ToolStripMenuItem VolumeItem(int level)
        {
            return Item("menu.volume." + level, delegate { SetVolume(level); }, delegate { return volume == level; });
        }

        string PlaceLabel(string id, bool korean)
        {
            string name = korean ? lib.PlaceNames[id] : Capital(lib.PlaceNamesEn[id]), land = korean ? lib.Countries[id] : lib.CountriesEn[id].Length < 4 ? lib.CountriesEn[id] : Capital(lib.CountriesEn[id]);
            return land == "" ? name : name + ", " + land;
        }

        static string Capital(string s) { return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant()).Replace("Sar ", "SAR "); }

        void BuildMenu()
        {
            var menu = new ContextMenuStrip();
            var places = Group("menu.place");
            foreach (string id in lib.PlaceIds)
            {
                string place = id;
                var i = new ToolStripMenuItem(PlaceLabel(id, Words.Korean)) { Tag = new Func<bool>(delegate { return village.Place.Id == place; }) };
                i.Click += delegate { TryGoTo(place); };
                i.Name = id;
                places.DropDownItems.Add(i);
            }
            places.DropDownOpening += delegate { foreach (ToolStripItem i in places.DropDownItems) i.Visible = Buried(i.Name) <= 0; };
            menu.Items.AddRange(new ToolStripItem[]
            {
                places,
                Group("menu.sound", SoundItem(0), SoundItem(1), SoundItem(2), SoundItem(3), new ToolStripSeparator(), VolumeItem(1), VolumeItem(2), VolumeItem(3)),
                new ToolStripSeparator(),
                Item("menu.pause", TogglePause, delegate { return paused; }),
                Item("menu.quit", Quit, null)
            });
            menu.Opening += delegate { Mark(menu.Items); };
            tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.Text = Words.Get("tray.tip");
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
        }

        void Dither(bool scatter) { painter.Scatter = scatter; Save(); Refresh(); }

        void TogglePause()
        {
            paused = !paused;
            CloseBoard();
            Disarm();
            if (!paused) { lastFrame = clock.Elapsed.TotalSeconds; SetPace(66); }
        }

        public void Quit()
        {
            if (closing) return;
            closing = true;
            timer.Stop();
            Save();
            Stats(DateTime.Now);
            pointer.Dispose();
            SystemEvents.SessionSwitch -= OnSession;
            layer.Dispose();
            tray.Visible = false;
            tray.Dispose();
            boardWindow.Dispose();
            speaker.Dispose();
            files.Log("log.stop");
            ExitThread();
        }

        public void Emergency() { try { Save(); tray.Visible = false; } catch (Exception) { } }

        /// Lets the automated check drive the app without a tray.
        public string Command(string line)
        {
            string[] a = line.Split(' ');
            if (a[0] == "place") GoTo(a[1]);
            else if (a[0] == "time") { settings.PreviewTime = a[1] == "now" ? "" : a[1]; village.Resettle(); }
            else if (a[0] == "everyone") { settings.PreviewEveryone = true; home.RefreshPeople(); }
            else if (a[0] == "dither") Dither(a[1] == "scatter");
            else if (a[0] == "sound") { int b = int.Parse(a[1]); sounds[b] = true; speaker.Synth.Level(b, true); speaker.Wake(); }
            else if (a[0] == "birthday") { settings.BirthMonth = int.Parse(a[1]); settings.BirthDay = int.Parse(a[2]); }
            else if (a[0] == "snow") village.Snow.AddLayer(2.5);
            else if (a[0] == "board") { if (!board.Open) ToggleBoard(); if (a.Length > 1) board.Show(a[1]); RaiseZone(); }
            else if (a[0] == "now") Choose(a.Length > 1 ? a[1] : "");
            else if (a[0] == "stats") Stats(DateTime.Now);
            else if (a[0] == "quit") Quit();
            ExtraCommand(a, line);
            return line;
        }
    }

    static class Program
    {
        const string Title = "Meanwhile in Yonder";
        static App app;
        static Files files;
        static int errors;

        [STAThread]
        static int Main(string[] args)
        {
            Native.AwareOfDpi();
            string root = AppDomain.CurrentDomain.BaseDirectory, data = Path.Combine(root, "data"), commands = null;
            string homeFolder = Environment.GetEnvironmentVariable("MEANWHILE_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meanwhile");
            bool plain = false;
            foreach (string a in args)
            {
                if (a == "--window") plain = true;
                if (a.StartsWith("--commands=")) commands = a.Substring(11);
                if (a.StartsWith("--wave=")) return Wave(a.Substring(7));
            }
            bool mine;
            using (var once = new Mutex(true, "Meanwhile.Yonder", out mine))
            {
                if (!mine) return 0;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Words.Korean = (Environment.GetEnvironmentVariable("MEANWHILE_LANGUAGE") ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "ko";
                string words = Path.Combine(data, Words.Korean ? "text.ko.json" : "text.en.json");
                if (!File.Exists(words))
                {
                    MessageBox.Show(Words.Korean ? "data 폴더를 찾지 못했습니다. 압축을 모두 푼 다음 실행해 주세요." : "The data folder is missing. Please unpack the whole zip file first.", Title);
                    return 1;
                }
                Words.Load(words, Path.Combine(data, "text.en.json"));
                Thread.CurrentThread.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
                files = new Files(homeFolder);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Failed(e.Exception, ++errors > 5); };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Failed(e.ExceptionObject as Exception, true); };
                try { app = new App(files, data, plain); }
                catch (Exception e) { Failed(e, true); return 1; }
                if (commands != null) FollowCommands(commands);
                Application.Run(app);
            }
            return 0;
        }

        static void Failed(Exception e, bool fatal)
        {
            files.Log("log.error", e == null ? "?" : e.ToString());
            if (!fatal) return;
            if (app != null) app.Emergency();
            MessageBox.Show(Words.Get("msg.crash"), Title);
            Environment.Exit(1);
        }

        static void FollowCommands(string file)
        {
            var t = new System.Windows.Forms.Timer { Interval = 200 };
            t.Tick += delegate
            {
                if (!File.Exists(file)) return;
                string[] lines = File.ReadAllLines(file);
                File.Delete(file);
                foreach (string l in lines) if (l != "") app.Command(l);
            };
            t.Start();
        }

        /// Writes each sound to a file so that levels can be measured.
        static int Wave(string folder)
        {
            for (int bus = 0; bus < Synth.Choices; bus++)
            {
                var synth = new Synth();
                synth.Volume(1);
                synth.Level(bus, true);
                using (var w = new BinaryWriter(File.Create(Path.Combine(folder, Synth.Buses[bus] + ".pcm"))))
                {
                    var s = new short[2048];
                    for (int i = 0; i < 640; i++) { synth.Fill(s); foreach (short x in s) w.Write(x); }
                }
            }
            return 0;
        }
    }
}
