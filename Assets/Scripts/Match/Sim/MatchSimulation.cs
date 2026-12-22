using System;

namespace Football.Match.Core
{
    /// <summary>
    /// Fixed-tick match simulation. One tick is one step of logic; rendering never feeds back
    /// into it, so a 30 Hz device and a 120 Hz device play exactly the same match.
    /// The clock is derived from the tick count, never accumulated, so it cannot drift.
    /// </summary>
    public sealed class MatchSimulation
    {
        public const float Dt = 1f / MatchState.TicksPerSecond;

        private const int HalfTimeTick = (int)(MatchState.HalfTimeSeconds * MatchState.TicksPerSecond);
        private const int FullTimeTick = (int)(MatchState.MatchSeconds * MatchState.TicksPerSecond);
        private const int PassFlightTimeoutTicks = 300;

        private double _accumulator;

        // A parried ball is still inside the keeper's reach on the next tick, and every tick it was
        // counted again: one save became ten and the on-target figure came out at 619%.
        private int _parryGuardTicks;

        // Temporary instrumentation: where do saves come from, and what does the keeper actually cover?
        public int DbSmother, DbParry, DbCatch, DbPenalty;
        public int DbShotsOnTarget;
        public int DbPassCutAttempts, DbPassCutWins;   // a defender within reach of the ball while a pass is in flight
        public int[] DbShotDist = new int[7];          // <6, 6-9, 9-12, 12-16, 16-20, 20-25, 25+
        public int DbShotsKeeperCoversAll;             // shots where his reach spans the whole goal mouth
        public double DbGoalHalfAngleSum, DbKeeperHalfAngleSum;
        public int[] DbSaveGap = new int[6];           // |ballZ - keeperZ| at the save: 0-0.5 .. 3+
        private int _dbSeenEvents;

        private readonly TeamBrain _homeBrain;
        private readonly TeamBrain _awayBrain;

        public MatchState State { get; private set; }

        public MatchSimulation(MatchState state)
        {
            State = state;
            // Each side draws from its own stream: a shared stream hands the side that draws first a
            // systematically different sequence, which is a bias nobody can see in the code.
            _homeBrain = new TeamBrain(state, state.Home, true);
            _awayBrain = new TeamBrain(state, state.Away, false);
        }

        public bool IsFinished { get { return State.Phase == MatchPhase.FullTime; } }

        public void AdvanceTicks(int ticks)
        {
            for (int i = 0; i < ticks; i++) Step();
        }

        /// <summary>Real-time entry point: converts elapsed seconds into whole ticks, keeps the remainder.</summary>
        public void AdvanceTime(double seconds)
        {
            _accumulator += seconds;
            while (_accumulator >= Dt)
            {
                _accumulator -= Dt;
                Step();
                if (IsFinished) { _accumulator = 0.0; break; }
            }
        }

        public void Step()
        {
            if (State.Phase == MatchPhase.FullTime) return;

            State.Tick++;
            State.ClockSeconds = State.Tick * Dt;
            if (State.RestartTicks > 0) State.RestartTicks--;
            if (_parryGuardTicks > 0) _parryGuardTicks--;
            State.PhaseTicks++;

            // A dead-ball phase ends when the ball is played, or after five seconds so it can never hang.
            if (State.Phase >= MatchPhase.ThrowIn && State.Phase <= MatchPhase.FreeKick)
            {
                bool ballPlayed = State.PassTargetPlayerId >= 0
                    || Vec3.Distance(State.Ball.Position, State.RestartSpot) > 2f;
                if (ballPlayed || State.PhaseTicks > 300)
                {
                    State.Phase = MatchPhase.InPlay;
                    State.PhaseTicks = 0;
                }
            }

            if (State.Tick == 1)
            {
                ResetToKickOff(TeamSide.Home);
                State.Phase = MatchPhase.InPlay;
            }

            if (!State.HalfTimeReached && State.Tick >= HalfTimeTick)
            {
                State.HalfTimeReached = true;
                Log(MatchEventType.HalfTime, TeamSide.Home, -1, State.Ball.Position);
                // The other side kicks off the second half. Without it one team starts every restart.
                ResetToKickOff(TeamSide.Away);
            }

            if (State.Tick >= FullTimeTick)
            {
                State.Phase = MatchPhase.FullTime;
                Log(MatchEventType.FullTime, TeamSide.Home, -1, State.Ball.Position);
                return;
            }

            if (State.PossessionPlayerId >= 0)
            {
                State.PossessionTicks++;
                if (State.PossessionSide == TeamSide.Home) State.PossessionTicksHome++;
                else State.PossessionTicksAway++;
            }

            if (State.ShotCooldownHome > 0) State.ShotCooldownHome--;
            if (State.ShotCooldownAway > 0) State.ShotCooldownAway--;

            if (State.PassTargetPlayerId >= 0)
            {
                State.PassTicks++;
                if (State.PassTicks > PassFlightTimeoutTicks)
                {
                    Log(MatchEventType.PassLost, State.PassFromPlayerId, State.Ball.Position);
                    State.PassTargetPlayerId = -1;
                    State.PassFromPlayerId = -1;
                    State.PassTicks = 0;
                }
            }

            int eventsBefore = State.Events.Count;
            int passBefore = State.PassTargetPlayerId;
            int evBefore = State.Events.Count;
            _homeBrain.Update();
            _awayBrain.Update();
            MeasureShots(eventsBefore);

            MovePlayers();
            UpdateBall();
            ResolveControl();
            ResolveTackles();
            ResolveGoalkeeper();
            ResolveGoalAndOut();
            ResolvePenalty();
            ClosePassIfDropped(passBefore, evBefore);
        }

        /// <summary>
        /// Every pass must end with exactly one recorded outcome. If the pass was dropped during this
        /// tick without a complete, interception, out or loss, it is recorded as superseded here, so no
        /// pass can disappear from the statistics.
        /// </summary>
        private void ClosePassIfDropped(int passBefore, int evBefore)
        {
            if (passBefore < 0 || State.PassTargetPlayerId >= 0) return;
            for (int i = evBefore; i < State.Events.Count; i++)
            {
                MatchEventType t = State.Events[i].Type;
                if (t == MatchEventType.PassComplete || t == MatchEventType.Interception
                    || t == MatchEventType.PassOut || t == MatchEventType.PassLost
                    || t == MatchEventType.PassSuperseded) return;
            }
            MatchEvent e = new MatchEvent();
            e.Tick = State.Tick;
            e.ClockSeconds = State.ClockSeconds;
            e.Type = MatchEventType.PassSuperseded;
            PlayerState passer = FindPlayer(State.PassFromPlayerId);
            e.Side = passer != null ? passer.Side : TeamSide.Home;
            e.PlayerId = State.PassFromPlayerId;
            e.Position = State.Ball.Position;
            e.Aux = State.PassSeq;
            State.Events.Add(e);
        }

        // ---------------------------------------------------------------- movement

        private void MovePlayers()
        {
            MoveTeam(State.Home);
            MoveTeam(State.Away);
            ResolveBodyCollisions();
        }

        /// <summary>
        /// Two players were ending up in the same place, so one body rendered inside another. The
        /// engine keeps a minimum gap itself: every overlapping pair is pushed apart by half the
        /// overlap, then put back inside the pitch. A player on the ball is pushed less than the
        /// one closing him down, so a challenge never teleports the ball carrier.
        /// </summary>
        private void ResolveBodyCollisions()
        {
            const float MinGap = 0.95f;
            PlayerState[] all = new PlayerState[State.Home.Players.Length + State.Away.Players.Length];
            for (int i = 0; i < State.Home.Players.Length; i++) all[i] = State.Home.Players[i];
            for (int i = 0; i < State.Away.Players.Length; i++) all[State.Home.Players.Length + i] = State.Away.Players[i];

            // The player closest to the ball is the one contesting it, so he gives ground last.
            int nearest = 0;
            float nearestD2 = float.MaxValue;
            for (int i = 0; i < all.Length; i++)
            {
                float bx = all[i].Position.X - State.Ball.Position.X;
                float bz = all[i].Position.Z - State.Ball.Position.Z;
                float d2b = bx * bx + bz * bz;
                if (d2b < nearestD2) { nearestD2 = d2b; nearest = i; }
            }

            for (int a = 0; a < all.Length; a++)
            {
                for (int b = a + 1; b < all.Length; b++)
                {
                    PlayerState pa = all[a], pb = all[b];
                    float dx = pb.Position.X - pa.Position.X;
                    float dz = pb.Position.Z - pa.Position.Z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 >= MinGap * MinGap) continue;

                    float d = MathF.Sqrt(d2);
                    if (d < 1e-4f) { dx = 0.02f; dz = 0.01f; d = MathF.Sqrt(dx * dx + dz * dz); }
                    float overlap = MinGap - d;
                    float nx = dx / d, nz = dz / d;

                    bool aBall = a == nearest;
                    bool bBall = b == nearest;
                    float aShare = bBall ? 0.75f : (aBall ? 0.25f : 0.5f);
                    float bShare = 1f - aShare;

                    pa.Position = new Vec3(pa.Position.X - nx * overlap * aShare, pa.Position.Y, pa.Position.Z - nz * overlap * aShare);
                    pb.Position = new Vec3(pb.Position.X + nx * overlap * bShare, pb.Position.Y, pb.Position.Z + nz * overlap * bShare);
                }
            }

            for (int i = 0; i < all.Length; i++)
            {
                Vec3 p = all[i].Position;
                float x = MathF.Max(-Formations.PitchHalfLength + 1.5f, MathF.Min(Formations.PitchHalfLength - 1.5f, p.X));
                float z = MathF.Max(-Formations.PitchHalfWidth + 1.5f, MathF.Min(Formations.PitchHalfWidth - 1.5f, p.Z));
                if (x != p.X || z != p.Z) all[i].Position = new Vec3(x, p.Y, z);
            }
        }

        private void MoveTeam(TeamState team)
        {
            for (int i = 0; i < team.Players.Length; i++)
            {
                PlayerState p = team.Players[i];

                Vec3 delta = p.IntentTarget - p.Position;
                delta.Y = 0f;
                float distance = delta.Length;

                float baseSpeed;
                float staminaDrain;
                switch (p.Action)
                {
                    case PlayerAction.Run:
                    case PlayerAction.Press:
                    case PlayerAction.ChaseBall:
                        baseSpeed = 7.4f;
                        staminaDrain = 0.00006f;
                        break;
                    case PlayerAction.Dribble:
                        baseSpeed = 6.2f;
                        staminaDrain = 0.00006f;
                        break;
                    case PlayerAction.Support:
                        baseSpeed = 5.2f;
                        staminaDrain = 0.00003f;
                        break;
                    default:
                        baseSpeed = 4.4f;
                        staminaDrain = 0.000015f;
                        break;
                }

                float speed = baseSpeed * (0.6f + 0.4f * (p.Attributes.Pace / 100f)) * (0.75f + 0.25f * p.Stamina01);

                if (distance > 0.08f)
                {
                    Vec3 dir = delta.Normalized;
                    float step = MathF.Min(distance, speed * Dt);
                    p.Position = p.Position + dir * step;
                    p.Velocity = dir * (step / Dt);
                    p.Facing = MathF.Atan2(dir.Z, dir.X);
                }
                else
                {
                    p.Velocity = Vec3.Zero;
                }

                p.Stamina01 = MathF.Max(0f, p.Stamina01 - staminaDrain);
            }
        }

        // ---------------------------------------------------------------- ball

        private void UpdateBall()
        {
            if (State.PossessionPlayerId >= 0)
            {
                PlayerState owner = FindPlayer(State.PossessionPlayerId);
                if (owner == null)
                {
                    State.PossessionPlayerId = -1;
                    return;
                }

                BallState carried = State.Ball;
                carried.Position = new Vec3(
                    owner.Position.X + MathF.Cos(owner.Facing) * 0.45f,
                    Formations.BallRadius,
                    owner.Position.Z + MathF.Sin(owner.Facing) * 0.45f);
                carried.Velocity = owner.Velocity;
                State.Ball = carried;
                return;
            }

            BallState b = State.Ball;

            // Side spin bends the flight: the ball accelerates perpendicular to its own horizontal path.
            Vec3 horizontal = new Vec3(b.Velocity.X, 0f, b.Velocity.Z);
            float horizontalSpeed = horizontal.Length;
            if (horizontalSpeed > 0.5f && MathF.Abs(b.Spin) > 0.05f)
            {
                Vec3 perpendicular = new Vec3(-b.Velocity.Z, 0f, b.Velocity.X).Normalized;
                float bend = 0.012f * b.Spin * MathF.Min(horizontalSpeed, 30f);
                b.Velocity = b.Velocity + perpendicular * (bend * Dt);
            }
            b.Spin *= 0.995f;

            b.Velocity.Y -= 9.81f * Dt;
            b.Velocity = b.Velocity * 0.999f;
            b.Position = b.Position + b.Velocity * Dt;

            if (b.Position.Y < Formations.BallRadius)
            {
                b.Position.Y = Formations.BallRadius;
                b.Velocity.Y = -b.Velocity.Y * 0.55f;
                if (MathF.Abs(b.Velocity.Y) < 0.35f) b.Velocity.Y = 0f;
                b.Velocity.X *= 0.99f;
                b.Velocity.Z *= 0.99f;
            }

            State.Ball = b;
        }

        private bool WasOffsideAtPass(int playerId)
        {
            for (int i = 0; i < State.OffsideAtPass.Length; i++)
                if (State.OffsideAtPass[i] == playerId) return true;
            return false;
        }

        private void ClearOffsideFlags()
        {
            for (int i = 0; i < State.OffsideAtPass.Length; i++) State.OffsideAtPass[i] = -1;
        }

        private static Vec3 ClampInsidePitch(Vec3 p)
        {
            return new Vec3(
                MathF.Max(-Formations.PitchHalfLength + 2f, MathF.Min(Formations.PitchHalfLength - 2f, p.X)),
                Formations.BallRadius,
                MathF.Max(-Formations.PitchHalfWidth + 2f, MathF.Min(Formations.PitchHalfWidth - 2f, p.Z)));
        }

        private PlayerState BestPenaltyTaker(TeamSide side)
        {
            TeamState team = side == TeamSide.Home ? State.Home : State.Away;
            PlayerState best = team.Players[1];
            for (int i = 1; i < team.Players.Length; i++)
                if (team.Players[i].Attributes.Shooting > best.Attributes.Shooting) best = team.Players[i];
            return best;
        }

        /// <summary>Resolves a penalty once the taker has had two seconds to place the ball.</summary>
        private void ResolvePenalty()
        {
            if (State.Phase != MatchPhase.Penalty || State.PhaseTicks < 120) return;

            TeamSide takerSide = State.PossessionSide;
            TeamSide keeperSide = takerSide == TeamSide.Home ? TeamSide.Away : TeamSide.Home;
            bool scored = State.Rng.NextFloat() < 0.76f;   // a real penalty is converted about three times in four

            PlayerState taker = BestPenaltyTaker(takerSide);
            if (scored)
            {
                if (takerSide == TeamSide.Home) State.Home.Score++; else State.Away.Score++;
                MatchEvent goal = new MatchEvent();
                goal.Tick = State.Tick;
                goal.ClockSeconds = State.ClockSeconds;
                goal.Type = MatchEventType.Goal;
                goal.Side = takerSide;
                goal.PlayerId = taker.Id;
                goal.Position = new Vec3(takerSide == TeamSide.Home ? Formations.PitchHalfLength : -Formations.PitchHalfLength, 0.5f, 0f);
                State.Events.Add(goal);
                State.Phase = MatchPhase.KickOff;
                State.PhaseTicks = 0;
                ResetToKickOff(keeperSide);
            }
            else
            {
                State.ShotSeq++;   // a penalty is a shot: it owns its own save
                DbPenalty++;
                LogSave((keeperSide == TeamSide.Home ? State.Home : State.Away).Players[0], State.Ball.Position);
                PlayerState keeper = (keeperSide == TeamSide.Home ? State.Home : State.Away).Players[0];
                State.PossessionPlayerId = keeper.Id;
                State.PossessionSide = keeperSide;
                State.PossessionTicks = 1;
                State.Phase = MatchPhase.InPlay;
                State.PhaseTicks = 0;
            }
        }

        private void MeasureShots(int from)
        {
            for (int i = from; i < State.Events.Count; i++)
            {
                MatchEvent e = State.Events[i];
                if (e.Type != MatchEventType.Shot) continue;
                float forward = e.Side == TeamSide.Home ? 1f : -1f;
                Vec3 goal = new Vec3(forward * Formations.PitchHalfLength, 0f, 0f);
                TeamState defending = e.Side == TeamSide.Home ? State.Away : State.Home;
                Vec3 keeper = defending.Players[0].Position;
                float dGoal = Vec3.Distance(e.Position, goal);
                float dKeeper = Math.Max(0.5f, Vec3.Distance(e.Position, keeper));
                double goalHalf = Math.Atan(Formations.GoalHalfWidth / Math.Max(1f, dGoal)) * 180.0 / Math.PI;
                double keeperHalf = Math.Atan(2.0 / dKeeper) * 180.0 / Math.PI;
                DbGoalHalfAngleSum += goalHalf;
                DbKeeperHalfAngleSum += keeperHalf;
                if (keeperHalf >= goalHalf) DbShotsKeeperCoversAll++;
                // On target is a fact about the shot itself, not about what happened next: extrapolate the
                // ball to the goal plane and ask whether it crosses inside the posts and under the bar.
                float vx = State.Ball.Velocity.X;
                if (MathF.Abs(vx) > 0.5f)
                {
                    float t = (goal.X - State.Ball.Position.X) / vx;
                    if (t > 0f && t < 3f)
                    {
                        float zc = State.Ball.Position.Z + State.Ball.Velocity.Z * t;
                        float yc = State.Ball.Position.Y + State.Ball.Velocity.Y * t - 0.5f * 9.81f * t * t;
                        if (MathF.Abs(zc) < Formations.GoalHalfWidth && yc > 0f && yc < Formations.GoalHeight) DbShotsOnTarget++;
                    }
                }

                int b = dGoal < 6f ? 0 : dGoal < 9f ? 1 : dGoal < 12f ? 2 : dGoal < 16f ? 3 : dGoal < 20f ? 4 : dGoal < 25f ? 5 : 6;
                DbShotDist[b]++;
            }
        }

        private void ResolveControl()
        {
            if (State.PossessionPlayerId >= 0) return;

            if (State.PassTargetPlayerId >= 0)
            {
                // Does a defender get close enough to the pass to have a chance at it at all? That is the
                // difference between a defender who tries and misses, and one who never tries.
                PlayerState passerNow = FindPlayer(State.PassFromPlayerId);
                if (passerNow != null)
                {
                    TeamState defendingNow = passerNow.Side == TeamSide.Home ? State.Away : State.Home;
                    float closest = float.MaxValue;
                    for (int i = 0; i < defendingNow.Players.Length; i++)
                    {
                        float d = Vec3.Distance(defendingNow.Players[i].Position, State.Ball.Position);
                        if (d < closest) closest = d;
                    }
                    if (closest < 1.5f) DbPassCutAttempts++;
                }
            }

            float speed = State.Ball.Velocity.Length;
            if (speed > 16f) return;

            PlayerState best = null;
            float bestDistance = float.MaxValue;

            TeamSide passingSide = State.PassFromPlayerId >= 0 && FindPlayer(State.PassFromPlayerId) != null
                ? FindPlayer(State.PassFromPlayerId).Side
                : State.Ball.LastTouch;

            for (int side = 0; side < 2; side++)
            {
                TeamState team = side == 0 ? State.Home : State.Away;
                // The intended receiver knows where the ball is going; a defender has to react to it.
                bool defendingPass = State.PassTargetPlayerId >= 0 && team.Side != passingSide;
                float radius = TeamBrain.ControlRadius;
                if (State.PassTargetPlayerId >= 0)
                {
                    for (int k = 0; k < team.Players.Length; k++)
                    {
                        if (team.Players[k].Id == State.PassTargetPlayerId) { radius += 0.6f; break; }
                    }
                }
                if (defendingPass) radius -= 0.2f;

                for (int i = 0; i < team.Players.Length; i++)
                {
                    PlayerState p = team.Players[i];
                    float d = Vec3.Distance(p.Position, State.Ball.Position);
                    if (d < radius && d < bestDistance)
                    {
                        bestDistance = d;
                        best = p;
                    }
                }
            }

            if (best == null) return;

            bool wasPass = State.PassTargetPlayerId >= 0;
            int intended = State.PassTargetPlayerId;

            if (wasPass && best.Id == intended)
            {
                float pressure = NearestOpponentDistanceTo(best);
                float control = 0.35f + 0.65f * (best.Attributes.Passing / 100f);
                float failChance = 0.05f * (1f - control)
                    + (pressure < 2f ? 0.75f * (1f - control) : (pressure < 4f ? 0.35f * (1f - control) : (pressure < 6f ? 0.12f * (1f - control) : 0f)));
                if (State.Rng.NextFloat() < failChance)
                {
                    BallState loose = State.Ball;
                    loose.Velocity = new Vec3(State.Rng.Range(-4f, 4f), 1.5f, State.Rng.Range(-4f, 4f));
                    State.Ball = loose;
                    State.PassTargetPlayerId = -1;
                    State.PassFromPlayerId = -1;
                    State.PassTicks = 0;
                    return;
                }
            }

            // Offside: the intended receiver was beyond the second-last defender when the ball was played.
            // Any attacker who was beyond the line when the ball was played is offside if he becomes
            // involved, not only the man the pass was aimed at.
            if (wasPass && best.Side == passingSide && WasOffsideAtPass(best.Id) && !State.PassIsExemptFromOffside)
            {
                TeamSide other = best.Side == TeamSide.Home ? TeamSide.Away : TeamSide.Home;
                float gap = 0f;
                for (int k = 0; k < State.OffsideAtPass.Length; k++)
                    if (State.OffsideAtPass[k] == best.Id) gap = State.OffsideGapAtPass[k];
                MatchEvent off = new MatchEvent();
                off.Tick = State.Tick;
                off.ClockSeconds = State.ClockSeconds;
                off.Type = MatchEventType.Offside;
                off.Side = best.Side;
                off.PlayerId = best.Id;
                off.Position = best.Position;
                off.Aux = gap;   // metres beyond the second-last defender at the moment the ball was played
                State.Events.Add(off);
                State.PossessionPlayerId = -1;
                State.PossessionSide = other;
                State.PossessionTicks = 0;
                State.PassTargetPlayerId = -1;
                State.PassFromPlayerId = -1;
                State.PassTicks = 0;

                // Free kick to the defending side at the spot of the offence.
                PlayerState taker = NearestPlayerTo(best.Position, other);
                PlaceBallForRestart(taker, ClampInsidePitch(best.Position), MatchPhase.FreeKick);
                ClearOffsideFlags();
                return;
            }

            State.PossessionPlayerId = best.Id;
            State.PossessionSide = best.Side;
            State.PossessionTicks = 1;

            if (wasPass)
            {
                // A pass is complete when a team-mate receives it, intercepted when an opponent does.
                if (best.Side == passingSide) Log(MatchEventType.PassComplete, best.Id, best.Position);
                else { DbPassCutWins++; Log(MatchEventType.Interception, best.Id, best.Position); }
            }

            State.PassTargetPlayerId = -1;
            State.PassFromPlayerId = -1;
            State.PassTicks = 0;

            BallState b = State.Ball;
            b.Velocity = Vec3.Zero;
            State.Ball = b;
        }

        private void ResolveTackles()
        {
            if (State.PossessionPlayerId < 0) return;

            PlayerState owner = FindPlayer(State.PossessionPlayerId);
            if (owner == null) return;

            TeamState defending = owner.Side == TeamSide.Home ? State.Away : State.Home;

            for (int i = 0; i < defending.Players.Length; i++)
            {
                PlayerState d = defending.Players[i];
                if (d.Role == PlayerRole.Goalkeeper) continue;
                float gap = Vec3.Distance(d.Position, owner.Position);

                // Tactical foul: stop the break in the first second after losing the ball.
                if (State.PossessionTicks < 45 && gap < 3.2f)
                {
                    float carrierRun = owner.Velocity.Length;
                    if (carrierRun > 3f && State.Rng.NextFloat() < 0.00040f)
                    {
                        Log(MatchEventType.Foul, d.Id, d.Position);
                        if (State.Rng.NextFloat() < 0.19f) Log(MatchEventType.Card, d.Id, d.Position);
                        return;
                    }
                }

                if (gap > 1.25f) continue;

                float steal = 0.0003f * (0.5f + d.Attributes.Tackling / 100f);
                if (State.Rng.NextFloat() < steal)
                {
                    State.PossessionPlayerId = d.Id;
                    State.PossessionSide = d.Side;
                    State.PossessionTicks = 1;
                    Log(MatchEventType.Tackle, d.Id, d.Position);
                    return;
                }

                // A defender arriving at pace mistimes more tackles than one who is set.
                float closing = Vec3.Dot(d.Velocity - owner.Velocity, (owner.Position - d.Position).Normalized);
                float rush = 1f + MathF.Min(MathF.Max(closing, 0f), 8f) * 0.12f;

                float foul = 0.000155f * (1.2f - d.Attributes.Tackling / 100f) * rush;
                // Defenders are careful in their own box: a foul there is a penalty, so they hold back.
                float ownGoalXf = d.Side == TeamSide.Home ? -Formations.PitchHalfLength : Formations.PitchHalfLength;
                if (MathF.Abs(owner.Position.X - ownGoalXf) < 16.5f && MathF.Abs(owner.Position.Z) < 20.16f) foul *= 0.22f;
                if (State.Rng.NextFloat() < foul)
                {
                    Log(MatchEventType.Foul, d.Id, d.Position);
                    // A foul stops play. Inside the offender's own box it is a penalty, otherwise a free kick.
                    {
                        float ownGoalX = d.Side == TeamSide.Home ? -Formations.PitchHalfLength : Formations.PitchHalfLength;
                        bool inOwnBox = MathF.Abs(owner.Position.X - ownGoalX) < 16.5f && MathF.Abs(owner.Position.Z) < 20.16f;
                        if (inOwnBox)
                        {
                            PlayerState taker = BestPenaltyTaker(owner.Side);
                            float spotX = d.Side == TeamSide.Home ? Formations.PitchHalfLength - 11f : -Formations.PitchHalfLength + 11f;
                            PlaceBallForRestart(taker, new Vec3(spotX, Formations.BallRadius, 0f), MatchPhase.Penalty);
                        }
                        else
                        {
                            PlayerState taker = NearestPlayerTo(owner.Position, owner.Side);
                            PlaceBallForRestart(taker, ClampInsidePitch(owner.Position), MatchPhase.FreeKick);
                        }
                    }
                    // A foul in your own third with the ball moving at goal is the booking referees give.
                    float card = 0.085f;
                    if (d.Position.X * (d.Side == TeamSide.Home ? 1f : -1f) < -Formations.PitchHalfLength / 3f) card += 0.10f;
                    if (State.Rng.NextFloat() < card) Log(MatchEventType.Card, d.Id, d.Position);
                    return;
                }
            }
        }

        private void ResolveGoalkeeper()
        {
            for (int side = 0; side < 2; side++)
            {
                TeamState team = side == 0 ? State.Home : State.Away;
                PlayerState keeper = team.Players[0];
                float forward = team.Side == TeamSide.Home ? 1f : -1f;

                if (State.PossessionPlayerId == keeper.Id) continue;

                float distance = Vec3.Distance(keeper.Position, State.Ball.Position);
                float towardsOwnGoal = State.Ball.Velocity.X * forward;
                float goalLineX = -forward * Formations.PitchHalfLength;
                // The goal area is 5.5 m deep and 18.32 m wide (9.16 m either side), not 5.5 m either side.
                bool insideSixYard = MathF.Abs(State.Ball.Position.X - goalLineX) < 5.5f && MathF.Abs(State.Ball.Position.Z) < 9.16f;

                if (State.PossessionPlayerId >= 0)
                {
                    // Smother a ball being carried into the six-yard box by an opponent.
                    PlayerState carrier = FindPlayer(State.PossessionPlayerId);
                    // The carrier has to be an opponent. Without this the keeper kept snatching the ball
                    // off his own defenders in the six-yard box: 77 claims a match.
                    if (carrier != null && carrier.Side != keeper.Side && insideSixYard && distance < 2.2f)
                    {
                        State.PossessionPlayerId = keeper.Id;
                        State.PossessionSide = keeper.Side;
                        State.PossessionTicks = 1;
                        State.PassTargetPlayerId = -1;
                        DbSmother++;   // a claim, not a save: no shot was involved
                    }
                    continue;
                }

                if (_parryGuardTicks > 0) continue;
                bool shotAtHim = towardsOwnGoal < -3f;
                bool stillBall = State.Ball.Velocity.Length < 2f;
                // A keeper covers his body plus a dive, not a 4.4 m sphere: anything wider than this is a goal.
                // A keeper covers his body plus a dive. Reach is what decides how many on-target shots he
                // stops, so it is a mechanic, not a tuning knob: 2.4 m is body plus a full stretch.
                if (distance < 2.6f && (shotAtHim || (stillBall && distance < 1.3f)))
                {
                    bool realSave = State.Ball.Velocity.Length > 8f;
                    if (realSave && State.Rng.NextFloat() < 0.25f)
                    {
                        // Parried back into play rather than caught: a rebound is a real chance.
                        BallState parry = State.Ball;
                        float parrySide = State.Rng.NextFloat() < 0.5f ? -1f : 1f;
                        parry.Velocity = new Vec3(forward * 6f, 3.5f, parrySide * 7f);
                        parry.LastTouch = keeper.Side;
                        State.Ball = parry;
                        State.PossessionPlayerId = -1;
                        State.PossessionTicks = 0;
                        DbParry++;
                        LogSave(keeper, keeper.Position);
                        _parryGuardTicks = 24;
                        continue;
                    }

                    State.PossessionPlayerId = keeper.Id;
                    State.PossessionSide = keeper.Side;
                    State.PossessionTicks = 1;
                    State.PassTargetPlayerId = -1;
                    if (realSave) { DbCatch++; LogSave(keeper, keeper.Position); }
                }
            }
        }

        /// <summary>
        /// One save per shot. The keeper's reach is a volume, so he touches the same ball on many
        /// consecutive ticks; counting each touch reported hundreds of saves in one match.
        /// </summary>
        /// <summary>Was this ball on its way into the goal? Only then is stopping it a save.</summary>
        private bool BallIsGoalBound()
        {
            float vx = State.Ball.Velocity.X;
            if (MathF.Abs(vx) < 0.5f) return false;
            TeamSide side = vx > 0f ? TeamSide.Home : TeamSide.Away;   // which way it is travelling
            float goalX = side == TeamSide.Home ? Formations.PitchHalfLength : -Formations.PitchHalfLength;
            float t = (goalX - State.Ball.Position.X) / vx;
            if (t <= 0f || t > 3f) return false;
            float zc = State.Ball.Position.Z + State.Ball.Velocity.Z * t;
            float yc = State.Ball.Position.Y + State.Ball.Velocity.Y * t - 0.5f * 9.81f * t * t;
            return MathF.Abs(zc) < Formations.GoalHalfWidth && yc > 0f && yc < Formations.GoalHeight;
        }

        private void LogSave(PlayerState keeper, Vec3 at)
        {
            if (!BallIsGoalBound()) return;   // catching a ball that was going wide is not a save
            if (State.LastSavedShotSeq == State.ShotSeq) return;
            State.LastSavedShotSeq = State.ShotSeq;
            float gap = MathF.Abs(State.Ball.Position.Z - keeper.Position.Z);
            DbSaveGap[gap < 0.5f ? 0 : gap < 1f ? 1 : gap < 1.5f ? 2 : gap < 2f ? 3 : gap < 3f ? 4 : 5]++;
            Log(MatchEventType.Save, keeper.Id, at);
        }

        private void ResolveGoalAndOut()
        {
            Vec3 p = State.Ball.Position;

            if (MathF.Abs(p.X) > Formations.PitchHalfLength)
            {
                bool insideGoal = MathF.Abs(p.Z) < Formations.GoalHalfWidth && p.Y < Formations.GoalHeight;

                // The frame is real: a ball that hits the post or the bar comes back into play.
                float postGap = MathF.Abs(MathF.Abs(p.Z) - Formations.GoalHalfWidth);
                float barGap = MathF.Abs(p.Y - Formations.GoalHeight);
                bool offPost = postGap < 0.14f && p.Y < Formations.GoalHeight + 0.14f;
                bool offBar = barGap < 0.14f && MathF.Abs(p.Z) < Formations.GoalHalfWidth;
                if (offPost || offBar)
                {
                    BallState reb = State.Ball;
                    reb.Position = new Vec3(p.X - MathF.Sign(p.X) * 0.25f, MathF.Max(reb.Position.Y, Formations.BallRadius), p.Z);
                    reb.Velocity = new Vec3(-reb.Velocity.X * 0.55f, MathF.Abs(reb.Velocity.Y) * 0.35f, reb.Velocity.Z * 0.75f);
                    reb.Spin = -reb.Spin * 0.5f;
                    State.Ball = reb;
                    Log(MatchEventType.Woodwork, -1, reb.Position);
                    return;
                }

                if (insideGoal)
                {
                    TeamSide scoring = p.X > 0f ? TeamSide.Home : TeamSide.Away;
                    if (scoring == TeamSide.Home) State.Home.Score++;
                    else State.Away.Score++;
                    TeamState conceding = scoring == TeamSide.Home ? State.Away : State.Home;
                    MatchEvent goal = new MatchEvent();
                    goal.Tick = State.Tick;
                    goal.ClockSeconds = State.ClockSeconds;
                    goal.Type = MatchEventType.Goal;
                    goal.Side = scoring;
                    goal.PlayerId = -1;
                    goal.Position = p;
                    goal.Aux = Vec3.Distance(conceding.Players[0].Position, p);
                    State.Events.Add(goal);
                    ResetToKickOff(scoring == TeamSide.Home ? TeamSide.Away : TeamSide.Home);
                    return;
                }

                if (State.PassTargetPlayerId >= 0)
                {
                    Log(MatchEventType.PassOut, State.PassFromPlayerId, p);
                    State.PassTargetPlayerId = -1;
                    State.PassFromPlayerId = -1;
                    State.PassTicks = 0;
                }
                Log(MatchEventType.BallOut, State.Ball.LastTouch, -1, p);

                // Goal kick or corner: the defending keeper restarts, the attacker gets the corner.
                // Home attacks +x, so the team defending the +x goal is the away side.
                TeamSide defending = p.X > 0f ? TeamSide.Away : TeamSide.Home;
                if (State.Ball.LastTouch == defending)
                {
                    PlayerState taker = NearestPlayerTo(new Vec3(MathF.Sign(p.X) * (Formations.PitchHalfLength - 1f), 0f, MathF.Sign(p.Z) * (Formations.PitchHalfWidth - 1f)), defending == TeamSide.Home ? TeamSide.Away : TeamSide.Home);
                    PlaceBallForRestart(taker, new Vec3(MathF.Sign(p.X) * (Formations.PitchHalfLength - 1f), Formations.BallRadius, MathF.Sign(p.Z) * (Formations.PitchHalfWidth - 1f)), MatchPhase.Corner);
                }
                else
                {
                    PlayerState keeper = (defending == TeamSide.Home ? State.Home : State.Away).Players[0];
                    PlaceBallForRestart(keeper, new Vec3(MathF.Sign(p.X) * (Formations.PitchHalfLength - 5f), Formations.BallRadius, 0f), MatchPhase.GoalKick);
                }
                return;
            }

            if (MathF.Abs(p.Z) > Formations.PitchHalfWidth)
            {
                if (State.PassTargetPlayerId >= 0)
                {
                    Log(MatchEventType.PassOut, State.PassFromPlayerId, p);
                    State.PassTargetPlayerId = -1;
                    State.PassFromPlayerId = -1;
                    State.PassTicks = 0;
                }
                Log(MatchEventType.BallOut, State.Ball.LastTouch, -1, p);
                TeamSide other = State.Ball.LastTouch == TeamSide.Home ? TeamSide.Away : TeamSide.Home;
                Vec3 spot = new Vec3(MathF.Max(-Formations.PitchHalfLength + 1f, MathF.Min(Formations.PitchHalfLength - 1f, p.X)), Formations.BallRadius, MathF.Sign(p.Z) * (Formations.PitchHalfWidth - 1f));
                PlaceBallForRestart(NearestPlayerTo(spot, other), spot, MatchPhase.ThrowIn);
            }
        }

        private void PlaceBallForRestart(PlayerState taker, Vec3 spot, MatchPhase phase = MatchPhase.InPlay)
        {
            State.Phase = phase;
            State.PhaseTicks = 0;
            State.RestartSpot = spot;
            BallState b = State.Ball;
            b.Position = spot;
            b.Velocity = Vec3.Zero;
            b.Spin = 0f;
            State.Ball = b;

            if (taker == null) return;

            taker.Position = new Vec3(spot.X, 0f, spot.Z - MathF.Sign(spot.Z) * 0.6f);
            State.PossessionPlayerId = taker.Id;
            State.PossessionSide = taker.Side;
            State.PossessionTicks = 1;
            State.PassTargetPlayerId = -1;
            State.PassFromPlayerId = -1;
            State.PassTicks = 0;
        }

        private PlayerState NearestPlayerTo(Vec3 point, TeamSide side)
        {
            TeamState team = side == TeamSide.Home ? State.Home : State.Away;
            PlayerState best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < team.Players.Length; i++)
            {
                if (team.Players[i].Role == PlayerRole.Goalkeeper) continue;
                float d = Vec3.Distance(team.Players[i].Position, point);
                if (d < bestDistance) { bestDistance = d; best = team.Players[i]; }
            }
            return best;
        }

        private void ResetToKickOff(TeamSide kickOffSide)
        {
            if (State.PassTargetPlayerId >= 0)
            {
                Log(MatchEventType.PassOut, State.PassFromPlayerId, State.Ball.Position);
            }

            BallState b = State.Ball;
            b.Position = new Vec3(0f, Formations.BallRadius, 0f);
            b.Velocity = Vec3.Zero;
            b.Spin = 0f;
            State.Ball = b;

            ResetTeamPositions(State.Home);
            ResetTeamPositions(State.Away);

            // Law: the kicking side starts with the ball, and the other side must be outside the circle.
            // Without this both teams sprint for a loose ball and the side processed first wins every time.
            TeamState kicking = kickOffSide == TeamSide.Home ? State.Home : State.Away;
            TeamState waiting = kickOffSide == TeamSide.Home ? State.Away : State.Home;

            int taker = 0;
            float bestGap = float.MaxValue;
            for (int i = 1; i < kicking.Players.Length; i++)
            {
                float gap = Vec3.Distance(kicking.Players[i].Position, new Vec3(0f, 0f, 0f));
                if (gap < bestGap) { bestGap = gap; taker = i; }
            }
            kicking.Players[taker].Position = new Vec3(kickOffSide == TeamSide.Home ? -0.6f : 0.6f, 0f, 0f);

            for (int i = 0; i < waiting.Players.Length; i++)
            {
                Vec3 pos = waiting.Players[i].Position;
                float gap = MathF.Sqrt(pos.X * pos.X + pos.Z * pos.Z);
                if (gap < 9.15f && gap > 0.01f)
                {
                    float scale = 9.15f / gap;
                    waiting.Players[i].Position = new Vec3(pos.X * scale, 0f, pos.Z * scale);
                    waiting.Players[i].IntentTarget = waiting.Players[i].Position;
                }
            }

            State.PossessionPlayerId = kicking.Players[taker].Id;
            State.PossessionSide = kickOffSide;
            State.PossessionTicks = 1;
            // Real teams drop into shape at a restart instead of pressing it like open play.
            State.RestartTicks = 180;
            State.PassTargetPlayerId = -1;
            State.PassFromPlayerId = -1;
            State.PassTicks = 0;

            Log(MatchEventType.KickOff, kickOffSide, -1, State.Ball.Position);
        }

        private static void ResetTeamPositions(TeamState team)
        {
            for (int i = 0; i < team.Players.Length; i++)
            {
                team.Players[i].Position = team.FormationSlots[i];
                team.Players[i].Velocity = Vec3.Zero;
                team.Players[i].IntentTarget = team.FormationSlots[i];
                team.Players[i].DecisionCooldown = 0;
            }
        }

        private float NearestOpponentDistanceTo(PlayerState p)
        {
            TeamState opponents = p.Side == TeamSide.Home ? State.Away : State.Home;
            float best = float.MaxValue;
            for (int i = 0; i < opponents.Players.Length; i++)
            {
                float d = Vec3.Distance(opponents.Players[i].Position, p.Position);
                if (d < best) best = d;
            }
            return best;
        }

        private PlayerState FindPlayer(int id)
        {
            if (id < 0) return null;
            for (int i = 0; i < State.Home.Players.Length; i++)
            {
                if (State.Home.Players[i].Id == id) return State.Home.Players[i];
            }
            for (int i = 0; i < State.Away.Players.Length; i++)
            {
                if (State.Away.Players[i].Id == id) return State.Away.Players[i];
            }
            return null;
        }

        private void Log(MatchEventType type, int playerId, Vec3 position)
        {
            PlayerState p = FindPlayer(playerId);
            Log(type, p != null ? p.Side : TeamSide.Home, playerId, position);
        }

        private void Log(MatchEventType type, TeamSide side, int playerId, Vec3 position)
        {
            MatchEvent e = new MatchEvent();
            e.Tick = State.Tick;
            e.ClockSeconds = State.ClockSeconds;
            e.Type = type;
            e.Side = side;
            e.PlayerId = playerId;
            e.Position = position;
            State.Events.Add(e);
        }
    }
}
