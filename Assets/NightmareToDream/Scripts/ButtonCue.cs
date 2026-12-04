using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// "Which button?" answered on your own hand: a small golden spark pulses on the fingertip that rests
    /// on the button a lesson is about (index finger = trigger, middle finger = grip, thumb = sticks and
    /// A / B / X / Y), and that controller ticks softly. Drawn in front of everything, so the hand never
    /// hides it. Used by the controller lessons in the tower.
    /// </summary>
    public class ButtonCue : MonoBehaviour
    {
        public enum Finger { Index = 0, Middle = 1, Thumb = 4 }
        /// <summary>The exact button to mark on the controller model.</summary>
        public enum Button { Thumbstick, Trigger, Grip, Primary, Secondary }

        static ButtonCue instance;

        Transform[] sparks = new Transform[2];
        Renderer[] renderers = new Renderer[2];
        bool[] on = new bool[2];
        Finger finger;
        string button;   // controller-model button to mark; null = just the finger
        float remaining, tick;
        static readonly Color Gold = new Color(1f, 0.82f, 0.35f);

        /// <summary>Marks a finger on the left and/or right hand for a while.</summary>
        public static void Show(Finger f, bool left, bool right, float seconds = 20f)
        {
            if (instance == null) instance = new GameObject("Button Cue").AddComponent<ButtonCue>();
            instance.finger = f;
            instance.button = null;
            instance.on[0] = left;
            instance.on[1] = right;
            instance.remaining = seconds;
        }

        /// <summary>Marks a button on the left and/or right controller (falls back to the finger that rests on it).</summary>
        public static void Show(Button b, bool left, bool right, float seconds = 20f)
        {
            Show(b == Button.Trigger ? Finger.Index : b == Button.Grip ? Finger.Middle : Finger.Thumb, left, right, seconds);
            instance.button = b == Button.Thumbstick ? "thumbstick" : b == Button.Trigger ? "trigger" : b == Button.Grip ? "grip"
                : b == Button.Primary ? "primary" : "secondary";
        }

        public static void Hide() { if (instance != null) instance.remaining = 0f; }

        void Awake()
        {
            var mesh = MeshFactory.Sphere(2).ToMesh("Button Cue Spark");
            var mat = Mat.Get(Mat.GlowOnTop);
            if (mat == null || mat.shader == null || mat.shader.name != "NTD/GlowOnTop") mat = Mat.Get(Mat.Glow);
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject(i == 0 ? "Left Spark" : "Right Spark");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Mat.Tint(r, Gold, Gold * 2f);
                sparks[i] = go.transform;
                renderers[i] = r;
                go.SetActive(false);
            }
        }

        void LateUpdate()
        {
            remaining -= Time.deltaTime;
            var rig = PlayerRig.Instance;
            var avatar = WitchAvatar.Instance;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            tick -= Time.deltaTime;
            bool doTick = tick <= 0f;
            if (doTick) tick = 0.9f;
            for (int i = 0; i < 2; i++)
            {
                bool show = remaining > 0f && on[i] && rig != null;
                Vector3 p = default;
                if (show)
                {
                    bool onButton = avatar != null && button != null && avatar.ControllerButton(i == 1, button, out p);
                    if (!onButton && (avatar == null || !avatar.FingerTip(i == 1, (int)finger, out p)))
                    {
                        // No virtual hand: mark the controller itself.
                        var hand = i == 1 ? rig.RightHand : rig.LeftHand;
                        show = hand != null;
                        if (show) p = hand.position;
                    }
                }
                if (sparks[i].gameObject.activeSelf != show) sparks[i].gameObject.SetActive(show);
                if (!show) continue;
                sparks[i].position = p;
                sparks[i].localScale = Vector3.one * (0.012f + 0.008f * pulse);
                Mat.Tint(renderers[i], Gold, Gold * (1.2f + 1.8f * pulse));
                if (doTick) PlayerRig.Haptic(i == 1 ? 1 : -1, 0.12f, 0.03f);
            }
        }
    }
}
