using System;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Reuses timed tool effects and returns them when their lifetime ends.</summary>
    internal sealed class PlayerToolEffectPool : IDisposable
    {
        #region State

        private readonly PlayerToolVisualPool visuals;
        private readonly double[] deadlines;
        private readonly float lifetime;
        private int active;
        private bool disposed;

        #endregion

        #region Properties

        /// <summary>Effect bounds used to test impact placement.</summary>
        internal Bounds Envelope => visuals.Envelope;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Sets the shared playback duration for the effects in this pool.</summary>
        /// <param name="pool">Owned visual instances.</param>
        /// <param name="capacity">Validated number of pooled instances.</param>
        /// <param name="duration">Scaled lifetime of each burst.</param>
        internal PlayerToolEffectPool(PlayerToolVisualPool pool, int capacity, float duration)
        {
            visuals = pool;
            deadlines = new double[capacity];
            lifetime = duration;
        }

        /// <summary>Releases these effect instances when the tool runtime stops.</summary>
        public void Dispose()
        {
            disposed = true;
            visuals.Dispose();
        }

        #endregion

        #region Playback

        /// <summary>Plays a burst, recycling the oldest one if the pool is full.</summary>
        /// <param name="position">Final world position.</param>
        /// <param name="rotation">Final world orientation.</param>
        /// <param name="scale">Scale applied on top of the effect's saved size.</param>
        /// <param name="parent">Optional arm or muzzle transform followed for the effect lifetime.</param>
        internal void Emit(Vector3 position, Quaternion rotation, float scale = 1f, Transform parent = null)
        {
            if (disposed)
                return;
            // All bursts have the same lifetime, so the earliest deadline is the oldest burst.
            if (!visuals.HasSpace)
            {
                int oldest = 0;
                for (int index = 1; index < deadlines.Length; index++)
                    if (deadlines[index] < deadlines[oldest])
                        oldest = index;
                visuals.Return(oldest);
            }
            else
                active++;
            int slot = visuals.Rent(position, rotation, scale, parent);
            deadlines[slot] = Time.timeAsDouble + lifetime;
        }

        /// <summary>Returns bursts whose playback time has ended.</summary>
        /// <param name="now">Scaled frame time.</param>
        internal void Advance(double now)
        {
            if (disposed || active == 0)
                return;
            // Use each burst's own start time to track short lifetimes.
            for (int index = 0; index < deadlines.Length; index++)
                if (deadlines[index] > 0d && deadlines[index] <= now)
                {
                    deadlines[index] = 0d;
                    visuals.Return(index);
                    active--;
                }
        }

        #endregion

        #endregion
    }
}
