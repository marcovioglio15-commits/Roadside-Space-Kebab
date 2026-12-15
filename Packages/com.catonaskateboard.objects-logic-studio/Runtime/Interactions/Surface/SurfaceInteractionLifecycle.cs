using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Reinitializes active surface effects when Play Mode starts.</summary>
    internal static class SurfaceInteractionLifecycle
    {
        #region Methods
        #region Initialization
        /// <summary>Resets active elastic, dirt and spray components, including when Editor reloads are disabled.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            // Scan once after the scene loads, then leave each effect to handle its own events.
            foreach (ObjectExtendedInteraction feature in Object.FindObjectsByType<ObjectExtendedInteraction>())
                if (feature.isActiveAndEnabled)
                    switch (feature)
                    {
                        case ObjectElasticDeformation elastic:
                            elastic.BeginSession();
                            break;
                        case ObjectDirtTrail dirt:
                            dirt.BeginSession();
                            break;
                        case ObjectSpraySauce spray:
                            spray.BeginSession();
                            break;
                    }
        }
        #endregion
        #endregion
    }
}
