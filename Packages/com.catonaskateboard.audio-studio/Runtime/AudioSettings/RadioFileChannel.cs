using System.Collections.Generic;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>One station made from local audio files in playback order.</summary>
    public sealed class RadioFileChannel
    {
        #region Properties

        /// <summary>Stable folder or loose-file station identifier.</summary>
        public string Id { get; }
        /// <summary>Name shown in the scan results.</summary>
        public string Name { get; }
        /// <summary>Absolute paths of the tracks on the station.</summary>
        public IReadOnlyList<string> Tracks { get; }

        #endregion

        #region Methods

        /// <summary>Creates a station from a nonempty list of tracks.</summary>
        /// <param name="id">Stable identifier within the radio library.</param>
        /// <param name="name">Name shown to the player.</param>
        /// <param name="tracks">Tracks in playback order.</param>
        internal RadioFileChannel(string id, string name, List<string> tracks)
        {
            Id = id;
            Name = name;
            Tracks = tracks.AsReadOnly();
        }

        #endregion
    }
}
