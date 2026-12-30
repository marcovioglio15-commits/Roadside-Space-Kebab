using System.Collections.Generic;
using CatOnASkateboard.TweeningStudio;
using UnityEngine;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Samples a state tween relative to the menu's resting pose.</summary>
    internal sealed class MenuTweenRun
    {
        #region Fields

        private readonly Dictionary<TweenPreset, TweenPlayback> cached = new Dictionary<TweenPreset, TweenPlayback>();
        private TweenPlayback run;
        private RectTransform target;
        private Vector3 positionOffset;
        private Vector3 scaleOffset;
        private Quaternion rotationOffset;
        private Vector3 lastPositionOffset;
        private Vector3 lastScaleOffset;
        private Quaternion lastRotationOffset = Quaternion.identity;

        #endregion

        #region Properties

        /// <summary>Whether the current menu state has a bound tween.</summary>
        internal bool Active => run != null;
        /// <summary>Duration of the current menu transition.</summary>
        internal float Duration => run != null ? run.Duration : 0f;

        #endregion

        #region Methods

        /// <summary>Captures the start pose and the correction needed for an interrupted transition.</summary>
        /// <param name="motionTarget">Existing button or its content.</param>
        /// <param name="preset">Optional Tween Preset assigned to the state.</param>
        /// <param name="position">Resting local position.</param>
        /// <param name="rotation">Resting local orientation.</param>
        /// <param name="scale">Resting local scale.</param>
        internal void Begin(RectTransform motionTarget, TweenPreset preset, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            run?.Stop(TweenStop.KeepPose);
            run = null;
            lastPositionOffset = lastScaleOffset = Vector3.zero;
            lastRotationOffset = Quaternion.identity;
            if (target != motionTarget)
            {
                cached.Clear();
                target = motionTarget;
            }
            if (preset == null)
                return;
            if (!cached.TryGetValue(preset, out run))
            {
                if (!MenuValidation.TryValidateTween(preset, out string warning)
                    || !TweenPlayback.TryBind(preset, slot => target, out run, out warning))
                {
                    Debug.LogWarning(warning, target);
                    return;
                }
                cached.Add(preset, run);
            }

            Vector3 from = target.localPosition;
            Quaternion facing = target.localRotation;
            Vector3 size = target.localScale;
            target.SetLocalPositionAndRotation(position, rotation);
            target.localScale = scale;
            run.Capture();
            run.Sample(0f);
            positionOffset = Vector3.zero;
            rotationOffset = Quaternion.identity;
            scaleOffset = Vector3.zero;
            foreach (TweenTrack track in preset.Tracks)
                switch (track.Channel)
                {
                    case TweenChannel.Position:
                        positionOffset += Mask(from - target.localPosition, track.Axes);
                        break;
                    case TweenChannel.Rotation:
                        rotationOffset = facing * Quaternion.Inverse(target.localRotation);
                        break;
                    case TweenChannel.Scale:
                        scaleOffset += Mask(size - target.localScale, track.Axes);
                        break;
                }
            target.SetLocalPositionAndRotation(from, facing);
            target.localScale = size;
        }

        /// <summary>Removes the previous interruption offset before any Animation Clip samples.</summary>
        internal void RemoveOffset()
        {
            if (run == null || target == null)
                return;
            target.localPosition -= lastPositionOffset;
            target.localRotation = Quaternion.Inverse(lastRotationOffset) * target.localRotation;
            target.localScale -= lastScaleOffset;
        }

        /// <summary>Applies the requested sample and eases out any interruption offset.</summary>
        /// <param name="fraction">Time or pulse progress inside the tween.</param>
        /// <param name="pulse">Whether the run repeats between its two endpoints.</param>
        internal void Sample(float fraction, bool pulse)
        {
            if (run == null || target == null)
                return;
            run.Sample(run.Duration * fraction);
            float remaining = pulse ? 0f : 1f - Mathf.SmoothStep(0f, 1f, fraction);
            lastPositionOffset = positionOffset * remaining;
            lastScaleOffset = scaleOffset * remaining;
            lastRotationOffset = Quaternion.Slerp(Quaternion.identity, rotationOffset, remaining);
            target.localPosition += lastPositionOffset;
            target.localRotation = lastRotationOffset * target.localRotation;
            target.localScale += lastScaleOffset;
        }

        /// <summary>Limits a correction to the axes the assigned track drives.</summary>
        /// <param name="value">Offset between the current button pose and tween start.</param>
        /// <param name="axes">Axes controlled by the track.</param>
        /// <returns>Offset for the driven axes.</returns>
        private static Vector3 Mask(Vector3 value, TweenAxes axes)
        {
            return new Vector3((axes & TweenAxes.X) != 0 ? value.x : 0f, (axes & TweenAxes.Y) != 0 ? value.y : 0f,
                (axes & TweenAxes.Z) != 0 ? value.z : 0f);
        }

        #endregion
    }
}
