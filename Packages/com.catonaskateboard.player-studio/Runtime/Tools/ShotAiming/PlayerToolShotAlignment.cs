using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Moves the arm to the chosen shot pose before the pending projectile fires.</summary>
    internal sealed class PlayerToolShotAlignment
    {
        #region State

        private readonly PlayerToolWeaponSettings settings;
        private Vector2 origin;
        private Vector2 velocity;
        private Vector2 destination;
        private Vector2 motion;
        private Quaternion rotation;
        private Vector3 targetPoint;
        private Vector3 targetFrame;
        private Collider targetCollider;
        private float elapsed;
        private bool started;
        private bool valid;
        private bool replanned;

        #endregion

        #region Properties

        /// <summary>Whether a clear pose is available for this shot.</summary>
        internal bool Active => valid;
        /// <summary>Current arm velocity carried into a new blend when the target moves.</summary>
        internal Vector2 Velocity => motion;
        /// <summary>Whether alignment finished or there was no usable pose to reach.</summary>
        internal bool Ready => started && (!valid || elapsed >= settings.ShotAlignmentDuration);
        /// <summary>Blend weight that starts and ends with zero acceleration.</summary>
        internal float Weight
        {
            get
            {
                float time = Mathf.Clamp01(elapsed / settings.ShotAlignmentDuration);
                return time * time * time * (10f + time * (-15f + time * 6f));
            }
        }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Keeps the tool settings used for each shot's alignment.</summary>
        /// <param name="weapon">Validated preparation settings.</param>
        internal PlayerToolShotAlignment(PlayerToolWeaponSettings weapon)
        {
            settings = weapon;
        }

        /// <summary>Clears the pending alignment after firing, cancellation, or parking the tool.</summary>
        internal void Reset()
        {
            started = valid = replanned = false;
            targetCollider = null;
            motion = Vector2.zero;
            elapsed = 0f;
        }

        #endregion

        #region Aim Blend

        /// <summary>Finds a shot pose when the shot starts and can adjust it once if the target moves.</summary>
        /// <param name="query">Current camera and barrel constraints.</param>
        /// <param name="projectiles">Projectile system that predicts the hit and effect.</param>
        /// <param name="current">Displayed horizontal offset before preparation.</param>
        /// <param name="currentVelocity">Arm velocity when this blend starts.</param>
        /// <param name="currentRotation">Aim rotation already applied to the arm.</param>
        /// <param name="target">Current physical cursor point.</param>
        /// <param name="localTarget">Cursor point relative to the camera, used to detect a changed aim.</param>
        /// <param name="collider">Current physical cursor collider, or null for empty space.</param>
        /// <param name="delta">Scaled render-frame duration.</param>
        /// <returns>Arm offset for this frame of the blend.</returns>
        internal Vector2 Sample(PlayerToolAimQuery query, PlayerToolProjectiles projectiles, Vector2 current, Vector2 currentVelocity,
            Quaternion currentRotation, Vector3 target, Vector3 localTarget, Collider collider, float delta)
        {
            // Allow one new search so motion can change the aim without holding the shot indefinitely.
            if (!started || valid && !replanned && (collider != targetCollider || (target - targetPoint).sqrMagnitude > 0.0025f
                || (localTarget - targetFrame).sqrMagnitude > 0.0025f))
            {
                replanned = started;
                started = true;
                elapsed = 0f;
                origin = current;
                velocity = currentVelocity;
                rotation = currentRotation;
                targetPoint = target;
                targetFrame = localTarget;
                targetCollider = collider;
                valid = collider != null && PlayerToolShotSearch.TryFind(query, projectiles, settings, current, target, collider, out destination);
            }
            if (!valid)
                return current;
            elapsed = Mathf.Min(settings.ShotAlignmentDuration, elapsed + delta);
            float time = elapsed / settings.ShotAlignmentDuration;
            // Keep the incoming velocity and bring the arm to rest at the shot pose.
            float momentum = time * (1f + time * time * (-6f + time * (8f - 3f * time)));
            motion = (destination - origin) * (30f * time * time * (1f - time) * (1f - time) / settings.ShotAlignmentDuration)
                + velocity * (1f + time * time * (-18f + time * (32f - 15f * time)));
            return Vector2.ClampMagnitude(Vector2.LerpUnclamped(origin, destination, Weight)
                + velocity * (settings.ShotAlignmentDuration * momentum), settings.RepositionDistance);
        }

        /// <summary>Blends aim rotation with the same weight used for moving the arm.</summary>
        /// <param name="destinationRotation">Current exact additive aim correction.</param>
        /// <returns>Rotation to apply on top of the original arm pose.</returns>
        internal Quaternion Orient(Quaternion destinationRotation)
        {
            return Quaternion.Slerp(rotation, destinationRotation, Weight);
        }

        #endregion

        #endregion
    }
}
