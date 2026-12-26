using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// One and the same cat, met in every place in another costume.
    public partial class Village
    {
        public double CatPlaceX = double.NaN, MascotTime, MascotHop;
        public int MascotDir = 1;
        /// Standing on its spot.
        public bool MascotRests;
        double mascotSeen, mascotRest;
        bool mascotCalled;
        string mascotDay = "";
        public const double SeenLongEnough = 5;

        void StartMascot() { CatPlaceX = double.NaN; MascotRests = false; }

        public bool MetAll { get { return Lib.CatPlaces.Count > 0 && Lib.CatPlaces.TrueForAll(delegate(string id) { return Settings.Met.Contains(id); }); } }

        public void CallMascot(bool byHand)
        {
            MascotDef d = Place.Mascot;
            if (d == null) return;
            int from = d.From != 0 ? d.From : Random.Next(2) * 2 - 1;
            MascotDir = -from;
            CatPlaceX = from < 0 ? -d.Image.W / d.Frames : W;
            MascotTime = mascotSeen = mascotRest = 0;
            MascotRests = false;
            mascotCalled = byHand;
            if (d.Seat <= 0) return;
            // whoever sits on its bench gets up
            foreach (Person p in People) if (p.State == Doing.Acting && p.Slot != null && CatsSeat(p.Slot)) Done(p);
        }

        bool CatsSeat(Slot s)
        {
            MascotDef d = Place.Mascot;
            return d != null && d.Seat > 0 && !double.IsNaN(CatPlaceX) && s.Def.Seat && Math.Abs(s.X - d.Stop - 1) < 10;
        }

        public bool MascotAt(double x, double y)
        {
            MascotDef d = Place.Mascot;
            if (d == null || double.IsNaN(CatPlaceX)) return false;
            double feet = MascotFeet;
            return x > CatPlaceX && x < CatPlaceX + d.Image.W / d.Frames && y > feet - d.Image.H && y <= feet;
        }

        public double MascotFeet
        {
            get
            {
                MascotDef d = Place.Mascot;
                double hop = MascotHop > 0 ? Math.Round(5 * Math.Sin(MascotHop / .6 * Math.PI)) : 0;
                if (d.Y > 0) return d.Y + Math.Round(Math.Sin(MascotTime * 1.6) * d.Bob) - hop;
                if (d.Seat > 0 && MascotRests) return d.Seat - hop;
                bool step = !MascotRests && Place.Id != "holland" && (d.Last ? MascotStep % 2 == 0 : (int)(MascotTime * 5) % 2 == 0);
                return FloorAt(CatPlaceX + d.Image.W / d.Frames / 2) - hop - (step ? 1 : 0);
            }
        }

        /// Four beats of the stomping walk.
        public int MascotStep { get { return (int)(Math.Abs(CatPlaceX) / 2.2) % 4; } }

        void UpdateMascot(double dt)
        {
            MascotDef d = Place.Mascot;
            if (d == null) return;
            if (MascotHop > 0) MascotHop -= dt;
            if (double.IsNaN(CatPlaceX))
            {
                if (!d.Last) return;
                // some evening after the last one was met
                if (!MetAll || Settings.MetDay == Today || mascotDay == Today || !Visible || Phase == "day" || Phase == "dawn") return;
                if (People.TrueForAll(delegate(Person p) { return p.State == Doing.Inside; }) || Random.NextDouble() > dt / 500) return;
                mascotDay = Today;
                CallMascot(false);
                return;
            }
            MascotTime += dt;
            int w = d.Image.W / d.Frames;
            if (CatPlaceX > 0 && CatPlaceX < W - w && Visible && Activity != "away")
            {
                mascotSeen += dt;
                if (mascotSeen >= SeenLongEnough && !mascotCalled && !d.Last && !Settings.Met.Contains(Place.Id)) { Settings.Met.Add(Place.Id); Settings.MetDay = Today; }
            }
            if (MascotRests)
            {
                mascotRest += dt;
                if (mascotRest > d.Stay || d.Last && Phase == "day") { MascotRests = false; if (Random.Next(2) == 0) MascotDir = -MascotDir; }
                return;
            }
            double before = CatPlaceX;
            CatPlaceX += MascotDir * d.Speed * dt;
            if (d.Stop > 0 && mascotRest == 0 && (before - d.Stop) * (CatPlaceX - d.Stop) <= 0) { CatPlaceX = d.Stop; MascotRests = true; if (d.Seat > 0) MascotHop = .6; }
            if (CatPlaceX < -w - 1 || CatPlaceX > W + 1) CatPlaceX = double.NaN;
        }
    }
}
