using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Generated meshes for the Whispering Woods animals: four-legged animals (fox, deer, unicorn)
    /// in separate parts so legs and head can move, and the owls (Pip and the wild ones).
    /// All face +Z and stand on the origin.
    /// </summary>
    public static class AnimalMeshes
    {
        /// <summary>Proportions of a four-legged animal, in metres.</summary>
        public struct Build
        {
            public float shoulder;     // height of the back
            public float length;       // body length
            public float width;        // body width
            public float depth;        // body depth (top to belly)
            public float legRadius;
            public float neckLength;
            public float neckTilt;     // degrees forward from upright
            public float headSize;
            public float muzzle;       // muzzle length
            public float ear;          // ear length
            public int tail;           // 0 horse, 1 bushy fox, 2 short deer
            public bool mane;
            public bool antlers;
            public int seed;

            public float Hip => shoulder - depth * 0.45f;
            public Vector3 NeckBase => new Vector3(0, shoulder - depth * 0.1f, length * 0.42f);
        }

        public static Build Fox => new Build { shoulder = 0.42f, length = 0.62f, width = 0.2f, depth = 0.22f, legRadius = 0.028f, neckLength = 0.16f, neckTilt = 50f, headSize = 0.15f, muzzle = 0.12f, ear = 0.09f, tail = 1, seed = 11 };
        public static Build Deer => new Build { shoulder = 0.95f, length = 0.95f, width = 0.3f, depth = 0.36f, legRadius = 0.035f, neckLength = 0.42f, neckTilt = 30f, headSize = 0.2f, muzzle = 0.14f, ear = 0.13f, tail = 2, antlers = true, seed = 21 };
        public static Build Unicorn => new Build { shoulder = 1.45f, length = 1.45f, width = 0.48f, depth = 0.62f, legRadius = 0.065f, neckLength = 0.7f, neckTilt = 32f, headSize = 0.32f, muzzle = 0.26f, ear = 0.14f, tail = 0, mane = true, seed = 31 };

        static MeshBuilder Blob(int seed, float lump = 0.05f) => MeshFactory.Blob(seed, lump, 2, 0f, 0.35f, 1.3f);

        /// <summary>Torso and tail, in body space (origin on the ground under the body centre).</summary>
        public static MeshBuilder Torso(Build b)
        {
            var mb = new MeshBuilder();
            float cy = b.shoulder - b.depth * 0.5f;
            mb.Append(Blob(b.seed), new Vector3(0, cy, 0), Quaternion.identity, new Vector3(b.width, b.depth, b.length));
            mb.Append(Blob(b.seed + 1), new Vector3(0, cy + b.depth * 0.05f, b.length * 0.3f), Quaternion.identity, new Vector3(b.width * 1.05f, b.depth * 1.05f, b.length * 0.45f)); // chest
            mb.Append(Blob(b.seed + 2), new Vector3(0, cy + b.depth * 0.04f, -b.length * 0.3f), Quaternion.identity, new Vector3(b.width * 1.08f, b.depth, b.length * 0.42f)); // haunch
            // Upper legs blend into the body.
            foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
                mb.Append(Blob(b.seed + 3), new Vector3(x * b.width * 0.3f, b.Hip + b.depth * 0.05f, z * b.length * 0.33f), Quaternion.identity,
                    new Vector3(b.legRadius * 3.2f, b.depth * 0.6f, b.legRadius * 3.6f));

            Vector3 root = new Vector3(0, cy + b.depth * 0.3f, -b.length * 0.5f);
            switch (b.tail)
            {
                case 0: // flowing horse tail
                {
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 8; i++)
                    {
                        float t = i / 8f;
                        path.Add(root + new Vector3(Mathf.Sin(t * 2.2f) * 0.05f, -t * b.shoulder * 0.62f + Mathf.Sin(t * Mathf.PI) * 0.08f, -0.08f - t * 0.22f));
                    }
                    mb.Append(MeshFactory.Tube(path, (t, a) => Mathf.Lerp(0.06f, 0.11f, Mathf.Sin(t * Mathf.PI * 0.8f)) * (1f + 0.15f * Mathf.Sin(a * 5f + t * 9f)), 10), Matrix4x4.identity);
                    break;
                }
                case 1: // bushy fox tail
                {
                    var path = new List<Vector3>();
                    for (int i = 0; i <= 8; i++)
                    {
                        float t = i / 8f;
                        path.Add(root + new Vector3(0, -t * 0.12f + Mathf.Sin(t * Mathf.PI) * 0.06f, -t * 0.42f));
                    }
                    mb.Append(MeshFactory.Tube(path, (t, a) => Mathf.Sin(Mathf.Lerp(0.15f, 1f, t) * Mathf.PI) * 0.075f + 0.02f, 10), Matrix4x4.identity);
                    break;
                }
                default: // short deer tail
                    mb.Append(Blob(b.seed + 4), root + new Vector3(0, -0.02f, -0.04f), Quaternion.Euler(-30, 0, 0), new Vector3(0.08f, 0.12f, 0.06f));
                    break;
            }
            return mb;
        }

        /// <summary>Neck, head, ears (and mane, antlers), in neck space: origin at the neck base.</summary>
        public static MeshBuilder NeckHead(Build b)
        {
            var mb = new MeshBuilder();
            Quaternion tilt = Quaternion.Euler(b.neckTilt, 0, 0);
            Vector3 top = tilt * Vector3.up * b.neckLength;
            float r0 = b.width * 0.36f, r1 = b.headSize * 0.42f;
            mb.Append(MeshFactory.Tube(new List<Vector3> { Vector3.zero, top * 0.5f, top }, (t, a) => Mathf.Lerp(r0, r1, t), 12), Matrix4x4.identity);

            // Head: skull plus a muzzle pointing forward and slightly down.
            Vector3 head = top + new Vector3(0, b.headSize * 0.15f, b.headSize * 0.1f);
            mb.Append(Blob(b.seed + 10, 0.04f), head, Quaternion.identity, new Vector3(b.headSize * 0.8f, b.headSize * 0.85f, b.headSize));
            Vector3 snout = head + Quaternion.Euler(28, 0, 0) * Vector3.forward * (b.headSize * 0.4f + b.muzzle * 0.5f);
            mb.Append(Blob(b.seed + 11, 0.03f), snout, Quaternion.Euler(28, 0, 0), new Vector3(b.headSize * 0.5f, b.headSize * 0.45f, b.muzzle + b.headSize * 0.3f));

            foreach (float s in new[] { -1f, 1f })
            {
                var ear = MeshFactory.Lathe(new[] { new Vector2(0, 0), new Vector2(0.4f, 0.1f), new Vector2(0.3f, 0.6f), new Vector2(0, 1f) }, 8);
                mb.Append(ear, head + new Vector3(s * b.headSize * 0.26f, b.headSize * 0.32f, -b.headSize * 0.12f),
                    Quaternion.Euler(-15, 0, -s * 22f), new Vector3(b.ear * 0.55f, b.ear, b.ear * 0.3f));
            }

            if (b.antlers)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 a0 = head + new Vector3(s * b.headSize * 0.18f, b.headSize * 0.38f, 0);
                    var main = new List<Vector3> { a0, a0 + new Vector3(s * 0.06f, 0.12f, -0.02f), a0 + new Vector3(s * 0.12f, 0.24f, 0.02f), a0 + new Vector3(s * 0.14f, 0.34f, 0.08f) };
                    mb.Append(MeshFactory.Tube(main, (t, a) => Mathf.Lerp(0.016f, 0.006f, t), 6), Matrix4x4.identity);
                    var tine = new List<Vector3> { a0 + new Vector3(s * 0.09f, 0.18f, 0f), a0 + new Vector3(s * 0.08f, 0.26f, 0.08f) };
                    mb.Append(MeshFactory.Tube(tine, (t, a) => Mathf.Lerp(0.01f, 0.005f, t), 5), Matrix4x4.identity);
                }
            }
            return mb;
        }

        /// <summary>The mane along the neck and a forelock, in neck space (a separate mesh so it can be coloured).</summary>
        public static MeshBuilder Mane(Build b)
        {
            var mb = new MeshBuilder();
            Quaternion tilt = Quaternion.Euler(b.neckTilt, 0, 0);
            Vector3 top = tilt * Vector3.up * b.neckLength;
            float r0 = b.width * 0.36f;
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f;
                Vector3 p = Vector3.Lerp(Vector3.zero, top, t) + tilt * new Vector3(0, 0, -r0 * 0.9f) + Vector3.up * 0.04f;
                mb.Append(Blob(b.seed + 20 + i, 0.15f), p, Quaternion.Euler(b.neckTilt - 20, 0, 0), new Vector3(0.08f, 0.2f, 0.16f));
            }
            Vector3 head = top + new Vector3(0, b.headSize * 0.15f, b.headSize * 0.1f);
            mb.Append(Blob(b.seed + 30, 0.15f), head + new Vector3(0, b.headSize * 0.42f, b.headSize * 0.2f), Quaternion.identity, new Vector3(0.12f, 0.08f, 0.16f));
            return mb;
        }

        /// <summary>Where the eyes sit, in neck space.</summary>
        public static Vector3 EyePosition(Build b, float side)
        {
            Vector3 top = Quaternion.Euler(b.neckTilt, 0, 0) * Vector3.up * b.neckLength;
            Vector3 head = top + new Vector3(0, b.headSize * 0.15f, b.headSize * 0.1f);
            return head + new Vector3(side * b.headSize * 0.36f, b.headSize * 0.12f, b.headSize * 0.22f);
        }

        /// <summary>Where the horn grows from, and its direction, in neck space.</summary>
        public static void HornBase(Build b, out Vector3 pos, out Quaternion rot)
        {
            Vector3 top = Quaternion.Euler(b.neckTilt, 0, 0) * Vector3.up * b.neckLength;
            Vector3 head = top + new Vector3(0, b.headSize * 0.15f, b.headSize * 0.1f);
            pos = head + new Vector3(0, b.headSize * 0.38f, b.headSize * 0.25f);
            rot = Quaternion.Euler(38, 0, 0);
        }

        /// <summary>One leg hanging from the hip (origin) to the hoof (y = -hip), with a slight knee bend.</summary>
        public static MeshBuilder Leg(Build b, bool front)
        {
            float h = b.Hip;
            float knee = front ? 0.03f : -0.05f;
            var path = new List<Vector3> { Vector3.zero, new Vector3(0, -h * 0.5f, knee), new Vector3(0, -h * 0.88f, 0), new Vector3(0, -h, 0.01f) };
            var mb = MeshFactory.Tube(path, (t, a) =>
            {
                float r = Mathf.Lerp(b.legRadius * 1.5f, b.legRadius * 0.75f, Mathf.Clamp01(t * 1.6f));
                if (t > 0.85f) r = b.legRadius * 1.05f; // hoof / paw
                return r;
            }, 8);
            return mb;
        }

        /// <summary>A spiralled horn along +Y, length 1 (scale it).</summary>
        public static MeshBuilder Horn()
        {
            var profile = new List<Vector2>();
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                profile.Add(new Vector2(Mathf.Lerp(0.07f, 0.004f, t) * (1f + 0.12f * Mathf.Sin(t * 50f)), t));
            }
            profile.Add(new Vector2(0, 1f));
            return MeshFactory.Lathe(profile, 10);
        }

        /// <summary>An owl, sitting upright, facing +Z, about 0.3 m tall (body only; eyes and wings are separate).</summary>
        public static MeshBuilder OwlBody(int seed)
        {
            var mb = new MeshBuilder();
            mb.Append(Blob(seed, 0.06f), new Vector3(0, 0.12f, 0), Quaternion.identity, new Vector3(0.17f, 0.22f, 0.15f));       // body
            mb.Append(Blob(seed + 1, 0.04f), new Vector3(0, 0.26f, 0.01f), Quaternion.identity, new Vector3(0.15f, 0.12f, 0.13f)); // head
            foreach (float s in new[] { -1f, 1f })
            {
                var tuft = MeshFactory.Lathe(new[] { new Vector2(0, 0), new Vector2(0.4f, 0.2f), new Vector2(0, 1f) }, 6);
                mb.Append(tuft, new Vector3(s * 0.045f, 0.3f, 0f), Quaternion.Euler(-10, 0, -s * 25f), new Vector3(0.05f, 0.06f, 0.025f));
                mb.Append(Blob(seed + 3, 0.02f), new Vector3(s * 0.035f, 0.265f, 0.055f), Quaternion.identity, new Vector3(0.06f, 0.06f, 0.02f)); // face discs
            }
            var beak = MeshFactory.Lathe(new[] { new Vector2(0.012f, 0), new Vector2(0, 0.03f) }, 6);
            mb.Append(beak, new Vector3(0, 0.25f, 0.07f), Quaternion.Euler(110, 0, 0), Vector3.one);
            foreach (float s in new[] { -1f, 1f })
                mb.Append(Blob(seed + 5, 0.03f), new Vector3(s * 0.035f, 0.005f, 0.04f), Quaternion.identity, new Vector3(0.03f, 0.015f, 0.05f)); // feet
            return mb;
        }

        /// <summary>One owl wing, root at the origin, folding down along -Y and outwards along +X.</summary>
        public static MeshBuilder OwlWing()
        {
            var w = MeshFactory.Blade(0.17f, t => Mathf.Lerp(0.09f, 0.03f, t) * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 0.9f + 0.1f)))), 4, 0.15f, 0.1f, 0.6f);
            var mb = new MeshBuilder();
            mb.Append(w, Vector3.zero, Quaternion.Euler(0, 90, 180), Vector3.one);
            return mb;
        }
    }
}
