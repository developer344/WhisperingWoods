using UnityEngine;

namespace NightmareToDream
{
    /// <summary>Small particle and sound helpers so scripts don't need prefabs.</summary>
    public static class Fx
    {
        static ParticleSystem Make(string name, Transform parent, Vector3 position, Color color, float size, int max, float life, float speed)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.startColor = color;
            main.startSize = size;
            main.maxParticles = max;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Mat.Particle;
            return ps;
        }

        /// <summary>One-shot burst of sparkles.</summary>
        public static void Burst(Vector3 position, Color color, int count = 40, float speed = 2f, float size = 0.06f, float life = 1.2f)
        {
            var ps = Make("Burst", null, position, color, size, count, life, speed);
            var main = ps.main;
            main.loop = false;
            main.duration = 0.3f;
            main.gravityModifier = -0.05f;
            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(FadeOut(color));
            ps.Play();
            Object.Destroy(ps.gameObject, life + 1f);
        }

        /// <summary>Looping cloud of mist (used on cursed places).</summary>
        public static ParticleSystem Mist(Transform parent, Color color, float radius, int rate = 25)
        {
            var ps = Make("Mist", parent, parent.position + Vector3.up * 0.5f, color, radius * 0.4f, 300, 5f, 0.15f);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.gravityModifier = -0.01f;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(FadeInOut(color));
            ps.Play();
            return ps;
        }

        /// <summary>Looping weather / ambience particles (snow, leaves, petals, sparkles).</summary>
        public static ParticleSystem Weather(Transform parent)
        {
            var ps = Make("Weather", parent, parent.position, Color.white, 0.07f, 800, 7f, 0f);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24f, 1f, 24f);
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(FadeInOut(Color.white));
            return ps;
        }

        /// <summary>Dark smoke trickling off a hand (the nightmare self). Set its emission rate to show it.</summary>
        public static ParticleSystem Smoke(Transform parent)
        {
            var ps = Make("Hand Smoke", parent, parent.position, new Color(0.02f, 0.02f, 0.03f, 0.55f), 0.06f, 120, 1.1f, 0.05f);
            var main = ps.main;
            main.loop = true;
            main.duration = 2f;
            main.gravityModifier = -0.03f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            var emission = ps.emission;
            emission.rateOverTime = 40f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 1.8f));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(FadeInOut(Color.white));
            ps.Play();
            return ps;
        }

        /// <summary>Slow twinkling stars drifting around a parent (the cloak of starlight).</summary>
        public static ParticleSystem Stars(Transform parent)
        {
            var ps = Make("Starlight", parent, parent.position, new Color(0.85f, 0.92f, 1f), 0.02f, 200, 2.5f, 0.02f);
            var main = ps.main;
            main.loop = true;
            main.duration = 3f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.025f);
            var emission = ps.emission;
            emission.rateOverTime = 50f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.6f, 1.2f, 0.4f);
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(FadeInOut(Color.white));
            ps.Play();
            return ps;
        }

        /// <summary>Petals or snow raining down over an area (local to the parent).</summary>
        public static ParticleSystem Rain(Transform parent, Color color, Vector3 area, float rate, float size, float gravity)
        {
            var ps = Make("Petals", parent, parent.position, color, size, 1500, 8f, 0f);
            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.gravityModifier = gravity;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = area;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(FadeInOut(Color.white));
            ps.Play();
            return ps;
        }

        static Gradient FadeOut(Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            return g;
        }

        static Gradient FadeInOut(Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            return g;
        }

        // ---------- Sound ----------

        public static AudioSource PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float spatial = 1f, float pitch = 1f)
        {
            if (clip == null) return null;
            var go = new GameObject("SFX " + clip.name);
            go.transform.position = position;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = volume;
            s.pitch = pitch;
            s.spatialBlend = spatial;
            s.minDistance = 1.5f;
            s.maxDistance = 40f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
            return s;
        }

        public static void Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            var head = PlayerRig.Instance != null ? PlayerRig.Instance.Head.position : Vector3.zero;
            PlayAt(clip, head, volume, 0f, pitch);
        }

        public static AudioSource Loop(GameObject host, AudioClip clip, float volume, float spatial = 0f)
        {
            var s = host.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.volume = volume;
            s.spatialBlend = spatial;
            s.minDistance = 1.5f;
            s.maxDistance = 30f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.Play();
            ProceduralAudio.KeepPlaying(s);   // restarted if an audio reset stops it
            return s;
        }
    }
}
