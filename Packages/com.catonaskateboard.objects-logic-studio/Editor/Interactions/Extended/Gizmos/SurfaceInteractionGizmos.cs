using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the spray nozzle and deformation pivot in the Scene view.</summary>
    internal static class SurfaceInteractionGizmos
    {
        #region Methods
        #region Guides
        /// <summary>Draws the nozzle direction and the cone used to spread drops.</summary>
        /// <param name="spray">Selected emitter.</param>
        /// <param name="type">Current gizmo drawing context.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void Spray(ObjectSpraySauce spray, GizmoType type)
        {
            SpraySauceSettings settings = spray.Settings;
            if (!spray.DrawGizmos || settings?.Nozzle == null || !settings.Nozzle.IsValid())
                return;
            Vector3 point = spray.transform.TransformPoint(settings.Nozzle.Position);
            Quaternion rotation = spray.transform.rotation * Quaternion.Euler(settings.Nozzle.Rotation);
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.25f, 0.9f, 0.75f));
            float length = HandleUtility.GetHandleSize(point) * 0.4f;
            Handles.ArrowHandleCap(0, point, rotation, length, EventType.Repaint);
            // Cohesion narrows the preview cone by the same factor used by the drops.
            if (settings.Spread is >= 0f and < 90f && settings.Cohesion is >= 0f and <= 1f)
                Handles.DrawWireDisc(point + rotation * Vector3.forward * length, rotation * Vector3.forward,
                    Mathf.Tan(settings.Spread * Mathf.Deg2Rad) * length * (1f - settings.Cohesion));
        }
        /// <summary>Marks the point around which the mesh bends or squashes.</summary>
        /// <param name="elastic">Selected response component.</param>
        /// <param name="type">Current gizmo drawing context.</param>
        [DrawGizmo(GizmoType.Selected)]
        private static void Elastic(ObjectElasticDeformation elastic, GizmoType type)
        {
            if (!elastic.DrawGizmos || elastic.Settings == null || !elastic.Settings.TryValidate(out _))
                return;
            Vector3 point = elastic.transform.TransformPoint(elastic.Settings.Pivot);
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.95f, 0.65f, 0.25f));
            Handles.DrawWireDisc(point, elastic.transform.up, HandleUtility.GetHandleSize(point) * 0.04f);
        }
        #endregion
        #endregion
    }
}
