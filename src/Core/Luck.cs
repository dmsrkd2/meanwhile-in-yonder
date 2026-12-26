using System;
using System.Collections.Generic;

namespace Meanwhile.Core
{
    /// Decides when something rare happens. Only time in which somebody could see it counts.
    public partial class Village
    {
        /// True while the village is in sight and the user is there.
        public bool Watched = true;

        /// Chance per second. The first one comes soon, later ones the longer nothing has happened.
        double Chance
        {
            get
            {
                if (!Settings.Found) return Settings.Quiet < 45 ? 0 : FirstDay ? 1 / 700.0 : 1 / 110.0;
                return Settings.Quiet < 180 ? 0 : Settings.Quiet < 1500 ? 1 / 700.0 : 1 / 200.0;
            }
        }

        bool FirstDay { get { return Settings.Days < 2; } }

        List<Action> Rare()
        {
            var all = new List<Action>();
            if (Place.Train && double.IsNaN(TrainX)) all.Add(delegate { CallTrain(false); });
            if (Place.Fox != null && double.IsNaN(FoxX) && Phase != "day" && foxDay != Today) all.Add(CallFox);
            if (Place.Tiger != null && tigerTime < 0) all.Add(CallTiger);
            if (Place.Couple != null && CoupleTime < 0) all.Add(delegate { CallCouple(Random.NextDouble() < .34); });
            if (Place.PaperBoat && double.IsNaN(PaperX)) all.Add(CallPaperBoat);
            if (Place.Cats != null && catsTime < 0) all.Add(CallCats);
            if (Place.Mascot != null && !Place.Mascot.Last && double.IsNaN(CatPlaceX)) all.Add(delegate { CallMascot(false); });
            foreach (Mover m in Movers)
            {
                Mover guest = m;
                if (m.Def.Rare && double.IsNaN(m.X) && InSeason(m.Def.Season)) all.Add(delegate { guest.Wait = 0; });
            }
            return all;
        }

        void UpdateLuck(double dt)
        {
            if (!Visible || !Watched || Activity == "away") return;
            Settings.Quiet += dt;
            if (Random.NextDouble() >= dt * Chance) return;
            List<Action> all = Rare();
            if (all.Count == 0) return;
            all[Random.Next(all.Count)]();
            Settings.Found = true;
            Settings.Quiet = 0;
        }
    }
}
