using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Pulls the third-person camera closer when the path to its target is blocked.</summary>
    internal sealed class PlayerCameraObstacle
    {
        #region State

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Collider[] overlaps = new Collider[32];
        private float armLength;
        private bool hasArm;

        #endregion

        #region Methods

        #region Resolution

        /// <summary>Tests the focus and camera arm in the player's physics scene and ignores the player.</summary>
        /// <param name="host">Player whose colliders are excluded.</param>
        /// <param name="settings">Validated query layer, radius and clearance values.</param>
        /// <param name="target">World point from which the camera arm extends.</param>
        /// <param name="desired">Unobstructed proposed camera position.</param>
        /// <param name="duration">Elapsed frame time used only for outward arm recovery.</param>
        /// <returns>Camera position on the shortened arm, or the target if the focus overlaps or the query fills its buffer.</returns>
        public Vector3 Resolve(PlayerHost host, PlayerCameraSettings settings, Vector3 target, Vector3 desired, float duration)
        {
            // Check the focus first because a sphere cast can miss an overlap at its start.
            PhysicsScene physics = host.gameObject.scene.GetPhysicsScene();
            int count = physics.OverlapSphere(target, settings.CollisionRadius, overlaps, settings.ObstacleMask, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length)
                return Collapse(target);
            for (int index = 0; index < count; index++)
                if (!overlaps[index].transform.IsChildOf(host.transform))
                    return Collapse(target);

            Vector3 direction = desired - target;
            float distance = direction.magnitude;
            if (distance <= 0f)
                return Collapse(target);
            count = physics.SphereCast(target, settings.CollisionRadius, direction / distance, hits, distance,
                settings.ObstacleMask, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
                return Collapse(target);
            for (int index = 0; index < count; index++)
                if (!hits[index].transform.IsChildOf(host.transform))
                    distance = Mathf.Min(distance, Mathf.Max(0f, hits[index].distance - settings.CollisionPadding));
            // Move inward at once. Smooth the outward return when a wall clears.
            armLength = hasArm && distance > armLength && settings.ObstacleReturnTime > 0f
                ? Mathf.Lerp(armLength, distance, 1f - Mathf.Exp(-duration / settings.ObstacleReturnTime)) : distance;
            hasArm = true;
            return target + direction.normalized * armLength;
        }

        /// <summary>Clears the previous arm length so the next camera pose starts fresh.</summary>
        public void Reset()
        {
            hasArm = false;
        }

        /// <summary>Collapses the arm so recovery starts at zero distance.</summary>
        /// <param name="target">Safe fallback at the focus.</param>
        /// <returns>The collapsed arm position.</returns>
        private Vector3 Collapse(Vector3 target)
        {
            armLength = 0f;
            hasArm = true;
            return target;
        }

        #endregion

        #endregion
    }
}
