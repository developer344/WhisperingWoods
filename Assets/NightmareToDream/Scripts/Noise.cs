using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Small deterministic noise library used to generate textures (editor) and
    /// meshes (editor and runtime). The 2D functions tile with an integer period,
    /// so textures built from them repeat without seams.
    /// </summary>
    public static class Noise
    {
        // ------------------------------------------------------------------ hashing

        public static uint Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u;
                h ^= (uint)x * 0x85EBCA77u; h = (h << 13) | (h >> 19); h *= 0xC2B2AE3Du;
                h ^= (uint)y * 0x27D4EB2Fu; h = (h << 17) | (h >> 15); h *= 0x165667B1u;
                h ^= (uint)z * 0x9E3779B9u; h = (h << 11) | (h >> 21); h *= 0x85EBCA6Bu;
                h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
                return h;
            }
        }

        /// <summary>Random value in [0, 1) for an integer coordinate.</summary>
        public static float Rand(int x, int y, int z, int seed) => (Hash(x, y, z, seed) & 0xFFFFFF) / 16777216f;

        static int Wrap(int v, int period) { int m = v % period; return m < 0 ? m + period : m; }
        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        // ------------------------------------------------------------------ 2D tileable

        static float Grad2(int ix, int iy, int seed, float dx, float dy)
        {
            float a = Rand(ix, iy, 0, seed) * Mathf.PI * 2f;
            return Mathf.Cos(a) * dx + Mathf.Sin(a) * dy;
        }

        /// <summary>Gradient noise in about [-1, 1] that repeats every (px, py) units.</summary>
        public static float Perlin(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            int X0 = Wrap(x0, px), X1 = Wrap(x0 + 1, px), Y0 = Wrap(y0, py), Y1 = Wrap(y0 + 1, py);
            float u = Fade(fx), v = Fade(fy);
            float a = Grad2(X0, Y0, seed, fx, fy), b = Grad2(X1, Y0, seed, fx - 1, fy);
            float c = Grad2(X0, Y1, seed, fx, fy - 1), d = Grad2(X1, Y1, seed, fx - 1, fy - 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v) * 1.42f;
        }

        /// <summary>Fractal tileable noise. u, v in [0, 1); (px, py) = cells across the tile at the base octave.</summary>
        public static float Fbm(float u, float v, int px, int py, int octaves, int seed, float gain = 0.5f)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += Perlin(u * px, v * py, px, py, seed + o * 101) * amp;
                norm += amp;
                amp *= gain;
                px *= 2; py *= 2;
            }
            return sum / norm;
        }

        /// <summary>Ridged fractal noise in [0, 1] (sharp crests, good for bark and rock).</summary>
        public static float Ridged(float u, float v, int px, int py, int octaves, int seed)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1f - Mathf.Abs(Perlin(u * px, v * py, px, py, seed + o * 131));
                sum += n * n * amp;
                norm += amp;
                amp *= 0.5f;
                px *= 2; py *= 2;
            }
            return sum / norm;
        }

        /// <summary>
        /// Tileable cellular noise. Returns distance to the nearest (f1) and second-nearest (f2)
        /// feature point, in cell units, and a random id for the nearest cell.
        /// </summary>
        public static void Worley(float u, float v, int px, int py, int seed, out float f1, out float f2, out float id, float jitter = 1f)
        {
            float x = u * px, y = v * py;
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            f1 = f2 = 9f; id = 0f;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                int gx = cx + i, gy = cy + j;
                int wx = Wrap(gx, px), wy = Wrap(gy, py);
                float ox = 0.5f + (Rand(wx, wy, 1, seed) - 0.5f) * jitter;
                float oy = 0.5f + (Rand(wx, wy, 2, seed) - 0.5f) * jitter;
                float dx = gx + ox - x, dy = gy + oy - y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < f1) { f2 = f1; f1 = d; id = Rand(wx, wy, 3, seed); }
                else if (d < f2) f2 = d;
            }
        }

        // ------------------------------------------------------------------ 3D (meshes)

        static float Grad3(int ix, int iy, int iz, int seed, float dx, float dy, float dz)
        {
            switch (Hash(ix, iy, iz, seed) % 12)
            {
                case 0: return dx + dy; case 1: return -dx + dy; case 2: return dx - dy; case 3: return -dx - dy;
                case 4: return dx + dz; case 5: return -dx + dz; case 6: return dx - dz; case 7: return -dx - dz;
                case 8: return dy + dz; case 9: return -dy + dz; case 10: return dy - dz; default: return -dy - dz;
            }
        }

        /// <summary>3D gradient noise in about [-1, 1].</summary>
        public static float Perlin3(Vector3 p, int seed)
        {
            int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
            float fx = p.x - x0, fy = p.y - y0, fz = p.z - z0;
            float u = Fade(fx), v = Fade(fy), w = Fade(fz);
            float a = Grad3(x0, y0, z0, seed, fx, fy, fz), b = Grad3(x0 + 1, y0, z0, seed, fx - 1, fy, fz);
            float c = Grad3(x0, y0 + 1, z0, seed, fx, fy - 1, fz), d = Grad3(x0 + 1, y0 + 1, z0, seed, fx - 1, fy - 1, fz);
            float e = Grad3(x0, y0, z0 + 1, seed, fx, fy, fz - 1), f = Grad3(x0 + 1, y0, z0 + 1, seed, fx - 1, fy, fz - 1);
            float g = Grad3(x0, y0 + 1, z0 + 1, seed, fx, fy - 1, fz - 1), h = Grad3(x0 + 1, y0 + 1, z0 + 1, seed, fx - 1, fy - 1, fz - 1);
            float x1 = Mathf.Lerp(a, b, u), x2 = Mathf.Lerp(c, d, u), x3 = Mathf.Lerp(e, f, u), x4 = Mathf.Lerp(g, h, u);
            return Mathf.Lerp(Mathf.Lerp(x1, x2, v), Mathf.Lerp(x3, x4, v), w);
        }

        public static float Fbm3(Vector3 p, int octaves, int seed, float gain = 0.5f)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += Perlin3(p, seed + o * 57) * amp;
                norm += amp;
                amp *= gain;
                p *= 2.03f;
            }
            return sum / norm;
        }

        public static float Ridged3(Vector3 p, int octaves, int seed)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1f - Mathf.Abs(Perlin3(p, seed + o * 71));
                sum += n * n * amp;
                norm += amp;
                amp *= 0.5f;
                p *= 2.03f;
            }
            return sum / norm;
        }
    }
}
