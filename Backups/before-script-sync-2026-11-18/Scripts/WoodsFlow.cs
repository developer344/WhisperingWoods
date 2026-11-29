using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightmareToDream
{
    /// <summary>
    /// The story of the Whispering Woods, scenes 1 to 12 of the script.
    ///
    /// Act 1, VS1 (the woods through fear): wake up; catch glowflies; shake the fading wand
    /// (Rune of Light); the fallen tree, the shrine and the frozen lake; a broken tune and hoofbeats;
    /// hide (Rune of Stillness); call the thing and face it (Rune of Courage); wake the shrine.
    /// Act 2, VS2 (the same woods without fear): call the animals; Levitara the tree; the season
    /// spell at the lake; dance in the Moon Clearing; the Wand Ceremony; wake up in the tower.
    ///
    /// Editor debug keys: F1 catch glowflies · F2 next step · F3 skip to the dream · F4 spring at the lake
    /// F5 Wand Ceremony · F11 wake up. Body keys are on PlayerRig (F6-F9, F12).
    /// </summary>
    public class WoodsFlow : MonoBehaviour
    {
        public enum Step
        {
            Waking, CatchGlowflies, KeepLight, ReachTree, Hoofbeats, Hide, FaceFear, ToShrine,
            Transforming, CallFriends, Levitate, Lake, Clearing, Ceremony, Done
        }

        public static WoodsFlow Instance { get; private set; }
        /// <summary>Set when the player wakes up, so the tower room shows the morning.</summary>
        public static bool HasWokenUp;

        public Transform fallenTree;
        public Transform shrine;
        public Transform lakeShore;
        public Transform clearingCentre;
        public Transform[] routeToTree, routeToLake, routeToClearing;
        public string towerScene = "TowerRoom";
        public float hintAfterSeconds = 60f;

        public Step Current { get; private set; } = Step.Waking;

        bool treeSeen, shrineSeen, lakeSeen, rune1, hoofbeatsStarted, shadowCalled, hiddenRune, faceFearTold;
        bool levitateHinted, lakeTold, clearingTold, danceHinted;
        float stepTime, danceTime, hideOverTime;

        void Awake() => Instance = this;

        void OnEnable() => BodyBehaviours.Called += OnCalled;
        void OnDisable() => BodyBehaviours.Called -= OnCalled;

        void Start()
        {
            Creature.Route.Clear();
            Firefly.SwirlCenter = null;
            StartCoroutine(Intro());
        }

        void Go(Step s)
        {
            Current = s;
            stepTime = 0f;
        }

        IEnumerator Intro()
        {
            if (Pip.Instance != null) Pip.Instance.mode = Pip.Mode.Far;
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(0f, 3f, Color.black);
            yield return new WaitForSeconds(3.5f);
            Pip.Say("Your wand has no light… catch some glowflies!", 6f);
            PromptUI.Show("Touch a glowfly with the tip of your wand, or catch it with your hand and bring it to the tip.", 6f);
            Go(Step.CatchGlowflies);
        }

        // ---------------------------------------------------------------- Act 1 events

        public void OnWandLit()
        {
            PromptUI.Show("Your wand glows.", 3f);
            Go(Step.KeepLight);
        }

        public void OnWandFading()
        {
            Pip.Say("The glowflies are getting sleepy… shake your wand to wake them!", 6f);
        }

        public void OnWandWoken()
        {
            if (rune1) return;
            rune1 = true;
            if (Wand.Instance != null) Wand.Instance.AddRune();
            Pip.Say("The Rune of Light! 1 of 3.", 4f);
            Pip.Say("Follow the path to the Moon Clearing.", 4f);
            Go(Step.ReachTree);
        }

        public void OnTouched(TouchReactive t)
        {
            if (fallenTree != null && t.transform.IsChildOf(fallenTree) && !treeSeen) SeeTree();
        }

        void SeeTree()
        {
            treeSeen = true;
            PromptUI.Show("A huge fallen tree blocks the path. It won't move.", 4f);
        }

        void OnCalled(World w)
        {
            if (w == World.Nightmare && Current == Step.FaceFear && !shadowCalled)
            {
                shadowCalled = true;
                StartCoroutine(FaceTheFear());
            }
            else if (w == World.Dream && Current == Step.CallFriends)
            {
                Pip.Say("They were here all along!", 3f);
                SetRoute(routeToTree);
                Go(Step.Levitate);
            }
        }

        IEnumerator FaceTheFear()
        {
            var rig = PlayerRig.Instance;
            Vector3 fwd = rig.Head.forward; fwd.y = 0; fwd.Normalize();
            Vector3 stop = rig.Head.position + fwd * 2f;
            if (Stalker.Instance != null) Stalker.Instance.Rush(stop);
            yield return new WaitForSeconds(2.4f);
            if (Unicorn.Instance != null) Unicorn.Instance.AppearAsShadow();
            else OnShadowGone();
        }

        public void OnShadowGone()
        {
            if (Stalker.Instance != null) Stalker.Instance.Calm();
            if (Wand.Instance != null) Wand.Instance.AddRune();
            Pip.Say("The Rune of Courage! 3 of 3. Back to the shrine!", 5f);
            Go(Step.ToShrine);
        }

        public void OnShrineAwake()
        {
            Go(Step.Transforming);
            if (Pip.Instance != null) Pip.Instance.mode = Pip.Mode.Close;
            WorldState.Changed += OnSelfChanged;
        }

        void OnSelfChanged(World w)
        {
            WorldState.Changed -= OnSelfChanged;
            StartCoroutine(DreamBegins());
        }

        IEnumerator DreamBegins()
        {
            PromptUI.Show("Look at your hands.", 3f);
            yield return new WaitForSeconds(3f);
            Pip.Say("The woods were never cursed. You were just afraid.", 5f);
            Pip.Say("Let's get to the Moon Clearing! Call your friends.", 5f);
            Pip.Say("Forgot a spell? Point your wand at me and pull the trigger.", 5f);
            Go(Step.CallFriends);
        }

        // ---------------------------------------------------------------- Act 2 events

        public void OnTreeMoved()
        {
            SetRoute(routeToLake);
            Go(Step.Lake);
        }

        public void OnSpring()
        {
            SetRoute(routeToClearing);
            if (Unicorn.Instance != null) Unicorn.Instance.EnterClearing();
            Go(Step.Clearing);
        }

        static void SetRoute(Transform[] points)
        {
            Creature.Route.Clear();
            if (points == null) return;
            foreach (var p in points) if (p != null) Creature.Route.Add(p.position);
        }

        IEnumerator WandCeremony()
        {
            Go(Step.Ceremony);
            if (MusicBox.Instance != null) MusicBox.Instance.End();
            yield return new WaitForSeconds(3f);
            Firefly.SwirlCenter = null;
            if (Unicorn.Instance != null) yield return Unicorn.Instance.Ceremony();
            if (Wand.Instance != null) Wand.Instance.MakePermanent();
            if (WitchAvatar.Instance != null) WitchAvatar.Instance.AddStarCloak();
            Fx.Play2D(ProceduralAudio.Chime, 1f, 0.6f);
            yield return new WaitForSeconds(1.5f);
            Pip.Say("You did it. You are a true wizard!", 6f);
            yield return new WaitForSeconds(8f);
            yield return WakeUp();
        }

        IEnumerator WakeUp()
        {
            Go(Step.Done);
            HasWokenUp = true;
            if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeTo(1f, 3f, Color.white);
            else yield return new WaitForSeconds(3f);
            SceneManager.LoadScene(towerScene);
        }

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            stepTime += Time.deltaTime;
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            Vector3 head = rig.Head.position;

            switch (Current)
            {
                case Step.CatchGlowflies:
                    if (stepTime > hintAfterSeconds) { stepTime = 0f; Pip.Say("Glowflies, all around you! Touch them with your wand.", 5f); }
                    break;

                case Step.KeepLight:
                case Step.ReachTree:
                case Step.Hoofbeats:
                    Discover(head);
                    if (rune1 && treeSeen && !hoofbeatsStarted) StartCoroutine(BrokenTuneAndHoofbeats());
                    break;

                case Step.Hide:
                    if (!hiddenRune && HideController.HiddenTime >= 5f)
                    {
                        hiddenRune = true;
                        if (Wand.Instance != null) Wand.Instance.AddRune();
                        Pip.Say("The Rune of Stillness! 2 of 3.", 4f);
                    }
                    if (hiddenRune && !HideController.IsHidden) hideOverTime += Time.deltaTime;
                    if (hiddenRune && hideOverTime > 3f && !faceFearTold)
                    {
                        faceFearTold = true;
                        Pip.Say("You can't hide forever. Call it.", 5f);
                        PromptUI.Show("Raise a hand to your mouth and whistle.", 5f);
                        Go(Step.FaceFear);
                    }
                    else if (!hiddenRune && stepTime > 20f) { stepTime = 0f; Pip.Say("Crouch behind a tree or a bush. Hide!", 4f); }
                    break;

                case Step.ToShrine:
                    if (stepTime > 25f) { stepTime = 0f; Pip.Say("Touch your wand to the shrine.", 4f); }
                    break;

                case Step.Levitate:
                    if (!levitateHinted && fallenTree != null && Vector3.Distance(head, fallenTree.position) < 7f && stepTime > 12f)
                    {
                        levitateHinted = true;
                        Pip.Say("Point your wand at the tree and give it a swish!", 5f);
                    }
                    break;

                case Step.Lake:
                    if (!lakeTold && FrozenLake.Instance != null && FrozenLake.Instance.PlayerAtShore)
                    {
                        lakeTold = true;
                        Pip.Say("Sit down. Be still. Breathe.", 5f);
                    }
                    break;

                case Step.Clearing:
                    bool inClearing = clearingCentre != null && Vector3.Distance(new Vector3(head.x, 0, head.z), new Vector3(clearingCentre.position.x, 0, clearingCentre.position.z)) < 11f;
                    if (inClearing && !clearingTold) { clearingTold = true; stepTime = 0f; }
                    if (inClearing && rig.IsDancing)
                    {
                        danceTime += Time.deltaTime;
                        Firefly.SwirlCenter = rig.Head;
                    }
                    else if (Firefly.SwirlCenter != null && !rig.IsDancing) Firefly.SwirlCenter = null;
                    if (inClearing && !danceHinted && stepTime > 15f && danceTime < 1f) { danceHinted = true; Pip.Say("Listen to the waltz. Dance with the woods!", 5f); }
                    if (danceTime > 14f) StartCoroutine(WandCeremony());
                    break;
            }

#if UNITY_EDITOR
            DebugKeys();
#endif
        }

        void Discover(Vector3 head)
        {
            if (!treeSeen && fallenTree != null && Vector3.Distance(head, fallenTree.position) < 5f) SeeTree();
            if (!shrineSeen && shrine != null && Vector3.Distance(head, shrine.position) < 4f)
            {
                shrineSeen = true;
                Pip.Say("The Shrine of Courage. It's asleep. It only wakes for three runes.", 5f);
            }
            if (!lakeSeen && treeSeen && shrineSeen)
            {
                lakeSeen = true;
                PromptUI.Show("Beyond the tree lies a frozen lake. Dark stones sit under the ice. There is no way across.", 6f);
            }
        }

        IEnumerator BrokenTuneAndHoofbeats()
        {
            hoofbeatsStarted = true;
            Go(Step.Hoofbeats);
            yield return new WaitForSeconds(4f);
            if (MusicBox.Instance != null) MusicBox.Instance.Play();
            yield return new WaitForSeconds(8f);
            if (Stalker.Instance != null) Stalker.Instance.Activate();
            yield return new WaitForSeconds(10f);
            Pip.Say("Hide!", 3f, true);
            Go(Step.Hide);
        }

#if UNITY_EDITOR
        void DebugKeys()
        {
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F2)) NextStep();
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F3)) StartCoroutine(SkipToDream());
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F5) && WorldState.Current == World.Dream && Current < Step.Ceremony)
            {
                if (Unicorn.Instance != null) Unicorn.Instance.EnterClearing();
                StartCoroutine(WandCeremony());
            }
            if (PlayerRig.DebugKey(UnityEngine.InputSystem.Key.F11) && Current != Step.Done) StartCoroutine(WakeUp());
        }

        void NextStep()
        {
            var wand = Wand.Instance;
            switch (Current)
            {
                case Step.CatchGlowflies: while (wand != null && !wand.IsLit) wand.AddGlowfly(); break;
                case Step.KeepLight: OnWandFading(); OnWandWoken(); break;
                case Step.ReachTree: if (!treeSeen) SeeTree(); shrineSeen = true; break;
                case Step.Hoofbeats: StopAllCoroutines(); Pip.Say("Hide!", 3f, true); if (Stalker.Instance != null) Stalker.Instance.Activate(); Go(Step.Hide); break;
                case Step.Hide: if (!hiddenRune) { hiddenRune = true; if (wand != null) wand.AddRune(); } hideOverTime = 5f; break;
                case Step.FaceFear: OnCalled(World.Nightmare); break;
                case Step.ToShrine: OnShrineAwake(); if (WorldState.Instance != null) WorldState.Instance.BecomeDream(); break;
                case Step.CallFriends: foreach (var c in Creature.All) c.OnCalled(); OnCalled(World.Dream); break;
                case Step.Levitate: if (fallenTree != null && fallenTree.GetComponent<Levitatable>() != null) fallenTree.GetComponent<Levitatable>().Levitate(); break;
                case Step.Clearing: danceTime = 15f; break;
            }
        }

        IEnumerator SkipToDream()
        {
            var wand = Wand.Instance;
            if (wand == null || WorldState.Current == World.Dream) yield break;
            while (!wand.IsLit) wand.AddGlowfly();
            while (wand.Runes < 3) wand.AddRune();
            rune1 = hiddenRune = treeSeen = shrineSeen = lakeSeen = hoofbeatsStarted = shadowCalled = faceFearTold = true;
            if (Stalker.Instance != null) Stalker.Instance.Calm();
            if (MusicBox.Instance != null) MusicBox.Instance.Play();
            OnShrineAwake();
            if (WorldState.Instance != null) WorldState.Instance.BecomeDream();
        }
#endif
    }
}
