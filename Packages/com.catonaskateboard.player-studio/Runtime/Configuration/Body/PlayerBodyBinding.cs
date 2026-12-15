namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Chooses how the player uses the Body preset.</summary>
    public enum PlayerBodyBinding
    {
        /// <summary>Reads the dimensions for player systems that need the Body values.</summary>
        ConfigurationOnly,

        /// <summary>Also sets the size of the assigned CharacterController.</summary>
        CharacterController
    }
}
