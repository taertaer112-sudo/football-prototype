using System.Collections.Generic;

namespace Football.Match.Core
{
    public enum MatchEventType
    {
        KickOff = 0,
        Shot = 1,
        Goal = 2,
        BallOut = 3,
        HalfTime = 4,
        FullTime = 5,
        Save = 6,
        Possession = 7,
        Pass = 8,
        Tackle = 9,
        Foul = 10,
        Card = 11,
        Interception = 12,
        PassComplete = 13,
        PassLost = 14,
        PassOut = 15,
        Clearance = 16,
        Woodwork = 17,
        Offside = 18,
        PassSuperseded = 19   // the ball was played again before this pass reached anyone
    }

    public struct MatchEvent
    {
        public int Tick;
        public float ClockSeconds;
        public MatchEventType Type;
        public TeamSide Side;
        public int PlayerId;
        public Vec3 Position;
        public float Aux;
    }

    public sealed class MatchEventLog
    {
        private readonly List<MatchEvent> _events = new List<MatchEvent>(1024);

        public int Count { get { return _events.Count; } }

        public MatchEvent this[int index] { get { return _events[index]; } }

        public void Add(MatchEvent e) { _events.Add(e); }

        public void Clear() { _events.Clear(); }

        public void CopyFrom(MatchEventLog other)
        {
            _events.Clear();
            for (int i = 0; i < other._events.Count; i++) _events.Add(other._events[i]);
        }

        public ulong Hash()
        {
            ulong h = 1469598103934665603UL;
            for (int i = 0; i < _events.Count; i++)
            {
                MatchEvent e = _events[i];
                h = HashMix(h, (ulong)(uint)e.Tick);
                h = HashMix(h, (ulong)(uint)e.Type);
                h = HashMix(h, (ulong)(uint)e.Side);
                h = HashMix(h, (ulong)(uint)e.PlayerId);
            }
            return h;
        }

        public static ulong HashMix(ulong h, ulong v)
        {
            h ^= v;
            h *= 1099511628211UL;
            return h;
        }
    }
}
