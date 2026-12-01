using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The music box in the Moon Clearing. The same box, heard by two different selves:
    /// VS1: from beyond the fallen tree, thin, off-key and stuttering. Dancing makes it worse.
    /// VS2: when the nightmare lifts, the box falls silent. Where the ballerina used to stand there is a
    /// little flower holder, softly glowing: bring it a flower picked in the dream (PickFlower) and the
    /// flower is taken in, spins on the holder like a ballerina, and the warm waltz begins. The dance
    /// only counts while it plays. When it ends after the dance, the Wand Ceremony begins.
    /// </summary>
    public class MusicBox : MonoBehaviour
    {
        public static MusicBox Instance { get; private set; }

        public Transform lid, crank, dancer;
        [Tooltip("Where a flower stands and spins (on the turning platform, where the ballerina was).")]
        public Transform flowerHolder;
        [Tooltip("A soft ring around the holder that glows while the box waits for a flower.")]
        public Renderer slotGlow;
        [Tooltip("How close (metres) a flower's blossom must come to the holder to be taken in.")]
        public float takeDistance = 0.16f;
        [Tooltip("The flower's size on the holder, so it stands like the little ballerina.")]
        public float flowerScale = 0.5f;
        [Tooltip("Positive = the lid swings up and back, showing the velvet and the mirror.")]
        public float lidOpenAngle = 105f;

        /// <summary>The waltz is 3/4 at 120 bpm: one beat every half second.</summary>
        public const float BeatSeconds = 0.5f;
        /// <summary>Fired on every beat of the warm waltz (VS2), with the beat in the bar (0, 1, 2).</summary>
        public static event System.Action<int> Beat;
        /// <summary>Where the warm waltz is in its bar, 0 to 1, or -1 when it isn't playing in the dream.</summary>
        public static float BarPhase =>
            Instance != null && Instance.source != null && Instance.source.isPlaying && !Instance.ending && WorldState.Current == World.Dream
                ? Instance.source.time % (BeatSeconds * 3f) / (BeatSeconds * 3f) : -1f;

        public bool Finished { get; private set; }
        public bool Audible => source != null && source.isPlaying;
        /// <summary>A flower stands in the holder (the dream's music is on).</summary>
        public bool HasFlower { get; private set; }
        /// <summary>Playing right now (and not fading out at the end).</summary>
        public static bool Playing => Instance != null && Instance.source != null && Instance.source.isPlaying && !Instance.ending;
        /// <summary>In the dream, silent and waiting for a flower.</summary>
        public static bool WaitingForFlower => Instance != null && !Instance.HasFlower && !Instance.Finished && WorldState.Current == World.Dream;

        Coroutine silencing;
        PickFlower flower;

        AudioSource source;
        AudioClip boxClip, dreamClip;
        float stutterTimer, wobbleSeed;
        int lastBeat = -1;
        bool ending;

        void Awake() => Instance = this;

        void OnEnable() => WorldState.Changed += OnWorldChanged;
        void OnDisable() => WorldState.Changed -= OnWorldChanged;

        /// <summary>The nightmare lifts: the broken tune fades away and the box waits for a flower.</summary>
        void OnWorldChanged(World w)
        {
            if (w != World.Dream || HasFlower || source == null) return;
            silencing = StartCoroutine(FallSilent());
        }

        IEnumerator FallSilent()
        {
            float v = source.volume;
            for (float t = 0; t < 1.5f && source.isPlaying; t += Time.deltaTime)
            {
                source.volume = v * (1f - t / 1.5f);
                yield return null;
            }
            ProceduralAudio.LetStop(source);
            source.Stop();
            source.pitch = 1f;
            silencing = null;
        }

        /// <summary>A flower is brought to the holder: it is taken in, and the waltz begins.</summary>
        void TakeFlower(PickFlower f)
        {
            if (silencing != null) { StopCoroutine(silencing); silencing = null; }
            HasFlower = true;
            flower = f;
            f.PlaceIn(flowerHolder != null ? flowerHolder : dancer, flowerScale);
            var at = flowerHolder != null ? flowerHolder.position : transform.position + Vector3.up * 0.3f;
            Fx.Burst(at, new Color(1f, 0.85f, 0.95f), 40, 0.8f, 0.02f, 1.2f);
            Fx.PlayAt(ProceduralAudio.Bloom, at, 0.6f, 0.5f, 1f);
            PlayerRig.Haptic(0, 0.3f, 0.1f);
            if (slotGlow != null) slotGlow.enabled = false;
            source.clip = dreamClip;
            source.time = 0f;
            source.pitch = 1f;
            source.volume = 0.15f;
            source.spatialBlend = 0.6f;
            source.Play();
            ProceduralAudio.KeepPlaying(source);
        }

        /// <summary>While the box waits in the dream: the holder glows softly, and a flower brought close is taken in.</summary>
        void WaitForFlower()
        {
            bool waiting = WaitingForFlower && source != null && !source.isPlaying;
            if (slotGlow != null)
            {
                slotGlow.enabled = waiting;
                if (waiting)
                {
                    float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.5f);
                    var c = new Color(1f, 0.8f, 0.9f);
                    Mat.Tint(slotGlow, c, c * (0.6f + 1.4f * p));
                }
            }
            if (!waiting) return;
            var holder = flowerHolder != null ? flowerHolder.position : transform.position + Vector3.up * 0.3f;
            foreach (var f in PickFlower.All)
            {
                if (f == null || f.InBox) continue;
                if (Vector3.Distance(f.BlossomPosition, holder) < takeDistance || Vector3.Distance(f.transform.position, holder) < takeDistance)
                {
                    TakeFlower(f);
                    break;
                }
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Beat = null;
        }

        void Start()
        {
            source = gameObject.AddComponent<AudioSource>();
            boxClip = ProceduralAudio.Waltz;
            dreamClip = ProceduralAudio.DreamWaltz;   // generated now, so the switch in the dream doesn't hitch
            source.clip = boxClip;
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
            ProceduralAudio.KeepPlaying(source);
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
            ProceduralAudio.LetStop(source);
            source.Stop();
            Finished = true;
            foreach (var n in notes) if (n.t != null) Destroy(n.t.gameObject);
            notes.Clear();
        }

        void Update()
        {
            WaitForFlower();
            if (!source.isPlaying || ending) return;
            bool dream = WorldState.Current == World.Dream;
            var rig = PlayerRig.Instance;
            bool dancing = rig != null && rig.IsDancing;

            // The dream plays the warm arrangement; the nightmare the lone, broken music box.
            // Both share the same bars and beats, so swapping keeps the place in the tune.
            SwapClip(dream ? dreamClip : boxClip);
            // In the sunny dream the waltz fills the whole woods; in the nightmare it comes from the box.
            source.spatialBlend = Mathf.MoveTowards(source.spatialBlend, dream ? 0.1f : 1f, Time.deltaTime * 0.3f);
            EmitNotes(dream);

            if (dream)
            {
                source.pitch = Mathf.MoveTowards(source.pitch, 1f, Time.deltaTime * 0.5f);
                source.volume = Mathf.MoveTowards(source.volume, 0.6f, Time.deltaTime * 0.4f);
                if (crank != null) crank.Rotate(0, 0, -90f * Time.deltaTime, Space.Self);
                if (dancer != null) dancer.Rotate(0, 120f * Time.deltaTime, 0, Space.Self);
                // The flower dances like the ballerina did: turning with the platform, rising on the beat.
                if (flowerHolder != null && HasFlower)
                    flowerHolder.localPosition = new Vector3(0f, 0.008f + 0.006f * Mathf.Abs(Mathf.Sin(source.time / BeatSeconds * Mathf.PI)), 0f);
                int beat = (int)(source.time / BeatSeconds);
                if (beat != lastBeat) { lastBeat = beat; Beat?.Invoke(beat % 3); }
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

        // ---------------------------------------------------------------- floating music notes

        struct Note { public Transform t; public TextMesh tm; public float age, life, drift; public Color color; }
        readonly System.Collections.Generic.List<Note> notes = new System.Collections.Generic.List<Note>();
        float noteTimer;
        Font noteFont;
        static readonly string[] Glyphs = { "\u266A", "\u266B" };

        /// <summary>Little notes float up out of the open box: bright and on the beat in the dream, few and grey in the nightmare.</summary>
        void EmitNotes(bool dream)
        {
            noteTimer -= Time.deltaTime;
            if (noteTimer <= 0f && source.isPlaying)
            {
                noteTimer = dream ? BeatSeconds : Random.Range(0.9f, 2.2f);
                SpawnNote(dream);
            }
            for (int i = notes.Count - 1; i >= 0; i--)
            {
                var n = notes[i];
                n.age += Time.deltaTime;
                if (n.age >= n.life || n.t == null) { if (n.t != null) Destroy(n.t.gameObject); notes.RemoveAt(i); continue; }
                float k = n.age / n.life;
                n.t.position += new Vector3(Mathf.Sin(n.age * 3f + n.drift) * 0.08f, 0.32f, Mathf.Cos(n.age * 2.3f + n.drift) * 0.05f) * Time.deltaTime;
                var rig = PlayerRig.Instance;
                if (rig != null) n.t.rotation = Quaternion.LookRotation(n.t.position - rig.Head.position);
                var c = n.color; c.a = Mathf.Clamp01(k * 6f) * (1f - k);
                n.tm.color = c;
                notes[i] = n;
            }
        }

        void SpawnNote(bool dream)
        {
            if (notes.Count > 24) return;
            if (noteFont == null) noteFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Music Note");
            go.transform.position = transform.position + new Vector3(Random.Range(-0.1f, 0.1f), 0.3f, Random.Range(-0.08f, 0.08f));
            var tm = go.AddComponent<TextMesh>();
            tm.font = noteFont;
            tm.fontSize = 64;
            tm.characterSize = dream ? 0.006f : 0.0045f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.text = Glyphs[Random.Range(0, Glyphs.Length)];
            go.GetComponent<MeshRenderer>().sharedMaterial = noteFont.material;
            var color = dream ? Color.HSVToRGB(Random.Range(0f, 1f), 0.45f, 1f) : new Color(0.6f, 0.6f, 0.68f);
            tm.color = new Color(color.r, color.g, color.b, 0f);
            notes.Add(new Note { t = go.transform, tm = tm, life = dream ? 3f : 2.2f, drift = Random.value * 6f, color = color });
        }

        void SwapClip(AudioClip clip)
        {
            if (clip == null || source.clip == clip) return;
            float t = source.time;
            source.clip = clip;
            source.time = Mathf.Min(t, clip.length - 0.01f);
            source.Play();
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
