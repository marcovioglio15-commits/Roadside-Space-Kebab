using System;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.TweeningStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Returns an active or inactive scene animation to its starting pose between days.</summary>
    internal sealed class TriggerAnimationReset : IDisposable
    {
        #region State

        private readonly ObjectTriggerAnimation source;
        private readonly Transform target;
        private readonly ObjectItem item;
        private readonly PlayerToolPose destination;
        private readonly TransformRotationDirection direction;
        private readonly float duration;
        private PlayerToolPose from;
        private float elapsed;
        private bool started;
        private bool completed;
        private bool disposed;
        private readonly TweenPlayback tween;
        private readonly float tweenStart;
        private readonly float tweenEnd;

        #endregion

        #region Properties

        /// <summary>Whether the reset still needs to acquire or move its target.</summary>
        internal bool IsRunning => !completed && !disposed && source != null && target != null;

        #endregion

        #region Methods
        #region Playback

        /// <summary>Saves the destination and return timing for the reset.</summary>
        /// <param name="source">Animation held until the day transition releases the reset.</param>
        /// <param name="target">Transform to reset, including one in an inactive hierarchy.</param>
        internal TriggerAnimationReset(ObjectTriggerAnimation source, Transform target)
        {
            this.source = source;
            this.target = target;
            item = source.Item;
            destination = source.Settings.StartAtB ? source.Settings.StateB : source.Settings.StateA;
            direction = source.Settings.AutoReturnRotation;
            duration = source.Settings.AutoReturnDuration;
            if (source.TryBindTween(target, out tween))
            {
                tweenStart = source.TweenProgress * tween.Duration;
                tweenEnd = source.Settings.StartAtB ? tween.Duration : 0f;
            }
        }

        /// <summary>Moves the target back to its starting pose as part of the day transition.</summary>
        /// <param name="deltaTime">Game time supplied by the day manager.</param>
        /// <returns>True after arrival, or when destruction or consumption removes the target.</returns>
        internal bool Tick(float deltaTime)
        {
            if (!IsRunning || item == null || item.IsConsumed)
                return true;
            if (deltaTime <= 0f)
                return false;
            // Wait for active targets to be free. Inactive items can reset directly.
            if (item.isActiveAndEnabled && (target == item.transform && item.IsCarried
                || !item.IsOwnedBy(source) && !item.Acquire(source, target == item.transform ? InteractionChannels.Grab : InteractionChannels.None)))
                return false;
            if (!started)
            {
                from = PlayerToolPose.Read(target);
                PlayerToolPose endpoint = source.IsAtB ? source.Settings.StateB : source.Settings.StateA;
                if (Quaternion.Angle(Quaternion.Euler(from.Rotation), Quaternion.Euler(endpoint.Rotation)) < 0.001f)
                    from.Rotation = endpoint.Rotation;
                started = true;
                tween?.Capture();
                // Skip the move when the target already matches the starting pose.
                completed = tween != null ? Mathf.Approximately(tweenStart, tweenEnd)
                    : (from.Position - destination.Position).sqrMagnitude < 0.00000001f
                    && (from.Scale - destination.Scale).sqrMagnitude < 0.00000001f
                    && Quaternion.Angle(Quaternion.Euler(from.Rotation), Quaternion.Euler(destination.Rotation)) < 0.001f;
            }
            elapsed += deltaTime;
            completed |= elapsed >= duration;
            if (completed)
            {
                if (tween != null)
                    tween.Sample(tweenEnd);
                else
                    destination.Apply(target);
                item.Release(source);
                source.CompleteReset(this);
            }
            else if (tween != null)
                tween.Sample(Mathf.Lerp(tweenStart, tweenEnd, elapsed / duration));
            else
                PlayerToolPose.Interpolate(from, destination, Mathf.SmoothStep(0f, 1f, elapsed / duration), direction).Apply(target);
            return completed;
        }

        /// <summary>Releases the reset and leaves the target at its current pose if interrupted.</summary>
        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            completed = true;
            if (item != null && source != null)
                item.Release(source);
            if (source != null)
                source.ReleaseReset(this);
        }

        #endregion
        #endregion
    }
}
