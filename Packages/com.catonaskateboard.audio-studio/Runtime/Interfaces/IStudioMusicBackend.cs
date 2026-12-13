using UnityEngine;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Lets the day flow restart scene music and lets a local radio take it over.</summary>
    public interface IStudioMusicBackend
    {
        #region Methods

        #region Playback

        /// <summary>Starts the scene track again. Sound effects keep playing.</summary>
        void RestartMusic();
        /// <summary>Suppresses the scene track while a local radio controls music, including on its Off channel.</summary>
        /// <param name="owner">Radio claiming or releasing music.</param>
        /// <param name="active">True while the radio controls music.</param>
        void SetLocalMusicOwner(Object owner, bool active);

        #endregion

        #endregion
    }
}
