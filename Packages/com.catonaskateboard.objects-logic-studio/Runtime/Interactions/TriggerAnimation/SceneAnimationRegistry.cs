using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets Eject find active scene animations by their saved IDs.</summary>
    internal static class SceneAnimationRegistry
    {
        #region State

        private static readonly Dictionary<string, List<ObjectTriggerAnimation>> sources = new Dictionary<string, List<ObjectTriggerAnimation>>();

        #endregion
        #region Methods
        #region Membership

        /// <summary>Registers an enabled animation by its scene ID and warns about duplicates.</summary>
        /// <param name="animation">Enabled source with an saved scene identity.</param>
        internal static void Register(ObjectTriggerAnimation animation)
        {
            if (string.IsNullOrEmpty(animation.SceneIdentity))
                return;
            if (!sources.TryGetValue(animation.SceneIdentity, out List<ObjectTriggerAnimation> matches))
            {
                matches = new List<ObjectTriggerAnimation>(1);
                sources.Add(animation.SceneIdentity, matches);
            }
            if (!matches.Contains(animation))
                matches.Add(animation);
            if (matches.Count > 1)
                Debug.LogWarning("Several Trigger Animations share a scene connection. Select the intended scene animation again in Eject and save that scene.", animation);
        }

        /// <summary>Removes the animation when it is disabled or leaves the scene.</summary>
        /// <param name="animation">Source leaving its scene or being disabled.</param>
        internal static void Unregister(ObjectTriggerAnimation animation)
        {
            if (string.IsNullOrEmpty(animation.SceneIdentity) || !sources.TryGetValue(animation.SceneIdentity, out List<ObjectTriggerAnimation> matches))
                return;
            matches.Remove(animation);
            if (matches.Count == 0)
                sources.Remove(animation.SceneIdentity);
        }

        /// <summary>Clears the lookup at Play Mode entry, including when domain reload is off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            sources.Clear();
        }

        #endregion
        #region Resolution

        /// <summary>Finds an animation when exactly one active source matches the ID.</summary>
        /// <param name="identity">Scene animation ID saved by Eject.</param>
        /// <returns>The exact registered animation, or null while missing or ambiguous.</returns>
        internal static ObjectTriggerAnimation Resolve(string identity)
        {
            return !string.IsNullOrEmpty(identity) && sources.TryGetValue(identity, out List<ObjectTriggerAnimation> matches)
                && matches.Count == 1 && matches[0] != null && matches[0].isActiveAndEnabled ? matches[0] : null;
        }

        #endregion
        #endregion
    }
}
