using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The shape of the river that winds across the woods from west to east, between the fallen tree
    /// and the Moon Clearing. It crosses the trail (x = 0) at z = Z, where the stepping stones are.
    /// Shared by the scene builder (terrain, water, banks) and the game (ground height, the shore).
    /// </summary>
    public static class River
    {
        /// <summary>Where the river crosses the trail.</summary>
        public const float Z = 44f;
        /// <summary>Half the width of the water, in metres.</summary>
        public const float HalfWidth = 4.2f;

        static float Wave(float x) => 2.2f * Mathf.Sin(x * 0.15f + 0.6f) + 0.9f * Mathf.Sin(x * 0.37f + 2f);
        static float WaveSlope(float x) => 2.2f * 0.15f * Mathf.Cos(x * 0.15f + 0.6f) + 0.9f * 0.37f * Mathf.Cos(x * 0.37f + 2f);

        /// <summary>z of the middle of the river at this x (it meanders).</summary>
        public static float CenterZ(float x) => Z + Wave(x) - Wave(0f);

        /// <summary>A point on the middle of the river.</summary>
        public static Vector3 Center(float x) => new Vector3(x, 0f, CenterZ(x));

        /// <summary>Across the river, pointing to the north bank (flat, unit length).</summary>
        public static Vector3 Across(float x)
        {
            float s = WaveSlope(x);
            return new Vector3(-s, 0f, 1f).normalized;
        }

        /// <summary>Along the river, flowing east (flat, unit length).</summary>
        public static Vector3 Along(float x)
        {
            float s = WaveSlope(x);
            return new Vector3(1f, 0f, s).normalized;
        }

        /// <summary>Distance from the middle of the river in half-widths: 0 in the middle, 1 at the water's edge.</summary>
        public static float E(float x, float z)
        {
            float s = WaveSlope(x);
            return Mathf.Abs(z - CenterZ(x)) / Mathf.Sqrt(1f + s * s) / HalfWidth;
        }

        /// <summary>True on the south side of the river (the side you arrive from).</summary>
        public static bool SouthOf(float x, float z) => z < CenterZ(x);
    }
}
