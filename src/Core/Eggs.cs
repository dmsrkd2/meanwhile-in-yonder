using System;

namespace Meanwhile.Core
{
    /// Rare things that are never explained.
    public partial class Village
    {
        public const int FoxStages = 8;
        public double TrainX = double.NaN, TrainStop;
        public double FoxX = double.NaN;
        public int FoxStage, FoxDir = -1;
        public bool FoxSits;
        double foxTime, foxSeen;
        bool trainStopped;
        string foxDay = "", trainDay = "";
        public double PointerX = double.NaN;

        public bool TreeLights { get { return Place.Trees.Count > 0 && Now.Month == 12 && (Now.Day == 24 || Now.Day == 25) && Phase != "day"; } }
        public bool Sunrise { get { return Place.Sunrise != null && Now.Month == 1 && Now.Day == 1 && Phase == "dawn"; } }

        public bool Everybody(Doing state) { return People.TrueForAll(delegate(Person p) { return p.State == state; }); }

        public void CallTrain(bool stops) { if (Place.Train) { TrainX = -70; trainStopped = !stops; TrainStop = 0; } }

        public void CallFox()
        {
            if (Place.Fox == null) return;
            FoxX = W + 6;
            foxTime = foxSeen = 0;
            FoxSits = false;
        }

        public double FoxGoal { get { return Place.Fox[0] + (Place.Fox[1] - Place.Fox[0]) * Math.Min(FoxStage, FoxStages - 1) / (FoxStages - 1); } }

        void UpdateEggs(double dt)
        {
            if (Place.Train)
            {
                if (double.IsNaN(TrainX))
                {
                    if (Phase == "night" && Visible && NewcomerTomorrow && trainDay != Today && Random.NextDouble() < dt / 600) { trainDay = Today; CallTrain(true); }
                }
                else if (TrainStop > 0) TrainStop -= dt;
                else
                {
                    TrainX += 21 * dt;
                    if (!trainStopped && TrainX > 300) { trainStopped = true; TrainStop = 14; }
                    if (TrainX > W + 80) TrainX = double.NaN;
                }
            }
            if (Place.Fox == null) return;
            if (double.IsNaN(FoxX))
                return;
            foxTime += dt;
            double goal = foxTime > 330 ? W + 30 : FoxGoal;
            if (FoxSits && !double.IsNaN(PointerX) && Math.Abs(PointerX - FoxX - 6) < 20 && foxTime < 330) foxTime = 331;
            if (Math.Abs(goal - FoxX) > 9 * dt)
            {
                FoxSits = false;
                FoxDir = goal < FoxX ? -1 : 1;
                FoxX += FoxDir * (foxTime > 330 ? 26 : 9) * dt;
            }
            else if (foxTime > 330) FoxX = double.NaN;
            else
            {
                FoxX = goal;
                FoxSits = true;
                FoxDir = -1;
                if (Visible) foxSeen += dt;
                if (foxSeen > 20 && foxDay != Today) { foxDay = Today; FoxStage = Math.Min(FoxStage + 1, FoxStages); }
            }
            if (FoxX > W + 20) FoxX = double.NaN;
        }
    }
}
