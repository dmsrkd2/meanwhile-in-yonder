using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public class BoardRow
    {
        public string Icon = "", Text;
        /// Fainter words after the text.
        public string More = "";
        /// Only to be read.
        public bool Note;
        /// Text that changes, instead of Text.
        public Func<string> Label;
        public string Shown { get { return Label != null ? Label() : Text; } }
        public Func<bool> On;
        public Action Click;
        /// How deep the row lies under snow, 0 to 1. Buried rows cannot be chosen.
        public double Snow;
        /// Blinks until it is chosen for the first time.
        public Func<bool> New;
    }

    /// The wooden menu that opens from the signpost. Everything is in canvas pixels.
    public partial class Board
    {
        const int RowHeight = 13, MainWidth = 54, Radius = 22;
        const double CloseAfter = 30;
        const int DaySize = 11, WeekSize = 10;
        static readonly string[] Months = { "JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC" };

        static readonly Dictionary<char, string> Font = new Dictionary<char, string>
        {
            { 'A', ".#./#.#/###/#.#/#.#" }, { 'B', "##./#.#/##./#.#/##." }, { 'C', ".##/#../#../#../.##" }, { 'D', "##./#.#/#.#/#.#/##." }, { 'E', "###/#../##./#../###" },
            { 'F', "###/#../##./#../#.." }, { 'G', ".##/#../#.#/#.#/.##" }, { 'H', "#.#/#.#/###/#.#/#.#" }, { 'I', "#/#/#/#/#" }, { 'J', "..#/..#/..#/#.#/.#." }, { 'K', "#.#/#.#/##./#.#/#.#" },
            { 'L', "#../#../#../#../###" }, { 'M', "#...#/##.##/#.#.#/#...#/#...#" }, { 'N', "#..#/##.#/#.##/#..#/#..#" }, { 'O', ".#./#.#/#.#/#.#/.#." }, { 'P', "##./#.#/##./#../#.." },
            { 'Q', ".#./#.#/#.#/##./.##" }, { 'R', "##./#.#/##./#.#/#.#" }, { 'S', ".##/#../.#./..#/##." }, { 'T', "###/.#./.#./.#./.#." }, { 'U', "#.#/#.#/#.#/#.#/.##" }, { 'V', "#.#/#.#/#.#/#.#/.#." },
            { 'W', "#...#/#...#/#.#.#/##.##/#...#" }, { 'X', "#.#/#.#/.#./#.#/#.#" }, { 'Y', "#.#/#.#/.#./.#./.#." }, { 'Z', "###/..#/.#./#../###" },
            { '0', "###/#.#/#.#/#.#/###" }, { '1', ".#./##./.#./.#./###" }, { '2', "###/..#/###/#../###" }, { '3', "###/..#/###/..#/###" }, { '4', "#.#/#.#/###/..#/..#" }, { '5', "###/#../###/..#/###" },
            { '6', "###/#../###/#.#/###" }, { '7', "###/..#/.#./.#./.#." }, { '8', "###/#.#/###/#.#/###" }, { '9', "###/#.#/###/..#/###" }, { ':', "./#/./#/." }, { '.', "././././#" }, { ',', "../../../.#/#." }, { '-', ".../.../###/.../..." }, { ' ', "../../../../.." }
        };

        static readonly Dictionary<string, string> Icons = new Dictionary<string, string>
        {
            { "place", "..#../.####/..#../####./..#.." }, { "sound", "..##./..#.#/..#../###../###.." }, { "now", "##.##/#####/##.##/##.##/#####" }, { "sleep", ".##../##.../##.../###.#/.###." },
            { "sun", "#.#.#/.###./#####/.###./#.#.#" }, { "on", "...../.###./.###./.###./....." }, { "off", "...../.###./.#.#./.###./....." }, { "dots", "#...#/..#../#...#/..#../#...#" }, { "quit", "###../#..#./#.###/#..#./###.." }, { "gear", "#.#.#/.###./##.##/.###./#.#.#" }, { "test", "#####/.#.#./.#.#./#####/#####" }, { "play", ".#.../.##../.###./.##../.#..." },
            { "left", "...#./..##./.###./..##./...#." }, { "right", ".#.../.##../.###./.##../.#..." }, { "cake", "#.#.#/#.#.#/#####/#...#/#####" },
            { "v1", "...../...../...../#..../#...." }, { "v2", "...../...../..#../#.#../#.#.." }, { "v3", "....#/....#/..#.#/#.#.#/#.#.#" }
        };

        public readonly Dictionary<string, List<BoardRow>> Pages = new Dictionary<string, List<BoardRow>>();
        public Action Changed;
        public bool Open;
        public double HoverX = double.NaN, HoverY;

        readonly Settings settings;
        string page = "";
        int x, bottom;
        double idle, turned;
        bool wake, hourHand;
        int hand;
        double lastAngle;

        public Board(Settings s) { settings = s; }

        List<BoardRow> Main { get { return Pages["main"]; } }
        int Pitch { get { return page == "place" && Columns == 1 && Pages[page].Count > MostRows ? 11 : RowHeight; } }
        int MainHeight { get { return Main.Count * RowHeight + 7; } }
        int SubX { get { return x + MainWidth + 3; } }
        /// Long lists are split into two columns.
        const int MostRows = 8;
        /// First row of the picture that is on the screen. The places stand in one tall list with their countries when it fits.
        public int Ceiling;
        bool TallPlaces { get { return page == "place" && bottom - Pages[page].Count * 11 - 7 > Ceiling + 4; } }
        int Lines { get { int n = Pages[page].Count; return Columns == 2 ? (n + 1) / 2 : n; } }
        int Columns { get { return Pages[page].Count > MostRows && !TallPlaces ? 2 : 1; } }
        string MoreOf(BoardRow r) { return Columns == 2 ? "" : r.More; }
        int ColumnWidth
        {
            get
            {
                int w = 55;
                foreach (BoardRow r in Pages[page]) w = Math.Max(w, (r.Note ? 11 : 19) + Width(r.Shown) + (MoreOf(r) == "" ? 0 : 3 + Width(MoreOf(r))));
                return w;
            }
        }
        int SubWidth { get { return page == "birthday" ? DaySize * 7 + 9 : page == "sleep" ? 66 : ColumnWidth * Columns + 3; } }
        int SubHeight { get { return page == "birthday" ? WeekSize * 5 + 31 : page == "sleep" ? 90 : Lines * Pitch + 7; } }
        int DialX { get { return SubX + SubWidth / 2; } }
        int DialY { get { return bottom - SubHeight + 27; } }
        public int Top { get { return bottom - Math.Max(MainHeight, page == "" ? 0 : SubHeight); } }

        public void Toggle(int signX, int floor)
        {
            Open = !Open;
            page = "";
            idle = 0;
            hand = 0;
            x = M.Clamp(signX + 9, 30, 250);
            if (reopen != "") { page = reopen; reopen = ""; }
            bottom = floor - 27;
        }

        /// Opens on this page the next time.
        public string Reopen { set { reopen = value; } }
        string reopen = "";
        public void Close() { Open = false; hand = 0; crumbs.Clear(); }
        public void Show(string name)
        {
            page = page == name ? "" : name;
            if (page == "birthday") month = settings.BirthDay > 0 ? settings.BirthMonth : Math.Max(1, month);
        }
        public bool ShowsPage(string name) { return page == name; }

        public void Update(double dt)
        {
            time += dt;
            for (int i = crumbs.Count - 1; i >= 0; i--)
            {
                Crumb b = crumbs[i];
                b.X += b.Vx * dt * 20;
                b.Y += b.Vy * dt * 20;
                b.Vy += dt * 3.2;
                b.Life -= dt * 20;
                if (b.Life < 0 || b.Y >= bottom) crumbs.RemoveAt(i);
            }
            if (!Open || hand != 0) return;
            idle = double.IsNaN(HoverX) ? idle + dt : 0;
            if (idle > CloseAfter) Close();
        }

        public bool Hit(double px, double py)
        {
            if (!Open || py >= bottom) return false;
            return px >= x && px < x + MainWidth && py >= bottom - MainHeight || page != "" && px >= SubX && px < SubX + SubWidth && py >= bottom - SubHeight;
        }

        BoardRow RowAt(double px, double py)
        {
            bool main = px < x + MainWidth;
            if (!main && (page == "sleep" || page == "birthday")) return null;
            var rows = main ? Main : Pages[page];
            int lines = main ? rows.Count : Lines, pitch = main ? RowHeight : Pitch, i = (int)Math.Floor((py - (bottom - lines * pitch - 4)) / pitch);
            if (i < 0 || i >= lines) return null;
            if (!main && px >= SubX + 1 + ColumnWidth) i += lines;
            return i < rows.Count && !rows[i].Note ? rows[i] : null;
        }

        /// 1 and 2 choose a time, 3 switches sleeping off.
        int ClockLine(double px, double py)
        {
            if (page != "sleep" || px < SubX || px >= SubX + SubWidth) return 0;
            int i = (int)Math.Floor((py - (bottom - 37)) / 11);
            return i >= 0 && i < 3 ? i + 1 : 0;
        }

        public void Press(double px, double py)
        {
            idle = 0;
            BoardRow row = RowAt(px, py);
            if (row != null) { if (row.Snow > 0) Shake(row, px, py); else if (row.Click != null) row.Click(); return; }
            if (page == "birthday" && px >= SubX) { PressCalendar(px, py); return; }
            if (page != "sleep" || px < SubX) return;
            int line = ClockLine(px, py);
            if (line == 1 || line == 2) { wake = line == 2; if (settings.SleepAt < 0) Switch(); return; }
            if (line == 3) { Switch(); return; }
            double dx = px - DialX, dy = py - DialY, d = Math.Sqrt(dx * dx + dy * dy);
            if (d > Radius + 3 || settings.SleepAt < 0) return;
            hourHand = d < 11;
            hand = 1;
            lastAngle = Math.Atan2(dx, -dy);
            int t = Time;
            double shown = hourHand ? t % 720 / 720.0 : t % 60 / 60.0, off = lastAngle / (2 * Math.PI) - shown;
            off -= Math.Round(off);
            turned = t + off * (hourHand ? 720 : 60);
            Set(turned);
        }

        int lastSleep = 30;
        void Switch()
        {
            if (settings.SleepAt < 0) settings.SleepAt = lastSleep;
            else { lastSleep = settings.SleepAt; settings.SleepAt = -1; }
            if (Changed != null) Changed();
        }

        int Time { get { return wake ? settings.WakeAt : Math.Max(0, settings.SleepAt); } }

        void Set(double t)
        {
            int v = ((int)Math.Round(t) % 1440 + 1440) % 1440;
            if (wake) settings.WakeAt = v; else settings.SleepAt = v;
        }

        public bool Dragging { get { return hand != 0; } }

        /// A full turn of the long hand is an hour, a full turn of the short hand twelve hours.
        public void Drag(double px, double py)
        {
            if (hand == 0) return;
            double a = Math.Atan2(px - DialX, -(py - DialY)), step = a - lastAngle;
            if (step > Math.PI) step -= 2 * Math.PI;
            if (step < -Math.PI) step += 2 * Math.PI;
            lastAngle = a;
            turned += step / (2 * Math.PI) * (hourHand ? 720 : 60);
            Set(turned);
        }

        public void Release()
        {
            if (hand == 0) return;
            hand = 0;
            if (Changed != null) Changed();
        }

        // drawing
        static int Width(string s)
        {
            int w = 0;
            foreach (char c in s) w += Font.ContainsKey(c) ? Font[c].IndexOf('/') + 1 : 0;
            return w;
        }

        void Bits(string rows, int px, int py, int color)
        {
            string[] r = rows.Split('/');
            for (int j = 0; j < r.Length; j++) for (int i = 0; i < r[j].Length; i++) if (r[j][i] == '#') Dot(px + i, py + j, color);
        }

        void Text(string s, int px, int py, int color)
        {
            foreach (char c in s)
            {
                string g;
                if (!Font.TryGetValue(c, out g)) continue;
                Bits(g, px, py, color);
                px += g.IndexOf('/') + 1;
            }
        }

        void Panel(int px, int py, int w, int h)
        {
            Box(px + 1, py - 1, w - 2, h + 2, 0x2a2438);
            Box(px - 1, py + 1, w + 2, h - 2, 0x2a2438);
            Box(px, py, w, h, 0x2a2438);
            Box(px, py + 1, w, h - 2, 0x6a4a3a);
            Box(px + 1, py, w - 2, h, 0x6a4a3a);
            Box(px + 1, py + 1, w - 2, h - 2, 0x54392f);
        }

        void Rows(List<BoardRow> rows, int px, int w, bool isMain)
        {
            int lines = isMain ? rows.Count : Lines, pitch = isMain ? RowHeight : Pitch, h = lines * pitch + 7, each = isMain ? w - 3 : ColumnWidth, left = px;
            Panel(px, bottom - h, w, h);
            BoardRow over = !double.IsNaN(HoverX) && Hit(HoverX, HoverY) && HoverX < x + MainWidth == isMain ? RowAt(HoverX, HoverY) : null;
            if (over != null && over.Snow > 0) over = null;
            for (int i = 0; i < rows.Count; i++)
            {
                BoardRow r = rows[i];
                int y = bottom - lines * pitch - 4 + i % lines * pitch;
                px = left + i / lines * each;
                bool on = r.On != null && r.On();
                if (r == over || isMain && on) Box(px + 3, y + 1, each - 3, pitch - 2, isMain && on ? 0x7d5a46 : 0x664839);
                if (r.Note) { Text(r.Shown, px + 6, y + 4, i == 0 ? 0xffdc8a : 0xe0d4bc); continue; }
                if (r.New != null && r.New() && time % 1 < .5) on = true;
                int mid = y + pitch / 2 - 2;
                string icon = r.Icon != "" ? r.Icon : on ? "on" : "off";
                Bits(Icons[icon], px + 6, mid, on ? 0xffdc8a : r.Icon == "" ? 0x8a6a54 : 0xc49a6c);
                Text(r.Shown, px + 15, mid, on ? 0xffdc8a : 0xe0d4bc);
                if (!isMain && MoreOf(r) != "") Text(MoreOf(r), px + 18 + Width(r.Shown), mid, on ? 0xc49a6c : 0x9a7a60);
            }
        }

        static string Clock(int t) { return (t / 60).ToString("00") + ":" + (t % 60).ToString("00"); }

        void Hand(double turn, int length, int color, int w)
        {
            double a = turn * 2 * Math.PI;
            for (int i = 0; i < length * 2; i++) Box(DialX + Math.Sin(a) * i / 2, DialY - Math.Cos(a) * i / 2, w, w, color);
        }

        void Dial()
        {
            int px = SubX, top = bottom - SubHeight;
            bool off = settings.SleepAt < 0;
            Panel(px, top, SubWidth, SubHeight);
            for (int j = -Radius - 2; j <= Radius + 2; j++)
                for (int i = -Radius - 2; i <= Radius + 2; i++)
                {
                    double d = Math.Sqrt(i * i + j * j);
                    if (d <= Radius + 1.4) Dot(DialX + i, DialY + j, d > Radius - .4 ? 0xc49a6c : wake ? 0x6a86a8 : 0x262a50);
                }
            for (int h = 0; h < 12; h++)
            {
                double a = h * Math.PI / 6;
                int s = h % 3 == 0 ? 2 : 1;
                Box(DialX + Math.Sin(a) * (Radius - 4), DialY - Math.Cos(a) * (Radius - 4), s, s, h % 3 == 0 ? 0xf3cf8a : 0x9a9cc0);
            }
            if (!off)
            {
                int t = Time;
                Hand(t % 720 / 720.0, 11, 0xe8e4da, 2);
                Hand(t % 60 / 60.0, 17, 0xffdc8a, 1);
                double m = t % 60 / 60.0 * 2 * Math.PI;
                Box(DialX - 1 + Math.Sin(m) * 17, DialY - 1 - Math.Cos(m) * 17, 3, 3, hand != 0 && !hourHand ? 0xffffff : 0xfff3c0);
            }
            string[] texts = { "BED " + (off ? "--:--" : Clock(settings.SleepAt)), "WAKE " + Clock(settings.WakeAt), "NO SLEEP" };
            string[] icons = { "sleep", "sun", off ? "on" : "off" };
            int over = double.IsNaN(HoverX) ? 0 : ClockLine(HoverX, HoverY);
            for (int i = 0; i < 3; i++)
            {
                int y = bottom - 37 + i * 11;
                bool on = i == 2 ? off : !off && wake == (i == 1);
                if (on && i < 2 || over == i + 1) Box(px + 4, y, SubWidth - 8, 9, on && i < 2 ? 0x7d5a46 : 0x664839);
                Bits(Icons[icons[i]], px + 9, y + 2, on ? 0xffdc8a : 0xc49a6c);
                Text(texts[i], px + 19, y + 2, on ? 0xffdc8a : 0xb8a48c);
            }
        }

        public const int PixelW = 220, PixelH = 176;
        /// The menu as a small picture; 0 is see-through.
        public readonly int[] Pixels = new int[PixelW * PixelH];
        public int PixelX { get { return x - 2; } }
        public int PixelY { get { return bottom + 2 - PixelH; } }

        void Dot(int px, int py, int c)
        {
            px -= PixelX;
            py -= PixelY;
            if (px >= 0 && py >= 0 && px < PixelW && py < PixelH) Pixels[py * PixelW + px] = c;
        }

        void Box(double px, double py, int w, int h, int c)
        {
            int x0 = M.Round(px), y0 = M.Round(py);
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) Dot(x0 + i, y0 + j, c);
        }

        public void Paint()
        {
            Array.Clear(Pixels, 0, Pixels.Length);
            if (!Open) return;
            Rows(Main, x, MainWidth, true);
            if (page == "sleep") Dial();
            else if (page == "birthday") Calendar();
            else if (page != "") { Rows(Pages[page], SubX, SubWidth, false); if (page == "place") Drifts(); }
        }
    }
}
