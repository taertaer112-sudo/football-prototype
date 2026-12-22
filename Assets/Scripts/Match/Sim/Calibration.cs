using System;

namespace Football.Match.Core
{
    /// <summary>
    /// Runs many headless matches and reports the shape of the game as numbers.
    /// This is the instrument the AI is tuned against: no number here is written by hand,
    /// every one is counted from the event log of real simulations.
    /// </summary>
    public sealed class CalibrationReport
    {
        public int Matches;
        public float Goals;
        public float Shots;
        public float Passes;
        public float PassAccuracy;
        public float PossessionHome;
        public float Tackles;
        public float Interceptions;
        public float Fouls;
        public float Cards;
        public float GoalsConcededHome;
        public float GoalsConcededAway;
        public int MinGoals;
        public int MaxGoals;
        public int ZeroZero;
        public double MsPerMatch;

        public string ToLine()
        {
            return "matches=" + Matches
                 + " goals=" + Goals.ToString("F2") + " (min " + MinGoals + ", max " + MaxGoals + ", 0-0 " + ZeroZero + ")"
                 + " shots=" + Shots.ToString("F1")
                 + " passes=" + Passes.ToString("F0") + " accuracy=" + (PassAccuracy * 100f).ToString("F1") + "%"
                 + " possession=" + PossessionHome.ToString("F0") + "/" + (100f - PossessionHome).ToString("F0")
                 + " tackles=" + Tackles.ToString("F0")
                 + " interceptions=" + Interceptions.ToString("F0")
                 + " fouls=" + Fouls.ToString("F0") + " cards=" + Cards.ToString("F1")
                 + " ms_per_match=" + MsPerMatch.ToString("F0");
        }
    }

    public static class Calibration
    {
        public static CalibrationReport Run(int matches, uint firstSeed, string homeFormation, string awayFormation)
        {
            CalibrationReport r = new CalibrationReport();
            r.Matches = matches;
            r.MinGoals = int.MaxValue;

            long totalGoals = 0, totalShots = 0, totalPasses = 0, totalCompleted = 0;
            long totalTackles = 0, totalInterceptions = 0, totalFouls = 0, totalCards = 0;
            long totalPossession = 0, totalHomePossession = 0;
            double totalMs = 0;

            for (int i = 0; i < matches; i++)
            {
                MatchState state = MatchState.Create(firstSeed + (uint)i, homeFormation, awayFormation);
                MatchSimulation sim = new MatchSimulation(state);

                DateTime started = DateTime.UtcNow;
                sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);
                totalMs += (DateTime.UtcNow - started).TotalMilliseconds;

                int goals = state.Home.Score + state.Away.Score;
                totalGoals += goals;
                if (goals < r.MinGoals) r.MinGoals = goals;
                if (goals > r.MaxGoals) r.MaxGoals = goals;
                if (goals == 0) r.ZeroZero++;

                for (int e = 0; e < state.Events.Count; e++)
                {
                    switch (state.Events[e].Type)
                    {
                        case MatchEventType.Shot: totalShots++; break;
                        case MatchEventType.Pass: totalPasses++; break;
                        case MatchEventType.PassComplete: totalCompleted++; break;
                        case MatchEventType.Tackle: totalTackles++; break;
                        case MatchEventType.Interception: totalInterceptions++; break;
                        case MatchEventType.Foul: totalFouls++; break;
                        case MatchEventType.Card: totalCards++; break;
                    }
                }

                totalHomePossession += state.PossessionTicksHome;
                totalPossession += state.PossessionTicksHome + state.PossessionTicksAway;
            }

            r.Goals = (float)totalGoals / matches;
            r.Shots = (float)totalShots / matches;
            r.Passes = (float)totalPasses / matches;
            r.PassAccuracy = totalPasses > 0 ? (float)totalCompleted / totalPasses : 0f;
            r.Tackles = (float)totalTackles / matches;
            r.Interceptions = (float)totalInterceptions / matches;
            r.Fouls = (float)totalFouls / matches;
            r.Cards = (float)totalCards / matches;
            r.PossessionHome = totalPossession > 0 ? 100f * totalHomePossession / totalPossession : 50f;
            r.MsPerMatch = totalMs / matches;
            return r;
        }
    }
}
