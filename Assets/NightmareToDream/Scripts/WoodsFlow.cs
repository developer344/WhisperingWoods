using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightmareToDream
{
    /// <summary>
    /// The story of the Whispering Woods.
    ///
    /// Act 1, VS1 (the woods through fear). A nightmare spell lies on the woods; the Shrine of Courage
    /// lifts it when its three rune slots are filled. Catch glowflies to light the wand: that is the
    /// Rune of Light. Find the shrine and place it. Then the hoofbeats come: hide (Rune of Stillness),
    /// place it. Then call what hunts you and face it (Rune of Courage), place it: the shrine wakes.
    /// Act 2, VS2 (the same woods without fear): four dream trials, in any order: call the animals,
    /// Levitara the tree, the season spell at the river, dance in the Moon Clearing. Once all four are
    /// done, the Wand Ceremony in the clearing; then wake up in the tower. In the dream nothing blocks
    /// the way: you can jump or hop over the fallen tree and walk across the frozen river.
    /// While the trials are open, Current is the one in focus (for hints and the glowing path): the
    /// unfinished one you're standing at, else the next one.
    ///
    /// The goals are written on signs in the woods (ObjectiveSign), not floated in front of the player.
    /// Instructions are hints: nothing pops up on its own; press B or Y and Pip gives the next hint for
    /// the current step, a little more direct each time. Every task ends with a badge (Badges.Award).
    ///
    /// Editor debug keys: F1 catch glowflies · F2 next step · F3 skip to the dream · F4 spring at the lake
    /// F5 Wand Ceremony · F11 wake up · H hint. Body keys are on PlayerRig (F6-F9, F12).
    /// </summary>
    public class WoodsFlow : MonoBehaviour
    {
        public enum Step
        {
            Waking, CatchGlowflies, FindShrine, PlaceLight, Hoofbeats, Hide, PlaceStillness, FaceFear, PlaceCourage,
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
        [Tooltip("Seconds of dancing needed in the Moon Clearing.")]
        public float danceSeconds = 16f;
        [Tooltip("Story speed: every pause between story beats is multiplied by this. 1 = fast, 1.5 = relaxed, 2 = slow.")]
        public float storyPace = 1.5f;
        [Tooltip("Seconds between placing a rune and the next challenge beginning (times Story Pace).")]
        public float pauseBetweenRunes = 6f;

        public Step Current { get; private set; } = Step.Waking;

        static readonly Color LightGold = new Color(1f, 0.85f, 0.35f), Blue = new Color(0.5f, 0.75f, 1f), Violet = new Color(0.8f, 0.55f, 1f);
        static readonly Color Green = new Color(0.45f, 1f, 0.55f), Pink = new Color(1f, 0.6f, 0.85f);

        bool shrineFound, shadowCalled, hiddenRune, fadeHintGiven, wokenTold;
        bool tryingTree, treeStrained, heavyTold, hopTold;
        bool levitateTold, lakeTold, clearingTold, unicornTold, ceremonyStarted;
        bool friendsDone, treeDone, springDone, danceDone;
        int riddlesShown = 1;   // how many runes the shrine sign has revealed
        float stepTime, danceTime, notDancingTime, signTimer, hintCooldown;
        int hintIndex;

        void Awake()
        {
            Instance = this;
            Pacing.Scale = storyPace;
        }

        void OnEnable() { BodyBehaviours.Called += OnCalled; Levitatable.Strained += OnStrained; BodyBehaviours.HopRefused += OnHopRefused; }
        void OnDisable() { BodyBehaviours.Called -= OnCalled; Levitatable.Strained -= OnStrained; BodyBehaviours.HopRefused -= OnHopRefused; }

        void Start()
        {
            Creature.Route.Clear();
            Firefly.SwirlCenter = null;
            if (GetComponent<TaskCues>() == null) gameObject.AddComponent<TaskCues>();
            UpdateSigns();
            StartCoroutine(Intro());
        }

        /// <summary>True once the player has called the shadow (FaceFear).</summary>
        public bool ShadowCalled => shadowCalled;
        /// <summary>True while Pip asks the player to try lifting the fallen tree in the nightmare.</summary>
        public bool TryingTree => tryingTree;
        /// <summary>True once the shrine's sign shows the third riddle.</summary>
        public bool CourageRevealed => riddlesShown >= 3;

        /// <summary>True while the dream trials are open (from the start of the dream to the ceremony).</summary>
        public bool DreamOpen => Current >= Step.CallFriends && Current <= Step.Clearing;
        public bool FriendsOpen => DreamOpen && !friendsDone;
        public bool TreeOpen => DreamOpen && !treeDone;
        public bool LakeOpen => DreamOpen && !springDone;
        public bool DanceOpen => DreamOpen && !danceDone;
        int DreamDone => (friendsDone ? 1 : 0) + (treeDone ? 1 : 0) + (springDone ? 1 : 0) + (danceDone ? 1 : 0);
        bool AllDreamDone => DreamDone == 4;

        void Go(Step s)
        {
            Current = s;
            stepTime = 0f;
            hintIndex = 0;
            UpdateSigns();
            // The trail's stones pulse toward where the next task is.
            if (PathGlow.Instance != null)
                PathGlow.Instance.SetGoal(
                    s == Step.FindShrine || s == Step.PlaceLight || s == Step.PlaceStillness || s == Step.PlaceCourage ? PathGlow.Goal.Shrine :
                    s == Step.Levitate ? PathGlow.Goal.Tree :
                    s == Step.Lake ? PathGlow.Goal.River :
                    s == Step.Clearing ? PathGlow.Goal.Clearing : PathGlow.Goal.None);
        }

        IEnumerator Intro()
        {
            if (Pip.Instance != null) Pip.Instance.mode = Pip.Mode.Far;
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(0f, 4f, Color.black);
            // A moment to look around before anyone speaks.
            yield return Pacing.Wait(3f);
            // The nightmare self, felt before it is explained: heavy, small, in the dark.
            Pip.Say("Psst! It's me, Pip, up here! We're in the nightmare. Feel how heavy your feet are?", 5f);
            yield return Pacing.Quiet(0.5f);
            // The goal of the whole night, and the first task, in one card.
            PromptUI.Show(PromptUI.Kind.Goal, "Your goal",
                "Turn the nightmare into a dream: bring the <b>Shrine of Courage</b> its three runes.\n" +
                "First, your wand has gone dark. Catch five <b>glowflies</b> to light it!", 9f);
            Go(Step.CatchGlowflies);
        }

        // ---------------------------------------------------------------- hints (only when asked)

        /// <summary>The hints for a step: a gesture the spirit acts out, and lines from a nudge to exactly what to do.</summary>
        struct HintSet
        {
            public SpiritGuide.Gesture? gesture;
            public string caption;
            public string[] lines;
            public HintSet(SpiritGuide.Gesture? g, string caption, params string[] lines) { gesture = g; this.caption = caption; this.lines = lines; }
        }

        HintSet Hints()
        {
            switch (Current)
            {
                case Step.CatchGlowflies: return new HintSet(SpiritGuide.Gesture.Touch, "Wand tip to a glowfly",
                    "Hold your wand near a glowfly: it comes closer.",
                    "<b>Touch</b> a glowfly with your wand's tip.",
                    "Five glowflies light the wand. Touch each with the tip, or catch one in your hand and bring it to the tip.");
                case Step.FindShrine: return new HintSet(null, null,
                    "Follow me! I fly ahead along the path with the glowing stones.",
                    "The pulsing stones lead to the Shrine of Courage.",
                    "The shrine stands on the right of the path, just before a fallen tree.");
                case Step.PlaceLight: return new HintSet(SpiritGuide.Gesture.Touch, "Wand tip to the shrine",
                    "Your wand carries the Rune of Light. A golden thread shows where it goes.",
                    "<b>Touch</b> the shrine's moon disc with your wand's tip.");
                case Step.Hoofbeats:
                    if (tryingTree) return new HintSet(SpiritGuide.Gesture.Lift, "Point, then shake",
                        "Try to lift the fallen tree, like the spellbook in the tower.",
                        "<b>Point</b> your wand at the fallen tree, then <b>shake</b> it.");
                    return new HintSet(null, null, "Nothing to do just now. Listen…");
                case Step.Hide: return new HintSet(SpiritGuide.Gesture.Crouch, "Into a bush, crouch, keep still",
                    "Something is hunting you. The glowing bush is a safe place to hide.",
                    "<b>Walk into</b> a bush. Bushes are the one thing you can go inside.",
                    "Inside the bush, <b>crouch</b> low and keep still for five breaths.");
                case Step.PlaceStillness: return new HintSet(SpiritGuide.Gesture.Touch, "Wand tip to the shrine",
                    "Bring the Rune of Stillness back to the shrine.",
                    "<b>Touch</b> the moon disc with your wand's tip.");
                case Step.FaceFear: return shadowCalled ? new HintSet(null, null, "Stay where you are. Watch.") : new HintSet(SpiritGuide.Gesture.Whistle, "Hand to mouth, whistle",
                    "Hiding won't make it leave. Those eyes in the fog are waiting for you.",
                    "Call it, the way I do: hand at your mouth, and <b>whistle</b>.",
                    "Hold a hand in front of your mouth, then <b>whistle</b> or blow (<i>fffff</i>). Then stand your ground.");
                case Step.PlaceCourage: return new HintSet(SpiritGuide.Gesture.Touch, "Wand tip to the shrine",
                    "The last rune! Follow the thread to the shrine.",
                    "<b>Touch</b> the moon disc with your wand's tip.");
                case Step.CallFriends: return new HintSet(SpiritGuide.Gesture.Whistle, "Hand to mouth, whistle",
                    "Hear the rustling bushes? Your friends are hiding in them.",
                    "Call them: hand in front of your mouth, then <b>whistle</b> or blow. This time, friends answer.",
                    "Tip: in the dream you can <b>hop</b>. Push the right stick forward, aim, let go.");
                case Step.Levitate: return new HintSet(SpiritGuide.Gesture.Lift, "Point, then shake",
                    "Remember the fallen tree that was too heavy in the nightmare? Now you're strong enough.",
                    "<b>Point</b> your wand at the fallen tree: it glows, and your wand hums.",
                    "Keep pointing and <b>shake</b> the wand: Levitara!");
                case Step.Lake: return new HintSet(SpiritGuide.Gesture.Crouch, "Crouch in the ring, keep still",
                    "The river is frozen. Spring comes to those who sit still, like meditating.",
                    "Find the glowing white circle on the river bank and step inside it.",
                    "In the circle, <b>crouch</b> (or sit down), keep still and breathe slowly until it fills.");
                case Step.Clearing:
                    if (danceDone) return new HintSet(null, null, AllDreamDone
                        ? "All four trials done! Go to the Moon Clearing, past the river: the unicorn is waiting."
                        : "The unicorn will bless your wand once all four dream trials are done. Look at a sign to see what's left.");
                    return new HintSet(SpiritGuide.Gesture.Dance, "Wave both hands",
                    springDone ? "Cross the stepping stones to the Moon Clearing." : "The Moon Clearing is across the river. The ice is thick: walk right over it.",
                    "Follow the music to the music box. The glowing steps around it light up with the beat.",
                    "<b>Dance</b>: wave both hands to the music, and keep them moving.");
            }
            return new HintSet(null, null);
        }

        void ShowHint()
        {
            hintCooldown = 0.6f;
            // A fading wand comes first, whatever the step.
            var wand = Wand.Instance;
            if (WorldState.Current == World.Nightmare && wand != null && wand.IsLit && wand.Energy < 0.6f && !fadeHintGiven)
            {
                fadeHintGiven = true;
                SpiritGuide.Show(SpiritGuide.Gesture.Shake, "Shake the wand");
                Pip.Hint("Your wand is fading. <b>Shake</b> it to wake the glowflies.", "Hint");
                return;
            }
            var h = Hints();
            if (h.lines == null || h.lines.Length == 0)
            {
                Pip.Hint("Nothing to do just now. Watch and listen.", "Hint");
                return;
            }
            int i = Mathf.Min(hintIndex, h.lines.Length - 1);
            if (h.gesture.HasValue) SpiritGuide.Show(h.gesture.Value, h.caption);
            Pip.Hint(h.lines[i], h.lines.Length > 1 ? $"Hint {i + 1} of {h.lines.Length}" : "Hint");
            hintIndex++;
        }

        // ---------------------------------------------------------------- the signs: the board

        static string Mark(bool done) => done ? "●" : "○";
        static string Done(string s) => TextStyle.Tint(s, TextStyle.Muted);

        void UpdateSigns()
        {
            bool dream = WorldState.Current == World.Dream;
            var wand = Wand.Instance;
            int carried = wand != null ? wand.Runes : 0;
            int placed = Shrine.Instance != null ? Shrine.Instance.Placed : 0;

            string Trial(bool done, string text) => done ? $"● {Done(text)}" : $"○ {text}";
            string dreamList =
                Trial(friendsDone, "Call your animal friends") + "\n" +
                Trial(treeDone, "Lift the fallen tree") + "\n" +
                Trial(springDone, "Wake spring at the river") + "\n" +
                Trial(danceDone, "Dance in the Moon Clearing");
            int dreamDone = DreamDone;

            if (!dream)
            {
                ObjectiveSign.Set("Start",
                    TextStyle.Title("The Whispering Woods") + "\n" +
                    "A nightmare spell lies on these woods.\n\n" +
                    Trial(wand != null && wand.IsLit, "Light your wand") + "\n" +
                    Trial(shrineFound, "Follow the path to the shrine") + "\n" +
                    Trial(placed >= 3, $"Lift the spell: {placed} of 3 runes"));

                string Rune(int n, string name, string riddle, string unlocks)
                {
                    if (placed >= n) return $"● {Done(name + ": placed")}";
                    if (carried >= n) return $"» <b>{name}: found!</b>\n<size=85%>Touch the moon disc to place it.</size>";
                    if (riddlesShown >= n) return $"○ <b>{name}</b>\n<size=85%><i>{riddle}</i></size>";
                    return $"○ ? ? ?\n<size=85%>{unlocks}</size>";
                }
                ObjectiveSign.Set("Shrine",
                    TextStyle.Title("Shrine of Courage") + "\n" +
                    "<size=90%>Fill the three slots, one by one.\nEach rune you place wakes the next trial.</size>\n\n" +
                    Rune(1, "Rune of Light", "Light in the dark.", "") + "\n" +
                    Rune(2, "Rune of Stillness", "When the hooves hunt you, be still and unseen.", "Wakes when the first is placed.") + "\n" +
                    Rune(3, "Rune of Courage", "Don't run from what hunts you. Call it.", "Wakes when the second is placed.") + "\n\n" +
                    TextStyle.Tint($"{placed} of 3 placed", TextStyle.Gold));
                ObjectiveSign.Set("Lake",
                    TextStyle.Title("The Frozen River") + "\n" +
                    "The ice is thick and the water black.\nNo way across, for now.");
                ObjectiveSign.Set("Clearing",
                    TextStyle.Title("The Moon Clearing") + "\n" +
                    "Broken music plays in the dark.");
            }
            else
            {
                string list = TextStyle.Title("The Dream") + "\n" +
                              "Same woods. A different you.\n<size=85%>Four trials, in any order.</size>\n\n" + dreamList + "\n\n" +
                              TextStyle.Tint(dreamDone < 4 ? $"{dreamDone} of 4 dream trials" : "All done! To the Moon Clearing", TextStyle.Gold);
                ObjectiveSign.Set("Start", list);
                ObjectiveSign.Set("Shrine", list);
                ObjectiveSign.Set("Lake", springDone
                    ? TextStyle.Title("The River") + "\nSpring has come.\nCross on the stepping stones."
                    : TextStyle.Title("The Frozen River") + "\nSpring comes to those who are still.\nSit in the white circle on the bank.\n<size=85%>The ice is thick: you can walk across.</size>");
                ObjectiveSign.Set("Clearing", Current >= Step.Ceremony
                    ? TextStyle.Title("The Moon Clearing") + "\nThe unicorn blessed your wand."
                    : danceDone
                        ? TextStyle.Title("The Moon Clearing") + "\nThe unicorn danced with you.\nFinish every dream trial,\nand it will bless your wand."
                        : TextStyle.Title("The Moon Clearing") + "\nDance with the woods,\nand the unicorn will come.");
            }
        }

        // ---------------------------------------------------------------- Act 1 events

        /// <summary>Five glowflies: the wand lights, and its light is the first rune.</summary>
        public void OnWandLit()
        {
            if (Wand.Instance != null) Wand.Instance.AddRune();
            Badges.Award("Rune of Light", "Rune 1 of 3. Place it in the shrine to wake the next trial.", LightGold);
            Go(Step.FindShrine);
            StartCoroutine(AfterWandLit());
        }

        IEnumerator AfterWandLit()
        {
            yield return Pacing.Quiet(1f);
            Pip.Say("Light! That's your first rune. Now follow me to the Shrine of Courage. I'll fly ahead!", 5f);
        }

        /// <summary>Waits for Pip to finish talking (and the badge to land), then runs the next beat.</summary>
        IEnumerator Then(float breath, System.Action next)
        {
            yield return Pacing.Quiet(breath);
            next();
        }

        /// <summary>The wand is getting dim. No pop-up: the dimming is the clue, and the hint button explains.</summary>
        public void OnWandFading() => fadeHintGiven = false;

        public void OnWandWoken()
        {
            if (wokenTold) return;
            wokenTold = true;
            PromptUI.Status("The glowflies wake up", 2f);
        }

        public void OnTouched(TouchReactive t) { }

        void ShrineFound()
        {
            shrineFound = true;
            if (Shrine.Instance != null) Shrine.Instance.Revealed = true;
            Go(Step.PlaceLight);
            StartCoroutine(ShrineStory());
        }

        IEnumerator ShrineStory()
        {
            Pip.Say("The Shrine of Courage! Fill its three slots, and the nightmare lifts. Your wand already holds the first rune.", 6f);
            yield break;
        }

        /// <summary>The shrine took a rune (count = how many it holds now). Says plainly what that unlocked.</summary>
        public void OnRunePlaced(int count)
        {
            UpdateSigns();
            if (count < 3) PromptUI.Status($"Rune {count} of 3 placed · the next trial wakes", 3f);
            if (count == 1) StartCoroutine(HoofbeatsCome());
            else if (count == 2) StartCoroutine(CourageAwaits());
        }

        /// <summary>After the first rune, the broken waltz, then hoofbeats circling closer.</summary>
        IEnumerator HoofbeatsCome()
        {
            Go(Step.Hoofbeats);
            yield return Pacing.Quiet(1.5f);
            // Feel what the nightmare self can't do: the tree that will lift in the dream won't budge now.
            yield return TryTheTree();
            riddlesShown = Mathf.Max(riddlesShown, 2);
            UpdateSigns();
            Pip.Say("Look, the shrine's sign has changed: a new trial!", 4f);
            yield return Pacing.Wait(pauseBetweenRunes * 0.5f);
            if (MusicBox.Instance != null) MusicBox.Instance.Play();
            yield return Pacing.Wait(4f);
            if (Stalker.Instance != null) Stalker.Instance.Activate();
            Go(Step.Hide);
            // The hoofbeats circle closer, and the heartbeat in the controllers gets stronger.
            float circling = 8f * Pacing.Scale;
            for (float t = 0; t < circling && !hiddenRune; t += Time.deltaTime)
            {
                if (Stalker.Instance != null) Stalker.Instance.Agitate(Time.deltaTime * 0.78f / circling);
                yield return null;
            }
            if (!hiddenRune) Pip.Say("Shh… hooves! Quick, hide inside the glowing bush!", 4f, true);
        }

        /// <summary>
        /// Pip asks the player to lift the fallen tree, as practised with the spellbook. In the nightmare it
        /// only shudders and groans (Levitatable.Strain): the difference between the two selves, felt by
        /// trying, at the same tree that lifts in the dream.
        /// </summary>
        IEnumerator TryTheTree()
        {
            if (fallenTree == null || fallenTree.GetComponent<Levitatable>() == null) yield break;
            tryingTree = true;
            treeStrained = false;
            hintIndex = 0;
            Pip.Say("See that fallen tree blocking the path? Try to lift it, like the spellbook. Point, then shake!", 6f);
            for (float t = 0; t < 25f * Pacing.Scale && !treeStrained; t += Time.deltaTime) yield return null;
            tryingTree = false;
            heavyTold = true;
            yield return Pacing.Quiet(treeStrained ? 0.6f : 0.2f);
            Pip.Say((treeStrained ? "Too heavy! " : "Trust me, it won't budge. ") +
                    "In the nightmare, fear makes everything heavy. Remember this tree: in the dream, you'll lift it!", 6f);
            yield return Pacing.Quiet(1f);
        }

        /// <summary>The nightmare self tried to lift something: it only shudders. Said once, briefly.</summary>
        void OnStrained(Levitatable lev)
        {
            if (fallenTree != null && lev.transform == fallenTree) treeStrained = true;
            if (tryingTree || heavyTold) return;
            heavyTold = true;
            PromptUI.Status("Too heavy… fear makes everything heavy here", 3f);
        }

        /// <summary>The nightmare self tried to hop (teleport): it can't. Said once.</summary>
        void OnHopRefused()
        {
            if (hopTold) return;
            hopTold = true;
            PromptUI.Status("No hopping in the nightmare: your feet are too heavy", 3f);
        }

        void EarnStillness()
        {
            hiddenRune = true;
            if (Wand.Instance != null) Wand.Instance.AddRune();
            Badges.Award("Rune of Stillness", "Rune 2 of 3. Place it in the shrine to wake the last trial.", Blue);
            Go(Step.PlaceStillness);
        }

        /// <summary>After the second rune, the last challenge: face what hunts you.</summary>
        IEnumerator CourageAwaits()
        {
            Go(Step.FaceFear);
            yield return Pacing.Quiet(1.5f);
            Pip.Say("Two in. But it's still out there… you can't hide forever.", 4f);
            yield return Pacing.Wait(pauseBetweenRunes * 0.5f);
            riddlesShown = 3;
            UpdateSigns();
        }

        void OnCalled(World w)
        {
            if (w == World.Nightmare && Current == Step.FaceFear && riddlesShown >= 3 && !shadowCalled)
            {
                shadowCalled = true;
                hintIndex = 0;
                StartCoroutine(FaceTheFear());
            }
            else if (w == World.Dream && FriendsOpen)
            {
                friendsDone = true;
                Badges.Award("Friendship Badge", $"Dream trial {DreamDone} of 4. Your friends will show you the way.", Green);
                StartCoroutine(FriendsArrived());
                TrialDone();
            }
        }

        /// <summary>
        /// The call answered. Hoofbeats sound far off, then come closer through the fog;
        /// two pale eyes appear first, then the shadow itself, so it never pops up out of nowhere.
        /// </summary>
        IEnumerator FaceTheFear()
        {
            if (Stalker.Instance != null) Stalker.Instance.active = false;   // the circling stops: it is coming
            Pip.Say("It heard you. Don't run. Stay right here.", 4f, true);
            yield return Pacing.Wait(2f);
            if (Unicorn.Instance != null) Unicorn.Instance.AppearAsShadow();
            else OnShadowGone();
        }

        public void OnShadowGone()
        {
            if (Stalker.Instance != null) Stalker.Instance.Calm();
            if (Wand.Instance != null) Wand.Instance.AddRune();
            Go(Step.PlaceCourage);
            StartCoroutine(AfterShadow());
        }

        IEnumerator AfterShadow()
        {
            yield return Pacing.Wait(1.5f);   // let the shadow fade away first
            Badges.Award("Rune of Courage", "Rune 3 of 3. Place it and the nightmare lifts.", Violet);
            yield return Pacing.Quiet(1f);
            Pip.Say("Only a shadow… and you faced it.", 4f);
        }

        IEnumerator FriendsArrived()
        {
            yield return Pacing.Quiet(1f);
            Pip.Say("They were hiding all along! Follow them: they know the way.", 4f);
            yield return Pacing.Quiet(1f);
            LeadOn();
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

        /// <summary>
        /// The dream self, felt one change at a time: the same woods, a different body. Each line names
        /// something the player can try at once (walk, look, reach), so the change is lived, not told.
        /// </summary>
        IEnumerator DreamBegins()
        {
            UpdateSigns();
            // Let the sunrise sink in before anyone speaks.
            yield return Pacing.Wait(3f);
            // The unicorn waits in the clearing from the start, so the dance can come first, last or in between.
            if (Unicorn.Instance != null) Unicorn.Instance.EnterClearing();
            levitateTold = true;   // the card below points at the tree already
            Pip.Say("The nightmare is gone! You were only scared. Now: four dream trials, in any order you like!", 5f);
            yield return Pacing.Quiet(1f);
            // The two selves side by side, in things the player has just felt and can try at once.
            PromptUI.Show(PromptUI.Kind.Goal, "What changed",
                "<b>In the nightmare</b>: slow, heavy steps. Small. No hopping. The tree wouldn't budge.\n" +
                "<b>In the dream</b>: light, quick steps. Tall. You can hop. And that tree? Try it!", 11f);
            yield return Pacing.Quiet(1f);
            Go(Step.CallFriends);
        }

        // ---------------------------------------------------------------- Act 2 events

        public void OnTreeMoved()
        {
            if (treeDone) return;
            treeDone = true;
            Badges.Award("Levitara Badge", $"Dream trial {DreamDone} of 4. The trail is open.", Blue);
            LeadOn();
            TrialDone();
        }

        public void OnSpring()
        {
            if (springDone) return;
            springDone = true;
            Badges.Award("Spring Badge", $"Dream trial {DreamDone} of 4. The river is awake.", Pink);
            LeadOn();
            TrialDone();
        }

        void DanceDone()
        {
            danceDone = true;
            Badges.Award("Dance Badge", $"Dream trial {DreamDone} of 4. The unicorn danced with you.", Pink);
            if (!AllDreamDone) StartCoroutine(Then(1f, () => Pip.Say("The unicorn loves you! It will bless your wand once the other trials are done.", 5f)));
            TrialDone();
        }

        /// <summary>A dream trial is done: the signs update, and the focus moves on. After the last one, the ceremony.</summary>
        void TrialDone()
        {
            UpdateSigns();
            if (!AllDreamDone) { Go(NextOpen(PlayerRig.Instance != null ? PlayerRig.Instance.Head.position : Vector3.zero)); return; }
            Go(Step.Clearing);
            SetRoute(routeToClearing);
            if (!InClearing(PlayerRig.Instance != null ? PlayerRig.Instance.Head.position : Vector3.zero))
                StartCoroutine(Then(1.5f, () => Pip.Say("All four dream trials! Now to the Moon Clearing: the unicorn is waiting for you.", 5f)));
        }

        /// <summary>The animals lead to the first unfinished place along the trail.</summary>
        void LeadOn()
        {
            if (!friendsDone) return;
            SetRoute(!treeDone ? routeToTree : !springDone ? routeToLake : routeToClearing);
        }

        bool InClearing(Vector3 head) => clearingCentre != null && Flat(head, clearingCentre.position) < 11f;

        /// <summary>The trial to point at next: the friends first (they can be called anywhere), else the nearest place.</summary>
        Step NextOpen(Vector3 head)
        {
            if (!friendsDone) return Step.CallFriends;
            Step best = Step.Clearing;
            float bestD = float.MaxValue;
            void Try(bool open, Transform at, Step s)
            {
                if (!open || at == null) return;
                float d = Flat(head, at.position);
                if (d < bestD) { bestD = d; best = s; }
            }
            Try(!treeDone, fallenTree, Step.Levitate);
            Try(!springDone, lakeShore, Step.Lake);
            Try(!danceDone, clearingCentre, Step.Clearing);
            return best;
        }

        /// <summary>
        /// Moves the focus to the unfinished trial you're at (so hints and the glowing path follow you), and
        /// away from a trial that is done. Never changes because you merely walk between places.
        /// </summary>
        void UpdateFocus(Vector3 head)
        {
            var lake = FrozenLake.Instance;
            Step want = Current;
            if (!treeDone && fallenTree != null && Flat(head, fallenTree.position) < 7f) want = Step.Levitate;
            else if (!springDone && lake != null && lake.PlayerAtShore) want = Step.Lake;
            else if (!danceDone && InClearing(head)) want = Step.Clearing;
            else
            {
                bool done = Current == Step.CallFriends ? friendsDone : Current == Step.Levitate ? treeDone : Current == Step.Lake ? springDone : danceDone && !AllDreamDone;
                if (done) want = NextOpen(head);
            }
            if (want != Current) Go(want);
        }

        static void SetRoute(Transform[] points)
        {
            Creature.Route.Clear();
            if (points == null) return;
            foreach (var p in points) if (p != null) Creature.Route.Add(p.position);
        }

        IEnumerator WandCeremony()
        {
            if (ceremonyStarted) yield break;
            ceremonyStarted = true;
            Go(Step.Ceremony);
            ProgressBar.Hide();
            PromptUI.Clear();
            yield return Pacing.Quiet(0.5f);
            Pip.Say("Hold your wand out. The unicorn will bless it.", 4f);
            if (MusicBox.Instance != null) MusicBox.Instance.End();
            yield return Pacing.Wait(1.5f);
            Firefly.SwirlCenter = null;
            if (Unicorn.Instance != null) yield return Unicorn.Instance.Ceremony();
            if (Wand.Instance != null) Wand.Instance.MakePermanent();
            if (WitchAvatar.Instance != null) WitchAvatar.Instance.AddStarCloak();
            Fx.Play2D(ProceduralAudio.Chime, 1f, 0.6f);
            Badges.Award("True Wizard", "Your light is yours now, awake or asleep.", LightGold);
            yield return Pacing.Quiet(1.5f);
            Pip.Say("You're a true wizard. Time to wake up…", 4f);
            yield return Pacing.Quiet(1f);
            yield return WakeUp();
        }

        IEnumerator WakeUp()
        {
            Go(Step.Done);
            HasWokenUp = true;
            if (ScreenFader.Instance != null) yield return ScreenFader.Instance.FadeTo(1f, 3.5f, Color.white);
            else yield return new WaitForSeconds(3.5f);
            SceneManager.LoadScene(towerScene);
        }

        // ---------------------------------------------------------------- per frame

        void Update()
        {
            stepTime += Time.deltaTime;
            hintCooldown -= Time.deltaTime;
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            Vector3 head = rig.Head.position;

            if (rig.HintPressedThisFrame && hintCooldown <= 0f && Current != Step.Waking) ShowHint();
            var wand = Wand.Instance;
            if (wand != null && wand.Energy > 0.9f) fadeHintGiven = false;

            signTimer -= Time.deltaTime;
            if (signTimer <= 0f) { signTimer = 0.5f; UpdateSigns(); }

            GuidePip(head);

            switch (Current)
            {
                case Step.FindShrine:
                    if (shrine != null && Flat(head, shrine.position) < 4.5f) ShrineFound();
                    break;

                case Step.Hide:
                    if (!hiddenRune && HideController.HiddenTime >= 5f) EarnStillness();
                    break;
            }

            // The dream trials: all open at once, each noticed when you get there.
            if (DreamOpen)
            {
                UpdateFocus(head);
                if (!treeDone && !levitateTold && fallenTree != null && Vector3.Distance(head, fallenTree.position) < 8f)
                {
                    levitateTold = true;
                    Pip.Say("Our tree! Too heavy in the nightmare… but now? Point, then shake!", 4f);
                }
                var lake = FrozenLake.Instance;
                if (!springDone && !lakeTold && lake != null && lake.PlayerAtShore)
                {
                    lakeTold = true;
                    Pip.Say("Frozen solid! Sit in the glowing white circle and keep still to wake spring. Or just walk across the ice!", 5f);
                }
                Dance(rig, head);
            }

#if UNITY_EDITOR
            DebugKeys();
#endif
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = 0; b.y = 0; return Vector3.Distance(a, b); }

        /// <summary>After the wand is lit, Pip flies ahead along the trail toward the shrine.</summary>
        void GuidePip(Vector3 head)
        {
            var pip = Pip.Instance;
            if (pip == null) return;
            bool guiding = Current == Step.FindShrine;
            if (guiding)
            {
                float stop = shrine != null ? shrine.position.z - 1f : 20f;
                float z = Mathf.Min(head.z + 6f, stop);
                float x = z >= stop - 0.01f && shrine != null ? shrine.position.x - 1.6f : 0f;
                pip.guidePoint = new Vector3(x, GroundProbe.Height(new Vector3(x, 0f, z)), z);
            }
            pip.hasGuide = guiding;
        }

        void Dance(PlayerRig rig, Vector3 head)
        {
            bool inClearing = InClearing(head);
            if (inClearing && AllDreamDone) { StartCoroutine(WandCeremony()); return; }
            if (inClearing && !clearingTold && !danceDone)
            {
                clearingTold = true;
                stepTime = 0f;
                Pip.Say("The Moon Clearing! Hear the music box? Dance to it!", 3f);
            }
            if (!inClearing || danceDone)
            {
                if (Firefly.SwirlCenter != null) Firefly.SwirlCenter = null;
                return;
            }

            // The progress bar shows how much dancing is left, and shines while your dancing counts.
            ProgressBar.Set("Dancing", danceTime / danceSeconds, rig.IsDancing);
            if (rig.IsDancing)
            {
                danceTime += Time.deltaTime;
                notDancingTime = 0f;
                Firefly.SwirlCenter = rig.Head;
                if (!unicornTold && Unicorn.Instance != null && Unicorn.Instance.Emerged)
                {
                    unicornTold = true;
                    Pip.Say("Look! The unicorn is dancing with you!", 3f);
                }
            }
            else
            {
                if (Firefly.SwirlCenter != null) Firefly.SwirlCenter = null;
                if (danceTime > 0.5f)
                {
                    notDancingTime += Time.deltaTime;
                    if (notDancingTime > 2.5f)
                    {
                        notDancingTime = -4f;
                        PromptUI.Status("Keep both hands moving", 3f);
                    }
                }
            }
            if (danceTime > danceSeconds) { ProgressBar.Hide(); DanceDone(); }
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
                case Step.FindShrine: ShrineFound(); break;
                case Step.PlaceLight:
                case Step.PlaceStillness:
                case Step.PlaceCourage: if (Shrine.Instance != null && wand != null) Shrine.Instance.PlaceNow(wand.Runes); break;
                case Step.Hoofbeats: StopAllCoroutines(); riddlesShown = 2; if (Stalker.Instance != null) Stalker.Instance.Activate(); Go(Step.Hide); break;
                case Step.Hide: if (!hiddenRune) EarnStillness(); break;
                case Step.FaceFear: riddlesShown = 3; OnCalled(World.Nightmare); break;
                case Step.CallFriends: foreach (var c in Creature.All) c.OnCalled(); OnCalled(World.Dream); break;
                case Step.Levitate: if (fallenTree != null && fallenTree.GetComponent<Levitatable>() != null) fallenTree.GetComponent<Levitatable>().Levitate(); break;
                case Step.Clearing: danceTime = danceSeconds + 1f; break;
            }
        }

        IEnumerator SkipToDream()
        {
            var wand = Wand.Instance;
            if (wand == null || WorldState.Current == World.Dream) yield break;
            while (!wand.IsLit) wand.AddGlowfly();
            while (wand.Runes < 3) wand.AddRune();
            hiddenRune = shrineFound = shadowCalled = true;
            riddlesShown = 3;
            if (Stalker.Instance != null) Stalker.Instance.Calm();
            if (MusicBox.Instance != null) MusicBox.Instance.Play();
            OnShrineAwake();
            if (WorldState.Instance != null) WorldState.Instance.BecomeDream();
        }
#endif
    }
}
