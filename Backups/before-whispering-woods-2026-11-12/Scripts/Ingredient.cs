using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>
    /// A potion ingredient in the dream. It only appears in its season;
    /// once picked up it stays. Bring it to the cauldron.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Ingredient : MonoBehaviour
    {
        public static readonly List<Ingredient> All = new List<Ingredient>();

        public string displayName = "Frost flower";
        public Season season = Season.Winter;
        public Color color = Color.white;

        public bool EverHeld { get; private set; }
        public bool IsHeld => grab != null && grab.isSelected;

        XRGrabInteractable grab;
        Renderer[] renderers;
        Collider[] colliders;
        Vector3 startPos;
        bool visible = true;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            renderers = GetComponentsInChildren<Renderer>();
            colliders = GetComponentsInChildren<Collider>();
            startPos = transform.position;
            grab.selectEntered.AddListener(OnGrabbed);
        }

        void OnDestroy()
        {
            if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            if (EverHeld) return;
            EverHeld = true;
            Fx.Burst(transform.position, color, 40, 1.5f);
            Fx.Play2D(ProceduralAudio.Chime, 0.5f, 1.5f);
            PromptUI.Show($"You found the {displayName}! Bring it to the cauldron in the cottage.", 4f);
        }

        void Update()
        {
            bool show = EverHeld || (WorldState.Current == World.Dream && SeasonManager.Current == season);
            if (show != visible)
            {
                visible = show;
                foreach (var r in renderers) r.enabled = show;
                foreach (var c in colliders) c.enabled = show;
                if (show) Fx.Burst(transform.position, color, 25, 1f, 0.04f);
            }
            if (visible && !EverHeld) transform.Rotate(0, 40f * Time.deltaTime, 0, Space.World);
            if (transform.position.y < -5f) transform.position = startPos;
        }
    }
}
