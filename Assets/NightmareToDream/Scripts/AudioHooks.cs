using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace NightmareToDream
{
    /// <summary>
    /// Sounds for the XR rig's own actions: grab, release and teleport. Each plays only if its file
    /// exists in Resources/Audio (Grab, Release, Teleport), so nothing changes until the files are added.
    /// Hooks itself up on every scene load: no scene changes needed.
    /// </summary>
    public static class AudioHooks
    {
        static readonly HashSet<Object> hooked = new HashSet<Object>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded += (scene, mode) => Hook();
            Hook();
        }

        static void Hook()
        {
            var grab = ProceduralAudio.Pick("Grab", null);   // Grab or Grab_1..8
            var release = ProceduralAudio.File("Release");
            if (grab != null || release != null)
                foreach (var i in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include))
                {
                    if (i == null || !hooked.Add(i)) continue;
                    if (grab != null) i.selectEntered.AddListener(_ => Fx.Play2D(ProceduralAudio.Pick("Grab", grab), 0.5f));
                    if (release != null) i.selectExited.AddListener(_ => Fx.Play2D(release, 0.4f));
                }

            var teleport = ProceduralAudio.File("Teleport");
            if (teleport != null)
                foreach (var t in Object.FindObjectsByType<TeleportationProvider>(FindObjectsInactive.Include))
                {
                    if (t == null || !hooked.Add(t)) continue;
                    t.locomotionEnded += _ => Fx.Play2D(teleport, 0.5f);
                }
        }
    }
}
