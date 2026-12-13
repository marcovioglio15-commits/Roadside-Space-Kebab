using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Lets a gravity field tell the player motor which bodies it is keeping in suspension.</summary>
    public interface IPlayerSuspensionSource
    {
        #region Methods

        /// <summary>Checks whether the player touched a body held by this gravity source.</summary>
        /// <param name="body">Rigidbody hit by the CharacterController.</param>
        /// <returns>True if this source currently suspends the body.</returns>
        bool IsBodySuspended(Rigidbody body);

        #endregion
    }
}
