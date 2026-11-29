using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Trees and flowers that dance with you in the dream (matching behaviour:
    /// dancing in the nightmare makes branches reach for you instead).
    ///
    /// For performance it only moves when the movement can be seen: a sway too small to notice (the
    /// nightmare's stillness) settles to rest and stops updating, and plants further away than
    /// Sway Distance hold still. Many trees carry colliders, so every frame they don't move saves physics work.
    /// </summary>
    public class Swayer : MonoBehaviour
    {
        public static bool Dancing;
        public static readonly List<Swayer> All = new List<Swayer>();

        public float degrees = 7f;
        public Transform trunk;
        [Tooltip("Plants further than this from the player hold still (metres).")]
        public float swayDistance = 35f;

        Quaternion baseRotation;
        float phase, amount;
        bool atRest, near = true;
        int checkOffset;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            baseRotation = transform.localRotation;
            phase = Random.value * Mathf.PI * 2f;
            checkOffset = Random.Range(0, 20);
        }

        void Update()
        {
            bool dream = WorldState.Current == World.Dream;
            float target = dream ? (Dancing ? 1f : 0.12f) : 0.03f;
            amount = Mathf.MoveTowards(amount, target, Time.deltaTime * 0.8f);

            // Too small to see: rest, and stop moving the transform (and any colliders under it).
            if (amount * degrees < 0.25f && target * degrees < 0.25f)
            {
                if (!atRest) { transform.localRotation = baseRotation; atRest = true; }
                return;
            }
            // Far away: hold still. Checked every 20 frames, spread out over the plants.
            if ((Time.frameCount + checkOffset) % 20 == 0)
            {
                var rig = PlayerRig.Instance;
                near = rig == null || (transform.position - rig.Head.position).sqrMagnitude < swayDistance * swayDistance;
            }
            if (!near) return;
            atRest = false;
            // In time with the waltz when it plays (one sway per bar), otherwise a slow drift.
            float bar = MusicBox.BarPhase;
            float beat = bar >= 0f ? bar * Mathf.PI * 2f - phase * 0.85f : Time.time * Mathf.PI * 2f * ProceduralAudio.DreamBpm / 60f / 2f;
            transform.localRotation = baseRotation *
                Quaternion.Euler(Mathf.Sin(beat + phase) * degrees * amount, 0f, Mathf.Cos(beat + phase) * degrees * 0.7f * amount);
        }
    }
}
