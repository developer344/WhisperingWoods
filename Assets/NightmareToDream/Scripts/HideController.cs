using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Crouching does different things in each Virtual Subjectiveness:
    /// - VS1: to hide you must be inside a bush AND crouch; HiddenTime (the Rune of Stillness needs 5 s)
    ///   only counts while you also keep still. Every sound fades while hidden. Covering your head is a
    ///   scared reaction: it muffles the sounds too, but it doesn't hide you.
    /// - VS2: crouching or sitting still is meditation; at the frozen lake it casts the season spell (FrozenLake).
    /// </summary>
    public class HideController : MonoBehaviour
    {
        public static bool IsHidden { get; private set; }
        /// <summary>Seconds hidden and still (it pauses while you move, and resets when you stop hiding).</summary>
        public static float HiddenTime { get; private set; }

        public float hiddenVolume = 0.03f;
        [Tooltip("How close to a bush's centre counts as inside it (metres).")]
        public float insideBush = 1.4f;
        [Tooltip("Head speed below which you count as keeping still (m/s).")]
        public float stillSpeed = 0.3f;

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;

            if (WorldState.Current == World.Nightmare)
            {
                var spot = HidingSpot.Nearest(rig.Head.position, out float dist);
                bool inBush = spot != null && dist < Mathf.Min(spot.radius, insideBush);
                bool hidden = inBush && rig.IsCrouching;
                IsHidden = hidden;
                if (!hidden) HiddenTime = 0f;
                else if (rig.HeadSpeed < stillSpeed) HiddenTime += Time.deltaTime;
                bool muffled = hidden || rig.IsCoveringHead;
                AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, muffled ? hiddenVolume : 1f, Time.deltaTime * (muffled ? 1.5f : 4f));
            }
            else
            {
                IsHidden = false;
                HiddenTime = 0f;
                AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, 1f, Time.deltaTime);
            }
        }

        void OnDestroy()
        {
            AudioListener.volume = 1f;
            IsHidden = false;
            HiddenTime = 0f;
        }
    }
}
