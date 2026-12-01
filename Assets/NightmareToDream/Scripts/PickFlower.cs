using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A flower that can be picked (every flower in the woods), but only by the dream self. In the
    /// nightmare it is a closed, dim bud that the hands can't take (picking things up is something only
    /// the dream self can do). In the dream it opens, and either hand picks it with the grip button
    /// (FlowerPicker). Let go and it drops to the ground, to be picked again. Brought to the music box's
    /// flower holder, it is taken in (MusicBox) and spins there like the little ballerina, and the waltz
    /// plays. The tower's practice flower (anyWorld) can be picked before any dream.
    /// </summary>
    public class PickFlower : MonoBehaviour
    {
        public static readonly List<PickFlower> All = new List<PickFlower>();

        public Transform blossom;
        [Range(0.1f, 1f)] public float budScale = 0.35f;
        [Tooltip("This script opens and closes the blossom (bud in the nightmare). Off for the wild flowers, whose FlowerOpen does that.")]
        public bool controlsBlossom = true;
        [Tooltip("Can be picked in any world (the practice flower in the tower). Woods flowers: dream only.")]
        public bool anyWorld;

        Rigidbody rb;
        Transform home;
        Vector3 openScale;
        float open;

        /// <summary>The hand holding it, or null.</summary>
        public Transform HeldBy { get; private set; }
        /// <summary>In a hand right now.</summary>
        public bool Held => HeldBy != null;
        /// <summary>Taken in by the music box (no longer pickable).</summary>
        public bool InBox { get; private set; }
        /// <summary>Picked at least once (for the hints).</summary>
        public static bool AnyPicked { get; private set; }
        /// <summary>Free to be picked right now (by the dream self, or anywhere for the practice flower).</summary>
        public bool CanPick => !InBox && HeldBy == null && (anyWorld || WorldState.Current == World.Dream);
        /// <summary>Where the blossom is (what the music box's holder looks for).</summary>
        public Vector3 BlossomPosition => blossom != null ? blossom.position : transform.position + transform.up * 0.3f;

        void Awake()
        {
            // Scenes built before FlowerPicker gave flowers an XR grab, which would let any hand take them in
            // any world. Picking is FlowerPicker's job now (dream only), so a leftover grab is removed.
            var oldGrab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (oldGrab != null) { oldGrab.enabled = false; Destroy(oldGrab); }
            rb = GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = true; rb.useGravity = true; }
            home = transform.parent;
            if (blossom != null) openScale = blossom.localScale;
        }

        void Start()
        {
            // You walk through flowers, never bump into them: the player's body ignores their colliders.
            var mine = GetComponentsInChildren<Collider>();
            foreach (var body in FindObjectsByType<CharacterController>(FindObjectsInactive.Exclude))
                foreach (var c in mine) Physics.IgnoreCollision(c, body);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        void OnDestroy() { if (All.Count == 0) AnyPicked = false; }

        /// <summary>How far a point is from the flower (its stem, from the foot up to the blossom).</summary>
        public float DistanceTo(Vector3 p)
        {
            Vector3 a = transform.position, b = BlossomPosition, ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        void Update()
        {
            if (!controlsBlossom) return;
            bool dream = WorldState.Current == World.Dream;
            float target = dream || InBox || anyWorld ? 1f : 0f;
            if (Mathf.Approximately(open, target)) return;
            open = Mathf.MoveTowards(open, target, Time.deltaTime / 2f);
            if (blossom != null)
            {
                float e = Mathf.SmoothStep(0f, 1f, open);
                blossom.localScale = openScale * Mathf.Lerp(budScale, 1f, e);
            }
        }

        /// <summary>
        /// The nightmare self reached for it, but can't take it: the bud shivers and pulls in, a dull buzz
        /// in that hand. No words: like the tree that won't lift, it is felt.
        /// </summary>
        public void Refuse(int hand)
        {
            if (refusing) return;
            PlayerRig.Haptic(hand, 0.15f, 0.12f);
            StartCoroutine(Shiver());
        }

        bool refusing;
        System.Collections.IEnumerator Shiver()
        {
            refusing = true;
            Quaternion rest = transform.localRotation;
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float a = Mathf.Sin(t * 60f) * 6f * (1f - t / 0.5f);
                transform.localRotation = rest * Quaternion.Euler(a, 0f, a * 0.5f);
                yield return null;
            }
            transform.localRotation = rest;
            refusing = false;
        }

        /// <summary>A hand takes it, holding it just where it was grabbed.</summary>
        public void Take(Transform hand)
        {
            if (!CanPick) return;
            HeldBy = hand;
            AnyPicked = true;
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.interpolation = RigidbodyInterpolation.None;   // smoothing would fight the hand
            }
            transform.SetParent(hand, true);
            // No collisions while in the hand (it would bump the head or the wand).
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            // It stops swaying in the wind (it's in your hand now) and its blossom opens fully.
            var sway = GetComponent<Swayer>();
            if (sway != null) sway.enabled = false;
            var opener = GetComponent<FlowerOpen>();
            if (opener != null) opener.Open();
        }

        /// <summary>Let go: it falls and lies in the grass, ready to be picked again.</summary>
        public void LetGo()
        {
            if (HeldBy == null || InBox) return;
            HeldBy = null;
            transform.SetParent(home, true);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = true;
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }
        }

        /// <summary>The music box takes it: out of the hand, onto the holder, standing up.</summary>
        public void PlaceIn(Transform holder, float scale)
        {
            if (InBox) return;
            InBox = true;
            HeldBy = null;
            // No more physics: a (smoothed) physics body would keep overriding the flower's place, so it
            // wouldn't sit in the cup or turn with the platform.
            if (rb != null) { Destroy(rb); rb = null; }
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            var sway = GetComponent<Swayer>();
            if (sway != null) Destroy(sway);   // it would tilt the stem back to where it grew
            // Standing straight up in the cup, the stem's foot at the bottom of it, small like the ballerina.
            transform.SetParent(holder, false);
            transform.localPosition = new Vector3(0f, 0.004f, 0f);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one * scale;
            var opener = GetComponent<FlowerOpen>();
            if (opener != null) opener.Open();
        }
    }
}
