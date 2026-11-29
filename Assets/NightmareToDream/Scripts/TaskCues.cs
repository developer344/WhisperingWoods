using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Physical instructions in the world, so the woods show what to do instead of a text telling you
    /// (like the bush that rustles when you come near). Each cue only plays during its task:
    ///
    ///   Glowflies      they flutter toward a dark wand tip held near them (Firefly)
    ///   Place a rune   a thin golden thread runs from the wand tip to the empty slot, and the
    ///                  controller ticks faster as the tip gets close
    ///   Hide           when the hooves come, the nearest bush glows with soft moonlight: in here
    ///                  (it doesn't shake, so nobody expects a creature to jump out of it)
    ///   Call it        two pale eyes watch from the fog, and Pip whistles, wing at its beak
    ///   Call friends   the bushes where the animals hide rustle and squeak; Pip whistles
    ///   Lift the tree  the fallen tree shimmers; aim the wand at it and the wand hums in a
    ///                  shaking rhythm (also in the nightmare, when Pip asks you to try it)
    ///   Spring         a ring of frost glows on the bank where to crouch, and fills as you keep still
    ///   Dance          glowing steps light up around the music box, in time with the waltz
    /// Added by WoodsFlow.
    /// </summary>
    public class TaskCues : MonoBehaviour
    {
        WoodsFlow flow;
        LineRenderer thread;
        Material threadMat;
        Transform eyes, ring;
        Renderer ringRenderer;
        Renderer[] eyeRenderers, steps;
        Renderer treeRenderer, ringFill;
        float rustleTimer, pipTimer = 6f, tickTimer, moteTimer, aimTimer, blinkTimer;
        bool aimed, treeTinted;
        static readonly Color Gold = new Color(1f, 0.82f, 0.4f), Frost = new Color(0.6f, 0.85f, 1f);

        void Start()
        {
            flow = GetComponent<WoodsFlow>();

            // The golden thread to the shrine slot.
            var go = new GameObject("Rune Thread");
            go.transform.SetParent(transform, false);
            thread = go.AddComponent<LineRenderer>();
            thread.positionCount = 12;
            thread.widthMultiplier = 0.005f;
            thread.useWorldSpace = true;
            threadMat = Mat.New(Mat.Glow, Gold, 2.5f);
            thread.sharedMaterial = threadMat;
            thread.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            thread.enabled = false;

            // Two pale eyes in the fog.
            eyes = new GameObject("Watching Eyes").transform;
            eyes.SetParent(transform, false);
            var sphere = MeshFactory.Sphere(1).ToMesh("Cue Sphere");
            eyeRenderers = new Renderer[2];
            for (int i = 0; i < 2; i++)
            {
                var e = Shape("Eye", eyes, sphere, new Vector3(i == 0 ? -0.09f : 0.09f, 0, 0), new Vector3(0.06f, 0.035f, 0.04f));
                eyeRenderers[i] = e;
                Mat.Tint(e, new Color(0.85f, 0.9f, 1f), new Color(0.75f, 0.85f, 1f) * 2f);
            }
            eyes.gameObject.SetActive(false);

            // The stillness circle on the river bank ("the glowing white circle" in the hints).
            var lake = FrozenLake.Instance;
            if (lake != null && lake.meditateSpot != null)
            {
                ring = new GameObject("Stillness Ring").transform;
                ring.position = lake.meditateSpot.position + Vector3.up * 0.04f;
                // A clear white circle on the ground (thick enough to read from across the bank), and a
                // disc inside it that grows from the centre as you keep still.
                ringRenderer = Shape("Ring", ring, MeshFactory.Torus(0.85f, 0.07f, 48, 8).ToMesh("Cue Ring"), Vector3.zero, new Vector3(1f, 0.4f, 1f));
                ringFill = Shape("Fill", ring, MeshFactory.Cylinder(32).ToMesh("Cue Disc"), Vector3.zero, new Vector3(0f, 0.004f, 0f));
                ring.gameObject.SetActive(false);
            }

            // Dance steps around the music box.
            if (flow != null && flow.clearingCentre != null)
            {
                var disc = MeshFactory.Cylinder(16).ToMesh("Cue Step");
                steps = new Renderer[10];
                for (int i = 0; i < steps.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / steps.Length;
                    Vector3 p = flow.clearingCentre.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.6f;
                    p.y = GroundProbe.Height(p) + 0.02f;
                    var st = Shape("Dance Step", transform, disc, Vector3.zero, new Vector3(0.22f, 0.01f, 0.32f));
                    st.transform.position = p;
                    st.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)));
                    st.gameObject.SetActive(false);
                    steps[i] = st;
                }
            }

            if (flow != null && flow.fallenTree != null) treeRenderer = flow.fallenTree.GetComponentInChildren<Renderer>();
        }

        static Renderer Shape(string name, Transform parent, Mesh mesh, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat.Get(Mat.Glow);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (flow == null || rig == null) return;
            var step = flow.Current;
            float dt = Time.deltaTime;

            bool placing = step == WoodsFlow.Step.PlaceLight || step == WoodsFlow.Step.PlaceStillness || step == WoodsFlow.Step.PlaceCourage;
            Thread(placing, rig, dt);

            bool hunted = step == WoodsFlow.Step.Hide && Stalker.Instance != null && Stalker.Instance.active && !HideController.IsHidden;
            // The dream trials are open together, so each place keeps its own cue until its trial is done;
            // Pip only demonstrates the whistle while the friends are the trial in focus.
            bool callFriends = flow.FriendsOpen;
            if (hunted || callFriends) RustleBushes(rig, dt, callFriends);

            bool callIt = step == WoodsFlow.Step.FaceFear && !flow.ShadowCalled && flow.CourageRevealed;
            Eyes(callIt, rig, dt);
            if ((callIt || (callFriends && step == WoodsFlow.Step.CallFriends)) && Pip.Instance != null)
            {
                pipTimer -= dt;
                if (pipTimer <= 0f) { pipTimer = 14f; Pip.Instance.DemonstrateWhistle(); }
            }

            Tree(flow.TreeOpen || flow.TryingTree, rig, dt);
            Ring(flow.LakeOpen);
            Steps(flow.DanceOpen, rig);
        }

        // ---------------------------------------------------------------- the cues

        void Thread(bool on, PlayerRig rig, float dt)
        {
            var shrine = Shrine.Instance;
            var wand = Wand.Instance;
            Vector3 slot = Vector3.zero;
            bool show = on && shrine != null && wand != null && !shrine.IsAwake && shrine.NextSlot(out slot)
                        && Vector3.Distance(wand.tip.position, slot) < 12f;
            thread.enabled = show;
            if (!show) return;
            Vector3 a = wand.tip.position;
            float dist = Vector3.Distance(a, slot);
            for (int i = 0; i < thread.positionCount; i++)
            {
                float k = i / (thread.positionCount - 1f);
                Vector3 p = Vector3.Lerp(a, slot, k);
                float sag = Mathf.Sin(k * Mathf.PI) * Mathf.Min(0.25f, dist * 0.04f);
                p += Vector3.down * sag + Vector3.up * Mathf.Sin(k * 9f - Time.time * 3f) * 0.01f * Mathf.Sin(k * Mathf.PI);
                thread.SetPosition(i, p);
            }
            // Closer: the controller ticks faster, like a heartbeat finding its place.
            if (dist < 2f)
            {
                tickTimer -= dt;
                if (tickTimer <= 0f) { tickTimer = Mathf.Lerp(0.08f, 0.5f, dist / 2f); PlayerRig.Haptic(1, 0.15f, 0.02f); }
            }
        }

        void RustleBushes(PlayerRig rig, float dt, bool friends)
        {
            rustleTimer -= dt;
            if (rustleTimer > 0f) return;
            rustleTimer = friends ? 4f : 1f;
            HidingSpot best = null;
            float bestD = 14f;
            foreach (var s in HidingSpot.All)
            {
                if (s == null || !s.IsBush) continue;
                float d = Vector3.Distance(s.transform.position, rig.Head.position);
                if (friends && !HasAnimal(s)) continue;
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best == null) return;
            // The nightmare's hiding place glows; only the dream's bushes (with friends inside) rustle.
            if (friends) best.Rustle(); else best.Beckon(1.6f);
            if (friends)
                foreach (var c in Creature.All)
                    if (!c.Revealed && Vector3.Distance(c.transform.position, best.transform.position) < 2.5f)
                    { Fx.PlayAt(c.Call, best.transform.position + Vector3.up * 0.5f, 0.5f, 1f, 1.1f); break; }
        }

        static bool HasAnimal(HidingSpot s)
        {
            foreach (var c in Creature.All) if (!c.Revealed && Vector3.Distance(c.transform.position, s.transform.position) < 2.5f) return true;
            return false;
        }

        void Eyes(bool on, PlayerRig rig, float dt)
        {
            eyes.gameObject.SetActive(on);
            if (!on) return;
            // Where the hooves are, low in the fog, looking at you.
            Vector3 head = rig.Head.position;
            Vector3 from = Stalker.Instance != null ? Stalker.Instance.HoovesPosition : head + Vector3.forward * 10f;
            Vector3 dir = from - head; dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            Vector3 p = head + dir.normalized * 10f;
            p.y = GroundProbe.Height(p) + 1.4f;
            eyes.position = Vector3.Lerp(eyes.position, p, dt * 0.5f);
            eyes.rotation = Quaternion.LookRotation(head - eyes.position);
            blinkTimer -= dt;
            bool closed = blinkTimer < 0.12f;
            if (blinkTimer <= 0f) blinkTimer = Random.Range(2.5f, 5f);
            foreach (var r in eyeRenderers) r.enabled = !closed;
        }

        void Tree(bool on, PlayerRig rig, float dt)
        {
            if (treeRenderer == null) return;
            var lev = flow.fallenTree.GetComponent<Levitatable>();
            on &= lev != null && !lev.IsFloating && !lev.Moved;
            if (!on)
            {
                if (treeTinted) { treeTinted = false; var th = treeRenderer.GetComponent<Themeable>(); if (th != null) th.Apply(); }
                return;
            }
            treeTinted = true;
            // Is the wand aimed at it?
            aimTimer -= dt;
            if (aimTimer <= 0f)
            {
                aimTimer = 0.15f;
                var wand = Wand.Instance;
                Transform from = wand != null && wand.IsHeld ? wand.tip : rig.RightHand;
                aimed = Physics.SphereCast(from.position, 0.4f, from.forward, out var hit, 18f, ~0, QueryTriggerInteraction.Ignore)
                        && hit.collider.GetComponentInParent<Levitatable>() == lev;
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (aimed ? 6f : 2f));
            var th2 = treeRenderer.GetComponent<Themeable>();
            Color baseC = th2 != null ? Color.Lerp(th2.nightmareColor, th2.dreamColor, th2.Blend) : Color.gray;
            Mat.Tint(treeRenderer, baseC, Frost * (aimed ? 0.35f + 0.35f * pulse : 0.08f + 0.12f * pulse));
            moteTimer -= dt;
            if (moteTimer <= 0f)
            {
                moteTimer = aimed ? 0.5f : 1.6f;
                Vector3 m = flow.fallenTree.position + flow.fallenTree.right * Random.Range(-4f, 4f) + Vector3.up * 0.5f;
                Fx.Burst(m, Frost, 6, 0.25f, 0.03f, 1.2f);
            }
            // Aimed: the wand hums in the shaking rhythm (three quick pulses).
            if (aimed)
            {
                tickTimer -= dt;
                if (tickTimer <= 0f) { tickTimer = 1.1f; StartCoroutine(ShakeRhythm()); }
            }
        }

        System.Collections.IEnumerator ShakeRhythm()
        {
            for (int i = 0; i < 3; i++)
            {
                PlayerRig.Haptic(1, 0.35f, 0.04f);
                yield return new WaitForSeconds(0.11f);
            }
        }

        void Ring(bool on)
        {
            if (ring == null) return;
            var lake = FrozenLake.Instance;
            on &= lake != null && !lake.IsSpring;
            ring.gameObject.SetActive(on);
            if (!on) return;
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / 4f);   // a slow breath, 4 s
            float fill = lake.Progress;
            ring.localScale = Vector3.one * (1f + 0.04f * breathe) * Mathf.Lerp(1f, 0.75f, fill);
            Mat.Tint(ringRenderer, Frost, Frost * (0.9f + 0.7f * breathe + 2.5f * fill));
            float d = 1.6f * fill;
            ringFill.transform.localScale = new Vector3(d, 0.004f, d);
            ringFill.enabled = fill > 0.01f;
            Mat.Tint(ringFill, Frost, Frost * (0.4f + 0.8f * fill));
        }

        void Steps(bool on, PlayerRig rig)
        {
            if (steps == null) return;
            bool show = on && flow.clearingCentre != null && Vector3.Distance(rig.Head.position, flow.clearingCentre.position) < 16f;
            float bar = MusicBox.BarPhase;
            float beat = bar >= 0f ? bar : Mathf.Repeat(Time.time / 2f, 1f);
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i].gameObject.activeSelf != show) steps[i].gameObject.SetActive(show);
                if (!show) continue;
                float k = Mathf.Repeat(beat * 3f - i / (float)steps.Length * 3f, 1f);
                float lit = Mathf.Pow(1f - k, 3f) * (rig.IsDancing ? 1.5f : 1f);
                Color c = Color.Lerp(new Color(1f, 0.7f, 0.85f), Gold, i % 2);
                Mat.Tint(steps[i], c * 0.6f, c * (0.3f + 2.2f * lit));
            }
        }
    }
}
