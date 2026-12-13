using System;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Calculates the weights shared by smooth look and smooth camera following.</summary>
    internal static class PlayerCameraDamping
    {
        #region Methods

        #region Integration

        /// <summary>Weights the previous target and its movement over this frame.</summary>
        /// <param name="interval">Frame time scaled by the damping response.</param>
        /// <param name="targetWeight">How much of the remaining gap to the old target to close.</param>
        /// <param name="motionWeight">How much of the target's movement this frame to follow.</param>
        public static void GetWeights(double interval, out float targetWeight, out float motionWeight)
        {
            // Use a series at very small steps to keep precision near zero.
            if (interval < 0.001d)
            {
                targetWeight = (float)(interval * (1d - interval * (0.5d - interval / 6d)));
                motionWeight = (float)(interval * (0.5d - interval * (1d / 6d - interval / 24d)));
                return;
            }

            double response = 1d - Math.Exp(-interval);
            targetWeight = (float)response;
            motionWeight = (float)(1d - response / interval);
        }

        #endregion

        #endregion
    }
}
