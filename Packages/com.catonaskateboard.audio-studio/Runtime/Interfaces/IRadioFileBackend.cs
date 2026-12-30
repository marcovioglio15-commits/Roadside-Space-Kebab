using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Lets a radio stream a player's local audio files through the active audio backend.</summary>
    public interface IRadioFileBackend
    {
        #region Properties

        /// <summary>Whether the audio backend has loaded the routing needed to start a local station.</summary>
        bool RadioFilesReady { get; }

        #endregion

        #region Methods

        /// <summary>Starts or queues a track on the player's radio.</summary>
        /// <param name="path">Absolute path discovered in the local radio folder.</param>
        /// <param name="source">World-space radio emitter.</param>
        /// <param name="radius">Distance in metres where the track becomes inaudible.</param>
        /// <param name="spatialBlend">Panning strength from zero to one.</param>
        /// <returns>Voice to stop on a station change, or null if the request could not be opened.</returns>
        IAudioVoice PlayRadioFile(string path, Transform source, float radius, float spatialBlend);

        #endregion
    }
}
