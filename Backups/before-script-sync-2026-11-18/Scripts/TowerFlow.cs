using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace NightmareToDream
{
    /// <summary>
    /// The tower room at the magic academy: the prologue and the epilogue.
    /// Night: Pip lands on the windowsill, the player takes the wand and lies down; the candles go out
    /// one by one and the stars fade. Morning (after the woods): sunrise, a glowfly in the jar, Pip.
    /// </summary>
    public class TowerFlow : MonoBehaviour
    {
        public Candle[] candles;
        public StarCeiling stars;
        public Light moon, sunrise;
        public Transform bed;
        public Transform windowSill, pipEntry;
        public XRGrabInteractable wand;
        public GameObject jarGlowfly;
        public Renderer window;
        public string woodsScene = "WhisperingWoods";
        public float bedDistance = 1.5f;

        bool Morning => WoodsFlow.HasWokenUp;
        bool wandTaken, bedPrompted, sleeping;
        AudioSource fire;

        void Start()
        {
            fire = Fx.Loop(gameObject, ProceduralAudio.Wind, 0.12f);
            if (wand != null) wand.selectEntered.AddListener(OnWandTaken);
            RenderSettings.fog = false;
            if (Morning) SetupMorning(); else SetupNight();
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(0f, 2.5f, Morning ? Color.white : Color.black);
            StartCoroutine(Morning ? MorningScene() : NightScene());
        }

        void OnDestroy()
        {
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
            yield return new WaitForSeconds(3f);
            if (Pip.Instance != null && windowSill != null)
            {
                Pip.Instance.FlyTo(windowSill, 3f);
                yield return new WaitForSeconds(3.2f);
            }
            Pip.Say("Tomorrow is your Wand Ceremony in the Whispering Woods! Every apprentice must reach the Moon Clearing and show their magic.", 7f);
            Pip.Say("Take your wand, then get some sleep!", 5f);
        }

        IEnumerator MorningScene()
        {
            yield return new WaitForSeconds(3f);
            Pip.Say("Good morning! Ready for the real one?", 6f);
            yield return new WaitForSeconds(7f);
            PromptUI.Show("THE END\n\nThe Whispering Woods", 10f);
        }

        void OnWandTaken(SelectEnterEventArgs args)
        {
            if (wandTaken || Morning) return;
            wandTaken = true;
            PromptUI.Show("Lie down on the bed, or stand beside it and pull the trigger.", 6f);
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null || Morning || sleeping || bed == null) return;
            Vector3 d = rig.Head.position - bed.position; d.y = 0;
            bool nearBed = d.magnitude < bedDistance;
            if (nearBed && !bedPrompted && wandTaken)
            {
                bedPrompted = true;
                PromptUI.Show("Lie down, or pull the trigger, to sleep.", 5f);
            }
            bool lyingDown = rig.HeadHeight < 0.75f;
            if (nearBed && (rig.TriggerPressedThisFrame || lyingDown)) StartCoroutine(Sleep());
        }

        IEnumerator Sleep()
        {
            sleeping = true;
            if (!wandTaken) PromptUI.Show("You take your wand with you.", 3f);
            var heart = Fx.Loop(gameObject, ProceduralAudio.Heartbeat, 0f);
            foreach (var c in candles)
            {
                if (c == null) continue;
                c.Extinguish(true);
                yield return new WaitForSeconds(0.55f);
            }
            if (ScreenFader.Instance != null) ScreenFader.Instance.FadeTo(1f, 4f, Color.black);
            for (float t = 0; t < 4.5f; t += Time.deltaTime)
            {
                float k = t / 4.5f;
                if (stars != null) stars.SetVisible(1f - k);
                heart.volume = Mathf.Lerp(0f, 0.5f, k);
                fire.volume = Mathf.Lerp(0.12f, 0f, k);
                yield return null;
            }
            SceneManager.LoadScene(woodsScene);
        }
    }
}
