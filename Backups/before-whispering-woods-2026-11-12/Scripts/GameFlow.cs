using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightmareToDream
{
    public enum Objective
    {
        CatchFireflies, FindCottage, TakeWand, LiftCurses, Transforming,
        FindIngredients, DrinkPotion, EnterPortal, Done
    }

    /// <summary>
    /// The story of the forest scene, step by step (see the game script doc):
    /// fireflies → lantern → cottage → wand → three curses → dream → ingredients →
    /// potion → portal → wake up in the bedroom.
    ///
    /// Editor debug keys: F1 catch fireflies · F2 lift next curse · F3 skip to the dream ·
    /// F4 next season · F5 add all ingredients · F10 cast spell · F11 drink potion · Backspace = hint button
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        public static GameFlow Instance { get; private set; }
        /// <summary>Set when the player wakes up, so the bedroom shows the morning.</summary>
        public static bool HasWokenUp;

        public Lantern lantern;
        public Cottage cottage;
        public string bedroomScene = "Bedroom";
        public float hintAfterSeconds = 75f;
        public float stalkerAfterLanternSeconds = 25f;

        public Objective Current { get; private set; } = Objective.CatchFireflies;

        int cursesLifted;
        bool wandTaken, hintOffered;
        float objectiveTime;

        void Awake() => Instance = this;

        void Start() => StartCoroutine(Intro());

        IEnumerator Intro()
        {
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(0f, 3f, Color.black);
            yield return new WaitForSeconds(2.5f);
            PromptUI.Show("Where am I...? It's so dark.", 3.5f);
            PromptUI.Show("Your lantern is empty. Catch the fireflies to light your way.", 6f);
            SetObjective(Objective.CatchFireflies);
        }

        void SetObjective(Objective o)
        {
            Current = o;
            objectiveTime = 0f;
            hintOffered = false;
        }

        void Update()
        {
            objectiveTime += Time.deltaTime;
            var rig = PlayerRig.Instance;

            if (!hintOffered && objectiveTime > hintAfterSeconds && Current != Objective.Transforming && Current != Objective.Done)
            {
                hintOffered = true;
                PromptUI.Show("Do you need a hint? Press A or X.", 6f);
            }
            if (hintOffered && rig != null && rig.PrimaryPressedThisFrame)
            {
                PromptUI.Show(Hint(), 7f, true);
                objectiveTime = 0f;
                hintOffered = false;
            }

#if UNITY_EDITOR
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F2)) CursedSite.NextUnlifted()?.Lift();
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F3))
            {
                while (lantern != null && !lantern.IsLit) lantern.AddFirefly();
                foreach (var s in CursedSite.All.ToArray()) s.Lift();
            }
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F4) && SeasonManager.Instance != null && WorldState.Current == World.Dream)
                SeasonManager.Instance.Next();
#endif
        }

        string Hint()
        {
            switch (Current)
            {
                case Objective.CatchFireflies:
                    return "Reach out to the glowing fireflies and close your hand (grip) on them. Bring 5 into your lantern.";
                case Objective.FindCottage:
                    return "Look for a warm light between the trees. Somewhere ahead is a little house.";
                case Objective.TakeWand:
                    return "There is a wand on the stand next to the cottage door. Pick it up.";
                case Objective.LiftCurses:
                    var next = CursedSite.NextUnlifted();
                    return next != null ? next.hint : "Find the cursed places.";
                case Objective.FindIngredients:
                    return "Crouch or sit still to meditate and change the season. Each ingredient only appears in one season. The recipe is in the cottage.";
                case Objective.DrinkPotion:
                    return "Pick up the potion from the cauldron and bring it to your mouth.";
                case Objective.EnterPortal:
                    return "Walk through the glowing door at the back of the cottage.";
                default:
                    return "Keep exploring.";
            }
        }

        // ---------------- Story events ----------------

        public void OnLanternLit()
        {
            PromptUI.Show("Now you can see.", 3f);
            SetObjective(Objective.FindCottage);
            StartCoroutine(AfterLanternLit());
        }

        IEnumerator AfterLanternLit()
        {
            yield return new WaitForSeconds(3f);
            if (cottage != null) cottage.SetLights(true);
            yield return new WaitForSeconds(stalkerAfterLanternSeconds);
            if (Stalker.Instance != null) Stalker.Instance.Activate();
        }

        public void OnCottageReached()
        {
            if (Current != Objective.FindCottage) return;
            PromptUI.Show("The door is locked. There is a sign on it:", 3f);
            PromptUI.Show("\"This world is cursed. Lift the curse from three places in the forest and the nightmare will become a dream.\"", 8f);
            if (wandTaken) BeginCurses();
            else
            {
                PromptUI.Show("Next to the door, something glows on a stand...", 4f);
                SetObjective(Objective.TakeWand);
            }
        }

        public void OnWandTaken()
        {
            if (wandTaken) return;
            wandTaken = true;
            if (Current == Objective.TakeWand) BeginCurses();
        }

        void BeginCurses()
        {
            PromptUI.Show("The stand shows the un-cursing spell: draw a big circle in the air with the wand.", 6f);
            PromptUI.Show("Find the three cursed places and cast it there.", 4f);
            SetObjective(Objective.LiftCurses);
        }

        public void OnCurseLifted(CursedSite site)
        {
            cursesLifted++;
            if (Current < Objective.LiftCurses) SetObjective(Objective.LiftCurses);
            if (cursesLifted < CursedSite.All.Count)
            {
                PromptUI.Show($"The curse of the {site.displayName} is broken! {cursesLifted} / {CursedSite.All.Count}", 4f, true);
                objectiveTime = 0f;
                return;
            }
            StartCoroutine(BecomeDream());
        }

        IEnumerator BecomeDream()
        {
            SetObjective(Objective.Transforming);
            PromptUI.Show("The last curse is broken...", 3f, true);
            if (Stalker.Instance != null) Stalker.Instance.active = false;
            if (WorldState.Instance != null) WorldState.Instance.BecomeDream(6f);
            yield return new WaitForSeconds(6.5f);
            if (cottage != null) cottage.OpenDoor();
            PromptUI.Show("The nightmare is over. The forest is a dream now, and the cottage door is open.", 6f);
            PromptUI.Show("Inside is a recipe for a WAKING POTION: a frost flower, a golden leaf and morning dew.", 7f);
            PromptUI.Show("Crouch or sit still to meditate and change the season.", 5f);
            SetObjective(Objective.FindIngredients);
        }

        public void OnIngredientAdded(int count, int needed)
        {
            if (count < needed) PromptUI.Show($"{count} / {needed} ingredients in the cauldron.", 3f, true);
            objectiveTime = 0f;
        }

        public void OnPotionBrewed()
        {
            PromptUI.Show("The waking potion is ready! Pick it up and drink it.", 5f, true);
            SetObjective(Objective.DrinkPotion);
        }

        public void OnPotionDrunk()
        {
            if (cottage != null) cottage.ActivatePortal();
            PromptUI.Show("The back door of the cottage glows. Through it, you can see your bedroom.", 6f, true);
            SetObjective(Objective.EnterPortal);
        }

        public void WakeUp()
        {
            if (Current == Objective.Done) return;
            SetObjective(Objective.Done);
            StartCoroutine(WakeRoutine());
        }

        IEnumerator WakeRoutine()
        {
            HasWokenUp = true;
            Fx.Play2D(ProceduralAudio.Chime, 0.9f, 0.6f);
            if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeTo(1f, 2.5f, Color.white);
            else yield return new WaitForSeconds(2.5f);
            SceneManager.LoadScene(bedroomScene);
        }
    }
}
