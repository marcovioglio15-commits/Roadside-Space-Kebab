using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Lets a component such as Degradation react to the impulse from a tool hit.</summary>
    public interface IPlayerToolImpactReceiver
    {
        #region Methods

        #region Playback

        /// <summary>Receives the impulse that remains after the weapon's filters and falloff.</summary>
        /// <param name="impulse">Equivalent impulse in newton-seconds.</param>
        void ReceiveToolImpact(float impulse);

        #endregion

        #endregion
    }
}
