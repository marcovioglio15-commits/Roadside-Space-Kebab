using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the selected dispenser's scoop path for the item being held.</summary>
    internal static class ScoopGizmos
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the held container's scoop poses, fill point and return path.</summary>
        /// <param name="source">Selected dispenser supplying the contents.</param>
        /// <param name="type">Unity's selected gizmo context.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Draw(ObjectDispenser source, GizmoType type)
        {
            ObjectGrab held = HoverObserver.ActiveHeld;
            if (source.Settings == null || held == null)
                return;
            // Preview the container that can actually scoop from this supply.
            ObjectContainer receiver = held.CarryContainers != null ? System.Array.Find(held.CarryContainers,
                candidate => candidate != null && candidate.isActiveAndEnabled && candidate.Settings is { ScoopFromDispenser: true }
                    && source.MatchesScoop(candidate)) : null;
            if (receiver == null || receiver.Settings.ScoopAnimation is not { Enabled: true } settings || !settings.TryValidate(out _))
                return;
            Pose initial = new Pose(receiver.transform.position, receiver.transform.rotation);
            ScoopPath path = new ScoopPath(settings, initial, source.ScoopPose(receiver),
                held.CarryPose, Vector3.one);
            Vector3 previous = initial.position;
            // Mark the pose where the scoop changes stock and fills the container.
            using (new Handles.DrawingScope(new Color(0.35f, 0.75f, 0.9f)))
                for (int index = 0; index < path.Targets.Length; index++)
                {
                    Pose target = path.Targets[index];
                    float size = HandleUtility.GetHandleSize(target.position) * 0.055f;
                    Handles.DrawDottedLine(previous, target.position, 5f);
                    Handles.color = index == path.CommitStep ? new Color(0.95f, 0.72f, 0.25f) : new Color(0.35f, 0.75f, 0.9f);
                    Handles.SphereHandleCap(0, target.position, Quaternion.identity, size, EventType.Repaint);
                    Handles.ArrowHandleCap(0, target.position, target.rotation, size * 3f, EventType.Repaint);
                    Handles.Label(target.position + Vector3.up * size, (index < path.Frames.Length ? path.Frames[index].Name : "Return")
                        + (index == path.CommitStep ? " · Fill" : string.Empty));
                    previous = target.position;
                }
        }

        #endregion

        #endregion
    }
}
