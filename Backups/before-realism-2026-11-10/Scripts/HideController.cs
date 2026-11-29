using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Crouching does different things in each world (matching behaviour):
    /// - Nightmare: crouch behind a bush (or cover your ears/eyes) to hide. All sounds fade away.
    /// - Dream: crouch or sit still to meditate, which changes the season.
    /// </summary>
    public class HideController : MonoBehaviour
    {
        public static bool IsHidden { get; private set; }

        public float hiddenVolume = 0.04f;
        public float keepGoingAfter = 4f;
        public float meditateSeconds = 3f;
        public float stillSpeed = 0.25f;

        float hiddenTime, stillTime;
        bool toldKeepGoingOnce, toldThisHide, promptedCrouch, meditated, toldMeditate;

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;

            if (WorldState.Current == World.Nightmare)
            {
                var spot = HidingSpot.Nearest(rig.Head.position, out float dist);
                bool nearBush = spot != null && dist < spot.radius;
                bool hidden = (rig.IsCrouching && nearBush) || rig.IsCoveringHead;

                bool stalked = Stalker.Instance != null && Stalker.Instance.active;
                if (nearBush && !rig.IsCrouching && !promptedCrouch && stalked)
                {
                    promptedCrouch = true;
                    PromptUI.Show("Crouch here to hide.", 4f);
                }

                IsHidden = hidden;
                if (hidden)
                {
                    hiddenTime += Time.deltaTime;
                    if (hiddenTime > keepGoingAfter && !toldThisHide)
                    {
                        toldThisHide = true;
                        PromptUI.Show(toldKeepGoingOnce
                            ? "You must keep going."
                            : "You are safe here. But you must keep going: it's the only way out. You can come back here any time you feel scared.", 7f);
                        toldKeepGoingOnce = true;
                    }
                }
                else
                {
                    hiddenTime = 0f;
                    toldThisHide = false;
                }
                AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, hidden ? hiddenVolume : 1f, Time.deltaTime * 1.2f);
            }
            else
            {
                IsHidden = false;
                AudioListener.volume = Mathf.MoveTowards(AudioListener.volume, 1f, Time.deltaTime);
                UpdateMeditation(rig);
            }
        }

        void UpdateMeditation(PlayerRig rig)
        {
            if (!rig.IsCrouching)
            {
                stillTime = 0f;
                meditated = false;
                return;
            }
            if (!toldMeditate)
            {
                toldMeditate = true;
                PromptUI.Show("Stay still and breathe...", 3f);
            }
            stillTime = rig.HeadSpeed < stillSpeed ? stillTime + Time.deltaTime : 0f;
            if (stillTime > meditateSeconds && !meditated && SeasonManager.Instance != null)
            {
                meditated = true;
                SeasonManager.Instance.Next();
            }
        }

        void OnDestroy() => AudioListener.volume = 1f;
    }
}
