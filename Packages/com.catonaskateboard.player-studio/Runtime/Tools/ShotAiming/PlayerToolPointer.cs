using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Supplies the gameplay pointer ray for arm aim and cursor interactions.</summary>
    internal static class PlayerToolPointer
    {
        #region Methods

        #region Projection

        /// <summary>Uses the mouse when available and the view center for locked or texture views.</summary>
        /// <param name="view">Existing gameplay camera.</param>
        /// <param name="ray">World ray through the mouse or view center.</param>
        /// <param name="requireViewport">Whether a mouse pointer must be inside the main-display viewport.</param>
        /// <returns>True when the camera and pointer can supply a ray.</returns>
        internal static bool TryRay(Camera view, out Ray ray, bool requireViewport = true)
        {
            ray = default;
            if (view == null || !view.isActiveAndEnabled)
                return false;
            // Centered-cursor modes do not need a screen mouse position.
            if (Cursor.lockState == CursorLockMode.Locked || view.targetTexture != null || Mouse.current == null)
            {
                ray = CenterRay(view);
                return true;
            }
            Vector2 pixel = Mouse.current.position.ReadValue();
            if (requireViewport && (view.targetDisplay != 0 || !view.pixelRect.Contains(pixel)))
                return false;
            ray = view.ScreenPointToRay(pixel);
            return true;
        }

        /// <summary>Projects a ray through the center used by the on-screen reticle.</summary>
        /// <param name="view">Gameplay camera displaying the cursor.</param>
        /// <returns>World ray through the center of the camera viewport.</returns>
        internal static Ray CenterRay(Camera view)
        {
            return view.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        }

        #endregion

        #endregion
    }
}
