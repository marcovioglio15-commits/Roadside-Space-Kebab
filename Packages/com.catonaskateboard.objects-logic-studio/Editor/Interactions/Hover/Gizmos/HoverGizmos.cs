using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the selected Hover card's aim and label position in the Scene view.</summary>
    internal static class HoverGizmos
    {
        #region Methods

        #region Drawing

        /// <summary>Draws the selected card's reach, colliders and world label offset.</summary>
        /// <param name="hover">Selected Hover card.</param>
        /// <param name="type">Selection flags supplied by Unity.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Draw(ObjectHover hover, GizmoType type)
        {
            HoverSettings settings = hover.Settings;
            // Leave invalid settings available in the tool. Skip their guides.
            if (!hover.DrawGizmos || settings == null || !settings.TryValidate(out _))
                return;
            Vector3 anchor = hover.WorldAnchor;
            float handleSize = HandleUtility.GetHandleSize(anchor) * 0.06f;
            Color color = hover.IsHovered ? new Color(0.3f, 1f, 0.55f) : new Color(0.15f, 0.75f, 1f);
            using (new Handles.DrawingScope(color))
            {
                // Show the reach around the anchor or the colliders used by ray aim.
                if (settings.TargetMode == HoverTargetMode.ViewCenter)
                {
                    Handles.DrawWireDisc(anchor, Vector3.up, settings.PlayerDistance);
                    Handles.DrawWireDisc(anchor, Vector3.right, settings.PlayerDistance);
                    Handles.DrawWireDisc(anchor, Vector3.forward, settings.PlayerDistance);
                }
                else
                    foreach (Collider collider in hover.GetComponentsInChildren<Collider>())
                        if (collider.enabled)
                            Handles.DrawWireCube(collider.bounds.center, collider.bounds.size);
                Handles.SphereHandleCap(0, anchor, Quaternion.identity, handleSize, EventType.Repaint);
                if (!settings.FixedHud)
                    Handles.DrawDottedLine(anchor, anchor + settings.WorldOffset, 4f);
                Handles.Label(anchor + Vector3.up * handleSize, new GUIContent(hover.InteractionName + " · "
                    + settings.PlayerDistance.ToString("0.##") + " m", "Reach from the player to the anchor or hit surface."));
            }
        }

        #endregion

        #endregion
    }
}
