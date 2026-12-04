using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The Shrine of Courage, beside the fallen tree. A nightmare spell lies on the woods; the shrine
    /// lifts it when its three rune slots are filled.
    ///
    /// Touch the wand to the moon disc to place every rune the wand carries (the Rune of Light is
    /// already on it after the glowflies). Each placed rune lights its slot. When all three are in,
    /// the light washes over the player (not the woods) and the Virtual Subjectiveness switches to
    /// the dream self.
    /// </summary>
    public class Shrine : MonoBehaviour
    {
        public static Shrine Instance { get; private set; }

        public Renderer[] hollows;
        [Tooltip("Carved lines between the sockets; they glow once the shrine wakes.")]
        public Renderer[] runeLines;
        [Tooltip("Lantern flames on the pillars: dim while asleep, bright once awake.")]
        public Renderer[] lanterns;
        [Tooltip("A soft light so the shrine can be seen even in the nightmare.")]
        public float sleepingLight = 0.4f;
        public Transform touchPoint;
        public Light shrineLight;
        public float touchDistance = 0.6f;

        public bool IsAwake { get; private set; }
        /// <summary>How many runes sit in the shrine.</summary>
        public int Placed { get; private set; }
        /// <summary>Set once the player has found the shrine: the empty slots then pulse faintly.</summary>
        public bool Revealed { get; set; }

        float emptyCooldown;
        bool placing;

        void Awake() => Instance = this;

        void Start()
        {
            foreach (var h in hollows) Mat.Tint(h, new Color(0.08f, 0.09f, 0.12f), new Color(0.1f, 0.15f, 0.3f) * 0.3f);
            if (runeLines != null) foreach (var r in runeLines) Mat.Tint(r, new Color(0.18f, 0.2f, 0.26f), Color.black);
            if (lanterns != null) foreach (var r in lanterns) Mat.Tint(r, new Color(0.5f, 0.4f, 0.3f), new Color(1f, 0.6f, 0.3f) * 0.25f);
            if (shrineLight != null) shrineLight.intensity = sleepingLight;
        }

        void Update()
        {
            emptyCooldown -= Time.deltaTime;
            if (IsAwake || WorldState.Current != World.Nightmare) return;

            // The empty slots breathe a faint cold light, so you can see three are missing.
            if (Revealed)
                for (int i = Placed; i < hollows.Length; i++)
                {
                    float pulse = 0.25f + 0.2f * Mathf.Sin(Time.time * 1.6f + i * 1.3f);
                    Mat.Tint(hollows[i], new Color(0.08f, 0.09f, 0.12f), new Color(0.3f, 0.45f, 0.8f) * pulse);
                }

            var wand = Wand.Instance;
            if (placing || wand == null || !wand.IsHeld) return;
            Vector3 p = touchPoint != null ? touchPoint.position : transform.position + Vector3.up;
            if (Vector3.Distance(wand.tip.position, p) > touchDistance) return;

            if (wand.Runes > Placed) StartCoroutine(Place(wand.Runes));
            else if (emptyCooldown <= 0f)
            {
                emptyCooldown = 6f;
                PromptUI.Status(Placed == 0 ? "The empty slots wait…" : "The next rune is still somewhere in the woods…", 2.5f);
            }
        }

        /// <summary>Places runes until the shrine holds <paramref name="count"/>.</summary>
        IEnumerator Place(int count)
        {
            placing = true;
            Revealed = true;
            while (Placed < count && Placed < hollows.Length)
            {
                int i = Placed;
                Placed++;
                Mat.Tint(hollows[i], new Color(0.8f, 0.95f, 1f), new Color(0.6f, 0.85f, 1f) * (1.5f + i));
                if (shrineLight != null) shrineLight.intensity = sleepingLight + 0.6f + i * 0.8f;
                Fx.Burst(hollows[i].transform.position, new Color(0.7f, 0.9f, 1f), 30 + 20 * i, 1f + i * 0.5f, 0.04f);
                { var c_p_Rune_Place = ProceduralAudio.Slot("Rune_Place", ProceduralAudio.Chime, 0.9f + i * 0.2f, out var p_Rune_Place, keepPitch: true); if (ProceduralAudio.HasFile("Rune_Place")) p_Rune_Place = Mathf.Pow(2f, (i * 2f) / 12f);   /* file: rises a whole tone per rune */ Fx.PlayAt(c_p_Rune_Place, hollows[i].transform.position, 0.8f, 0.6f, p_Rune_Place); }
                PlayerRig.Haptic(0, 0.2f + i * 0.2f, 0.1f);
                if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnRunePlaced(Placed);
                yield return new WaitForSeconds(1.1f);
            }
            if (Placed >= hollows.Length) yield return Wake();
            placing = false;
        }

        IEnumerator Wake()
        {
            IsAwake = true;
            if (runeLines != null) foreach (var r in runeLines) Mat.Tint(r, new Color(0.8f, 0.95f, 1f), new Color(0.6f, 0.85f, 1f) * 2.5f);
            if (lanterns != null) foreach (var r in lanterns) Mat.Tint(r, new Color(1f, 0.85f, 0.55f), new Color(1f, 0.75f, 0.4f) * 3f);
            if (shrineLight != null) shrineLight.intensity = 6f;
            Fx.Burst(transform.position + Vector3.up, Color.white, 200, 4f, 0.06f, 2f);
            if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnShrineAwake();
            if (WorldState.Instance != null) WorldState.Instance.BecomeDream();
            yield return new WaitForSeconds(3f);
            if (shrineLight != null) shrineLight.intensity = 1.2f;
        }

        /// <summary>Where the next empty slot is (false when all are full).</summary>
        public bool NextSlot(out Vector3 position)
        {
            position = Vector3.zero;
            if (Placed >= hollows.Length) return false;
            position = hollows[Placed].transform.position;
            return true;
        }

        /// <summary>Editor shortcut: fill every slot the wand has runes for.</summary>
        public void PlaceNow(int runes)
        {
            if (!placing && runes > Placed) StartCoroutine(Place(runes));
        }
    }
}
