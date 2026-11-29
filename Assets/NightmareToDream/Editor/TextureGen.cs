using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace NightmareToDream.EditorTools
{
    /// <summary>
    /// Generates the tileable surface textures (albedo + normal map) as PNGs in
    /// Assets/NightmareToDream/Textures. Albedo maps are "detail" maps centred on mid grey,
    /// so the colours set by Themeable keep their tuned brightness; alpha holds smoothness.
    /// Every texture also gets crevice shading worked out from its height map (cracks and gaps
    /// darken, ridges catch a little light), which is most of what makes a surface read as real.
    /// Menu: Whispering Woods > Regenerate textures.
    /// </summary>
    public static class TextureGen
    {
        public const string Dir = "Assets/NightmareToDream/Textures";

        /// <summary>Raise this when the generators change, so the next scene build regenerates every texture.</summary>
        const int Version = 2;
        static string VersionFile => Dir + "/.version";   // hidden from Unity (starts with a dot)

        public static readonly string[] Names =
            { "Bark", "Wood", "Planks", "Stone", "Masonry", "Ground", "Leaves", "Plaster", "Fabric", "Metal", "Roof", "Water", "Fur" };

        [MenuItem("Whispering Woods/Regenerate textures", priority = 30)]
        public static void RegenerateMenu()
        {
            GenerateAll(true);
            EditorUtility.DisplayDialog("Whispering Woods", "Textures regenerated in " + Dir + ".", "OK");
        }

        /// <summary>Writes any missing or outdated textures (all of them when force is true) and sets their import settings.</summary>
        public static void GenerateAll(bool force)
        {
            Directory.CreateDirectory(Dir);
            if (!File.Exists(VersionFile) || File.ReadAllText(VersionFile).Trim() != Version.ToString()) force = true;
            bool wrote = false;
            try
            {
                for (int k = 0; k < Names.Length; k++)
                {
                    var name = Names[k];
                    if (!force && File.Exists(AlbedoPath(name)) && File.Exists(NormalPath(name))) continue;
                    EditorUtility.DisplayProgressBar("Whispering Woods", "Generating texture: " + name, (k + 0.5f) / Names.Length);
                    var t = Generate(name);
                    t.Save(AlbedoPath(name), NormalPath(name));
                    wrote = true;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            File.WriteAllText(VersionFile, Version.ToString());
            if (wrote) AssetDatabase.Refresh();
            foreach (var name in Names)
            {
                Configure(AlbedoPath(name), false);
                Configure(NormalPath(name), true);
            }
        }

        public static string AlbedoPath(string name) => $"{Dir}/{name}.png";
        public static string NormalPath(string name) => $"{Dir}/{name}_Normal.png";

        static void Configure(string path, bool normal)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType == type && imp.anisoLevel == 8 && imp.sRGBTexture == !normal && imp.maxTextureSize >= 2048 && imp.mipMapsPreserveCoverage == false) return;
            imp.textureType = type;
            imp.sRGBTexture = !normal;
            imp.alphaSource = normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            imp.mipmapEnabled = true;
            imp.mipmapFilter = TextureImporterMipFilter.KaiserFilter;   // keeps detail sharper at a distance
            imp.mipMapsPreserveCoverage = false;
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 8;   // the ground and walls are seen at grazing angles in VR
            imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();
        }

        // ------------------------------------------------------------------ texture buffer

        class Tex
        {
            public readonly int N;
            public readonly float[] H;      // height 0..1
            public readonly Color[] C;      // albedo (gamma), a = smoothness
            public float normalStrength = 3f;
            public int blur;                // box-blur passes before saving (softens hard-edged splats)
            public float cavity = 0.5f;     // how much crevices darken (0 = off)
            public float ridges = 0.15f;    // how much raised edges lighten
            public int cavityRadius = 8;    // size of a "crevice" in pixels

            /// <summary>Pixels per unit of the original 512 px textures, so splat sizes scale with N.</summary>
            public float P => N / 512f;

            public Tex(int n)
            {
                N = n;
                H = new float[n * n];
                C = new Color[n * n];
            }

            public int Idx(int x, int y) => Wrap(y) * N + Wrap(x);
            public int Wrap(int v) { int m = v % N; return m < 0 ? m + N : m; }

            /// <summary>Run f(u, v, index) for every pixel, in parallel.</summary>
            public void Each(Action<float, float, int> f)
            {
                int n = N;
                Parallel.For(0, n, y =>
                {
                    for (int x = 0; x < n; x++) f((x + 0.5f) / n, (y + 0.5f) / n, y * n + x);
                });
            }

            void Blur()
            {
                var c2 = new Color[C.Length];
                var h2 = new float[H.Length];
                Parallel.For(0, N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        Color c = default; float h = 0f;
                        for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++)
                        {
                            int k = Idx(x + i, y + j);
                            c += C[k]; h += H[k];
                        }
                        c2[y * N + x] = c / 9f; h2[y * N + x] = h / 9f;
                    }
                });
                Array.Copy(c2, C, C.Length);
                Array.Copy(h2, H, H.Length);
            }

            /// <summary>Tileable box blur of a height field (two passes = close to a gaussian).</summary>
            float[] BlurHeight(float[] src, int r)
            {
                var a = (float[])src.Clone();
                var b = new float[a.Length];
                float inv = 1f / (2 * r + 1);
                for (int pass = 0; pass < 2; pass++)
                {
                    Parallel.For(0, N, y =>
                    {
                        float sum = 0f;
                        for (int i = -r; i <= r; i++) sum += a[y * N + Wrap(i)];
                        for (int x = 0; x < N; x++)
                        {
                            b[y * N + x] = sum * inv;
                            sum += a[y * N + Wrap(x + r + 1)] - a[y * N + Wrap(x - r)];
                        }
                    });
                    Parallel.For(0, N, x =>
                    {
                        float sum = 0f;
                        for (int i = -r; i <= r; i++) sum += b[Wrap(i) * N + x];
                        for (int y = 0; y < N; y++)
                        {
                            a[y * N + x] = sum * inv;
                            sum += b[Wrap(y + r + 1) * N + x] - b[Wrap(y - r) * N + x];
                        }
                    });
                }
                return a;
            }

            /// <summary>Darkens crevices and lightens ridges, from the height map.</summary>
            void ShadeCavities()
            {
                if (cavity <= 0f && ridges <= 0f) return;
                var low = BlurHeight(H, Mathf.Max(1, cavityRadius));
                double sq = 0;
                for (int i = 0; i < H.Length; i++) { float d = H[i] - low[i]; sq += d * d; }
                float sigma = Mathf.Max(1e-5f, Mathf.Sqrt((float)(sq / H.Length)));
                Parallel.For(0, H.Length, i =>
                {
                    float k = (H[i] - low[i]) / sigma;
                    float shade = k < 0f ? 1f + Mathf.Max(k, -3f) * cavity * 0.16f : 1f + Mathf.Min(k, 3f) * ridges * 0.12f;
                    var c = C[i];
                    C[i] = new Color(c.r * shade, c.g * shade, c.b * shade, c.a * Mathf.Lerp(1f, shade, 0.5f));
                });
            }

            public void Save(string albedoPath, string normalPath)
            {
                for (int b = 0; b < blur; b++) Blur();
                ShadeCavities();
                // Centre the albedo on mid grey so it only adds detail on top of the material colour.
                double sum = 0;
                for (int i = 0; i < C.Length; i++) sum += C[i].r * 0.3 + C[i].g * 0.59 + C[i].b * 0.11;
                float k = 0.5f / Mathf.Max(0.01f, (float)(sum / C.Length));
                var albedo = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var px = new Color32[C.Length];
                for (int i = 0; i < C.Length; i++)
                {
                    var c = C[i];
                    px[i] = new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), Mathf.Clamp01(c.a));
                }
                albedo.SetPixels32(px);
                File.WriteAllBytes(albedoPath, albedo.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(albedo);

                // Normals from a 3x3 Sobel filter (smoother than plain differences).
                var normal = new Texture2D(N, N, TextureFormat.RGBA32, false);
                float s = normalStrength * N / 512f * 0.25f;
                Parallel.For(0, N, y =>
                {
                    for (int x = 0; x < N; x++)
                    {
                        float tl = H[Idx(x - 1, y + 1)], t = H[Idx(x, y + 1)], tr = H[Idx(x + 1, y + 1)];
                        float l = H[Idx(x - 1, y)], r = H[Idx(x + 1, y)];
                        float bl = H[Idx(x - 1, y - 1)], b = H[Idx(x, y - 1)], br = H[Idx(x + 1, y - 1)];
                        float dx = ((tr + 2f * r + br) - (tl + 2f * l + bl)) * s;
                        float dy = ((tl + 2f * t + tr) - (bl + 2f * b + br)) * s;
                        var n = new Vector3(-dx, -dy, 1f).normalized;
                        px[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                    }
                });
                normal.SetPixels32(px);
                File.WriteAllBytes(normalPath, normal.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(normal);
            }

            /// <summary>
            /// Paints a shape centred at (cx, cy) pixels. shape(lx, ly) returns coverage height (> 0 inside)
            /// in the shape's rotated local frame (lx along the angle, |lx| up to radius, |ly| up to
            /// halfWidth). Higher shapes cover lower ones.
            /// </summary>
            public void Splat(float cx, float cy, float radius, float angle, Func<float, float, float> shape, Func<float, float, float, Color> color, float baseHeight, float halfWidth = -1f)
            {
                float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
                if (halfWidth < 0f) halfWidth = radius;
                // Bounding box of the rotated rectangle (much smaller than a square for thin shapes).
                int ex = Mathf.CeilToInt(Mathf.Abs(ca) * radius + Mathf.Abs(sa) * halfWidth) + 1;
                int ey = Mathf.CeilToInt(Mathf.Abs(sa) * radius + Mathf.Abs(ca) * halfWidth) + 1;
                int x0 = Mathf.FloorToInt(cx), y0 = Mathf.FloorToInt(cy);
                for (int y = y0 - ey; y <= y0 + ey; y++)
                for (int x = x0 - ex; x <= x0 + ex; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float lx = dx * ca + dy * sa, ly = -dx * sa + dy * ca;
                    float cover = shape(lx, ly);
                    if (cover <= 0f) continue;
                    float h = baseHeight + cover;
                    int i = Idx(x, y);
                    if (h <= H[i]) continue;
                    H[i] = h;
                    C[i] = color(lx, ly, cover);
                }
            }
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));
        static Color Grey(float g, float a) => new Color(g, g, g, a);
        static Color Mul(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        static Color WithA(Color c, float a) { c.a = a; return c; }
        static Color Rgb(float r, float g, float b) => new Color(r, g, b, 0f);
        static float WrapD(float d) => d - Mathf.Round(d);

        static Tex Generate(string name)
        {
            switch (name)
            {
                case "Bark": return Bark();
                case "Wood": return Wood();
                case "Planks": return Planks();
                case "Stone": return Stone();
                case "Masonry": return Masonry();
                case "Ground": return Ground();
                case "Leaves": return Leaves();
                case "Plaster": return Plaster();
                case "Fabric": return Fabric();
                case "Metal": return Metal();
                case "Roof": return Roof();
                case "Water": return Water();
                case "Fur": return Fur();
            }
            throw new ArgumentException(name);
        }

        // ------------------------------------------------------------------ generators

        /// <summary>Furrowed bark: long vertical plates split by deep furrows, cross-cracks, fibres, moss and lichen.</summary>
        static Tex Bark()
        {
            var t = new Tex(1024) { normalStrength = 8f, cavity = 1f, ridges = 0.3f, cavityRadius = 12 };
            t.Each((u, v, i) =>
            {
                // Domain warp so the furrows wander like real bark.
                float wu = u + Noise.Fbm(u, v, 3, 2, 3, 11) * 0.05f + Noise.Fbm(u, v, 16, 6, 2, 17) * 0.006f;
                float wv = v + Noise.Fbm(u, v, 2, 3, 2, 18) * 0.03f;
                Noise.Worley(wu, wv, 8, 3, 12, out float f1, out float f2, out float id, 0.9f);
                float edge = f2 - f1;
                float plate = Smooth(0.0f, 0.22f, edge);                  // 0 in a furrow, 1 on a plate
                float crown = Mathf.Sqrt(Smooth(0f, 0.7f, edge));          // plates are rounded on top
                // Cracks across the plates (iso-lines of noise stretched vertically run sideways).
                float cross = Smooth(0.86f, 0.97f, Noise.Ridged(wu, wv, 6, 36, 2, 19)) * Smooth(0.2f, 0.7f, Noise.Fbm(u, v, 8, 8, 2, 20) + 0.5f);
                float fibres = Noise.Fbm(wu, v, 128, 6, 3, 14);            // long vertical fibres
                float fine = Noise.Fbm(u, v, 96, 96, 3, 21);
                float flake = Smooth(0.55f, 0.75f, Noise.Fbm(u, v, 24, 10, 3, 22) + 0.5f) * plate;   // loose flakes stand proud

                float h = plate * (0.5f + 0.3f * crown + 0.1f * (id - 0.5f)) - 0.18f * cross * plate
                          + 0.05f * fibres + 0.035f * fine + 0.05f * flake;

                float tone = Mathf.Lerp(0.2f, 0.5f, plate) + 0.1f * crown + 0.08f * (id - 0.5f) + 0.05f * fibres + 0.04f * fine - 0.14f * cross + 0.06f * flake;
                // Furrows are a warm red-brown; plate tops weather to grey.
                var deep = Rgb(tone * 1.2f, tone * 0.9f, tone * 0.72f);
                var top = Rgb(tone * 1.04f, tone * 1.0f, tone * 0.95f);
                var c = Color.Lerp(deep, top, plate);
                // Moss grows in the furrows and in patches.
                float mossField = Noise.Fbm(u, v, 4, 3, 4, 15);
                float moss = Smooth(0.0f, 0.35f, mossField) * (1f - plate * 0.65f);
                c = Color.Lerp(c, Rgb(0.33f, 0.43f, 0.2f) * (0.75f + 0.5f * (fine * 0.5f + 0.5f)), moss * 0.65f);
                // Lichen rosettes on the plates.
                Noise.Worley(u, v, 14, 14, 16, out float l1, out _, out float lid);
                float lichen = lid < 0.16f ? Smooth(0.45f, 0.25f, l1 + fine * 0.15f) * plate : 0f;
                c = Color.Lerp(c, Rgb(0.72f, 0.75f, 0.63f), lichen * 0.75f);
                h += lichen * 0.03f + moss * 0.04f;

                t.H[i] = h;
                c.a = Mathf.Lerp(0.12f, 0.55f, plate) * (1f - moss * 0.5f) * (1f - lichen * 0.4f);
                t.C[i] = c;
            });
            return t;
        }

        struct Knot { public float u, v, r; }

        static Knot[] Knots(int seed, int count, float rMin, float rMax)
        {
            var rng = new System.Random(seed);
            var k = new Knot[count];
            for (int i = 0; i < count; i++)
                k[i] = new Knot { u = (float)rng.NextDouble(), v = (float)rng.NextDouble(), r = rMin + (float)rng.NextDouble() * (rMax - rMin) };
            return k;
        }

        /// <summary>Grain lines bend around knots; returns the v offset, the knot core (0..1) and its rings.</summary>
        static float KnotWarp(float u, float v, Knot[] knots, out float core)
        {
            float off = 0f;
            core = 0f;
            foreach (var k in knots)
            {
                float du = WrapD(u - k.u), dv = WrapD(v - k.v);
                float d = Mathf.Sqrt(du * du * 0.12f + dv * dv) / k.r;   // stretched along the grain (u)
                off -= Mathf.Sign(dv) * k.r * 0.8f * Mathf.Exp(-d * d * 0.7f);
                float dc = Mathf.Sqrt(du * du * 0.6f + dv * dv) / (k.r * 0.35f);
                core = Mathf.Max(core, Smooth(1.1f, 0.6f, dc));
            }
            return off;
        }

        static float WoodGrain(float u, float v, int seed, out float fibre, out float pores)
        {
            float warp = Noise.Fbm(u, v, 2, 4, 3, seed) * 0.1f;
            float rings = (v + warp) * 16f + Noise.Fbm(u, v, 1, 2, 2, seed + 1) * 1.5f;
            float band = Mathf.Abs(Mathf.Sin(rings * Mathf.PI));
            band = Mathf.Pow(band, 3f);
            fibre = Noise.Fbm(u, v + warp, 4, 220, 3, seed + 2);
            // Open pores: short dark dashes along the grain, mostly in the early (soft) wood.
            Noise.Worley(u, v + warp, 22, 260, seed + 3, out float p1, out _, out float pid);
            pores = pid < 0.35f ? Smooth(0.3f, 0.12f, p1) * (0.4f + 0.6f * (1f - band)) : 0f;
            return band;
        }

        static Tex Wood()
        {
            var knots = Knots(23, 3, 0.03f, 0.05f);
            var t = new Tex(1024) { normalStrength = 2.5f, cavity = 0.5f, ridges = 0.1f, cavityRadius = 4 };
            t.Each((u, v, i) =>
            {
                float kv = v + KnotWarp(u, v, knots, out float core);
                float band = WoodGrain(u, kv, 21, out float fibre, out float pores);
                float knotRings = Mathf.Pow(Mathf.Abs(Mathf.Sin(core * 9f)), 2f) * core;
                t.H[i] = 0.4f * (1f - band) + 0.2f * fibre - 0.12f * pores - 0.1f * core;
                float tone = Mathf.Lerp(0.6f, 0.44f, band) + fibre * 0.06f + Noise.Fbm(u, v, 3, 3, 2, 22) * 0.06f - pores * 0.12f;
                tone *= 1f - 0.45f * core + 0.15f * knotRings;
                t.C[i] = new Color(tone * 1.1f, tone, tone * 0.84f, Mathf.Lerp(0.75f, 0.55f, band) * (1f - pores * 0.5f));
            });
            return t;
        }

        static Tex Planks()
        {
            const int rows = 5;
            var t = new Tex(1024) { normalStrength = 4f, cavity = 0.8f, ridges = 0.15f, cavityRadius = 6 };
            int n = t.N;
            t.Each((u, v, i) =>
            {
                int row = Mathf.FloorToInt(v * rows);
                float fv = v * rows - row;
                float offset = Noise.Rand(row, 0, 0, 31);
                float pu = u + offset;
                int plank = Mathf.FloorToInt(pu);
                float fu = pu - plank;
                int pid = row * 7 + ((plank % 2) + 2) % 2;
                float rnd = Noise.Rand(pid, row, 1, 32);

                // One knot on most planks.
                float ku = Noise.Rand(pid, row, 2, 35), kvp = 0.25f + 0.5f * Noise.Rand(pid, row, 3, 35);
                float kdu = WrapD(fu - ku), kdv = (fv - kvp) / rows;
                float kd = Mathf.Sqrt(kdu * kdu * 0.15f + kdv * kdv) / 0.035f;
                float hasKnot = rnd > 0.3f ? 1f : 0f;
                float kvOff = -Mathf.Sign(kdv) * 0.03f * Mathf.Exp(-kd * kd * 0.7f) * hasKnot;
                float core = Smooth(0.45f, 0.25f, Mathf.Sqrt(kdu * kdu * 0.6f + kdv * kdv) / 0.035f) * hasKnot;

                float band = WoodGrain(u + rnd * 3f, v + rnd * 5f + kvOff, 33, out float fibre, out float pores);
                float edgeV = Mathf.Min(fv, 1f - fv) * n / rows;     // pixels to the row edge
                float edgeU = Mathf.Min(fu, 1f - fu) * n;            // pixels to the plank end
                float edgePx = Mathf.Min(edgeV, edgeU);
                float gap = Smooth(1f, 5f, edgePx);
                float bevel = Smooth(0f, 12f, edgePx);
                // Nails near both plank ends.
                float nail = 0f;
                foreach (float nu in new[] { 0.025f, 0.975f })
                foreach (float nv in new[] { 0.3f, 0.7f })
                {
                    float dx = (fu - nu) * n, dy = (fv - nv) * n / rows;
                    nail = Mathf.Max(nail, Smooth(4.5f, 2.5f, Mathf.Sqrt(dx * dx + dy * dy)));
                }
                // Wear: edges and the middle of the walkway are rubbed lighter and smoother.
                float wear = Smooth(10f, 2f, edgePx) * 0.5f + Smooth(0.2f, 0.6f, Noise.Fbm(u, v, 3, 2, 3, 36) + 0.5f) * 0.3f;

                t.H[i] = gap * (0.55f + 0.25f * bevel + 0.12f * (1f - band) + 0.08f * fibre - 0.06f * pores - 0.05f * core) - 0.1f * nail;
                float tone = (Mathf.Lerp(0.6f, 0.46f, band) + fibre * 0.05f - pores * 0.1f) * (0.82f + 0.3f * rnd);
                tone *= 1f - 0.4f * core;
                tone *= 1f + 0.12f * wear;
                var c = new Color(tone * 1.1f, tone, tone * 0.84f);
                c = Color.Lerp(c, Rgb(0.25f, 0.24f, 0.24f), nail * 0.9f);
                c = Color.Lerp(Grey(0.1f, 0), c, gap);
                c.a = Mathf.Lerp(0.1f, 0.65f, gap) * (0.7f + 0.3f * Noise.Fbm(u, v, 6, 6, 2, 34)) * (1f + 0.3f * wear);
                t.C[i] = c;
            });
            return t;
        }

        /// <summary>Weathered rock: strata, cracks at two scales, mineral grains, pits, lichen and moss.</summary>
        static Tex Stone()
        {
            var t = new Tex(1024) { normalStrength = 5.5f, cavity = 0.9f, ridges = 0.25f, cavityRadius = 10 };
            t.Each((u, v, i) =>
            {
                float large = Noise.Fbm(u, v, 3, 3, 6, 41);
                float warp = Noise.Fbm(u, v, 4, 4, 3, 47) * 0.06f;
                Noise.Worley(u + warp, v, 3, 3, 42, out float f1, out float f2, out float id, 1f);
                float crack = Smooth(0f, 0.03f, f2 - f1);
                Noise.Worley(u + warp * 0.5f, v + warp, 9, 9, 48, out float g1, out float g2, out _, 1f);
                float smallCrack = Smooth(0f, 0.025f, g2 - g1) * 0.6f + 0.4f;
                // Sedimentary layers, gently folded.
                float strata = Mathf.Sin((v + Noise.Fbm(u, v, 2, 2, 3, 49) * 0.12f) * Mathf.PI * 14f) * 0.5f + 0.5f;
                Noise.Worley(u, v, 28, 28, 43, out float p1, out _, out float pid);
                float pit = pid < 0.3f ? Smooth(0.35f, 0f, p1) : 0f;
                // Mineral grains: tiny light and dark specks.
                Noise.Worley(u, v, 200, 200, 50, out float m1, out _, out float mid);
                float speck = Smooth(0.45f, 0.2f, m1);
                float grain = mid < 0.12f ? -speck : mid > 0.9f ? speck * 0.7f : 0f;
                float fine = Noise.Fbm(u, v, 64, 64, 3, 51);

                float h = 0.55f + 0.38f * large - 0.12f * (1f - crack) - 0.05f * (1f - smallCrack) - 0.12f * pit + 0.03f * strata + 0.04f * fine;
                float tone = 0.48f + 0.2f * large + 0.06f * (id - 0.5f) + 0.05f * strata + 0.05f * grain + 0.03f * fine;
                var c = new Color(tone, tone * 0.99f, tone * 1.02f);
                c = Mul(c, Mathf.Lerp(0.7f, 1f, crack) * Mathf.Lerp(0.85f, 1f, smallCrack) * (1f - 0.2f * pit));
                // Iron staining runs down from the cracks.
                float rust = Smooth(0.2f, 0.6f, Noise.Fbm(u, v, 6, 2, 3, 52) + 0.5f) * (1f - crack) * 0.6f;
                c = Color.Lerp(c, Rgb(0.55f, 0.42f, 0.32f), rust * 0.35f);
                Noise.Worley(u, v, 9, 9, 44, out float l1, out _, out float lid);
                float lichen = lid < 0.25f ? Smooth(0.45f, 0.2f, l1 + Noise.Fbm(u, v, 18, 18, 2, 45) * 0.15f) : 0f;
                c = Color.Lerp(c, Rgb(0.7f, 0.72f, 0.55f), lichen * 0.7f);
                float moss = Smooth(0.2f, 0.5f, Noise.Fbm(u, v, 2, 2, 4, 46));
                c = Color.Lerp(c, Rgb(0.36f, 0.44f, 0.27f), moss * 0.45f);
                t.H[i] = h + lichen * 0.02f + moss * 0.03f;
                c.a = Mathf.Lerp(0.3f, 0.7f, large * 0.5f + 0.5f) * (1f - lichen * 0.6f) * (1f - moss * 0.5f);
                t.C[i] = c;
            });
            return t;
        }

        /// <summary>Dressed stone blocks with chipped edges and tool marks, in deep sandy mortar.</summary>
        static Tex Masonry()
        {
            var t = new Tex(1024) { normalStrength = 6f, cavity = 1f, ridges = 0.25f, cavityRadius = 10 };
            t.Each((u, v, i) =>
            {
                // Stones are wider than tall: 4 across, 6 down. The edges are chipped by high-frequency warp.
                float cu = u + Noise.Fbm(u, v, 40, 40, 2, 53) * 0.006f, cv = v + Noise.Fbm(u, v, 40, 40, 2, 54) * 0.006f;
                Noise.Worley(cu, cv, 4, 6, 51, out float f1, out float f2, out float id, 0.75f);
                float edge = f2 - f1;
                float stone = Smooth(0.035f, 0.11f, edge);
                float rough = Noise.Fbm(u + id * 7f, v, 16, 16, 3, 52);
                float tool = Noise.Perlin(u * 60f + id * 13f, v * 6f, 60, 6, 55) * 0.5f + 0.5f;   // chisel strokes
                float pillow = Mathf.Sqrt(Smooth(0f, 0.6f, edge));
                float sand = Noise.Fbm(u, v, 160, 160, 2, 56);
                t.H[i] = stone * (0.55f + 0.3f * pillow + 0.1f * rough + 0.04f * tool) + (1f - stone) * (0.05f + 0.06f * sand);

                float tone = 0.4f + 0.2f * id + 0.07f * rough + 0.03f * tool;
                var c = new Color(tone * (1f + 0.08f * (id - 0.5f)), tone, tone * 0.95f);
                // Soot and damp darken some stones from below.
                float damp = Smooth(0.1f, 0.5f, Noise.Fbm(u, v, 3, 2, 4, 57) + 0.3f);
                c = Mul(c, 1f - 0.15f * damp);
                var mortar = Rgb(0.56f, 0.53f, 0.48f) * (0.85f + 0.2f * sand);
                float mossInJoint = Smooth(0.0f, 0.4f, Noise.Fbm(u, v, 5, 5, 3, 58)) * (1f - stone);
                mortar = Color.Lerp(mortar, Rgb(0.32f, 0.4f, 0.24f), mossInJoint * 0.7f);
                c = Color.Lerp(mortar, c, stone);
                c.a = Mathf.Lerp(0.1f, 0.5f, stone) * (1f - damp * 0.3f);
                t.C[i] = c;
            });
            return t;
        }

        static Tex Ground()
        {
            const int n = 1024;
            var t = new Tex(n) { normalStrength = 3f, blur = 1, cavity = 0.8f, ridges = 0.2f, cavityRadius = 6 };
            var grassMask = new float[n * n];
            t.Each((u, v, i) =>
            {
                float macro = Noise.Fbm(u, v, 3, 3, 4, 61);
                grassMask[i] = Smooth(-0.35f, 0.15f, macro);
                float mid = Noise.Fbm(u, v, 12, 12, 3, 62);
                float fine = Noise.Fbm(u, v, 64, 64, 2, 65);
                // Soil crumbs and clods.
                Noise.Worley(u, v, 90, 90, 66, out float c1, out float c2, out float cid);
                float clod = Smooth(0.0f, 0.35f, c2 - c1) * (0.4f + 0.6f * cid);
                Noise.Worley(u, v, 70, 70, 63, out float p1, out _, out float pid);
                float pebble = pid < 0.14f ? Smooth(0.42f, 0.0f, p1) : 0f;
                float pebbleDome = Mathf.Sqrt(pebble);
                t.H[i] = 0.2f + 0.05f * mid + 0.04f * fine + 0.04f * clod + 0.12f * pebbleDome;
                float tone = 0.45f + 0.05f * macro + 0.04f * mid + 0.03f * fine + 0.05f * clod;
                // Damp dark earth in hollows, dry light earth on the bumps.
                var c = Color.Lerp(Rgb(tone * 1.0f, tone * 0.9f, tone * 0.78f), Rgb(tone * 1.1f, tone * 1.02f, tone * 0.88f), Smooth(-0.2f, 0.3f, mid));
                var stoneC = Grey(0.42f + 0.18f * pid / 0.14f, 0) * (0.85f + 0.3f * pebbleDome);
                c = Color.Lerp(c, stoneC, Smooth(0f, 0.25f, pebble));
                // Patches of moss where the grass is thin.
                float moss = Smooth(0.15f, 0.4f, Noise.Fbm(u, v, 8, 8, 3, 67)) * (1f - grassMask[i]);
                c = Color.Lerp(c, Rgb(0.36f, 0.46f, 0.24f) * (0.8f + 0.4f * (fine * 0.5f + 0.5f)), moss * 0.6f);
                c.a = 0.2f + 0.35f * Smooth(0f, 0.25f, pebble);
                t.C[i] = c;
            });

            var rng = new System.Random(64);
            float R() => (float)rng.NextDouble();

            // Fallen leaves (oak-brown, ochre, a few red), with a midrib and side veins, mostly where there is less grass.
            Color[] leafColours = { Rgb(0.55f, 0.42f, 0.26f), Rgb(0.62f, 0.5f, 0.26f), Rgb(0.45f, 0.33f, 0.22f), Rgb(0.58f, 0.32f, 0.2f), Rgb(0.4f, 0.36f, 0.25f) };
            for (int k = 0; k < 1400; k++)
            {
                float x = R() * n, y = R() * n;
                if (grassMask[t.Idx((int)x, (int)y)] > 0.5f && R() < 0.8f) continue;
                float len = 9f + R() * 12f, wid = len * (0.35f + R() * 0.2f), a = R() * Mathf.PI * 2f;
                var leaf = leafColours[rng.Next(leafColours.Length)] * (0.8f + R() * 0.35f);
                float curl = R() * 0.06f;
                float bh = 0.25f + R() * 0.25f;
                float half = len * 0.5f;
                t.Splat(x, y, half + 2f, a, (lx, ly) =>
                {
                    float s = lx / len + 0.5f;
                    if (s <= 0f || s >= 1f) return lx < -half && lx > -half - 2f && Mathf.Abs(ly) < 0.6f ? 0.03f : 0f;   // stalk
                    float w = wid * 0.5f * Mathf.Pow(Mathf.Sin(s * Mathf.PI), 0.8f) * (1f + 0.15f * Mathf.Sin(s * 30f));   // lobed edge
                    float d = Mathf.Abs(ly) / w;
                    return d < 1f ? 0.06f * (1f - d * d) + 0.02f + curl * d * d : 0f;
                }, (lx, ly, cov) =>
                {
                    float s = lx / len + 0.5f;
                    // Midrib, and side veins angled towards the tip.
                    float sideLine = Mathf.Abs(Mathf.Repeat(s * 6f - Mathf.Abs(ly) / Mathf.Max(1f, wid) * 2f, 1f) - 0.5f) * 2f;   // 1 on a vein
                    float vein = Mathf.Abs(ly) < 0.6f ? 1f : Smooth(0.8f, 1f, sideLine) * 0.5f;
                    return WithA(Mul(leaf, 1f - 0.18f * vein), 0.35f);
                }, bh, wid * 0.6f + 1f);
            }

            // Pine needles.
            for (int k = 0; k < 900; k++)
            {
                float x = R() * n, y = R() * n, len = 10f + R() * 8f, a = R() * Mathf.PI * 2f;
                var col = Rgb(0.5f, 0.4f, 0.28f) * (0.8f + R() * 0.3f);
                t.Splat(x, y, len * 0.5f, a, (lx, ly) => Mathf.Abs(lx) < len * 0.5f && Mathf.Abs(ly) < 0.55f ? 0.05f : 0f,
                    (lx, ly, cov) => WithA(col, 0.4f), 0.35f + R() * 0.2f, 1.5f);
            }

            // Dense short grass, low contrast so it reads as turf rather than strokes.
            for (int k = 0; k < 160000; k++)
            {
                float x = R() * n, y = R() * n;
                if (R() > grassMask[t.Idx((int)x, (int)y)] * 0.9f + 0.1f) continue;
                float len = 6f + R() * 8f, wid = 1.2f + R() * 1f, a = R() * Mathf.PI * 2f;
                float tone = 0.44f + R() * 0.16f;
                float dry = R() < 0.15f ? 1f : 0f;   // a few dry yellow blades
                var blade = dry > 0f ? Rgb(tone * 1.15f, tone * 1.05f, tone * 0.7f) : Rgb(tone * 0.94f, tone * 1.06f, tone * 0.84f);
                float bh = 0.3f + R() * 0.25f;
                float halfLen = len * 0.5f;
                t.Splat(x, y, halfLen, a, (lx, ly) =>
                {
                    float s = lx / len + 0.5f;
                    if (s <= 0f || s >= 1f) return 0f;
                    float w = wid * 0.5f * (1f - s * 0.75f);
                    return Mathf.Abs(ly) < w ? 0.04f + 0.1f * s : 0f;
                }, (lx, ly, cov) => WithA(Mul(blade, 0.8f + cov * 1.1f), 0.4f), bh, wid);
            }

            // Twigs, some forked.
            for (int k = 0; k < 70; k++)
            {
                float x = R() * n, y = R() * n, len = 25f + R() * 40f, a = R() * Mathf.PI * 2f, bend = (R() - 0.5f) * 0.02f;
                float thick = 1.3f + R() * 1.2f;
                var bark = Rgb(0.42f, 0.36f, 0.3f) * (0.8f + R() * 0.3f);
                t.Splat(x, y, len * 0.5f, a, (lx, ly) =>
                {
                    if (Mathf.Abs(lx) > len * 0.5f) return 0f;
                    float d = Mathf.Abs(ly - bend * lx * lx);
                    return d < thick ? 0.12f * Mathf.Sqrt(1f - d / thick) + 0.02f : 0f;
                }, (lx, ly, cov) => WithA(Mul(bark, 0.75f + cov * 2f), 0.3f), 0.45f, thick + Mathf.Abs(bend) * len * len * 0.25f + 1f);
            }
            return t;
        }

        /// <summary>Overlapping leaves with serrated edges, a midrib and side veins; leaves deeper in the canopy are darker.</summary>
        static Tex Leaves()
        {
            const int n = 1024;
            var t = new Tex(n) { normalStrength = 4.5f, cavity = 0.9f, ridges = 0.15f, cavityRadius = 10 };
            t.Each((u, v, i) =>
            {
                t.H[i] = 0f;
                t.C[i] = Grey(0.08f + 0.05f * Noise.Fbm(u, v, 8, 8, 2, 71), 0.05f);
            });
            var rng = new System.Random(72);
            float R() => (float)rng.NextDouble();
            for (int k = 0; k < 4200; k++)
            {
                float x = R() * n, y = R() * n;
                float len = 40f + R() * 44f, wid = len * (0.36f + R() * 0.14f), a = R() * Mathf.PI * 2f;
                float bh = R() * 0.6f;
                float depth = Mathf.Lerp(0.55f, 1.05f, bh / 0.6f);   // lower leaves get less light
                float tone = (0.42f + R() * 0.36f) * depth;
                float hue = R();
                var leaf = Rgb(tone * (0.82f + hue * 0.25f), tone * 1.05f, tone * (0.78f - hue * 0.12f));
                float spots = R() < 0.15f ? 1f : 0f;
                int seed = k;
                float half = len * 0.5f;
                t.Splat(x, y, half + 3f, a, (lx, ly) =>
                {
                    float s = lx / len + 0.5f;
                    if (s <= 0f || s >= 1f) return lx < -half && lx > -half - 3f && Mathf.Abs(ly) < 0.8f ? 0.01f : 0f;   // stalk
                    float w = wid * 0.5f * Mathf.Pow(Mathf.Sin(s * Mathf.PI), 0.7f) * (1f - 0.25f * s);
                    w *= 1f - 0.06f * Mathf.Abs(Mathf.Sin(s * 48f));   // serrated edge
                    float d = Mathf.Abs(ly) / w;
                    if (d >= 1f) return 0f;
                    float rib = Mathf.Abs(ly) < 1f ? -0.03f : 0f;
                    float sideVein = Mathf.Abs(Mathf.Repeat(s * 9f - d * 1.2f, 1f) - 0.5f) < 0.05f ? -0.012f : 0f;
                    return 0.25f * Mathf.Sqrt(1f - d * d) + rib + sideVein + 0.01f;
                }, (lx, ly, cov) =>
                {
                    float s = lx / len + 0.5f;
                    float shade = Mathf.Lerp(0.65f, 1.1f, Mathf.Clamp01(cov * 4f));
                    if (Mathf.Abs(ly) < 1f) shade *= 1.18f;   // pale midrib
                    float w = wid * 0.5f * Mathf.Max(0.05f, Mathf.Pow(Mathf.Sin(Mathf.Clamp01(s) * Mathf.PI), 0.7f));
                    float d = Mathf.Clamp01(Mathf.Abs(ly) / w);
                    if (Mathf.Abs(Mathf.Repeat(s * 9f - d * 1.2f, 1f) - 0.5f) < 0.05f) shade *= 1.08f;
                    var c = Mul(leaf, shade);
                    // Yellowing towards the tip and edge on some leaves, a few with dark spots.
                    c = Color.Lerp(c, Rgb(c.g * 1.05f, c.g * 0.95f, c.b * 0.6f), Smooth(0.75f, 1f, s) * Smooth(0.5f, 1f, d) * 0.4f);
                    if (spots > 0f && Noise.Rand(Mathf.FloorToInt(lx / 4f), Mathf.FloorToInt(ly / 4f), seed, 73) < 0.08f) c = Mul(c, 0.55f);
                    return WithA(c, 0.75f);
                }, bh, wid * 0.55f + 1f);
            }
            return t;
        }

        static Tex Plaster()
        {
            var t = new Tex(1024) { normalStrength = 1.8f, cavity = 0.7f, ridges = 0.15f, cavityRadius = 6 };
            t.Each((u, v, i) =>
            {
                float low = Noise.Fbm(u, v, 3, 3, 5, 81);
                float grain = Noise.Fbm(u, v, 96, 96, 2, 82);
                float trowel = Noise.Perlin(u * 6f, v * 18f, 6, 18, 83);
                float crack = Smooth(0.96f, 0.995f, Noise.Ridged(u, v, 3, 3, 3, 84)) * Smooth(0.1f, 0.4f, Noise.Fbm(u, v, 2, 2, 2, 85));
                float hairline = Smooth(0.985f, 0.998f, Noise.Ridged(u, v, 8, 8, 2, 87)) * Smooth(0.2f, 0.5f, Noise.Fbm(u, v, 3, 3, 2, 88));
                Noise.Worley(u, v, 220, 220, 89, out float s1, out _, out float sid);
                float sandGrain = Smooth(0.4f, 0.15f, s1) * (sid < 0.2f ? -1f : sid > 0.85f ? 0.6f : 0f);
                // Damp streaks running down the wall.
                float streak = Smooth(0.15f, 0.55f, Noise.Fbm(u, v, 24, 2, 3, 90) + 0.3f * Noise.Fbm(u, v, 2, 2, 2, 86));
                t.H[i] = 0.5f + 0.25f * low + 0.12f * grain + 0.08f * trowel - 0.3f * crack - 0.12f * hairline + 0.03f * sandGrain;
                float tone = 0.55f + 0.05f * low + 0.025f * grain - 0.25f * crack - 0.1f * hairline + 0.04f * sandGrain;
                float stain = Smooth(0.2f, 0.6f, Noise.Fbm(u, v, 2, 2, 4, 86));
                var c = new Color(tone, tone * 0.985f, tone * 0.955f);
                c = Mul(c, (1f - 0.12f * stain) * (1f - 0.08f * streak));
                c.a = 0.35f + 0.15f * grain;
                t.C[i] = c;
            });
            return t;
        }

        static Tex Fabric()
        {
            const int threads = 96;
            var t = new Tex(1024) { normalStrength = 3f, cavity = 0.5f, ridges = 0.1f, cavityRadius = 3 };
            t.Each((u, v, i) =>
            {
                float x = u * threads, y = v * threads;
                int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
                float fx = x - ix, fy = y - iy;
                bool warpUp = ((ix + iy) & 1) == 0;
                float warp = Mathf.Sin(fx * Mathf.PI), weft = Mathf.Sin(fy * Mathf.PI);
                float slubW = Noise.Fbm(u, (iy + 0.5f) / threads, 8, threads, 2, 91);
                float slubV = Noise.Fbm((ix + 0.5f) / threads, v, threads, 8, 2, 92);
                // Twisted fibres inside each thread.
                float twistW = Mathf.Sin((fx * 3f + y * 1.5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                float twistF = Mathf.Sin((fy * 3f + x * 1.5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                float hw = warp * (warpUp ? 1f : 0.55f), hf = weft * (warpUp ? 0.55f : 1f);
                bool showWarp = hw > hf;
                float fuzz = Noise.Fbm(u, v, 256, 256, 2, 95);
                t.H[i] = Mathf.Max(hw, hf) * (0.9f + 0.1f * (showWarp ? twistW : twistF)) + 0.05f * fuzz;
                float tone = 0.5f + (showWarp ? slubV : slubW) * 0.08f + Noise.Fbm(u, v, 128, 128, 1, 93) * 0.04f + fuzz * 0.03f;
                tone *= 0.78f + 0.22f * Mathf.Max(hw, hf);
                tone *= 1f - 0.06f * Smooth(0f, 1f, Noise.Fbm(u, v, 3, 3, 3, 94));
                t.C[i] = new Color(tone, tone, tone, 0.2f + 0.1f * Mathf.Max(hw, hf));
            });
            return t;
        }

        static Tex Metal()
        {
            var t = new Tex(1024) { normalStrength = 2.5f, cavity = 0.6f, ridges = 0.2f, cavityRadius = 8 };
            t.Each((u, v, i) =>
            {
                Noise.Worley(u, v, 12, 12, 101, out float f1, out _, out float id);
                float dent = -f1 * f1;
                Noise.Worley(u, v, 40, 40, 105, out float h1, out _, out _);
                float hammer = -h1 * h1 * 0.4f;
                float rustMask = Smooth(0.1f, 0.45f, Noise.Fbm(u, v, 4, 4, 5, 102));
                float rough = Noise.Fbm(u, v, 64, 64, 2, 103);
                float brushed = Noise.Fbm(u, v, 2, 256, 2, 106);   // fine polishing lines
                float pitting = rustMask * Smooth(0.2f, 0.5f, Noise.Fbm(u, v, 96, 96, 2, 107) + 0.3f);
                t.H[i] = 0.5f + 0.35f * dent + 0.12f * hammer + 0.15f * rustMask * rough + 0.02f * brushed - 0.06f * pitting;
                float tone = 0.5f + 0.06f * id + 0.03f * rough + 0.03f * brushed;
                var c = new Color(tone, tone, tone * 1.02f);
                // Tarnish gathers where it is hard to polish.
                c = Mul(c, 1f - 0.12f * Smooth(0.0f, -0.3f, dent));
                var rust = Color.Lerp(Rgb(0.62f, 0.4f, 0.26f), Rgb(0.45f, 0.26f, 0.16f), pitting) * (0.85f + 0.3f * rough);
                c = Color.Lerp(c, rust, rustMask * 0.8f);
                c.a = Mathf.Lerp(0.9f, 0.12f, rustMask) * (0.85f + 0.15f * brushed);
                t.C[i] = c;
            });
            var rng = new System.Random(104);
            float R() => (float)rng.NextDouble();
            float p = t.P;
            for (int k = 0; k < 640; k++)
            {
                float x = R() * t.N, y = R() * t.N, len = (20f + R() * 80f) * p, a = R() * Mathf.PI;
                float w = 0.5f + R() * 0.5f;
                t.Splat(x, y, len * 0.5f, a, (lx, ly) => Mathf.Abs(lx) < len * 0.5f && Mathf.Abs(ly) < w ? 0.02f : 0f,
                    (lx, ly, cov) => new Color(0.64f, 0.64f, 0.66f, 0.95f), 0.5f, w + 1f);
            }
            return t;
        }

        static Tex Roof()
        {
            const int rows = 7;
            var t = new Tex(1024) { normalStrength = 6f, cavity = 0.9f, ridges = 0.2f, cavityRadius = 8 };
            int n = t.N;
            t.Each((u, v, i) =>
            {
                int row = Mathf.FloorToInt(v * rows);
                float fv = v * rows - row;                     // 0 = thick lower edge of the row
                float offset = (row & 1) * 0.5f / 9f + Noise.Rand(row, 0, 0, 111) * 0.02f;
                float pu = (u + offset) * 9f;
                int col = Mathf.FloorToInt(pu);
                float fu = pu - col;
                float rnd = Noise.Rand(((col % 9) + 9) % 9, row, 0, 112);
                // Slates have slightly ragged lower edges and corners.
                float rag = Noise.Fbm(u, v, 60, 8, 2, 115) * 0.04f;
                float edge = Mathf.Min(fu, 1f - fu) * n / 9f;
                float gap = Smooth(0.8f, 3.5f, edge) * Smooth(0f, 0.025f, fv + rag);
                float grain = Noise.Fbm(u * 1f + rnd, v, 3, 128, 2, 113);
                float layers = Smooth(0.6f, 0.8f, Noise.Fbm(u + rnd, v, 8, 48, 2, 116) + 0.5f);   // flaked layers
                float bottom = Smooth(0f, 0.06f, fv);              // shadowed lip where the row above overlaps
                t.H[i] = gap * (Mathf.Lerp(0.85f, 0.3f, fv) + 0.06f * grain + 0.08f * rnd - 0.04f * layers);
                float tone = (0.46f + 0.22f * rnd + 0.05f * grain + 0.04f * layers) * Mathf.Lerp(0.55f, 1f, bottom);
                float moss = Smooth(0.25f, 0.55f, Noise.Fbm(u, v, 3, 3, 4, 114)) * fv;
                float lichen = Smooth(0.75f, 0.85f, Noise.Fbm(u, v, 12, 12, 3, 117) + 0.4f);
                var c = new Color(tone * 1.04f, tone, tone * 0.92f);
                c = Color.Lerp(c, Rgb(0.36f, 0.42f, 0.28f), moss * 0.55f);
                c = Color.Lerp(c, Rgb(0.7f, 0.68f, 0.5f), lichen * 0.5f);
                c = Color.Lerp(Grey(0.1f, 0f), c, gap);
                c.a = 0.35f * gap * (1f - moss * 0.5f);
                t.C[i] = c;
            });
            return t;
        }

        static Tex Water()
        {
            var t = new Tex(1024) { normalStrength = 1.6f, cavity = 0f, ridges = 0f };
            t.Each((u, v, i) =>
            {
                float a = Noise.Fbm(u, v, 5, 5, 6, 121);
                float b = Noise.Ridged(u, v, 8, 12, 4, 122);
                float ripple = Noise.Fbm(u, v, 40, 40, 2, 123);
                t.H[i] = 0.6f * a + 0.25f * b + 0.05f * ripple;
                float tone = 0.5f + 0.04f * a;
                t.C[i] = new Color(tone, tone, tone, 1f);
            });
            return t;
        }

        static Tex Fur()
        {
            const int n = 1024;
            var t = new Tex(n) { normalStrength = 3f, cavity = 0.8f, ridges = 0.1f, cavityRadius = 6 };
            t.Each((u, v, i) =>
            {
                t.H[i] = 0f;
                t.C[i] = Grey(0.22f + 0.05f * Noise.Fbm(u, v, 8, 8, 2, 131), 0.05f);
            });
            var rng = new System.Random(132);
            float R() => (float)rng.NextDouble();
            for (int k = 0; k < 110000; k++)
            {
                float x = R() * n, y = R() * n;
                // Hairs lie in clumps that share a direction.
                float flow = Noise.Fbm(x / n, y / n, 3, 3, 2, 133) * 0.6f + Noise.Fbm(x / n, y / n, 16, 16, 1, 134) * 0.25f;
                float a = Mathf.PI * 0.5f + flow + (R() - 0.5f) * 0.3f;
                float len = 18f + R() * 30f, wid = 0.9f + R() * 1.0f;
                float tone = 0.42f + R() * 0.4f;
                float tip = R() < 0.3f ? 1.25f : 1f;   // some guard hairs have lighter tips
                float bh = R() * 0.5f;
                float half = len * 0.5f;
                t.Splat(x, y, half, a, (lx, ly) =>
                {
                    float s = lx / len + 0.5f;
                    if (s <= 0f || s >= 1f) return 0f;
                    float w = wid * (1f - s * 0.75f);
                    return Mathf.Abs(ly) < w ? 0.05f + 0.2f * s : 0f;
                }, (lx, ly, cov) =>
                {
                    float s = lx / len + 0.5f;
                    return WithA(Grey(tone * (0.65f + cov * 1.2f) * Mathf.Lerp(1f, tip, Smooth(0.7f, 1f, s)), 0f), 0.3f);
                }, bh, wid + 1f);
            }
            return t;
        }
    }
}
