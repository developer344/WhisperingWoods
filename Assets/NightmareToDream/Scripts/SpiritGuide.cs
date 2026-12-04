using TMPro;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A physical instruction instead of a paragraph: a small glowing figure (Pip's magic) that acts out
    /// the gesture you need, beside the message card, and what it does. It faces you and mirrors you,
    /// like a dance teacher, so its wand hand is on the same side as yours.
    ///
    ///   Touch       wand tip to a little light, which flares         (catch glowflies, place runes)
    ///   Shake       shakes the wand, which brightens                 (wake the glowflies)
    ///   Lift        points the wand at a log and shakes: it floats   (Levitara)
    ///   Crouch      crouches into a bush and keeps still             (hide; and the season spell)
    ///   Whistle     hand to the mouth, a note rises                  (call)
    ///   Dance       sways and waves both hands, a flower opens       (dance)
    ///   Jump        bends and jumps
    /// SpiritGuide.Show(gesture, caption) shows it for a few loops; it fades away on its own.
    /// </summary>
    public class SpiritGuide : MonoBehaviour
    {
        public enum Gesture { Touch, Shake, Lift, Crouch, Whistle, Dance, Jump }

        static SpiritGuide instance;

        [Tooltip("Height of the little figure, in metres.")]
        public float figureHeight = 0.55f;
        public Color glow = new Color(0.6f, 0.85f, 1f);

        Transform root, body, head, wand, wandTip, prop, bush, flower, note;
        Transform[] limbs;   // left upper arm, left forearm, right upper arm, right forearm, left thigh, left shin, right thigh, right shin
        Transform[] hands, feet;
        Renderer propRenderer, flowerRenderer, noteRenderer;
        TextMeshPro caption;
        Gesture gesture;
        float time, remaining, appear;
        bool active;

        public static bool Showing => instance != null && instance.active;

        /// <summary>Acts out a gesture for a while (seconds), with a two- or three-word caption.</summary>
        public static void Show(Gesture g, string caption, float seconds = 7f)
        {
            if (instance == null) instance = new GameObject("Spirit Guide").AddComponent<SpiritGuide>();
            instance.Begin(g, caption, seconds);
        }

        public static void Hide() { if (instance != null) instance.remaining = Mathf.Min(instance.remaining, 0.01f); }

        void Awake()
        {
            instance = this;
            root = new GameObject("Figure").transform;
            root.SetParent(transform, false);
            var sphere = MeshFactory.Sphere(2).ToMesh("Guide Sphere");
            var cyl = MeshFactory.Cylinder(10).ToMesh("Guide Limb");
            var torso = MeshFactory.RoundedBox(new Vector3(0.32f, 0.48f, 0.18f), 0.08f, 2).ToMesh("Guide Torso");

            body = Part("Body", root, torso, new Vector3(0, 1.14f, 0), Vector3.one).transform;
            head = Part("Head", root, sphere, new Vector3(0, 1.55f, 0), Vector3.one * 0.22f).transform;
            limbs = new Transform[8];
            for (int i = 0; i < 8; i++) limbs[i] = Part("Limb", root, cyl, Vector3.zero, new Vector3(i < 4 ? 0.075f : 0.1f, 0.5f, i < 4 ? 0.075f : 0.1f)).transform;
            hands = new[] { Part("Hand", root, sphere, Vector3.zero, Vector3.one * 0.09f).transform, Part("Hand", root, sphere, Vector3.zero, Vector3.one * 0.09f).transform };
            feet = new[] { Part("Foot", root, sphere, Vector3.zero, new Vector3(0.1f, 0.06f, 0.16f)).transform, Part("Foot", root, sphere, Vector3.zero, new Vector3(0.1f, 0.06f, 0.16f)).transform };
            wand = Part("Wand", root, cyl, Vector3.zero, new Vector3(0.025f, 0.17f, 0.025f)).transform;
            wandTip = Part("Wand Tip", root, sphere, Vector3.zero, Vector3.one * 0.05f).transform;

            // Props that show what the gesture does.
            prop = Part("Light", root, sphere, Vector3.zero, Vector3.one * 0.09f).transform;
            propRenderer = prop.GetComponent<Renderer>();
            bush = Part("Bush", root, sphere, new Vector3(0.36f, 0.3f, 0.12f), new Vector3(0.6f, 0.55f, 0.5f)).transform;
            Mat.Tint(bush.GetComponent<Renderer>(), new Color(0.25f, 0.55f, 0.3f), new Color(0.2f, 0.5f, 0.25f) * 0.8f);
            flower = Part("Flower", root, sphere, new Vector3(0.42f, 0.12f, 0.15f), Vector3.one * 0.08f).transform;
            flowerRenderer = flower.GetComponent<Renderer>();
            var disc = Part("Ground", root, cyl, new Vector3(0, -0.01f, 0), new Vector3(1.3f, 0.01f, 1.3f));
            Mat.Tint(disc.GetComponent<Renderer>(), glow * 0.25f, glow * 0.25f);

            var noteGo = TextStyle.Create("Note", root, new Vector3(0, 1.75f, 0.1f), 0.22f, 0f, TextAlignmentOptions.Center, TextStyle.Gold, TextStyle.BodyFont, 4996, true);
            noteGo.text = "♪";
            note = noteGo.transform;
            noteRenderer = noteGo.GetComponent<Renderer>();

            caption = TextStyle.Create("Caption", transform, Vector3.zero, 0.03f, 0.5f, TextAlignmentOptions.Center, TextStyle.Ink, TextStyle.BoldFont, 4997, true);
            gameObject.SetActive(false);
        }

        GameObject Part(string name, Transform parent, Mesh mesh, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            // Self-lit and always in front of the world: walls, trees and bushes never cut into the figure.
            var onTop = Mat.Get(Mat.GlowOnTop);
            r.sharedMaterial = onTop != null && onTop.shader != null && onTop.shader.name == "NTD/GlowOnTop" ? onTop : Mat.Get(Mat.Glow);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Mat.Tint(r, glow, glow * 1.1f);
            return go;
        }

        void Begin(Gesture g, string text, float seconds)
        {
            if (!active || gesture != g) time = 0f;
            gesture = g;
            remaining = seconds;
            caption.text = text ?? "";
            if (!active) { appear = 0f; Place(true); { var c_p_Guide_Appear = ProceduralAudio.Slot("Guide_Appear", ProceduralAudio.Chime, 1.9f, out var p_Guide_Appear); Fx.Play2D(c_p_Guide_Appear, 0.25f, p_Guide_Appear); } }
            active = true;
            gameObject.SetActive(true);
            bush.gameObject.SetActive(g == Gesture.Crouch);
            flower.gameObject.SetActive(g == Gesture.Dance);
            prop.gameObject.SetActive(g == Gesture.Touch || g == Gesture.Lift);
            note.gameObject.SetActive(false);
        }

        /// <summary>To the right of the message card, a little below it, turned to face you.</summary>
        void Place(bool snap)
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            Vector3 fwd = rig.Head.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 target = rig.Head.position + fwd * 1.15f + right * 0.55f + Vector3.up * -0.82f;
            float k = snap ? 1f : 1f - Mathf.Exp(-Time.deltaTime * 3f);
            transform.position = Vector3.Lerp(transform.position, target, k);
            Vector3 look = rig.Head.position - transform.position; look.y = 0;
            if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look);
        }

        void Update()
        {
            if (!active) return;
            remaining -= Time.deltaTime;
            appear = Mathf.MoveTowards(appear, remaining > 0f ? 1f : 0f, Time.deltaTime * 3f);
            if (remaining <= 0f && appear <= 0f) { active = false; gameObject.SetActive(false); return; }
            time += Time.deltaTime;
            Place(false);
            float s = figureHeight / 1.6f;
            root.localScale = Vector3.one * s * Mathf.SmoothStep(0f, 1f, appear);
            caption.transform.localPosition = new Vector3(0, -0.04f, 0);
            caption.transform.localRotation = Quaternion.Euler(0, 180f, 0);   // the figure faces you; so does its caption
            Pose();
        }

        // ------------------------------------------------------------------ the poses (a 1.6 m figure, scaled)

        void Pose()
        {
            float t = time;
            // The figure faces +Z (you). Its left hand (-X) is on your right: it holds the wand, mirroring you.
            float hipY = 0.88f, lean = 0f, sway = 0f, lift = 0f;
            Vector3 wandHand = new Vector3(-0.24f, 0.92f, 0.08f), otherHand = new Vector3(0.24f, 0.92f, 0.05f);
            Vector3 wandDir = new Vector3(0, 0.35f, 1f);
            Color propColor = glow;
            float propGlow = 1f;
            note.gameObject.SetActive(false);

            switch (gesture)
            {
                case Gesture.Touch:
                {
                    float c = Mathf.Repeat(t, 2.4f), reach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c / 0.8f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c - 1.5f) / 0.7f)));
                    Vector3 orb = new Vector3(-0.3f, 1.22f, 0.62f);
                    prop.localPosition = orb + Vector3.up * Mathf.Sin(t * 2f) * 0.01f;
                    wandHand = Vector3.Lerp(new Vector3(-0.24f, 1.0f, 0.18f), orb - new Vector3(0, 0.05f, 0.27f), reach);
                    wandDir = (orb - wandHand).normalized;
                    bool touching = c > 0.75f && c < 1.5f;
                    propGlow = touching ? 3.5f : 1f;
                    propColor = touching ? TextStyle.Gold : glow;
                    break;
                }
                case Gesture.Shake:
                {
                    float c = Mathf.Repeat(t, 2.2f);
                    float shake = c < 1.3f ? Mathf.Sin(t * 26f) * 0.07f : 0f;
                    wandHand = new Vector3(-0.26f, 1.12f + shake, 0.32f);
                    wandDir = new Vector3(0, 0.6f, 1f);
                    propGlow = c < 1.3f ? 3f : 1f;
                    break;
                }
                case Gesture.Lift:
                {
                    float c = Mathf.Repeat(t, 3.4f);
                    Vector3 log = new Vector3(-0.75f, 0.2f, 0.5f);
                    float shaking = c > 0.9f && c < 2f ? 1f : 0f;
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c - 1.6f) / 0.8f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c - 2.9f) / 0.5f)));
                    prop.localPosition = log + Vector3.up * up * 0.45f;
                    prop.localScale = new Vector3(0.3f, 0.07f, 0.07f);
                    wandHand = new Vector3(-0.32f, 1.25f + shaking * Mathf.Sin(t * 26f) * 0.06f, 0.36f);
                    wandDir = (prop.localPosition - wandHand).normalized;
                    propGlow = 1f + 2f * up;
                    break;
                }
                case Gesture.Crouch:
                {
                    float c = Mathf.Repeat(t, 4f);
                    float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c / 0.7f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c - 3.1f) / 0.7f)));
                    hipY = Mathf.Lerp(0.88f, 0.42f, down);
                    lean = 18f * down;
                    wandHand = Vector3.Lerp(wandHand, new Vector3(-0.2f, hipY + 0.12f, 0.3f), down);
                    otherHand = Vector3.Lerp(otherHand, new Vector3(0.2f, hipY + 0.12f, 0.3f), down);
                    break;
                }
                case Gesture.Whistle:
                {
                    float c = Mathf.Repeat(t, 2.6f);
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(c / 0.6f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((c - 2f) / 0.5f)));
                    otherHand = Vector3.Lerp(otherHand, new Vector3(0.04f, 1.47f, 0.16f), up);
                    if (c > 0.7f && c < 2f)
                    {
                        note.gameObject.SetActive(true);
                        float k = (c - 0.7f) / 1.3f;
                        note.localPosition = new Vector3(0.12f + k * 0.15f, 1.55f + k * 0.35f, 0.2f);
                        note.localRotation = Quaternion.Euler(0, 180f, 0);
                    }
                    break;
                }
                case Gesture.Dance:
                {
                    sway = Mathf.Sin(t * 3f) * 16f;
                    hipY = 0.88f + Mathf.Abs(Mathf.Sin(t * 3f)) * 0.04f;
                    wandHand = new Vector3(-0.3f + Mathf.Cos(t * 4f) * 0.12f, 1.45f + Mathf.Sin(t * 4f) * 0.15f, 0.12f);
                    otherHand = new Vector3(0.3f + Mathf.Cos(t * 4f + 2f) * 0.12f, 1.45f + Mathf.Sin(t * 4f + 2f) * 0.15f, 0.12f);
                    wandDir = Vector3.up;
                    float open = Mathf.Clamp01((Mathf.Repeat(t, 6f) - 1.5f) / 2f);
                    flower.localScale = Vector3.one * Mathf.Lerp(0.05f, 0.16f, open);
                    Mat.Tint(flowerRenderer, new Color(1f, 0.6f, 0.85f), new Color(1f, 0.5f, 0.8f) * (0.6f + 2f * open));
                    break;
                }
                case Gesture.Jump:
                {
                    float c = Mathf.Repeat(t, 2f);
                    float bend = c < 0.4f ? Mathf.Sin(c / 0.4f * Mathf.PI) : 0f;
                    lift = c > 0.4f && c < 1f ? Mathf.Sin((c - 0.4f) / 0.6f * Mathf.PI) * 0.35f : 0f;
                    hipY = 0.88f - bend * 0.2f;
                    wandHand.y += lift * 0.6f; otherHand.y += lift * 0.6f;
                    break;
                }
            }

            if (prop.gameObject.activeSelf)
            {
                if (gesture != Gesture.Lift) prop.localScale = Vector3.one * 0.09f;
                Mat.Tint(propRenderer, propColor, propColor * propGlow);
            }

            // Body: hips, torso (leaning, swaying), head.
            Quaternion bodyRot = Quaternion.Euler(lean, sway, 0f);
            Vector3 pelvis = new Vector3(0, hipY + lift, 0);
            body.localPosition = pelvis + bodyRot * new Vector3(0, 0.26f, 0);
            body.localRotation = bodyRot;
            head.localPosition = pelvis + bodyRot * new Vector3(0, 0.67f, 0);
            Vector3 shoulderL = pelvis + bodyRot * new Vector3(-0.19f, 0.5f, 0), shoulderR = pelvis + bodyRot * new Vector3(0.19f, 0.5f, 0);
            wandHand.y += lift; otherHand.y += lift;

            Arm(0, shoulderL, wandHand, -1f);
            Arm(2, shoulderR, otherHand, 1f);
            hands[0].localPosition = wandHand;
            hands[1].localPosition = otherHand;

            // Legs: feet stay on the ground (unless jumping), knees bend forward.
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.1f : 0.1f;
                Vector3 hip = pelvis + bodyRot * new Vector3(x, -0.02f, 0);
                Vector3 foot = new Vector3(x, 0.04f + lift, 0.02f);
                feet[i].localPosition = foot + new Vector3(0, -0.01f, 0.04f);
                Vector3 knee = Elbow(hip, foot, 0.44f, 0.44f, Vector3.forward);
                Stretch(limbs[4 + i * 2], hip, knee);
                Stretch(limbs[5 + i * 2], knee, foot);
            }

            // The wand in the mirrored hand.
            Vector3 dir = wandDir.normalized;
            wand.localPosition = wandHand + dir * 0.17f;
            wand.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
            wandTip.localPosition = wandHand + dir * 0.35f;
            float tipGlow = gesture == Gesture.Shake ? propGlow : gesture == Gesture.Touch && propGlow > 1f ? 2.5f : 1f;
            Mat.Tint(wandTip.GetComponent<Renderer>(), TextStyle.Gold, TextStyle.Gold * tipGlow);
        }

        void Arm(int i, Vector3 shoulder, Vector3 hand, float side)
        {
            Vector3 elbow = Elbow(shoulder, hand, 0.3f, 0.3f, new Vector3(side * 0.5f, -1f, -0.3f));
            Stretch(limbs[i], shoulder, elbow);
            Stretch(limbs[i + 1], elbow, hand);
        }

        static Vector3 Elbow(Vector3 a, Vector3 b, float l1, float l2, Vector3 pole)
        {
            Vector3 d = b - a;
            float len = Mathf.Max(0.001f, d.magnitude);
            Vector3 dir = d / len;
            if (len >= l1 + l2) return a + dir * l1;
            float along = (l1 * l1 + len * len - l2 * l2) / (2f * len);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir).normalized;
            return a + dir * along + bend * h;
        }

        /// <summary>Points a unit cylinder (height 2 along Y, centred) from a to b.</summary>
        static void Stretch(Transform t, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float len = Mathf.Max(0.001f, d.magnitude);
            t.localPosition = (a + b) * 0.5f;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            var sc = t.localScale;
            t.localScale = new Vector3(sc.x, len * 0.5f, sc.z);
        }
    }
}
