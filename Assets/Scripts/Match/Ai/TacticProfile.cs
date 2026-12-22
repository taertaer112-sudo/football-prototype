using System;

namespace Football.Match.Core
{
    /// <summary>
    /// What the coach asks for. Every field is a 0..1 dial that the team brain reads; none of them
    /// is cosmetic: each one changes a measured behaviour (line height, press distance, width, tempo).
    /// </summary>
    public sealed class TacticProfile
    {
        public float Mentality;   // 0 defensive .. 1 attacking
        public float Pressing;    // 0 drop off .. 1 press high
        public float Width;       // 0 narrow .. 1 wide
        public float Tempo;       // 0 patient .. 1 direct
        public float Line;        // 0 deep block .. 1 high line

        public TacticProfile()
        {
            Mentality = 0.5f;
            Pressing = 0.5f;
            Width = 0.5f;
            Tempo = 0.5f;
            Line = 0.5f;
        }

        public TacticProfile(float mentality, float pressing, float width, float tempo, float line)
        {
            Mentality = Clamp01(mentality);
            Pressing = Clamp01(pressing);
            Width = Clamp01(width);
            Tempo = Clamp01(tempo);
            Line = Clamp01(line);
        }

        public TacticProfile Clone()
        {
            return new TacticProfile(Mentality, Pressing, Width, Tempo, Line);
        }

        public void CopyFrom(TacticProfile o)
        {
            Mentality = o.Mentality; Pressing = o.Pressing; Width = o.Width; Tempo = o.Tempo; Line = o.Line;
        }

        /// <summary>How far up the pitch the block sits, in metres from the halfway line.</summary>
        public float LineOffset { get { return -6f + 18f * Line + 8f * Mentality; } }

        /// <summary>How far from his slot a defender will step out to press, in metres.</summary>
        public float PressDistance { get { return 6f + 16f * Pressing; } }

        /// <summary>Width multiplier applied to the formation's Z coordinates.</summary>
        public float WidthScale { get { return 0.8f + 0.5f * Width; } }

        /// <summary>Probability per decision that a player looks for the forward pass instead of the safe one.</summary>
        public float RiskAppetite { get { return 0.25f + 0.5f * Tempo; } }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
