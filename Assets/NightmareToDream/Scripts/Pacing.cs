using System.Collections;
using UnityEngine;

namespace NightmareToDream
{
    /// <summary>
    /// How fast the story moves. Every story pause is multiplied by Scale, every message stays up at least
    /// long enough to read comfortably in a headset, and the next story beat waits until Pip has finished
    /// talking and the badge has flown to the wrist (Quiet).
    ///
    /// X ("next") always works: pressing it ends whatever the story is waiting on right now (a message,
    /// the gap after it, a pause between beats, a medallion), so one press always moves on to the next
    /// thing. A wait that starts just after a press (within NextWindow) is skipped too, so the gap and
    /// the breath after a skipped message don't swallow the press.
    /// </summary>
    public static class Pacing
    {
        /// <summary>1 = the original (fast) timing. Raise it for a slower, calmer experience.</summary>
        public static float Scale = 1.5f;

        /// <summary>Reading speed for the floating text, in characters per second (VR text reads slowly).</summary>
        public static float CharsPerSecond = 10f;

        /// <summary>Empty time between two messages, so they don't run into each other.</summary>
        public static float GapBetweenMessages = 0.7f;

        /// <summary>When X was last pressed (PromptUI records it every frame).</summary>
        public static float LastNext = -99f;
        const float NextWindow = 0.75f;
        /// <summary>X was pressed just now, or a moment ago.</summary>
        public static bool NextRecently => Time.time - LastNext < NextWindow;

        /// <summary>A story pause; X ends it.</summary>
        public static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds * Scale;
            while (Time.time < end)
            {
                if (NextRecently) yield break;
                yield return null;
            }
        }

        /// <summary>How long a message needs to stay up to be read.</summary>
        public static float ReadingSeconds(string text) => 3.5f + (text != null ? VisibleLength(text) : 0) / CharsPerSecond;

        /// <summary>Characters the player actually reads (rich-text tags like &lt;b&gt; don't count).</summary>
        static int VisibleLength(string text)
        {
            int n = 0;
            bool tag = false;
            foreach (char c in text)
            {
                if (c == '<') tag = true;
                else if (c == '>') tag = false;
                else if (!tag) n++;
            }
            return n;
        }

        public static bool Busy => PromptUI.Busy || Badges.Busy;

        /// <summary>Waits until no message or badge is showing, then a breath more.</summary>
        public static IEnumerator Quiet(float breath = 1f)
        {
            yield return null;
            while (Busy) yield return null;
            yield return Wait(breath);
        }
    }
}
