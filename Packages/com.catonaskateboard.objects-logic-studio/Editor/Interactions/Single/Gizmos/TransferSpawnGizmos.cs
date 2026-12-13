using UnityEditor;
using CatOnASkateboard.StudioColors.Editor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows transfer reach, storage slots and spawn outputs in the Scene view.</summary>
    internal static class TransferSpawnGizmos
    {
        #region Methods

        #region Drawing

        /// <summary>Draws transfer reach and the configured dispenser or container outputs.</summary>
        /// <param name="feature">Selected inventory interaction.</param>
        /// <param name="type">Unity selection flags.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Transfer(ObjectTargetedInteraction feature, GizmoType type)
        {
            if (feature.Target == null || !feature.Target.DrawGizmos || !feature.Target.TryValidate(out _))
                return;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.3f, 0.85f, 1f));
            Vector3 target = (feature.Target.SolidHitOnly || feature.Target.Mode == HoverTargetMode.CenterCollider) ? feature.transform.position : feature.transform.TransformPoint(feature.Target.Offset);
            Handles.DrawWireDisc(target, Vector3.up, feature.Target.Distance);
            Handles.Label(target, feature.Kind + " · " + feature.Target.Distance.ToString("0.##") + " m");
            switch (feature)
            {
                case ObjectDispenser dispenser when dispenser.Settings.TryValidate(out _, dispenser.ToolRequirement):
                    if (dispenser.Settings.ScoopOnly)
                    {
                        DrawMagnets(dispenser);
                        break;
                    }
                    // A tool can use a separate output from a hand or input action.
                    DispenseMode mode = dispenser.Settings.Mode;
                    DispenseMode toolMode = dispenser.HasSeparateToolOutput ? dispenser.Settings.ToolMode : mode;
                    if (mode == DispenseMode.ToHand || toolMode == DispenseMode.ToHand)
                        Pose(dispenser.transform, Vector3.zero, dispenser.Settings.OutputRotation, "Dispenser pickup origin");
                    if (DispenserSettings.UsesWorldOutput(mode) || DispenserSettings.UsesWorldOutput(toolMode))
                        for (int index = 0; index < dispenser.Settings.Outlets.Length; index++)
                        {
                            DispenserOutlet outlet = dispenser.Settings.Outlets[index];
                            Vector3 position = dispenser.transform.TransformPoint(outlet.Position);
                            StudioOutletHandles.Marker(position, dispenser.transform.rotation * Quaternion.Euler(outlet.Rotation));
                            Handles.Label(position, "Outlet " + (index + 1));
                        }
                    break;
                case ObjectContainer container when container.Settings.KeepVisible && container.Settings.TryValidate(out _):
                    int count = Application.isPlaying ? container.StoredCount : container.Settings.Unlimited ? 3 : Mathf.Min(12, container.Settings.Capacity);
                    for (int index = 0; index < count; index++)
                        Pose(container.transform, container.Settings.Position + container.Settings.Spacing * index,
                            container.Settings.Rotation, "Slot " + (index + 1));
                    break;
            }
        }

        /// <summary>Shows how far the scoop supply can drift around each magnet.</summary>
        /// <param name="dispenser">Selected dispenser owning the magnet poses.</param>
        private static void DrawMagnets(ObjectDispenser dispenser)
        {
            // Use Magnet Layout to inspect a dispenser card that is disabled.
            if (!dispenser.enabled)
                return;
            ScoopDisplaySettings display = dispenser.Settings.ScoopDisplay;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.52f, 0.91f, 0.78f), dispenser.transform.localToWorldMatrix);
            if (display.Placement == ScoopMagnetMode.ContactMagnet)
            {
                if (Application.isPlaying && dispenser.RemainingCount > 0)
                {
                    Handles.DrawWireCube(dispenser.ScoopOrigin.position, display.Drift * 2f + Vector3.one * 0.015f);
                    Handles.Label(dispenser.ScoopOrigin.position, "Contact supply");
                }
                return;
            }
            for (int index = 0; index < display.Magnets.Length; index++)
            {
                Vector3 magnet = display.Magnets[index];
                Handles.DrawWireCube(magnet, display.Drift * 2f);
                Handles.Label(magnet, (index + 1).ToString());
            }
        }

        /// <summary>Shows the spawn pose and the radius used by Completion Rules.</summary>
        /// <param name="feature">Selected spawn rule.</param>
        /// <param name="type">Unity selection flags.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Spawn(ObjectSpawnManager feature, GizmoType type)
        {
            if (!feature.DrawGizmos || feature.Settings == null || feature.Settings.Mode != SpawnManagementMode.CompletionRules || !feature.Settings.TryValidate(out _))
                return;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.5f, 1f, 0.45f));
            Pose(feature.transform, feature.Settings.Position, feature.Settings.Rotation, "Spawn output");
            // The radius uses world metres regardless of the object's scale.
            Handles.DrawWireDisc(feature.transform.TransformPoint(feature.Settings.Position), feature.transform.up, feature.Settings.Radius);
        }

        /// <summary>Draws an arrow for a local output pose.</summary>
        /// <param name="root">Object whose local space the pose uses.</param>
        /// <param name="position">Local output point.</param>
        /// <param name="rotation">Local Euler rotation.</param>
        /// <param name="label">Name shown next to the arrow.</param>
        private static void Pose(Transform root, Vector3 position, Vector3 rotation, string label)
        {
            Vector3 world = root.TransformPoint(position);
            float size = HandleUtility.GetHandleSize(world) * 0.12f;
            Handles.ArrowHandleCap(0, world, root.rotation * Quaternion.Euler(rotation), size, EventType.Repaint);
            Handles.Label(world + Vector3.up * size, label);
        }

        #endregion

        #endregion
    }
}
