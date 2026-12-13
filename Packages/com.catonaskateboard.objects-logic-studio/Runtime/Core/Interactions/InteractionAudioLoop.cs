using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps one sound playing for an ongoing interaction, such as spraying.</summary>
    internal sealed class InteractionAudioLoop
    {
        #region State

        private IAudioVoice voice;
        private float retry;

        #endregion

        #region Methods
        #region Playback

        /// <summary>Restarts a finished sound while the interaction runs and waits one second if no voice was available.</summary>
        /// <param name="active">Whether the process is currently producing its audible effect.</param>
        /// <param name="key">Audio Studio key available for this process.</param>
        /// <param name="source">Emitter that the voice follows.</param>
        internal void Tick(bool active, string key, Transform source)
        {
            if (!active)
            {
                Stop();
                return;
            }
            if (Time.timeScale <= 0f || voice != null && voice.IsPlaying || Time.unscaledTime < retry)
                return;
            voice = StudioAudio.Play(key, source);
            retry = Time.unscaledTime + (voice == null ? 1f : 0f);
        }

        /// <summary>Stops the current voice and clears the retry timer.</summary>
        internal void Stop()
        {
            voice?.Stop();
            voice = null;
            retry = 0f;
        }

        #endregion
        #endregion
    }
}
