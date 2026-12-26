using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Meanwhile.Core;

namespace Meanwhile.Win
{
    /// Guesses whether the user is making, watching, resting or away, from the kind of program in front.
    /// Names and titles are only compared with the lists in activity.json, never kept or written down.
    class Activity
    {
        readonly HashSet<string> restPrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase), makePrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase), browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly List<string> restTitles, makeTitles, votes = new List<string>();
        int seconds, restSeconds, makeSeconds, busySeconds;
        public bool Locked;

        public Activity(string file)
        {
            var n = new Node(Json.Parse(File.ReadAllText(file)));
            restPrograms.UnionWith(n.Strings("rest_programs"));
            makePrograms.UnionWith(n.Strings("make_programs"));
            browsers.UnionWith(n.Strings("browsers"));
            restTitles = n.Strings("rest_titles");
            makeTitles = n.Strings("make_titles");
        }

        public static double IdleSeconds
        {
            get
            {
                var i = new LastInput { Size = 8 };
                return Native.GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.Time) / 1000.0 : 0;
            }
        }

        static bool Has(List<string> words, string title) { return words.Exists(delegate(string t) { return title.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0; }); }

        /// "rest", "make" or empty for the window in front.
        string InFront()
        {
            IntPtr h = Native.GetForegroundWindow();
            if (h == IntPtr.Zero) return "";
            uint pid;
            Native.GetWindowThreadProcessId(h, out pid);
            string name;
            try { using (Process p = Process.GetProcessById((int)pid)) name = p.ProcessName; }
            catch (Exception) { return ""; }
            if (restPrograms.Contains(name)) return "rest";
            if (makePrograms.Contains(name)) return "make";
            if (!browsers.Contains(name)) return "";
            string title = Native.Title(h);
            return Has(restTitles, title) ? "rest" : Has(makeTitles, title) ? "make" : "";
        }

        /// One minute summed up. Work only counts while mouse or keys are really used.
        public static string Minute(int seconds, int rest, int make, int busy, double idle)
        {
            if (rest > seconds / 2) return "rest";
            if (idle > 300) return "away";
            return make > seconds / 2 && busy >= 15 ? "make" : "watch";
        }

        /// Call once a second. Returns the current guess.
        public string Tick()
        {
            string front = InFront();
            bool rest = front == "rest";
            double idle = IdleSeconds;
            seconds++;
            if (rest) restSeconds++;
            if (front == "make") makeSeconds++;
            if (idle < 3) busySeconds++;
            if (seconds >= 60)
            {
                votes.Add(Minute(seconds, restSeconds, makeSeconds, busySeconds, idle));
                if (votes.Count > 5) votes.RemoveAt(0);
                seconds = restSeconds = makeSeconds = busySeconds = 0;
            }
            if (Locked || idle > 300 && !rest) { votes.Clear(); return "away"; }
            if (votes.Count == 0) return front == "" ? "watch" : front;
            string best = "";
            int most = 0;
            for (int i = votes.Count - 1; i >= 0; i--)
            {
                int n = votes.FindAll(delegate(string v) { return v == votes[i]; }).Count;
                if (n > most) { most = n; best = votes[i]; }
            }
            return best;
        }
    }
}
