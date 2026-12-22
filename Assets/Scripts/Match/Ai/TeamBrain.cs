using System;

namespace Football.Match.Core
{
    /// <summary>
    /// One brain per team. Every player makes a decision every few ticks from what he can see:
    /// where the ball is, where his team-mates are, where the opponents are, and what the coach asked for.
    /// Nothing here is cosmetic: each action changes a position on the pitch that the simulation then moves.
    /// </summary>
    public sealed class TeamBrain
    {
        public const float ControlRadius = 1.1f;

        private const int DecisionInterval = 6;   // 10 decisions per second at 60 Hz
        private const float PitchLength = 105f;

        private readonly MatchState _state;
        private readonly TeamState _team;
        private readonly TeamState _opponents;

        // The stream lives in MatchState, so cloning a match continues the same stream instead of
        // restarting it. A struct copy held here would silently diverge on every clone.
        private readonly bool _isHome;

        private ref Rng RngStream
        {
            get
            {
                if (_isHome) return ref _state.BrainRngHome;
                return ref _state.BrainRngAway;
            }
        }

        public TeamBrain(MatchState state, TeamState team, bool isHome)
        {
            _isHome = isHome;
            _state = state;
            _team = team;
            _opponents = team.Side == TeamSide.Home ? state.Away : state.Home;
        }

        private float Forward { get { return _team.Side == TeamSide.Home ? 1f : -1f; } }

        private Vec3 OpponentGoal { get { return new Vec3(Forward * Formations.PitchHalfLength, 0f, 0f); } }

        private Vec3 OwnGoal { get { return new Vec3(-Forward * Formations.PitchHalfLength, 0f, 0f); } }

        public void Update()
        {
            bool inPossession = _state.PossessionPlayerId >= 0 && _state.PossessionSide == _team.Side;

            for (int i = 0; i < _team.Players.Length; i++)
            {
                PlayerState p = _team.Players[i];
                if (p.PassCooldown > 0) p.PassCooldown--;
                if (p.DecisionCooldown > 0)
                {
                    p.DecisionCooldown--;
                    continue;
                }

                Decide(p, inPossession);
                p.DecisionCooldown = DecisionInterval + (i % 3);
            }
        }

        private void Decide(PlayerState p, bool inPossession)
        {
            if (p.Id == _state.PossessionPlayerId)
            {
                DecideOnBall(p);
                return;
            }

            if (p.Role == PlayerRole.Goalkeeper)
            {
                DecideGoalkeeper(p, inPossession);
                return;
            }

            // A pass is on its way to me: go and meet it instead of holding shape. Without this the
            // intended receiver stands still and the pass dies short of him.
            if (_state.PassTargetPlayerId == p.Id)
            {
                Vec3 toBall = (_state.Ball.Position - p.Position);
                if (toBall.Length > 0.1f)
                {
                    p.IntentTarget = _state.Ball.Position + toBall.Normalized * 0.6f;
                    p.Action = PlayerAction.ChaseBall;
                    return;
                }
            }

            if (inPossession)
            {
                // Stay onside: an attacker who is clearly beyond the last defender drops back to the line.
                if (p.Role != PlayerRole.Goalkeeper)
                {
                    float secondLast = SecondLastDefenderX();
                    float own = p.Position.X * Forward;
                    if (own > secondLast + 2.5f && own > _state.Ball.Position.X * Forward)
                    {
                        float targetX = (secondLast - 0.8f) * Forward;
                        p.IntentTarget = new Vec3(targetX, 0f, p.Position.Z);
                        p.Action = PlayerAction.HoldShape;
                        return;
                    }
                }
                DecideAttackingOffBall(p);
            }
            else DecideDefending(p);
        }

        // ---------------------------------------------------------------- on the ball

        private void DecideOnBall(PlayerState p)
        {
            Vec3 goal = OpponentGoal;
            float distanceToGoal = Vec3.Distance(p.Position, goal);
            float nearestOpponent = NearestOpponentDistance(p.Position);

            float angle = MathF.Abs(MathF.Atan2(goal.Z - p.Position.Z, (goal.X - p.Position.X) * Forward));
            int shotCooldown = _team.Side == TeamSide.Home ? _state.ShotCooldownHome : _state.ShotCooldownAway;
            // Mentality is what decides how far out and how often a player pulls the trigger.
            float shootRange = 12f + 20f * _team.Tactic.Mentality;   // 22 m at neutral: long shots are part of the game
            bool shootingChance = distanceToGoal < shootRange && angle < 0.62f && shotCooldown <= 0;
            if (shootingChance)
            {
                float shootProbability = (0.5f + 0.9f * _team.Tactic.Mentality) * (0.004f + 0.016f * (p.Attributes.Shooting / 100f));
                if (RngStream.NextFloat() < shootProbability) { Shoot(p, goal); return; }
            }

            if (p.PassCooldown > 0) { Dribble(p, goal); return; }

            bool underPressure = nearestOpponent < 2.2f;
            // Tempo is how quickly the ball is released: a patient side keeps it, a direct side moves it on.
            bool settled = _state.PossessionTicks > (520 - 320 * _team.Tactic.Tempo);
            if (underPressure || settled)
            {
                PassOption best = FindBestPass(p);
                float threshold = underPressure ? 0.85f : 1.10f;
                if (best.Valid && best.Score > threshold) { Pass(p, best.Target, best.Distance); return; }
            }

            // Nothing on: carry it forward, or clear it if we are trapped in our own third.
            bool inOwnBox = p.Position.X * Forward < -(Formations.PitchHalfLength - 16.5f) && MathF.Abs(p.Position.Z) < 20f;
            if (inOwnBox) { Clear(p); return; }

            bool inOwnThird = p.Position.X * Forward < -Formations.PitchHalfLength / 3f;
            if (inOwnThird && nearestOpponent < 4f && RngStream.NextFloat() < 0.35f)
            {
                Clear(p);
                return;
            }

            Dribble(p, goal);
        }

        private struct PassOption
        {
            public PlayerState Target;
            public float Score;
            public float Distance;
            public bool Valid;
        }

        private PassOption FindBestPass(PlayerState p)
        {
            PassOption best = new PassOption();
            best.Score = float.MinValue;

            for (int i = 0; i < _team.Players.Length; i++)
            {
                PlayerState mate = _team.Players[i];
                if (mate.Id == p.Id) continue;

                float distance = Vec3.Distance(p.Position, mate.Position);
                if (distance < 4f || distance > 45f) continue;

                float progress = (mate.Position.X - p.Position.X) * Forward;
                float openness = NearestOpponentDistance(mate.Position);
                float laneRisk = LaneRisk(p.Position, mate.Position);

                float risk = _team.Tactic.RiskAppetite;   // tempo: how much a forward pass is worth
                float score = (1.6f * risk) * (progress / 30f) + 0.7f * (openness / 12f) + 0.8f * (laneRisk / 8f);
                score -= 0.5f * (distance / 45f);
                if (mate.Role == PlayerRole.Goalkeeper) score -= 0.8f;

                // A pass to a team-mate standing offside is a mistake, so it scores much lower.
                float mateOwn = mate.Position.X * Forward;
                if (mateOwn > 0f && mateOwn > _state.Ball.Position.X * Forward && mateOwn > SecondLastDefenderX())
                    score -= 0.45f;
                score += (RngStream.NextFloat() - 0.5f) * 0.25f;

                if (score > best.Score)
                {
                    best.Score = score;
                    best.Target = mate;
                    best.Distance = distance;
                    best.Valid = true;
                }
            }

            return best;
        }

        /// <summary>Distance from the nearest opponent to the line between two points.</summary>
        private float LaneRisk(Vec3 from, Vec3 to)
        {
            float worst = 30f;
            Vec3 dir = (to - from).Normalized;
            float length = Vec3.Distance(from, to);

            for (int i = 0; i < _opponents.Players.Length; i++)
            {
                Vec3 rel = _opponents.Players[i].Position - from;
                float along = Vec3.Dot(rel, dir);
                if (along < 0f || along > length) continue;
                Vec3 closest = from + dir * along;
                float d = Vec3.Distance(closest, _opponents.Players[i].Position);
                if (d < worst) worst = d;
            }

            return worst;
        }

        /// <summary>How far up the pitch (in this team's forward frame) the second-last defender stands.</summary>
        private float SecondLastDefenderX()
        {
            float best = float.MinValue, second = float.MinValue;
            for (int i = 0; i < _opponents.Players.Length; i++)
            {
                float own = _opponents.Players[i].Position.X * Forward;
                if (own > best) { second = best; best = own; }
                else if (own > second) second = own;
            }
            return second == float.MinValue ? best : second;
        }

        private void Pass(PlayerState p, PlayerState target, float distance)
        {
            SupersedeOpenPass();   // a new pass closes the one still in flight
            // Aim into the space away from the man marking him, not at his feet: a marked receiver
            // cannot take a pass that arrives where his marker is standing.
            Vec3 away = Vec3.Zero;
            float nearest = float.MaxValue;
            for (int i = 0; i < _opponents.Players.Length; i++)
            {
                float d = Vec3.Distance(_opponents.Players[i].Position, target.Position);
                if (d < nearest) { nearest = d; away = (target.Position - _opponents.Players[i].Position).Normalized; }
            }
            float lead = nearest < 4f ? MathF.Min(2.2f, (4f - nearest) * 0.9f) : 0f;
            Vec3 aim = target.Position + away * lead + target.Velocity * 0.25f;
            Vec3 dir = (aim - _state.Ball.Position).Normalized;

            float accuracy = 1f - p.Attributes.Passing / 100f;
            float error = (RngStream.NextFloat() - 0.5f) * 0.18f * accuracy;
            dir = Rotate(dir, error);

            float power = MathF.Min(24f, MathF.Max(9f, distance * 0.55f)) * (0.85f + 0.3f * (p.Attributes.Passing / 100f));

            BallState b = _state.Ball;
            b.Velocity = dir * power;
            if (distance > 18f) b.Velocity.Y = 3.2f;
            b.Spin = RngStream.Range(-1.5f, 1.5f);
            b.LastTouch = _team.Side;
            _state.Ball = b;

            // Offside is judged at the moment the ball is played: an attacker in the opponent's half,
            // ahead of the ball and ahead of the second-last defender, waiting for a forward pass.
            for (int k = 0; k < _state.OffsideAtPass.Length; k++) { _state.OffsideAtPass[k] = -1; _state.OffsideGapAtPass[k] = 0f; }
            // The law exempts the restart itself: no offside from a throw-in, a corner or a goal kick.
            _state.PassIsExemptFromOffside = _state.Phase == MatchPhase.ThrowIn
                || _state.Phase == MatchPhase.Corner
                || _state.Phase == MatchPhase.GoalKick;
            if (!_state.PassIsExemptFromOffside && Vec3.Distance(_state.Ball.Position, target.Position) > 0.1f)
            {
                float secondLast = SecondLastDefenderX();
                int slot = 0;
                for (int i = 0; i < _team.Players.Length && slot < _state.OffsideAtPass.Length; i++)
                {
                    PlayerState mate = _team.Players[i];
                    if (mate.Role == PlayerRole.Goalkeeper) continue;
                    float own = mate.Position.X * Forward;
                    if (own <= 0f) continue;                                  // own half: never offside
                    if (own <= _state.Ball.Position.X * Forward) continue;    // not ahead of the ball
                    if (own <= secondLast) continue;                          // level with the second-last defender is onside
                    _state.OffsideGapAtPass[slot] = own - secondLast;
                    _state.OffsideAtPass[slot++] = mate.Id;
                }
            }

            _state.PassSeq++;
            p.PassCooldown = 180;
            _state.PassFromPlayerId = p.Id;
            _state.PassTargetPlayerId = target.Id;
            _state.PassTicks = 0;
            _state.PossessionPlayerId = -1;
            _state.PossessionTicks = 0;

            MatchEvent passEvent = new MatchEvent();
            passEvent.Tick = _state.Tick;
            passEvent.ClockSeconds = _state.ClockSeconds;
            passEvent.Type = MatchEventType.Pass;
            passEvent.Side = _team.Side;
            passEvent.PlayerId = p.Id;
            passEvent.Position = p.Position;
            passEvent.Aux = _state.PassSeq;
            _state.Events.Add(passEvent);
        }

        private void Shoot(PlayerState p, Vec3 goal)
        {
            SupersedeOpenPass();
            float accuracy = 1f - p.Attributes.Shooting / 100f;
            // Good finishers pick a corner; weaker ones shoot down the middle.
            float corner = RngStream.NextFloat() < 0.18f + 0.28f * (p.Attributes.Shooting / 100f) ? (RngStream.NextFloat() < 0.5f ? -1f : 1f) : 0f;
            // The further out the shot, the bigger the spread: long-range efforts mostly miss or get saved.
            float distanceToGoal = Vec3.Distance(p.Position, goal);
            // Where a shot actually goes. The miss grows with distance and shrinks with finishing, and it
            // is measured in metres off the aim point: a shot aimed at the corner from 20 m goes wide
            // often, which is why only about a third of real shots are on target.
            float spread = 1f + MathF.Max(0f, distanceToGoal - 12f) * 0.22f;
            float aimZ = corner * RngStream.Range(2.2f, 3.1f) + RngStream.Range(-0.6f, 0.6f) * accuracy * spread;
            Vec3 aim = goal + new Vec3(0f, RngStream.Range(0.2f, 1.2f) * spread, aimZ);

            Vec3 dir = (aim - _state.Ball.Position).Normalized;
            float power = 15f + 9f * (p.Attributes.Shooting / 100f);

            // A defender close enough to the shot gets a block in and takes the sting out of it.
            float nearestDefender = NearestOpponentDistance(p.Position);
            if (nearestDefender < 4.5f && RngStream.NextFloat() < 0.45f)
            {
                power *= 0.45f;
                dir = new Vec3(dir.X, 0.15f, dir.Z + RngStream.Range(-0.35f, 0.35f)).Normalized;
            }

            BallState b = _state.Ball;
            b.Velocity = dir * power;
            b.Spin = RngStream.Range(-8f, 8f);
            b.LastTouch = _team.Side;
            _state.Ball = b;

            _state.PossessionPlayerId = -1;
            _state.PossessionTicks = 0;
            _state.PassTargetPlayerId = -1;
            if (_team.Side == TeamSide.Home) _state.ShotCooldownHome = 480;
            else _state.ShotCooldownAway = 480;

            _state.ShotSeq++;
            Log(MatchEventType.Shot, p.Id, p.Position);
        }

        /// <summary>
        /// A pass still in flight is closed when the ball is played again. Without this the pass simply
        /// vanished from the statistics: no complete, no loss, no out.
        /// </summary>
        private void SupersedeOpenPass()
        {
            if (_state.PassTargetPlayerId < 0) return;
            MatchEvent e = new MatchEvent();
            e.Tick = _state.Tick;
            e.ClockSeconds = _state.ClockSeconds;
            e.Type = MatchEventType.PassSuperseded;
            e.Side = _team.Side;
            e.PlayerId = _state.PassFromPlayerId;
            e.Position = _state.Ball.Position;
            e.Aux = _state.PassSeq;
            _state.Events.Add(e);
        }

        private void Clear(PlayerState p)
        {
            SupersedeOpenPass();
            float forward = Forward;
            Vec3 dir = new Vec3(forward * 0.85f, 0.35f, RngStream.Range(-0.35f, 0.35f)).Normalized;

            BallState b = _state.Ball;
            b.Position = p.Position + dir * 0.9f;
            b.Velocity = dir * 22f;
            b.LastTouch = _team.Side;
            _state.Ball = b;

            _state.PossessionPlayerId = -1;
            _state.PossessionTicks = 0;
            _state.PassTargetPlayerId = -1;
            Log(MatchEventType.Clearance, p.Id, p.Position);
        }

        private void Dribble(PlayerState p, Vec3 goal)
        {
            Vec3 toGoal = (goal - p.Position).Normalized;
            Vec3 away = Vec3.Zero;
            float nearest = float.MaxValue;

            for (int i = 0; i < _opponents.Players.Length; i++)
            {
                float d = Vec3.Distance(_opponents.Players[i].Position, p.Position);
                if (d < nearest) { nearest = d; away = (p.Position - _opponents.Players[i].Position).Normalized; }
            }

            Vec3 dir = (toGoal + away * (nearest < 6f ? 0.9f : 0.25f)).Normalized;
            p.IntentTarget = p.Position + dir * 8f;
            p.Action = PlayerAction.Dribble;
        }

        // ---------------------------------------------------------------- off the ball

        private void DecideAttackingOffBall(PlayerState p)
        {
            Vec3 slot = SlotFor(p, 1f);
            Vec3 best = slot;
            float bestScore = float.MinValue;

            for (int option = 0; option < 4; option++)
            {
                Vec3 candidate;
                switch (option)
                {
                    case 0: candidate = slot; break;
                    case 1: candidate = slot + new Vec3(Forward * 10f, 0f, 0f); break;
                    case 2: candidate = slot + new Vec3(Forward * 16f, 0f, Forward * 8f); break;
                    default: candidate = slot + new Vec3(Forward * 16f, 0f, -Forward * 8f); break;
                }

                candidate = ClampToPitch(candidate);
                float space = NearestOpponentDistance(candidate);
                float progress = candidate.X * Forward / PitchLength;

                float score = 0.9f * MathF.Min(space, 12f) / 12f + 0.6f * progress;
                if (Vec3.Distance(candidate, _state.Ball.Position) > 45f) score -= 0.4f;

                if (score > bestScore) { bestScore = score; best = candidate; }
            }

            p.IntentTarget = best;
            p.Action = (best.X - slot.X) * Forward > 6f ? PlayerAction.Run : PlayerAction.Support;
        }

        private void DecideDefending(PlayerState p)
        {
            // Just after a kick-off both sides are still finding their shape: nobody hunts the ball yet.
            if (_state.RestartTicks > 0)
            {
                p.IntentTarget = SlotFor(p, 0f);
                p.Action = PlayerAction.HoldShape;
                return;
            }

            Vec3 ball = _state.Ball.Position;
            bool looseBall = _state.PossessionPlayerId < 0;

            int rank = RankByDistanceToBall(p);
            if (looseBall)
            {
                if (rank == 0) { p.IntentTarget = ball; p.Action = PlayerAction.ChaseBall; return; }
                if (rank == 1) { p.IntentTarget = ball + (OwnGoal - ball).Normalized * 4f; p.Action = PlayerAction.Cover; return; }
            }
            else
            {
                if (rank == 0) { p.IntentTarget = ball + (OwnGoal - ball).Normalized * 1.2f; p.Action = PlayerAction.Press; return; }

                // Counter-press: right after losing the ball an attacking side hunts it back instead of
                // retreating, which is how it wins the ball high and keeps possession.
                int hunters = 1 + (int)MathF.Round(_team.Tactic.Mentality * 1.5f);
                bool frontPlayer = p.Role != PlayerRole.Defender;
                if (frontPlayer && _state.PossessionTicks < 60 && rank <= hunters && Vec3.Distance(p.Position, ball) < 10f)
                {
                    p.IntentTarget = ball + (OwnGoal - ball).Normalized * 2f;
                    p.Action = PlayerAction.Press;
                    return;
                }

                if (rank == 1) { p.IntentTarget = ball + (OwnGoal - ball).Normalized * 5f; p.Action = PlayerAction.Cover; return; }
            }

            // One defender stays as cover behind the line while the block is high. Without him a
            // ball played in behind has nobody to stop it.
            if (p.Role == PlayerRole.Defender && IsDeepestDefender(p))
            {
                float ballProgress = _state.Ball.Position.X * Forward;
                Vec3 coverPoint = new Vec3(ballProgress - Forward * 9f, 0f, _state.Ball.Position.Z * 0.35f);
                p.IntentTarget = ClampToPitch(coverPoint);
                p.Action = PlayerAction.Cover;
                return;
            }

            // Defenders pick up the most dangerous runner: the opponent furthest forward with space,
            // not simply the nearest body. This is what covers the space behind a high line.
            PlayerState mark = p.Role == PlayerRole.Defender ? MostDangerousRunner(p) : NearestUnmarkedOpponent(p);
            if (mark != null && Vec3.Distance(mark.Position, SlotFor(p, 0f)) < 26f)
            {
                Vec3 goalSide = (OwnGoal - mark.Position).Normalized * 0.9f;
                p.IntentTarget = mark.Position + goalSide;
                p.Action = PlayerAction.Mark;
                return;
            }

            p.IntentTarget = SlotFor(p, 0f);
            p.Action = PlayerAction.HoldShape;
        }

        private void DecideGoalkeeper(PlayerState p, bool inPossession)
        {
            // A keeper who owns the ball clears it: no short passes out of the six-yard box.
            if (p.Id == _state.PossessionPlayerId)
            {
                Clear(p);
                return;
            }

            Vec3 goalLine = new Vec3(-Forward * Formations.PitchHalfLength, 0f, 0f);
            Vec3 ball = _state.Ball.Position;
            // A keeper moves sideways at a real lateral speed (about 4.5 m/s), so a shot to the corner
            // from 12 m arrives before he can get there. Tracking the ball's Z exactly made him cover
            // every shot, which is why 28 saves were logged for 29 shots.
            // Stand on the bisector of the angle to the two posts, not level with the ball: from a wide
            // angle the ball's own Z leaves the far side of the goal open.
            float goalX = goalLine.X;
            float dNear = Vec3.Distance(ball, new Vec3(goalX, 0f, Formations.GoalHalfWidth));
            float dFar = Vec3.Distance(ball, new Vec3(goalX, 0f, -Formations.GoalHalfWidth));
            float bisectZ = (dFar * Formations.GoalHalfWidth - dNear * Formations.GoalHalfWidth) / MathF.Max(0.1f, dNear + dFar);
            float wantZ = MathF.Max(-3.3f, MathF.Min(3.3f, bisectZ));
            float curZ = _isHome ? _state.KeeperZHome : _state.KeeperZAway;
            float step = 4.5f * (6f / MatchState.TicksPerSecond);   // decisions run every 6 ticks
            float newZ = curZ + MathF.Max(-step, MathF.Min(step, wantZ - curZ));
            if (_isHome) _state.KeeperZHome = newZ; else _state.KeeperZAway = newZ;
            bool loose = _state.PossessionPlayerId < 0;
            float toBall = Vec3.Distance(p.Position, ball);
            bool ballInBox = MathF.Abs(ball.X - goalLine.X) < 16f && MathF.Abs(ball.Z) < 16f;

            if (loose && ballInBox && toBall < 5f)
            {
                p.IntentTarget = ball;
                p.Action = PlayerAction.ChaseBall;
                return;
            }

            // Shot in flight: step to where it will cross the line, inside the posts.
            float towardsOwnGoal = -_state.Ball.Velocity.X * Forward;
            if (towardsOwnGoal > 4f)
            {
                float vx = _state.Ball.Velocity.X;
                if (MathF.Abs(vx) > 0.1f)
                {
                    float t = (goalLine.X - ball.X) / vx;
                    if (t > 0f && t < 2.5f)
                    {
                        float zCross = MathF.Max(-3.3f, MathF.Min(3.3f, ball.Z + _state.Ball.Velocity.Z * t));
                        // The dive still starts from where he already is, not from where the ball will be.
                        float diveZ = newZ + MathF.Max(-step, MathF.Min(step, zCross - newZ));
                        if (_isHome) _state.KeeperZHome = diveZ; else _state.KeeperZAway = diveZ;
                        p.IntentTarget = new Vec3(goalLine.X + Forward * 0.7f, 0f, diveZ);
                        p.Action = PlayerAction.KeepGoal;
                        return;
                    }
                }
            }

            // Close to goal: stand on the line in front of the ball, inside the posts.
            float distanceToOwnGoal = MathF.Abs(ball.X - goalLine.X);
            if (distanceToOwnGoal < 22f)
            {
                p.IntentTarget = new Vec3(goalLine.X + Forward * 0.5f, 0f, newZ);
                p.Action = PlayerAction.KeepGoal;
                return;
            }

            float radius = MathF.Min(2.5f, MathF.Max(0.8f, distanceToOwnGoal * 0.06f));
            Vec3 dir = (ball - goalLine).Normalized;
            p.IntentTarget = goalLine + dir * radius;
            p.Action = PlayerAction.KeepGoal;
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>
        /// Where this player should be. Each role owns a zone: the back line holds a line,
        /// midfielders shuttle between the boxes, forwards stay high and stretch the pitch.
        /// The ball shifts the block a little; it never drags every player onto the ball.
        /// </summary>
        private Vec3 SlotFor(PlayerState p, float attackingWeight)
        {
            int index = IndexOf(p);
            Vec3 baseSlot = _team.FormationSlots[index];

            float ballX = MathF.Max(-Formations.PitchHalfLength, MathF.Min(Formations.PitchHalfLength, _state.Ball.Position.X));
            float ballZ = MathF.Max(-Formations.PitchHalfWidth, MathF.Min(Formations.PitchHalfWidth, _state.Ball.Position.Z));

            bool attacking = attackingWeight > 0.5f;
            float lineOffset = _team.Tactic.LineOffset;
            float widthScale = 0.85f + 0.45f * _team.Tactic.Width;

            // The whole team crawls toward the opponent goal with the ball and drops without it.
            float blockShift = attacking
                ? 14f - 5f * _team.Tactic.Mentality
                : -9f - 6f * _team.Tactic.Pressing;

            float x;
            float z = baseSlot.Z * widthScale;

            switch (p.Role)
            {
                case PlayerRole.Goalkeeper:
                    return new Vec3(-Forward * (Formations.PitchHalfLength - 2f), 0f,
                                    MathF.Max(-3.2f, MathF.Min(3.2f, ballZ)));

                case PlayerRole.Defender:
                    x = baseSlot.X + Forward * (blockShift + lineOffset * 0.6f) + ballX * 0.18f;   // world-space ball term
                    if (attacking)
                    {
                        // Keep the back line behind the ball: no team leaves two centre-backs stranded upfield.
                        float rel = x * Forward;
                        rel = MathF.Min(rel, ballX * Forward - 8f);
                        x = rel * Forward;
                    }
                    z += MathF.Max(-5f, MathF.Min(5f, ballZ * 0.18f));
                    {
                        // Same clamp for both sides, measured from their own goal line.
                        float own = x * Forward;
                        own = ClampRange(own, -(Formations.PitchHalfLength - 8f), attacking ? 26f : 6f);
                        x = own * Forward;
                    }
                    break;

                case PlayerRole.Midfielder:
                    x = baseSlot.X + Forward * (blockShift + lineOffset * 0.8f) + ballX * 0.30f;   // same for midfielders
                    z += MathF.Max(-7f, MathF.Min(7f, ballZ * 0.35f));
                    x = ClampRange(x, -Formations.PitchHalfLength + 18f, Formations.PitchHalfLength - 18f);
                    break;

                default:
                    x = baseSlot.X + Forward * (blockShift + lineOffset) + ballX * 0.12f;   // the ball term is world space for both sides
                    z += MathF.Max(-4f, MathF.Min(4f, ballZ * 0.15f));
                    // Clamp in the team's own frame: a side may drop 24.5 m into its own half and push
                    // 46.5 m forward. Clamping world x instead let one side sit deeper than the other.
                    float ownFrame = x * Forward;
                    ownFrame = ClampRange(ownFrame, -(Formations.PitchHalfLength - 28f), Formations.PitchHalfLength - 6f);
                    x = ownFrame * Forward;
                    break;
            }

            return new Vec3(x, 0f, MathF.Max(-Formations.PitchHalfWidth + 2f, MathF.Min(Formations.PitchHalfWidth - 2f, z)));
        }

        private static float ClampRange(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private int IndexOf(PlayerState p)
        {
            for (int i = 0; i < _team.Players.Length; i++)
            {
                if (_team.Players[i].Id == p.Id) return i;
            }
            return 0;
        }

        private int RankByDistanceToBall(PlayerState p)
        {
            float mine = Vec3.Distance(p.Position, _state.Ball.Position);
            int rank = 0;
            for (int i = 0; i < _team.Players.Length; i++)
            {
                PlayerState other = _team.Players[i];
                if (other.Id == p.Id || other.Role == PlayerRole.Goalkeeper) continue;
                if (Vec3.Distance(other.Position, _state.Ball.Position) < mine) rank++;
            }
            return rank;
        }

        private float NearestOpponentDistance(Vec3 point)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _opponents.Players.Length; i++)
            {
                float d = Vec3.Distance(_opponents.Players[i].Position, point);
                if (d < best) best = d;
            }
            return best;
        }

        private float NearestTeamMateDistance(PlayerState p)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _team.Players.Length; i++)
            {
                if (_team.Players[i].Id == p.Id) continue;
                float d = Vec3.Distance(_team.Players[i].Position, p.Position);
                if (d < best) best = d;
            }
            return best;
        }

        private bool IsDeepestDefender(PlayerState p)
        {
            float mine = p.Position.X * Forward;
            for (int i = 0; i < _team.Players.Length; i++)
            {
                PlayerState mate = _team.Players[i];
                if (mate.Id == p.Id || mate.Role == PlayerRole.Goalkeeper) continue;
                if (mate.Position.X * Forward < mine) return false;
            }
            return true;
        }

        /// <summary>The opponent a defender must pick up: furthest forward, with the most space, still reachable.</summary>
        private PlayerState MostDangerousRunner(PlayerState defender)
        {
            PlayerState best = null;
            float bestScore = float.MinValue;

            for (int i = 0; i < _opponents.Players.Length; i++)
            {
                PlayerState o = _opponents.Players[i];
                if (o.Role == PlayerRole.Goalkeeper) continue;

                float distance = Vec3.Distance(o.Position, defender.Position);
                if (distance > 26f) continue;

                float space = NearestTeamMateDistanceTo(o);
                float threat = (o.Position.X - defender.Position.X) * Forward;   // how far behind me he already is
                float score = threat * 0.6f + MathF.Min(space, 10f) * 0.5f - distance * 0.15f;

                if (score > bestScore) { bestScore = score; best = o; }
            }

            return best;
        }

        private float NearestTeamMateDistanceTo(PlayerState opponent)
        {
            float best = float.MaxValue;
            for (int i = 0; i < _team.Players.Length; i++)
            {
                float d = Vec3.Distance(_team.Players[i].Position, opponent.Position);
                if (d < best) best = d;
            }
            return best;
        }

        private PlayerState NearestUnmarkedOpponent(PlayerState p)
        {
            PlayerState best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < _opponents.Players.Length; i++)
            {
                PlayerState o = _opponents.Players[i];
                if (o.Role == PlayerRole.Goalkeeper) continue;

                float d = Vec3.Distance(o.Position, p.Position);
                if (d < bestScore) { bestScore = d; best = o; }
            }

            return best;
        }

        private static Vec3 Rotate(Vec3 dir, float radians)
        {
            float cos = MathF.Cos(radians);
            float sin = MathF.Sin(radians);
            return new Vec3(dir.X * cos - dir.Z * sin, dir.Y, dir.X * sin + dir.Z * cos).Normalized;
        }

        private static Vec3 ClampToPitch(Vec3 point)
        {
            float x = MathF.Max(-Formations.PitchHalfLength + 1f, MathF.Min(Formations.PitchHalfLength - 1f, point.X));
            float z = MathF.Max(-Formations.PitchHalfWidth + 1f, MathF.Min(Formations.PitchHalfWidth - 1f, point.Z));
            return new Vec3(x, 0f, z);
        }

        private void Log(MatchEventType type, int playerId, Vec3 position)
        {
            MatchEvent e = new MatchEvent();
            e.Tick = _state.Tick;
            e.ClockSeconds = _state.ClockSeconds;
            e.Type = type;
            e.Side = _team.Side;
            e.PlayerId = playerId;
            e.Position = position;
            _state.Events.Add(e);
        }
    }
}
