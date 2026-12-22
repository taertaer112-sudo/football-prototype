using System;

namespace Football.Match.Core
{
    public enum TeamSide { Home = 0, Away = 1 }

    public enum MatchPhase
    {
        KickOff = 0, InPlay = 1, GoalScored = 2, HalfTime = 3, FullTime = 4,
        ThrowIn = 5, Corner = 6, GoalKick = 7, FreeKick = 8, Penalty = 9
    }

    public enum PlayerRole { Goalkeeper = 0, Defender = 1, Midfielder = 2, Forward = 3 }

    public enum PlayerAction
    {
        HoldShape = 0,
        Support = 1,
        Run = 2,
        Press = 3,
        Cover = 4,
        Mark = 5,
        ChaseBall = 6,
        Dribble = 7,
        KeepGoal = 8
    }

    public struct PlayerAttributes
    {
        public float Pace;
        public float Passing;
        public float Shooting;
        public float Tackling;
        public float Stamina;

        public PlayerAttributes(float pace, float passing, float shooting, float tackling, float stamina)
        {
            Pace = pace; Passing = passing; Shooting = shooting; Tackling = tackling; Stamina = stamina;
        }

        public static PlayerAttributes Default(PlayerRole role)
        {
            switch (role)
            {
                case PlayerRole.Goalkeeper: return new PlayerAttributes(55f, 60f, 30f, 55f, 70f);
                case PlayerRole.Defender: return new PlayerAttributes(68f, 62f, 45f, 78f, 78f);
                case PlayerRole.Midfielder: return new PlayerAttributes(72f, 78f, 62f, 66f, 82f);
                default: return new PlayerAttributes(80f, 70f, 80f, 45f, 76f);
            }
        }
    }

    public struct BallState
    {
        public Vec3 Position;
        public Vec3 Velocity;
        public float Spin;
        public TeamSide LastTouch;

        public static BallState AtKickOff()
        {
            BallState b;
            b.Position = new Vec3(0f, 0.11f, 0f);
            b.Velocity = Vec3.Zero;
            b.Spin = 0f;
            b.LastTouch = TeamSide.Home;
            return b;
        }
    }

    public sealed class PlayerState
    {
        public int Id;
        public int ShirtNumber;
        public TeamSide Side;
        public PlayerRole Role;
        public Vec3 Position;
        public Vec3 Velocity;
        public float Facing;
        public float Stamina01;
        public PlayerAttributes Attributes;
        public Vec3 IntentTarget;
        public PlayerAction Action;
        public int DecisionCooldown;
        public int PassCooldown;

        public PlayerState Clone()
        {
            PlayerState p = new PlayerState();
            p.CopyFrom(this);
            return p;
        }

        public void CopyFrom(PlayerState o)
        {
            Id = o.Id; ShirtNumber = o.ShirtNumber; Side = o.Side; Role = o.Role;
            Position = o.Position; Velocity = o.Velocity; Facing = o.Facing;
            Stamina01 = o.Stamina01; Attributes = o.Attributes;
            IntentTarget = o.IntentTarget; Action = o.Action; DecisionCooldown = o.DecisionCooldown; PassCooldown = o.PassCooldown;
        }
    }

    public sealed class TeamState
    {
        public TeamSide Side;
        public string Name;
        public string FormationCode;
        public Vec3[] FormationSlots;
        public PlayerState[] Players;
        /// <summary>False when a duplicate shirt number had to be repaired at kick-off.</summary>
        public bool ShirtNumbersUnique = true;
        public int Score;
        public TacticProfile Tactic;

        public TeamState Clone()
        {
            TeamState t = new TeamState();
            t.Side = Side; t.Name = Name; t.FormationCode = FormationCode; t.Score = Score;
            t.FormationSlots = (Vec3[])FormationSlots.Clone();
            t.Tactic = Tactic.Clone();
            t.Players = new PlayerState[Players.Length];
            for (int i = 0; i < Players.Length; i++) t.Players[i] = Players[i].Clone();
            return t;
        }

        public void CopyFrom(TeamState o)
        {
            Side = o.Side; Name = o.Name; FormationCode = o.FormationCode; Score = o.Score;
            ShirtNumbersUnique = o.ShirtNumbersUnique;
            Tactic.CopyFrom(o.Tactic);
            Array.Copy(o.FormationSlots, FormationSlots, o.FormationSlots.Length);
            for (int i = 0; i < Players.Length; i++) Players[i].CopyFrom(o.Players[i]);
        }
    }

    /// <summary>Formation slots in pitch space: X along the length, Z across the width, Y on the ground.</summary>
    public static class Formations
    {
        public const float PitchHalfLength = 52.5f;
        public const float PitchHalfWidth = 34f;
        public const float GoalHalfWidth = 3.66f;
        public const float GoalHeight = 2.44f;
        public const float BallRadius = 0.11f;

        public static Vec3[] Slots(string code, TeamSide side)
        {
            Vec3[] home;
            switch (code)
            {
                case "4-4-2":
                    home = new[]
                    {
                        new Vec3(-50f, 0f, 0f),
                        new Vec3(-36f, 0f, -24f), new Vec3(-39f, 0f, -8f), new Vec3(-39f, 0f, 8f), new Vec3(-36f, 0f, 24f),
                        new Vec3(-14f, 0f, -25f), new Vec3(-18f, 0f, -7f), new Vec3(-18f, 0f, 7f), new Vec3(-14f, 0f, 25f),
                        new Vec3(8f, 0f, -10f), new Vec3(8f, 0f, 10f),
                    };
                    break;
                case "3-5-2":
                    home = new[]
                    {
                        new Vec3(-50f, 0f, 0f),
                        new Vec3(-38f, 0f, -16f), new Vec3(-40f, 0f, 0f), new Vec3(-38f, 0f, 16f),
                        new Vec3(-18f, 0f, -30f), new Vec3(-20f, 0f, -9f), new Vec3(-24f, 0f, 0f), new Vec3(-20f, 0f, 9f), new Vec3(-18f, 0f, 30f),
                        new Vec3(8f, 0f, -9f), new Vec3(8f, 0f, 9f),
                    };
                    break;
                default:
                    home = new[]
                    {
                        new Vec3(-50f, 0f, 0f),
                        new Vec3(-35f, 0f, -22f), new Vec3(-38f, 0f, -8f), new Vec3(-38f, 0f, 8f), new Vec3(-35f, 0f, 22f),
                        new Vec3(-15f, 0f, -16f), new Vec3(-20f, 0f, 0f), new Vec3(-15f, 0f, 16f),
                        new Vec3(5f, 0f, -18f), new Vec3(12f, 0f, 0f), new Vec3(5f, 0f, 18f),
                    };
                    break;
            }

            if (side == TeamSide.Away)
            {
                for (int i = 0; i < home.Length; i++) home[i] = new Vec3(-home[i].X, 0f, -home[i].Z);
            }
            return home;
        }

        public static PlayerRole RoleAt(int slotIndex)
        {
            if (slotIndex == 0) return PlayerRole.Goalkeeper;
            if (slotIndex <= 4) return PlayerRole.Defender;
            if (slotIndex <= 8) return PlayerRole.Midfielder;
            return PlayerRole.Forward;
        }
    }
}
