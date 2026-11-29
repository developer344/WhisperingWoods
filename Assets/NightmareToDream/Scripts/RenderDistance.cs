using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Draws things only as far as they can be seen, for a steady frame rate on Quest.
    ///
    /// - The camera stops drawing where the fog has swallowed everything (about 55 m in the nightmare's
    ///   thick fog, the full view distance in the clear dream). It follows the fog as it thins.
    /// - Small things are drawn only nearby, by layer (the scene builder puts them there):
    ///     Detail  grass, ferns, flowers, toadstools, reeds, small rocks
    ///     Props   bushes, big rocks, stumps, fallen branches
    ///   Trees, signs, the shrine and everything else are drawn out to the camera's far plane.
    /// - Small lights (glowflies, signs, lanterns) switch off when far away, in the woods.
    /// Added automatically by PlayerRig.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public class RenderDistance : MonoBehaviour
    {
        public const string DetailLayer = "Detail", PropsLayer = "Props";

        [Header("Draw distances (metres): nightmare / dream")]
        public Vector2 detail = new Vector2(20f, 32f);
        public Vector2 props = new Vector2(38f, 60f);
        public Vector2 lights = new Vector2(28f, 40f);
        [Tooltip("The camera stops drawing where the fog lets less than this much through.")]
        [Range(0.005f, 0.2f)] public float fogCutoff = 0.02f;
        [Tooltip("Never draw nearer than this, even in thick fog.")]
        public float minFar = 40f;
        [Tooltip("Never draw further than this (WorldState's View Distance wins when set).")]
        public float maxFar = 160f;

        Camera cam;
        int detailLayer = -1, propsLayer = -1;
        readonly float[] cull = new float[32];
        float lastFar = -1f, lastDetail = -1f, lastProps = -1f, lightTimer;
        readonly List<Light> culledLights = new List<Light>();

        void Start()
        {
            var rig = PlayerRig.Instance;
            cam = rig != null && rig.Head != null ? rig.Head.GetComponent<Camera>() : Camera.main;
            detailLayer = LayerMask.NameToLayer(DetailLayer);
            propsLayer = LayerMask.NameToLayer(PropsLayer);
            if (cam != null) cam.layerCullSpherical = true;   // the same distance whichever way you look

            // Only in the woods (the tower's candles switch their own lights).
            if (WorldState.Instance == null) return;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) continue;
                if (rig != null && rig.Origin != null && l.transform.IsChildOf(rig.Origin)) continue;   // the wand
                if (l.GetComponentInParent<Wand>() != null || l.GetComponentInParent<Pip>() != null || l.GetComponentInParent<Unicorn>() != null) continue;
                culledLights.Add(l);
            }
        }

        void LateUpdate()
        {
            if (cam == null) return;
            var ws = WorldState.Instance;
            float blend = ws != null ? ws.blend : 0f;
            float far = Mathf.Max(minFar, Mathf.Min(ws != null ? ws.viewDistance : maxFar, FogDistance()));
            float d = Mathf.Min(far, Mathf.Lerp(detail.x, detail.y, blend));
            float p = Mathf.Min(far, Mathf.Lerp(props.x, props.y, blend));

            // Only touch the camera when something changed by a few centimetres.
            if (Mathf.Abs(far - lastFar) > 0.05f) { cam.farClipPlane = far; lastFar = far; }
            if (Mathf.Abs(d - lastDetail) > 0.05f || Mathf.Abs(p - lastProps) > 0.05f)
            {
                if (detailLayer >= 0) cull[detailLayer] = d;
                if (propsLayer >= 0) cull[propsLayer] = p;
                cam.layerCullDistances = cull;
                lastDetail = d; lastProps = p;
            }

            lightTimer -= Time.deltaTime;
            if (lightTimer <= 0f && culledLights.Count > 0)
            {
                lightTimer = 0.25f;
                Vector3 eye = cam.transform.position;
                float range = Mathf.Lerp(lights.x, lights.y, blend);
                foreach (var l in culledLights)
                {
                    if (l == null) continue;
                    // A light still counts while its glow could reach something you can see.
                    bool near = (l.transform.position - eye).sqrMagnitude < (range + l.range) * (range + l.range);
                    if (l.enabled != near) l.enabled = near;
                }
            }
        }

        /// <summary>How far until the fog lets only fogCutoff of the light through.</summary>
        float FogDistance()
        {
            if (!RenderSettings.fog) return float.MaxValue;
            float k = -Mathf.Log(fogCutoff);
            switch (RenderSettings.fogMode)
            {
                case FogMode.Exponential: return RenderSettings.fogDensity > 1e-5f ? k / RenderSettings.fogDensity : float.MaxValue;
                case FogMode.ExponentialSquared: return RenderSettings.fogDensity > 1e-5f ? Mathf.Sqrt(k) / RenderSettings.fogDensity : float.MaxValue;
                default: return RenderSettings.fogEndDistance;
            }
        }
    }
}
