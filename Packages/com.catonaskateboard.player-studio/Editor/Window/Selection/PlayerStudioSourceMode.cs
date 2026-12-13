namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Sets which preset opens the Player Studio session.</summary>
    internal enum PlayerStudioSourceMode
    {
        /// <summary>Opens a Body preset on its own.</summary>
        Body,

        /// <summary>Opens a master and follows its assigned module presets.</summary>
        Master
    }
}
