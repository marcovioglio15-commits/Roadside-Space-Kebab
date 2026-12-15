namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Lets callers adjust directional panning on a voice that supports it.</summary>
    public interface ISpatialAudioVoice
    {
        #region Methods

        /// <summary>Sets panning now or queues it while the voice starts.</summary>
        /// <param name="blend">Zero for centered audio. One for full directional panning.</param>
        /// <returns>True if the voice accepts the setting.</returns>
        bool SetSpatialBlend(float blend);

        #endregion
    }
}
