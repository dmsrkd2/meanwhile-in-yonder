using System;

namespace Meanwhile.Core
{
    /// One day a year with a cake, and never a word about it.
    public partial class Village
    {
        public const int CakeWidth = 9;
        /// Seconds since the candles went out, or -1.
        public double Smoke = -1;
        double candleWait = 20;
        string coupleDay = "";

        /// The day starts at midnight, and its evening may go on until five the next morning.
        DateTime PartyDate { get { return Now.Hour < 5 && !IsBirthday(Now.Date) ? Now.Date.AddDays(-1) : Now.Date; } }

        bool IsBirthday(DateTime d)
        {
            int day = Settings.BirthDay;
            if (Settings.BirthMonth == 2 && day == 29 && !DateTime.IsLeapYear(d.Year)) day = 28;
            return day > 0 && d.Month == Settings.BirthMonth && d.Day == day;
        }

        public bool Party { get { return IsBirthday(PartyDate); } }
        /// On the morning after, one paper hat still lies around.
        public bool HatLeft { get { return !Party && IsBirthday(Now.Date.AddDays(-1)); } }
        /// Some places only know one time of day, so the real clock decides.
        bool Evening
        {
            get
            {
                if (Settings.PreviewTime != "") return Settings.PreviewTime == "dusk" || Settings.PreviewTime == "night";
                return Now.Hour >= 17 || Now.Hour < 5;
            }
        }
        public bool Cake { get { return Party && !double.IsNaN(Place.Cake); } }
        public bool Candles { get { return Cake && Settings.CakeDay != PartyDate.ToString("yyyy-MM-dd"); } }

        bool CakeAt(double x, double y)
        {
            double floor = FloorAt(Place.Cake + 4);
            return Candles && x > Place.Cake - 2 && x < Place.Cake + CakeWidth + 2 && y > floor - 19 && y < floor;
        }

        public void BlowCandles()
        {
            Settings.CakeDay = PartyDate.ToString("yyyy-MM-dd");
            Smoke = 0;
            if (Now.Hour < 2) AwakeUntil = Math.Max(AwakeUntil, Seconds + 600);
            int[] colors = { 0xffd98a, 0xe8846a, 0x9cc8d8, 0xb090d8, 0x8ac890, 0xf4a8c0 };
            for (int i = 0; i < 6; i++) Spray(Place.Cake + 4, FloorAt(Place.Cake + 4) - 16, 7, 1.9, colors[i], 7);
            foreach (Person p in People)
                if ((p.State == Doing.Idle || p.State == Doing.Acting) && !p.OnBoard && !(p.Slot != null && p.Slot.Def.Indoor))
                {
                    p.Cheer = 3 + Random.NextDouble() * 1.4;
                    if (p.Slot == null || p.Slot.Def.Facing == 0) p.Dir = Place.Cake + 4 > p.X + 4 ? 1 : -1;
                }
            if (Dog != null && Dog.State <= DogDoing.Nap) Dog.Greet = 4;
        }

        void UpdateBirthday(double dt)
        {
            if (Smoke >= 0 && (Smoke += dt) > 5) Smoke = -1;
            foreach (Person p in People) if (p.Cheer > 0) p.Cheer -= dt;
            if (Place.Couple != null && Now.Month == 2 && Now.Day == 14 && Evening && Visible && CoupleTime < 0 && coupleDay != Today) { coupleDay = Today; CallCouple(true); }
            if (!Candles || Settings.PreviewTime != "") return;
            // everybody is up, or gets up, for the first hour
            if (Now.Date == PartyDate && Now.Hour == 0) AwakeUntil = Math.Max(AwakeUntil, Seconds + 60);
            // nobody came to blow them out
            if (!Visible || Now.Date == PartyDate && Now.Hour < 22) return;
            candleWait -= dt;
            if (candleWait > 0) return;
            candleWait = CallScene("candles") ? 60 : 4;
        }

        void BlowOut(Person p, double t, double dt)
        {
            if (SceneStep == 0)
            {
                Dog.Dir = Place.Cake > Dog.X ? 1 : -1;
                if (Step(p, Place.Cake + CakeWidth + 1, 18, dt)) { p.Dir = -1; Next(); }
            }
            else if (SceneStep == 1) { p.Stance = t > 1.2 ? "hang" : "stand"; if (t > 1.8) { if (Candles) BlowCandles(); Dog.Act = "wag"; Next(); } }
            else
            {
                p.Stance = t < 3 ? "arms_up" : "stand";
                p.HopY = t < 3 ? Math.Abs(Math.Sin(t * 8)) * 2 : 0;
                Dog.Act = (int)(t * 8) % 2 == 0 ? "wag" : "sit";
                if (t > 4.5) EndScene();
            }
        }
    }
}
