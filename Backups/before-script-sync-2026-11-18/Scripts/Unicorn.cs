using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// The unicorn. The same creature, met by two different selves:
    /// VS1 (scene 7): a tall shadow with two pale eyes. Called, it rushes in, stops, lowers its head
    ///      and steps back into the trees.
    /// VS2 (scenes 11-12): white, with a glowing horn. It dances when you dance in the Moon Clearing,
    ///      then touches your wand with its horn: the Wand Ceremony.
    /// </summary>
    public class Unicorn : MonoBehaviour
    {
        public static Unicorn Instance { get; private set; }

        public Transform headPivot;
        public Transform hornTip;
        public Transform[] legs;
        public Renderer[] coat, mane, eyes;
        public Renderer horn;
        public Light hornLight;
        public Transform clearingSpot;

        public bool InClearing { get; private set; }
        public bool Dancing { get; private set; }

        Renderer[] all;
        Quaternion[] legRest;
        Quaternion headRest;
        float gait, phase;
        bool busy;

        void Awake() => Instance = this;

        void Start()
        {
            all = GetComponentsInChildren<Renderer>();
            legRest = new Quaternion[legs.Length];
            for (int i = 0; i < legs.Length; i++) legRest[i] = legs[i].localRotation;
            headRest = headPivot != null ? headPivot.localRotation : Quaternion.identity;
            Show(false);
        }

        void Show(bool on)
        {
            foreach (var r in all) if (r != null) r.enabled = on;
            if (hornLight != null) hornLight.enabled = on && WorldState.Current == World.Dream;
        }

        void ShadowLook()
        {
            foreach (var r in coat) Mat.Tint(r, new Color(0.012f, 0.012f, 0.018f), Color.black);
            foreach (var r in mane) Mat.Tint(r, new Color(0.01f, 0.01f, 0.012f), Color.black);
            foreach (var r in eyes) Mat.Tint(r, new Color(0.8f, 0.85f, 1f), new Color(0.75f, 0.8f, 1f) * 2.5f);
            if (horn != null) horn.enabled = false;
        }

        void DreamLook()
        {
            foreach (var r in coat) Mat.Tint(r, new Color(0.95f, 0.95f, 1f), new Color(0.6f, 0.7f, 0.9f) * 0.12f);
            for (int i = 0; i < mane.Length; i++)
            {
                var c = Color.HSVToRGB(0.5f + 0.4f * i / Mathf.Max(1, mane.Length - 1), 0.35f, 1f);
                Mat.Tint(mane[i], c, c * 0.35f);
            }
            foreach (var r in eyes) Mat.Tint(r, new Color(0.08f, 0.1f, 0.25f), new Color(0.2f, 0.3f, 0.8f) * 0.3f);
            if (horn != null) Mat.Tint(horn, new Color(1f, 0.9f, 0.6f), new Color(1f, 0.85f, 0.5f) * 1.6f);
        }

        // ------------------------------------------------------------------ VS1: the shadow

        public void AppearAsShadow()
        {
            if (!busy) StartCoroutine(ShadowRoutine());
        }

        IEnumerator ShadowRoutine()
        {
            busy = true;
            var rig = PlayerRig.Instance;
            Vector3 fwd = rig.Head.forward; fwd.y = 0; fwd.Normalize();
            Vector3 player = rig.Head.position; player.y = 0;
            Vector3 stop = player + fwd * 1.9f;
            Vector3 start = player + fwd * 7f;
            transform.position = Ground(start);
            transform.rotation = Quaternion.LookRotation(-fwd);
            Show(true);
            ShadowLook();
            yield return Walk(stop, 5f);
            Fx.PlayAt(ProceduralAudio.Snort, headPivot.position, 0.9f, 1f, 0.75f);
            yield return Bow(32f, 1.4f);
            yield return new WaitForSeconds(1.2f);
            yield return Bow(0f, 1f);
            transform.rotation = Quaternion.LookRotation(fwd);
            yield return Walk(player + fwd * 9f + Vector3.Cross(Vector3.up, fwd) * 3f, 1.6f);
            Show(false);
            busy = false;
            if (WoodsFlow.Instance != null) WoodsFlow.Instance.OnShadowGone();
        }

        // ------------------------------------------------------------------ VS2: the dance and the ceremony

        public void EnterClearing()
        {
            if (InClearing || clearingSpot == null) return;
            InClearing = true;
            transform.position = Ground(clearingSpot.position);
            DreamLook();
            Show(true);
            Fx.Burst(transform.position + Vector3.up * 1.5f, new Color(1f, 0.95f, 0.85f), 80, 1.5f, 0.05f);
        }

        void Update()
        {
            if (!InClearing || busy) return;
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            Vector3 player = rig.Head.position; player.y = 0;
            Dancing = rig.IsDancing && Vector3.Distance(player, new Vector3(transform.position.x, 0, transform.position.z)) < 14f;
            if (Dancing)
            {
                // Prance in a circle around the player.
                phase += Time.deltaTime * 0.5f;
                Vector3 target = player + new Vector3(Mathf.Cos(phase), 0, Mathf.Sin(phase)) * 2.8f;
                Vector3 to = target - transform.position; to.y = 0;
                transform.position = Ground(transform.position + Vector3.ClampMagnitude(to, Time.deltaTime * 2.5f));
                Vector3 tangent = new Vector3(-Mathf.Sin(phase), 0, Mathf.Cos(phase));
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(tangent), Time.deltaTime * 4f);
                transform.position += Vector3.up * Mathf.Abs(Mathf.Sin(Time.time * 4f)) * 0.12f;
                AnimateLegs(1.6f);
            }
            else
            {
                Vector3 look = player - transform.position; look.y = 0;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 2f);
                AnimateLegs(0f);
            }
            if (hornLight != null) hornLight.intensity = 1.2f + 0.4f * Mathf.Sin(Time.time * 2f);
        }

        /// <summary>Scene 12: walk to the player and touch the wand with the horn.</summary>
        public IEnumerator Ceremony()
        {
            busy = true;
            var rig = PlayerRig.Instance;
            var wand = Wand.Instance;
            Vector3 player = rig.Head.position; player.y = 0;
            Vector3 toUnicorn = transform.position - player; toUnicorn.y = 0;
            Vector3 dir = toUnicorn.sqrMagnitude > 0.01f ? toUnicorn.normalized : rig.Head.forward;
            yield return Walk(player + dir * 2.2f, 3f);
            transform.rotation = Quaternion.LookRotation(-dir);

            // Find the bow that brings the horn tip to the wand tip's height, then step in to meet it.
            Vector3 tipPos = wand != null ? wand.tip.position : rig.Head.position - Vector3.up * 0.4f + rig.Head.forward * 0.4f;
            float bestAngle = 0f, bestErr = float.MaxValue;
            for (float a = 0f; a <= 60f; a += 1f)
            {
                headPivot.localRotation = headRest * Quaternion.Euler(a, 0, 0);
                float err = Mathf.Abs(hornTip.position.y - tipPos.y);
                if (err < bestErr) { bestErr = err; bestAngle = a; }
            }
            headPivot.localRotation = headRest;
            yield return Bow(bestAngle, 1.6f);
            Vector3 offset = tipPos - hornTip.position; offset.y = 0;
            Vector3 from = transform.position;
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                // Follow the wand if the player moves it.
                if (wand != null) { tipPos = wand.tip.position; offset = tipPos - hornTip.position; offset.y = 0; }
                transform.position += offset * Mathf.Min(1f, Time.deltaTime * 3f);
                AnimateLegs(0.4f);
                yield return null;
            }
            Fx.Burst(hornTip.position, new Color(1f, 0.95f, 0.8f), 120, 2f, 0.05f, 2f);
            PlayerRig.Haptic(1, 0.7f, 0.4f);
            yield return new WaitForSeconds(0.8f);
            yield return Bow(0f, 1.2f);
            busy = false;
        }

        // ------------------------------------------------------------------ motion helpers

        IEnumerator Walk(Vector3 target, float speed)
        {
            target = Ground(target);
            while (true)
            {
                Vector3 to = target - transform.position; to.y = 0;
                if (to.magnitude < 0.05f) break;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 6f);
                transform.position = Ground(transform.position + to.normalized * Mathf.Min(speed * Time.deltaTime, to.magnitude));
                AnimateLegs(speed / 2f);
                yield return null;
            }
            AnimateLegs(0f);
        }

        IEnumerator Bow(float angle, float seconds)
        {
            Quaternion from = headPivot.localRotation, to = headRest * Quaternion.Euler(angle, 0, 0);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                headPivot.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0, 1, t / seconds));
                yield return null;
            }
            headPivot.localRotation = to;
        }

        void AnimateLegs(float speed)
        {
            if (speed > 0f) gait += Time.deltaTime * 6f * Mathf.Max(0.6f, speed);
            float swing = speed > 0f ? Mathf.Sin(gait) * 24f : 0f;
            for (int i = 0; i < legs.Length; i++)
            {
                float s = (i == 0 || i == 3) ? swing : -swing;
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, legRest[i] * Quaternion.Euler(s, 0, 0), Time.deltaTime * 12f);
            }
        }

        static Vector3 Ground(Vector3 p) => new Vector3(p.x, GroundProbe.Height(p), p.z);
    }
}
