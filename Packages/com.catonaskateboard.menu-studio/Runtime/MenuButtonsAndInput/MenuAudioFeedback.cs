using UnityEngine;

namespace CatOnASkateboard.MenuStudio
{
    /// <summary>Plays one focus or confirm sound per frame for a button or Settings control.</summary>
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
            // Following the pointer can also raise a selection event for this control.
            pointerInside = true;
            Focus(host, key);
        }

        /// <summary>Allows subsequent controller selection to produce its own focus cue.</summary>
        public void Exit()
        {
            pointerInside = false;
        }

        /// <summary>Plays navigation focus when selection did not originate from hover.</summary>
        /// <param name="host">Menu receiving feedback.</param>
        /// <param name="key">Optional per-control override.</param>
        public void Select(MenuHost host, string key = null)
        {
            if (!pointerInside)
                Focus(host, key);
        }

        /// <summary>Requests the confirm sound before a click can close the current page.</summary>
        /// <param name="host">Menu receiving feedback.</param>
        /// <param name="key">Optional per-control override.</param>
        public void Confirm(MenuHost host, string key = null)
        {
            // Pointer, keyboard and onClick handlers can request the same sound in one frame.
            if (host == null || confirmFrame == Time.frameCount)
                return;
            confirmFrame = Time.frameCount;
            host.RequestAudioCue(MenuAudioCue.Confirm, key);
        }

        /// <summary>Clears hover when the page closes.</summary>
        public void Reset()
        {
            // Keep the frame counters in case a callback reopens the page immediately.
            pointerInside = false;
        }

        /// <summary>Requests focus feedback once in the current frame.</summary>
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
