using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public partial class Painter
    {
        static readonly int[][] PartyColors =
        {
            new[] { 0xd63e3a, 0xfaf6ee }, new[] { 0x78bedc, 0xfaf6ee }, new[] { 0xaa82d2, 0xffde6e }, new[] { 0x6ebe78, 0xfaf6ee }, new[] { 0xec828c, 0xffde6e }, new[] { 0xf0a850, 0xfaf6ee }
        };
        static readonly string[] Cone = { "..y..", "..a..", ".aba.", ".baa.", "aabaa" }, SmallCone = { ".y.", ".a.", "aba", "aaa" };
        static readonly string[] CakeRows =
        {
            "....r..r.", ".wrwrwrwr", ".wwwwwwww", ".wwwwwwww", ".ssssssss", ".ssssssss", ".wwwwwwww", ".cwwwwwwc", ".kllllllk", "..KkkkkK.", "..KkkkkK.", "..KkkkkK.", "..KkkkkK."
        };
        const int EyeColor = 0x2a2438;

        struct Head { public int X, Base; public bool Hatted; }
        readonly Dictionary<int, Head> heads = new Dictionary<int, Head>();
        readonly Dictionary<int, int[]> dogHeads = new Dictionary<int, int[]>();

        /// Finds where a paper hat sits on a figure by looking for its eyes.
        Head HeadOf(int row, int col)
        {
            Head h;
            if (heads.TryGetValue(row * 100 + col, out h)) return h;
            int cell = lib.Cell, eyes = 0, sum = 0, eyeRow = 0, top = cell;
            for (int y = 0; y < cell; y++)
                for (int x = 0; x < cell; x++)
                {
                    int c = lib.PeopleSheet.Px[(row * cell + y) * lib.PeopleSheet.W + col * cell + x];
                    if (((uint)c >> 24) <= 128) continue;
                    if (top == cell) top = y;
                    if ((c & 0xffffff) != EyeColor || eyes > 0 && y != eyeRow) continue;
                    eyes++;
                    sum += x;
                    eyeRow = y;
                }
            int sit = lib.Poses["sit"];
            if (eyes == 0 && row > 0 && HeadOf(0, col).X >= 0) h = HeadOf(0, col);
            else if (eyes == 0 && col != sit) h = HeadOf(row, sit);
            else if (eyes > 0)
            {
                h.Hatted = eyeRow - top >= 4;
                h.X = eyes == 1 ? sum - 2 : sum / eyes;
                h.Base = eyeRow - (h.Hatted ? 2 : 3);
            }
            else h.X = -1;
            return heads[row * 100 + col] = h;
        }

        void PaperCone(string[] rows, int x, int bottom, int[] colors)
        {
            for (int j = 0; j < rows.Length; j++)
                for (int i = 0; i < rows[j].Length; i++)
                    if (rows[j][i] != '.') Dot(x - rows[j].Length / 2 + i, bottom - rows.Length + 1 + j, rows[j][i] == 'y' ? 0xffde6e : rows[j][i] == 'a' ? colors[0] : colors[1]);
        }

        static bool Upright(string pose) { return pose != "flop" && pose != "flop_bare" && pose != "swim"; }

        void PartyHat(Person p, int col, int x0, int y0)
        {
            Head h = HeadOf(p.Def.Row, col);
            if (h.X < 0) return;
            int n = v.People.IndexOf(p);
            PaperCone(Cone, x0 + (p.Dir < 0 ? 11 - h.X : h.X - 4), y0 + h.Base, PartyColors[p.Def.Has("has_dog") ? 0 : 1 + n % (PartyColors.Length - 1)]);
        }

        void DogPartyHat(Dog d, int col, int x0, int feet, int below)
        {
            string pose = d.Pose;
            if (!v.Party || pose == "nap" || pose == "bow" || pose.StartsWith("fly") || pose.StartsWith("shake")) return;
            Sheet s = lib.Dog;
            int[] h;
            if (!dogHeads.TryGetValue(col, out h))
            {
                h = new[] { 0, 0 };
                for (int y = 0, n = 0; y < s.H && n < 2; y++)
                {
                    int sum = 0;
                    n = 0;
                    for (int x = 0; x < s.W; x++) if (((uint)s.Image.Px[y * s.Image.W + col * s.W + x] >> 24) > 128) { n++; sum += x; }
                    if (n >= 2) h = new[] { sum / n, y };
                }
                dogHeads[col] = h;
            }
            int bottom = feet - s.H + 1 + h[1];
            if (bottom < below) PaperCone(SmallCone, x0 + (d.Dir < 0 ? s.W - 1 - h[0] : h[0]), bottom, PartyColors[4]);
        }

        void Cake()
        {
            int x0 = (int)v.Place.Cake;
            if (v.HatLeft && !double.IsNaN(v.Place.Cake))
            {
                // blown over in the night
                int y = (int)v.FloorAt(x0 + 4) - 1;
                string[] lying = { "aa...", "abaa.", "aabay", "aaa.." };
                for (int j = 0; j < 4; j++) for (int i = 0; i < 5; i++) if (lying[j][i] != '.') Dot(x0 + 2 + i, y - 3 + j, lying[j][i] == 'y' ? 0xffde6e : PartyColors[2][lying[j][i] == 'a' ? 0 : 1]);
            }
            if (!v.Cake) return;
            int top = (int)v.FloorAt(x0 + 4) - CakeRows.Length;
            bool lit = v.Candles;
            if (lit) Halo(x0 + 4.5, top - 2, 13, 0xffc878, .3 + .04 * Math.Sin(tick * .09));
            for (int j = 0; j < CakeRows.Length; j++)
                for (int i = 0; i < CakeRows[j].Length; i++)
                {
                    int c;
                    switch (CakeRows[j][i])
                    {
                        case 'w': c = 0xfaf6ee; break;
                        case 'c': c = 0xe2d6ce; break;
                        case 'r': c = 0xd63e3a; break;
                        case 's': c = 0xeec478; break;
                        case 'k': c = 0x965e3a; break;
                        case 'K': c = 0x70422a; break;
                        case 'l': c = 0xc48654; break;
                        default: continue;
                    }
                    if (j > 0) Dot(x0 + i, top + j, c);
                }
            for (int i = 0; i < 3; i++)
            {
                int x = x0 + 2 + i * 3;
                Box(x, top - 1, 1, 2, 0xfffaf0);
                if (lit)
                {
                    bool tall = Math.Sin(tick * .11 + i * 2.1) > -.5;
                    Dot(x, top - 2, 0xffa03c);
                    if (tall) Dot(x, top - 3, 0xffde6e);
                }
                else if (v.Smoke >= 0)
                    for (int k = 0; k < 3; k++)
                    {
                        double q = (v.Smoke * .4 + k * .3) % 1;
                        Dot(x + (int)Math.Round(Math.Sin(q * 6 + i) * 1.2), top - 2 - (int)(q * 11), 0xe8e4f0, .7 * (1 - q) * Math.Min(1, (5 - v.Smoke) / 2));
                    }
            }
        }
    }
}
