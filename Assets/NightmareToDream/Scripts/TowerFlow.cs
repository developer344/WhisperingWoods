using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>
    /// The tower room at the magic academy: the prologue (the onboarding) and the epilogue.
    ///
    /// Night: Pip lands on the windowsill, says who it is (the academy owl, your guide) and what tonight
    /// is: you're so nervous about tomorrow's Wand Ceremony that your dream starts as a nightmare.
    /// (The dream comes from the worry; it is not a test you must pass before the ceremony.) First the controls, each button marked on your own finger. Then every action that matters in the dream, practised here, each
    /// showing straight away what it does (a little glowing figure acts each one out):
    ///   touch with the wand tip  a glowfly flares            (catching, placing)
    ///   shake the wand           the wand flares             (waking light)
    ///   point, then shake        a spellbook lifts           (lifting)
    ///   dance                    the flower pots bloom       (growing flowers)
    ///   crouch and keep still    the room goes quiet         (hiding, stillness)
    ///   whistle                  Pip flies to you            (calling)
    /// Then how dreams work: goals on signs, a glowing path, your wrist, the hint button. Then bed.
    /// Morning (after the woods): sunrise, a glowfly in the jar, Pip.
    /// </summary>
    public class TowerFlow : MonoBehaviour
    {
        public Candle[] candles;
        public StarCeiling stars;
        public Light moon, sunrise;
        public Transform bed;
        public Transform windowSill, pipEntry;
        public XRGrabInteractable wand;
        [Tooltip("The spellbook that lifts when you point the wand at it and shake (practice).")]
        public Levitatable book;
        [Tooltip("Flower pots that bloom when you dance (practice).")]
        public FlowerOpen[] flowerPots;
        public GameObject jarGlowfly;
        public Renderer window;
        public string woodsScene = "WhisperingWoods";
        public float bedDistance = 2f;
        [Tooltip("Pip introduces itself and the controller buttons before the story starts.")]
        public bool controllerTutorial = true;
        [Tooltip("Story speed: every pause between story beats is multiplied by this. 1 = fast, 1.5 = relaxed, 2 = slow.")]
        public float storyPace = 1.5f;

        bool Morning => WoodsFlow.HasWokenUp;
        bool wandTaken, sleeping, readyForBed;
        // The practice step on now, so the hint button can show it again.
        string practiceText, practiceCaption;
        SpiritGuide.Gesture? practiceGesture;
        AudioSource fire, wind;
        Transform bedMarker;
        // Holding the left Menu button skips the tutorial and goes straight to sleep.
        const float SkipHoldSeconds = 1.2f;
        const string SkipHintText = "hold <b>Menu</b> (left) to skip the tutorial";
        float skipHeld;
        // The skippable part: only the controls and the spell practice. The story, the bed and falling
        // asleep are never skipped.
        bool tutorialRunning;
        Coroutine tutorial, hushRoutine, pipComesRoutine;
        // Things the practice made (a glowfly, a light, music...), cleared up when the tutorial is skipped.
        readonly System.Collections.Generic.List<Object> practiceTemp = new System.Collections.Generic.List<Object>();

        void Start()
        {
            Pacing.Scale = storyPace;
            fire = Fx.Loop(gameObject, ProceduralAudio.Crackle, 0.09f);
            wind = Fx.Loop(gameObject, ProceduralAudio.Wind, 0.14f);
            if (Morning) fire.volume = 0f; // the fire died away in the night
            if (wand != null) wand.selectEntered.AddListener(OnWandTaken);
            RenderSettings.fog = false;
            if (Morning) SetupMorning(); else SetupNight();
            PromptUI.SkipHint = null;   // shown only while the controls tutorial runs
            PromptUI.ShowControls = !Morning;
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(0f, 2.5f, Morning ? Color.white : Color.black);
            StartCoroutine(Morning ? MorningScene() : NightScene());
        }

        void OnDestroy()
        {
            PromptUI.SkipHint = null;
            PromptUI.ShowControls = false;
            if (wand != null) wand.selectEntered.RemoveListener(OnWandTaken);
        }

        void SetupNight()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.13f, 0.2f);
            if (sunrise != null) sunrise.enabled = false;
            if (moon != null) moon.enabled = true;
            if (jarGlowfly != null) jarGlowfly.SetActive(false);
            Mat.Tint(window, new Color(0.05f, 0.07f, 0.2f), new Color(0.08f, 0.12f, 0.35f));
            SetSky(new Color(0.02f, 0.02f, 0.06f));
        }

        void SetupMorning()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.6f, 0.55f, 0.5f);
            if (sunrise != null) sunrise.enabled = true;
            if (moon != null) moon.enabled = false;
            foreach (var c in candles) if (c != null) c.Extinguish(false);
            if (stars != null) stars.SetVisible(0.15f);
            if (jarGlowfly != null) jarGlowfly.SetActive(true);
            Mat.Tint(window, new Color(1f, 0.85f, 0.65f), new Color(1f, 0.8f, 0.55f) * 1.6f);
            SetSky(new Color(0.85f, 0.7f, 0.55f));
            if (wand != null) wand.gameObject.SetActive(false);
            if (Pip.Instance != null && windowSill != null) { Pip.Instance.transform.position = windowSill.position; Pip.Instance.perch = windowSill; }
        }

        static void SetSky(Color c)
        {
            var rig = PlayerRig.Instance;
            var cam = rig != null ? rig.Head.GetComponent<Camera>() : Camera.main;
            if (cam == null) return;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = c;
        }

        IEnumerator NightScene()
        {
            // A quiet moment in the candle-lit room first.
            yield return Pacing.Wait(3f);
            if (Pip.Instance != null && windowSill != null)
            {
                Pip.Instance.FlyTo(windowSill, 3.5f);
                yield return new WaitForSeconds(4f);
            }
            // Who Pip is, then the whole story in one card. Few pop-ups: the rest is learned by doing.
            Pip.Say("Hoo-hoo! Over here, on the windowsill! I'm Pip, the academy owl, your guide tonight.", 5f);
            yield return Pacing.Quiet(0.5f);
            PromptUI.Show(PromptUI.Kind.Goal, "Nightmare to Dream",
                "Tomorrow is your Wand Ceremony, and you're so nervous you can hardly sleep.\n" +
                "Worries turn dreams into <b>nightmares</b>: you're slow, small, and some spells won't work. " +
                "Face your fears, and the same woods become a <b>dream</b>.", 12f);
            yield return Pacing.Quiet(0.8f);
            if (controllerTutorial)
            {
                // Run as its own coroutine, so skipping stops just this part and the story carries on here.
                tutorialRunning = true;
                PromptUI.SkipHint = SkipHintText;
                tutorial = StartCoroutine(Tutorial());
                while (tutorialRunning) yield return null;
                PromptUI.SkipHint = null;
                yield return Pacing.Quiet(0.5f);
            }
            yield return HowDreamsWork();
            PromptUI.SkipHint = null;
            Pip.Say("Now, off to bed. Sweet dreams!", 4f);   // the glowing Zzz says where and how
            readyForBed = true;
            ShowBedMarker();
        }

        IEnumerator Tutorial()
        {
            yield return ControllerTutorial();
            yield return SpellPractice();
            tutorialRunning = false;
        }

        /// <summary>
        /// The buttons, one at a time, each marked by a pulsing spark on the finger that rests on it.
        /// Every step waits until you try it (or moves on after a while).
        /// </summary>
        IEnumerator ControllerTutorial()
        {
            var rig = PlayerRig.Instance;
            const int n = 7;
            ButtonCue.Show(ButtonCue.Button.Thumbstick, true, false);
            yield return Practice($"Controls 1 of {n}", "<b>Left stick</b>, under your left thumb: walk. Take a few steps.", null, null, 15f, () => rig != null && rig.MoveSpeed > 0.4f);
            float yaw0 = rig != null ? rig.Origin.eulerAngles.y : 0f;
            ButtonCue.Show(ButtonCue.Button.Thumbstick, false, true);
            yield return Practice($"Controls 2 of {n}", "<b>Right stick</b>, under your right thumb: flick it left or right to turn.", null, null, 12f, () => rig != null && Mathf.Abs(Mathf.DeltaAngle(yaw0, rig.Origin.eulerAngles.y)) > 15f);
            if (!wandTaken)
            {
                ButtonCue.Show(ButtonCue.Button.Grip, true, true);
                yield return Practice($"Controls 3 of {n}", "<b>Grip</b>, the button under your middle finger: hold it to grab. Take your wand from the nightstand.", null, null, 30f, () => wandTaken);
            }
            if (!wandTaken)
            {
                var w = wand != null ? wand.GetComponent<Wand>() : null;
                if (w != null) w.AttachToRightHand();
                wandTaken = true;
                yield return Pacing.Wait(1f);
            }
            ButtonCue.Show(ButtonCue.Button.Trigger, false, true);
            yield return Practice($"Controls 4 of {n}", "<b>Trigger</b>, the button under your index finger: use things. Squeeze it once.", null, null, 12f, () => rig != null && rig.TriggerPressedThisFrame);
            ButtonCue.Show(ButtonCue.Button.Primary, false, true);
            yield return Practice($"Controls 5 of {n}", "<b>A</b>, under your right thumb: jump. Press it.", SpiritGuide.Gesture.Jump, "Press A", 12f, () => rig != null && rig.PrimaryPressedThisFrame);
            Vector3 o0 = rig != null ? rig.Origin.position : Vector3.zero;
            yield return Practice($"Controls 6 of {n}", "Hop! Push the <b>right stick</b> forward, aim the arc at the floor, then let go. <size=85%>(Only in a dream: nightmares are too heavy for hopping.)</size>", null, null, 18f,
                () => rig != null && Vector3.Distance(rig.Origin.position, o0) > 0.8f && !rig.IsCrouching);
            ButtonCue.Show(ButtonCue.Button.Secondary, true, true);
            yield return Practice($"Controls 7 of {n}", "<b>B or Y</b>, the top buttons: ask me for a hint, any time you're stuck. Try it!", null, null, 12f, () => rig != null && rig.HintPressedThisFrame);
            ButtonCue.Hide();
        }

        /// <summary>
        /// Every action that has a consequence in the dream, practised here. The little figure acts each
        /// one out; when you do it, the room answers, so you see what the gesture does.
        /// </summary>
        IEnumerator SpellPractice()
        {
            var rig = PlayerRig.Instance;
            var w = wand != null ? wand.GetComponent<Wand>() : Wand.Instance;
            const int n = 7;

            // 1. Touch with the wand tip: a glowfly, the same little bug you'll catch in the woods.
            var orb = MakeGlowfly(rig);
            Vector3 orbHome = orb != null ? orb.position : Vector3.zero;
            yield return Practice($"Spell practice 1 of {n}", "Spells are moves, not words: copy the glowing figure.\nA glowfly from my jar! <b>Touch</b> it with the tip of your wand.", SpiritGuide.Gesture.Touch, "Wand tip to the glowfly", 25f,
                () =>
                {
                    if (orb == null || w == null) return false;
                    float t = Time.time;
                    orb.position = orbHome + new Vector3(Mathf.Sin(t * 1.3f) * 0.04f, Mathf.Sin(t * 2.1f) * 0.03f, Mathf.Sin(t * 0.9f) * 0.03f);
                    return Vector3.Distance(w.tip.position, orb.position) < 0.13f;
                },
                () =>
                {
                    if (orb != null) { Fx.Burst(orb.position, new Color(1f, 0.9f, 0.5f), 20, 0.6f, 0.03f); Destroy(orb.gameObject); }
                    if (w != null) w.Flare(1.5f);
                });
            if (orb != null) Destroy(orb.gameObject);

            // 2. Shake.
            yield return Practice($"Spell practice 2 of {n}", "<b>Shake</b> your wand, quick, up and down.", SpiritGuide.Gesture.Shake, "Shake the wand", 20f,
                () => rig != null && (rig.RightShaking || rig.LeftShaking),
                () => { if (w != null) w.Flare(2.5f); { var c_p_Spell_Shake = ProceduralAudio.Slot("Spell_Shake", ProceduralAudio.Chime, 1.5f, out var p_Spell_Shake); Fx.Play2D(c_p_Spell_Shake, 0.4f, p_Spell_Shake); } });

            // 3. Point, then shake: lift. Forgiving: the book lights up while it's aimed at, and a shake
            // counts if it was aimed at a moment ago (shaking moves the wand off target).
            float aimedAt = -99f;
            var bookLight = BookGlow();
            yield return Practice($"Spell practice 3 of {n}", "<b>Point</b> your wand at the top spellbook on the desk. When it glows, <b>shake</b>!", SpiritGuide.Gesture.Lift, "Point, then shake", 30f,
                () =>
                {
                    if (rig == null || w == null || book == null) return false;
                    bool aiming = Vector3.Angle(w.tip.forward, book.transform.position - w.tip.position) < 30f;
                    if (aiming) aimedAt = Time.time;
                    bool lit = Time.time - aimedAt < 0.8f;
                    if (bookLight != null) bookLight.intensity = Mathf.MoveTowards(bookLight.intensity, lit ? 1.6f : 0f, Time.deltaTime * 6f);
                    return lit && (rig.RightShaking || rig.LeftShaking);
                },
                () => { if (book != null) book.Levitate(); });
            if (bookLight != null) Destroy(bookLight.gameObject);

            // 4. Dance: flowers grow.
            var waltz = Fx.Loop(gameObject, ProceduralAudio.DreamWaltz, 0f);
            practiceTemp.Add(waltz);
            float danced = 0f, lastDanced = -99f;
            yield return Practice($"Spell practice 4 of {n}", "<b>Dance!</b> Wave both hands to the music.", SpiritGuide.Gesture.Dance, "Wave both hands", 30f,
                () =>
                {
                    if (waltz != null) waltz.volume = Mathf.MoveTowards(waltz.volume, 0.35f, Time.deltaTime * 0.3f);
                    bool dancing = rig != null && rig.IsDancing;
                    if (dancing) { danced += Time.deltaTime; lastDanced = Time.time; }
                    // Only once they've started dancing, and for a moment after they stop.
                    if (danced > 0f && Time.time - lastDanced < 3f) ProgressBar.Set("Dancing", danced / 3f, dancing);
                    return danced > 3f;
                },
                () => { if (flowerPots != null) foreach (var f in flowerPots) if (f != null) f.Open(); });
            StartCoroutine(FadeOut(waltz, 3f));

            // 5. Pick a flower: what you'll do in the dream to wake the music box.
            PickFlower potted = null;
            foreach (var f in PickFlower.All) if (f != null && f.anyWorld) { potted = f; break; }
            if (potted != null)
            {
                ButtonCue.Show(ButtonCue.Button.Grip, true, true);
                yield return Practice($"Spell practice 5 of {n}",
                    "In dreams you can pick flowers. Pick the one on the windowsill: reach it with either hand and hold <b>grip</b>.",
                    null, null, 30f,
                    () => potted == null || potted.Held,
                    () => { if (potted != null && potted.blossom != null) Fx.Burst(potted.blossom.position, new Color(1f, 0.8f, 0.9f), 20, 0.5f, 0.02f, 1f); });
            }

            // 5. Crouch and keep still: the room goes quiet.
            float still = 0f;
            yield return Practice($"Spell practice 6 of {n}", "<b>Crouch</b> down low, and keep still.", SpiritGuide.Gesture.Crouch, "Crouch, keep still", 25f,
                () =>
                {
                    if (rig != null && rig.IsCrouching && rig.HeadSpeed < 0.3f) still += Time.deltaTime; else still = 0f;
                    return still > 2.5f;
                },
                () => hushRoutine = StartCoroutine(Hush()));

            // 6. Whistle: calling brings Pip to you. The pose is checked first, then the sound, and the
            // player is told when the pose is right, so it's clear what is still missing.
            float atMouth = 0f;
            bool poseTold = false;
            yield return Practice($"Spell practice 7 of {n}",
                "Call me! Hold a hand in front of your mouth, then <b>whistle</b>, or just blow: <i>fffff</i>.",
                SpiritGuide.Gesture.Whistle, "Hand at mouth, then whistle", 30f,
                () =>
                {
                    if (rig == null) return false;
                    atMouth = rig.HandAtMouth ? atMouth + Time.deltaTime : 0f;
                    if (atMouth > 1.2f && !poseTold && !rig.IsCalling)
                    {
                        poseTold = true;
                        PlayerRig.Haptic(0, 0.2f, 0.05f);
                        PromptUI.Status("That's it! Now whistle or blow", 3f);
                    }
                    return rig.IsCalling;
                },
                () => pipComesRoutine = StartCoroutine(PipComes(rig)));
        }

        /// <summary>How to find your way, without telling the story.</summary>
        IEnumerator HowDreamsWork()
        {
            PromptUI.Show(PromptUI.Kind.Goal, "Finding your way",
                "• Your goals are carved on <b>signs</b> along the way.\n" +
                "• Glowing stones mark the <b>path</b>, and I fly ahead.\n" +
                "• Your <b>left wrist</b> shows your badges, and what you can do right now.\n" +
                "• Stuck? Press <b>B or Y</b>.\n" +
                "• In the nightmare, some spells won't work. When they work again, you're dreaming!", 13f);
            yield return Pacing.Quiet(0.5f);
            // Why practise spells that fail in the nightmare: said here, and felt there (the heavy tree).
            yield return Pacing.Quiet(1f);
        }

        /// <summary>
        /// One practice step: the text (Practice style), the little figure acting it out, a wait until you
        /// do it (or a timeout), then a chirp, a buzz and what it did (consequence). No extra pop-ups.
        /// </summary>
        IEnumerator Practice(string label, string text, SpiritGuide.Gesture? gesture, string caption, float timeout,
            System.Func<bool> done, System.Action consequence = null)
        {
            practiceText = text; practiceGesture = gesture; practiceCaption = caption;
            PromptUI.Show(PromptUI.Kind.Practice, label, text, timeout, true);
            if (gesture.HasValue) SpiritGuide.Show(gesture.Value, caption, timeout);
            // Give time to read it before it can count.
            float readTime = Mathf.Min(Pacing.ReadingSeconds(text) * 0.4f, 2.5f);
            timeout = Mathf.Max(timeout, Pacing.ReadingSeconds(text)) * Pacing.Scale;
            bool success = false;
            PromptUI.ConsumeSkip();   // a stale X from before this step doesn't count
            for (float t = 0; t < timeout; t += Time.deltaTime)
            {
                if (PromptUI.ConsumeSkip()) break;   // X: skip this step
                bool d = done();
                if (t > readTime && d) { success = true; break; }
                yield return null;
            }
            SpiritGuide.Hide();
            ButtonCue.Hide();
            PromptUI.Clear();
            practiceText = null;
            if (success)
            {
                consequence?.Invoke();
                { var c_p_Spell_Success = ProceduralAudio.Slot("Spell_Success", ProceduralAudio.Chirp, 1.4f, out var p_Spell_Success); Fx.Play2D(c_p_Spell_Success, 0.5f, p_Spell_Success); }
                PlayerRig.Haptic(0, 0.25f, 0.08f);
                yield return Pacing.Wait(1.4f);
            }
            else
            {
                consequence?.Invoke();   // show what it does anyway
                yield return Pacing.Wait(0.8f);
            }
        }

        /// <summary>A soft point of light that shows the spellbook is aimed at.</summary>
        Light BookGlow()
        {
            if (book == null) return null;
            var l = new GameObject("Aim Glow").AddComponent<Light>();
            l.transform.SetParent(book.transform, false);
            l.transform.localPosition = Vector3.up * 0.15f;
            l.type = LightType.Point; l.range = 0.8f; l.intensity = 0f; l.color = new Color(0.65f, 0.85f, 1f);
            practiceTemp.Add(l.gameObject);
            return l;
        }

        /// <summary>A practice glowfly: the same little bug as in the woods, drifting in front of you.</summary>
        Transform MakeGlowfly(PlayerRig rig)
        {
            if (rig == null) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "Practice Glowfly";
            practiceTemp.Add(go);
            go.transform.localScale = Vector3.one * 0.045f;
            Vector3 fwd = rig.Head.forward; fwd.y = 0; fwd.Normalize();
            go.transform.position = rig.Head.position + fwd * 0.55f + Vector3.Cross(Vector3.up, fwd) * 0.15f + Vector3.down * 0.35f;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat.Get(Mat.Glow);
            Mat.Tint(r, new Color(0.95f, 1f, 0.55f), new Color(0.9f, 1f, 0.45f) * 2.5f);
            var halo = new GameObject("Glow").AddComponent<Light>();
            halo.transform.SetParent(go.transform, false);
            halo.type = LightType.Point; halo.range = 0.5f; halo.intensity = 0.8f; halo.color = new Color(0.9f, 1f, 0.5f);
            return go.transform;
        }

        IEnumerator Hush()
        {
            float f0 = fire != null ? fire.volume : 0f, w0 = wind != null ? wind.volume : 0f;
            for (float t = 0; t < 4f; t += Time.deltaTime)
            {
                float k = t < 1f ? 1f - t : t > 3f ? t - 3f : 0f;
                if (fire != null) fire.volume = f0 * k;
                if (wind != null) wind.volume = w0 * k;
                yield return null;
            }
            if (fire != null) fire.volume = f0;
            if (wind != null) wind.volume = w0;
        }

        IEnumerator PipComes(PlayerRig rig)
        {
            var pip = Pip.Instance;
            if (pip == null || rig == null) yield break;
            var spot = new GameObject("Pip Visit").transform;
            practiceTemp.Add(spot.gameObject);
            Vector3 fwd = rig.Head.forward; fwd.y = 0; fwd.Normalize();
            spot.position = rig.Head.position + fwd * 0.8f + Vector3.Cross(Vector3.up, fwd) * -0.3f + Vector3.down * 0.1f;
            pip.FlyTo(spot, 1.5f);
            yield return new WaitForSeconds(1.6f);
            { var c_p_Pip_Arrive = ProceduralAudio.Slot("Pip_Arrive", ProceduralAudio.Hoot, 1.2f, out var p_Pip_Arrive); Fx.PlayAt(c_p_Pip_Arrive, pip.transform.position, 0.8f, 1f, p_Pip_Arrive); }
            yield return new WaitForSeconds(2.5f);
            if (windowSill != null) pip.FlyTo(windowSill, 2f);
            Destroy(spot.gameObject, 3f);
        }

        static IEnumerator FadeOut(AudioSource a, float seconds)
        {
            if (a == null) yield break;
            float v = a.volume;
            for (float t = 0; t < seconds; t += Time.deltaTime) { a.volume = v * (1f - t / seconds); yield return null; }
            Destroy(a);
        }

        /// <summary>A glowing "Zzz" that bobs over the pillow, so it's clear where to go to sleep.</summary>
        void ShowBedMarker()
        {
            if (bedMarker != null || bed == null) return;
            bedMarker = new GameObject("Sleep Here").transform;
            bedMarker.position = bed.position + Vector3.up * 1.3f;
            var tm = TextStyle.Create("Label", bedMarker, Vector3.zero, 0.12f, 0f, TMPro.TextAlignmentOptions.Center, new Color(0.8f, 0.9f, 1f), TextStyle.TitleFont);
            tm.text = "Z z z\n<size=45%>" + TextStyle.InFont("Sleep here: trigger", TextStyle.BodyFont) + "</size>";
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(bedMarker, false);
            l.type = LightType.Point; l.range = 2f; l.intensity = 0.6f; l.color = new Color(0.6f, 0.75f, 1f);
        }

        IEnumerator MorningScene()
        {
            yield return Pacing.Wait(4f);
            Pip.Say("Good morning! Ready for the real one?", 5f);
            yield return Pacing.Quiet(2f);
            PromptUI.Show(PromptUI.Kind.Goal, "The end", TextStyle.Title("The Whispering Woods") + "\n<size=80%>Look: a glowfly in your jar.</size>", 10f);
        }

        void OnWandTaken(SelectEnterEventArgs args)
        {
            if (wandTaken || Morning) return;
            wandTaken = true;
            // From now on the wand stays in the right hand without holding grip (as in the woods), so
            // both grips are free, for picking flowers too. Done a frame later, outside the grab event.
            StartCoroutine(KeepWandInHand());
            if (readyForBed) ShowBedMarker();
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            // The hint button shows the practice step again, acted out.
            if (rig != null && rig.HintPressedThisFrame && practiceText != null)
            {
                if (practiceGesture.HasValue) SpiritGuide.Show(practiceGesture.Value, practiceCaption);
                Pip.Hint(practiceText, "Hint");
            }
            if (rig == null || Morning || sleeping || bed == null) return;

            // Hold the left Menu button to skip the tutorial: a bar fills while it's held.
            skipHeld = tutorialRunning && rig.MenuHeld ? skipHeld + Time.deltaTime : 0f;
            if (skipHeld > 0f) ProgressBar.Set("Skipping the tutorial", skipHeld / SkipHoldSeconds, true);
            if (skipHeld >= SkipHoldSeconds) { SkipTutorial(); return; }

            Vector3 d = rig.Head.position - bed.position; d.y = 0;
            bool nearBed = d.magnitude < bedDistance;
            if (bedMarker != null)
            {
                var rigHead = rig.Head.position;
                bedMarker.position = bed.position + Vector3.up * (1.3f + Mathf.Sin(Time.time * 1.6f) * 0.06f);
                bedMarker.rotation = Quaternion.LookRotation(bedMarker.position - rigHead);
            }
            bool lyingDown = rig.HeadHeight < 0.75f;
            // Only once the onboarding is over, so a practice trigger pull or crouch near the bed can't end the night.
            if (nearBed && readyForBed && (rig.TriggerPressedThisFrame || lyingDown)) StartCoroutine(Sleep());
        }

        IEnumerator KeepWandInHand()
        {
            yield return null;
            var w = wand != null ? wand.GetComponent<Wand>() : null;
            if (w != null) w.AttachToRightHand(true);
        }

        /// <summary>
        /// Ends the controls tutorial wherever it is and tidies up after it (wand in hand). The story goes on
        /// from there: how to find your way, then off to bed, where you still press the trigger to sleep.
        /// </summary>
        void SkipTutorial()
        {
            if (!tutorialRunning) return;
            if (tutorial != null) StopCoroutine(tutorial);
            if (hushRoutine != null) StopCoroutine(hushRoutine);
            if (pipComesRoutine != null) StopCoroutine(pipComesRoutine);
            tutorial = hushRoutine = pipComesRoutine = null;
            SpiritGuide.Hide();
            ButtonCue.Hide();
            ProgressBar.Hide();
            PromptUI.Clear();
            practiceText = null;
            foreach (var o in practiceTemp) if (o != null) Destroy(o);
            practiceTemp.Clear();
            if (fire != null) fire.volume = 0.09f;   // in case the "keep still" hush was under way
            if (wind != null) wind.volume = 0.07f;
            if (Pip.Instance != null && windowSill != null) Pip.Instance.FlyTo(windowSill, 2f);
            // The wand goes into the right hand and stays there, even if a hand is grabbing it right now.
            var sw = wand != null ? wand.GetComponent<Wand>() : null;
            if (sw != null) sw.AttachToRightHand(true);
            wandTaken = true;
            PromptUI.SkipHint = null;
            tutorialRunning = false;   // the story (NightScene) carries on: finding your way, then bed
        }

        IEnumerator Sleep()
        {
            sleeping = true;
            PromptUI.SkipHint = null;
            ProgressBar.Hide();
            if (bedMarker != null) Destroy(bedMarker.gameObject);
            if (!wandTaken && wand != null && wand.GetComponent<Wand>() != null) wand.GetComponent<Wand>().AttachToRightHand();
            SpiritGuide.Hide();
            var heart = Fx.Loop(gameObject, ProceduralAudio.Heartbeat, 0f);
            // Quick: the candles go out one after another, then the room fades to black (about 4 s in all).
            const float perCandle = 0.25f, fade = 2.5f;
            foreach (var c in candles)
            {
                if (c == null) continue;
                c.Extinguish(true);
                yield return new WaitForSeconds(perCandle);
            }
            yield return new WaitForSeconds(0.3f);
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(1f, fade, Color.black);
            for (float t = 0; t < fade + 0.3f; t += Time.deltaTime)
            {
                float k = t / (fade + 0.3f);
                if (stars != null) stars.SetVisible(1f - k);
                heart.volume = Mathf.Lerp(0f, 0.5f, k);
                fire.volume = Mathf.Lerp(0.09f, 0f, k);
                wind.volume = Mathf.Lerp(0.14f, 0f, k);
                yield return null;
            }
            SceneManager.LoadScene(woodsScene);
        }
    }
}
