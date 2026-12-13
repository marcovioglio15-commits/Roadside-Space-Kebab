using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows the selected player's capsule in the Scene view.</summary>
    internal static class PlayerHostGizmos
    {
        #region Drawing Style

        private static readonly Color bodyColor = new Color(0.2f, 0.85f, 1f, 1f);

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Draws the capsule when the selected player has its Body gizmo enabled.</summary>
        /// <param name="host">Selected player.</param>
        /// <param name="gizmoType">Selection flags passed by Unity.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void DrawBody(PlayerHost host, GizmoType gizmoType)
        {
            // Player Studio draws its own outline for the draft.
            if (SceneView.currentDrawingSceneView is PlayerStudioWindow || !host.DrawBodyGizmo
                || !host.TryGetBodySettings(out PlayerBodySettings settings, out _))
                return;

            // Use unit scale to show the capsule dimensions in metres.
            PlayerBodyWireGizmo.Draw(Matrix4x4.TRS(host.transform.position, host.transform.rotation, Vector3.one), settings, bodyColor);
        }
        #endregion

        #endregion
    }
}
