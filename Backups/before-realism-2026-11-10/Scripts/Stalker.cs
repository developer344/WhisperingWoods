using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// "Something is following you." There is no visible monster: only footsteps
    /// behind the player that stop when they stop, and a heartbeat that speeds up.
    /// Calling or dancing in the nightmare makes it come closer (intensity up).
    /// </summary>
    public class Stalker : MonoBehaviour
    {
        public static Stalker Instance { get; private set; }

        public bool active;
        [Range(0, 1)] public float intensity = 0.3f;
        public float restingIntensity = 0.3f;
        public float farDistance = 12f, nearDistance = 4f;
        public float stepInterval = 0.55f;

        AudioSource steps, heart;
        float stepTimer;

        void Awake() => Instance = this;

        void Start()
        {
            var stepsGo = new GameObject("Stalker Footsteps");
            stepsGo.transform.SetParent(transform, false);
            steps = stepsGo.AddComponent<AudioSource>();
            steps.spatialBlend = 1f;
            steps.minDistance = 1.5f;
            steps.maxDistance = 25f;
            steps.rolloffMode = AudioRolloffMode.Linear;
            heart = Fx.Loop(gameObject, ProceduralAudio.Heartbeat, 0f);
        }

        public void Activate()
        {
            if (active) return;
            active = true;
            stepTimer = 1.5f;
        }

        public void Agitate(float amount) => intensity = Mathf.Clamp01(intensity + amount);

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;

            bool dream = WorldState.Current == World.Dream;
            float heartTarget = dream ? 0f : HideController.IsHidden ? 0f : active ? Mathf.Lerp(0.15f, 0.6f, intensity) : 0.08f;
            heart.volume = Mathf.MoveTowards(heart.volume, heartTarget, Time.deltaTime * 0.4f);
            heart.pitch = Mathf.Lerp(0.9f, 1.6f, intensity);
            if (dream || !active) return;

            intensity = Mathf.MoveTowards(intensity, restingIntensity, Time.deltaTime * 0.02f);

            Vector3 fwd = rig.Head.forward; fwd.y = 0; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float dist = Mathf.Lerp(farDistance, nearDistance, intensity);
            steps.transform.position = rig.Head.position - fwd * dist + right * Mathf.Sin(Time.time * 0.3f) * 2f;

            if (rig.MoveSpeed > 0.4f && !HideController.IsHidden)
            {
                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f)
                {
                    stepTimer = stepInterval * Random.Range(0.9f, 1.1f);
                    steps.pitch = Random.Range(0.8f, 1.05f);
                    steps.PlayOneShot(ProceduralAudio.Footstep, Mathf.Lerp(0.4f, 1f, intensity));
                }
            }
            else
            {
                stepTimer = Mathf.Max(stepTimer, 0.3f);
            }
        }
    }
}
