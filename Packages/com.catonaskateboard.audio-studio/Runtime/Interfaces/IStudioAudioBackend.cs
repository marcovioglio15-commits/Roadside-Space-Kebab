using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Handles sound requests sent by gameplay through StudioAudio.</summary>
    public interface IStudioAudioBackend
    {
        #region Methods

        #region Playback

        /// <summary>Requests a sound by key, with an optional event parameter.</summary>
        /// <param name="key">Key in the project's Audio Preset.</param>
        /// <param name="source">Optional moving emitter.</param>
        /// <param name="position">World position to use when no emitter is available.</param>
        /// <param name="parameter">Optional local parameter name.</param>
        /// <param name="label">FMOD label to set on the parameter.</param>
        /// <param name="radius">Distance in metres where a local voice becomes silent, or zero to use the event's normal mix.</param>
        /// <param name="value">Optional numeric value used instead of a parameter label.</param>
        /// <returns>Voice to control, or null if the request was skipped.</returns>
        IAudioVoice Play(string key, Transform source, Vector3 position, string parameter, string label, float radius, float? value = null);

        #endregion

        #endregion
    }
}
