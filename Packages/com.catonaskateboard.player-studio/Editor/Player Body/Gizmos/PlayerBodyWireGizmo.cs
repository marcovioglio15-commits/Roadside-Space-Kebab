using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Draws the same capsule outline for saved and draft Body settings.</summary>
    internal static class PlayerBodyWireGizmo
    {
        #region Methods

        #region Drawing

        /// <summary>Draws the capsule with its base at the player's feet.</summary>
        /// <param name="matrix">Saved or draft transform to draw at.</param>
        /// <param name="settings">Checked capsule dimensions.</param>
        /// <param name="color">Color used for this outline.</param>
        public static void Draw(Matrix4x4 matrix, PlayerBodySettings settings, Color color)
        {
            // Restore the caller's Handles color and matrix when done.
            using (new Handles.DrawingScope(color, matrix))
                DrawCapsule(settings);
        }

        /// <summary>Outlines the capsule with two rings and front and side views.</summary>
        /// <param name="settings">Checked radius and total height.</param>
        private static void DrawCapsule(PlayerBodySettings settings)
        {
            // Put each cap centre one radius from the end of the capsule.
            Vector3 bottom = Vector3.up * settings.Radius;
            Vector3 top = Vector3.up * (settings.Height - settings.Radius);

            // Draw a ring where each cap meets the straight sides.
            Handles.DrawWireDisc(bottom, Vector3.up, settings.Radius);
            Handles.DrawWireDisc(top, Vector3.up, settings.Radius);

            // Draw one profile along each horizontal axis.
            for (int axis = 0; axis < 2; axis++)
            {
                Vector3 direction = axis == 0 ? Vector3.right : Vector3.forward;
                Vector3 normal = Vector3.Cross(direction, Vector3.up);
                Vector3 offset = direction * settings.Radius;

                // Join the cap arcs with straight sides.
                Handles.DrawWireArc(top, normal, direction, 180f, settings.Radius);
                Handles.DrawWireArc(bottom, normal, direction, -180f, settings.Radius);
                Handles.DrawLine(bottom + offset, top + offset);
                Handles.DrawLine(bottom - offset, top - offset);
            }
        }

        #endregion

        #endregion
    }
}
