using System;
using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Placeholder sounds generated in code, so the game has audio before any
    /// sound files exist. Replace any of these with real AudioClips later.
    ///
    /// Recovery: when the audio output changes (on Quest this can happen when the microphone starts
    /// for the whistle), Unity stops every playing sound and can lose the samples of clips made with
    /// AudioClip.Create, which left the game silent. On that event the samples are written back into
    /// every clip and every sound that should be playing (KeepPlaying) is started again.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float[]> samples = new Dictionary<string, float[]>();
        static readonly HashSet<AudioSource> keepPlaying = new HashSet<AudioSource>();

        static ProceduralAudio()
        {
            AudioSettings.OnAudioConfigurationChanged += Recover;
        }

        /// <summary>This source should be playing (a loop or music): it is restarted after an audio reset.</summary>
        public static void KeepPlaying(AudioSource s) { if (s != null) keepPlaying.Add(s); }

        /// <summary>This source was stopped on purpose: don't restart it after an audio reset.</summary>
        public static void LetStop(AudioSource s) { if (s != null) keepPlaying.Remove(s); }

        /// <summary>How many times the audio output changed during this run, and when it last did (for AudioCheck).</summary>
        public static int ConfigChanges { get; private set; }
        public static float LastConfigChange { get; private set; }

        /// <summary>Restores every generated sound and restarts what should be playing (AudioCheck's restart).</summary>
        public static void RecoverNow() => Restore(false);

        static void Recover(bool deviceWasChanged)
        {
            ConfigChanges++;
            LastConfigChange = Time.realtimeSinceStartup;
            Restore(deviceWasChanged);
        }

        static void Restore(bool deviceWasChanged)
        {
            int clips = 0, sources = 0;
            var gone = new List<string>();
            foreach (var kv in cache)
            {
                if (kv.Value == null) { gone.Add(kv.Key); continue; }
                if (samples.TryGetValue(kv.Key, out var d)) { kv.Value.SetData(d, 0); clips++; }
            }
            foreach (var k in gone) { cache.Remove(k); samples.Remove(k); }
            keepPlaying.RemoveWhere(s => s == null);
            foreach (var s in keepPlaying)
            {
                if (!s.isActiveAndEnabled || s.clip == null || s.isPlaying) continue;
                s.Play();
                sources++;
            }
            Debug.Log($"[NTD] Audio output changed (device changed: {deviceWasChanged}, output {AudioSettings.outputSampleRate} Hz): restored {clips} sounds, restarted {sources}.");
        }
        static readonly System.Random rng = new System.Random(7);

        static float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);
        static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

        // ---------- Real sound files ----------
        // A file in Assets/NightmareToDream/Resources/Audio/ replaces the generated sound with the same
        // name (e.g. "Wind.wav" replaces Wind). Slot names (see Slot below and Resources/Audio/README.md)
        // give one use of a shared sound its own file. With no files, everything sounds as before.
        static readonly Dictionary<string, AudioClip> files = new Dictionary<string, AudioClip>();

        /// <summary>The sound file Resources/Audio/&lt;name&gt;, or null if there is none.</summary>
        public static AudioClip File(string name)
        {
            if (files.TryGetValue(name, out var f)) return f;
            f = Resources.Load<AudioClip>("Audio/" + name);
            files[name] = f;
            return f;
        }

        public static bool HasFile(string name) => File(name) != null;

        /// <summary>
        /// One use of a sound. If Resources/Audio/&lt;slot&gt; exists it is used, played at its own pitch
        /// (unless keepPitch: the code's pitch carries meaning, e.g. a rising scale). Otherwise the
        /// generated fallback plays at fallbackPitch, exactly as before.
        /// </summary>
        static readonly Dictionary<string, AudioClip[]> variants = new Dictionary<string, AudioClip[]>();
        static readonly Dictionary<string, int> lastVariant = new Dictionary<string, int>();

        /// <summary>Resources/Audio/&lt;slot&gt;_1 .. _8, if any (e.g. Step_Nightmare_1..8).</summary>
        static AudioClip[] Variants(string slot)
        {
            if (variants.TryGetValue(slot, out var v)) return v;
            var list = new List<AudioClip>();
            for (int i = 1; i <= 8; i++) { var c = File(slot + "_" + i); if (c != null) list.Add(c); }
            v = list.ToArray(); variants[slot] = v; return v;
        }

        public static AudioClip Slot(string slot, AudioClip fallback, float fallbackPitch, out float pitch, bool keepPitch = false)
        {
            var vs = Variants(slot);
            if (vs.Length > 0)
            {
                // never the same take twice in a row, small pitch drift so steps don't sound machine-gunned
                lastVariant.TryGetValue(slot, out int last);
                int k = UnityEngine.Random.Range(0, vs.Length);
                if (vs.Length > 1 && k == last) k = (k + 1) % vs.Length;
                lastVariant[slot] = k;
                pitch = keepPitch ? fallbackPitch : UnityEngine.Random.Range(0.96f, 1.04f);
                return vs[k];
            }
            var file = File(slot);
            if (file != null) { pitch = keepPitch ? fallbackPitch : 1f; return file; }
            pitch = fallbackPitch;
            return fallback;
        }

        /// <summary>The i-th variant file (&lt;slot&gt;_1 is i = 0), or null if there are not that many.</summary>
        public static AudioClip Variant(string slot, int i)
        {
            var vs = Variants(slot);
            return i >= 0 && i < vs.Length ? vs[i] : null;
        }

        /// <summary>True if &lt;slot&gt; or any &lt;slot&gt;_1..8 file exists.</summary>
        public static bool HasAny(string slot) => File(slot) != null || Variants(slot).Length > 0;

        /// <summary>One clip for a slot that may have variants (no pitch handling): a random take, never the same twice in a row.</summary>
        public static AudioClip Pick(string slot, AudioClip fallback)
        {
            var vs = Variants(slot);
            if (vs.Length == 0) return File(slot) ?? fallback;
            lastVariant.TryGetValue(slot, out int last);
            int k = UnityEngine.Random.Range(0, vs.Length);
            if (vs.Length > 1 && k == last) k = (k + 1) % vs.Length;
            lastVariant[slot] = k;
            return vs[k];
        }

        /// <summary>Slot for loops and other uses with no pitch.</summary>
        public static AudioClip Slot(string slot, AudioClip fallback) => File(slot) ?? fallback;

        static AudioClip Make(string name, float seconds, Func<float, float> f, bool loopCrossfade = false)
        {
            if (cache.TryGetValue(name, out var c) && c != null) return c;
            var real = File(name);
            if (real != null) { cache[name] = real; return real; }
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
            samples[name] = outData;   // kept, to write back after an audio reset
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

        /// <summary>A soft bell with a slow start: a flower opening (no "pew").</summary>
        public static AudioClip Bloom => Make("Bloom", 2.2f, t =>
        {
            float a = Mathf.Clamp01(t * 12f) * Mathf.Exp(-t * 1.8f);
            return (Sin(523.25f, t) + Sin(784f, t) * 0.35f + Sin(1046.5f, t) * 0.12f) * 0.22f * a;
        });

        /// <summary>A calm, slowly breathing chord (meditation): swells in over 4 s and out over 4 s.</summary>
        public static AudioClip Calm => Make("Calm", 8f, t =>
        {
            float breath = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / 8f - Mathf.PI / 2f);
            float v = Sin(130.81f, t) * 0.5f + Sin(196f, t) * 0.32f + Sin(261.63f, t) * 0.22f + Sin(329.63f, t) * 0.12f
                      + Sin(392.0f * (1f + 0.002f * Mathf.Sin(t * 1.3f)), t) * 0.06f;
            return v * 0.35f * breath;
        }, true);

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

        /// <summary>Tower room: a crackling fire, 6 s loop (low rumble plus random pops and snaps).</summary>
        public static AudioClip Crackle
        {
            get
            {
                float lp = 0f, snap = 0f, snapT = 99f;
                var r = new System.Random(31);
                return Make("Crackle", 6f, t =>
                {
                    lp += (Noise() - lp) * 0.03f;
                    if (r.NextDouble() < 0.0009) { snapT = 0f; snap = 0.3f + (float)r.NextDouble() * 0.7f; }
                    snapT += 1f / Rate;
                    float pop = snapT < 0.03f ? Noise() * snap * Mathf.Exp(-snapT * 160f) : 0f;
                    return lp * 1.6f + pop;
                }, true);
            }
        }

        /// <summary>Scene 10: lake ice cracking. Sharp splits with a falling, ringing tail.</summary>
        public static AudioClip IceCrack
        {
            get
            {
                float lp = 0f;
                return Make("IceCrack", 1.6f, t =>
                {
                    lp += (Noise() - lp) * 0.5f;
                    float v = 0f;
                    float[] at = { 0f, 0.22f, 0.31f, 0.7f };
                    for (int k = 0; k < at.Length; k++)
                    {
                        float s = t - at[k];
                        if (s < 0f) continue;
                        v += (lp * Mathf.Exp(-s * 35f) + Sin(1800f - s * 2400f, s) * 0.25f * Mathf.Exp(-s * 9f)) * (1f - k * 0.18f);
                    }
                    return v * 0.7f;
                });
            }
        }

        /// <summary>Scene 10: running water, 6 s loop (filtered noise with a babbling wobble).</summary>
        public static AudioClip Stream
        {
            get
            {
                float lp = 0f, bp = 0f;
                return Make("Stream", 6f, t =>
                {
                    float n = Noise();
                    lp += (n - lp) * 0.22f;
                    bp += (lp - bp) * 0.08f;
                    float babble = 0.6f + 0.4f * Mathf.PerlinNoise(t * 9f, 3.1f);
                    float gurgle = Sin(500f + 260f * Mathf.PerlinNoise(t * 14f, 1.7f), t) * 0.05f * Mathf.PerlinNoise(t * 6f, 8.2f);
                    return ((lp - bp) * 1.8f * babble + gurgle) * 0.8f;
                }, true);
            }
        }

        /// <summary>Scene 10: spring birdsong, 7 s loop of short phrases from two birds.</summary>
        public static AudioClip Birdsong => Make("Birdsong", 7f, t =>
        {
            float v = 0f;
            // Bird 1: rising-falling trill phrases.
            float[] p1 = { 0.3f, 2.4f, 4.6f };
            foreach (float st in p1)
            {
                float s = t - st;
                if (s < 0f || s > 0.9f) continue;
                float note = s % 0.09f;
                if (note < 0.06f) v += Sin(2600f + 900f * Mathf.Sin(s * 7f) + note * 6000f, note) * Mathf.Sin(Mathf.PI * note / 0.06f) * 0.3f;
            }
            // Bird 2: a two-note whistle, answering.
            float[] p2 = { 1.4f, 3.7f, 6.0f };
            foreach (float st in p2)
            {
                float s = t - st;
                if (s < 0f || s > 0.55f) continue;
                float f = s < 0.25f ? 3300f : 2500f;
                float ss = s < 0.25f ? s : s - 0.3f;
                if (ss < 0f || ss > 0.22f) continue;
                v += Sin(f * (1f + 0.02f * Mathf.Sin(ss * 60f)), ss) * Mathf.Sin(Mathf.PI * ss / 0.22f) * 0.25f;
            }
            return v;
        }, true);

        /// <summary>A music-box tine: a sine with an inharmonic shimmer and a long decay.</summary>
        static float Tine(float f, float s)
        {
            if (s < 0f) return 0f;
            float e = Mathf.Exp(-s * 2.6f);
            return (Sin(f, s) + 0.35f * Sin(f * 2.76f, s) * Mathf.Exp(-s * 7f) + 0.12f * Sin(f * 5.4f, s) * Mathf.Exp(-s * 14f)) * e;
        }

        static float Midi(int n) => 440f * Mathf.Pow(2f, (n - 69) / 12f);

        // The waltz score, shared by the music-box version and the warm dream arrangement.
        static readonly int[] WaltzMelody =
        {
            74, 0, 78,  81, 0, 0,  79, 78, 76,  78, 0, 0,
            76, 0, 79,  83, 0, 0,  81, 79, 78,  76, 0, 0,
            74, 0, 78,  81, 0, 86,  85, 83, 81,  83, 0, 79,
            78, 76, 74,  76, 0, 73,  74, 0, 0,  74, 0, 0,
        };
        static readonly int[][] WaltzChords =
        {
            new[] { 50, 54, 57 }, new[] { 50, 54, 57 }, new[] { 45, 49, 52 }, new[] { 50, 54, 57 },
            new[] { 45, 49, 52 }, new[] { 43, 47, 50 }, new[] { 45, 49, 52 }, new[] { 45, 49, 52 },
            new[] { 50, 54, 57 }, new[] { 50, 54, 57 }, new[] { 45, 49, 52 }, new[] { 43, 47, 50 },
            new[] { 50, 54, 57 }, new[] { 45, 49, 52 }, new[] { 50, 54, 57 }, new[] { 50, 54, 57 },
        };

        /// <summary>A soft, flute-like voice with a gentle vibrato. s = time since the note started, dur = how long it is held.</summary>
        static float Flute(float f, float s, float dur)
        {
            if (s < 0f) return 0f;
            float env = Mathf.Clamp01(s / 0.07f) * (s < dur ? 1f : Mathf.Exp(-(s - dur) * 10f)) * (0.82f + 0.18f * Mathf.Exp(-s * 2f));
            if (env < 1e-4f) return 0f;
            float vib = Mathf.Clamp01(s / 0.35f) * 0.0045f;
            float ph = 2f * Mathf.PI * f * s + f * vib / 5f * (1f - Mathf.Cos(2f * Mathf.PI * 5f * s));
            return (Mathf.Sin(ph) + 0.22f * Mathf.Sin(2f * ph) + 0.06f * Mathf.Sin(3f * ph)) * env;
        }

        /// <summary>A soft felt-piano pluck.</summary>
        static float Pluck(float f, float s, float decay)
        {
            if (s < 0f) return 0f;
            float env = Mathf.Clamp01(s / 0.012f) * Mathf.Exp(-s * decay);
            return (Sin(f, s) + 0.3f * Sin(f * 2f, s) * Mathf.Exp(-s * decay * 1.5f)) * env;
        }

        /// <summary>A bright mallet (marimba / celesta): clean harmonic overtones only, so it sounds cheerful, not eerie.</summary>
        static float Mallet(float f, float s)
        {
            if (s < 0f || s > 2.5f) return 0f;
            float env = Mathf.Clamp01(s / 0.004f) * Mathf.Exp(-s * 3.2f);
            return (Sin(f, s) + 0.45f * Sin(f * 2f, s) * Mathf.Exp(-s * 6f) + 0.18f * Sin(f * 3f, s) * Mathf.Exp(-s * 10f)
                    + 0.08f * Sin(f * 4f, s) * Mathf.Exp(-s * 14f)) * env;
        }

        /// <summary>A soft shaker tick.</summary>
        static float Shaker(float s) => s < 0f || s > 0.06f ? 0f : Noise() * Mathf.Exp(-s * 70f) * Mathf.Clamp01(s / 0.003f);

        /// <summary>
        /// The same waltz (same notes, bars and timing as Waltz, so the dance stays on the beat), arranged
        /// brightly for the sunny dream: the tune on a marimba/celesta with a soft flute an octave below,
        /// a bouncy oom-pah-pah (bass on one, bright chord stabs on two and three) and a light shaker.
        /// </summary>
        public static AudioClip DreamWaltz => Make("DreamWaltz", 24f, t =>
        {
            const float beat = 0.5f;
            int[] mel = WaltzMelody;
            int b = Mathf.Min(mel.Length - 1, (int)(t / beat));
            float v = 0f;

            // Melody: mallet strikes (they ring on), and a soft flute holding the tune underneath.
            for (int k = 0; k < 5; k++)
            {
                int i = b - k;
                if (i < 0) break;
                if (mel[i] > 0) v += Mallet(Midi(mel[i]), t - i * beat) * 0.2f;
            }
            int cur = b;
            while (cur >= 0 && mel[cur] == 0) cur--;
            if (cur >= 0)
            {
                int next = cur + 1;
                while (next < mel.Length && mel[next] == 0) next++;
                v += Flute(Midi(mel[cur] - 12), t - cur * beat, (next - cur) * beat) * 0.09f;
                int prev = cur - 1;
                while (prev >= 0 && mel[prev] == 0) prev--;
                if (prev >= 0) v += Flute(Midi(mel[prev] - 12), t - prev * beat, (cur - prev) * beat) * 0.09f;
            }

            // Oom-pah-pah.
            for (int k = 0; k < 3; k++)
            {
                int i = b - k;
                if (i < 0) break;
                var c = WaltzChords[Mathf.Min(15, i / 3)];
                float s = t - i * beat;
                if (i % 3 == 0) v += Pluck(Midi(c[0] - 12), s, 4f) * 0.2f;
                else
                {
                    v += Pluck(Midi(c[1] + 12), s, 9f) * 0.06f;
                    v += Pluck(Midi(c[2] + 12), s, 9f) * 0.06f;
                    v += Pluck(Midi(c[0] + 24), s, 9f) * 0.045f;
                }
            }

            // Shaker on beats two and three, and a lighter tick on the off-beats.
            float sb = t - b * beat;
            if (b % 3 != 0) v += Shaker(sb) * 0.06f;
            v += Shaker(sb - beat * 0.5f) * 0.025f;
            return v * 0.9f;
        });

        /// <summary>
        /// The music box's waltz in D major, 3/4 at 120 bpm, 16 bars (24 s loop).
        /// In the nightmare the same clip is played warped and stuttering (see MusicBox).
        /// </summary>
        public static AudioClip Waltz => Make("Waltz", 24f, t =>
        {
            int[] melody = WaltzMelody;
            int[][] chords = WaltzChords;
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
