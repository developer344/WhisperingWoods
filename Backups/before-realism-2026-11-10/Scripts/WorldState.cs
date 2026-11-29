using System;
using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    public enum World { Nightmare, Dream }

    /// <summary>
    /// Owns the look and sound of the forest and blends it from nightmare to dream.
    /// The same body behaviours read WorldState.Current to decide what they do.
    /// </summary>
    public class WorldState : MonoBehaviour
    {
        public static WorldState Instance { get; private set; }
        public static World Current => Instance != null ? Instance.current : World.Nightmare;
        public static event Action<World> Changed;

        public World current = World.Nightmare;
        [Range(0, 1)] public float blend;
        public Light sun;

        [Header("Nightmare")]
        public Color nightAmbient = new Color(0.05f, 0.05f, 0.09f);
        public Color nightFog = new Color(0.02f, 0.02f, 0.05f);
        public float nightFogDensity = 0.08f;
        public Color nightSky = new Color(0.01f, 0.01f, 0.03f);
        public Color nightSun = new Color(0.4f, 0.45f, 0.8f);
        public float nightSunIntensity = 0.06f;

        [Header("Dream (Frutiger Aero)")]
        public Color dreamAmbient = new Color(0.72f, 0.82f, 0.95f);
        public Color dreamFog = new Color(0.72f, 0.9f, 1f);
        public float dreamFogDensity = 0.012f;
        public Color dreamSky = new Color(0.5f, 0.82f, 1f);
        public Color dreamSun = new Color(1f, 0.96f, 0.86f);
        public float dreamSunIntensity = 1.1f;

        AudioSource wind, music;
        public float MusicBoost { get; set; }

        void Awake()
        {
            Instance = this;
            blend = current == World.Dream ? 1f : 0f;
            Themeable.SetGlobal(blend);
        }

        void Start()
        {
            wind = Fx.Loop(gameObject, ProceduralAudio.Wind, 0.35f);
            music = Fx.Loop(gameObject, ProceduralAudio.DreamMusic, 0f);
            Apply(blend);
        }

        void Update()
        {
            if (music != null)
            {
                float target = Mathf.Lerp(0f, 0.4f, blend) + MusicBoost;
                music.volume = Mathf.MoveTowards(music.volume, target, Time.deltaTime * 0.5f);
            }
            if (wind != null) wind.volume = Mathf.Lerp(0.35f, 0.06f, blend);
        }

        public void BecomeDream(float seconds = 6f)
        {
            if (current == World.Dream) return;
            StartCoroutine(Transition(seconds));
        }

        IEnumerator Transition(float seconds)
        {
            Fx.Play2D(ProceduralAudio.Chime, 0.8f, 0.7f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                Apply(Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            Apply(1f);
            current = World.Dream;
            Changed?.Invoke(current);
        }

        void Apply(float t)
        {
            blend = t;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(nightAmbient, dreamAmbient, t);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Color.Lerp(nightFog, dreamFog, t);
            RenderSettings.fogDensity = Mathf.Lerp(nightFogDensity, dreamFogDensity, t);
            var cam = PlayerRig.Instance != null ? PlayerRig.Instance.Head.GetComponent<Camera>() : Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.Lerp(nightSky, dreamSky, t);
            }
            if (sun != null)
            {
                sun.color = Color.Lerp(nightSun, dreamSun, t);
                sun.intensity = Mathf.Lerp(nightSunIntensity, dreamSunIntensity, t);
            }
            Themeable.SetGlobal(t);
        }
    }
}
