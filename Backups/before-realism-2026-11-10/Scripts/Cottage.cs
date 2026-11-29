using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The little house in the forest. Its lights turn on once the lantern is lit.
    /// Locked in the nightmare; the door opens when the forest becomes the dream.
    /// The glowing back door (portal) appears after drinking the waking potion.
    /// </summary>
    public class Cottage : MonoBehaviour
    {
        public Light windowLight;
        public Renderer[] windows;
        public Transform doorHinge;
        public Transform doorPoint;
        public WakePortal portal;
        public float reachDistance = 3.5f;

        public bool LightsOn { get; private set; }
        bool reached, opened;

        void Start()
        {
            SetLights(false);
            if (portal != null) portal.gameObject.SetActive(false);
        }

        public void SetLights(bool on)
        {
            LightsOn = on;
            if (windowLight != null) windowLight.enabled = on;
            foreach (var w in windows)
                Mat.Tint(w, on ? new Color(1f, 0.8f, 0.45f) : new Color(0.05f, 0.05f, 0.06f), on ? new Color(1f, 0.7f, 0.3f) * 2f : Color.black);
            if (on) Fx.PlayAt(ProceduralAudio.Chime, transform.position, 0.5f, 1f, 0.6f);
        }

        void Update()
        {
            if (reached || !LightsOn) return;
            var rig = PlayerRig.Instance;
            if (rig == null || doorPoint == null) return;
            if (Vector3.Distance(rig.Head.position, doorPoint.position) < reachDistance)
            {
                reached = true;
                if (GameFlow.Instance != null) GameFlow.Instance.OnCottageReached();
            }
        }

        public void OpenDoor()
        {
            if (opened || doorHinge == null) return;
            opened = true;
            StartCoroutine(Swing());
        }

        IEnumerator Swing()
        {
            Quaternion from = doorHinge.localRotation, to = from * Quaternion.Euler(0, -105f, 0);
            Fx.PlayAt(ProceduralAudio.Footstep, doorHinge.position, 0.6f, 1f, 0.5f);
            for (float t = 0; t < 2f; t += Time.deltaTime)
            {
                doorHinge.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t / 2f));
                yield return null;
            }
            doorHinge.localRotation = to;
        }

        public void ActivatePortal()
        {
            if (portal == null) return;
            portal.gameObject.SetActive(true);
            Fx.Burst(portal.transform.position, new Color(0.6f, 0.95f, 1f), 100, 2f, 0.06f, 2f);
        }
    }
}
