using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A wooden sign standing in the woods that shows a grand objective (the big goal of the moment),
    /// so the goals live in the world instead of floating in front of the player. WoodsFlow writes the
    /// text by id ("Start", "Shrine", "Lake", "Clearing"); when it changes, the sign glows briefly and
    /// gives off a few sparkles, without any pop-up.
    ///
    /// The ink follows the world so it always reads: pale letters on the dark nightmare wood, dark
    /// letters on the paler, sunlit dream wood.
    /// </summary>
    public class ObjectiveSign : MonoBehaviour
    {
        public string id;
        public TMP_Text text;
        public Light signLight;

        static readonly Dictionary<string, ObjectiveSign> all = new Dictionary<string, ObjectiveSign>();

        float glow, baseIntensity;
        bool hasText;

        static readonly Color DreamInk = new Color(0.17f, 0.1f, 0.05f);

        /// <summary>The main ink for this world.</summary>
        public static Color Ink(bool dream) => dream ? DreamInk : TextStyle.SignInk;
        /// <summary>A softer ink, for what is already done.</summary>
        public static Color SoftInk(bool dream) => dream ? new Color(0.4f, 0.3f, 0.2f) : new Color(0.72f, 0.68f, 0.62f);
        /// <summary>A warm accent, for what matters now.</summary>
        public static Color AccentInk(bool dream) => dream ? new Color(0.55f, 0.24f, 0.04f) : TextStyle.Gold;

        void Awake()
        {
            if (signLight != null) baseIntensity = signLight.intensity;
        }

        void Start() => ApplyInk(WorldState.Current);

        void OnEnable()
        {
            if (!string.IsNullOrEmpty(id)) all[id] = this;
            WorldState.Changed += ApplyInk;
        }

        void OnDisable()
        {
            if (!string.IsNullOrEmpty(id) && all.TryGetValue(id, out var s) && s == this) all.Remove(id);
            WorldState.Changed -= ApplyInk;
        }

        void ApplyInk(World w)
        {
            if (text != null) text.color = Ink(w == World.Dream);
        }

        /// <summary>Sets the text of the sign with this id (if it exists).</summary>
        public static void Set(string id, string body)
        {
            if (all.TryGetValue(id, out var s) && s != null) s.SetText(body);
        }

        public void SetText(string body)
        {
            if (text == null || text.text == body) return;
            text.text = body;
            if (hasText)
            {
                glow = 1f;
                Fx.Burst(text.transform.position, new Color(1f, 0.9f, 0.6f), 16, 0.5f, 0.02f, 0.8f);
            }
            hasText = true;
        }

        void Update()
        {
            if (signLight == null || glow <= 0f) return;
            glow = Mathf.Max(0f, glow - Time.deltaTime * 0.5f);
            signLight.intensity = baseIntensity * (1f + 2f * glow);
        }
    }
}
