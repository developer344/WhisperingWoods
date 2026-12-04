using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// Picking flowers with either hand, our own way rather than with XR grab: press grip with a hand near
    /// a flower's stem or blossom and the hand takes it, held just where you grabbed it; let go of grip and
    /// it drops. It works the same for both hands, also while the right hand holds the wand (an XR grab
    /// can hold only one thing per hand, which made the right hand unreliable). Added by PlayerRig.
    /// </summary>
    public class FlowerPicker : MonoBehaviour
    {
        [Tooltip("How close (metres) the hand must be to a flower's stem or blossom to pick it.")]
        public float reach = 0.13f;

        readonly PickFlower[] held = new PickFlower[2];
        readonly bool[] gripWas = new bool[2];

        void Update()
        {
            var rig = PlayerRig.Instance;
            if (rig == null) return;
            for (int i = 0; i < 2; i++)
            {
                Transform hand = i == 0 ? rig.LeftHand : rig.RightHand;
                if (hand == null) continue;
                bool grip = rig.GripHeld(hand);
                // The music box may have taken it out of the hand.
                if (held[i] != null && held[i].HeldBy != hand) held[i] = null;

                if (grip && !gripWas[i] && held[i] == null)
                {
                    var f = Nearest(hand.position);
                    if (f == null)
                    {
                        // The nightmare self reaching for a bud: it can't be taken, and the bud shows it.
                        var bud = NearestBud(hand.position);
                        if (bud != null) bud.Refuse(i == 0 ? -1 : 1);
                    }
                    else
                    {
                        f.Take(hand);
                        held[i] = f;
                        PlayerRig.Haptic(i == 0 ? -1 : 1, 0.25f, 0.05f);
                        var flowerFile = ProceduralAudio.File("Flower");   // Xime's sound, if present
                        Fx.PlayAt(flowerFile != null ? flowerFile : ProceduralAudio.Pop, hand.position, flowerFile != null ? 0.4f : 0.25f, 1f, flowerFile != null ? 1f : 1.6f);
                    }
                }
                else if (!grip && gripWas[i] && held[i] != null)
                {
                    held[i].LetGo();
                    held[i] = null;
                }
                gripWas[i] = grip;
            }
        }

        PickFlower NearestBud(Vector3 p)
        {
            PickFlower best = null;
            float bestD = reach;
            foreach (var f in PickFlower.All)
            {
                if (f == null || f.CanPick || f.InBox || f.Held) continue;
                float d = f.DistanceTo(p);
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        PickFlower Nearest(Vector3 p)
        {
            PickFlower best = null;
            float bestD = reach;
            foreach (var f in PickFlower.All)
            {
                if (f == null || !f.CanPick) continue;
                float d = f.DistanceTo(p);
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }
    }
}
