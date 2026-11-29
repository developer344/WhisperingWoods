using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Trees and flowers that dance with you in the dream (matching behaviour:
    /// dancing in the nightmare makes branches reach for you instead).
    /// </summary>
    public class Swayer : MonoBehaviour
    {
        public static bool Dancing;
        public static readonly List<Swayer> All = new List<Swayer>();

        public float degrees = 7f;
        public Transform trunk;

        Quaternion baseRotation;
        float phase, amount;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            baseRotation = transform.localRotation;
            phase = Random.value * Mathf.PI * 2f;
        }

        void Update()
        {
            bool dream = WorldState.Current == World.Dream;
            float target = dream ? (Dancing ? 1f : 0.12f) : 0.03f;
            amount = Mathf.MoveTowards(amount, target, Time.deltaTime * 0.8f);
            float beat = Time.time * Mathf.PI * 2f * ProceduralAudio.DreamBpm / 60f / 2f;
            transform.localRotation = baseRotation *
                Quaternion.Euler(Mathf.Sin(beat + phase) * degrees * amount, 0f, Mathf.Cos(beat + phase) * degrees * 0.7f * amount);
        }
    }
}
