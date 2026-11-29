using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Placeholder sounds generated in code, so the game has audio before any
    /// sound files exist. Replace any of these with real AudioClips later.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        static readonly System.Random rng = new System.Random(7);

        static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);
        static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

        static AudioClip Make(string name, float seconds, Func<float, float> f, bool loopCrossfade = false)
        {
            if (cache.TryGetValue(name, out var c) && c != null) return c;
            int n = Mathf.CeilToInt(seconds * Rate);
            int fade = loopCrossfade ? Rate / 2 : 0;
            var data = new float[n + fade];
            for (int i = 0; i < data.Length; i++) data[i] = f(i / (float)Rate);
            var outData = new float[n];
            for (int i = 0; i < n; i++)
            {
                float v = data[i];
                if (i < fade) { float k = i / (float)fade; v = v * k + data[n + i] * (1f - k); }
                outData[i] = Mathf.Clamp(v, -1f, 1f);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(outData, 0);
            cache[name] = clip;
            return clip;
        }

        public static AudioClip Heartbeat => Make("Heartbeat", 1f, t =>
        {
            float a = Thump(t), b = Thump(t - 0.28f) * 0.7f;
            return (a + b) * 0.9f;
        });

        static float Thump(float t) => t < 0f ? 0f : Sin(50f, t) * Mathf.Exp(-t * 16f) + Sin(90f, t) * 0.3f * Mathf.Exp(-t * 30f);

        public static AudioClip Footstep
        {
            get
            {
                float lp = 0f;
                return Make("Footstep", 0.3f, t =>
                {
                    lp += (Noise() - lp) * 0.25f;
                    float env = Mathf.Exp(-t * 18f) * Mathf.Clamp01(t * 200f);
                    float crunch = Noise() * Mathf.Exp(-t * 40f) * 0.3f;
                    return (lp * 2.2f + crunch) * env;
                });
            }
        }

        public static AudioClip Wind
        {
            get
            {
                float lp = 0f;
                return Make("Wind", 8f, t =>
                {
                    lp += (Noise() - lp) * 0.02f;
                    float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / 8f);
                    return lp * 4f * swell;
                }, true);
            }
        }

        public static AudioClip Crow => Make("Crow", 1.2f, t =>
        {
            float v = 0f;
            for (int k = 0; k < 3; k++)
            {
                float s = t - k * 0.36f;
                if (s < 0f || s > 0.26f) continue;
                float f = 620f - s * 700f;
                float saw = 2f * ((f * s) % 1f) - 1f;
                float env = Mathf.Sin(Mathf.PI * s / 0.26f);
                v += (saw * 0.6f + Noise() * 0.4f) * env;
            }
            return v * 0.7f;
        });

        public static AudioClip Chime => Make("Chime", 1.6f, t =>
        {
            float e = Mathf.Exp(-t * 3f);
            return (Sin(880f, t) + Sin(1320f, t) * 0.6f + Sin(1760f, t) * 0.4f + Sin(2640f, t) * 0.2f) * 0.3f * e;
        });

        public static AudioClip Pop => Make("Pop", 0.12f, t => Sin(1500f - t * 6000f, t) * Mathf.Exp(-t * 40f) * 0.6f);

        public static AudioClip Chirp => Make("Chirp", 0.4f, t =>
        {
            float s = t % 0.2f;
            return s < 0.12f ? Sin(1400f + s * 9000f, s) * Mathf.Sin(Mathf.PI * s / 0.12f) * 0.4f : 0f;
        });

        public static AudioClip Drone => Make("Drone", 6f, t =>
            (Sin(55f, t) * 0.5f + Sin(58.3f, t) * 0.4f + Sin(110.5f, t) * 0.15f) * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * t / 3f)), true);

        public static AudioClip Tick => Make("Tick", 1f, t => t < 0.02f ? Noise() * (1f - t / 0.02f) * 0.5f : 0f);

        public static AudioClip Alarm => Make("Alarm", 1.4f, t =>
        {
            float cycle = t % 0.2f;
            return t < 0.8f && cycle < 0.1f ? Mathf.Sign(Sin(1000f, t)) * 0.18f : 0f;
        });

        public static AudioClip Splash
        {
            get
            {
                float lp = 0f;
                return Make("Splash", 0.8f, t =>
                {
                    lp += (Noise() - lp) * 0.3f;
                    float bubbles = Sin(400f + 300f * Mathf.Sin(t * 40f), t) * 0.2f;
                    return (lp + bubbles) * Mathf.Exp(-t * 5f);
                });
            }
        }

        /// <summary>Calm dream music, 100 bpm, 4 chords, loops every 9.6 s.</summary>
        public static AudioClip DreamMusic => Make("DreamMusic", 9.6f, t =>
        {
            float[][] chords =
            {
                new[] { 261.6f, 329.6f, 392.0f, 493.9f },
                new[] { 220.0f, 261.6f, 329.6f, 392.0f },
                new[] { 174.6f, 220.0f, 261.6f, 329.6f },
                new[] { 196.0f, 246.9f, 293.7f, 392.0f },
            };
            int ci = Mathf.Min(3, (int)(t / 2.4f));
            float local = t - ci * 2.4f;
            var ch = chords[ci];
            float pad = 0f;
            foreach (var f in ch) pad += Sin(f, t) * 0.08f;
            pad *= Mathf.Clamp01(local * 2f) * Mathf.Clamp01((2.4f - local) * 2f) * 0.7f + 0.3f;
            float beat = 0.3f;
            int step = (int)(local / beat);
            float st = local - step * beat;
            float note = ch[step % 4] * 2f;
            float arp = Sin(note, st) * Mathf.Exp(-st * 8f) * 0.12f;
            float kick = st < 0.15f && step % 2 == 0 ? Sin(70f - st * 200f, st) * Mathf.Exp(-st * 25f) * 0.35f : 0f;
            return pad + arp + kick;
        });

        public const float DreamBpm = 100f;

        /// <summary>The nightmare self's own breathing: a slow in-and-out through the mouth, 4 s loop.</summary>
        public static AudioClip Breathing
        {
            get
            {
                float lp = 0f, lp2 = 0f;
                return Make("Breathing", 4f, t =>
                {
                    lp += (Noise() - lp) * 0.18f;
                    lp2 += (lp - lp2) * 0.35f;
                    float env;
                    if (t < 1.4f) env = Mathf.Sin(Mathf.PI * t / 1.4f) * 0.6f;
                    else if (t < 1.6f) env = 0f;
                    else if (t < 3.6f) env = Mathf.Sin(Mathf.PI * (t - 1.6f) / 2f);
                    else env = 0f;
                    return (lp2 * 3f + (lp - lp2) * 0.8f) * env * 0.8f;
                }, true);
            }
        }

        /// <summary>One heavy hoof striking soft ground.</summary>
        public static AudioClip Hoof
        {
            get
            {
                float lp = 0f;
                return Make("Hoof", 0.35f, t =>
                {
                    lp += (Noise() - lp) * 0.12f;
                    float thud = Sin(70f - t * 60f, t) * Mathf.Exp(-t * 22f);
                    float click = Noise() * Mathf.Exp(-t * 90f) * 0.25f;
                    return (thud * 0.9f + lp * 2f * Mathf.Exp(-t * 14f) + click) * Mathf.Clamp01(t * 400f);
                });
            }
        }

        /// <summary>An owl's two-note hoot. Pitched down in the nightmare, it sounds like something else.</summary>
        public static AudioClip Hoot => Make("Hoot", 1.4f, t =>
        {
            float v = 0f;
            float[] starts = { 0f, 0.45f }, lens = { 0.28f, 0.6f }, freqs = { 420f, 380f };
            for (int k = 0; k < 2; k++)
            {
                float start = starts[k], len = lens[k], f = freqs[k];
                float s = t - start;
                if (s < 0f || s > len) continue;
                float env = Mathf.Sin(Mathf.PI * s / len);
                float vib = 1f + 0.015f * Mathf.Sin(s * 30f);
                v += (Sin(f * vib, s) + 0.2f * Sin(f * 2f * vib, s)) * env * env;
            }
            return v * 0.45f;
        });

        /// <summary>A fox's short yip.</summary>
        public static AudioClip Yip => Make("Yip", 0.5f, t =>
        {
            float v = 0f;
            for (int k = 0; k < 2; k++)
            {
                float s = t - k * 0.2f;
                if (s < 0f || s > 0.14f) continue;
                float f = 900f + 700f * Mathf.Sin(Mathf.PI * s / 0.14f);
                float env = Mathf.Sin(Mathf.PI * s / 0.14f);
                v += (Sin(f, s) * 0.6f + Sin(f * 1.5f, s) * 0.25f + Noise() * 0.1f) * env;
            }
            return v * 0.5f;
        });

        /// <summary>A soft, low snort (the shadow / the unicorn).</summary>
        public static AudioClip Snort
        {
            get
            {
                float lp = 0f;
                return Make("Snort", 0.9f, t =>
                {
                    lp += (Noise() - lp) * 0.25f;
                    float env = t < 0.08f ? t / 0.08f : Mathf.Exp(-(t - 0.08f) * 4f);
                    return (lp * 2.5f + Sin(110f, t) * 0.2f) * env;
                });
            }
        }

        /// <summary>A music-box tine: a sine with an inharmonic shimmer and a long decay.</summary>
        static float Tine(float f, float s)
        {
            if (s < 0f) return 0f;
            float e = Mathf.Exp(-s * 2.6f);
            return (Sin(f, s) + 0.35f * Sin(f * 2.76f, s) * Mathf.Exp(-s * 7f) + 0.12f * Sin(f * 5.4f, s) * Mathf.Exp(-s * 14f)) * e;
        }

        static float Midi(int n) => 440f * Mathf.Pow(2f, (n - 69) / 12f);

        /// <summary>
        /// The music box's waltz in D major, 3/4 at 120 bpm, 16 bars (24 s loop).
        /// In the nightmare the same clip is played warped and stuttering (see MusicBox).
        /// </summary>
        public static AudioClip Waltz => Make("Waltz", 24f, t =>
        {
            // Melody, one entry per beat (0 = hold).
            int[] melody =
            {
                74, 0, 78,  81, 0, 0,  79, 78, 76,  78, 0, 0,
                76, 0, 79,  83, 0, 0,  81, 79, 78,  76, 0, 0,
                74, 0, 78,  81, 0, 86,  85, 83, 81,  83, 0, 79,
                78, 76, 74,  76, 0, 73,  74, 0, 0,  74, 0, 0,
            };
            // Chord per bar: root, third, fifth (one octave and more below the tune).
            int[][] chords =
            {
                new[] { 50, 54, 57 }, new[] { 50, 54, 57 }, new[] { 45, 49, 52 }, new[] { 50, 54, 57 },
                new[] { 45, 49, 52 }, new[] { 43, 47, 50 }, new[] { 45, 49, 52 }, new[] { 45, 49, 52 },
                new[] { 50, 54, 57 }, new[] { 50, 54, 57 }, new[] { 45, 49, 52 }, new[] { 43, 47, 50 },
                new[] { 50, 54, 57 }, new[] { 45, 49, 52 }, new[] { 50, 54, 57 }, new[] { 50, 54, 57 },
            };
            const float beat = 0.5f;
            int b = Mathf.Min(melody.Length - 1, (int)(t / beat));
            float v = 0f;
            // Ringing notes: sum the last few struck tines.
            for (int k = 0; k < 4; k++)
            {
                int i = b - k;
                if (i < 0) break;
                if (melody[i] > 0) v += Tine(Midi(melody[i]), t - i * beat) * 0.32f;
            }
            for (int k = 0; k < 3; k++)
            {
                int i = b - k;
                if (i < 0) break;
                int bb = i / 3, pos = i % 3;
                var c = chords[Mathf.Min(15, bb)];
                float s = t - i * beat;
                if (pos == 0) v += Tine(Midi(c[0] + 12), s) * 0.22f;
                else { v += Tine(Midi(c[1] + 12), s) * 0.1f; v += Tine(Midi(c[2] + 12), s) * 0.1f; }
            }
            return v * 0.8f;
        });
    }
}
