using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    public class Mover
    {
        public MoverDef Def;
        public double X = double.NaN, Wait, Bob;
        public int Dir = 1;
    }

    /// Boats and animals that cross a place, and more rare things.
    public partial class Village
    {
        public readonly List<Mover> Movers = new List<Mover>();
        /// How far the tiger has come up, 0 to 1.
        public double TigerUp, AwningDip;
        /// Seconds since the couple appeared, or -1.
        public double CoupleTime = -1;
        public bool Kneels;
        double tigerTime = -1;

        void StartGuests()
        {
            Movers.Clear();
            foreach (MoverDef d in Place.Movers) Movers.Add(new Mover { Def = d, Wait = d.Rare ? 1 : Rnd(2, d.Min + 12) });
            StartCats();
            StartScenes();
            Clips.Clear();
            foreach (ClipDef d in Place.Clips) Clips.Add(new Clip { Def = d });
            TigerUp = AwningDip = 0;
            tigerTime = CoupleTime = -1;
        }

        public void CallTiger() { if (Place.Tiger != null) tigerTime = 0; }
        public void CallGuest() { foreach (Mover m in Movers) if (m.Def.Rare) { m.Wait = 0; } }

        /// The first three days of the lunar year.
        bool InSeason(string season)
        {
            if (season == "") return true;
            var moon = new System.Globalization.ChineseLunisolarCalendar();
            return moon.GetMonth(Now) == 1 && moon.GetDayOfMonth(Now) <= 3;
        }
        public void CallCouple(bool kneels) { if (Place.Couple != null) { CoupleTime = 0; Kneels = kneels; } }

        void UpdateGuests(double dt)
        {
            foreach (Mover m in Movers)
            {
                m.Bob = Math.Sin(Seconds * 1.3 + m.Def.Speed) * m.Def.Bob;
                int w = m.Def.Image.W / m.Def.Frames;
                if (double.IsNaN(m.X))
                {
                    if (m.Def.Rare && m.Wait > 0) continue;
                    m.Wait -= dt;
                    if (m.Wait > 0) continue;
                    m.Dir = Random.Next(2) * 2 - 1;
                    m.X = m.Dir > 0 ? -w : W;
                    continue;
                }
                m.X += m.Dir * m.Def.Speed * dt;
                if (m.X > W + 2 || m.X < -w - 2) { m.X = double.NaN; m.Wait = m.Def.Rare ? 1 : Rnd(m.Def.Min, m.Def.Max); }
            }
            if (AwningDip > 0) AwningDip = Math.Max(0, AwningDip - dt * 3);
            if (Place.Tiger != null) Tiger(dt);
            UpdateCats(dt);
            foreach (Clip c in Clips) if (c.Tapped >= 0 && (c.Tapped += dt) > Math.Max(c.Def.Stay, c.Def.Tap / c.Def.Fps * (c.Def.Tap > 10 ? 1 : 3))) c.Tapped = -1;
            if (Place.Couple == null) return;
            if (CoupleTime < 0) return;
            if ((CoupleTime += dt) > CoupleStay + 16) CoupleTime = -1;
        }

        public const double CoupleStay = 70;

        /// Where the couple is and what they do: x of the left one, both walk together.
        public double CoupleX
        {
            get
            {
                double walk = (W + 14 - Place.Couple[0]) / 10;
                if (CoupleTime < walk) return W + 14 - CoupleTime * 10;
                return CoupleTime < CoupleStay ? Place.Couple[0] : Place.Couple[0] + (CoupleTime - CoupleStay) * 10;
            }
        }

        void Tiger(double dt)
        {
            if (tigerTime < 0) return;
            tigerTime += dt;
            if (tigerTime > 7 && tigerTime < 16 && !double.IsNaN(PointerX) && Math.Abs(PointerX - Place.Tiger[0] - 8) < 26) tigerTime = 16;
            TigerUp = tigerTime < 16 ? Math.Min(1, tigerTime / 2.5) : Math.Max(0, Math.Min(TigerUp, 1 - (tigerTime - 16) / 1.2));
            if (tigerTime > 18) { tigerTime = -1; TigerUp = 0; }
        }

        /// Leaves near a person are swept towards the heap.
        void Sweep(Person p, double dt)
        {
            p.Beat += dt;
            if (p.Beat < 1) return;
            p.Beat = 0;
            int best = -1;
            for (int x = (int)Place.Leaves.Clear[0]; x < Place.Leaves.Clear[1]; x++)
                if (Leaves.Loose(x) && (best < 0 || Math.Abs(x - p.X - 4) < Math.Abs(best - p.X - 4))) best = x;
            if (best < 0) { p.Length = Math.Min(p.Length, p.Time + 1); return; }
            p.Dir = Place.Leaves.Pile > best ? 1 : -1;
            double reach = best - p.Dir * 9 - 4;
            if (Math.Abs(reach - p.X) > 3 && !Crowded(reach, p)) p.X += Math.Sign(reach - p.X) * Math.Min(4, Math.Abs(reach - p.X));
            Leaves.Sweep(p.X + 4 + p.Dir * 9, p.Dir);
        }
    }
}
