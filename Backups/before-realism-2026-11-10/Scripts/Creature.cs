using System.Collections.Generic;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// A small forest animal. Haunted in the nightmare (dark, red eyes, stares at you
    /// when you call), friendly in the dream (comes to you when you call).
    /// Colours come from the Themeable components on its parts.
    /// </summary>
    public class Creature : MonoBehaviour
    {
        public static readonly List<Creature> All = new List<Creature>();

        public float wanderRadius = 5f;
        public float speed = 0.9f;

        Vector3 home, target;
        float wait, stare, visit, hopPhase;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            home = transform.position;
            hopPhase = Random.value * 10f;
            PickTarget();
        }

        void PickTarget()
        {
            var r = Random.insideUnitCircle * wanderRadius;
            target = home + new Vector3(r.x, 0, r.y);
            wait = Random.Range(1f, 4f);
        }

        /// <summary>The player whistled with the call sign.</summary>
        public void OnCalled()
        {
            if (WorldState.Current == World.Dream) visit = 10f;
            else stare = 5f;
        }

        void Update()
        {
            var rig = PlayerRig.Instance;
            stare -= Time.deltaTime;
            visit -= Time.deltaTime;
            Vector3 goal = target;
            float spd = speed;

            if (rig != null && visit > 0f)
            {
                Vector3 fwd = rig.Head.forward; fwd.y = 0; fwd.Normalize();
                goal = rig.Head.position + fwd * 1.1f;
                spd = speed * 2.5f;
            }

            Vector3 pos = transform.position;
            Vector3 to = goal - pos; to.y = 0;
            bool moving = false;
            if (rig != null && stare > 0f)
            {
                Vector3 look = rig.Head.position - pos; look.y = 0;
                if (look.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 4f);
            }
            else if (to.magnitude > 0.2f)
            {
                if (visit > 0f || (wait -= Time.deltaTime) <= 0f)
                {
                    moving = true;
                    pos += to.normalized * Mathf.Min(spd * Time.deltaTime, to.magnitude);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 6f);
                }
            }
            else if (visit <= 0f)
            {
                PickTarget();
            }

            pos.y = moving ? Mathf.Abs(Mathf.Sin(Time.time * 9f + hopPhase)) * 0.12f : Mathf.MoveTowards(pos.y, 0f, Time.deltaTime);
            transform.position = pos;
        }
    }
}
