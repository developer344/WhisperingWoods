using System;
using UnityEngine;

namespace NightmareToDream
{
    public enum Season { Summer, Autumn, Winter, Spring }

    /// <summary>
    /// Dream mechanic: meditating (crouching or sitting still) changes the season.
    /// Each potion ingredient only appears in one season.
    /// </summary>
    public class SeasonManager : MonoBehaviour
    {
        public static SeasonManager Instance { get; private set; }
        public static event Action<Season> Changed;

        public Season current = Season.Summer;
        public float changeSeconds = 2.5f;

        Color fromFoliage, toFoliage, fromGround, toGround;
        float k = 1f;
        ParticleSystem weather;

        public static Season Current => Instance != null ? Instance.current : Season.Summer;

        void Awake()
        {
            Instance = this;
            toFoliage = fromFoliage = Foliage(current);
            toGround = fromGround = Ground(current);
        }

        void Start()
        {
            weather = Fx.Weather(transform);
            ConfigureWeather();
        }

        public static Color Foliage(Season s)
        {
            switch (s)
            {
                case Season.Autumn: return new Color(1f, 0.55f, 0.15f);
                case Season.Winter: return new Color(0.92f, 0.97f, 1f);
                case Season.Spring: return new Color(1f, 0.68f, 0.85f);
                default: return new Color(0.3f, 0.9f, 0.6f);
            }
        }

        public static Color Ground(Season s)
        {
            switch (s)
            {
                case Season.Autumn: return new Color(0.82f, 0.66f, 0.38f);
                case Season.Winter: return new Color(0.95f, 0.98f, 1f);
                case Season.Spring: return new Color(0.6f, 1f, 0.65f);
                default: return new Color(0.5f, 0.92f, 0.55f);
            }
        }

        public static Color Tint(Themeable.Role role, Color baseDream)
        {
            if (Instance == null || !Application.isPlaying) return baseDream;
            float t = Mathf.SmoothStep(0f, 1f, Instance.k);
            switch (role)
            {
                case Themeable.Role.Foliage: return Color.Lerp(Instance.fromFoliage, Instance.toFoliage, t);
                case Themeable.Role.Ground: return Color.Lerp(Instance.fromGround, Instance.toGround, t);
                case Themeable.Role.Water:
                    return Instance.current == Season.Winter ? Color.Lerp(baseDream, new Color(0.85f, 0.95f, 1f), t) : baseDream;
                default: return baseDream;
            }
        }

        public void Next()
        {
            var cur = Season.Summer;
            float t = Mathf.SmoothStep(0f, 1f, k);
            fromFoliage = Color.Lerp(fromFoliage, toFoliage, t);
            fromGround = Color.Lerp(fromGround, toGround, t);
            cur = (Season)(((int)current + 1) % 4);
            current = cur;
            toFoliage = Foliage(cur);
            toGround = Ground(cur);
            k = 0f;
            ConfigureWeather();
            Fx.Play2D(ProceduralAudio.Chime, 0.6f, cur == Season.Winter ? 1.3f : 1f);
            PromptUI.Show("The forest turns to " + cur.ToString().ToLower() + ".", 3f);
            Changed?.Invoke(cur);
        }

        void Update()
        {
            if (k < 1f)
            {
                k = Mathf.Min(1f, k + Time.deltaTime / changeSeconds);
                Themeable.RefreshAll();
            }
            var rig = PlayerRig.Instance;
            if (rig != null) transform.position = rig.Head.position + Vector3.up * 6f;

            bool dream = WorldState.Current == World.Dream;
            if (weather != null)
            {
                if (dream && !weather.isPlaying) weather.Play();
                if (!dream && weather.isPlaying) weather.Stop();
            }
        }

        void ConfigureWeather()
        {
            if (weather == null) return;
            var main = weather.main;
            var emission = weather.emission;
            var noise = weather.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            switch (current)
            {
                case Season.Winter:
                    main.startColor = Color.white; main.gravityModifier = 0.03f; main.startSize = 0.06f;
                    emission.rateOverTime = 120; break;
                case Season.Autumn:
                    main.startColor = new Color(1f, 0.55f, 0.1f); main.gravityModifier = 0.05f; main.startSize = 0.1f;
                    emission.rateOverTime = 40; break;
                case Season.Spring:
                    main.startColor = new Color(1f, 0.75f, 0.9f); main.gravityModifier = 0.02f; main.startSize = 0.07f;
                    emission.rateOverTime = 50; break;
                default:
                    main.startColor = new Color(1f, 1f, 0.6f); main.gravityModifier = -0.01f; main.startSize = 0.05f;
                    emission.rateOverTime = 25; break;
            }
        }
    }
}
