using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// Snow that covers places nobody can travel to yet, and the little calendar.
    public partial class Board
    {
        class Crumb { public double X, Y, Vx, Vy, Life; }
        readonly List<Crumb> crumbs = new List<Crumb>();
        readonly Random chance = new Random();
        double time, shakenAt = -9;
        BoardRow shaken;
        int month;

        static double Wave(double s, double x) { return Math.Sin(x * .045 + s) + Math.Sin(x * .11 + s * 2.3) * .7 + Math.Sin(x * .29 + s * 1.7) * .35; }

        /// Knocking on the board only loosens a little powder.
        void Shake(BoardRow r, double x, double y)
        {
            shaken = r;
            shakenAt = time;
            int left = SubX + 6, wide = ColumnWidth - 10;
            if (Columns == 2 && x >= SubX + 1 + ColumnWidth) left += ColumnWidth;
            for (int i = 0; i < 24 && crumbs.Count < 90; i++)
                crumbs.Add(new Crumb { X = left + chance.NextDouble() * wide, Y = y - 2 + chance.NextDouble() * 5, Vx = chance.NextDouble() * .6 - .3, Vy = chance.NextDouble() * .9 - .7, Life = 12 + chance.Next(12) });
        }

        bool[] snow;
        int snowX, snowY, snowW, snowH;

        bool Snowy(int px, int py) { px -= snowX; py -= snowY; return px >= 0 && py >= 0 && px < snowW && py < snowH && snow[py * snowW + px]; }
        void Pile(int px, int py, bool on) { px -= snowX; py -= snowY; if (px >= 0 && py >= 0 && px < snowW && py < snowH) snow[py * snowW + px] = on; }

        void Drifts()
        {
            List<BoardRow> rows = Pages[page];
            if (!rows.Exists(delegate(BoardRow r) { return r.Snow > 0; })) return;
            int lines = Lines, pitch = Pitch, first = bottom - lines * pitch - 4;
            snowX = SubX + 2; snowW = SubWidth - 4; snowH = lines * pitch + 6; snowY = first - 1;
            if (snow == null || snow.Length != snowW * snowH) snow = new bool[snowW * snowH];
            Array.Clear(snow, 0, snow.Length);
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Snow > 0) Drift(rows[i], SubX + i / lines * ColumnWidth, first + i % lines * pitch, pitch);
            // drifts that touch run together
            for (int i = 0; i + 1 < rows.Count; i++)
            {
                if (rows[i].Snow < .9 || rows[i + 1].Snow < .9 || i % lines == lines - 1) continue;
                int left = SubX + i / lines * ColumnWidth + 2, y = first + (i % lines + 1) * pitch;
                for (int x = left; x < left + ColumnWidth - 1; x++)
                {
                    int low = y + 7;
                    while (low > y && !Snowy(x, low)) low--;
                    int high = y - 7;
                    while (high < y && !Snowy(x, high)) high++;
                    if (high < y && low > y) for (int k = high; k < low; k++) Pile(x, k, true);
                }
            }
            // names of open places stay readable
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Snow <= 0)
                    for (int y = 2; y < pitch - 2; y++) for (int x = 0; x < ColumnWidth; x++) Pile(SubX + i / lines * ColumnWidth + x, first + i % lines * pitch + y, false);
            for (int y = snowY; y < snowY + snowH; y++)
                for (int x = snowX; x < snowX + snowW; x++)
                {
                    if (!Snowy(x, y)) continue;
                    int a = x - snowX, b = y - snowY, c = !Snowy(x, y - 1) ? 0xf0f4fb : !Snowy(x, y - 2) ? 0xdee5f3 : !Snowy(x, y + 1) ? 0xacb9d8 : (a * 31 + b * 17 + a * b) % 41 == 0 ? 0xbcc7e2 : (a * 13 + b * 29 + a * b * 3) % 37 == 0 ? 0xd6dff0 : 0xc8d3e9;
                    Dot(x, y, c);
                }
            foreach (Crumb b in crumbs) Dot(M.Round(b.X), M.Round(b.Y), 0xecf1fa);
        }

        /// One drift leans to a side, has ragged ends and lumps that hang down. As it melts the tops of the letters come out first.
        void Drift(BoardRow r, int left, int top, int pitch)
        {
            int seed = 7;
            foreach (char c in r.Shown) seed = (seed * 31 + c) % 99991;
            var own = new Random(seed);
            Func<double, double, double> pick = delegate(double p, double q) { return p + own.NextDouble() * (q - p); };
            double s = pick(0, 6), lean = (own.Next(2) * 2 - 1) * pick(.8, 2.2), startSlope = pick(3, 6), endSlope = pick(3, 7), k = r.Snow;
            int from = left + 3 + own.Next(5), to = left + ColumnWidth - own.Next(9), jolt = 0;
            if (r == shaken && time - shakenAt < .3) jolt = (int)((time - shakenAt) / .07) % 2 == 0 ? 1 : -1;
            var lumps = new int[3 + own.Next(2)][];
            for (int i = 0; i < lumps.Length; i++) lumps[i] = new[] { own.Next(from + 6, to - 6), own.Next(2, 5), own.Next(1, 4) };
            for (int x = from; x < to; x++)
            {
                double u = (x - from) / (double)(to - from), end = Math.Sqrt(Math.Min(1, Math.Min((x - from + 1) / startSlope, (to - x) / endSlope)));
                double full = pitch - .4 + Wave(s, x - left) * 1.1 + lean * (u - .5) * 2;
                int high = M.Round((full * k + (Wave(s * 3, x - left) * 1.5 + lean * (u - .5) * 3) * Math.Min(1, (1 - k) * 3) - 1.6 * (1 - k)) * end), low = 0;
                foreach (int[] l in lumps) if (Math.Abs(x - l[0]) <= l[1]) low = Math.Max(low, M.Round(l[2] * k * (1 - Math.Pow(Math.Abs(x - l[0]) / (l[1] + 1.0), 2))));
                if (high > 0) for (int y = -low; y < high; y++) Pile(x + jolt, top + pitch - 2 - y, true);
            }
        }

        // the calendar
        int MonthDays { get { return month == 2 ? 29 : DateTime.DaysInMonth(2024, month); } }

        int DayAt(double px, double py)
        {
            int c = (int)Math.Floor((px - SubX - 5) / DaySize), r = (int)Math.Floor((py - (bottom - SubHeight + 16)) / WeekSize), d = r * 7 + c + 1;
            return c >= 0 && c < 7 && r >= 0 && r < 5 && d <= MonthDays ? d : 0;
        }

        /// -1 and 1 turn the month, 2 is no birthday.
        int CalendarButton(double px, double py)
        {
            double y = py - (bottom - SubHeight);
            if (y >= 3 && y < 15) return px < SubX + 18 ? -1 : px >= SubX + SubWidth - 18 ? 1 : 0;
            return y >= SubHeight - 14 ? 2 : 0;
        }

        void PressCalendar(double px, double py)
        {
            int d = DayAt(px, py), button = CalendarButton(px, py);
            if (d > 0) { settings.BirthMonth = month; settings.BirthDay = d; settings.CakeDay = ""; }
            else if (button == 2) settings.BirthMonth = settings.BirthDay = 0;
            else { if (button != 0) month = (month + button + 11) % 12 + 1; return; }
            if (Changed != null) Changed();
        }

        void Calendar()
        {
            int top = bottom - SubHeight, over = double.IsNaN(HoverX) ? 0 : DayAt(HoverX, HoverY), button = double.IsNaN(HoverX) || HoverX < SubX ? 0 : CalendarButton(HoverX, HoverY);
            Panel(SubX, top, SubWidth, SubHeight);
            Bits(Icons["left"], SubX + 6, top + 6, button == -1 ? 0xffdc8a : 0xc49a6c);
            Bits(Icons["right"], SubX + SubWidth - 12, top + 6, button == 1 ? 0xffdc8a : 0xc49a6c);
            Text(Months[month - 1], SubX + SubWidth / 2 - Width(Months[month - 1]) / 2, top + 6, 0xe0d4bc);
            for (int d = 1; d <= MonthDays; d++)
            {
                int x = SubX + 5 + (d - 1) % 7 * DaySize, y = top + 16 + (d - 1) / 7 * WeekSize;
                bool on = settings.BirthDay == d && settings.BirthMonth == month;
                if (on || over == d) Box(x, y, DaySize, WeekSize - 1, on ? 0x7d5a46 : 0x664839);
                string s = d.ToString();
                Text(s, x + (DaySize - Width(s) + 1) / 2, y + 2, on ? 0xffdc8a : 0xb8a48c);
            }
            bool none = settings.BirthDay == 0;
            if (button == 2) Box(SubX + 4, bottom - 14, SubWidth - 8, 10, 0x664839);
            Bits(Icons[none ? "on" : "off"], SubX + 7, bottom - 11, none ? 0xffdc8a : 0xc49a6c);
            Text("NOT TELLING", SubX + 16, bottom - 11, none ? 0xffdc8a : 0xb8a48c);
        }
    }
}
