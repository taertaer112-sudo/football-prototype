using System;
using System.Diagnostics;
using Football.Match.Core;

public static class Program
{
    private static int _checks;
    private static int _failures;

    public static int Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "--map")
        {
            return RecordPositionMap(int.Parse(args[1]), args[2]);
        }

        if (args.Length >= 3 && args[0] == "--halves")
        {
            return HalvesProbe(int.Parse(args[1]), int.Parse(args[2]));
        }

        if (args.Length >= 3 && args[0] == "--sideaudit")
            return SideAudit(int.Parse(args[1]), int.Parse(args[2]), args.Length > 3 && args[3] == "swap");

        if (args.Length >= 3 && args[0] == "--offsideaudit")
            return OffsideAudit(int.Parse(args[1]), int.Parse(args[2]));

        if (args.Length >= 3 && args[0] == "--passaudit")
            return PassAudit(int.Parse(args[1]), int.Parse(args[2]));

        if (args.Length >= 3 && args[0] == "--panel")
        {
            return PanelProbe(int.Parse(args[1]), int.Parse(args[2]));
        }

        if (args.Length >= 3 && args[0] == "--goalouts")
        {
            return GoalOutProbe(int.Parse(args[1]), int.Parse(args[2]));
        }

        if (args.Length >= 3 && args[0] == "--keeper")
        {
            return KeeperProbe(int.Parse(args[1]), int.Parse(args[2]));
        }

        if (args.Length >= 3 && args[0] == "--phases")
        {
            return PhaseProbe(int.Parse(args[1]), int.Parse(args[2]));
        }

        if (args.Length >= 3 && args[0] == "--perside")
        {
            return PerSideProbe(int.Parse(args[1]), int.Parse(args[2]));
        }

        if (args.Length >= 2 && args[0] == "--quality")
        {
            return QualityProbe(int.Parse(args[1]));
        }

        if (args.Length >= 2 && args[0] == "--kickoff")
        {
            return KickoffProbe(int.Parse(args[1]));
        }

        if (args.Length >= 2 && args[0] == "--sides")
        {
            return SidesProbe(int.Parse(args[1]));
        }

        if (args.Length >= 2 && args[0] == "--camera")
        {
            return CameraProbe(int.Parse(args[1]));
        }

        if (args.Length >= 1 && args[0] == "--phys")
        {
            return PhysicsProbe();
        }

        if (args.Length >= 11 && args[0] == "--tac")
        {
            return TacticBatch(uint.Parse(args[1]), int.Parse(args[2]), args[3], args[4], args[5],
                float.Parse(args[6], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(args[7], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(args[8], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(args[9], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(args[10], System.Globalization.CultureInfo.InvariantCulture));
        }

        if (args.Length >= 3 && args[0] == "--video")
        {
            return RecordVideo(int.Parse(args[1]), args[2]);
        }

        if (args.Length >= 4 && args[0] == "--calib")
        {
            return CalibrationBatch(int.Parse(args[1]), int.Parse(args[2]), args[3]);
        }

        Console.WriteLine("[SELFTEST] begin (dotnet harness)");
        CheckStateCreation();
        CheckDeterminismSameSeed();
        CheckDifferentSeedDiffers();
        CheckCloneRestore();
        CheckFrameRateIndependence();
        CheckSpeedIndependence();
        CheckFullMatch();
        ScoreDistribution();
        ShotDiagnostics();
        CalibrationRun();
        Console.WriteLine("[SELFTEST] " + (_failures == 0 ? "RESULT PASS" : "RESULT FAIL") + " checks=" + _checks + " failures=" + _failures);
        return _failures == 0 ? 0 : 1;
    }


    /// <summary>Runs N matches and appends one CSV line per match, so a batch can be split across commands.</summary>

    /// <summary>Runs one full match and records every player's position once a second, plus every shot and goal.</summary>
    private static int RecordPositionMap(int seed, string outFile)
    {
        MatchState state = MatchState.Create((uint)seed, "4-3-3", "4-4-2");
        MatchSimulation sim = new MatchSimulation(state);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("kind,tick,side,role,shirt,x,z");

        int sampleEvery = MatchState.TicksPerSecond;
        for (int t = 0; t < MatchState.TicksPerSecond * (int)MatchState.MatchSeconds; t++)
        {
            sim.AdvanceTicks(1);
            if (state.Tick % sampleEvery == 0)
            {
                RecordTeam(sb, state, state.Home, "H");
                RecordTeam(sb, state, state.Away, "A");
            }
        }

        for (int i = 0; i < state.Events.Count; i++)
        {
            MatchEvent e = state.Events[i];
            if (e.Type == MatchEventType.Shot || e.Type == MatchEventType.Goal)
            {
                sb.AppendLine((e.Type == MatchEventType.Goal ? "goal" : "shot") + "," + e.Tick + ","
                    + (e.Side == TeamSide.Home ? "H" : "A") + ",0,0,"
                    + e.Position.X.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ","
                    + e.Position.Z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        System.IO.File.WriteAllText(outFile, sb.ToString());
        Console.WriteLine("[MAP] seed=" + seed + " score=" + state.Home.Score + "-" + state.Away.Score
            + " lines=" + (sb.ToString().Split('\n').Length - 1) + " file=" + outFile);
        return 0;
    }

    private static void RecordTeam(System.Text.StringBuilder sb, MatchState state, TeamState team, string tag)
    {
        for (int i = 0; i < team.Players.Length; i++)
        {
            PlayerState p = team.Players[i];
            sb.AppendLine("pos," + state.Tick + "," + tag + "," + p.Role + "," + p.ShirtNumber + ","
                + p.Position.X.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ","
                + p.Position.Z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Records every sampled frame of one match: all 22 players, the ball, clock and score.</summary>
    private static int RecordVideo(int seed, string outFile)
    {
        MatchState state = MatchState.Create((uint)seed, "4-3-3", "4-4-2");
        MatchSimulation sim = new MatchSimulation(state);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("frame,tick,clock,sh,sa,side,shirt,x,z");

        const int sampleEvery = 2;   // 60 ticks per second / 2 = 30 frames per second
        int frame = 0;
        int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
        for (int t = 0; t < total; t++)
        {
            sim.AdvanceTicks(1);
            if (state.Tick % sampleEvery != 0) continue;

            frame++;
            string head = frame + "," + state.Tick + "," + state.ClockSeconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
                + "," + state.Home.Score + "," + state.Away.Score + ",";

            RecordVideoTeam(sb, head, state, state.Home, "H");
            RecordVideoTeam(sb, head, state, state.Away, "A");

            sb.AppendLine(head + "B,0,"
                + state.Ball.Position.X.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ","
                + state.Ball.Position.Z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        }

        for (int i = 0; i < state.Events.Count; i++)
        {
            MatchEvent e = state.Events[i];
            if (e.Type == MatchEventType.Goal || e.Type == MatchEventType.Shot)
            {
                sb.AppendLine("ev," + e.Tick + ",0," + state.Home.Score + "," + state.Away.Score + ","
                    + (e.Type == MatchEventType.Goal ? "G" : "S") + ",0,"
                    + e.Position.X.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ","
                    + e.Position.Z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        System.IO.File.WriteAllText(outFile, sb.ToString());
        Console.WriteLine("[VIDEO] seed=" + seed + " frames=" + frame + " score=" + state.Home.Score + "-" + state.Away.Score + " file=" + outFile);
        return 0;
    }

    private static void RecordVideoTeam(System.Text.StringBuilder sb, string head, MatchState state, TeamState team, string tag)
    {
        for (int i = 0; i < team.Players.Length; i++)
        {
            PlayerState p = team.Players[i];
            sb.AppendLine(head + tag + "," + p.ShirtNumber + ","
                + p.Position.X.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + ","
                + p.Position.Z.ToString("F3", System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>Prints the whole calibration panel for one seed block, so every row is judged together.</summary>
    private static int PanelProbe(int seedStart, int matches)
    {
        long homeGoals = 0, awayGoals = 0;
        long goals = 0, shots = 0, saves = 0, passes = 0, completed = 0, fouls = 0, cards = 0, offsides = 0, woodwork = 0;
        long possHome = 0, possTotal = 0;
        long dbSmother = 0, dbParry = 0, dbCatch = 0, dbPenalty = 0;
        long[] dbShotDist = new long[7]; long[] dbSaveGap = new long[6];
        long gkAfterCarried = 0;
        long gkWide0 = 0, gkWide1 = 0, gkWide2 = 0, gkWide3 = 0, gkOverBar = 0;
        long gkAfterShot = 0, gkAfterClearance = 0, gkAfterPass = 0, gkAfterSave = 0, gkAfterOther = 0;
        long dbCoversAll = 0; long dbOnTarget = 0; long dbCutAttempts = 0, dbCutWins = 0; double dbGoalHalf = 0, dbKeeperHalf = 0;
        int[] phaseCount = new int[10];

        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(seedStart + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
            MatchPhase previous = state.Phase;
            for (int t = 0; t < total; t++)
            {
                sim.AdvanceTicks(1);
                if (state.Phase != previous)
                {
                    int idx = (int)state.Phase;
                    if (idx >= 5 && idx < 10) phaseCount[idx]++;
                    if (state.Phase == MatchPhase.GoalKick && state.Events.Count > 0)
                    {
                        // The last event is BallOut; walk back to what actually put the ball over the line.
                        MatchEventType cause = MatchEventType.BallOut;
                        float outZ = 0f, outY = 0f;
                        int exitTick = state.Tick;
                        for (int q = state.Events.Count - 1; q >= 0; q--)
                        {
                            MatchEventType ty = state.Events[q].Type;
                            if (ty == MatchEventType.BallOut) { outZ = state.Events[q].Position.Z; outY = state.Events[q].Position.Y; continue; }
                            if (ty == MatchEventType.PassOut) continue;
                            // Only an event within the last second explains this exit. Anything older means
                            // nobody touched the ball on the way out: it was carried or rolled out.
                            if (exitTick - state.Events[q].Tick > 60) { cause = MatchEventType.BallOut; break; }
                            cause = ty;
                            break;
                        }
                        if (cause == MatchEventType.Shot) gkAfterShot++;
                        else if (cause == MatchEventType.Clearance) gkAfterClearance++;
                        else if (cause == MatchEventType.Pass || cause == MatchEventType.PassComplete) gkAfterPass++;
                        else if (cause == MatchEventType.Save) gkAfterSave++;
                        else if (cause == MatchEventType.BallOut) gkAfterCarried++;
                        else gkAfterOther++;
                        float wide = MathF.Abs(outZ) - 3.66f;
                        if (wide < 0.84f) gkWide0++; else if (wide < 4.34f) gkWide1++; else if (wide < 11.34f) gkWide2++; else gkWide3++;
                        if (outY > 2.44f) gkOverBar++;
                    }
                    previous = state.Phase;
                }
            }
            dbSmother += sim.DbSmother;
            for (int q = 0; q < 7; q++) dbShotDist[q] += sim.DbShotDist[q];
            dbCoversAll += sim.DbShotsKeeperCoversAll;
            dbOnTarget += sim.DbShotsOnTarget;
            dbCutAttempts += sim.DbPassCutAttempts; dbCutWins += sim.DbPassCutWins;
            dbGoalHalf += sim.DbGoalHalfAngleSum; dbKeeperHalf += sim.DbKeeperHalfAngleSum;
            for (int q = 0; q < 6; q++) dbSaveGap[q] += sim.DbSaveGap[q]; dbParry += sim.DbParry; dbCatch += sim.DbCatch; dbPenalty += sim.DbPenalty;
            homeGoals += state.Home.Score; awayGoals += state.Away.Score;
            goals += state.Home.Score + state.Away.Score;
            possHome += state.PossessionTicksHome;
            possTotal += state.PossessionTicksHome + state.PossessionTicksAway;

            for (int e = 0; e < state.Events.Count; e++)
            {
                switch (state.Events[e].Type)
                {
                    case MatchEventType.Shot: shots++; break;
                    case MatchEventType.Save: saves++; break;
                    case MatchEventType.Pass: passes++; break;
                    case MatchEventType.PassComplete: completed++; break;
                    case MatchEventType.Foul: fouls++; break;
                    case MatchEventType.Card: cards++; break;
                    case MatchEventType.Offside: offsides++; break;
                    case MatchEventType.Woodwork: woodwork++; break;
                }
            }
        }

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        double M = matches;
        Console.WriteLine("[PANEL] seeds=" + seedStart + "+" + matches);
        Console.WriteLine("[PANEL] goals=" + (goals / M).ToString("F2", inv) + " band 2.5-3.5");
        Console.WriteLine("[PANEL] home_goals=" + (homeGoals / M).ToString("F2", inv) + " away_goals=" + (awayGoals / M).ToString("F2", inv) + " diff=" + ((homeGoals - awayGoals) / M).ToString("F2", inv));
        Console.WriteLine("[PANEL] shots=" + (shots / M).ToString("F1", inv) + " band 20-30");
        Console.WriteLine("[PANEL] on_target_pct=" + (shots == 0 ? 0 : 100.0 * (goals + saves) / shots).ToString("F1", inv) + " band 30-45");
        Console.WriteLine("[PANEL] pass_accuracy=" + (passes == 0 ? 0 : 100.0 * completed / passes).ToString("F1", inv) + " band 80-85");
        Console.WriteLine("[PANEL] possession_home=" + (possTotal == 0 ? 0 : 100.0 * possHome / possTotal).ToString("F1", inv) + " band 45-55");
        Console.WriteLine("[PANEL] fouls=" + (fouls / M).ToString("F1", inv) + " band 20-30");
        Console.WriteLine("[PANEL] cards=" + (cards / M).ToString("F2", inv) + " band 3-6");
        Console.WriteLine("[PANEL] offsides=" + (offsides / M).ToString("F2", inv) + " band 4-8");
        Console.WriteLine("[PANEL] corners=" + (phaseCount[6] / M).ToString("F1", inv) + " band 8-12");
        Console.WriteLine("[PANEL] goal_kicks=" + (phaseCount[7] / M).ToString("F1", inv) + " band 10-20");
        Console.WriteLine("[PANEL] throw_ins=" + (phaseCount[5] / M).ToString("F1", inv) + " band 35-55");
        Console.WriteLine("[PANEL] free_kicks=" + (phaseCount[8] / M).ToString("F1", inv) + " band 18-28");
        Console.WriteLine("[PANEL] penalties=" + (phaseCount[9] / M).ToString("F2", inv) + " band 0.15-0.4");
        Console.WriteLine("[PANEL] saves_by_site smother=" + (dbSmother / M).ToString("F2", inv) + " parry=" + (dbParry / M).ToString("F2", inv) + " catch=" + (dbCatch / M).ToString("F2", inv) + " penalty=" + (dbPenalty / M).ToString("F2", inv) + " total_logged=" + (saves / M).ToString("F2", inv));
        Console.WriteLine("[PANEL] shots_on_target_geometric=" + (shots == 0 ? 0 : 100.0 * dbOnTarget / shots).ToString("F1", inv) + "% (" + (dbOnTarget / M).ToString("F1", inv) + " per match) band 30-45");
        Console.WriteLine("[PANEL] shot_dist <6=" + dbShotDist[0] + " 6-9=" + dbShotDist[1] + " 9-12=" + dbShotDist[2] + " 12-16=" + dbShotDist[3] + " 16-20=" + dbShotDist[4] + " 20-25=" + dbShotDist[5] + " 25+=" + dbShotDist[6] + " (per match: " + ((dbShotDist[0] + dbShotDist[1] + dbShotDist[2] + dbShotDist[3] + dbShotDist[4] + dbShotDist[5] + dbShotDist[6]) / M).ToString("F1", inv) + ")");
        long shotTotal = dbShotDist[0] + dbShotDist[1] + dbShotDist[2] + dbShotDist[3] + dbShotDist[4] + dbShotDist[5] + dbShotDist[6];
        Console.WriteLine("[PANEL] keeper_covers_whole_goal=" + (shotTotal == 0 ? 0 : 100.0 * dbCoversAll / shotTotal).ToString("F1", inv) + "% of shots | goal_half_angle_avg=" + (shotTotal == 0 ? 0 : dbGoalHalf / shotTotal).ToString("F1", inv) + "deg keeper_half_angle_avg=" + (shotTotal == 0 ? 0 : dbKeeperHalf / shotTotal).ToString("F1", inv) + "deg");
        Console.WriteLine("[PANEL] save_gap 0-0.5=" + dbSaveGap[0] + " 0.5-1=" + dbSaveGap[1] + " 1-1.5=" + dbSaveGap[2] + " 1.5-2=" + dbSaveGap[3] + " 2-3=" + dbSaveGap[4] + " 3+=" + dbSaveGap[5]);
        Console.WriteLine("[PANEL] goal_kick_cause shot=" + gkAfterShot + " clearance=" + gkAfterClearance + " pass=" + gkAfterPass + " save=" + gkAfterSave + " other=" + gkAfterOther + " (per match: shot=" + (gkAfterShot / M).ToString("F1", inv) + " clearance=" + (gkAfterClearance / M).ToString("F1", inv) + " pass=" + (gkAfterPass / M).ToString("F1", inv) + ")");
        Console.WriteLine("[PANEL] goal_kick_cause_carried=" + (gkAfterCarried / M).ToString("F1", inv) + " per match (ball rolled or was carried out, no touch event)");
        Console.WriteLine("[PANEL] goal_kick_width just_wide<0.84m=" + gkWide0 + " wide0.84-4.3=" + gkWide1 + " wide4.3-11=" + gkWide2 + " wild>11m=" + gkWide3 + " over_bar=" + gkOverBar);
        Console.WriteLine("[PANEL] pass_cut attempts=" + (dbCutAttempts / M).ToString("F1", inv) + " wins=" + (dbCutWins / M).ToString("F1", inv) + " per match");
        Console.WriteLine("[PANEL] woodwork=" + (woodwork / M).ToString("F2", inv) + " band 0.3-0.6");
        return 0;
    }

    /// <summary>Classifies every ball that leaves over a goal line by what sent it there.</summary>
    private static int GoalOutProbe(int seedStart, int matches)
    {
        var counts = new System.Collections.Generic.Dictionary<string, int>();
        int total = 0;

        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(seedStart + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);

            string last = "none";
            for (int e = 0; e < state.Events.Count; e++)
            {
                MatchEvent ev = state.Events[e];
                if (ev.Type == MatchEventType.BallOut && MathF.Abs(ev.Position.X) > Formations.PitchHalfLength - 1f)
                {
                    total++;
                    counts[last] = counts.TryGetValue(last, out int c) ? c + 1 : 1;
                    last = "none";
                    continue;
                }
                switch (ev.Type)
                {
                    case MatchEventType.Shot: last = "shot"; break;
                    case MatchEventType.Clearance: last = "clearance"; break;
                    case MatchEventType.Pass: last = "pass_in_flight"; break;
                    case MatchEventType.PassOut: last = "pass_out"; break;
                    case MatchEventType.PassComplete: last = "received"; break;
                    case MatchEventType.Tackle: last = "tackle"; break;
                    case MatchEventType.Interception: last = "interception"; break;
                    case MatchEventType.Save: last = "save"; break;
                    case MatchEventType.KickOff: last = "none"; break;
                    case MatchEventType.Goal: last = "none"; break;
                }
            }
        }

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[GOALOUT] matches=" + matches + " total=" + total + " per_match=" + (total / (double)matches).ToString("F1", inv));
        foreach (var kv in counts)
            Console.WriteLine("[GOALOUT] " + kv.Key + "=" + kv.Value + " (" + (100.0 * kv.Value / Math.Max(1, total)).ToString("F0", inv) + "%)");
        return 0;
    }

    /// <summary>Keeper behaviour: how often he leaves his box to sweep, and how many shots he faces and saves.</summary>
    private static int KeeperProbe(int seedStart, int matches)
    {
        int sweeps = 0, saves = 0, goalsConceded = 0;
        double meanKeeperX = 0; int samples = 0;

        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(seedStart + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
            bool wasOwner = false;
            for (int t = 0; t < total; t++)
            {
                sim.AdvanceTicks(1);
                PlayerState keeper = state.Home.Players[0];
                bool owner = state.PossessionPlayerId == keeper.Id;
                if (owner && !wasOwner)
                {
                    meanKeeperX += keeper.Position.X; samples++;
                    if (keeper.Position.X > -Formations.PitchHalfLength + 16.5f) sweeps++;
                }
                wasOwner = owner;
            }
            for (int e = 0; e < state.Events.Count; e++)
                if (state.Events[e].Type == MatchEventType.Save) saves++;
            goalsConceded += state.Away.Score;
        }

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[KEEPER] matches=" + matches
            + " sweeps_per_match=" + (sweeps / (double)matches).ToString("F2", inv)
            + " keeper_touches_per_match=" + (samples / (double)matches).ToString("F1", inv)
            + " mean_touch_x=" + (samples == 0 ? 0 : meanKeeperX / samples).ToString("F1", inv)
            + " saves_per_match=" + (saves / (double)matches).ToString("F1", inv)
            + " conceded_per_match=" + (goalsConceded / (double)matches).ToString("F2", inv));
        return 0;
    }

    /// <summary>Counts each dead-ball phase and how long it lasts: a phase that never ends is a stuck match.</summary>
    private static int PhaseProbe(int seedStart, int matches)
    {
        int kinds = 10;
        int[] count = new int[kinds];
        long[] ticks = new long[kinds];
        int[] longest = new int[kinds];
        int stuck = 0;

        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(seedStart + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
            MatchPhase previous = state.Phase;
            int run = 0;
            for (int t = 0; t < total; t++)
            {
                sim.AdvanceTicks(1);
                if (state.Phase != previous)
                {
                    int idx = (int)previous;
                    if (idx >= 0 && idx < kinds && run > 0)
                    {
                        count[idx]++; ticks[idx] += run;
                        if (run > longest[idx]) longest[idx] = run;
                        if (previous >= MatchPhase.ThrowIn && run >= 300) stuck++;
                    }
                    previous = state.Phase; run = 0;
                }
                run++;
            }
        }

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string[] names = { "KickOff", "InPlay", "GoalScored", "HalfTime", "FullTime", "ThrowIn", "Corner", "GoalKick", "FreeKick", "Penalty" };
        for (int k = 5; k < kinds; k++)
        {
            double perMatch = count[k] / (double)matches;
            double meanSeconds = count[k] == 0 ? 0 : ticks[k] / (double)count[k] / MatchState.TicksPerSecond;
            Console.WriteLine("[PHASE] " + names[k] + " per_match=" + perMatch.ToString("F1", inv)
                + " mean_seconds=" + meanSeconds.ToString("F2", inv)
                + " longest_seconds=" + (longest[k] / (double)MatchState.TicksPerSecond).ToString("F1", inv));
        }
        Console.WriteLine("[PHASE] stuck_phases=" + stuck);
        return 0;
    }

    /// <summary>Every countable event per side in identical-team matches: the counter that differs is the bug.</summary>
    private static int PerSideProbe(int seedStart, int matches)
    {
        int[] home = new int[7];
        int[] away = new int[7];

        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(seedStart + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);

            home[6] += state.PossessionTicksHome;
            away[6] += state.PossessionTicksAway;

            for (int e = 0; e < state.Events.Count; e++)
            {
                MatchEvent ev = state.Events[e];
                int[] target = ev.Side == TeamSide.Home ? home : away;
                switch (ev.Type)
                {
                    case MatchEventType.Shot: target[0]++; break;
                    case MatchEventType.Goal: target[1]++; break;
                    case MatchEventType.Pass: target[2]++; break;
                    case MatchEventType.Tackle: target[3]++; break;
                    case MatchEventType.Interception: target[4]++; break;
                    case MatchEventType.Foul: target[5]++; break;
                }
            }
        }

        Console.WriteLine("[PERSIDE] seeds=" + seedStart + "+" + matches
            + " shots " + home[0] + "/" + away[0]
            + " goals " + home[1] + "/" + away[1]
            + " passes " + home[2] + "/" + away[2]
            + " tackles " + home[3] + "/" + away[3]
            + " inter " + home[4] + "/" + away[4]
            + " fouls " + home[5] + "/" + away[5]
            + " possession_ticks " + home[6] + "/" + away[6]);
        return 0;
    }

    /// <summary>Goals and shots per side per half: separates a mechanics bias from a fitness or behaviour drift.</summary>
    private static int HalvesProbe(int seedStart, int matches)
    {
        int h1Home = 0, h1Away = 0, h2Home = 0, h2Away = 0;
        int s1Home = 0, s1Away = 0, s2Home = 0, s2Away = 0;
        double half = MatchState.MatchSeconds * 0.5f;

        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(seedStart + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);

            for (int e = 0; e < state.Events.Count; e++)
            {
                MatchEvent ev = state.Events[e];
                bool first = ev.ClockSeconds < half;
                if (ev.Type == MatchEventType.Goal)
                {
                    if (ev.Side == TeamSide.Home) { if (first) h1Home++; else h2Home++; }
                    else { if (first) h1Away++; else h2Away++; }
                }
                if (ev.Type == MatchEventType.Shot)
                {
                    if (ev.Side == TeamSide.Home) { if (first) s1Home++; else s2Home++; }
                    else { if (first) s1Away++; else s2Away++; }
                }
            }
        }

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[HALVES] seeds=" + seedStart + "+" + matches + " matches=" + matches
            + " RAW " + h1Home + "," + h1Away + "," + h2Home + "," + h2Away + "," + s1Home + "," + s1Away + "," + s2Home + "," + s2Away + " goals 1st: home=" + (h1Home / (double)matches).ToString("F2", inv) + " away=" + (h1Away / (double)matches).ToString("F2", inv)
            + " | 2nd: home=" + (h2Home / (double)matches).ToString("F2", inv) + " away=" + (h2Away / (double)matches).ToString("F2", inv));
        Console.WriteLine("[HALVES] shots 1st: home=" + (s1Home / (double)matches).ToString("F1", inv) + " away=" + (s1Away / (double)matches).ToString("F1", inv)
            + " | 2nd: home=" + (s2Home / (double)matches).ToString("F1", inv) + " away=" + (s2Away / (double)matches).ToString("F1", inv));
        return 0;
    }

    /// <summary>Shot quality per side: how far out and how wide the chances are, and how many go in.</summary>
    private static int QualityProbe(int matches)
    {
        double homeDist = 0, awayDist = 0, homeZ = 0, awayZ = 0;
        int homeShots = 0, awayShots = 0, homeGoals = 0, awayGoals = 0;

        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(970000 + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);

            for (int e = 0; e < state.Events.Count; e++)
            {
                MatchEvent ev = state.Events[e];
                if (ev.Type != MatchEventType.Shot) continue;
                float goalX = ev.Side == TeamSide.Home ? Formations.PitchHalfLength : -Formations.PitchHalfLength;
                float d = Vec3.Distance(ev.Position, new Vec3(goalX, 0f, 0f));
                if (ev.Side == TeamSide.Home) { homeShots++; homeDist += d; homeZ += MathF.Abs(ev.Position.Z); }
                else { awayShots++; awayDist += d; awayZ += MathF.Abs(ev.Position.Z); }
            }
            homeGoals += state.Home.Score; awayGoals += state.Away.Score;
        }

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[QUALITY] home: shots=" + (homeShots / (double)matches).ToString("F1", inv)
            + " dist=" + (homeShots == 0 ? 0 : homeDist / homeShots).ToString("F1", inv)
            + "m |z|=" + (homeShots == 0 ? 0 : homeZ / homeShots).ToString("F1", inv)
            + "m goals=" + (homeGoals / (double)matches).ToString("F2", inv));
        Console.WriteLine("[QUALITY] away: shots=" + (awayShots / (double)matches).ToString("F1", inv)
            + " dist=" + (awayShots == 0 ? 0 : awayDist / awayShots).ToString("F1", inv)
            + "m |z|=" + (awayShots == 0 ? 0 : awayZ / awayShots).ToString("F1", inv)
            + "m goals=" + (awayGoals / (double)matches).ToString("F2", inv));
        return 0;
    }

    /// <summary>Who wins the ball in the ten seconds after each kick-off: the quickest symmetry test.</summary>
    private static int KickoffProbe(int matches)
    {
        int homeTicks = 0, awayTicks = 0, restarts = 0;
        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(930000 + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
            int watch = 0;
            int koSeen = 0;
            for (int t = 0; t < total; t++)
            {
                sim.AdvanceTicks(1);
                int ko = 0;
                for (int e = 0; e < state.Events.Count; e++) if (state.Events[e].Type == MatchEventType.KickOff) ko++;
                if (ko > koSeen) { restarts += ko - koSeen; koSeen = ko; watch = 600; }
                if (watch > 0)
                {
                    watch--;
                    if (state.PossessionPlayerId >= 0)
                    {
                        PlayerState p = FindById(state, state.PossessionPlayerId);
                        if (p != null) { if (p.Side == TeamSide.Home) homeTicks++; else awayTicks++; }
                    }
                }
            }
        }
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[KICKOFF] matches=" + matches + " restarts=" + restarts
            + " home_ticks=" + homeTicks + " away_ticks=" + awayTicks
            + " home_share=" + (100.0 * homeTicks / Math.Max(1, homeTicks + awayTicks)).ToString("F1", inv) + "%");
        return 0;
    }

    /// <summary>Per-side shot, save and goal counts: separates a bad defence from a bad keeper.</summary>
    private static int SidesProbe(int matches)
    {
        int homeShots = 0, awayShots = 0, homeSaves = 0, awaySaves = 0, homeGoals = 0, awayGoals = 0;
        double homeKeeperX = 0, awayKeeperX = 0; int kSamples = 0;

        for (int i = 0; i < matches; i++)
        {
            MatchState state = MatchState.Create((uint)(920000 + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
            for (int sec = 0; sec < total / 60; sec++)
            {
                sim.AdvanceTicks(60);
                homeKeeperX += state.Home.Players[0].Position.X;
                awayKeeperX += state.Away.Players[0].Position.X;
                kSamples++;
            }

            for (int e = 0; e < state.Events.Count; e++)
            {
                MatchEvent ev = state.Events[e];
                if (ev.Type == MatchEventType.Shot) { if (ev.Side == TeamSide.Home) homeShots++; else awayShots++; }
                if (ev.Type == MatchEventType.Save)
                {
                    PlayerState keeper = FindById(state, ev.PlayerId);
                    if (keeper != null) { if (keeper.Side == TeamSide.Home) homeSaves++; else awaySaves++; }
                }
            }
            homeGoals += state.Home.Score; awayGoals += state.Away.Score;
        }

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[SIDES] matches=" + matches + " home: shots=" + (homeShots / (double)matches).ToString("F1", inv)
            + " saves=" + (homeSaves / (double)matches).ToString("F1", inv)
            + " goals=" + (homeGoals / (double)matches).ToString("F2", inv)
            + " keeper_x=" + (kSamples == 0 ? 0 : homeKeeperX / kSamples).ToString("F1", inv));
        Console.WriteLine("[SIDES] away: shots=" + (awayShots / (double)matches).ToString("F1", inv)
            + " saves=" + (awaySaves / (double)matches).ToString("F1", inv)
            + " goals=" + (awayGoals / (double)matches).ToString("F2", inv)
            + " keeper_x=" + (kSamples == 0 ? 0 : awayKeeperX / kSamples).ToString("F1", inv));
        return 0;
    }

    private static PlayerState FindById(MatchState state, int id)
    {
        for (int i = 0; i < state.Home.Players.Length; i++) if (state.Home.Players[i].Id == id) return state.Home.Players[i];
        for (int i = 0; i < state.Away.Players.Length; i++) if (state.Away.Players[i].Id == id) return state.Away.Players[i];
        return null;
    }

    /// <summary>Runs one match through the camera director and measures coverage, cuts and framing.</summary>
    private static int CameraProbe(int seed)
    {
        MatchState state = MatchState.Create((uint)seed, "4-3-3", "4-4-2");
        MatchSimulation sim = new MatchSimulation(state);
        CameraDirector director = new CameraDirector();

        var timeInShot = new double[5];
        int ticks = 0, ballInFrame = 0, goalsSeen = 0;
        int[] missByType = new int[5]; int[] ticksByType = new int[5];
        const int cellsX = 7, cellsZ = 5;
        bool[,] covered = new bool[cellsX, cellsZ];
        double seconds = 0;

        int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
        for (int t = 0; t < total; t++)
        {
            int before = state.Home.Score + state.Away.Score;
            sim.AdvanceTicks(1);
            if (state.Home.Score + state.Away.Score > before) { director.NotifyGoal(); goalsSeen++; }

            float dt = 1f / MatchState.TicksPerSecond;
            CameraShot shot = director.Evaluate(state, dt);
            seconds += dt;
            ticks++;
            timeInShot[(int)shot.Type] += dt;
            ticksByType[(int)shot.Type]++;
            if (shot.Contains(state.Ball.Position)) ballInFrame++; else missByType[(int)shot.Type]++;

            shot.FrameExtent(out float hw, out float hh);
            for (int cx = 0; cx < cellsX; cx++)
            {
                for (int cz = 0; cz < cellsZ; cz++)
                {
                    if (covered[cx, cz]) continue;
                    float px = -Formations.PitchHalfLength + (cx + 0.5f) * (2f * Formations.PitchHalfLength / cellsX);
                    float pz = -Formations.PitchHalfWidth + (cz + 0.5f) * (2f * Formations.PitchHalfWidth / cellsZ);
                    if (MathF.Abs(px - shot.Target.X) <= hw && MathF.Abs(pz - shot.Target.Z) <= hh) covered[cx, cz] = true;
                }
            }
        }

        int coveredCells = 0;
        for (int cx = 0; cx < cellsX; cx++) for (int cz = 0; cz < cellsZ; cz++) if (covered[cx, cz]) coveredCells++;

        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[CAMERA] seed=" + seed + " cuts=" + director.Cuts
            + " cuts_per_min=" + (director.Cuts / (seconds / 60.0)).ToString("F2", inv)
            + " ball_in_frame=" + (100.0 * ballInFrame / Math.Max(1, ticks)).ToString("F1", inv) + "%"
            + " pitch_coverage=" + (100.0 * coveredCells / (cellsX * cellsZ)).ToString("F0", inv) + "%"
            + " goals=" + goalsSeen);
        Console.WriteLine("[CAMERA] time share wide=" + (100 * timeInShot[0] / seconds).ToString("F1", inv)
            + "% attacking_third=" + (100 * timeInShot[1] / seconds).ToString("F1", inv)
            + "% behind_goal=" + (100 * timeInShot[2] / seconds).ToString("F1", inv)
            + "% celebration=" + (100 * timeInShot[3] / seconds).ToString("F1", inv) + "%"
            + " | misses wide=" + missByType[0] + "/" + ticksByType[0]
            + " third=" + missByType[1] + "/" + ticksByType[1]
            + " behind=" + missByType[2] + "/" + ticksByType[2]
            + " celeb=" + missByType[3] + "/" + ticksByType[3]);
        return 0;
    }

    /// <summary>Measures the ball model directly: bounce height ratio and how far side spin bends a pass.</summary>
    private static int PhysicsProbe()
    {
        // 1. Drop the ball from 3 m with nobody near it and watch the first bounce.
        MatchState drop = MatchState.Create(9001u, "4-3-3", "4-4-2");
        MatchSimulation dropSim = new MatchSimulation(drop);
        BallState db = drop.Ball;
        db.Position = new Vec3(0f, 3f, 0f);
        db.Velocity = Vec3.Zero;
        db.Spin = 0f;
        drop.Ball = db;
        drop.PossessionPlayerId = -1;

        float firstBounceHeight = 0f;
        bool bounced = false;
        float peakBefore = 3f;
        for (int t = 0; t < 600; t++)
        {
            dropSim.AdvanceTicks(1);
            if (drop.PossessionPlayerId >= 0) { drop.PossessionPlayerId = -1; drop.Ball = new BallState { Position = drop.Ball.Position, Velocity = drop.Ball.Velocity, Spin = drop.Ball.Spin, LastTouch = drop.Ball.LastTouch }; }
            if (!bounced && drop.Ball.Velocity.Y > 0.5f && drop.Ball.Position.Y < 0.3f) bounced = true;
            if (bounced && drop.Ball.Position.Y > firstBounceHeight) firstBounceHeight = drop.Ball.Position.Y;
        }

        // 2. Two identical passes, one with side spin: how far apart do they end up after half a second?
        float StraightEnd(Vec3 vel, float spin)
        {
            MatchState st = MatchState.Create(9002u, "4-3-3", "4-4-2");
            MatchSimulation sim = new MatchSimulation(st);
            BallState b = st.Ball;
            b.Position = new Vec3(0f, 0.3f, 0f);
            b.Velocity = vel;
            b.Spin = spin;
            st.Ball = b;
            st.PossessionPlayerId = -1;
            for (int t = 0; t < 30; t++)
            {
                sim.AdvanceTicks(1);
                if (st.PossessionPlayerId >= 0) { st.PossessionPlayerId = -1; }
            }
            return st.Ball.Position.Z;
        }

        float zStraight = StraightEnd(new Vec3(20f, 1f, 0f), 0f);
        float zCurved = StraightEnd(new Vec3(20f, 1f, 0f), 8f);

        Console.WriteLine("[PHYS] drop_3m first_bounce_height=" + firstBounceHeight.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
            + "m ratio=" + (firstBounceHeight / 3f).ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
        Console.WriteLine("[PHYS] curve_0.5s straight_z=" + zStraight.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
            + " curved_z=" + zCurved.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
            + " deviation=" + MathF.Abs(zCurved - zStraight).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "m");
        return 0;
    }

    /// <summary>Runs matches with a given home tactic and records the same columns as --calib plus mean block height.</summary>
    private static int TacticBatch(uint seedStart, int count, string outFile, string homeFormation, string awayFormation,
        float mentality, float pressing, float width, float tempo, float line)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < count; i++)
        {
            uint seed = seedStart + (uint)i;
            MatchState state = MatchState.Create(seed, homeFormation, awayFormation);
            state.Home.Tactic = new TacticProfile(mentality, pressing, width, tempo, line);
            MatchSimulation sim = new MatchSimulation(state);

            double homeX = 0, awayX = 0; int homeN = 0, awayN = 0;
            int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
            for (int sec = 0; sec < total / 60; sec++)
            {
                sim.AdvanceTicks(60);
                for (int k = 1; k < state.Home.Players.Length; k++) { homeX += state.Home.Players[k].Position.X; homeN++; }
                for (int k = 1; k < state.Away.Players.Length; k++) { awayX += state.Away.Players[k].Position.X; awayN++; }
            }

            int shots = 0, passes = 0, completed = 0, tackles = 0, fouls = 0, cards = 0, interceptions = 0, passLost = 0, passOut = 0, woodwork = 0, offside = 0;
            int[] shotBucket = new int[4];
            for (int e = 0; e < state.Events.Count; e++)
            {
                MatchEvent ev = state.Events[e];
                switch (ev.Type)
                {
                    case MatchEventType.Woodwork: woodwork++; break;
                    case MatchEventType.Offside: offside++; break;
                    case MatchEventType.Shot:
                        shots++;
                        {
                            float d = Vec3.Distance(ev.Position, new Vec3(ev.Side == TeamSide.Home ? 52.5f : -52.5f, 0f, 0f));
                            shotBucket[d < 6f ? 0 : d < 12f ? 1 : d < 18f ? 2 : 3]++;
                        }
                        break;
                    case MatchEventType.Pass: passes++; break;
                    case MatchEventType.PassComplete: completed++; break;
                    case MatchEventType.PassLost: passLost++; break;
                    case MatchEventType.PassOut: passOut++; break;
                    case MatchEventType.Tackle: tackles++; break;
                    case MatchEventType.Foul: fouls++; break;
                    case MatchEventType.Card: cards++; break;
                    case MatchEventType.Interception: interceptions++; break;
                }
            }

            int possHome = state.PossessionTicksHome;
            int possTotal = Math.Max(1, possHome + state.PossessionTicksAway);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            sb.AppendLine(seed + "," + state.Home.Score + "," + state.Away.Score + "," + shots + "," + passes + "," + completed + ","
                + tackles + "," + fouls + "," + cards + "," + interceptions + "," + (100 * possHome / possTotal)
                + "," + passLost + "," + passOut
                + "," + shotBucket[0] + ";" + shotBucket[1] + ";" + shotBucket[2] + ";" + shotBucket[3]
                + "," + (state.Home.Score + state.Away.Score)
                + "," + (homeN == 0 ? 0 : homeX / homeN).ToString("F2", inv)
                + "," + (awayN == 0 ? 0 : awayX / awayN).ToString("F2", inv)
                + "," + woodwork + "," + offside);
        }
        System.IO.File.AppendAllText(outFile, sb.ToString());
        Console.WriteLine("[TAC] " + count + " matches -> " + outFile + " mentality=" + mentality + " pressing=" + pressing
            + " width=" + width + " tempo=" + tempo + " line=" + line + " home=" + homeFormation + " away=" + awayFormation);
        return 0;
    }


    /// <summary>
    /// Post-hoc audit of every pass: what actually ended it. A pass with no terminal event is a pass
    /// whose outcome the event log never recorded, which is why accuracy could not be explained.
    /// </summary>

    /// <summary>
    /// Offside audit: how far beyond the line each flagged runner stood, and how often a pass was played
    /// with a runner beyond the line but nobody was ever called.
    /// </summary>

    /// <summary>Home/away split over one seed block, with the brain streams optionally swapped.</summary>
    private static int SideAudit(int seedStart, int count, bool swap)
    {
        MatchState.SwapBrainStreams = swap;
        int homeWins = 0, draws = 0, awayWins = 0;
        long hg = 0, ag = 0;
        double sumSq = 0;
        for (int i = 0; i < count; i++)
        {
            MatchState state = MatchState.Create((uint)(seedStart + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);
            int h = state.Home.Score, a = state.Away.Score;
            hg += h; ag += a;
            double d = h - a; sumSq += d * d;
            if (h > a) homeWins++; else if (h == a) draws++; else awayWins++;
        }
        MatchState.SwapBrainStreams = false;
        double M = Math.Max(1, count);
        double mean = (hg - ag) / M;
        double var = (sumSq / M) - mean * mean;
        double se = Math.Sqrt(Math.Max(1e-9, var) / M);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[SIDE] swap_streams=" + swap + " matches=" + count
            + " home_goals=" + (hg / M).ToString("F3", inv) + " away_goals=" + (ag / M).ToString("F3", inv)
            + " diff=" + mean.ToString("F3", inv) + " se=" + se.ToString("F3", inv)
            + " t=" + (mean / Math.Max(1e-9, se)).ToString("F2", inv)
            + " homeWins=" + homeWins + " draws=" + draws + " awayWins=" + awayWins);
        return 0;
    }

    private static int OffsideAudit(int seedStart, int count)
    {
        long calls = 0, missed = 0, passesWithRunner = 0, passes = 0;
        long[] gap = new long[5];
        var examples = new System.Text.StringBuilder();
        for (int i = 0; i < count; i++)
        {
            uint seed = (uint)(seedStart + i);
            MatchState state = MatchState.Create(seed, "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            int total = MatchState.TicksPerSecond * (int)MatchState.MatchSeconds;
            int seen = 0;
            int openPassTick = -1; int openPassFlagged = 0; bool openPassCalled = false;
            for (int t = 0; t < total; t++)
            {
                sim.AdvanceTicks(1);
                for (; seen < state.Events.Count; seen++)
                {
                    MatchEvent e = state.Events[seen];
                    if (e.Type == MatchEventType.Pass)
                    {
                        // Close the previous open pass.
                        if (openPassTick >= 0 && openPassFlagged > 0 && !openPassCalled) missed++;
                        passes++;
                        int flagged = 0;
                        for (int k = 0; k < state.OffsideAtPass.Length; k++) if (state.OffsideAtPass[k] >= 0) flagged++;
                        openPassTick = state.Tick; openPassFlagged = flagged; openPassCalled = false;
                        if (flagged > 0) passesWithRunner++;
                    }
                    else if (e.Type == MatchEventType.Offside)
                    {
                        calls++;
                        if (openPassTick >= 0) openPassCalled = true;
                        float g = e.Aux;
                        int b = g < 0.3f ? 0 : g < 1f ? 1 : g < 2f ? 2 : g < 5f ? 3 : 4;
                        gap[b]++;
                        if (examples.Length < 900 && calls % 7 == 0)
                            examples.AppendLine("[OFFSIDE] seed=" + seed + " tick=" + e.Tick + " side=" + e.Side
                                + " gap_m=" + g.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
                    }
                }
            }
            if (openPassTick >= 0 && openPassFlagged > 0 && !openPassCalled) missed++;
        }
        double M = Math.Max(1, count);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[OFFSIDE] matches=" + count + " calls_per_match=" + (calls / M).ToString("F2", inv)
            + " passes_with_a_runner_beyond_the_line=" + (passesWithRunner / M).ToString("F1", inv) + " of " + (passes / M).ToString("F1", inv) + " passes");
        Console.WriteLine("[OFFSIDE] gap_at_pass 0-0.3m=" + gap[0] + " 0.3-1m=" + gap[1] + " 1-2m=" + gap[2] + " 2-5m=" + gap[3] + " 5m+=" + gap[4]);
        Console.WriteLine("[OFFSIDE] flagged_but_never_called=" + (missed / M).ToString("F1", inv) + " per match");
        Console.Write(examples.ToString());
        return 0;
    }

    private static int PassAudit(int seedStart, int count)
    {
        long supGround = 0, supLow = 0, supMid = 0, supHigh = 0, supByPass = 0, supByShot = 0, supByClearance = 0, supByTackle = 0;
        long passes = 0, complete = 0, intercepted = 0, outOfPlay = 0, timedOut = 0, superseded = 0, neverResolved = 0;
        for (int i = 0; i < count; i++)
        {
            MatchState state = MatchState.Create((uint)(seedStart + i), "4-3-3", "4-3-3");
            MatchSimulation sim = new MatchSimulation(state);
            sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);

            for (int e = 0; e < state.Events.Count; e++)
            {
                if (state.Events[e].Type != MatchEventType.Pass) continue;
                passes++;
                string outcome = "never"; float supY = 0f; string supKind = "none";
                for (int k = e + 1; k < state.Events.Count; k++)
                {
                    MatchEventType t = state.Events[k].Type;
                    if (t == MatchEventType.PassComplete) { outcome = "complete"; break; }
                    if (t == MatchEventType.Interception) { outcome = "intercepted"; break; }
                    if (t == MatchEventType.PassOut) { outcome = "out"; break; }
                    if (t == MatchEventType.PassLost) { outcome = "timeout"; break; }
                    if (t == MatchEventType.PassSuperseded) { outcome = "superseded"; break; }
                    if (t == MatchEventType.Pass) { outcome = "superseded"; supY = state.Events[k].Position.Y; supKind = "pass"; break; }
                    if (t == MatchEventType.Shot || t == MatchEventType.Clearance) { outcome = "superseded"; supY = state.Events[k].Position.Y; supKind = t == MatchEventType.Shot ? "shot" : "clearance"; break; }
                    if (t == MatchEventType.Tackle || t == MatchEventType.Foul) { outcome = "superseded"; supY = state.Events[k].Position.Y; supKind = "tackle"; break; }
                    if (t == MatchEventType.Goal) { outcome = "goal"; break; }
                }
                switch (outcome)
                {
                    case "complete": complete++; break;
                    case "intercepted": intercepted++; break;
                    case "out": outOfPlay++; break;
                    case "timeout": timedOut++; break;
                    case "superseded":
                        superseded++;
                        if (supY < 0.3f) supGround++; else if (supY < 1f) supLow++; else if (supY < 2f) supMid++; else supHigh++;
                        if (supKind == "pass") supByPass++; else if (supKind == "shot") supByShot++; else if (supKind == "clearance") supByClearance++; else if (supKind == "tackle") supByTackle++;
                        break;
                    case "goal": complete++; break;
                    default: neverResolved++; break;
                }
            }
        }
        double M = Math.Max(1, count);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Console.WriteLine("[PASS] matches=" + count + " passes_per_match=" + (passes / M).ToString("F1", inv));
        Console.WriteLine("[PASS] complete=" + (complete / M).ToString("F1", inv) + " (" + (100.0 * complete / Math.Max(1, passes)).ToString("F1", inv) + "%)"
            + " intercepted=" + (intercepted / M).ToString("F1", inv) + " (" + (100.0 * intercepted / Math.Max(1, passes)).ToString("F1", inv) + "%)"
            + " out=" + (outOfPlay / M).ToString("F1", inv) + " (" + (100.0 * outOfPlay / Math.Max(1, passes)).ToString("F1", inv) + "%)"
            + " timeout=" + (timedOut / M).ToString("F1", inv) + " (" + (100.0 * timedOut / Math.Max(1, passes)).ToString("F1", inv) + "%)"
            + " superseded=" + (superseded / M).ToString("F1", inv) + " (" + (100.0 * superseded / Math.Max(1, passes)).ToString("F1", inv) + "%)"
            + " never=" + (neverResolved / M).ToString("F1", inv) + " (" + (100.0 * neverResolved / Math.Max(1, passes)).ToString("F1", inv) + "%)");
        Console.WriteLine("[PASS] superseded_ball_height ground<0.3m=" + supGround + " 0.3-1m=" + supLow + " 1-2m=" + supMid + " 2m+=" + supHigh
            + " | by pass=" + supByPass + " shot=" + supByShot + " clearance=" + supByClearance + " tackle=" + supByTackle);
        return 0;
    }

    private static int CalibrationBatch(int seedStart, int count, string outFile)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < count; i++)
        {
            uint seed = (uint)(seedStart + i);
            MatchState state = MatchState.Create(seed, "4-3-3", "4-4-2");
            MatchSimulation sim = new MatchSimulation(state);
            sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);

            int shots = 0, passes = 0, completed = 0, tackles = 0, fouls = 0, cards = 0, interceptions = 0;
            int passLost = 0, passOut = 0, goals = 0;
            int[] shotBucket = new int[4];
            int[] goalBucket = new int[4];
            for (int e = 0; e < state.Events.Count; e++)
            {
                MatchEvent ev = state.Events[e];
                switch (ev.Type)
                {
                    case MatchEventType.Shot:
                        shots++;
                        {
                            float d = Vec3.Distance(ev.Position, new Vec3(ev.Side == TeamSide.Home ? 52.5f : -52.5f, 0f, 0f));
                            shotBucket[d < 6f ? 0 : d < 12f ? 1 : d < 18f ? 2 : 3]++;
                        }
                        break;
                    case MatchEventType.Goal:
                        goals++;
                        break;
                    case MatchEventType.Pass: passes++; break;
                    case MatchEventType.PassComplete: completed++; break;
                    case MatchEventType.PassLost: passLost++; break;
                    case MatchEventType.PassOut: passOut++; break;
                    case MatchEventType.Tackle: tackles++; break;
                    case MatchEventType.Foul: fouls++; break;
                    case MatchEventType.Card: cards++; break;
                    case MatchEventType.Interception: interceptions++; break;
                }
            }
            int possHome = state.PossessionTicksHome;
            int possTotal = Math.Max(1, possHome + state.PossessionTicksAway);
            sb.AppendLine(seed + "," + state.Home.Score + "," + state.Away.Score + "," + shots + "," + passes + "," + completed + ","
                + tackles + "," + fouls + "," + cards + "," + interceptions + "," + (100 * possHome / possTotal)
                + "," + passLost + "," + passOut
                + "," + shotBucket[0] + ";" + shotBucket[1] + ";" + shotBucket[2] + ";" + shotBucket[3]
                + "," + goals);
        }
        System.IO.File.AppendAllText(outFile, sb.ToString());
        Console.WriteLine("[CALIB] wrote " + count + " matches to " + outFile);
        return 0;
    }

    private static void Check(bool ok, string name, string detail)
    {
        _checks++;
        if (!ok) { _failures++; Console.WriteLine("[SELFTEST] FAIL " + name + " | " + detail); }
        else Console.WriteLine("[SELFTEST] PASS " + name + " | " + detail);
    }

    private static MatchState NewMatch(uint seed) => MatchState.Create(seed, "4-3-3", "4-4-2");

    private static ulong RunTicks(uint seed, int ticks)
    {
        MatchState s = NewMatch(seed);
        MatchSimulation sim = new MatchSimulation(s);
        sim.AdvanceTicks(ticks);
        return s.Hash();
    }

    private static void CheckStateCreation()
    {
        MatchState s = NewMatch(2026u);
        Check(s.Home.Players.Length == 11 && s.Away.Players.Length == 11, "state_squads", "11v11");
        Check(Math.Abs(s.Ball.Position.X) < 0.001f, "state_kickoff_ball", "ball at centre");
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
        for (int frame = 0; frame < 1800; frame++) m30.AdvanceTicks(2);

        MatchState s60 = NewMatch(4242u);
        MatchSimulation m60 = new MatchSimulation(s60);
        for (int frame = 0; frame < 3600; frame++) m60.AdvanceTicks(1);

        MatchState s120 = NewMatch(4242u);
        MatchSimulation m120 = new MatchSimulation(s120);
        for (int frame = 0; frame < 7200; frame++) m120.AdvanceTicks(frame % 2 == 0 ? 1 : 0);

        bool sameTicks = s30.Tick == s60.Tick && s60.Tick == s120.Tick && s30.Tick == 3600;
        bool sameHash = s30.Hash() == s60.Hash() && s60.Hash() == s120.Hash();
        Check(sameTicks, "framerate_tick_count", "ticks=" + s30.Tick + "/" + s60.Tick + "/" + s120.Tick);
        Check(sameHash, "framerate_same_result", "hash30=" + s30.Hash().ToString("X16") + " hash120=" + s120.Hash().ToString("X16"));
    }

    private static void CheckSpeedIndependence()
    {
        MatchState fast = NewMatch(5150u);
        MatchSimulation mFast = new MatchSimulation(fast);
        mFast.AdvanceTicks(36000);

        MatchState stepwise = NewMatch(5150u);
        MatchSimulation mStep = new MatchSimulation(stepwise);
        for (int i = 0; i < 10; i++) mStep.AdvanceTicks(3600);

        Check(fast.Hash() == stepwise.Hash(), "speed_10x_same_result", "hash=" + fast.Hash().ToString("X16"));
    }

    private static void CheckFullMatch()
    {
        MatchState state = NewMatch(31337u);
        MatchSimulation sim = new MatchSimulation(state);
        Stopwatch sw = Stopwatch.StartNew();
        sim.AdvanceTicks(MatchState.TicksPerSecond * (int)MatchState.MatchSeconds);
        sw.Stop();

        int halfTime = 0, fullTime = 0, kickOff = 0, goals = 0, shots = 0, ballOut = 0, saves = 0;
        bool monotonic = true;
        int last = -1;
        for (int i = 0; i < state.Events.Count; i++)
        {
            MatchEvent e = state.Events[i];
            if (e.Tick < last) monotonic = false;
            last = e.Tick;
            switch (e.Type)
            {
                case MatchEventType.HalfTime: halfTime++; break;
                case MatchEventType.FullTime: fullTime++; break;
                case MatchEventType.KickOff: kickOff++; break;
                case MatchEventType.Goal: goals++; break;
                case MatchEventType.Shot: shots++; break;
                case MatchEventType.BallOut: ballOut++; break;
                case MatchEventType.Save: saves++; break;
            }
        }

        long ms = sw.ElapsedMilliseconds;
        Console.WriteLine("[SELFTEST] metric full_match_ms=" + ms + " ticks=" + state.Tick
            + " score=" + state.Home.Score + "-" + state.Away.Score + " goals=" + goals
            + " shots=" + shots + " saves=" + saves + " ball_out=" + ballOut
            + " events=" + state.Events.Count
            + " ms_per_tick=" + ((double)ms / state.Tick).ToString("F4"));

        Check(state.Phase == MatchPhase.FullTime, "full_match_reaches_full_time", "phase=" + state.Phase);
        Check(state.Tick == 324000, "full_match_tick_count", "ticks=" + state.Tick);
        Check(halfTime == 1, "full_match_one_half_time", "half_time=" + halfTime);
        Check(fullTime == 1, "full_match_one_full_time", "full_time=" + fullTime);
        Check(kickOff >= 1, "full_match_kick_off_logged", "kick_off=" + kickOff);
        Check(monotonic, "event_log_monotonic", "last_tick=" + last);
        Check(ms < 60000, "headless_match_under_60s", "ms=" + ms);
        Check(state.Home.Score + state.Away.Score <= 40, "score_sane", "score=" + state.Home.Score + "-" + state.Away.Score);
    }


    private static void ShotDiagnostics()
    {
        MatchState s = NewMatch(555u);
        MatchSimulation sim = new MatchSimulation(s);
        sim.AdvanceTicks(324000);

        int[] buckets = new int[5];
        int shots = 0;
        double totalDist = 0;
        Vec3 lastShotPos = Vec3.Zero;
        bool haveShot = false;
        int goals = 0;
        int[] keeperGap = new int[4];

        for (int i = 0; i < s.Events.Count; i++)
        {
            MatchEvent e = s.Events[i];
            if (e.Type == MatchEventType.Shot) { shots++; lastShotPos = e.Position; haveShot = true; totalDist += Vec3.Distance(e.Position, new Vec3(e.Side == TeamSide.Home ? 52.5f : -52.5f, 0f, 0f)); }
            if (e.Type == MatchEventType.Goal && haveShot)
            {
                goals++;
                if (e.Aux < 2f) keeperGap[0]++; else if (e.Aux < 5f) keeperGap[1]++; else if (e.Aux < 10f) keeperGap[2]++; else keeperGap[3]++;
                float d = Vec3.Distance(lastShotPos, new Vec3(e.Side == TeamSide.Home ? 52.5f : -52.5f, 0f, 0f));
                if (d < 6f) buckets[0]++;
                else if (d < 12f) buckets[1]++;
                else if (d < 20f) buckets[2]++;
                else if (d < 30f) buckets[3]++;
                else buckets[4]++;
                haveShot = false;
            }
        }

        int passes = 0, tackles = 0, fouls = 0, interceptions = 0, cards = 0, goals2 = 0;
        for (int i = 0; i < s.Events.Count; i++)
        {
            switch (s.Events[i].Type)
            {
                case MatchEventType.Pass: passes++; break;
                case MatchEventType.Tackle: tackles++; break;
                case MatchEventType.Foul: fouls++; break;
                case MatchEventType.Interception: interceptions++; break;
                case MatchEventType.Card: cards++; break;
                case MatchEventType.Goal: goals2++; break;
            }
        }
        int possHome = s.PossessionTicksHome, possAway = s.PossessionTicksAway;
        int possTotal = Math.Max(1, possHome + possAway);
        Console.WriteLine("[SELFTEST] metric possession_home=" + (100 * possHome / possTotal) + "% away=" + (100 * possAway / possTotal) + "% passes=" + passes + " tackles=" + tackles + " interceptions=" + interceptions + " fouls=" + fouls + " cards=" + cards);

        Console.WriteLine("[SELFTEST] metric shots=" + shots + " avg_shot_distance=" + (shots > 0 ? (totalDist / shots).ToString("F1") : "n/a")
            + " goals=" + goals + " keeper_gap_buckets <2=" + keeperGap[0] + " 2-5=" + keeperGap[1] + " 5-10=" + keeperGap[2] + " 10+=" + keeperGap[3] + " goal_shot_distance buckets <6=" + buckets[0] + " 6-12=" + buckets[1] + " 12-20=" + buckets[2] + " 20-30=" + buckets[3] + " 30+=" + buckets[4]);
    }

    private static void CalibrationRun()
    {
        int matches = 5;
        CalibrationReport report = Calibration.Run(matches, 1000u, "4-3-3", "4-4-2");
        Console.WriteLine("[SELFTEST] calibration " + report.ToLine());
    }

    private static void ScoreDistribution()
    {
        int totalGoals = 0, totalShots = 0, totalSaves = 0, minGoals = int.MaxValue, maxGoals = 0;
        int seeds = 10;
        for (uint seed = 100; seed < 100 + seeds; seed++)
        {
            MatchState s = NewMatch(seed);
            MatchSimulation sim = new MatchSimulation(s);
            sim.AdvanceTicks(324000);
            int goals = s.Home.Score + s.Away.Score;
            int shots = 0, saves = 0;
            for (int i = 0; i < s.Events.Count; i++)
            {
                if (s.Events[i].Type == MatchEventType.Shot) shots++;
                if (s.Events[i].Type == MatchEventType.Save) saves++;
            }
            totalGoals += goals; totalShots += shots; totalSaves += saves;
            if (goals < minGoals) minGoals = goals;
            if (goals > maxGoals) maxGoals = goals;
            Console.WriteLine("[SELFTEST] seed " + seed + " score=" + s.Home.Score + "-" + s.Away.Score + " shots=" + shots + " saves=" + saves);
        }
        Console.WriteLine("[SELFTEST] metric distribution seeds=" + seeds
            + " avg_goals=" + ((double)totalGoals / seeds).ToString("F2")
            + " min_goals=" + minGoals + " max_goals=" + maxGoals
            + " avg_shots=" + ((double)totalShots / seeds).ToString("F1")
            + " avg_saves=" + ((double)totalSaves / seeds).ToString("F1"));
    }
}
