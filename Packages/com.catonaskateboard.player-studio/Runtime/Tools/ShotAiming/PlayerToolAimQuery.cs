using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Checks whether an arm pose has room, stays visible, and can aim at the cursor.</summary>
    internal readonly struct PlayerToolAimQuery
    {
        #region State

        private readonly PlayerToolPhysics physics;
        private readonly Camera view;
        private readonly Vector3 position;
        private readonly Vector3 offset;
        private readonly Vector3 forward;
        private readonly Vector3 target;
        private readonly Vector3 heading;
        private readonly Vector3 right;
        private readonly Vector2 previous;
        private readonly float radius;
        private readonly float distance;

        #endregion

        #region Methods

        #region Construction

        /// <summary>Stores the view, arm geometry, and target used for this aim search.</summary>
        /// <param name="queries">Physics queries that skip the player's own shapes.</param>
        /// <param name="camera">Current render camera.</param>
        /// <param name="pivot">World pivot position before aiming.</param>
        /// <param name="muzzleOffset">Offset from the pivot to the muzzle before aiming.</param>
        /// <param name="muzzleForward">Muzzle forward direction before aiming.</param>
        /// <param name="aimPoint">Exact cursor target.</param>
        /// <param name="horizontal">Camera heading on the player's horizontal plane.</param>
        /// <param name="lateral">Horizontal camera-right direction.</param>
        /// <param name="preferred">Previous displacement in this horizontal frame.</param>
        /// <param name="settings">Validated repositioning limits.</param>
        internal PlayerToolAimQuery(PlayerToolPhysics queries, Camera camera, Vector3 pivot, Vector3 muzzleOffset,
            Vector3 muzzleForward, Vector3 aimPoint, Vector3 horizontal, Vector3 lateral, Vector2 preferred, PlayerToolWeaponSettings settings)
        {
            physics = queries;
            view = camera;
            position = pivot;
            offset = muzzleOffset;
            forward = muzzleForward;
            target = aimPoint;
            heading = horizontal;
            right = lateral;
            previous = preferred;
            radius = settings.RepositionRadius;
            distance = settings.RepositionDistance;
        }

        #endregion

        #region Evaluation

        /// <summary>Checks a pose and scores how far it moves and how well the arm stays in view.</summary>
        /// <param name="candidate">Horizontal right/forward displacement in world units.</param>
        /// <param name="muzzle">World muzzle position if the pose passes.</param>
        /// <param name="direction">Shot direction if the pose passes.</param>
        /// <returns>A finite pose cost, or infinity for blocked or fully hidden poses.</returns>
        internal float Score(Vector2 candidate, out Vector3 muzzle, out Vector3 direction)
        {
            Vector3 pivot = position + right * candidate.x + heading * candidate.y;
            muzzle = pivot;
            direction = forward;
            // Leave a small gap around the barrel so avoidance starts before it touches a surface.
            if (!PlayerToolAimPose.Solve(pivot, offset, forward, target, radius, out Quaternion correction)
                || Vector3.Dot(correction * forward, view.transform.forward) < 0.1f
                || !physics.Clear(pivot, pivot + correction * offset, radius + 0.025f))
                return float.PositiveInfinity;
            muzzle += correction * offset;
            direction = correction * forward;
            int visible = 0;
            // Sample along the arm so at least part of it stays in frame and in sight.
            for (int sample = 0; sample < 3; sample++)
            {
                Vector3 point = pivot + correction * offset * (0.4f + sample * 0.25f);
                Vector3 viewport = view.WorldToViewportPoint(point);
                if (viewport.z <= view.nearClipPlane + 0.025f || viewport.x < 0.03f || viewport.x > 0.97f
                    || viewport.y < 0.03f || viewport.y > 0.97f)
                    continue;
                Vector3 sight = point - view.transform.position;
                if (!physics.Cast(view.transform.position, sight.normalized, Mathf.Max(0f, sight.magnitude - radius), 0f, ~0, false, out _))
                    visible++;
            }
            if (visible == 0)
                return float.PositiveInfinity;
            // Prefer a small move, a stable side, and a forward-facing barrel.
            return candidate.sqrMagnitude / (distance * distance) + (candidate - previous).sqrMagnitude * 0.12f
                + (1f - Vector3.Dot(correction * forward, view.transform.forward)) * 0.2f - visible * 0.025f;
        }

        #endregion

        #endregion
    }
}
