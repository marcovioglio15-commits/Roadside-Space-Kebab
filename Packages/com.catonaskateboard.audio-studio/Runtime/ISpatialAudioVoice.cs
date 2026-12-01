namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Optionally exposes spatial panning control independently of event parameters.</summary>
    public interface ISpatialAudioVoice
    {
        #region Methods

        /// <summary>Sets panning strength on this voice, including requests waiting for bank startup.</summary>
        /// <param name="blend">Zero for centered playback; one for full spatial panning.</param>
        /// <returns>True when a finite blend from zero to one is accepted.</returns>
        bool SetSpatialBlend(float blend);

        #endregion
    }
}
