using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Finds space for the impact effect along the path of a shot.</summary>
    internal sealed class PlayerToolImpactPlacement
    {
        #region State

        private readonly PlayerToolPhysics physics;
        private readonly PlayerCameraRig camera;
        private readonly Bounds envelope;
        private readonly bool faceCamera;
        private readonly float penetration;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Keeps the bounds, camera, and fit settings used by this impact effect.</summary>
        /// <param name="queries">Owner-filtered physics scene.</param>
        /// <param name="view">Optional camera rig used to orient effects.</param>
        /// <param name="bounds">Measured space occupied by the effect during playback.</param>
        /// <param name="orientToCamera">Whether the effect turns toward the camera.</param>
        /// <param name="allowedPenetration">Amount to shrink the solid clearance check, in world units.</param>
        internal PlayerToolImpactPlacement(PlayerToolPhysics queries, PlayerCameraRig view, Bounds bounds, bool orientToCamera, float allowedPenetration)
        {
            physics = queries;
            camera = view;
            envelope = bounds;
            faceCamera = orientToCamera;
            penetration = allowedPenetration;
        }

        #endregion

        #region Placement

        /// <summary>Searches back along the shot path, trying a smaller effect if the current size cannot fit.</summary>
        /// <param name="origin">World muzzle point captured when this bullet fired.</param>
        /// <param name="endpoint">Bullet centre at its contact or range endpoint.</param>
        /// <param name="direction">Normalized incoming flight direction.</param>
        /// <param name="orientation">Configured rotation used by Preserve Orientation.</param>
        /// <param name="position">World position where the effect fits.</param>
        /// <param name="rotation">Effect rotation for the accepted position.</param>
        /// <param name="scale">Scale that fit the available space.</param>
        /// <returns>True when a visible position fits the tested bounds.</returns>
        internal bool TryPlace(Vector3 origin, Vector3 endpoint, Vector3 direction, Quaternion orientation,
            out Vector3 position, out Quaternion rotation, out float scale)
        {
            position = endpoint;
            rotation = Quaternion.identity;
            scale = 1f;
            float distance = Mathf.Max(0f, Vector3.Dot(endpoint - origin, direction));
            // Increase the search step as it moves back toward the muzzle.
            for (int size = 0; size < 4; size++, scale *= 0.5f)
            {
                float previous = 0f;
                float retreat = 0f;
                float step = Mathf.Max(0.005f, envelope.extents.magnitude * scale * 0.05f);
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    position = endpoint - direction * retreat;
                    if (Fits(position, direction, orientation, scale, out rotation))
                    {
                        // Once a spot fits, narrow the gap between the last blocked and clear positions.
                        for (int refine = 0; refine < 5 && retreat > previous; refine++)
                        {
                            float middle = (previous + retreat) * 0.5f;
                            if (Fits(endpoint - direction * middle, direction, orientation, scale, out _))
                                retreat = middle;
                            else
                                previous = middle;
                        }
                        position = endpoint - direction * retreat;
                        return Fits(position, direction, orientation, scale, out rotation);
                    }
                    if (retreat >= distance)
                        break;
                    previous = retreat;
                    retreat = Mathf.Min(distance, retreat + step);
                    step *= 1.7f;
                }
            }
            return false;
        }

        /// <summary>Checks room for the effect and the camera's line of sight to its center.</summary>
        /// <param name="position">Candidate world effect origin on the shot path.</param>
        /// <param name="direction">Incoming normalized shot direction.</param>
        /// <param name="orientation">Configured world orientation used by Preserve Orientation.</param>
        /// <param name="scale">Candidate uniform effect scale.</param>
        /// <param name="rotation">Original rotation or rotation facing the camera.</param>
        /// <returns>True when solid clearance and available camera checks pass.</returns>
        private bool Fits(Vector3 position, Vector3 direction, Quaternion orientation, float scale, out Quaternion rotation)
        {
            Camera view = camera != null ? camera.View : null;
            rotation = orientation;
            // Change the orientation only when the effect is set to face the camera.
            if (faceCamera)
            {
                Vector3 facing = view != null ? view.transform.position - position : -direction;
                if (facing.sqrMagnitude < 0.000001f)
                    facing = -direction;
                rotation = Quaternion.LookRotation(facing, Mathf.Abs(Vector3.Dot(facing.normalized, Vector3.up)) > 0.99f ? Vector3.right : Vector3.up);
            }
            Vector3 centre = position + rotation * (envelope.center * scale);
            Vector3 extents = envelope.extents * scale;
            // Reduce the solid test by the allowed penetration. Use the full size for camera clearance.
            if (physics.Overlaps(centre, Vector3.Max(extents - Vector3.one * penetration, Vector3.one * 0.001f), rotation))
                return false;
            if (view == null)
                return true;
            // Check the near plane and line of sight from the view to the fitted center.
            Vector3 sight = centre - view.transform.position;
            return view.transform.InverseTransformPoint(centre).z > view.nearClipPlane + extents.magnitude
                && (sight.sqrMagnitude < 0.000001f || !physics.Cast(view.transform.position, sight.normalized,
                    sight.magnitude, 0f, ~0, false, out _));
        }

        #endregion

        #endregion
    }
}
