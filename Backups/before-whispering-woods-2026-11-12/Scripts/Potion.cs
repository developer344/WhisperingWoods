using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>Pick up the potion and bring it to your mouth to drink it.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Potion : MonoBehaviour
    {
        public float drinkDistance = 0.2f;
        XRGrabInteractable grab;
        bool drunk;

        void Awake() => grab = GetComponent<XRGrabInteractable>();

        void Update()
        {
            if (drunk) return;
            var rig = PlayerRig.Instance;
            bool atMouth = rig != null && grab.isSelected && Vector3.Distance(transform.position, rig.Mouth) < drinkDistance;
#if UNITY_EDITOR
            atMouth |= PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F11);
#endif
            if (!atMouth) return;
            drunk = true;
            Fx.Burst(transform.position, new Color(1f, 0.6f, 0.9f), 60, 1.5f);
            Fx.Play2D(ProceduralAudio.Splash, 0.6f, 1.4f);
            if (GameFlow.Instance != null) GameFlow.Instance.OnPotionDrunk();
            gameObject.SetActive(false);
        }
    }
}
