using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The hoofbeats in the nightmare. Nothing is ever seen until the player calls it: only heavy,
    /// slow hooves circling in the dark. They stop when the player stops, start again when the player
    /// moves, and fall silent while the player hides. Calling or dancing raises the fear (intensity),
    /// which brings them closer and speeds up the heartbeat in the controllers.
    /// </summary>
    public class Stalker : MonoBehaviour
    {
        public static Stalker Instance { get; private set; }

        public bool active;
        [Range(0, 1)] public float intensity = 0.25f;
        public float restingIntensity = 0.3f;
        public float farDistance = 13f, nearDistance = 5f;
        public float stepInterval = 0.62f;

        AudioSource hooves;
        // The hunting hoofbeats have their own sound file slot: Resources/Audio/Stalker_Hoof.
        static bool HoofFile => ProceduralAudio.HasAny("Stalker_Hoof");
        static AudioClip HoofClip => ProceduralAudio.Pick("Stalker_Hoof", ProceduralAudio.Hoof);   // Stalker_Hoof or Stalker_Hoof_1..8
        float stepTimer, orbit;
        bool wasHidden, rushing;

        void Awake() => Instance = this;

        void Start()
        {
            var go = new GameObject("Hoofbeats");
            go.transform.SetParent(transform, false);
            hooves = go.AddComponent<AudioSource>();
            hooves.spatialBlend = 1f;
            hooves.minDistance = 2f;
            hooves.maxDistance = 30f;
            hooves.rolloffMode = AudioRolloffMode.Linear;
            orbit = Random.value * Mathf.PI * 2f;
        }

        public void Activate()
        {
            if (active) return;
            active = true;
            intensity = Mathf.Max(intensity, restingIntensity);
            stepTimer = 0.5f;
        }

        /// <summary>Where the hooves sound from now.</summary>
        public Vector3 HoovesPosition => hooves != null ? hooves.transform.position : transform.position;

        public void Agitate(float amount) => intensity = Mathf.Clamp01(intensity + amount);

        /// <summary>Scene 7: the call answered. The hooves rush in and stop right in front of the player.</summary>
        public void Rush(Vector3 stopAt, float seconds = 2.2f)
        {
            if (!rushing) StartCoroutine(RushRoutine(stopAt, seconds));
        }

        IEnumerator RushRoutine(Vector3 stopAt, float seconds)
        {
            rushing = true;
            intensity = 1f;
            Vector3 from = hooves.transform.position;
            for (float t = 0; t < seconds; t += 0.16f)
            {
                hooves.transform.position = Vector3.Lerp(from, stopAt, t / seconds);
                hooves.pitch = HoofFile ? 1f : Random.Range(0.85f, 1f);
                hooves.PlayOneShot(HoofClip, 1f);
                yield return new WaitForSeconds(0.16f);
            }
            rushing = false;
            active = false;
        }

        /// <summary>The fear is faced: the hoofbeats stop for good.</summary>
        public void Calm()
        {
            active = false;
            StopAllCoroutines();
            rushing = false;
            StartCoroutine(Settle());
        }

        IEnumerator Settle()
        {
            while (intensity > 0.05f) { intensity = Mathf.MoveTowards(intensity, 0f, Time.deltaTime * 0.3f); yield return null; }
            intensity = 0f;
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null || rushing) return;
            bool dream = WorldState.Current == World.Dream;
            if (dream || !active) return;

            intensity = Mathf.MoveTowards(intensity, restingIntensity, Time.deltaTime * 0.02f);
            orbit += Time.deltaTime * 0.12f;
            float dist = Mathf.Lerp(farDistance, nearDistance, intensity);
            hooves.transform.position = rig.Head.position + new Vector3(Mathf.Cos(orbit), 0, Mathf.Sin(orbit)) * dist;

            bool hidden = HideController.IsHidden;
            if (wasHidden && !hidden)
            {
                // Standing up again: the hooves are right back.
                hooves.PlayOneShot(HoofClip, 1f);
                stepTimer = stepInterval * 0.5f;
            }
            wasHidden = hidden;
            if (hidden) return;

            if (rig.MoveSpeed > 0.3f || intensity > 0.75f)
            {
                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f)
                {
                    stepTimer = stepInterval * Random.Range(0.9f, 1.1f);
                    hooves.pitch = HoofFile ? 1f : Random.Range(0.8f, 0.95f);
                    hooves.PlayOneShot(HoofClip, Mathf.Lerp(0.5f, 1f, intensity));
                    StartCoroutine(SecondHoof());
                }
            }
            else stepTimer = Mathf.Max(stepTimer, 0.3f);
        }

        IEnumerator SecondHoof()
        {
            yield return new WaitForSeconds(0.17f);
            hooves.PlayOneShot(HoofClip, Mathf.Lerp(0.35f, 0.75f, intensity));
        }
    }
}
