using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The music box in the Moon Clearing. The same box, heard by two different selves:
    /// VS1: from beyond the fallen tree, thin, off-key and stuttering. Dancing makes it worse.
    /// VS2: a warm, complete waltz. When it ends after the dance, the Wand Ceremony begins.
    /// </summary>
    public class MusicBox : MonoBehaviour
    {
        public static MusicBox Instance { get; private set; }

        public Transform lid, crank, dancer;
        public float lidOpenAngle = -105f;

        public bool Finished { get; private set; }
        public bool Audible => source != null && source.isPlaying;

        AudioSource source;
        float stutterTimer, wobbleSeed;
        bool ending;

        void Awake() => Instance = this;

        void Start()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.clip = ProceduralAudio.Waltz;
            source.loop = true;
            source.spatialBlend = 1f;
            source.minDistance = 3f;
            source.maxDistance = 55f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.volume = 0f;
            wobbleSeed = Random.value * 10f;
            if (lid != null) lid.localRotation = Quaternion.Euler(lidOpenAngle, 0, 0);
        }

        /// <summary>Start playing (the story starts it when the hoofbeats begin).</summary>
        public void Play()
        {
            if (Finished || source.isPlaying) return;
            source.Play();
        }

        public void End()
        {
            if (!ending && !Finished) StartCoroutine(EndRoutine());
        }

        IEnumerator EndRoutine()
        {
            ending = true;
            float v = source.volume;
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                source.volume = v * (1f - t / 3f);
                source.pitch = Mathf.Lerp(1f, 0.92f, t / 3f);
                yield return null;
            }
            source.Stop();
            Finished = true;
        }

        void Update()
        {
            if (!source.isPlaying || ending) return;
            bool dream = WorldState.Current == World.Dream;
            var rig = PlayerRig.Instance;
            bool dancing = rig != null && rig.IsDancing;

            if (dream)
            {
                source.pitch = Mathf.MoveTowards(source.pitch, 1f, Time.deltaTime * 0.5f);
                source.volume = Mathf.MoveTowards(source.volume, 0.85f, Time.deltaTime * 0.4f);
                if (crank != null) crank.Rotate(0, 0, -90f * Time.deltaTime, Space.Self);
                if (dancer != null) dancer.Rotate(0, 120f * Time.deltaTime, 0, Space.Self);
                return;
            }

            // The broken tune: warped pitch and stutters.
            source.volume = Mathf.MoveTowards(source.volume, 0.6f, Time.deltaTime * 0.3f);
            float wobble = Mathf.PerlinNoise(Time.time * 0.6f, wobbleSeed) - 0.5f;
            source.pitch = 0.84f + wobble * 0.14f + Mathf.Sin(Time.time * 0.4f) * 0.03f;
            stutterTimer -= Time.deltaTime;
            if (stutterTimer <= 0f)
            {
                stutterTimer = Random.Range(1.2f, 3.5f) * (dancing ? 0.35f : 1f);
                StartCoroutine(Stutter(dancing));
            }
            if (crank != null) crank.Rotate(0, 0, -50f * Time.deltaTime * source.pitch, Space.Self);
            if (dancer != null) dancer.localRotation = Quaternion.Euler(0, Mathf.Floor(Time.time * 3f) * 47f, 0);
        }

        IEnumerator Stutter(bool hard)
        {
            if (Random.value < 0.5f)
            {
                source.Pause();
                yield return new WaitForSeconds(Random.Range(0.12f, hard ? 0.7f : 0.4f));
                if (!ending) source.UnPause();
            }
            else
            {
                source.time = Mathf.Max(0f, source.time - Random.Range(0.2f, 0.6f));
            }
        }
    }
}
