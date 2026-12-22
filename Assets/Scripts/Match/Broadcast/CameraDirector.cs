using System;

namespace Football.Match.Core
{
    public enum CameraShotType
    {
        WideFollow = 0,
        AttackingThird = 1,
        ShotBehindGoal = 2,
        GoalCelebration = 3,
        Replay = 4
    }

    /// <summary>A camera the director asks for: where it looks, how far it sits and how wide it is.</summary>
    public struct CameraShot
    {
        public CameraShotType Type;
        public Vec3 Target;        // point the camera looks at, on the pitch
        public float Distance;     // metres from the target
        public float Height;       // metres above the pitch
        public float FovDegrees;
        public float Aspect;       // width / height of the frame

        /// <summary>Half-width and half-height of what the frame covers on the pitch plane.</summary>
        public void FrameExtent(out float halfWidth, out float halfHeight)
        {
            halfHeight = Distance * MathF.Tan(FovDegrees * MathF.PI / 360f);
            halfWidth = halfHeight * Aspect;
        }

        public bool Contains(Vec3 point)
        {
            FrameExtent(out float hw, out float hh);
            return MathF.Abs(point.X - Target.X) <= hw && MathF.Abs(point.Z - Target.Z) <= hh;
        }
    }

    /// <summary>
    /// Chooses the camera every tick from the match state alone: no rendering, no Unity types, so the
    /// rules can be measured on the position log before any 3D camera exists.
    /// </summary>
    public sealed class CameraDirector
    {
        private const float MinShotSeconds = 2.2f;      // no cut before this: cuts are jarring
        private const float CelebrationSeconds = 6f;

        public CameraShotType Current { get; private set; }
        public float ShotAge { get; private set; }
        public int Cuts { get; private set; }

        private float _celebrationLeft;
        private float _shotLeft;

        public CameraDirector()
        {
            Current = CameraShotType.WideFollow;
        }

        public CameraShot Evaluate(MatchState state, float dt)
        {
            ShotAge += dt;

            if (_celebrationLeft > 0f) _celebrationLeft -= dt;

            CameraShotType wanted = Pick(state);
            if (wanted != Current && ShotAge >= MinShotSeconds)
            {
                Current = wanted;
                ShotAge = 0f;
                Cuts++;
            }

            return Build(Current, state);
        }

        /// <summary>The match state says what the shot should be; the timer above decides when it may change.</summary>
        private CameraShotType Pick(MatchState state)
        {
            if (_celebrationLeft > 0f) return CameraShotType.GoalCelebration;

            float ballX = state.Ball.Position.X;

            // A shot in flight: get behind the goal it is heading for.
            if (state.PassTargetPlayerId < 0 && MathF.Abs(state.Ball.Velocity.X) > 14f
                && MathF.Abs(ballX) > Formations.PitchHalfLength * 0.55f)
            {
                return CameraShotType.ShotBehindGoal;
            }

            if (MathF.Abs(ballX) > Formations.PitchHalfLength * 0.45f) return CameraShotType.AttackingThird;

            return CameraShotType.WideFollow;
        }

        public void NotifyGoal()
        {
            _celebrationLeft = CelebrationSeconds;
            Current = CameraShotType.GoalCelebration;
            ShotAge = 0f;
            Cuts++;
        }

        private CameraShot Build(CameraShotType type, MatchState state)
        {
            CameraShot shot = new CameraShot();
            shot.Type = type;
            shot.Aspect = 16f / 9f;

            switch (type)
            {
                case CameraShotType.AttackingThird:
                    shot.Target = new Vec3(Clamp(state.Ball.Position.X, -Formations.PitchHalfLength, Formations.PitchHalfLength), 0f, state.Ball.Position.Z * 0.7f);
                    shot.Distance = 42f; shot.Height = 16f; shot.FovDegrees = 38f;
                    break;

                case CameraShotType.ShotBehindGoal:
                    {
                        // The goal behind the camera is the one the ball is near, not the one it is aimed at.
                        float goalX = state.Ball.Position.X > 0f ? Formations.PitchHalfLength : -Formations.PitchHalfLength;
                        shot.Target = new Vec3(goalX * 0.92f, 0f, state.Ball.Position.Z * 0.85f);
                        shot.Distance = 40f; shot.Height = 10f; shot.FovDegrees = 50f;
                    }
                    break;

                case CameraShotType.GoalCelebration:
                    shot.Target = new Vec3(state.Ball.Position.X * 0.9f, 0f, state.Ball.Position.Z);
                    shot.Distance = 26f; shot.Height = 6f; shot.FovDegrees = 34f;
                    break;

                default:
                    // Wide side-on follow: keep the whole width of the pitch in frame.
                    shot.Target = new Vec3(Clamp(state.Ball.Position.X, -Formations.PitchHalfLength * 0.55f, Formations.PitchHalfLength * 0.55f), 0f, 0f);
                    shot.Distance = 92f; shot.Height = 28f; shot.FovDegrees = 44f;
                    break;
            }

            return shot;
        }

        private static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
