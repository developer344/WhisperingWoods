using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Collects vertices (position, normal, ambient occlusion in the vertex colour) and triangles.
    /// Triangles are wound automatically so they face along the vertex normals.
    /// </summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<float> AO = new List<float>();
        public readonly List<int> T = new List<int>();

        public int Count => V.Count;

        public int Add(Vector3 p, Vector3 n, float ao = 1f)
        {
            V.Add(p); N.Add(n); AO.Add(ao);
            return V.Count - 1;
        }

        public void Tri(int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
            if (Vector3.Dot(face, N[a] + N[b] + N[c]) < 0f) { int t = b; b = c; c = t; }
            T.Add(a); T.Add(b); T.Add(c);
        }

        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        public void Append(MeshBuilder o, Matrix4x4 m, float aoScale = 1f)
        {
            int off = Count;
            var nm = m.inverse.transpose;
            for (int i = 0; i < o.Count; i++)
            {
                V.Add(m.MultiplyPoint3x4(o.V[i]));
                N.Add(nm.MultiplyVector(o.N[i]).normalized);
                AO.Add(o.AO[i] * aoScale);
            }
            bool flip = m.determinant < 0f;
            for (int i = 0; i < o.T.Count; i += 3)
            {
                T.Add(o.T[i] + off);
                T.Add(o.T[i + (flip ? 2 : 1)] + off);
                T.Add(o.T[i + (flip ? 1 : 2)] + off);
            }
        }

        public void Append(MeshBuilder o, Vector3 pos, Quaternion rot, Vector3 scale, float aoScale = 1f)
            => Append(o, Matrix4x4.TRS(pos, rot, scale), aoScale);

        /// <summary>Smooth normals from the triangles. weld = also average vertices that share a position.</summary>
        public void RecalcNormals(bool weld = true)
        {
            var acc = new Vector3[Count];
            for (int i = 0; i < T.Count; i += 3)
            {
                int a = T[i], b = T[i + 1], c = T[i + 2];
                Vector3 f = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                acc[a] += f; acc[b] += f; acc[c] += f;
            }
            if (weld)
            {
                var groups = new Dictionary<Vector3Int, Vector3>();
                for (int i = 0; i < Count; i++)
                {
                    var k = Key(V[i]);
                    groups[k] = groups.TryGetValue(k, out var s) ? s + acc[i] : acc[i];
                }
                for (int i = 0; i < Count; i++) acc[i] = groups[Key(V[i])];
            }
            for (int i = 0; i < Count; i++) N[i] = acc[i].sqrMagnitude > 1e-12f ? acc[i].normalized : Vector3.up;
        }

        static Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));

        public Bounds Bounds()
        {
            if (Count == 0) return new Bounds();
            var b = new Bounds(V[0], Vector3.zero);
            foreach (var v in V) b.Encapsulate(v);
            return b;
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(V);
            mesh.SetNormals(N);
            var colors = new Color[Count];
            var tangents = new Vector4[Count];
            for (int i = 0; i < Count; i++)
            {
                float a = Mathf.Clamp01(AO[i]);
                colors[i] = new Color(a, a, a, 1f);
                // Any tangent perpendicular to the normal works: the NTD shader projects its
                // textures itself and only uses the tangent frame to hand the normal back.
                Vector3 n = N[i];
                Vector3 axis = Mathf.Abs(n.y) < 0.7f ? Vector3.up : Vector3.right;
                Vector3 t = Vector3.Cross(axis, n).normalized;
                tangents[i] = new Vector4(t.x, t.y, t.z, 1f);
            }
            mesh.colors = colors;
            mesh.tangents = tangents;
            mesh.SetTriangles(T, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// Procedural meshes for the placeholder world: trees, bushes, rocks, furniture, animals.
    /// Everything is deterministic for a given seed. Shapes marked "unit" match the size of the
    /// Unity primitive they replace, so existing scales and colliders still fit.
    /// </summary>
    public static class MeshFactory
    {
        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        // ------------------------------------------------------------------ basic shapes

        static readonly Dictionary<int, (List<Vector3> v, List<int> t)> icoCache = new Dictionary<int, (List<Vector3>, List<int>)>();

        /// <summary>Unit-radius icosphere (vertices on the sphere, triangles unoriented).</summary>
        public static void Icosphere(int subdiv, out List<Vector3> verts, out List<int> tris)
        {
            if (icoCache.TryGetValue(subdiv, out var c)) { verts = c.v; tris = c.t; return; }
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int s = 0; s < subdiv; s++)
            {
                var mid = new Dictionary<long, int>();
                var next = new List<int>();
                var vv = verts;
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(key, out int m)) return m;
                    vv.Add(((vv[a] + vv[b]) * 0.5f).normalized);
                    mid[key] = vv.Count - 1;
                    return vv.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], cc = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, cc), ca = Mid(cc, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, cc, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            icoCache[subdiv] = (verts, tris);
        }

        /// <summary>Sphere, radius 0.5 (unit).</summary>
        public static MeshBuilder Sphere(int subdiv = 2)
        {
            Icosphere(subdiv, out var v, out var t);
            var mb = new MeshBuilder();
            foreach (var p in v) mb.Add(p * 0.5f, p);
            for (int i = 0; i < t.Count; i += 3) mb.Tri(t[i], t[i + 1], t[i + 2]);
            return mb;
        }

        /// <summary>
        /// Lumpy sphere, radius about 0.5 (unit). lump = size of the bumps, flatBottom squashes the
        /// underside, aoDepth darkens the underside and crevices.
        /// </summary>
        public static MeshBuilder Blob(int seed, float lump, int subdiv = 2, float flatBottom = 0f, float aoDepth = 0.5f, float frequency = 1.6f)
        {
            Icosphere(subdiv, out var v, out var t);
            var mb = new MeshBuilder();
            var offset = new Vector3(seed * 3.7f, seed * 1.3f, seed * 5.1f);
            var disp = new float[v.Count];
            float max = 0f;
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 d = v[i];
                float n = Noise.Fbm3(d * frequency + offset, 3, seed) * lump + Noise.Perlin3(d * frequency * 3.1f + offset, seed + 9) * lump * 0.35f;
                disp[i] = n;
                Vector3 p = d * (1f + n);
                if (flatBottom > 0f && p.y < 0f) p.y *= 1f - flatBottom;
                max = Mathf.Max(max, p.magnitude);
                mb.Add(p, d);
            }
            for (int i = 0; i < v.Count; i++)
            {
                mb.V[i] *= 0.5f / max;
                float under = Smooth(0.5f, -0.9f, v[i].y);
                float crevice = Mathf.Clamp01(-disp[i] / Mathf.Max(0.01f, lump) * 0.8f);
                mb.AO[i] = 1f - aoDepth * Mathf.Clamp01(under * 0.8f + crevice * 0.5f);
            }
            for (int i = 0; i < t.Count; i += 3) mb.Tri(t[i], t[i + 1], t[i + 2]);
            mb.RecalcNormals();
            return mb;
        }

        /// <summary>Weathered rock, radius about 0.5 (unit), flat-ish underside.</summary>
        public static MeshBuilder Rock(int seed)
        {
            Icosphere(3, out var v, out var t);
            var mb = new MeshBuilder();
            var off = new Vector3(seed * 2.1f, seed * 4.3f, seed * 1.7f);
            float max = 0f;
            var disp = new float[v.Count];
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 d = v[i];
                float n = Noise.Fbm3(d * 1.2f + off, 3, seed) * 0.3f + (Noise.Ridged3(d * 2.2f + off, 3, seed + 3) - 0.5f) * 0.16f;
                disp[i] = n;
                Vector3 p = d * (1f + n);
                p.y = Mathf.Max(p.y, -0.55f) * (p.y < 0 ? 0.85f : 1f);
                max = Mathf.Max(max, p.magnitude);
                mb.Add(p, d);
            }
            for (int i = 0; i < v.Count; i++)
            {
                mb.V[i] *= 0.5f / max;
                float under = Smooth(0.2f, -0.6f, v[i].y);
                float crevice = Mathf.Clamp01(-disp[i] * 3f);
                mb.AO[i] = 1f - Mathf.Clamp01(under * 0.55f + crevice * 0.3f);
            }
            for (int i = 0; i < t.Count; i += 3) mb.Tri(t[i], t[i + 1], t[i + 2]);
            mb.RecalcNormals();
            return mb;
        }

        static List<float> EdgeCoords(float h, float r, int seg, int middle)
        {
            var list = new List<float>();
            for (int i = 0; i <= seg; i++) list.Add(-h + r * i / seg);
            for (int i = 1; i < middle; i++) list.Add(Mathf.Lerp(-h + r, h - r, i / (float)middle));
            for (int i = seg; i >= 0; i--) list.Add(h - r * i / seg);
            return list;
        }

        /// <summary>
        /// Box with rounded edges, in real size (centred on the origin). middle = extra subdivisions on
        /// the flat faces (used by shapes that get displaced afterwards).
        /// </summary>
        public static MeshBuilder RoundedBox(Vector3 size, float radius, int seg = 2, int middle = 1, float bottomAO = 1f)
        {
            var mb = new MeshBuilder();
            Vector3 h = size * 0.5f;
            radius = Mathf.Clamp(radius, 0.0005f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.999f);
            Vector3 inner = h - Vector3.one * radius;
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                int midU = Mathf.Max(1, Mathf.RoundToInt(middle * h[ua] / Mathf.Max(h.x, Mathf.Max(h.y, h.z))));
                int midV = Mathf.Max(1, Mathf.RoundToInt(middle * h[va] / Mathf.Max(h.x, Mathf.Max(h.y, h.z))));
                var us = EdgeCoords(h[ua], radius, seg, midU);
                var vs = EdgeCoords(h[va], radius, seg, midV);
                int start = mb.Count;
                foreach (var b in vs)
                foreach (var a in us)
                {
                    Vector3 p = Vector3.zero;
                    p[axis] = h[axis] * sign; p[ua] = a; p[va] = b;
                    Vector3 c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                    Vector3 d = p - c;
                    Vector3 n = d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.zero;
                    if (n == Vector3.zero) n[axis] = sign;
                    Vector3 q = c + n * radius;
                    float ao = Mathf.Lerp(bottomAO, 1f, Mathf.InverseLerp(-h.y, h.y * 0.2f, q.y));
                    mb.Add(q, n, ao);
                }
                int w = us.Count;
                for (int j = 0; j < vs.Count - 1; j++)
                for (int i = 0; i < w - 1; i++)
                {
                    int a = start + j * w + i;
                    mb.Quad(a, a + 1, a + w + 1, a + w);
                }
            }
            return mb;
        }

        /// <summary>
        /// Surface of revolution around Y. profile = (radius, height) points from bottom to top.
        /// Repeat a point to get a hard edge there.
        /// </summary>
        public static MeshBuilder Lathe(IList<Vector2> profile, int segments, float aoBottom = 1f, float aoTop = 1f)
        {
            var mb = new MeshBuilder();
            int n = profile.Count;
            float yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var p in profile) { yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y); }
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = profile[Mathf.Max(0, i - 1)], next = profile[Mathf.Min(n - 1, i + 1)], cur = profile[i];
                Vector2 tan;
                if (i > 0 && (cur - prev).sqrMagnitude < 1e-10f) tan = next - cur;
                else if (i < n - 1 && (next - cur).sqrMagnitude < 1e-10f) tan = cur - prev;
                else tan = next - prev;
                Vector2 n2 = new Vector2(tan.y, -tan.x).normalized;
                float ao = Mathf.Lerp(aoBottom, aoTop, Mathf.InverseLerp(yMin, yMax, cur.y));
                for (int j = 0; j <= segments; j++)
                {
                    float a = j * Mathf.PI * 2f / segments;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    var normal = new Vector3(n2.x * c, n2.y, n2.x * s);
                    if (normal.sqrMagnitude < 1e-6f) normal = Vector3.up;
                    mb.Add(new Vector3(cur.x * c, cur.y, cur.x * s), normal.normalized, ao);
                }
            }
            int w = segments + 1;
            for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < segments; j++)
            {
                int a = i * w + j;
                if ((mb.V[a] - mb.V[a + w]).sqrMagnitude < 1e-12f && (mb.V[a + 1] - mb.V[a + w + 1]).sqrMagnitude < 1e-12f) continue;
                if (profile[i].x > 1e-5f && profile[i + 1].x > 1e-5f) mb.Quad(a, a + w, a + w + 1, a + 1);
                else if (profile[i].x > 1e-5f) mb.Tri(a, a + w, a + 1);
                else mb.Tri(a, a + w, a + w + 1);
            }
            return mb;
        }

        /// <summary>Cylinder like Unity's primitive: radius 0.5, from y = -1 to 1 (unit).</summary>
        public static MeshBuilder Cylinder(int segments = 20)
        {
            return Lathe(new[]
            {
                new Vector2(0, -1), new Vector2(0.5f, -1), new Vector2(0.5f, -1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, 1),
            }, segments);
        }

        /// <summary>Quad facing -Z, 1 x 1 (unit, like Unity's).</summary>
        public static MeshBuilder Quad()
        {
            var mb = new MeshBuilder();
            var n = Vector3.back;
            int a = mb.Add(new Vector3(-0.5f, -0.5f, 0), n), b = mb.Add(new Vector3(0.5f, -0.5f, 0), n);
            int c = mb.Add(new Vector3(0.5f, 0.5f, 0), n), d = mb.Add(new Vector3(-0.5f, 0.5f, 0), n);
            mb.Quad(a, b, c, d);
            return mb;
        }

        /// <summary>
        /// Tube along a path. radius(t, angle) gives the radius at path fraction t. Ends are capped.
        /// </summary>
        public static MeshBuilder Tube(IList<Vector3> path, Func<float, float, float> radius, int sides, Func<Vector3, float> ao = null, bool capStart = true, bool capEnd = true)
        {
            var mb = new MeshBuilder();
            int rings = path.Count;
            Vector3 prevRight = Vector3.zero;
            var centers = new List<Vector3>();
            for (int i = 0; i < rings; i++)
            {
                float t = rings > 1 ? i / (float)(rings - 1) : 0f;
                Vector3 dir = (path[Mathf.Min(rings - 1, i + 1)] - path[Mathf.Max(0, i - 1)]).normalized;
                // Parallel-transport the ring frame along the path so it does not twist.
                Vector3 right = i == 0
                    ? Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized
                    : Vector3.ProjectOnPlane(prevRight, dir).normalized;
                prevRight = right;
                Vector3 fwd = Vector3.Cross(right, dir);
                for (int j = 0; j <= sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    Vector3 radial = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                    Vector3 p = path[i] + radial * radius(t, a);
                    mb.Add(p, radial, ao != null ? ao(p) : 1f);
                }
                centers.Add(path[i]);
            }
            int w = sides + 1;
            for (int i = 0; i < rings - 1; i++)
            for (int j = 0; j < sides; j++)
            {
                int a = i * w + j;
                mb.Quad(a, a + w, a + w + 1, a + 1);
            }
            mb.RecalcNormals();
            if (capStart) Cap(mb, 0, w, sides, (path[0] - path[1]).normalized, centers[0], ao);
            if (capEnd) Cap(mb, (rings - 1) * w, w, sides, (path[rings - 1] - path[rings - 2]).normalized, centers[rings - 1], ao);
            return mb;
        }

        static void Cap(MeshBuilder mb, int start, int w, int sides, Vector3 normal, Vector3 center, Func<Vector3, float> ao)
        {
            int c = mb.Add(center, normal, ao != null ? ao(center) : 1f);
            int first = mb.Count;
            for (int j = 0; j <= sides; j++) mb.Add(mb.V[start + j], normal, mb.AO[start + j]);
            for (int j = 0; j < sides; j++) mb.Tri(c, first + j, first + j + 1);
        }

        /// <summary>Ring (torus) around Y.</summary>
        public static MeshBuilder Torus(float majorRadius, float minorRadius, int segments = 24, int sides = 8)
        {
            var path = new List<Vector3>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                path.Add(new Vector3(Mathf.Cos(a) * majorRadius, 0, Mathf.Sin(a) * majorRadius));
            }
            return Tube(path, (t, a) => minorRadius, sides, null, false, false);
        }

        /// <summary>Flat, double-sided leaf/petal/blade outline. width(t) along the length, curl bends it.</summary>
        public static MeshBuilder Blade(float length, Func<float, float> width, int segments, float curl, float cup = 0f, float aoBase = 0.5f)
        {
            var mb = new MeshBuilder();
            var front = new List<int>();
            var back = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float ang = curl * t;
                // Centre line bends from +Y toward +Z.
                Vector3 c = new Vector3(0, Mathf.Sin(ang) / Mathf.Max(1e-4f, curl), (1f - Mathf.Cos(ang)) / Mathf.Max(1e-4f, curl)) * length;
                if (Mathf.Abs(curl) < 1e-4f) c = new Vector3(0, t * length, 0);
                Vector3 dir = new Vector3(0, Mathf.Cos(ang), Mathf.Sin(ang));
                Vector3 nrm = new Vector3(0, -Mathf.Sin(ang), Mathf.Cos(ang));
                float w = width(t);
                w = float.IsNaN(w) ? 0f : Mathf.Max(0f, w) * 0.5f;   // guard: sin(PI) is slightly negative in floats, and Pow/Sqrt of it is NaN
                Vector3 l = c + Vector3.left * w + nrm * cup * w, r = c + Vector3.right * w + nrm * cup * w;
                // Normals lean upward on both sides so thin blades light softly from either side.
                Vector3 soft = (nrm + Vector3.up * 0.6f).normalized, softBack = (-nrm + Vector3.up * 0.6f).normalized;
                float ao = Mathf.Lerp(aoBase, 1f, t);
                front.Add(mb.Add(l, soft, ao)); front.Add(mb.Add(r, soft, ao));
                back.Add(mb.Add(l, softBack, ao)); back.Add(mb.Add(r, softBack, ao));
            }
            for (int i = 0; i < segments; i++)
            {
                int k = i * 2;
                mb.Quad(front[k], front[k + 1], front[k + 3], front[k + 2]);
                mb.Quad(back[k], back[k + 2], back[k + 3], back[k + 1]);
            }
            return mb;
        }

        // ------------------------------------------------------------------ nature

        public struct TreeParts
        {
            public MeshBuilder trunk, canopy;
            public Vector3 canopyCenter;
            public float canopyRadius, trunkRadius, height;
        }

        static float TrunkRadius(float t, float a, float baseR, float topR, int roots, float rootPhase, float flare, int seed, float y)
        {
            float r = Mathf.Lerp(baseR, topR, Mathf.Pow(t, 0.8f));
            float f = Smooth(0.16f, 0f, t) * flare;
            float lobes = Mathf.Pow(Mathf.Abs(Mathf.Sin(a * roots * 0.5f + rootPhase)), 4f);
            r *= 1f + f * (0.3f + 1.4f * lobes);
            var q = new Vector3(Mathf.Cos(a) * 2.2f, y * 0.7f, Mathf.Sin(a) * 2.2f);
            r *= 1f + 0.07f * Noise.Perlin3(q + new Vector3(seed, 0, 0), seed) + 0.05f * (Noise.Ridged3(new Vector3(Mathf.Cos(a) * 4f, y * 0.35f, Mathf.Sin(a) * 4f), 2, seed + 1) - 0.5f);
            return r;
        }

        /// <summary>
        /// A broadleaf tree in real size (4.3 m to the top of the trunk). The trunk mesh sits on the
        /// origin; the canopy is made of lumpy clusters at the ends of the branches.
        /// </summary>
        public static TreeParts Tree(int seed, bool dead = false)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            float H = 4.3f;
            float baseR = R(0.22f, 0.3f);
            Vector3 lean = new Vector3(R(-0.35f, 0.35f), 0, R(-0.35f, 0.35f));
            int roots = rng.Next(4, 7);
            float rootPhase = R(0, 6.28f);

            var path = new List<Vector3>();
            const int rings = 18;
            for (int i = 0; i < rings; i++)
            {
                float t = Mathf.Pow(i / (float)(rings - 1), 1.4f);
                float y = Mathf.Lerp(-0.25f, H, t);
                var wob = new Vector3(Noise.Perlin3(new Vector3(y * 0.5f, seed, 0), seed), 0, Noise.Perlin3(new Vector3(0, seed, y * 0.5f), seed)) * 0.18f;
                path.Add(lean * t * t + Vector3.up * y + wob * t);
            }
            float topR = baseR * 0.45f;
            Func<Vector3, float> trunkAO = p => Mathf.Lerp(0.35f, 1f, Smooth(-0.2f, 1.2f, p.y));
            var trunk = Tube(path, (t, a) => TrunkRadius(t, a, baseR, topR, roots, rootPhase, 1f, seed, Mathf.Lerp(-0.25f, H, t)), 16, trunkAO, false, true);

            var canopy = new MeshBuilder();
            var lobeCenters = new List<(Vector3 c, float r)>();
            int branches = rng.Next(3, 6);
            float az0 = R(0, 360);
            for (int b = 0; b < branches; b++)
            {
                float az = (az0 + b * 360f / branches + R(-25, 25)) * Mathf.Deg2Rad;
                float el = R(30, 58) * Mathf.Deg2Rad;
                float tStart = R(0.55f, 0.82f);
                Vector3 start = PathAt(path, tStart);
                Vector3 dir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                float len = R(1.1f, 1.8f) * (dead ? 1.2f : 1f);
                var bp = new List<Vector3>();
                for (int k = 0; k <= 6; k++)
                {
                    float s = k / 6f;
                    Vector3 p = start + dir * len * s + Vector3.up * (dead ? -0.15f : 0.25f) * s * s * len;
                    p += new Vector3(Noise.Perlin3(new Vector3(s * 3, b, seed), seed + 5), Noise.Perlin3(new Vector3(b, s * 3, seed), seed + 6), Noise.Perlin3(new Vector3(seed, b, s * 3), seed + 7)) * 0.12f * s;
                    bp.Add(p);
                }
                float br = Mathf.Lerp(baseR, topR, tStart) * 0.55f;
                var branch = Tube(bp, (t, a) => Mathf.Lerp(br, 0.025f, t), 7, trunkAO, false, true);
                trunk.Append(branch, Matrix4x4.identity);
                lobeCenters.Add((bp[6] + dir * 0.25f + Vector3.up * 0.3f, R(0.85f, 1.2f)));

                if (dead)
                {
                    // Bare twigs forking off the dead branches.
                    for (int tw = 0; tw < 2; tw++)
                    {
                        Vector3 from = bp[3 + tw * 2];
                        Vector3 tdir = (dir + new Vector3(R(-0.7f, 0.7f), R(0.1f, 0.8f), R(-0.7f, 0.7f))).normalized;
                        var tp = new List<Vector3> { from, from + tdir * 0.35f, from + tdir * 0.7f + Vector3.up * 0.05f };
                        trunk.Append(Tube(tp, (t, a) => Mathf.Lerp(0.035f, 0.01f, t), 5, trunkAO, false, true), Matrix4x4.identity);
                    }
                }
            }
            Vector3 top = path[rings - 1];
            lobeCenters.Add((top + Vector3.up * 0.55f, R(1.15f, 1.45f)));
            lobeCenters.Add((top + new Vector3(R(-0.6f, 0.6f), -0.2f, R(-0.6f, 0.6f)), R(0.9f, 1.1f)));

            Vector3 center = Vector3.zero;
            foreach (var l in lobeCenters) center += l.c;
            center /= lobeCenters.Count;
            float minY = float.MaxValue, maxY = float.MinValue, extent = 0f;
            foreach (var l in lobeCenters)
            {
                minY = Mathf.Min(minY, l.c.y - l.r * 0.7f);
                maxY = Mathf.Max(maxY, l.c.y + l.r);
                extent = Mathf.Max(extent, Vector3.Distance(l.c, center) + l.r);
            }
            if (!dead)
            {
                for (int i = 0; i < lobeCenters.Count; i++)
                {
                    var (c, r) = lobeCenters[i];
                    var lobe = Blob(seed * 31 + i, 0.32f, 2, 0.35f, 0.25f, 1.9f);
                    int startV = canopy.Count;
                    canopy.Append(lobe, c, Quaternion.Euler(0, R(0, 360), 0), new Vector3(2f * r, 1.7f * r, 2f * r));
                    for (int k = startV; k < canopy.Count; k++)
                    {
                        Vector3 p = canopy.V[k];
                        float height = Smooth(minY, maxY, p.y);
                        float outside = Smooth(extent * 0.35f, extent, Vector3.Distance(new Vector3(p.x, center.y, p.z), center));
                        canopy.AO[k] *= Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(height * 0.7f + outside * 0.45f));
                    }
                }
            }
            return new TreeParts
            {
                trunk = trunk, canopy = canopy, canopyCenter = center,
                canopyRadius = extent * 0.8f, trunkRadius = baseR, height = H,
            };
        }

        static Vector3 PathAt(IList<Vector3> path, float t)
        {
            float f = t * (path.Count - 1);
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, path.Count - 2);
            return Vector3.Lerp(path[i], path[i + 1], f - i);
        }

        /// <summary>The giant hollow tree: thick trunk (radius 1.3 m) with a cavity facing -Z, and dead branches.</summary>
        public static MeshBuilder GiantTrunk(int seed)
        {
            const float H = 7.2f, baseR = 1.3f;
            var path = new List<Vector3>();
            for (int i = 0; i < 26; i++)
            {
                float t = Mathf.Pow(i / 25f, 1.3f);
                float y = Mathf.Lerp(-0.3f, H, t);
                path.Add(new Vector3(Noise.Perlin3(new Vector3(y * 0.3f, 1, 0), seed) * 0.3f * t, y, Noise.Perlin3(new Vector3(0, 2, y * 0.3f), seed) * 0.3f * t));
            }
            Func<Vector3, float> ao = p => Mathf.Lerp(0.3f, 1f, Smooth(-0.2f, 2f, p.y));
            var trunk = Tube(path, (t, a) =>
            {
                float y = Mathf.Lerp(-0.3f, H, t);
                float r = TrunkRadius(t, a, baseR, baseR * 0.55f, 7, 0.4f, 1.1f, seed, y);
                // The cavity: for an upright tube the ring direction is (sin a, 0, -cos a), so cos a = facing -Z.
                float facing = Mathf.Cos(a);
                float cavity = Smooth(0.55f, 0.85f, facing) * Smooth(0.5f, 0.9f, y) * Smooth(2.9f, 2.4f, y);
                return r * (1f - 0.42f * cavity);
            }, 28, ao, false, true);

            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int b = 0; b < 6; b++)
            {
                float az = (b * 60f + R(-15, 15)) * Mathf.Deg2Rad;
                float el = R(15, 45) * Mathf.Deg2Rad;
                Vector3 start = PathAt(path, R(0.68f, 0.9f));
                Vector3 dir = new Vector3(Mathf.Cos(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(az) * Mathf.Cos(el));
                float len = R(2.2f, 3.4f);
                var bp = new List<Vector3>();
                for (int k = 0; k <= 7; k++)
                {
                    float s = k / 7f;
                    Vector3 p = start + dir * len * s + Vector3.down * 0.3f * s * s * len;
                    p += new Vector3(Noise.Perlin3(new Vector3(s * 4, b, 0), seed + 3), Noise.Perlin3(new Vector3(b, s * 4, 0), seed + 4), Noise.Perlin3(new Vector3(0, b, s * 4), seed + 5)) * 0.3f * s;
                    bp.Add(p);
                }
                trunk.Append(Tube(bp, (t, a) => Mathf.Lerp(0.3f, 0.04f, t), 9, ao, false, true), Matrix4x4.identity);
                for (int tw = 0; tw < 3; tw++)
                {
                    Vector3 from = bp[2 + tw * 2];
                    Vector3 tdir = (dir + new Vector3(R(-0.8f, 0.8f), R(0f, 0.9f), R(-0.8f, 0.8f))).normalized;
                    var tp = new List<Vector3> { from, from + tdir * 0.5f, from + tdir * 1.0f + Vector3.up * 0.1f };
                    trunk.Append(Tube(tp, (t, a) => Mathf.Lerp(0.08f, 0.015f, t), 6, ao, false, true), Matrix4x4.identity);
                }
            }
            return trunk;
        }

        /// <summary>A sparse canopy of a few clusters (for the giant tree), centred on the origin.</summary>
        public static MeshBuilder Clusters(int seed, int count, float spread, float size, float flat)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var mb = new MeshBuilder();
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count + R(-0.3f, 0.3f);
                float d = i == 0 ? 0f : spread * R(0.6f, 1f);
                Vector3 c = new Vector3(Mathf.Cos(a) * d, R(-0.25f, 0.25f) * size + (i == 0 ? size * 0.3f : 0f), Mathf.Sin(a) * d);
                float r = size * R(0.75f, 1.1f);
                int start = mb.Count;
                mb.Append(Blob(seed * 17 + i, 0.3f, 2, flat, 0.25f, 1.9f), c, Quaternion.Euler(0, R(0, 360), 0), new Vector3(2f * r, 1.6f * r, 2f * r));
                for (int k = start; k < mb.Count; k++) mb.AO[k] *= Mathf.Lerp(0.35f, 1f, Smooth(-size, size, mb.V[k].y));
            }
            return mb;
        }

        /// <summary>A leafy bush about 2 x 1.2 x 1.7 m, sitting on the origin.</summary>
        public static MeshBuilder Bush(int seed)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var mb = new MeshBuilder();
            int lobes = rng.Next(5, 8);
            for (int i = 0; i < lobes; i++)
            {
                float a = i * Mathf.PI * 2f / lobes + R(-0.4f, 0.4f);
                float d = i == 0 ? 0f : R(0.35f, 0.7f);
                float r = i == 0 ? R(0.6f, 0.7f) : R(0.38f, 0.55f);
                Vector3 c = new Vector3(Mathf.Cos(a) * d * 1.15f, r * 0.75f + R(-0.05f, 0.1f), Mathf.Sin(a) * d * 0.9f);
                int start = mb.Count;
                mb.Append(Blob(seed * 13 + i, 0.3f, 2, 0.5f, 0.2f, 2f), c, Quaternion.Euler(0, R(0, 360), 0), new Vector3(2f * r, 1.6f * r, 2f * r));
                for (int k = start; k < mb.Count; k++)
                {
                    var p = mb.V[k];
                    if (p.y < 0.02f) p.y = 0.02f;
                    mb.V[k] = p;
                    mb.AO[k] *= Mathf.Lerp(0.3f, 1f, Smooth(0f, 1.1f, p.y));
                }
            }
            mb.RecalcNormals(false);
            return mb;
        }

        /// <summary>A clump of grass blades about 0.3 m tall, double-sided.</summary>
        public static MeshBuilder GrassTuft(int seed)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var mb = new MeshBuilder();
            int blades = rng.Next(12, 18);
            for (int i = 0; i < blades; i++)
            {
                float h = R(0.16f, 0.38f), w = R(0.012f, 0.022f);
                var blade = Blade(h, t => w * (1f - t * 0.92f), 3, R(0.4f, 1.3f), 0.3f, 0.25f);
                float a = R(0, 360);
                float d = R(0f, 0.09f);
                Vector3 pos = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * d, 0, Mathf.Sin(a * Mathf.Deg2Rad) * d);
                mb.Append(blade, pos, Quaternion.Euler(0, a + 90f + R(-30, 30), 0) * Quaternion.Euler(R(-12, 12), 0, 0), Vector3.one);
            }
            return mb;
        }

        /// <summary>Flower stem with two leaves, 0.3 m tall, on the origin.</summary>
        public static MeshBuilder FlowerStem(int seed)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var path = new List<Vector3>();
            float bend = R(-0.04f, 0.04f);
            for (int i = 0; i <= 5; i++)
            {
                float t = i / 5f;
                path.Add(new Vector3(bend * t * t, t * 0.3f, bend * 0.5f * t * t));
            }
            var mb = Tube(path, (t, a) => Mathf.Lerp(0.007f, 0.004f, t), 6, p => Mathf.Lerp(0.4f, 1f, p.y / 0.3f), false, true);
            for (int i = 0; i < 2; i++)
            {
                var leaf = Blade(R(0.08f, 0.12f), t => 0.035f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f)), 5, R(0.8f, 1.6f), 0.25f, 0.5f);
                mb.Append(leaf, new Vector3(0, R(0.02f, 0.1f), 0), Quaternion.Euler(0, i * 180f + R(-30, 30), 0) * Quaternion.Euler(R(15, 35), 0, 0), Vector3.one);
            }
            return mb;
        }

        /// <summary>Flower head (petals + centre), centred on the origin, about 0.12 m across.</summary>
        public static MeshBuilder Blossom(int seed, int petals = 6, float petalLength = 0.06f)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var mb = new MeshBuilder();
            for (int i = 0; i < petals; i++)
            {
                var petal = Blade(petalLength * R(0.9f, 1.1f), t => petalLength * 0.65f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 0.95f + 0.05f))), 0.6f), 5, R(0.3f, 0.6f), 0.35f, 0.7f);
                // Petal blades start upright: tip them outward so they open like a cup.
                mb.Append(petal, Vector3.zero, Quaternion.Euler(0, i * 360f / petals + R(-8, 8), 0) * Quaternion.Euler(R(35, 50), 0, 0), Vector3.one);
            }
            var centre = Blob(seed, 0.15f, 1, 0.3f, 0.3f);
            mb.Append(centre, new Vector3(0, 0.005f, 0), Quaternion.identity, new Vector3(0.035f, 0.025f, 0.035f));
            return mb;
        }

        /// <summary>Weathered standing stone in real size, centred on the origin.</summary>
        public static MeshBuilder StandingStone(Vector3 size, int seed, float taper = 0.8f)
        {
            float minDim = Mathf.Min(size.x, Mathf.Min(size.y, size.z));
            var mb = RoundedBox(size, minDim * 0.3f, 3, 8);
            var off = new Vector3(seed * 1.9f, seed * 0.7f, seed * 2.3f);
            for (int i = 0; i < mb.Count; i++)
            {
                Vector3 p = mb.V[i];
                float t = Mathf.InverseLerp(-size.y * 0.5f, size.y * 0.5f, p.y);
                float k = Mathf.Lerp(1.05f, taper, t);
                p.x *= k; p.z *= k;
                Vector3 q = p / Mathf.Max(0.3f, minDim) * 1.3f + off;
                float d = Noise.Fbm3(q, 3, seed) * 0.16f + (Noise.Ridged3(q * 1.7f, 2, seed + 2) - 0.5f) * 0.08f;
                p += mb.N[i] * d * minDim;
                mb.V[i] = p;
                mb.AO[i] = Mathf.Lerp(0.45f, 1f, Smooth(0f, 0.35f, t)) * (1f - Mathf.Clamp01(-d * 4f) * 0.3f);
            }
            mb.RecalcNormals();
            return mb;
        }

        /// <summary>A cluster of hexagonal crystal shards, about 0.5 m tall, centred on the origin. Flat shaded.</summary>
        public static MeshBuilder Crystal(int seed)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var mb = new MeshBuilder();
            for (int s = 0; s < 5; s++)
            {
                float len = s == 0 ? 0.5f : R(0.22f, 0.36f), rad = s == 0 ? 0.08f : R(0.04f, 0.06f);
                var shard = new MeshBuilder();
                var ring0 = new Vector3[6]; var ring1 = new Vector3[6];
                for (int j = 0; j < 6; j++)
                {
                    float a = j * Mathf.PI / 3f;
                    ring0[j] = new Vector3(Mathf.Cos(a) * rad, 0, Mathf.Sin(a) * rad);
                    ring1[j] = ring0[j] * 0.9f + Vector3.up * len * 0.72f;
                }
                Vector3 tip = Vector3.up * len, bottom = Vector3.down * 0.06f;
                for (int j = 0; j < 6; j++)
                {
                    int k = (j + 1) % 6;
                    FlatQuad(shard, ring0[j], ring1[j], ring1[k], ring0[k]);
                    FlatTri(shard, ring1[j], tip, ring1[k], len * 0.4f);
                    FlatTri(shard, ring0[j], ring0[k], bottom, len * 0.4f);
                }
                Quaternion rot = s == 0 ? Quaternion.Euler(R(-6, 6), 0, R(-6, 6)) : Quaternion.Euler(R(-50, 50), R(0, 360), R(-50, 50));
                Vector3 pos = s == 0 ? new Vector3(0, -0.22f, 0) : new Vector3(R(-0.06f, 0.06f), -0.2f, R(-0.06f, 0.06f));
                mb.Append(shard, pos, rot, Vector3.one);
            }
            return mb;
        }

        static void FlatTri(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, float centreY)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            Vector3 centroid = (a + b + c) / 3f;
            // Face away from the middle of the shard.
            Vector3 outward = new Vector3(centroid.x, centroid.y - centreY, centroid.z);
            if (Vector3.Dot(n, outward) < 0) n = -n;
            mb.Tri(mb.Add(a, n), mb.Add(b, n), mb.Add(c, n));
        }

        static void FlatQuad(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            Vector3 mid = (a + b + c + d) / 4f;
            if (Vector3.Dot(n, new Vector3(mid.x, 0, mid.z)) < 0) n = -n;
            int i0 = mb.Add(a, n), i1 = mb.Add(b, n), i2 = mb.Add(c, n), i3 = mb.Add(d, n);
            mb.Quad(i0, i1, i2, i3);
        }

        /// <summary>Ground: a grid of size x size metres centred on the origin, heights from a function.</summary>
        public static MeshBuilder Terrain(float size, int cells, Func<float, float, float> height, Func<float, float, float> ao)
        {
            var mb = new MeshBuilder();
            float step = size / cells;
            for (int j = 0; j <= cells; j++)
            for (int i = 0; i <= cells; i++)
            {
                float x = -size / 2f + i * step, z = -size / 2f + j * step;
                float hx = height(x + step, z) - height(x - step, z);
                float hz = height(x, z + step) - height(x, z - step);
                var n = new Vector3(-hx, 2f * step, -hz).normalized;
                mb.Add(new Vector3(x, height(x, z), z), n, ao(x, z));
            }
            int w = cells + 1;
            for (int j = 0; j < cells; j++)
            for (int i = 0; i < cells; i++)
            {
                int a = j * w + i;
                mb.Quad(a, a + w, a + w + 1, a + 1);
            }
            return mb;
        }

        // ------------------------------------------------------------------ animals

        /// <summary>A hare-like forest animal, facing +Z, standing on the origin (fur body only; eyes are separate).</summary>
        public static MeshBuilder Hare(int seed)
        {
            var mb = new MeshBuilder();
            void Part(Vector3 pos, Vector3 size, Vector3 euler, int s, float lump = 0.08f)
                => mb.Append(Blob(seed * 7 + s, lump, 2, 0f, 0.35f, 1.4f), pos, Quaternion.Euler(euler), size);

            Part(new Vector3(0, 0.21f, -0.02f), new Vector3(0.34f, 0.3f, 0.46f), new Vector3(-8, 0, 0), 1);       // body
            Part(new Vector3(0, 0.37f, 0.22f), new Vector3(0.21f, 0.2f, 0.25f), new Vector3(10, 0, 0), 2);        // head
            Part(new Vector3(0, 0.34f, 0.33f), new Vector3(0.1f, 0.09f, 0.1f), Vector3.zero, 3, 0.04f);           // muzzle
            Part(new Vector3(-0.055f, 0.55f, 0.17f), new Vector3(0.06f, 0.24f, 0.03f), new Vector3(-18, 0, 12), 4, 0.05f);  // ears
            Part(new Vector3(0.055f, 0.55f, 0.17f), new Vector3(0.06f, 0.24f, 0.03f), new Vector3(-18, 0, -12), 5, 0.05f);
            Part(new Vector3(-0.12f, 0.14f, -0.12f), new Vector3(0.12f, 0.2f, 0.24f), new Vector3(-20, 0, 0), 6); // haunches
            Part(new Vector3(0.12f, 0.14f, -0.12f), new Vector3(0.12f, 0.2f, 0.24f), new Vector3(-20, 0, 0), 7);
            Part(new Vector3(-0.1f, 0.025f, -0.02f), new Vector3(0.07f, 0.05f, 0.18f), Vector3.zero, 8, 0.03f);   // hind feet
            Part(new Vector3(0.1f, 0.025f, -0.02f), new Vector3(0.07f, 0.05f, 0.18f), Vector3.zero, 9, 0.03f);
            Part(new Vector3(-0.07f, 0.08f, 0.15f), new Vector3(0.06f, 0.17f, 0.06f), Vector3.zero, 10, 0.03f);   // front legs
            Part(new Vector3(0.07f, 0.08f, 0.15f), new Vector3(0.06f, 0.17f, 0.06f), Vector3.zero, 11, 0.03f);
            Part(new Vector3(0, 0.27f, -0.25f), new Vector3(0.1f, 0.1f, 0.09f), Vector3.zero, 12, 0.2f);          // tail
            return mb;
        }

        /// <summary>A squat toad, facing -Z, on the origin (skin only; eyes are separate).</summary>
        public static MeshBuilder Toad(int seed)
        {
            var mb = new MeshBuilder();
            void Part(Vector3 pos, Vector3 size, Vector3 euler, int s, float lump = 0.12f)
                => mb.Append(Blob(seed * 5 + s, lump, 2, 0.3f, 0.4f, 2.4f), pos, Quaternion.Euler(euler), size);
            Part(new Vector3(0, 0.17f, 0.02f), new Vector3(0.5f, 0.3f, 0.48f), new Vector3(8, 0, 0), 1);
            Part(new Vector3(-0.12f, 0.3f, -0.12f), new Vector3(0.15f, 0.12f, 0.15f), Vector3.zero, 2, 0.05f);     // eye bumps
            Part(new Vector3(0.12f, 0.3f, -0.12f), new Vector3(0.15f, 0.12f, 0.15f), Vector3.zero, 3, 0.05f);
            Part(new Vector3(-0.25f, 0.09f, 0.1f), new Vector3(0.16f, 0.13f, 0.32f), new Vector3(0, 25, 0), 4);    // hind legs
            Part(new Vector3(0.25f, 0.09f, 0.1f), new Vector3(0.16f, 0.13f, 0.32f), new Vector3(0, -25, 0), 5);
            Part(new Vector3(-0.16f, 0.06f, -0.2f), new Vector3(0.07f, 0.12f, 0.07f), Vector3.zero, 6, 0.05f);     // front legs
            Part(new Vector3(0.16f, 0.06f, -0.2f), new Vector3(0.07f, 0.12f, 0.07f), Vector3.zero, 7, 0.05f);
            return mb;
        }

        // ------------------------------------------------------------------ runtime shapes (cached)

        static Mesh bird, branch, sphere;

        /// <summary>A crow, wings spread along X, facing +Z, about 0.6 m wingspan.</summary>
        public static Mesh Bird()
        {
            if (bird != null) return bird;
            var mb = new MeshBuilder();
            mb.Append(Blob(3, 0.05f, 2, 0f, 0.3f), new Vector3(0, 0, 0), Quaternion.identity, new Vector3(0.1f, 0.09f, 0.26f));
            mb.Append(Blob(4, 0.05f, 1, 0f, 0.2f), new Vector3(0, 0.03f, 0.13f), Quaternion.identity, new Vector3(0.08f, 0.08f, 0.09f));
            var beak = Lathe(new[] { new Vector2(0.018f, 0), new Vector2(0, 0.06f) }, 6);
            mb.Append(beak, new Vector3(0, 0.025f, 0.17f), Quaternion.Euler(90, 0, 0), Vector3.one);
            for (int side = -1; side <= 1; side += 2)
            {
                var wing = Blade(0.3f, t => Mathf.Lerp(0.15f, 0.05f, t), 4, 0.25f, 0.1f, 0.6f);
                // Blade grows along +Y with its width on X: turn the width to Z (chord), then the length out to the side, swept back.
                var rot = Quaternion.Euler(0, 15f * side, 0) * Quaternion.Euler(0, 0, -90f * side) * Quaternion.Euler(0, 90, 0);
                mb.Append(wing, new Vector3(side * 0.03f, 0.01f, 0.02f), rot, Vector3.one);
            }
            var tail = Blade(0.14f, t => Mathf.Lerp(0.04f, 0.1f, t), 2, 0.1f, 0.05f, 0.7f);
            mb.Append(tail, new Vector3(0, 0, -0.1f), Quaternion.Euler(-95, 0, 0), Vector3.one);
            bird = mb.ToMesh("Crow");
            return bird;
        }

        /// <summary>A knobbly branch in Unity's cylinder space (radius 0.5, y from -1 to 1), tapering to the top.</summary>
        public static Mesh ReachingBranch()
        {
            if (branch != null) return branch;
            var path = new List<Vector3>();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                path.Add(new Vector3(Noise.Perlin3(new Vector3(t * 3, 0, 0), 5) * 0.6f, -1f + 2f * t, Noise.Perlin3(new Vector3(0, t * 3, 0), 6) * 0.6f));
            }
            var mb = Tube(path, (t, a) => Mathf.Lerp(0.5f, 0.12f, t) * (1f + 0.25f * Noise.Perlin3(new Vector3(Mathf.Cos(a) * 2, t * 9, Mathf.Sin(a) * 2), 7)), 8, null, true, true);
            branch = mb.ToMesh("Reaching Branch");
            return branch;
        }

        /// <summary>Sphere, radius 0.5, with vertex colours (for the NTD shader).</summary>
        public static Mesh SphereMesh()
        {
            if (sphere != null) return sphere;
            sphere = Sphere(2).ToMesh("NTD Sphere");
            return sphere;
        }
    }
}
