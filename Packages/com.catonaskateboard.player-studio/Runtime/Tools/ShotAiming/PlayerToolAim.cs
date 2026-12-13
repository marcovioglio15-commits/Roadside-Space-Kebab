using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Aims the tool arm after the camera moves and supplies the muzzle pose when firing.</summary>
    internal sealed class PlayerToolAim
    {
        #region State

        private readonly PlayerToolWeaponSettings settings;
        private readonly Transform muzzle;
        private readonly Transform pivot;
        private readonly PlayerCameraRig rig;
        private readonly PlayerToolPhysics physics;
        private readonly Quaternion muzzleRotation;
        private readonly PlayerToolShotAlignment alignment;
        private Quaternion original;
        private Vector3 originalPosition;
        private Vector2 translation;
        private Vector2 translationVelocity;
        private Vector2 destination;
        private Quaternion offset = Quaternion.identity;
        private Vector3 point;
        private bool applied;
        private bool hasPoint;

        #endregion

        #region Methods

        #region Binding

        /// <summary>Finds the muzzle and aim pivot when the tool runtime is set up.</summary>
        /// <param name="weapon">Checked aim and firing settings.</param>
        /// <param name="root">Tools hierarchy root.</param>
        /// <param name="camera">Optional camera rig owned by this player.</param>
        /// <param name="queries">Player's physics queries for aim and clearance.</param>
        internal PlayerToolAim(PlayerToolWeaponSettings weapon, Transform root, PlayerCameraRig camera, PlayerToolPhysics queries)
        {
            settings = weapon;
            muzzle = PlayerHierarchy.Resolve(root, weapon.MuzzlePath);
            pivot = weapon.AutoAim ? PlayerHierarchy.Resolve(root, weapon.AimPath) : null;
            rig = camera;
            physics = queries;
            muzzleRotation = Quaternion.Euler(weapon.MuzzleRotation);
            alignment = weapon.UsesShotAlignment ? new PlayerToolShotAlignment(weapon) : null;
        }

        /// <summary>Checks the muzzle and records the aim pivot for cleanup.</summary>
        /// <param name="moved">Transforms whose original poses the tool runtime restores.</param>
        /// <param name="player">Player root that aiming must leave in place.</param>
        /// <returns>True when the muzzle and enabled aiming bindings are usable.</returns>
        internal bool CollectTargets(HashSet<Transform> moved, Transform player)
        {
            if (muzzle == null)
                return false;
            if (!settings.AutoAim)
                return true;
            // Rotate the muzzle's parent branch without moving the player or camera.
            if (pivot == null || pivot == player || !muzzle.IsChildOf(pivot) || rig == null || rig.View == null
                || rig.View.transform.IsChildOf(pivot))
                return false;
            moved.Add(pivot);
            return true;
        }

        #endregion

        #region Arm Aim

        /// <summary>Restores the arm pose before animation or slot switching samples it again.</summary>
        internal void Restore()
        {
            if (applied && pivot != null)
            {
                pivot.localRotation = original;
                pivot.localPosition = originalPosition;
            }
            applied = false;
        }

        /// <summary>Clears aim and smoothing state when the tool is put away.</summary>
        internal void Reset()
        {
            Restore();
            offset = Quaternion.identity;
            translation = translationVelocity = destination = Vector2.zero;
            hasPoint = false;
            alignment?.Reset();
        }

        /// <summary>Ends shot alignment so later frames can return to normal aim.</summary>
        internal void FinishShotAlignment()
        {
            alignment?.Reset();
        }

        /// <summary>Aims from the current camera and updates the arm pose or pending shot alignment.</summary>
        /// <param name="delta">Scaled frame duration used by optional aim smoothing.</param>
        /// <param name="shot">Projectile system used to predict a pending shot, if supplied.</param>
        /// <returns>True when the shot can proceed or needs no alignment.</returns>
        internal bool Sample(float delta, PlayerToolProjectiles shot)
        {
            hasPoint = false;
            if (!settings.AutoAim || pivot == null || muzzle == null || rig == null || !rig.isActiveAndEnabled
                || rig.View == null || !rig.View.isActiveAndEnabled)
                return true;
            Camera view = rig.View;
            bool cursor = settings.Mode == PlayerToolWeaponMode.CursorInteraction;
            // Update physics after carried objects finish following so aim checks see their new poses.
            if (settings.RepositionAim || cursor)
                Physics.SyncTransforms();
            if (!PlayerToolPointer.TryRay(view, out Ray ray, cursor))
                return true;
            float distance = cursor ? Mathf.Min(settings.AimDistance, view.farClipPlane - view.nearClipPlane) : settings.AimDistance;
            bool hit = cursor ? physics.CastPointer(ray, distance, settings.Layers.value & view.cullingMask, settings.HitTriggers, out RaycastHit contact)
                : physics.Cast(ray.origin, ray.direction, distance, 0f, settings.Layers, settings.HitTriggers, out contact);
            point = hit ? contact.point : ray.GetPoint(distance);
            Vector3 muzzleOffset = muzzle.TransformPoint(settings.MuzzlePosition) - pivot.position;
            Vector3 forward = muzzle.rotation * muzzleRotation * Vector3.forward;
            originalPosition = pivot.localPosition;
            if (settings.RepositionAim)
                Reposition(view, muzzleOffset, forward, contact.collider, shot, delta);
            // Keep the arm from flipping when no forward muzzle ray can reach the target.
            if (!PlayerToolAimPose.Solve(pivot.position, muzzleOffset, forward, point, 0f, out Quaternion correction))
                correction = Quaternion.identity;
            original = pivot.localRotation;
            Quaternion desired = correction * pivot.rotation;
            Quaternion local = pivot.parent != null ? Quaternion.Inverse(pivot.parent.rotation) * desired : desired;
            offset = shot != null && alignment is { Active: true } ? alignment.Orient(Quaternion.Inverse(original) * local)
                : Quaternion.Slerp(offset, Quaternion.Inverse(original) * local,
                    settings.AimResponse > 0f ? 1f - Mathf.Exp(-settings.AimResponse * delta) : 1f);
            pivot.localRotation = original * offset;
            applied = hasPoint = true;
            return shot == null || alignment == null || alignment.Ready;
        }

        /// <summary>Moves the arm sideways or forward before applying aim rotation.</summary>
        /// <param name="view">Current camera supplying horizontal heading.</param>
        /// <param name="muzzleOffset">World offset from the pivot to the muzzle before aim.</param>
        /// <param name="forward">Muzzle forward direction before aim.</param>
        /// <param name="collider">Current physical cursor target.</param>
        /// <param name="shot">Projectile system used while a shot waits for alignment.</param>
        /// <param name="delta">Scaled presentation interval.</param>
        private void Reposition(Camera view, Vector3 muzzleOffset, Vector3 forward, Collider collider, PlayerToolProjectiles shot, float delta)
        {
            // Project onto the player's horizontal plane so looking up or down does not tilt the move.
            Vector3 heading = Vector3.ProjectOnPlane(view.transform.forward, physics.Owner.up).normalized;
            if (heading.sqrMagnitude < 0.000001f)
                heading = Vector3.ProjectOnPlane(physics.Owner.forward, physics.Owner.up).normalized;
            Vector3 right = Vector3.Cross(physics.Owner.up, heading).normalized;
            PlayerToolAimQuery query = new PlayerToolAimQuery(physics, view, pivot.position, muzzleOffset, forward, point,
                heading, right, destination, settings);
            if (shot != null && alignment != null)
                translation = alignment.Sample(query, shot, translation, translationVelocity, offset, point,
                    view.transform.InverseTransformPoint(point), collider, delta);
            if (shot != null && alignment is { Active: true })
            {
                destination = translation;
                translationVelocity = alignment.Velocity;
            }
            else
            {
                destination = PlayerToolAimPose.Find(query, destination, settings.RepositionDistance);
                // Smooth movement back toward the usual aim pose outside shot alignment.
                translation = Vector2.SmoothDamp(translation, destination, ref translationVelocity, 2f / settings.RepositionResponse,
                    settings.RepositionDistance * settings.RepositionResponse, delta);
            }
            pivot.position += right * translation.x + heading * translation.y;
        }

        /// <summary>Reads the animated muzzle pose and aims a projectile at the current cursor point.</summary>
        /// <param name="position">Receives the world muzzle position.</param>
        /// <param name="rotation">World shot rotation with forward along its Z axis.</param>
        /// <returns>True when the muzzle still exists.</returns>
        internal bool TryGetShot(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (muzzle == null)
                return false;
            position = muzzle.TransformPoint(settings.MuzzlePosition);
            rotation = muzzle.rotation * muzzleRotation;
            // The projectile uses the exact cursor point even while the arm is still smoothing.
            if (settings.Mode == PlayerToolWeaponMode.Projectile && hasPoint && (point - position).sqrMagnitude > 0.000001f)
                rotation = Quaternion.FromToRotation(rotation * Vector3.forward, point - position) * rotation;
            return true;
        }

        #endregion

        #endregion
    }
}
