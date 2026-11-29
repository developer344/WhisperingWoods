using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>
    /// Act 1 and the ending. At night: read the note, go to bed, turn off the lamp, sleep.
    /// After waking from the dream: morning light, the alarm, and a firefly jar on the table.
    /// </summary>
    public class BedroomFlow : MonoBehaviour
    {
        public Light lamp;
        public Light sun;
        public TextMesh clock;
        public Transform bed;
        public XRGrabInteractable note;
        public GameObject fireflyJar;
        public Renderer window;
        public string forestScene = "Forest";
        public float bedDistance = 1.4f;

        bool noteRead, nearBedPrompted, sleeping;
        AudioSource tick, alarm;
        bool Morning => GameFlow.HasWokenUp;

        void Start()
        {
            tick = Fx.Loop(gameObject, ProceduralAudio.Tick, 0.25f);
            if (note != null) note.selectEntered.AddListener(OnNoteGrabbed);
            if (Morning) SetupMorning(); else SetupNight();
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(0f, 2f, Morning ? Color.white : Color.black);
            StartCoroutine(Morning ? MorningPrompts() : NightPrompts());
        }

        void OnDestroy()
        {
            if (note != null) note.selectEntered.RemoveListener(OnNoteGrabbed);
        }

        void SetupNight()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.12f, 0.18f);
            RenderSettings.fog = false;
            if (lamp != null) lamp.enabled = true;
            if (sun != null) sun.enabled = false;
            if (clock != null) clock.text = "23:56";
            if (fireflyJar != null) fireflyJar.SetActive(false);
            Mat.Tint(window, new Color(0.03f, 0.04f, 0.12f), new Color(0.02f, 0.03f, 0.1f));
            SetSky(new Color(0.01f, 0.01f, 0.04f));
        }

        void SetupMorning()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.65f, 0.62f, 0.55f);
            RenderSettings.fog = false;
            if (lamp != null) lamp.enabled = false;
            if (sun != null) sun.enabled = true;
            if (clock != null) clock.text = "07:30";
            if (fireflyJar != null) fireflyJar.SetActive(true);
            Mat.Tint(window, new Color(0.8f, 0.92f, 1f), new Color(0.9f, 0.95f, 1f) * 1.5f);
            SetSky(new Color(0.6f, 0.8f, 1f));
            alarm = Fx.Loop(gameObject, ProceduralAudio.Alarm, 0.5f);
        }

        static void SetSky(Color c)
        {
            var rig = PlayerRig.Instance;
            var cam = rig != null ? rig.Head.GetComponent<Camera>() : Camera.main;
            if (cam == null) return;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = c;
        }

        IEnumerator NightPrompts()
        {
            yield return new WaitForSeconds(2f);
            PromptUI.Show("It's almost midnight.", 3f);
            PromptUI.Show("Tomorrow is the class trip to the woods. Read the note on your desk.", 6f);
        }

        IEnumerator MorningPrompts()
        {
            yield return new WaitForSeconds(2f);
            PromptUI.Show("Good morning! Time for your trip to the woods.", 5f);
            PromptUI.Show("Press the trigger to stop the alarm.", 4f);
        }

        void OnNoteGrabbed(SelectEnterEventArgs args)
        {
            if (noteRead || Morning) return;
            noteRead = true;
            PromptUI.Show("\"Field trip tomorrow! Meet at 8:00. Bring water!\"", 5f, true);
            PromptUI.Show("You should get some sleep. Go to your bed.", 5f);
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;

            if (Morning)
            {
                if (alarm != null && alarm.isPlaying && rig.TriggerPressedThisFrame)
                {
                    alarm.Stop();
                    PromptUI.Show("Thank you for playing Nightmare to Dream.", 6f, true);
                }
                return;
            }

            if (sleeping || bed == null) return;
            Vector3 d = rig.Head.position - bed.position; d.y = 0;
            bool nearBed = d.magnitude < bedDistance;
            if (nearBed && !nearBedPrompted)
            {
                nearBedPrompted = true;
                PromptUI.Show("Lie down, or press the trigger, to turn off the lamp and sleep.", 6f, true);
            }
            bool lyingDown = rig.HeadHeight < 0.75f;
            if (nearBed && (rig.TriggerPressedThisFrame || lyingDown)) StartCoroutine(Sleep());
        }

        IEnumerator Sleep()
        {
            sleeping = true;
            if (lamp != null) lamp.enabled = false;
            if (clock != null) clock.text = "00:00";
            var heart = Fx.Loop(gameObject, ProceduralAudio.Heartbeat, 0f);
            var wind = Fx.Loop(gameObject, ProceduralAudio.Wind, 0f);
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(1f, 4f, Color.black);
            for (float t = 0; t < 4.5f; t += Time.deltaTime)
            {
                float k = t / 4.5f;
                tick.pitch = Mathf.Lerp(1f, 0.4f, k);
                tick.volume = Mathf.Lerp(0.25f, 0f, k);
                heart.volume = Mathf.Lerp(0f, 0.5f, k);
                wind.volume = Mathf.Lerp(0f, 0.4f, k);
                yield return null;
            }
            SceneManager.LoadScene(forestScene);
        }
    }
}
