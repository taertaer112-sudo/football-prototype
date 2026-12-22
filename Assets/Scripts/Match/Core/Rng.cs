using System;

namespace Football.Match.Core
{
    /// <summary>Deterministic xorshift32. One stream per purpose, derived from the match seed.</summary>
    public struct Rng
    {
        private uint _state;

        public Rng(uint seed)
        {
            _state = seed == 0u ? 0x9E3779B9u : seed;
        }

        public uint State { get { return _state; } }

        public void SetState(uint state)
        {
            _state = state == 0u ? 0x9E3779B9u : state;
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        public float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        public static uint Derive(uint seed, int stream)
        {
            unchecked
            {
                uint h = seed * 2654435761u + (uint)stream * 2246822519u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return h == 0u ? 1u : h;
            }
        }
    }
}
