using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.TweeningStudio;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows visitor spawn points and paths in the Scene view for the selected manager.</summary>
    internal static class SpawnFlowGizmos
    {
        #region Methods
        #region Drawing

        /// <summary>Draws placement guides for the first day in Edit Mode or the active day in Play Mode.</summary>
        /// <param name="manager">Selected Day Flow manager.</param>
        /// <param name="type">Unity selection flags.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Draw(ObjectSpawnManager manager, GizmoType type)
        {
            if (!manager.DrawGizmos || manager.Settings is not { Mode: SpawnManagementMode.DayFlow, Flow: not null } settings)
                return;
            SpawnFlowPlan plan = settings.Flow;
            int day = Application.isPlaying && manager.CurrentDay > 0 ? manager.CurrentDay - 1 : 0;
            if (plan.Days == null || day >= plan.Days.Length || plan.Days[day]?.Steps == null)
                return;
            // Check only pose data here. Full plan validation is done on Apply.
            foreach (SpawnFlowStep step in plan.Days[day].Steps)
            {
                if (step == null || !InteractionValues.Finite(step.Position) || !InteractionValues.Finite(step.Rotation))
                    continue;
                Vector3 origin = manager.transform.TransformPoint(step.Position);
                Quaternion orientation = manager.transform.rotation * Quaternion.Euler(step.Rotation);
                float size = HandleUtility.GetHandleSize(origin) * 0.04f;
                Handles.Label(origin + Vector3.up * size, plan.Days[day].Name + " · " + step.Name);
                Vector3 arrival = Path(step.WalkIn, origin, origin, orientation, new Color(0.3f, 0.85f, 1f), size);
                Path(step.WalkOut, arrival, origin, orientation, new Color(1f, 0.65f, 0.2f), size);
            }
        }

        /// <summary>Draws the path through the keyframes and labels each move's duration.</summary>
        /// <param name="animation">Arrival or departure path.</param>
        /// <param name="start">World position before this path starts.</param>
        /// <param name="origin">World spawn origin.</param>
        /// <param name="orientation">World spawn orientation.</param>
        /// <param name="color">Guide colour for arrival or departure.</param>
        /// <param name="size">Marker size for the current Scene view zoom.</param>
        /// <returns>Last point drawn, or the start when the path is disabled or invalid.</returns>
        private static Vector3 Path(SpawnFlowAnimation animation, Vector3 start, Vector3 origin, Quaternion orientation, Color color, float size)
        {
            // The departure guide starts where arrival ends. In play it starts at the visitor's live position.
            if (animation is not { Enabled: true } || !animation.TryValidate(out _))
                return start;
            using Handles.DrawingScope scope = new Handles.DrawingScope(color);
            bool world = animation.Space == SpawnFlowSpace.World;
            Vector3 from = world ? start : Quaternion.Inverse(orientation) * (start - origin);
            if (animation.Tween != null)
            {
                PlayerToolPose initial = PlayerToolPose.Identity;
                initial.Position = from;
                TweenSplinePose pointPose = SpawnFlowPosePlayback.CompileSpline(animation.Tween, initial.Position);
                Vector3 point = start;
                for (int sample = 0; sample <= 32; sample++)
                {
                    PlayerToolPose pose = SpawnFlowPosePlayback.SampleTween(animation.Tween, initial, animation.Tween.Duration * sample / 32f, pointPose);
                    Vector3 next = world ? pose.Position : origin + orientation * pose.Position;
                    Handles.DrawLine(point, next);
                    point = next;
                }
                return point;
            }
            Vector3 entryVelocity = Vector3.zero;
            Vector3 previous = start;
            for (int index = 0; index < animation.Keyframes.Length; index++)
            {
                SpawnFlowKeyframe frame = animation.Keyframes[index];
                Vector3 exitVelocity = SpawnFlowPathSampling.ExitVelocity(animation, index, from);
                // Draw the same curve used in Play Mode so continuous turns are visible.
                for (int sample = 1; sample <= 16; sample++)
                {
                    Vector3 position = SpawnFlowPathSampling.Position(animation.Interpolation, from, frame.Pose.Position,
                        entryVelocity, exitVelocity, frame.Duration, sample / 16f);
                    Vector3 worldPosition = world ? position : origin + orientation * position;
                    Handles.DrawLine(previous, worldPosition);
                    previous = worldPosition;
                }
                Vector3 point = previous;
                Handles.SphereHandleCap(0, point, Quaternion.identity, size, EventType.Repaint);
                Quaternion rotation = (world ? Quaternion.identity : orientation) * Quaternion.Euler(frame.Pose.Rotation);
                Handles.ArrowHandleCap(0, point, rotation, size * 3f, EventType.Repaint);
                Handles.Label(point + Vector3.up * size, (index + 1) + " · " + frame.Duration.ToString("0.##") + " s");
                previous = point;
                from = frame.Pose.Position;
                entryVelocity = exitVelocity;
            }
            return previous;
        }

        #endregion
        #endregion
    }
}
