using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The cries and rustling from the bushes. They are the forest animals in both Virtual
    /// Subjectivenesses; the nightmare self hears them slowed down and threatening, from hiding
    /// places around them. The dream self hears the same calls as they are.
    /// </summary>
    public class AmbientCalls : MonoBehaviour
    {
        public float minGap = 10f, maxGap = 20f;
        float timer = 3f;

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            bool dream = WorldState.Current == World.Dream;
            timer = dream ? Random.Range(minGap * 2f, maxGap * 2f) : Random.Range(minGap, maxGap);

            // The animals that really hide in the bushes (no owls: Pip is the only owl).
            AudioClip[] clips = { ProceduralAudio.Chirp, ProceduralAudio.Yip, ProceduralAudio.Snort };
            var clip = clips[Random.Range(0, clips.Length)];
            if (dream)
            {
                // A revealed animal calls now and then.
                Creature caller = null;
                foreach (var c in Creature.All) if (c.Revealed && Random.value < 0.5f) { caller = c; break; }
                if (caller != null) Fx.PlayAt(caller.Call, caller.transform.position, 0.5f, 1f, Random.Range(0.95f, 1.1f));
                return;
            }

            // Nightmare: from a nearby bush, slowed down and deep.
            Vector3 from = rig.Head.position + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * Random.Range(7f, 15f);
            float best = float.MaxValue;
            foreach (var s in HidingSpot.All)
            {
                float d = Vector3.Distance(s.transform.position, rig.Head.position);
                if (d > 5f && d < 18f && Random.value < 0.5f && d < best) { best = d; from = s.transform.position + Vector3.up * 0.6f; }
            }
            // Quieter when the distant-animals layer exists, so the single calls don't compete with it.
            Fx.PlayAt(clip, from, ProceduralAudio.File("AMB_Nightmare_Animals") != null ? 0.45f : 0.9f, 1f, Random.Range(0.45f, 0.62f));
            {
                var c_p_Bush_Rustle = ProceduralAudio.Slot("Bush_Rustle", ProceduralAudio.Footstep, Random.Range(1.4f, 1.8f), out var p_Bush_Rustle);
                float bushVol = 0.5f;
                // With designed files: slower and each time a different speed (0.65–0.9), and quieter, so it creeps instead of startles.
                if (ProceduralAudio.HasAny("Bush_Rustle")) { p_Bush_Rustle = Random.Range(0.65f, 0.9f); bushVol = 0.3f; }
                Fx.PlayAt(c_p_Bush_Rustle, from, bushVol, 1f, p_Bush_Rustle);
            }
        }
    }
}
