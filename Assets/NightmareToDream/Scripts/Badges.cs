using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A badge for every task. Most badges are quiet: the medallion pops into its place on the left wrist
    /// with a chime, a sparkle and a buzz in the left hand, without a pop-up (play-testers found too many).
    /// A big badge (the last one) is shown in front of the player first, with "BADGE EARNED" and a
    /// fanfare, then flies to the wrist. All earned badges sit in a row there (look at your left wrist).
    /// </summary>
    public class Badges : MonoBehaviour
    {
        public static readonly List<string> Earned = new List<string>();

        static Badges instance;
        readonly List<Transform> wristBadges = new List<Transform>();
        readonly Queue<(string title, string line, Color color, int number, bool big)> queue = new Queue<(string, string, Color, int, bool)>();
        bool showing;
        Font font;

        /// <summary>True while a badge is on show or waiting to be shown.</summary>
        public static bool Busy => instance != null && (instance.showing || instance.queue.Count > 0);

        /// <summary>True while the big medallion is in front of the player (text panels hide meanwhile, so they never overlap).</summary>
        public static bool OnScreen => instance != null && instance.onScreen;
        bool onScreen;

        static Badges Instance
        {
            get
            {
                if (instance == null) instance = new GameObject("Badges").AddComponent<Badges>();
                return instance;
            }
        }

        void Awake()
        {
            instance = this;
            Earned.Clear();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>Award a badge. title = the badge's name; line = what it was for.</summary>
        public static void Award(string title, string line, Color color, bool big = false)
        {
            // Create the badge system first: its Awake clears the list for the new scene, so adding the
            // title before that would lose it (the count then showed one too few).
            var badges = Instance;
            if (Earned.Contains(title)) return;
            Earned.Add(title);
            badges.queue.Enqueue((title, line, color, Earned.Count, big));
        }

        void Update()
        {
            if (!showing && queue.Count > 0) StartCoroutine(Show(queue.Dequeue()));
        }

        // ------------------------------------------------------------------ the medallion

        static Mesh medallionMesh, starMesh;

        static Mesh Medallion
        {
            get
            {
                if (medallionMesh != null) return medallionMesh;
                // A coin with a raised rim, facing -Z.
                var mb = new MeshBuilder();
                mb.Append(MeshFactory.Lathe(new[]
                {
                    new Vector2(0, -0.012f), new Vector2(0.1f, -0.012f), new Vector2(0.1f, -0.012f), new Vector2(0.1f, 0.012f),
                    new Vector2(0.1f, 0.012f), new Vector2(0.086f, 0.016f), new Vector2(0.08f, 0.008f), new Vector2(0, 0.006f),
                }, 40), Vector3.zero, Quaternion.Euler(-90, 0, 0), Vector3.one);
                medallionMesh = mb.ToMesh("Badge Medallion");
                return medallionMesh;
            }
        }

        static Mesh Star
        {
            get
            {
                if (starMesh != null) return starMesh;
                // A five-pointed star, slightly domed, facing -Z.
                var mb = new MeshBuilder();
                int c = mb.Add(new Vector3(0, 0, -0.012f), Vector3.back);
                for (int i = 0; i < 10; i++)
                {
                    float a = (90f + i * 36f) * Mathf.Deg2Rad, r = i % 2 == 0 ? 0.062f : 0.026f;
                    mb.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f), Vector3.back);
                }
                for (int i = 0; i < 10; i++) mb.Tri(c, 1 + i, 1 + (i + 1) % 10);
                mb.RecalcNormals(false);
                starMesh = mb.ToMesh("Badge Star");
                return starMesh;
            }
        }

        Transform MakeBadge(Color color, Transform parent)
        {
            var root = new GameObject("Badge").transform;
            root.SetParent(parent, false);
            var coin = Part("Medallion", root, Medallion, Mat.Metal, new Color(1f, 0.82f, 0.4f), new Color(1f, 0.7f, 0.25f) * 0.6f);
            coin.localPosition = Vector3.zero;
            var star = Part("Emblem", root, Star, Mat.Glow, color, color * 1.6f);
            star.localPosition = new Vector3(0, 0, -0.012f);
            return root;
        }

        static Transform Part(string name, Transform parent, Mesh mesh, string mat, Color c, Color e)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            // Drawn in front of everything (NTD/GlowOnTop, like the wrist text), so the coins on the wrist
            // never sink into the hand, the sleeve or the other arm. Without that shader: the usual material.
            var onTop = Mat.Get(Mat.GlowOnTop);
            bool top = onTop != null && onTop.shader != null && onTop.shader.name == "NTD/GlowOnTop";
            r.sharedMaterial = top ? onTop : Mat.Get(mat);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // GlowOnTop is self-lit (colour x 0.35 + glow), so the gold coin gets a little more glow to stay gold.
            Mat.Tint(r, c, top && mat == Mat.Metal ? e + c * 0.25f : e);
            return go.transform;
        }

        /// <summary>A line of badge text in the game's style; size = line height in metres.</summary>
        TMPro.TextMeshPro Label(Transform parent, string text, float size, Color color, Vector3 pos, string font = TextStyle.BodyFont)
        {
            var tm = TextStyle.Create("Label", parent, pos, size, 0.5f, TMPro.TextAlignmentOptions.Center, color, font, 4997, true);
            tm.text = text;
            return tm;
        }

        /// <summary>A quiet badge: it pops into its place on the wrist, no pop-up in front of you.</summary>
        IEnumerator Quiet(Color color, PlayerRig rig)
        {
            var wrist = WristAnchor(rig);
            int slot = wristBadges.Count;
            var badge = MakeBadge(color, wrist);
            badge.localPosition = SlotPosition(slot);
            badge.localRotation = SlotRotation;
            badge.localScale = Vector3.zero;
            wristBadges.Add(badge);
            Fx.Play2D(ProceduralAudio.Chime, 0.45f, 1.26f);
            PlayerRig.Haptic(-1, 0.35f, 0.08f);
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                badge.localScale = Vector3.one * 0.16f * (k + 0.35f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            badge.localScale = Vector3.one * 0.16f;
            Fx.Burst(badge.position, color, 15, 0.4f, 0.01f, 0.6f);
            Fx.Play2D(ProceduralAudio.Chime, 0.35f, 1.5f);
            yield return new WaitForSeconds(0.4f);
        }

        IEnumerator Show((string title, string line, Color color, int number, bool big) b)
        {
            showing = true;
            var rig = PlayerRig.Instance;
            if (rig == null) { showing = false; yield break; }
            if (!b.big) { yield return Quiet(b.color, rig); showing = false; yield break; }
            onScreen = true;

            var holder = new GameObject("Badge Popup").transform;
            Vector3 fwd = rig.Head.forward; fwd.y = 0;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            holder.position = rig.Head.position + fwd * 0.9f + Vector3.up * 0.05f;
            holder.rotation = Quaternion.LookRotation(fwd);

            var badge = MakeBadge(b.color, holder);
            badge.localScale = Vector3.zero;
            // Story only (it appears in the dream): the name, in storybook capitals, and one line of story.
            var title = Label(holder, b.title, 0.045f, TextStyle.Gold, new Vector3(0, 0.17f, 0), TextStyle.TitleFont);
            var line = Label(holder, b.line, 0.028f, TextStyle.Ink, new Vector3(0, -0.16f, 0));
            foreach (var tm in new[] { title, line }) tm.transform.localRotation = Quaternion.identity;

            float shownAt = Time.time;
            // Fanfare: three rising chimes, a buzz in both hands, sparkles.
            // A "Badge_Earned" sound file replaces the whole three-chime fanfare.
            var badgeSound = ProceduralAudio.File("Badge_Earned");
            if (badgeSound != null) Fx.Play2D(badgeSound, 0.8f);
            else Fx.Play2D(ProceduralAudio.Chime, 0.6f, 1f);
            PlayerRig.Haptic(0, 0.5f, 0.15f);
            Fx.Burst(holder.position, b.color, 70, 1.4f, 0.03f, 1.4f);
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.5f);
                badge.localScale = Vector3.one * (k * 1.15f - 0.15f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            if (badgeSound == null) Fx.Play2D(ProceduralAudio.Chime, 0.5f, 1.26f);
            yield return new WaitForSeconds(0.25f);
            if (badgeSound == null) Fx.Play2D(ProceduralAudio.Chime, 0.5f, 1.5f);

            // Hold, slowly turning, following the view gently.
            for (float t = 0; t < 4.5f; t += Time.deltaTime)
            {
                if (Pacing.LastNext > shownAt) break;   // X (any time since it appeared): straight on to the wrist
                badge.localRotation = Quaternion.Euler(0, Mathf.Sin(t * 2f) * 25f, 0);
                Vector3 f = rig.Head.forward; f.y = 0;
                if (f.sqrMagnitude > 0.01f)
                {
                    f.Normalize();
                    Vector3 goal = rig.Head.position + f * 0.9f + Vector3.up * 0.05f;
                    holder.position = Vector3.Lerp(holder.position, goal, Time.deltaTime * 2f);
                    holder.rotation = Quaternion.Slerp(holder.rotation, Quaternion.LookRotation(holder.position - rig.Head.position), Time.deltaTime * 4f);
                }
                yield return null;
            }

            // Fly to the left wrist and join the row there.
            onScreen = false;
            Destroy(title.gameObject); Destroy(line.gameObject);
            var wrist = WristAnchor(rig);
            Vector3 from = badge.position;
            Quaternion fromRot = badge.rotation;
            badge.SetParent(null, true);
            Destroy(holder.gameObject);
            int slot = wristBadges.Count;
            float fly = Pacing.LastNext > shownAt ? 0.5f : 1.2f;   // quicker after X
            for (float t = 0; t < fly; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / fly);
                Vector3 to = wrist.TransformPoint(SlotPosition(slot));
                badge.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.15f;
                badge.rotation = Quaternion.Slerp(fromRot, wrist.rotation * SlotRotation, k);
                badge.localScale = Vector3.one * Mathf.Lerp(1f, 0.16f, k);
                yield return null;
            }
            badge.SetParent(wrist, false);
            badge.localPosition = SlotPosition(slot);
            badge.localRotation = SlotRotation;
            badge.localScale = Vector3.one * 0.16f;
            wristBadges.Add(badge);
            Fx.Burst(badge.position, b.color, 15, 0.4f, 0.01f, 0.6f);
            PlayerRig.Haptic(-1, 0.3f, 0.06f);
            yield return new WaitForSeconds(0.8f);
            showing = false;
        }

        Transform wristAnchor;
        TMPro.TextMeshPro selfCard;

        /// <summary>
        /// The card above the badges on the left wrist: which self you are now and what your body can do
        /// (set by WorldState). Turn the wrist to read it, like checking a watch.
        /// </summary>
        public static void SetSelfCard(string text)
        {
            var b = Instance;
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            if (b.selfCard == null)
                // Drawn over everything (the sleeve, the hand, the world), so it can always be read.
                b.selfCard = TextStyle.Create("Self Card", b.WristAnchor(rig), new Vector3(0.05f, 0.056f, -0.004f) - GroupCentre, 0.0075f, 0.13f,
                    TMPro.TextAlignmentOptions.Center, TextStyle.Ink, TextStyle.BodyFont, 4997, true);
            // One-sided: drawn on top of everything, so only when it faces you (not mirrored through the arm).
            if (b.selfCard.fontSharedMaterial.HasProperty("_CullMode")) b.selfCard.fontSharedMaterial.SetFloat("_CullMode", 2f);
            b.selfCard.text = text;
        }

        /// <summary>A band on the back of the left wrist (follows the left controller).</summary>
        Transform WristAnchor(PlayerRig rig)
        {
            if (wristAnchor != null) return wristAnchor;
            wristAnchor = new GameObject("Badge Band").transform;
            wristAnchor.SetParent(rig.LeftHand, false);
            // On the outside of the left sleeve, just behind the wrist, facing out from the back of the hand
            // (turn your wrist as if checking a watch to see them). Badge fronts face local -Z, which this
            // rotation turns to the controller's -X: the back of the left hand.
            wristAnchor.localPosition = new Vector3(-0.098f, -0.006f, -0.17f);
            wristAnchor.localRotation = Quaternion.Euler(0, 90, 0);
            // The badges and the self card sit in one group, turned 180° about its own middle: with the arm
            // raised naturally to look at the wrist, they read the right way up. They stay along the forearm.
            var display = new GameObject("Wrist Display").transform;
            display.SetParent(wristAnchor, false);
            display.localPosition = GroupCentre;
            display.localRotation = Quaternion.Euler(0, 0, 180f);
            wristAnchor = display;
            return wristAnchor;
        }

        /// <summary>The middle of the badge rows and the self card, in band space (the group turns about it).</summary>
        static readonly Vector3 GroupCentre = new Vector3(0.051f, 0.019f, 0f);

        /// <summary>Two rows of four along the forearm (band +X runs from the wrist toward the elbow), relative to the group's middle.</summary>
        static Vector3 SlotPosition(int i) => new Vector3((i % 4) * 0.034f, i / 4 == 0 ? 0.018f : -0.018f, 0f) - GroupCentre;
        static Quaternion SlotRotation => Quaternion.identity;
    }
}
