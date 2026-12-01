using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NightmareToDream
{
    /// <summary>
    /// A hidden audio check for the headset, to find out why there is no sound without a cable or log.
    /// Click BOTH thumbsticks at once (F10 in the editor) to show or hide it. While it is open:
    ///   trigger  plays a loud test tone (a plain generated sine, nothing else involved)
    ///   grip     restarts Unity's audio system and restores every generated sound
    /// It shows whether the audio clock is running, the output, the listener, how many sounds play,
    /// the microphone, and how often the audio output changed. Everything is also written to the log
    /// ("[NTD] Audio check"), so a headset log shows it too. Not part of the story: a developer tool.
    /// </summary>
    public class AudioCheck : MonoBehaviour
    {
        InputAction leftClick, rightClick;
        TextMeshPro text;
        Transform panel;
        bool open;
        double lastDsp;
        float refresh, logTimer;
        AudioClip tone;

        void Awake()
        {
            leftClick = new InputAction("ntd-audio-left", InputActionType.Button, "<XRController>{LeftHand}/{Primary2DAxisClick}");
            rightClick = new InputAction("ntd-audio-right", InputActionType.Button, "<XRController>{RightHand}/{Primary2DAxisClick}");
            leftClick.Enable();
            rightClick.Enable();
        }

        void Start()
        {
            // One line in the log at the start of every scene, with or without the panel.
            Debug.Log("[NTD] Audio check at start: " + Status(false).Replace("\n", " | "));
        }

        void OnDestroy()
        {
            leftClick?.Dispose();
            rightClick?.Dispose();
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            bool both = (leftClick.IsPressed() && rightClick.IsPressed() && (leftClick.WasPressedThisFrame() || rightClick.WasPressedThisFrame()))
                        || PlayerRig.DebugKey(Key.F10);
            if (both) Toggle(rig);
            if (!open || rig == null) return;

            if (rig.TriggerPressedThisFrame) PlayTone();
            if (GripPressed(rig)) ResetAudio();

            refresh -= Time.unscaledDeltaTime;
            if (refresh <= 0f) { refresh = 0.5f; text.text = Status(true); }
            logTimer -= Time.unscaledDeltaTime;
            if (logTimer <= 0f) { logTimer = 5f; Debug.Log("[NTD] Audio check: " + Status(false).Replace("\n", " | ")); }
        }

        bool gripWas;
        bool GripPressed(PlayerRig rig)
        {
            bool g = rig.AnyGripHeld;
            bool pressed = g && !gripWas;
            gripWas = g;
            return pressed;
        }

        void Toggle(PlayerRig rig)
        {
            open = !open;
            if (open && panel == null && rig != null)
            {
                panel = new GameObject("Audio Check").transform;
                panel.SetParent(rig.Head, false);
                panel.localPosition = new Vector3(0f, -0.05f, 0.9f);
                text = TextStyle.Create("Audio Check Text", panel, Vector3.zero, 0.028f, 0.9f, TextAlignmentOptions.TopLeft, Color.white, TextStyle.BodyFont, 4998, true);
                text.rectTransform.sizeDelta = new Vector2(0.9f, 0.7f);
            }
            if (panel != null) panel.gameObject.SetActive(open);
            if (open) { refresh = 0f; PlayTone(); }
            Debug.Log("[NTD] Audio check " + (open ? "opened: " : "closed: ") + Status(false).Replace("\n", " | "));
        }

        void PlayTone()
        {
            if (tone == null)
            {
                const int rate = 22050;
                var data = new float[rate / 2];
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)rate;
                    data[i] = Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.8f * Mathf.Clamp01(t * 50f) * Mathf.Clamp01((0.5f - t) * 20f);
                }
                tone = AudioClip.Create("Audio Check Tone", data.Length, 1, rate, false);
                tone.SetData(data, 0);
            }
            var go = new GameObject("Audio Check Tone");
            var rig = PlayerRig.Instance;
            go.transform.position = rig != null ? rig.Head.position : Vector3.zero;
            var s = go.AddComponent<AudioSource>();
            s.clip = tone;
            s.spatialBlend = 0f;
            s.volume = 1f;
            s.bypassEffects = true;
            s.bypassListenerEffects = true;
            s.Play();
            Destroy(go, 1f);
            Debug.Log($"[NTD] Audio check: test tone, playing = {s.isPlaying}");
        }

        void ResetAudio()
        {
            var config = AudioSettings.GetConfiguration();
            bool ok = AudioSettings.Reset(config);
            ProceduralAudio.RecoverNow();
            Debug.Log($"[NTD] Audio check: audio system reset ({(ok ? "ok" : "failed")}).");
            PlayTone();
        }

        string Status(bool rich)
        {
            var sb = new StringBuilder();
            string B(string s) => rich ? "<b>" + s + "</b>" : s;
            double dsp = AudioSettings.dspTime;
            bool clock = dsp > lastDsp;
            lastDsp = dsp;
            var cfg = AudioSettings.GetConfiguration();
            sb.Append(B("AUDIO CHECK")).Append(rich ? "  <size=70%>(trigger: test tone · grip: restart audio · both sticks: close)</size>\n" : "\n");
            sb.Append("Audio clock: ").Append(clock ? "running" : B("STOPPED")).Append($" ({dsp:0.0} s)\n");
            sb.Append($"Output: {AudioSettings.outputSampleRate} Hz, {cfg.speakerMode}, buffer {cfg.dspBufferSize}, driver {AudioSettings.driverCapabilities}\n");
            sb.Append($"Spatializer: {AudioSettings.GetSpatializerPluginName()}\n");

            var listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Include);
            int on = 0;
            foreach (var l in listeners) if (l.isActiveAndEnabled) on++;
            sb.Append($"Listeners: {on} on of {listeners.Length} · volume {AudioListener.volume:0.00} · paused {AudioListener.pause}\n");

            var sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude);
            int playing = 0, noClip = 0, silent = 0;
            foreach (var s in sources)
            {
                if (s.clip == null) noClip++;
                if (s.isPlaying) { playing++; if (s.volume < 0.01f) silent++; }
            }
            sb.Append($"Sounds: {sources.Length} sources, {playing} playing ({silent} at zero volume), {noClip} without a clip\n");

            var rig = PlayerRig.Instance;
            sb.Append($"Microphone: {Microphone.devices.Length} device(s), {(rig != null && rig.MicActive ? "recording" : "off")}, level {(rig != null ? rig.MicLevel : 0f):0.000}\n");
            sb.Append($"Audio output changes this run: {ProceduralAudio.ConfigChanges}");
            if (ProceduralAudio.ConfigChanges > 0) sb.Append($" (last {Time.realtimeSinceStartup - ProceduralAudio.LastConfigChange:0} s ago)");
            return sb.ToString();
        }
    }
}
