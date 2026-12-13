using CatOnASkateboard.PlayerStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Runs snap, confirmation and optional movement for a contact rule.</summary>
    internal sealed class ContactPreparationRun
    {
        #region State

        /// <summary>Preparation stages before and after the rule applies its effects.</summary>
        private enum Stage { Snap, AwaitInput, Forward, Ready, Return, Finished }
        private ContactPreparationSettings settings;
        private Transform owner;
        private Transform counterpart;
        private Transform animated;
        private Rigidbody body;
        private CarryBodyState physics;
        private PlayerToolPose original;
        private Matrix4x4 ownerFrame;
        private Quaternion ownerRotation;
        private bool rootAnimation;
        private Vector3 position;
        private Quaternion rotation;
        private float elapsed;
        private Stage stage;
        private bool bound;
        private bool snap;

        #endregion
        #region Properties

        /// <summary>Whether the rule is waiting for its confirmation button.</summary>
        internal bool Waiting => bound && stage == Stage.AwaitInput;
        /// <summary>Whether the item is moving back after the effects completed.</summary>
        internal bool Returning => bound && stage == Stage.Return;
        /// <summary>Whether the rule can start applying effects.</summary>
        internal bool Ready => !bound || stage == Stage.Ready;
        /// <summary>Seconds left in preparation or return. Waiting for input has no time limit.</summary>
        internal float Remaining => !bound ? 0f : stage switch
        {
            Stage.AwaitInput => float.PositiveInfinity,
            Stage.Snap => (settings.Instant ? 0f : Mathf.Max(0f, settings.Duration - elapsed))
                + (settings.RequireInput ? float.PositiveInfinity : settings.Animate ? settings.AnimationDuration : 0f),
            Stage.Forward => Mathf.Max(0f, settings.AnimationDuration - elapsed),
            Stage.Return => Mathf.Max(0f, settings.ReturnDuration - elapsed),
            _ => 0f
        };

        #endregion
        #region Methods
        #region Stages

        /// <summary>Saves the item pose and physics and starts the first preparation stage.</summary>
        /// <param name="root">Owner whose pivot defines the snap.</param>
        /// <param name="other">Reserved contacted item, if this run has one.</param>
        /// <param name="configuration">Validated preparation stages.</param>
        /// <param name="magnetLocked">True when a magnet already positions the item and controls its body.</param>
        internal void Begin(Transform root, ObjectItem other, ContactPreparationSettings configuration, bool magnetLocked = false)
        {
            settings = configuration;
            snap = configuration.Snap && !magnetLocked;
            owner = root;
            ownerFrame = root.localToWorldMatrix;
            ownerRotation = root.rotation;
            counterpart = other != null ? other.transform : null;
            if (counterpart != null)
            {
                position = counterpart.position;
                rotation = counterpart.rotation;
            }
            animated = settings.Animate ? PlayerHierarchy.Resolve(settings.AnimateOther ? counterpart : root, settings.Path) : null;
            rootAnimation = animated == counterpart;
            if (animated != null)
                original = PlayerToolPose.Read(animated);
            // Take over the contacted body only when a magnet does not already control it.
            body = other != null && !magnetLocked && (snap || settings.Animate && settings.AnimateOther) ? other.GetComponent<Rigidbody>() : null;
            if (body != null)
            {
                physics = new CarryBodyState(body);
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                body.isKinematic = true;
                body.useGravity = false;
            }
            bound = true;
            elapsed = 0f;
            // Snap first, or wait at the magnet when a confirmation is required.
            stage = snap ? Stage.Snap : magnetLocked && settings.RequireInput ? Stage.AwaitInput : Stage.Forward;
            if (!snap && stage != Stage.AwaitInput)
                StartAnimation();
            Tick(0f);
        }

        /// <summary>Advances the movement stage and keeps any snapped item aligned.</summary>
        /// <param name="delta">Game time elapsed this frame.</param>
        internal void Tick(float delta)
        {
            if (!bound)
                return;
            elapsed += delta;
            // Align the snapped root before applying any child animation.
            if (snap && (!rootAnimation || stage == Stage.AwaitInput) && stage != Stage.Snap
                && counterpart != null && counterpart.gameObject.activeInHierarchy)
                Align(1f);
            switch (stage)
            {
                case Stage.Snap:
                    float snap = settings.Instant ? 1f : Mathf.Clamp01(elapsed / settings.Duration);
                    Align(snap);
                    if (snap >= 1f)
                    {
                        stage = settings.RequireInput ? Stage.AwaitInput : Stage.Forward;
                        if (!settings.RequireInput)
                            StartAnimation();
                    }
                    break;
                case Stage.Forward:
                case Stage.Return:
                    bool returning = stage == Stage.Return;
                    float duration = returning ? settings.ReturnDuration : settings.AnimationDuration;
                    float progress = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
                    if (animated != null)
                        ApplyPose(PlayerToolPose.Interpolate(returning ? settings.StateB : settings.StateA, returning ? settings.StateA : settings.StateB,
                            Mathf.SmoothStep(0f, 1f, progress), returning ? settings.ReturnRotation : settings.ForwardRotation));
                    if (progress >= 1f)
                        stage = returning ? Stage.Finished : Stage.Ready;
                    break;
                case Stage.Ready:
                case Stage.Finished:
                    if (animated != null)
                        ApplyPose(stage == Stage.Ready ? settings.StateB : settings.StateA);
                    break;
            }
            // Align again if applying the pose moved the owner pivot.
            if (snap && animated == owner && stage != Stage.Snap
                && counterpart != null && counterpart.gameObject.activeInHierarchy)
                Align(1f);
        }

        /// <summary>Starts preparation animation after the player confirms the aligned contact.</summary>
        /// <returns>True when the process was awaiting this input.</returns>
        internal bool Confirm()
        {
            if (!Waiting)
                return false;
            StartAnimation();
            return true;
        }

        /// <summary>Starts moving from State B back to State A while the rule keeps its reservations.</summary>
        /// <returns>True when the return stage started.</returns>
        internal bool Return()
        {
            if (!bound || !settings.Animate || !settings.Return || animated == null)
                return false;
            stage = Stage.Return;
            elapsed = 0f;
            return true;
        }

        /// <summary>Restores the saved physics and resets the pose on cancellation.</summary>
        /// <param name="cancelled">Restore original transforms when effects have not committed.</param>
        internal void Release(bool cancelled)
        {
            if (!bound)
                return;
            if (body != null)
                physics.Restore(body, false);
            if (cancelled)
            {
                if (animated != null)
                    original.Apply(animated);
                if (snap && counterpart != null)
                    counterpart.SetPositionAndRotation(position, rotation);
            }
            else if (stage == Stage.Return && animated != null)
                ApplyPose(settings.StateA);
            bound = false;
            body = null;
            animated = counterpart = owner = null;
        }

        /// <summary>Starts at State A or marks the rule ready when animation is off.</summary>
        private void StartAnimation()
        {
            elapsed = 0f;
            stage = settings.Animate ? Stage.Forward : Stage.Ready;
            if (animated != null)
                ApplyPose(settings.StateA);
        }

        /// <summary>Applies an animation pose in owner space or world space.</summary>
        /// <param name="pose">Interpolated endpoint relative to the owner or the world.</param>
        private void ApplyPose(PlayerToolPose pose)
        {
            // The owner root uses its starting frame to avoid changing its own reference as it moves.
            bool relative = settings.AnimationSpace == ContactPoseSpace.Owner;
            Matrix4x4 frame = animated == owner ? ownerFrame : owner.localToWorldMatrix;
            Quaternion rotation = animated == owner ? ownerRotation : owner.rotation;
            animated.SetPositionAndRotation(relative ? frame.MultiplyPoint3x4(pose.Position) : pose.Position,
                (relative ? rotation : Quaternion.identity) * Quaternion.Euler(pose.Rotation));
            animated.localScale = pose.Scale;
        }

        /// <summary>Moves the contacted item from its original pose toward the current snap target.</summary>
        /// <param name="progress">Snap completion fraction.</param>
        private void Align(float progress)
        {
            if (counterpart != null && owner != null)
                counterpart.SetPositionAndRotation(Vector3.Lerp(position,
                    settings.SnapSpace == ContactPoseSpace.Owner ? owner.TransformPoint(settings.Position) : settings.Position, progress),
                    Quaternion.Slerp(rotation, (settings.SnapSpace == ContactPoseSpace.Owner ? owner.rotation : Quaternion.identity)
                        * Quaternion.Euler(settings.Rotation), progress));
        }

        #endregion
        #endregion
    }
}
