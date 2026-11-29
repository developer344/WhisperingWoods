using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The solid shape of a controller model as a small signed distance field (a 3D grid that stores how
    /// far each point is from the controller's surface; negative inside). WitchAvatar uses it so the
    /// hands rest on the controller instead of sinking into it: the palm is moved out of it once, and
    /// every finger stops curling when it touches it.
    ///
    /// Built once per controller model from its mesh (the Meta models are imported readable), in the
    /// space of the transform that holds the model. Takes a few milliseconds.
    /// </summary>
    public sealed class ControllerShape
    {
        Vector3 min;
        float cell;
        int nx, ny, nz;
        float[] sd;

        const float Far = 0.05f;

        static readonly Dictionary<GameObject, ControllerShape> cache = new Dictionary<GameObject, ControllerShape>();

        /// <summary>The shape of <paramref name="model"/> (an instance of <paramref name="prefab"/>) in <paramref name="space"/>.</summary>
        public static ControllerShape For(GameObject prefab, GameObject model, Transform space)
        {
            if (prefab != null && cache.TryGetValue(prefab, out var s)) return s;
            s = Build(model, space);
            if (prefab != null) cache[prefab] = s;
            return s;
        }

        /// <summary>Distance from p (in the model's holder space) to the surface, in metres; negative inside.</summary>
        public float Distance(Vector3 p)
        {
            Vector3 g = (p - min) / cell - new Vector3(0.5f, 0.5f, 0.5f);
            if (g.x < 0f || g.y < 0f || g.z < 0f || g.x > nx - 1.001f || g.y > ny - 1.001f || g.z > nz - 1.001f) return Far;
            int x = (int)g.x, y = (int)g.y, z = (int)g.z;
            float fx = g.x - x, fy = g.y - y, fz = g.z - z;
            int i = (z * ny + y) * nx + x;
            int sy = nx, sz = nx * ny;
            float c00 = Mathf.Lerp(sd[i], sd[i + 1], fx);
            float c10 = Mathf.Lerp(sd[i + sy], sd[i + sy + 1], fx);
            float c01 = Mathf.Lerp(sd[i + sz], sd[i + sz + 1], fx);
            float c11 = Mathf.Lerp(sd[i + sy + sz], sd[i + sy + sz + 1], fx);
            return Mathf.Lerp(Mathf.Lerp(c00, c10, fy), Mathf.Lerp(c01, c11, fy), fz);
        }

        /// <summary>Direction away from the surface at p (not normalised).</summary>
        public Vector3 Gradient(Vector3 p)
        {
            float h = cell;
            return new Vector3(
                Distance(p + new Vector3(h, 0, 0)) - Distance(p - new Vector3(h, 0, 0)),
                Distance(p + new Vector3(0, h, 0)) - Distance(p - new Vector3(0, h, 0)),
                Distance(p + new Vector3(0, 0, h)) - Distance(p - new Vector3(0, 0, h)));
        }

        // ------------------------------------------------------------------ building

        static ControllerShape Build(GameObject model, Transform space)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m != null && m.isReadable) Add(m, mf.transform.localToWorldMatrix, space, verts, tris);
            }
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = smr.sharedMesh;
                if (m == null || !m.isReadable) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);   // relative to the renderer's position and rotation, scale applied
                Add(baked, Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one), space, verts, tris);
                Object.Destroy(baked);
            }
            if (tris.Count < 3) return null;

            var b = new Bounds(verts[0], Vector3.zero);
            foreach (var v in verts) b.Encapsulate(v);
            b.Expand(0.06f);

            var s = new ControllerShape();
            float cell = 0.003f;
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim / cell > 90f) cell = maxDim / 90f;
            s.cell = cell;
            s.min = b.min;
            s.nx = Mathf.CeilToInt(b.size.x / cell) + 1;
            s.ny = Mathf.CeilToInt(b.size.y / cell) + 1;
            s.nz = Mathf.CeilToInt(b.size.z / cell) + 1;
            int nx = s.nx, ny = s.ny, nz = s.nz, n = nx * ny * nz;

            // 1. Shell: every cell the surface passes through (triangles sampled finer than a cell).
            const byte Unknown = 0, Shell = 1, Outside = 2;
            var state = new byte[n];
            float step = cell * 0.5f;
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                Vector3 a = verts[tris[t]], ab = verts[tris[t + 1]] - a, ac = verts[tris[t + 2]] - a;
                float e = Mathf.Max(ab.magnitude, Mathf.Max(ac.magnitude, (ac - ab).magnitude));
                int k = Mathf.Clamp(Mathf.CeilToInt(e / step), 1, 200);
                for (int i = 0; i <= k; i++)
                for (int j = 0; i + j <= k; j++)
                {
                    Vector3 p = a + ab * (i / (float)k) + ac * (j / (float)k);
                    int cx = (int)((p.x - s.min.x) / cell), cy = (int)((p.y - s.min.y) / cell), cz = (int)((p.z - s.min.z) / cell);
                    if (cx < 0 || cy < 0 || cz < 0 || cx >= nx || cy >= ny || cz >= nz) continue;
                    state[(cz * ny + cy) * nx + cx] = Shell;
                }
            }

            // 2. Outside: flood from the edges of the grid. What it can't reach is inside the controller.
            var queue = new int[n];
            int head = 0, tail = 0;
            for (int z = 0; z < nz; z++)
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                if (x != 0 && y != 0 && z != 0 && x != nx - 1 && y != ny - 1 && z != nz - 1) continue;
                int i = (z * ny + y) * nx + x;
                if (state[i] != Unknown) continue;
                state[i] = Outside;
                queue[tail++] = i;
            }
            while (head < tail)
            {
                int i = queue[head++];
                int x = i % nx, y = (i / nx) % ny, z = i / (nx * ny);
                void Visit(int j) { if (state[j] == Unknown) { state[j] = Outside; queue[tail++] = j; } }
                if (x > 0) Visit(i - 1);
                if (x < nx - 1) Visit(i + 1);
                if (y > 0) Visit(i - nx);
                if (y < ny - 1) Visit(i + nx);
                if (z > 0) Visit(i - nx * ny);
                if (z < nz - 1) Visit(i + nx * ny);
            }

            // 3. Distances (in cells) to the solid from outside, and to the outside from within.
            const float Inf = 1e6f;
            var dOut = new float[n];
            var dIn = new float[n];
            for (int i = 0; i < n; i++)
            {
                bool outside = state[i] == Outside;
                dOut[i] = outside ? Inf : 0f;
                dIn[i] = outside ? 0f : Inf;
            }
            Chamfer(dOut, nx, ny, nz);
            Chamfer(dIn, nx, ny, nz);

            s.sd = new float[n];
            for (int i = 0; i < n; i++)
                s.sd[i] = state[i] == Outside ? (dOut[i] - 0.5f) * cell : -(dIn[i] - 0.5f) * cell;
            return s;
        }

        static void Add(Mesh m, Matrix4x4 toWorld, Transform space, List<Vector3> verts, List<int> tris)
        {
            int start = verts.Count;
            foreach (var v in m.vertices) verts.Add(space.InverseTransformPoint(toWorld.MultiplyPoint3x4(v)));
            foreach (var t in m.triangles) tris.Add(start + t);
        }

        static readonly List<(int dx, int dy, int dz, float w)> before = new List<(int, int, int, float)>();

        /// <summary>Two-pass 3D chamfer distance transform over the 26 neighbours (close to Euclidean).</summary>
        static void Chamfer(float[] d, int nx, int ny, int nz)
        {
            if (before.Count == 0)
                for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (dz < 0 || (dz == 0 && dy < 0) || (dz == 0 && dy == 0 && dx < 0))
                        before.Add((dx, dy, dz, Mathf.Sqrt(dx * dx + dy * dy + dz * dz)));

            for (int pass = 0; pass < 2; pass++)
            {
                int sgn = pass == 0 ? 1 : -1;
                for (int zi = 0; zi < nz; zi++)
                for (int yi = 0; yi < ny; yi++)
                for (int xi = 0; xi < nx; xi++)
                {
                    int x = pass == 0 ? xi : nx - 1 - xi, y = pass == 0 ? yi : ny - 1 - yi, z = pass == 0 ? zi : nz - 1 - zi;
                    int i = (z * ny + y) * nx + x;
                    float v = d[i];
                    if (v == 0f) continue;
                    foreach (var o in before)
                    {
                        int X = x + o.dx * sgn, Y = y + o.dy * sgn, Z = z + o.dz * sgn;
                        if (X < 0 || Y < 0 || Z < 0 || X >= nx || Y >= ny || Z >= nz) continue;
                        float c = d[(Z * ny + Y) * nx + X] + o.w;
                        if (c < v) v = c;
                    }
                    d[i] = v;
                }
            }
        }
    }
}
