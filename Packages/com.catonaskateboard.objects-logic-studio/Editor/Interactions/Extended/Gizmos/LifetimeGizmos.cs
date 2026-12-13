using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows deathbox bounds when the object is selected in Scene view.</summary>
    internal static class LifetimeGizmos
    {
        #region Methods
        #region Selection

        /// <summary>Draws the bounds around each enabled collider the deathbox owns.</summary>
        /// <param name="feature">Selected death volume.</param>
        /// <param name="type">Unity's gizmo context.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void Deathbox(ObjectDeathbox feature, GizmoType type)
        {
            if (!feature.DrawGizmos)
                return;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.95f, 0.3f, 0.35f));
            // These boxes mark the search bounds. Gameplay checks the collider shape for the actual hit.
            foreach (Collider shape in feature.GetComponentsInChildren<Collider>())
                if (shape.enabled && shape.GetComponentInParent<ObjectItem>() == feature.GetComponent<ObjectItem>())
                    Handles.DrawWireCube(shape.bounds.center, shape.bounds.size);
        }

        #endregion
        #endregion
    }
}
