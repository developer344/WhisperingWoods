using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>Drop all three ingredients in (or just bring them close) to brew the waking potion.</summary>
    public class Cauldron : MonoBehaviour
    {
        public Renderer liquid;
        public GameObject potion;
        public float catchRadius = 0.5f;
        public int needed = 3;

        int added;

        void Start()
        {
            if (potion != null) potion.SetActive(false);
            Mat.Tint(liquid, new Color(0.2f, 0.4f, 0.5f), new Color(0.1f, 0.3f, 0.4f));
        }

        void Update()
        {
            Vector3 top = liquid != null ? liquid.transform.position : transform.position + Vector3.up * 0.6f;
            for (int i = Ingredient.All.Count - 1; i >= 0; i--)
            {
                var ing = Ingredient.All[i];
                if (ing.EverHeld && Vector3.Distance(ing.transform.position, top) < catchRadius) Add(ing);
            }
#if UNITY_EDITOR
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F5) && WorldState.Current == World.Dream)
                for (int i = Ingredient.All.Count - 1; i >= 0; i--) Add(Ingredient.All[i]);
#endif
        }

        void Add(Ingredient ing)
        {
            added++;
            Color c = ing.color;
            Fx.Burst(liquid != null ? liquid.transform.position : transform.position, c, 60, 1.5f);
            Fx.PlayAt(ProceduralAudio.Splash, transform.position, 0.8f);
            Mat.Tint(liquid, c, c * (0.5f + added * 0.5f));
            Destroy(ing.gameObject);
            if (GameFlow.Instance != null) GameFlow.Instance.OnIngredientAdded(added, needed);
            if (added >= needed && potion != null)
            {
                potion.SetActive(true);
                Fx.Burst(potion.transform.position, new Color(1f, 0.6f, 0.9f), 80, 2f);
                if (GameFlow.Instance != null) GameFlow.Instance.OnPotionBrewed();
            }
        }
    }
}
