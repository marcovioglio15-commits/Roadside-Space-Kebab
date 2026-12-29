namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Exposes the default stations in the order a radio plays them.</summary>
    public interface IRadioChannelSource
    {
        /// <summary>Number of configured stations, including any Off entry.</summary>
        int DefaultChannelCount { get; }

        /// <summary>Reads the display name for a configured station.</summary>
        /// <param name="index">Zero-based index in playback order.</param>
        /// <returns>The configured station name.</returns>
        string GetDefaultChannelName(int index);
    }
}
