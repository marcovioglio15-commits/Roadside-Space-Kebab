using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Registers the scene's black panel for Play and day fades.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MenuTransitionOverlay : MonoBehaviour
    {
        #region State

        private static readonly List<MenuTransitionOverlay> registered = new List<MenuTransitionOverlay>();
        private CanvasGroup group;

        #endregion

        #region Properties

        /// <summary>Fade panel registered by the active scene, or null until one is available.</summary>
        internal static CanvasGroup Current
        {
            get
            {
                Scene scene = SceneManager.GetActiveScene();
                foreach (MenuTransitionOverlay overlay in registered)
                    if (overlay != null && overlay.gameObject.scene == scene)
                        return overlay.group;
                return null;
            }
        }

        #endregion

        #region Methods

        #region Registration

        /// <summary>Rebuilds registration once when entering Play without scene reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            registered.Clear();
            foreach (MenuTransitionOverlay overlay in FindObjectsByType<MenuTransitionOverlay>())
                if (overlay.isActiveAndEnabled)
                    overlay.Register();
        }

        /// <summary>Registers the panel when its scene opens or the object is enabled.</summary>
        private void OnEnable()
        {
            Register();
        }

        /// <summary>Sets up the panel and keeps it black if a fade is already in progress.</summary>
        private void Register()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = MenuSceneTransition.IsBusy ? 1f : 0f;
            group.blocksRaycasts = MenuSceneTransition.IsBusy;
            if (!registered.Contains(this))
                registered.Add(this);
        }

        /// <summary>Removes the panel from the list when its object is disabled or unloaded.</summary>
        private void OnDisable()
        {
            registered.Remove(this);
        }

        #endregion

        #endregion
    }
}
