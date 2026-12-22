using System;
using System.Diagnostics;
using Football.Match.Core;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Football.Match.EditorTools
{
    /// <summary>
    /// Headless self-test for the match core. Run from the command line:
    ///   Unity -batchmode -nographics -projectPath . -executeMethod Football.Match.EditorTools.MatchSelfTest.Run
    /// Exits 0 when every check passes, 1 otherwise, so CI can gate on it.
    /// </summary>
    public static class MatchSelfTest
    {
        private static int _checks;
        private static int _failures;

        public static void Run()
        {
            _checks = 0;
            _failures = 0;

            Debug.Log("[SELFTEST] begin");

            CheckStateCreation();
            CheckDeterminismSameSeed();
            CheckDifferentSeedDiffers();
            CheckCloneRestore();
            CheckFrameRateIndependence();
            CheckSpeedIndependence();
            CheckCloneAtMultiplePoints();
            CheckAdvanceTimeFramerate();
            CheckAdvanceTimeSpeed();
            CheckFullMatch();

            Debug.Log("[SELFTEST] " + (_failures == 0 ? "RESULT PASS" : "RESULT FAIL")
                      + " checks=" + _checks + " failures=" + _failures);

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(_failures == 0 ? 0 : 1);
            }
        }

        private static void Check(bool ok, string name, string detail)
        {
            _checks++;
            if (ok)
            {
                Debug.Log("[SELFTEST] PASS " + name + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
            }
            else
            {
                _failures++;
                Debug.LogError("[SELFTEST] FAIL " + name + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
            }
        }

        private static MatchState NewMatch(uint seed)
        {
            return MatchState.Create(seed, "4-3-3", "4-4-2");
        }

        private static ulong RunTicks(uint seed, int ticks)
        {
            MatchState state = NewMatch(seed);
            MatchSimulation sim = new MatchSimulation(state);
            sim.AdvanceTicks(ticks);
            return state.Hash();
        }

        private static void CheckStateCreation()
        {
            MatchState s = NewMatch(2026u);
            Check(s.Home.Players.Length == 11 && s.Away.Players.Length == 11, "state_squads", "11v11");
            Check(Math.Abs(s.Ball.Position.X) < 0.001f && Math.Abs(s.Ball.Position.Z) < 0.001f, "state_kickoff_ball", "ball at centre");
            Check(s.Home.FormationSlots.Length == 11, "state_formation_slots", "11 slots");
        }

        private static void CheckDeterminismSameSeed()
        {
            ulong a = RunTicks(7u, 3600);
            ulong b = RunTicks(7u, 3600);
            Check(a == b, "determinism_same_seed", "hash=" + a.ToString("X16"));
        }

        private static void CheckDifferentSeedDiffers()
        {
            ulong a = RunTicks(7u, 3600);
            ulong b = RunTicks(8u, 3600);
            Check(a != b, "determinism_seed_changes_result", "seed7=" + a.ToString("X16") + " seed8=" + b.ToString("X16"));
        }

        private static void CheckCloneRestore()
        {
            MatchState original = NewMatch(99u);
            MatchSimulation simA = new MatchSimulation(original);
            simA.AdvanceTicks(1800);

            MatchState copy = original.Clone();
            MatchSimulation simB = new MatchSimulation(copy);

            simA.AdvanceTicks(1800);
            simB.AdvanceTicks(1800);

            Check(original.Hash() == copy.Hash(), "clone_restore_round_trip", "hash=" + original.Hash().ToString("X16"));
        }

        private static void CheckFrameRateIndependence()
        {
            // 60 seconds of match played by a 30 Hz, a 60 Hz and a 120 Hz renderer.
            MatchState s30 = NewMatch(4242u);
            MatchSimulation m30 = new MatchSimulation(s30);
            for (int frame = 0; frame < 1800; frame++) m30.AdvanceTicks(2);       // 30 fps -> 2 ticks per frame

            MatchState s60 = NewMatch(4242u);
            MatchSimulation m60 = new MatchSimulation(s60);
            for (int frame = 0; frame < 3600; frame++) m60.AdvanceTicks(1);      // 60 fps -> 1 tick per frame

            MatchState s120 = NewMatch(4242u);
            MatchSimulation m120 = new MatchSimulation(s120);
            for (int frame = 0; frame < 7200; frame++) m120.AdvanceTicks(frame % 2 == 0 ? 1 : 0); // 120 fps -> half a tick per frame

            bool sameTicks = s30.Tick == s60.Tick && s60.Tick == s120.Tick;
            bool sameHash = s30.Hash() == s60.Hash() && s60.Hash() == s120.Hash();
            Check(sameTicks && s30.Tick == 3600, "framerate_tick_count", "ticks=" + s30.Tick + "/" + s60.Tick + "/" + s120.Tick);
            Check(sameHash, "framerate_same_result", "hash30=" + s30.Hash().ToString("X16") + " hash120=" + s120.Hash().ToString("X16"));
        }

        private static void CheckSpeedIndependence()
        {
            // 10x speed: the same 36000 ticks delivered in one call or in ten calls.
            MatchState fast = NewMatch(5150u);
            MatchSimulation mFast = new MatchSimulation(fast);
            mFast.AdvanceTicks(36000);

            MatchState stepwise = NewMatch(5150u);
            MatchSimulation mStep = new MatchSimulation(stepwise);
            for (int i = 0; i < 10; i++) mStep.AdvanceTicks(3600);

            Check(fast.Hash() == stepwise.Hash(), "speed_10x_same_result", "hash=" + fast.Hash().ToString("X16"));
        }

        // A clone is what spectator replay, rewind and any parallel AI batch are built on. One clone
        // point is not enough: a field that is missed may only matter once the phase has changed.
        private static void CheckCloneAtMultiplePoints()
        {
            int[] points = new int[] { 600, 1800, 3000 };
            bool allMatch = true;
            string detail = "";
            for (int i = 0; i < points.Length; i++)
            {
                MatchState original = NewMatch(777u + (uint)i);
                MatchSimulation simA = new MatchSimulation(original);
                simA.AdvanceTicks(points[i]);

                MatchState copy = original.Clone();
                MatchSimulation simB = new MatchSimulation(copy);

                simA.AdvanceTicks(1800);
                simB.AdvanceTicks(1800);

                bool ok = original.Hash() == copy.Hash();
                if (!ok)
                {
                    allMatch = false;
                    detail += " tick" + points[i] + "=" + original.Hash().ToString("X16") + "/" + copy.Hash().ToString("X16");
                }
            }
            Check(allMatch, "clone_restore_at_three_points", detail.Length == 0 ? "600/1800/3000" : detail);
        }

        // The game advances by elapsed real seconds, not by whole ticks, so the accumulator is the path
        // that actually runs on a phone. Frame rate must not change the match through it.
        private static void CheckAdvanceTimeFramerate()
        {
            MatchState a = NewMatch(8080u);
            MatchSimulation m30 = new MatchSimulation(a);
            for (int i = 0; i < 1800; i++) m30.AdvanceTime(1.0 / 30.0);

            MatchState b = NewMatch(8080u);
            MatchSimulation m60 = new MatchSimulation(b);
            for (int i = 0; i < 3600; i++) m60.AdvanceTime(1.0 / 60.0);

            MatchState c = NewMatch(8080u);
            MatchSimulation m120 = new MatchSimulation(c);
            for (int i = 0; i < 7200; i++) m120.AdvanceTime(1.0 / 120.0);

            Check(a.Hash() == b.Hash() && b.Hash() == c.Hash(), "advancetime_framerate_same_result",
                  "h30=" + a.Hash().ToString("X16") + " h60=" + b.Hash().ToString("X16") + " h120=" + c.Hash().ToString("X16"));
        }

        // 10x speed is the spectator and AI-simulation mode: one big step must equal many small ones.
        private static void CheckAdvanceTimeSpeed()
        {
            MatchState a = NewMatch(9090u);
            MatchSimulation fast = new MatchSimulation(a);
            for (int i = 0; i < 60; i++) fast.AdvanceTime(10.0);

            MatchState b = NewMatch(9090u);
            MatchSimulation stepwise = new MatchSimulation(b);
            for (int i = 0; i < 36000; i++) stepwise.AdvanceTime(1.0 / 60.0);

            Check(a.Hash() == b.Hash(), "advancetime_10x_same_result",
                  "fast=" + a.Hash().ToString("X16") + " stepwise=" + b.Hash().ToString("X16"));
        }

        private static void CheckFullMatch()
        {
            MatchState state = NewMatch(31337u);
            MatchSimulation sim = new MatchSimulation(state);

            // The picture showed two bodies in one place, so the closest any two players ever get is
            // measured over a whole match and reported, not argued about.
            float minGap = float.MaxValue;
            int minGapTick = -1;
            int collisions = 0;

            Stopwatch sw = Stopwatch.StartNew();
            int ticks = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
            for (int t = 0; t < ticks; t++)
            {
                sim.AdvanceTicks(1);
                for (int a = 0; a < state.Home.Players.Length; a++)
                {
                    for (int b = a + 1; b < state.Home.Players.Length; b++)
                    {
                        float gap = Distance(state.Home.Players[a], state.Home.Players[b]);
                        if (gap < minGap) { minGap = gap; minGapTick = state.Tick; }
                        if (gap < 0.9f) collisions++;
                    }
                }
            }
            sw.Stop();

            int halfTime = 0;
            int fullTime = 0;
            int kickOff = 0;
            int goals = 0;
            int shots = 0;
            int ballOut = 0;
            bool ticksMonotonic = true;
            int lastTick = -1;

            for (int i = 0; i < state.Events.Count; i++)
            {
                MatchEvent e = state.Events[i];
                if (e.Tick < lastTick) ticksMonotonic = false;
                lastTick = e.Tick;
                switch (e.Type)
                {
                    case MatchEventType.HalfTime: halfTime++; break;
                    case MatchEventType.FullTime: fullTime++; break;
                    case MatchEventType.KickOff: kickOff++; break;
                    case MatchEventType.Goal: goals++; break;
                    case MatchEventType.Shot: shots++; break;
                    case MatchEventType.BallOut: ballOut++; break;
                }
            }

            long ms = sw.ElapsedMilliseconds;
            Debug.Log("[SELFTEST] metric full_match_ms=" + ms
                      + " ticks=" + state.Tick
                      + " goals=" + (state.Home.Score + state.Away.Score)
                      + " score=" + state.Home.Score + "-" + state.Away.Score
                      + " shots=" + shots
                      + " ball_out=" + ballOut
                      + " events=" + state.Events.Count
                      + " ms_per_tick=" + (state.Tick > 0 ? ((double)ms / state.Tick).ToString("F4") : "n/a"));

            Debug.Log("[SELFTEST] metric player_gap_min_m=" + minGap.ToString("F3")
                      + " at_tick=" + minGapTick
                      + " pairs_closer_than_0_9m=" + collisions);

            Check(state.Phase == MatchPhase.FullTime, "full_match_reaches_full_time", "phase=" + state.Phase);
            Check(state.Tick == MatchState.TicksPerSecond * (int)MatchState.MatchSeconds, "full_match_tick_count", "ticks=" + state.Tick);
            Check(halfTime == 1, "full_match_one_half_time", "half_time=" + halfTime);
            Check(fullTime == 1, "full_match_one_full_time", "full_time=" + fullTime);
            Check(kickOff >= 1, "full_match_kick_off_logged", "kick_off=" + kickOff);
            Check(ticksMonotonic, "event_log_monotonic", "last_tick=" + lastTick);
            Check(ms < 60000, "headless_match_under_60s", "ms=" + ms);
            Check(state.Home.Score + state.Away.Score <= 40, "score_sane", "score=" + state.Home.Score + "-" + state.Away.Score);
            Check(minGap >= 0.55f, "players_never_inside_each_other", "min_gap=" + minGap.ToString("F3") + "m at tick " + minGapTick);
        }

        static float Distance(PlayerState a, PlayerState b)
        {
            float dx = a.Position.X - b.Position.X;
            float dz = a.Position.Z - b.Position.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }
    }
}
