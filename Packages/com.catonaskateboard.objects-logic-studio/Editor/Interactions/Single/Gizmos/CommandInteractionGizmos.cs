using CatOnASkateboard.PlayerStudio;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows transform animation poses and eject directions in the Scene view.</summary>
    internal static class CommandInteractionGizmos
    {
        #region Methods

        #region Animation

        /// <summary>Draws the two saved poses in the target's parent space.</summary>
        /// <param name="feature">Selected transform animation.</param>
        /// <param name="type">Unity selection context.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Animation(ObjectTriggerAnimation feature, GizmoType type)
        {
            if (feature.Settings == null || !feature.Settings.TryValidate(out _) || !feature.Target.DrawGizmos)
                return;
            Transform target = PlayerHierarchy.Resolve(feature.transform, feature.Settings.Path);
            if (target == null)
                return;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.45f, 0.85f, 1f));
            Vector3 first = Endpoint(target.parent, feature.Settings.StateA, "State A");
            Vector3 second = Endpoint(target.parent, feature.Settings.StateB, "State B");
            Handles.DrawDottedLine(first, second, 4f);
        }

        /// <summary>Draws a pose arrow at the saved endpoint.</summary>
        /// <param name="parent">Parent of the transform, or null if the pose is in world space.</param>
        /// <param name="pose">Saved position and rotation.</param>
        /// <param name="label">Name shown next to the endpoint.</param>
        /// <returns>World position from which to draw the connecting line.</returns>
        internal static Vector3 Endpoint(Transform parent, PlayerToolPose pose, string label)
        {
            // Scale the arrow to stay visible at the current Scene view zoom.
            Vector3 position = parent != null ? parent.TransformPoint(pose.Position) : pose.Position;
            Quaternion rotation = (parent != null ? parent.rotation : Quaternion.identity) * Quaternion.Euler(pose.Rotation);
            float size = HandleUtility.GetHandleSize(position) * 0.12f;
            Handles.ArrowHandleCap(0, position, rotation, size, EventType.Repaint);
            Handles.Label(position + Vector3.up * size, label);
            return position;
        }

        #endregion

        #region Ejection

        /// <summary>Draws the configured launch direction, spin or Black Hole guides.</summary>
        /// <param name="feature">Selected eject interaction.</param>
        /// <param name="type">Unity selection context.</param>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        private static void Eject(ObjectEject feature, GizmoType type)
        {
            if (feature.Settings == null || !feature.Settings.TryValidate(out _) || !feature.Target.DrawGizmos)
                return;
            if (feature.Settings.Behavior == EjectBehavior.BlackHole)
            {
                BlackHoleGizmos.Draw(feature);
                return;
            }
            Vector3 origin = (feature.Target.SolidHitOnly || feature.Target.Mode == HoverTargetMode.CenterCollider) ? feature.transform.position : feature.transform.TransformPoint(feature.Target.Offset);
            float size = HandleUtility.GetHandleSize(origin) * 0.7f;
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(1f, 0.65f, 0.2f));
            if (feature.Settings.SelfEject && feature.Settings.TeamRocketSpin)
                Spin(feature, size * 0.35f);
            if (feature.Settings.SelfEject && feature.Settings.UseBulletImpulse)
            {
                // Bullet mode gets its direction from the hit during Play.
                Handles.DrawWireDisc(origin, Vector3.up, size * 0.15f);
                Handles.Label(origin, "Bullet velocity × " + feature.Settings.BulletImpulseMultiplier.ToString("0.###"));
                return;
            }
            // Draw one arrow per rule at the same size and label its impulse strength.
            int count = feature.Settings.SelfEject ? 1 : feature.Settings.Rules.Length;
            for (int index = 0; index < count; index++)
            {
                EjectRule rule = feature.Settings.SelfEject ? feature.Settings.SelfImpulse : feature.Settings.Rules[index];
                Vector3 impulse = rule.Space == Space.Self ? feature.transform.rotation * rule.Impulse : rule.Impulse;
                Vector3 end = origin + impulse.normalized * size;
                Handles.DrawLine(origin, end);
                Handles.ConeHandleCap(0, end, Quaternion.LookRotation(impulse), size * 0.12f, EventType.Repaint);
                Handles.Label(end, "Impulse " + (index + 1) + " · " + impulse.magnitude.ToString("0.##"));
            }
        }

        /// <summary>Draws a roll arrow around the ejector's forward axis.</summary>
        /// <param name="feature">Self-ejection supplying the spin speed.</param>
        /// <param name="radius">Radius chosen for the current Scene view zoom.</param>
        private static void Spin(ObjectEject feature, float radius)
        {
            using Handles.DrawingScope scope = new Handles.DrawingScope(new Color(0.35f, 0.85f, 1f));
            Vector3 origin = feature.transform.position;
            Vector3 forward = feature.transform.forward;
            Vector3 start = feature.transform.up;
            float direction = Mathf.Sign(feature.Settings.SpinSpeed);
            Vector3 end = Quaternion.AngleAxis(direction * 290f, forward) * start;
            Handles.DrawWireArc(origin, forward, start, direction * 290f, radius);
            Handles.ConeHandleCap(0, origin + end * radius, Quaternion.LookRotation(Vector3.Cross(forward, end) * direction),
                radius * 0.2f, EventType.Repaint);
            Handles.Label(origin + start * radius * 1.2f, "Roll " + feature.Settings.SpinSpeed.ToString("0.#") + "°/s");
        }

        #endregion

        #endregion
    }
}
