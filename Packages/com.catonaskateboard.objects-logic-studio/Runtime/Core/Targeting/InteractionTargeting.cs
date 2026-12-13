using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks reach, aim and visibility against an interaction's surfaces and anchor.</summary>
    internal sealed class InteractionTargeting
    {
        #region State

        private readonly HoverPhysics physics = new HoverPhysics();

        #endregion

        #region Methods

        #region Action Targets

        /// <summary>Checks a command's target or verifies that a held-only spray is in the player's hand.</summary>
        /// <param name="observer">Current camera and player.</param>
        /// <param name="feature">Eligible command or waiting process.</param>
        /// <param name="held">Current carry slot, needed for sprays that only work in hand.</param>
        /// <param name="score">Receives squared player distance.</param>
        /// <returns>True when the requested target is reachable.</returns>
        internal bool Command(HoverObserver observer, ObjectInteraction feature, ObjectGrab held, out float score)
        {
            if (feature is ObjectSpraySauce spray && spray.Settings.HeldOnly)
            {
                score = 0f;
                return held != null && held.Item == spray.Item;
            }
            if (feature is ObjectTargetedInteraction targeted)
                return Eligible(observer, targeted, out score);
            ObjectRequestedInteraction process = (ObjectRequestedInteraction)feature;
            TransferTargetSettings settings = process.Target;
            return Eligible(observer, process.transform, process.Colliders, process.transform.TransformPoint(settings.Offset),
                settings.Distance, settings.Mode, settings.Mode == HoverTargetMode.Cursor ? float.PositiveInfinity : settings.CenterRadius,
                settings.ObstacleMask, settings.SolidHitOnly, out score);
        }

        /// <summary>Checks the surfaces and settings used by the targeted interaction.</summary>
        /// <param name="observer">Active camera and player.</param>
        /// <param name="target">Targeted interaction responding to an input event.</param>
        /// <param name="score">Receives squared player distance.</param>
        /// <returns>True when the target is reachable and unobstructed.</returns>
        internal bool Eligible(HoverObserver observer, ObjectTargetedInteraction target, out float score)
        {
            // A dispenser can include its floating stock in its own aim surfaces.
            TransferTargetSettings settings = target.Target;
            ObjectDispenser dispenser = target as ObjectDispenser;
            return Eligible(observer, target.transform, dispenser != null ? dispenser.AimColliders : target.Colliders,
                target.transform.TransformPoint(settings.Offset), settings.Distance, settings.Mode,
                settings.Mode == HoverTargetMode.Cursor ? float.PositiveInfinity : settings.CenterRadius,
                settings.ObstacleMask, settings.SolidHitOnly, out score,
                target is ObjectTriggerAnimation animation && animation.Settings.Activation == TriggerAnimationActivation.CenterCollider,
                dispenser?.FloatingColliders);
        }

        /// <summary>Checks a pickup against its Grab settings or the stack it is docked to.</summary>
        /// <param name="observer">Observer with valid camera and player.</param>
        /// <param name="target">Grab candidate bound to a performed action.</param>
        /// <param name="retrieval">Assembly retrieval used for a docked ingredient.</param>
        /// <param name="score">Receives distance from the player for deterministic nearest-target selection.</param>
        /// <returns>True when the candidate is in range, visible and unobstructed.</returns>
        internal bool Eligible(HoverObserver observer, ObjectGrab target, AssemblyIngredientRetrieval retrieval, out float score)
        {
            // A docked ingredient follows the station's retrieval order.
            if (target.Dock != null)
                return retrieval.EligiblePending(target, observer, this, out score);
            GrabSettings settings = target.Settings;
            return Eligible(observer, target.transform, target.Colliders, target.WorldTarget, settings.Distance,
                settings.TargetMode, settings.TargetMode == HoverTargetMode.Cursor ? float.PositiveInfinity : settings.CenterRadius,
                settings.ObstacleMask, settings.SolidHitOnly, out score);
        }

        #endregion

        #region Selection

        /// <summary>Checks the exact hit first. View Center can then try a visible anchor or collider center.</summary>
        /// <param name="observer">Active camera and flagged player.</param>
        /// <param name="root">Hierarchy excluded from its own visibility queries.</param>
        /// <param name="colliders">Cached shapes owned by the interaction.</param>
        /// <param name="anchor">Configured selection point in world space.</param>
        /// <param name="distance">Maximum reach measured from the player.</param>
        /// <param name="mode">View Center, Cursor or Center Collider.</param>
        /// <param name="radius">Center radius as a fraction of viewport height.</param>
        /// <param name="mask">Solid layers obstructing selection.</param>
        /// <param name="solidHitOnly">Require an exact solid hit for View Center or Cursor.</param>
        /// <param name="score">Receives the selected surface's squared distance from the player.</param>
        /// <param name="centerCollider">Require the centre ray to hit owned geometry, including triggers, as in Hover.</param>
        /// <param name="extra">Additional target-owned shapes outside the root hierarchy.</param>
        /// <returns>True when at least one owned surface or configured anchor is reachable and visible.</returns>
        internal bool Eligible(HoverObserver observer, Transform root, IReadOnlyList<Collider> colliders, Vector3 anchor,
            float distance, HoverTargetMode mode, float radius, int mask, bool solidHitOnly, out float score, bool centerCollider = false, ISet<Collider> extra = null)
        {
            // Center Collider uses the reticle ray and can hit owned triggers.
            centerCollider |= mode == HoverTargetMode.CenterCollider;
            solidHitOnly &= !centerCollider;
            // A physical hit already found its target. Cursor uses still need their own checks.
            if (InteractionProjectileInput.Active)
            {
                score = 0f;
                if (!InteractionProjectileInput.Allows(root))
                    return false;
                // Area contacts already checked blast cover. Apply only the remaining hit and range rules.
                if (InteractionProjectileInput.AreaContact)
                {
                    score = (InteractionProjectileInput.TargetPoint - observer.Player.position).sqrMagnitude;
                    return (!solidHitOnly || !InteractionProjectileInput.TargetCollider.isTrigger)
                        && (InteractionProjectileInput.IgnoreRange || score <= distance * distance);
                }
                // Cursor hits still need camera clipping, visibility, and any configured reach and solid checks.
                return InteractionProjectileInput.PhysicalImpact
                    || (!solidHitOnly || !InteractionProjectileInput.TargetCollider.isTrigger)
                        && Visible(observer, root, InteractionProjectileInput.TargetPoint,
                            InteractionProjectileInput.IgnoreRange ? float.PositiveInfinity : distance, float.PositiveInfinity, mask, out score, extra);
            }
            Camera view = observer.View;
            Rect viewport = view.pixelRect;
            score = float.PositiveInfinity;
            Vector2 pixel = viewport.center;
            if (solidHitOnly || centerCollider)
                radius = float.PositiveInfinity;
            if (!centerCollider && mode == HoverTargetMode.Cursor)
            {
                if (Mouse.current == null || Cursor.lockState == CursorLockMode.Locked || view.targetDisplay != 0)
                    return false;
                pixel = Mouse.current.position.ReadValue();
                if (!viewport.Contains(pixel))
                    return false;
            }
            if (colliders != null && HoverPhysics.TryCursorHit(view.ScreenPointToRay(pixel), colliders, view.cullingMask,
                Vector3.Distance(view.transform.position, observer.Player.position) + distance, out Vector3 hit, solidHitOnly && !centerCollider)
                && Visible(observer, root, hit, distance, radius, mask, out score, extra))
                return true;
            // Only View Center with anchors enabled can use the fallback points.
            if (solidHitOnly || centerCollider || mode != HoverTargetMode.ViewCenter)
                return false;
            if ((view.cullingMask & (1 << root.gameObject.layer)) != 0
                && Visible(observer, root, anchor, distance, radius, mask, out score, extra))
                return true;

            // An assembly pivot may be hidden in the worktop. Try the visible solid collider centers too.
            if (colliders != null)
                for (int index = 0; index < colliders.Count; index++)
                {
                    Collider collider = colliders[index];
                    if (collider != null && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy
                        && (view.cullingMask & (1 << collider.gameObject.layer)) != 0
                        && Visible(observer, root, collider.bounds.center, distance, radius, mask, out score, extra))
                        return true;
                }
            return false;
        }

        /// <summary>Combines player reach, camera clipping, centre tolerance and obstruction checks.</summary>
        /// <param name="observer">Camera and player supplying the viewing context.</param>
        /// <param name="root">Target hierarchy.</param>
        /// <param name="point">Candidate world point.</param>
        /// <param name="distance">Allowed player reach.</param>
        /// <param name="radius">Allowed screen radius. Infinity skips the center distance check.</param>
        /// <param name="mask">Obstacle layers.</param>
        /// <param name="score">Receives squared player distance.</param>
        /// <param name="extra">Additional shapes that cannot occlude their own source.</param>
        /// <returns>True for a visible point inside the configured reach and viewport.</returns>
        private bool Visible(HoverObserver observer, Transform root, Vector3 point, float distance, float radius, int mask, out float score,
            ISet<Collider> extra)
        {
            // Measure reach from the player, even when the camera is farther back.
            score = (point - observer.Player.position).sqrMagnitude;
            Vector3 screen = observer.View.WorldToScreenPoint(point);
            Rect viewport = observer.View.pixelRect;
            return score <= distance * distance && screen.z >= observer.View.nearClipPlane && screen.z <= observer.View.farClipPlane
                && viewport.Contains(screen) && ((Vector2)screen - viewport.center).sqrMagnitude <= radius * radius * viewport.height * viewport.height
                && physics.HasSight(observer, root, point, mask, extra);
        }

        #endregion

        #endregion
    }
}
