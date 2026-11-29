using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>
    /// The magic wand from the stand beside the cottage door.
    /// Spell = draw a big circle in the air with the wand tip.
    /// - Nightmare: breaks the curse of a cursed place nearby.
    /// - Dream: blows a bubble you can pop.
    /// Editor: F10 casts the spell.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Wand : MonoBehaviour
    {
        public static Wand Instance { get; private set; }

        public Transform tip;
        public float castRange = 9f;
        public float minRadius = 0.08f, maxRadius = 0.7f;
        [Range(200f, 360f)] public float requiredDegrees = 300f;
        public float strokeSeconds = 1.8f;

        public bool IsHeld => grab != null && grab.isSelected;

        XRGrabInteractable grab;
        TrailRenderer trail;
        Renderer tipRenderer;
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<float> times = new List<float>();
        float cooldown;
        bool announced;

        void Awake()
        {
            Instance = this;
            grab = GetComponent<XRGrabInteractable>();
            grab.selectEntered.AddListener(OnGrabbed);
            if (tip == null) tip = transform;
            tipRenderer = tip.GetComponent<Renderer>();
            trail = tip.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.8f;
            trail.startWidth = 0.02f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.01f;
            trail.sharedMaterial = Mat.Particle;
            trail.startColor = new Color(0.6f, 0.9f, 1f, 0.9f);
            trail.endColor = new Color(0.8f, 0.6f, 1f, 0f);
            trail.emitting = false;
        }

        void OnDestroy()
        {
            if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            if (!announced)
            {
                announced = true;
                Fx.Burst(tip.position, new Color(0.6f, 0.9f, 1f), 30, 1f, 0.03f);
            }
            if (GameFlow.Instance != null) GameFlow.Instance.OnWandTaken();
        }

        void Update()
        {
            cooldown -= Time.deltaTime;
            trail.emitting = IsHeld;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
            Mat.Tint(tipRenderer, new Color(0.7f, 0.9f, 1f), new Color(0.5f, 0.8f, 1f) * (IsHeld ? 2f + pulse : 0.6f + pulse));

#if UNITY_EDITOR
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F10)) { Cast(); return; }
#endif
            if (!IsHeld) { points.Clear(); times.Clear(); return; }

            float now = Time.time;
            points.Add(tip.position);
            times.Add(now);
            while (times.Count > 0 && now - times[0] > strokeSeconds) { times.RemoveAt(0); points.RemoveAt(0); }
            if (cooldown <= 0f && IsCircle()) Cast();
        }

        bool IsCircle()
        {
            int n = points.Count;
            if (n < 20) return false;
            Vector3 c = Vector3.zero;
            foreach (var p in points) c += p;
            c /= n;

            float avg = 0f;
            foreach (var p in points) avg += (p - c).magnitude;
            avg /= n;
            if (avg < minRadius || avg > maxRadius) return false;

            // The dominant rotation axis of the stroke gives the plane of the circle.
            Vector3 normal = Vector3.zero;
            for (int i = 1; i < n; i++) normal += Vector3.Cross(points[i - 1] - c, points[i] - c);
            if (normal.sqrMagnitude < 1e-8f) return false;
            normal.Normalize();

            float swept = 0f, spread = 0f;
            for (int i = 1; i < n; i++)
            {
                Vector3 a = Vector3.ProjectOnPlane(points[i - 1] - c, normal);
                Vector3 b = Vector3.ProjectOnPlane(points[i] - c, normal);
                swept += Vector3.SignedAngle(a, b, normal);
                spread += Mathf.Abs((points[i] - c).magnitude - avg);
            }
            spread /= n;
            return Mathf.Abs(swept) >= requiredDegrees && spread < avg * 0.45f;
        }

        public void Cast()
        {
            cooldown = 1.5f;
            points.Clear();
            times.Clear();
            Vector3 at = tip.position;
            Fx.Burst(at, new Color(0.7f, 0.9f, 1f), 50, 2.5f, 0.05f);
            Fx.PlayAt(ProceduralAudio.Chime, at, 0.8f, 0.5f, 1.2f);

            if (WorldState.Current == World.Dream)
            {
                Bubble.Spawn(at + tip.forward * 0.35f, Random.Range(0.15f, 0.3f));
                return;
            }

            var site = CursedSite.NearestUnlifted(at, castRange);
            if (site != null) site.Lift();
            else PromptUI.Show("The spell sparkles, but nothing here is cursed. Find a cursed place first.", 4f);
        }
    }
}
