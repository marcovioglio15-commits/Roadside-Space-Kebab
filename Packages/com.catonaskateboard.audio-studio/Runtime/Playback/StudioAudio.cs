using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Passes sound requests to the audio component installed by the scene.</summary>
    public static class StudioAudio
    {
        #region Properties

        /// <summary>Active scene audio backend. Requests return null while this is unset.</summary>
        public static IStudioAudioBackend Backend { get; set; }

        #endregion

        #region Methods
        #region Playback

        /// <summary>Asks the scene to restart its track when a day begins, even if the scene stays loaded.</summary>
        public static void RestartMusic()
        {
            if (Backend is IStudioMusicBackend music)
                music.RestartMusic();
        }

        /// <summary>Lets a radio take over scene music or give it back.</summary>
        /// <param name="owner">Radio asking to control music.</param>
        /// <param name="active">True while the radio controls music, including on Off.</param>
        public static void SetLocalMusicOwner(Object owner, bool active)
        {
            if (Backend is IStudioMusicBackend music)
                music.SetLocalMusicOwner(owner, active);
        }

        /// <summary>Plays at a fixed point, such as the last position of an item that was consumed.</summary>
        /// <param name="key">Audio Preset event key.</param>
        /// <param name="position">World position to play from.</param>
        /// <returns>Voice to control, or null if audio cannot play.</returns>
        public static IAudioVoice PlayAt(string key, Vector3 position)
        {
            return Backend?.Play(key, null, position, null, null, 0f);
        }

        /// <summary>Requests a sound with a numeric parameter already set for its first frame.</summary>
        /// <param name="key">Audio Preset event key.</param>
        /// <param name="source">Moving emitter.</param>
        /// <param name="parameter">Exact local parameter name.</param>
        /// <param name="value">Initial parameter value.</param>
        /// <param name="radius">Optional distance in metres where playback becomes silent.</param>
        /// <returns>Voice to control, or null if audio cannot play.</returns>
        public static IAudioVoice Play(string key, Transform source, string parameter, float value, float radius = 0f)
        {
            // Include the radio channel in the queued request so the right track starts after bank loading.
            return Backend?.Play(key, source, source != null ? source.position : Vector3.zero, parameter, null, radius, value);
        }

        /// <summary>Requests a sound at an emitter, with an optional label for the event parameter.</summary>
        /// <param name="key">Audio Preset event key.</param>
        /// <param name="source">Emitter followed until destroyed.</param>
        /// <param name="parameter">Optional local parameter name.</param>
        /// <param name="label">Parameter label from the sound project.</param>
        /// <param name="radius">Optional distance in metres where playback becomes silent.</param>
        /// <returns>Voice to control, or null if the backend skips the request or is unavailable.</returns>
        public static IAudioVoice Play(string key, Transform source, string parameter = null, string label = null, float radius = 0f)
        {
            return Backend?.Play(key, source, source != null ? source.position : Vector3.zero, parameter, label, radius);
        }

        /// <summary>Clears stale adapters before Play when domain reload is disabled.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Backend = null;
        }

        #endregion
        #endregion
    }
}
