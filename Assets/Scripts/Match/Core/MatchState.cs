using System;

namespace Football.Match.Core
{
    /// <summary>
    /// Everything a match is. Pure C#: no UnityEngine type appears here, so the whole match
    /// can be simulated, cloned, hashed and tested without a scene or a renderer.
    /// </summary>
    public sealed class MatchState
    {
        public static bool SwapBrainStreams;   // diagnostic only
        public const int TicksPerSecond = 60;
        public const float MatchSeconds = 5400f;     // 90 minutes
        public const float HalfTimeSeconds = 2700f;

        public uint Seed;
        public int Tick;
        public float ClockSeconds;
        public MatchPhase Phase;
        public bool HalfTimeReached;
        public BallState Ball;
        public TeamState Home;
        public TeamState Away;
        public MatchEventLog Events;
        public Rng Rng;
        public int KickCooldownHome;
        public int KickCooldownAway;
        public int PossessionPlayerId = -1;
        public TeamSide PossessionSide;
        public int PossessionTicks;
        public int RestartTicks;   // ticks left in the post-kick-off shape window
        public int[] OffsideAtPass = new int[11];   // ids caught offside the moment the ball was played
        public float[] OffsideGapAtPass = new float[11];   // how far beyond the line each of them stood, in metres
        // There is no offside from a throw-in, a corner or a goal kick: the pass that follows one is exempt.
        public bool PassIsExemptFromOffside;
        public int PhaseTicks;                      // ticks spent in the current phase
        public Vec3 RestartSpot;                    // where the dead ball was placed
        public int PassTargetPlayerId = -1;
        public int PassFromPlayerId = -1;
        public int PassTicks;
        public int PossessionTicksHome;
        public int ShotCooldownHome;
        public int ShotCooldownAway;
        public int PossessionTicksAway;
        // The two brains draw from their own streams. The streams are part of the match state, not of
        // the brain object: a clone that restarted them would replay a different match from the same
        // snapshot, which is what the clone-restore self-test caught.
        // A save belongs to one shot. Without a shot identity the keeper logged a save on every tick the
        // ball spent inside his reach, and the match reported about 170 saves.
        // The keeper's lateral position is his own state, not a copy of the ball's: a keeper who
        // mirrors the ball's Z instantly covers a goal that no real keeper covers.
        public float KeeperZHome;
        public float KeeperZAway;
        public int PassSeq;                       // identity of the pass currently in flight
        public int ShotSeq;
        public int LastSavedShotSeq = -1;
        public Rng BrainRngHome;
        public Rng BrainRngAway;

        public static MatchState Create(uint seed, string homeFormation, string awayFormation)
        {
            MatchState s = new MatchState();
            s.Seed = seed;
            s.Rng = new Rng(Rng.Derive(seed, 1));
            // A measurement switch: swapping the two streams tells us whether the home/away difference
            // comes from which stream a side draws from, rather than from anything about the pitch.
            s.BrainRngHome = new Rng(Rng.Derive(seed, SwapBrainStreams ? 12 : 11));
            s.BrainRngAway = new Rng(Rng.Derive(seed, SwapBrainStreams ? 11 : 12));
            s.Phase = MatchPhase.KickOff;
            s.Ball = BallState.AtKickOff();
            s.Events = new MatchEventLog();
            s.Home = BuildTeam(TeamSide.Home, "Home", homeFormation);
            s.Away = BuildTeam(TeamSide.Away, "Away", awayFormation);
            return s;
        }

        private static TeamState BuildTeam(TeamSide side, string name, string formation)
        {
            TeamState t = new TeamState();
            t.Side = side;
            t.Name = name;
            t.FormationCode = formation;
            t.FormationSlots = Formations.Slots(formation, side);
            t.Tactic = new TacticProfile();
            t.Players = new PlayerState[11];
            for (int i = 0; i < 11; i++)
            {
                PlayerRole role = Formations.RoleAt(i);
                PlayerState p = new PlayerState();
                p.Id = (side == TeamSide.Home ? 100 : 200) + i;
                p.ShirtNumber = i + 1;
                p.Side = side;
                p.Role = role;
                p.Position = t.FormationSlots[i];
                p.Velocity = Vec3.Zero;
                p.Facing = side == TeamSide.Home ? 0f : MathF.PI;
                p.Stamina01 = 1f;
                p.Attributes = PlayerAttributes.Default(role);
                p.IntentTarget = t.FormationSlots[i];
                p.Action = PlayerAction.HoldShape;
                t.Players[i] = p;
            }
            t.ShirtNumbersUnique = CheckNumbers(t);
            return t;
        }

        /// <summary>
        /// Two players of one team wearing the same number is a defect a viewer catches before any
        /// log line: it happened, two reds both wore 9. The numbers are handed out 1..11 and then
        /// checked here, and a duplicate is repaired from the numbers nobody is wearing rather than
        /// left for the picture to find.
        /// </summary>
        static bool CheckNumbers(TeamState team)
        {
            bool[] used = new bool[100];
            bool ok = true;
            for (int i = 0; i < team.Players.Length; i++)
            {
                int n = team.Players[i].ShirtNumber;
                if (n <= 0 || n >= used.Length || used[n]) { ok = false; continue; }
                used[n] = true;
            }
            if (ok) return true;

            for (int i = 0; i < team.Players.Length; i++)
            {
                int n = team.Players[i].ShirtNumber;
                bool duplicate = false;
                for (int j = 0; j < i; j++)
                    if (team.Players[j].ShirtNumber == n) duplicate = true;
                if (n > 0 && n < used.Length && !duplicate) continue;

                for (int candidate = 1; candidate < 100; candidate++)
                {
                    bool taken = false;
                    for (int j = 0; j < team.Players.Length; j++)
                        if (j != i && team.Players[j].ShirtNumber == candidate) taken = true;
                    if (taken) continue;
                    team.Players[i].ShirtNumber = candidate;
                    break;
                }
            }
            return false;
        }

        public MatchState Clone()
        {
            MatchState s = new MatchState();
            s.Seed = Seed;
            s.Tick = Tick;
            s.ClockSeconds = ClockSeconds;
            s.Phase = Phase;
            s.HalfTimeReached = HalfTimeReached;
            s.Ball = Ball;
            s.Home = Home.Clone();
            s.Away = Away.Clone();
            s.Events = new MatchEventLog();
            s.Events.CopyFrom(Events);
            s.Rng = Rng;
            s.KickCooldownHome = KickCooldownHome;
            s.KickCooldownAway = KickCooldownAway;
            s.PossessionPlayerId = PossessionPlayerId;
            s.PossessionSide = PossessionSide;
            s.PossessionTicks = PossessionTicks;
            s.RestartTicks = RestartTicks;
            s.PhaseTicks = PhaseTicks;
            s.RestartSpot = RestartSpot;
            s.OffsideAtPass = new int[11];
            for (int i = 0; i < 11; i++) s.OffsideAtPass[i] = OffsideAtPass[i];
            s.PassTargetPlayerId = PassTargetPlayerId;
            s.PassFromPlayerId = PassFromPlayerId;
            s.PassTicks = PassTicks;
            s.PossessionTicksHome = PossessionTicksHome;
            s.ShotCooldownHome = ShotCooldownHome;
            s.ShotCooldownAway = ShotCooldownAway;
            s.PossessionTicksAway = PossessionTicksAway;
            s.KeeperZHome = KeeperZHome;
            s.KeeperZAway = KeeperZAway;
            s.PassSeq = PassSeq;
            s.PassIsExemptFromOffside = PassIsExemptFromOffside;
            s.ShotSeq = ShotSeq;
            s.LastSavedShotSeq = LastSavedShotSeq;
            s.BrainRngHome = BrainRngHome;
            s.BrainRngAway = BrainRngAway;
            return s;
        }

        public void CopyFrom(MatchState o)
        {
            Seed = o.Seed;
            Tick = o.Tick;
            ClockSeconds = o.ClockSeconds;
            Phase = o.Phase;
            HalfTimeReached = o.HalfTimeReached;
            Ball = o.Ball;
            Home.CopyFrom(o.Home);
            Away.CopyFrom(o.Away);
            Events.CopyFrom(o.Events);
            Rng = o.Rng;
            KickCooldownHome = o.KickCooldownHome;
            KickCooldownAway = o.KickCooldownAway;
            PossessionPlayerId = o.PossessionPlayerId;
            PossessionSide = o.PossessionSide;
            PossessionTicks = o.PossessionTicks;
            PassTargetPlayerId = o.PassTargetPlayerId;
            PassFromPlayerId = o.PassFromPlayerId;
            KeeperZHome = o.KeeperZHome;
            KeeperZAway = o.KeeperZAway;
            PassSeq = o.PassSeq;
            PassIsExemptFromOffside = o.PassIsExemptFromOffside;
            ShotSeq = o.ShotSeq;
            LastSavedShotSeq = o.LastSavedShotSeq;
            BrainRngHome = o.BrainRngHome;
            BrainRngAway = o.BrainRngAway;
            PassTicks = o.PassTicks;
            PossessionTicksHome = o.PossessionTicksHome;
            ShotCooldownHome = o.ShotCooldownHome;
            ShotCooldownAway = o.ShotCooldownAway;
            PossessionTicksAway = o.PossessionTicksAway;
        }

        /// <summary>Quantised state hash: same seed and same ticks must give the same value on any frame rate.</summary>
        public ulong Hash()
        {
            ulong h = 1469598103934665603UL;
            h = MatchEventLog.HashMix(h, Seed);
            h = MatchEventLog.HashMix(h, (ulong)(uint)Tick);
            h = MatchEventLog.HashMix(h, (ulong)Quantise(ClockSeconds));
            h = MatchEventLog.HashMix(h, (ulong)(uint)Phase);
            h = MatchEventLog.HashMix(h, HalfTimeReached ? 1UL : 0UL);
            h = MatchEventLog.HashMix(h, (ulong)Quantise(Ball.Position.X));
            h = MatchEventLog.HashMix(h, (ulong)Quantise(Ball.Position.Y));
            h = MatchEventLog.HashMix(h, (ulong)Quantise(Ball.Position.Z));
            h = MatchEventLog.HashMix(h, (ulong)Quantise(Ball.Velocity.X));
            h = MatchEventLog.HashMix(h, (ulong)Quantise(Ball.Velocity.Z));
            h = MatchEventLog.HashMix(h, (ulong)(uint)Home.Score);
            h = MatchEventLog.HashMix(h, (ulong)(uint)Away.Score);
            h = MatchEventLog.HashMix(h, (ulong)(uint)KickCooldownHome);
            h = MatchEventLog.HashMix(h, (ulong)(uint)KickCooldownAway);
            h = MatchEventLog.HashMix(h, (ulong)(uint)PossessionPlayerId);
            h = MatchEventLog.HashMix(h, (ulong)(uint)PossessionTicks);
            h = MatchEventLog.HashMix(h, (ulong)(uint)PassTargetPlayerId);
            h = MatchEventLog.HashMix(h, (ulong)(uint)PossessionTicksHome);
            h = MatchEventLog.HashMix(h, (ulong)(uint)ShotCooldownHome);
            h = MatchEventLog.HashMix(h, (ulong)(uint)PossessionTicksAway);
            h = MatchEventLog.HashMix(h, (ulong)Quantise(KeeperZHome));
            h = MatchEventLog.HashMix(h, (ulong)Quantise(KeeperZAway));
            h = MatchEventLog.HashMix(h, (ulong)(uint)ShotSeq);
            h = MatchEventLog.HashMix(h, (ulong)(uint)LastSavedShotSeq);
            h = MatchEventLog.HashMix(h, (ulong)BrainRngHome.State);
            h = MatchEventLog.HashMix(h, (ulong)BrainRngAway.State);
            h = TeamHash(h, Home);
            h = TeamHash(h, Away);
            h = MatchEventLog.HashMix(h, Events.Hash());
            return h;
        }

        private static ulong TeamHash(ulong h, TeamState t)
        {
            for (int i = 0; i < t.Players.Length; i++)
            {
                PlayerState p = t.Players[i];
                h = MatchEventLog.HashMix(h, (ulong)Quantise(p.Position.X));
                h = MatchEventLog.HashMix(h, (ulong)Quantise(p.Position.Z));
                h = MatchEventLog.HashMix(h, (ulong)Quantise(p.Velocity.X));
                h = MatchEventLog.HashMix(h, (ulong)Quantise(p.Velocity.Z));
                h = MatchEventLog.HashMix(h, (ulong)Quantise(p.Stamina01));
            }
            return h;
        }

        private static long Quantise(float v)
        {
            return (long)MathF.Round(v * 10000f);
        }
    }
}
