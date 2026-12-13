using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Moves the held container, fills it once and releases the scoop reservations.</summary>
    internal sealed class ScoopRun
    {
        #region State

        private readonly ObjectContainer receiver;
        private readonly ObjectDispenser source;
        private readonly ObjectGrab grab;
        private readonly ObjectItem output;
        private readonly ScoopAnimationSettings settings;
        private readonly ScoopKeyframe[] frames;
        private readonly Pose[] targets;
        private readonly Vector3[] scales;
        private readonly Transform visual;
        private readonly Vector3 initialScale;
        private readonly int commitStep;
        private Pose from;
        private Pose goal;
        private Vector3 fromScale;
        private float started;
        private int step;
        private bool committed;

        #endregion

        #region Properties

        /// <summary>Whether this scoop still owns the supply reservation and carry movement.</summary>
        internal bool Active { get; private set; } = true;

        #endregion

        #region Methods

        #region Preparation

        /// <summary>Builds the movement targets from the starting pose, dispenser and carry pose.</summary>
        /// <param name="receiver">Held container that will receive the portions.</param>
        /// <param name="source">Dispenser reserved for the scoop.</param>
        /// <param name="grab">Grab component carrying the container.</param>
        /// <param name="output">First displayed or stored item reserved for filling, if any.</param>
        /// <param name="visual">Optional child to resize during movement.</param>
        private ScoopRun(ObjectContainer receiver, ObjectDispenser source, ObjectGrab grab, ObjectItem output, Transform visual)
        {
            this.receiver = receiver;
            this.source = source;
            this.grab = grab;
            this.output = output;
            this.visual = visual;
            settings = receiver.Settings.ScoopAnimation;
            from = new Pose(grab.transform.position, grab.transform.rotation);
            initialScale = visual != null ? visual.localScale : Vector3.one;
            fromScale = initialScale;
            ScoopPath path = new ScoopPath(settings, from, source.ScoopPose(receiver),
                grab.CarryPose, initialScale);
            targets = path.Targets;
            frames = path.Frames;
            scales = path.Scales;
            commitStep = path.CommitStep;
        }

        /// <summary>Checks that any keyframe scale changes apply to a child without physics components.</summary>
        /// <param name="root">Container root.</param>
        /// <param name="settings">Optional animation configuration.</param>
        /// <param name="warning">Receives the reason the scale target cannot be used.</param>
        /// <returns>True when the sequence can scale the child safely or has no resize step.</returns>
        internal static bool ValidateVisual(Transform root, ScoopAnimationSettings settings, out string warning)
        {
            // Look up a visual child only if any enabled keyframe resizes it.
            warning = string.Empty;
            if (settings == null || !settings.Enabled || !(settings.Mode == ScoopAnimationMode.RelativeChain && settings.Approach is { Resize: true })
                && !System.Array.Exists(settings.Keyframes, frame => frame.Resize))
                return true;
            Transform visual = string.IsNullOrEmpty(settings.VisualPath) ? null : root.Find(settings.VisualPath);
            warning = "Choose a visual child without colliders or rigidbodies for scoop scaling.";
            if (visual == null || visual == root || visual.GetComponentInChildren<Collider>(true) != null
                || visual.GetComponentInChildren<Rigidbody>(true) != null)
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks the scoop animation and builds its movement state.</summary>
        /// <param name="receiver">Reserved container.</param>
        /// <param name="source">Reserved dispenser.</param>
        /// <param name="grab">Grab component carrying the container.</param>
        /// <param name="output">First displayed or stored item reserved for filling, if any.</param>
        /// <param name="run">Receives the prepared movement.</param>
        /// <param name="warning">Receives invalid movement data.</param>
        /// <returns>True when the sequence can start.</returns>
        internal static bool TryCreate(ObjectContainer receiver, ObjectDispenser source, ObjectGrab grab, ObjectItem output,
            out ScoopRun run, out string warning)
        {
            run = null;
            if (!receiver.Settings.ScoopAnimation.TryValidate(out warning)
                || !ValidateVisual(receiver.transform, receiver.Settings.ScoopAnimation, out warning))
                return false;
            Transform visual = string.IsNullOrEmpty(receiver.Settings.ScoopAnimation.VisualPath) ? null
                : receiver.transform.Find(receiver.Settings.ScoopAnimation.VisualPath);
            run = new ScoopRun(receiver, source, grab, output, visual);
            return true;
        }

        #endregion

        #region Movement

        /// <summary>Starts the first segment or fills immediately if there is no animation.</summary>
        internal void Start()
        {
            if (!Active)
                return;
            started = Time.time;
            if (targets.Length == 0)
            {
                Commit();
                Finish();
            }
        }

        /// <summary>Calculates the next target for Grab to move toward with collision checks.</summary>
        /// <param name="carry">Current carry pose used for the return segment.</param>
        /// <param name="pose">Receives this segment's interpolated world pose.</param>
        /// <returns>True while this run still owns movement.</returns>
        internal bool Target(Pose carry, out Pose pose)
        {
            pose = from;
            // Require the dispenser until the fill step succeeds. The return can finish without it.
            if (!Active || receiver == null || !receiver.isActiveAndEnabled || !grab.IsHeld
                || !committed && (source == null || !source.isActiveAndEnabled))
            {
                Cancel();
                return false;
            }
            float duration = Duration();
            if (Time.time - started > duration + settings.ObstacleMargin)
            {
                Debug.LogWarning("Scoop movement timed out before reaching its target pose.", receiver);
                Cancel();
                return false;
            }
            // Save this frame's endpoint for the check after Grab resolves collisions.
            goal = step < frames.Length ? targets[step] : carry;
            float progress = Mathf.Clamp01((Time.time - started) / duration);
            if (step >= frames.Length || frames[step].Easing == ScoopEasing.Smooth)
                progress = Mathf.SmoothStep(0f, 1f, progress);
            pose = new Pose(Vector3.Lerp(from.position, goal.position, progress),
                Quaternion.Slerp(from.rotation, goal.rotation, progress));
            if (visual != null)
                visual.localScale = Vector3.Lerp(fromScale, scales[step], progress);
            return true;
        }

        /// <summary>Advances after the container reaches its target and the segment time has passed.</summary>
        /// <param name="pose">Actual body pose after Grab resolves world collisions.</param>
        internal void Reached(Pose pose)
        {
            if (!Active || Time.time - started < Duration() || (pose.position - goal.position).sqrMagnitude > 0.0004f
                || Quaternion.Angle(pose.rotation, goal.rotation) > 2f)
                return;
            // Stop the run if the selected fill step cannot transfer the reserved stock.
            if (step == commitStep && !Commit())
            {
                Cancel();
                return;
            }
            from = pose;
            fromScale = scales[step];
            started = Time.time;
            if (++step >= targets.Length)
                Finish();
        }

        /// <summary>Gets the duration of the active keyframe or return segment.</summary>
        /// <returns>Seconds for this segment, measured in game time.</returns>
        private float Duration()
        {
            return step < frames.Length ? frames[step].Duration : settings.ReturnDuration;
        }

        #endregion

        #region Completion

        /// <summary>Moves reserved stock into the container once and sends completion signals.</summary>
        /// <returns>True when the transfer has already succeeded or succeeds now.</returns>
        private bool Commit()
        {
            if (committed)
                return true;
            if (!Active || source == null || receiver == null)
                return false;
            // Notify flag listeners after both the supply and the container counts have changed.
            using (source.Item.Identity.GroupChanges())
            using (receiver.Item.Identity.GroupChanges())
            {
                int amount = source.CommitScoop(receiver, output);
                if (amount <= 0)
                    return false;
                committed = true;
                receiver.CommitScoop(amount);
            }
            if (source != null)
                source.Signal(InteractionMoment.Completed);
            if (receiver != null)
                receiver.Signal(InteractionMoment.Completed);
            return true;
        }

        /// <summary>Stops movement and restores the original scale if filling has yet to happen.</summary>
        internal void Cancel()
        {
            if (!Active)
                return;
            if (!committed && visual != null)
                visual.localScale = initialScale;
            Finish();
        }

        /// <summary>Releases the supply, container and Grab so normal carry can resume.</summary>
        private void Finish()
        {
            if (!Active)
                return;
            Active = false;
            if (source != null)
                source.ReleaseScoop(receiver);
            if (receiver != null)
                receiver.EndScoop();
            if (grab != null)
                grab.EndScoop();
        }

        #endregion

        #endregion
    }
}
