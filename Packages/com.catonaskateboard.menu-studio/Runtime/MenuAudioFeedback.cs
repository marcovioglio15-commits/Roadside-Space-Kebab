using UnityEngine;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Shares event-driven audio feedback between buttons and settings controls.</summary>
    internal sealed class MenuAudioFeedback
    {
        #region Fields
        private bool pointerInside;
        private int focusFrame = -1;
        private int confirmFrame = -1;
        #endregion

        #region Methods
        #region Feedback
        /// <summary>Plays pointer focus once even when hover also changes navigation selection.</summary>
        /// <param name="host">Menu receiving feedback.</param>
        /// <param name="key">Optional per-control override.</param>
        public void Enter(MenuHost host, string key = null)
        {
            // Pointer ownership suppresses the matching uGUI selection callback.
            pointerInside = true;
            Focus(host, key);
        }

        /// <summary>Allows subsequent controller selection to produce its own focus cue.</summary>
        public void Exit()
        {
            // No polling is needed when the pointer leaves a control.
            pointerInside = false;
        }

        /// <summary>Plays navigation focus when selection did not originate from hover.</summary>
        /// <param name="host">Menu receiving feedback.</param>
        /// <param name="key">Optional per-control override.</param>
        public void Select(MenuHost host, string key = null)
        {
            // A click on the currently hovered control must not repeat its focus cue.
            if (!pointerInside)
                Focus(host, key);
        }

        /// <summary>Emits one confirmation before callbacks can close the current page.</summary>
        /// <param name="host">Menu receiving feedback.</param>
        /// <param name="key">Optional per-control override.</param>
        public void Confirm(MenuHost host, string key = null)
        {
            // Native click and the programmatic onClick fallback can share one frame.
            if (host == null || confirmFrame == Time.frameCount)
                return;
            confirmFrame = Time.frameCount;
            host.RequestAudioCue(MenuAudioCue.Confirm, key);
        }

        /// <summary>Clears pointer ownership when a page closes.</summary>
        public void Reset()
        {
            // Retain frame guards across immediate close/reopen callbacks.
            pointerInside = false;
        }

        /// <summary>Coalesces focus notifications caused by the same input event.</summary>
        /// <param name="host">Menu receiving feedback.</param>
        /// <param name="key">Optional per-control override.</param>
        private void Focus(MenuHost host, string key)
        {
            // uGUI may dispatch pointer enter and selection in either order.
            if (host == null || focusFrame == Time.frameCount)
                return;
            focusFrame = Time.frameCount;
            host.RequestAudioCue(MenuAudioCue.Focus, key);
        }
        #endregion
        #endregion
    }
}
