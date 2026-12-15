using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Queues cursor hits until their travel time ends, even after the player changes slots.</summary>
    internal sealed class PlayerToolCursorTravel
    {
        #region State

        private readonly List<(PlayerToolHit Hit, int Layers, double Arrival)> pending =
            new List<(PlayerToolHit, int, double)>();

        #endregion

        #region Methods

        #region Playback

        /// <summary>Queues a hit using scaled time so travel pauses with gameplay.</summary>
        /// <param name="hit">Original cursor contact and firing context.</param>
        /// <param name="layers">Layer mask used when firing the shot.</param>
        /// <param name="delay">Flight duration in seconds.</param>
        internal void Add(PlayerToolHit hit, int layers, float delay)
        {
            // Shots in a burst can arrive in a different order from emission.
            double arrival = Time.timeAsDouble + delay;
            int index = pending.Count;
            while (index > 0 && pending[index - 1].Arrival > arrival)
                index--;
            pending.Insert(index, (hit, layers, arrival));
        }

        /// <summary>Delivers arrived hits before the next shots are fired.</summary>
        /// <param name="now">Current scaled time.</param>
        /// <param name="runtime">Tool runtime responsible for resolving the hit.</param>
        internal void Advance(double now, PlayerToolRuntime runtime)
        {
            // Take the hit out of the list before a callback can clear the tool's state.
            while (pending.Count > 0 && pending[0].Arrival <= now)
            {
                (PlayerToolHit hit, int layers, _) = pending[0];
                pending.RemoveAt(0);
                runtime.ResolveCursorImpact(hit, layers);
            }
        }

        /// <summary>Clears pending hits when the tool runtime is stopped.</summary>
        internal void Clear()
        {
            pending.Clear();
        }

        #endregion

        #endregion
    }
}

