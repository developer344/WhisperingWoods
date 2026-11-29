using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>The glowing back door of the cottage. Walk into it to wake up.</summary>
    public class WakePortal : MonoBehaviour
    {
        public float enterDistance = 0.9f;
        Renderer rend;
        bool used;

        void Awake() => rend = GetComponentInChildren<Renderer>();

        void Update()
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2f);
            Mat.Tint(rend, new Color(0.8f, 0.95f, 1f), new Color(0.6f, 0.9f, 1f) * (1.5f + pulse * 1.5f));
            var rig = PlayerRig.Instance;
            if (used || rig == null) return;
            Vector3 d = rig.Head.position - transform.position; d.y = 0;
            if (d.magnitude < enterDistance)
            {
                used = true;
                if (GameFlow.Instance != null) GameFlow.Instance.WakeUp();
            }
        }
    }
}
