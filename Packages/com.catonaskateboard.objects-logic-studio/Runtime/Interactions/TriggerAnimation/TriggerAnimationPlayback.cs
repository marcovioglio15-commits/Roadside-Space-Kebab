using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tracks the animation requested by Eject until it reaches the required pose or is cancelled.</summary>
    internal sealed class TriggerAnimationPlayback
    {
        #region State

        private readonly ObjectTriggerAnimation source;
        private readonly bool waitForReturn;
        private readonly bool holdEndpoint;
        private readonly float duration;
        private float elapsed;
        private bool completed;
        private bool cancelled;
        private bool released;

        #endregion

        #region Properties

        /// <summary>Whether the requested movement has finished and the source is still active.</summary>
        internal bool Completed => completed && !Cancelled;
        /// <summary>Whether disabling, destruction or a reset invalidated this request.</summary>
        internal bool Cancelled => cancelled || source == null || !source.isActiveAndEnabled;
        /// <summary>Whether Eject still holds a live request for this animation.</summary>
        internal bool available => !released && !Cancelled;
        /// <summary>Whether Eject can use the completed pose for its effect.</summary>
        internal bool AwaitingEffect => Completed && available;
        /// <summary>Whether Eject is holding the first endpoint before a return.</summary>
        internal bool HoldEndpoint => holdEndpoint && available;
        /// <summary>Fraction of this request's movement and return time already spent.</summary>
        internal float Progress => Completed ? 1f : duration > 0f ? Mathf.Clamp01(elapsed / duration) : 0f;
        /// <summary>Animation that holds the item's reservation during Eject.</summary>
        internal ObjectTriggerAnimation Source => source;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Starts tracking the requested movement and any included return.</summary>
        /// <param name="source">Animation that advances and completes the request.</param>
        /// <param name="waitForReturn">Whether a scheduled automatic return must also finish.</param>
        /// <param name="holdEndpoint">Whether the animation must stay at its first endpoint for a later forced return.</param>
        internal TriggerAnimationPlayback(ObjectTriggerAnimation source, bool waitForReturn, bool holdEndpoint)
        {
            this.source = source;
            this.waitForReturn = waitForReturn;
            this.holdEndpoint = holdEndpoint;
            duration = source.Settings.Duration + (waitForReturn && source.Settings.AutoReturn
                ? source.Settings.ReturnDelay + source.Settings.AutoReturnDuration : 0f);
        }

        /// <summary>Counts time spent advancing the active request.</summary>
        /// <param name="deltaTime">Game time used by this animation update.</param>
        internal void Advance(float deltaTime)
        {
            if (!completed && !Cancelled)
                elapsed += deltaTime;
        }

        /// <summary>Marks the request complete unless it still needs its automatic return.</summary>
        /// <param name="returnPending">Whether the animation still plans to return.</param>
        internal void Complete(bool returnPending)
        {
            completed = !waitForReturn || !returnPending;
        }

        /// <summary>Cancels the request and releases the hold on the animation.</summary>
        internal void Cancel()
        {
            cancelled = true;
            released = true;
            if (source != null)
                source.ReleaseRequest(this, holdEndpoint);
        }

        /// <summary>Gives up the request so the animation can resume its normal return.</summary>
        internal void Release()
        {
            released = true;
            if (source != null)
                source.ReleaseRequest(this, false);
        }

        /// <summary>Asks the animation to return after the Eject effect has finished.</summary>
        internal void Return()
        {
            released = true;
            if (!Cancelled)
                source.ReleaseRequest(this, true);
        }

        #endregion

        #endregion
    }
}
