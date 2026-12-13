using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Lets callers check, update or stop one sound.</summary>
    public interface IAudioVoice
    {
        #region Properties

        /// <summary>True while the voice is queued, paused or playing.</summary>
        bool IsPlaying { get; }

        #endregion

        #region Methods

        #region Playback

        /// <summary>Changes the parameter the caller chose when starting the voice.</summary>
        /// <param name="value">Finite value to apply now or when the voice starts.</param>
        /// <returns>True if the voice can apply or queue the value.</returns>
        bool SetParameter(float value);
        /// <summary>Stops the sound or cancels it if it is still queued.</summary>
        void Stop();

        #endregion

        #endregion
    }
}
