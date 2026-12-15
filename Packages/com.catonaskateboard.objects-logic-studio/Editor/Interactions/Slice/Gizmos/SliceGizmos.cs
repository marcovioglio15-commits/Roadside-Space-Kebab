using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the reach and output positions for the next cut in the Scene view.</summary>
    internal static class SliceGizmos
    {
        #region Methods

        #region Drawing

        /// <summary>Draws valid guides for the first cut in Edit Mode or the next cut in Play Mode.</summary>
        /// <param name="slice">Selected Slice card.</param>
        /// <param name="type">Selection flags supplied by Unity.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Draw(ObjectSlice slice, GizmoType type)
        {
            SliceSettings settings = slice.Settings;
            TransferTargetSettings target = settings?.Target;
            // Check only the settings used for drawing. Full sequence validation runs before Apply.
            if (!slice.DrawGizmos || target == null || !target.TryValidate(out _))
                return;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.35f, 0.85f, 1f, 0.7f));
            Vector3 point = !target.SolidHitOnly && target.Mode == HoverTargetMode.ViewCenter
                ? slice.transform.TransformPoint(target.Offset) : slice.transform.position;
            Handles.DrawWireDisc(point, Vector3.up, target.Distance);
            int index = Application.isPlaying ? slice.CompletedSteps : 0;
            if (settings.Steps == null || index >= settings.Steps.Length || settings.Steps[index]?.Spawns == null)
                return;
            // A missing prefab can still have a valid output position to preview.
            foreach (SliceSpawn spawn in settings.Steps[index].Spawns)
            {
                if (spawn == null || !InteractionValues.Finite(spawn.Position))
                    continue;
                Vector3 position = slice.transform.TransformPoint(spawn.Position);
                Handles.DrawDottedLine(point, position, 4f);
                Handles.SphereHandleCap(0, position, Quaternion.identity, HandleUtility.GetHandleSize(position) * 0.06f, EventType.Repaint);
            }
        }

        #endregion

        #endregion
    }
}
