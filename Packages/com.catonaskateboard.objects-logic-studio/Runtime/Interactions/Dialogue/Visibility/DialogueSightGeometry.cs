using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks whether the center of the camera points at a dialogue collider.</summary>
    internal sealed class DialogueSightGeometry
    {
        #region State

        private Collider[] colliders;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Collects the colliders used by later cursor checks.</summary>
        /// <param name="root">Dialogue root whose child colliders may receive the cursor.</param>
        internal void Bind(Transform root)
        {
            // Keep inactive children in the list so they can be hit once enabled.
            colliders = root.GetComponentsInChildren<Collider>(true);
        }

        #endregion

        #region Queries

        /// <summary>Checks the center hit against camera clipping and obstacles.</summary>
        /// <param name="observer">Observer with the camera used for the cursor.</param>
        /// <param name="dialogue">Dialogue whose own colliders are ignored as obstacles.</param>
        /// <param name="physics">Shared helper for sight checks.</param>
        /// <param name="mask">Layers that can block sight for the candidate block.</param>
        /// <returns>True if the center ray reaches a visible dialogue collider.</returns>
        internal bool Visible(HoverObserver observer, ObjectDialogue dialogue, HoverPhysics physics, LayerMask mask)
        {
            // Use the same hit check as Center Collider Hover.
            Camera view = observer.View;
            if (colliders == null || !HoverPhysics.TryCursorHit(view.ScreenPointToRay(view.pixelRect.center), colliders,
                view.cullingMask, view.farClipPlane, out Vector3 point))
                return false;
            float depth = view.WorldToViewportPoint(point).z;
            return depth >= view.nearClipPlane && depth <= view.farClipPlane
                && physics.HasSight(observer, dialogue.transform, point, mask);
        }

        #endregion

        #endregion
    }
}
