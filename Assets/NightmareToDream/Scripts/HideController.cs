using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Crouching does different things in each Virtual Subjectiveness:
    /// - VS1: crouch behind a tree or bush (or cover your ears/eyes) to hide. Every sound disappears.
    /// - VS2: crouching or sitting still is meditation; at the frozen lake it casts the season spell (FrozenLake).
    /// </summary>
    public class HideController : MonoBehaviour
    {
        public static bool IsHidden { get; private set; }
        /// <summary>Seconds hidden without a break.</summary>
        public static float HiddenTime { get; private set; }

        public float hiddenVolume = 0.03f;

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;

            if (WorldState.Current == World.Nightmare)
            {
                var spot = HidingSpot.Nearest(rig.Head.position, out float dist);
                bool nearCover = spot != null && dist < spot.radius;
                bool hidden = (rig.IsCrouching && nearCover) || rig.IsCoveringHead;
                IsHidden = hidden;
                HiddenTime = hidden ? HiddenTime + Time.deltaTime : 0f;
                AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, hidden ? hiddenVolume : 1f, Time.deltaTime * (hidden ? 1.5f : 4f));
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
