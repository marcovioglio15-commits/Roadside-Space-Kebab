using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Uses the same timing and path curves for visitor movement and editor guides.</summary>
    internal static class SpawnFlowPathSampling
    {
        #region Methods
        #region Sampling

        /// <summary>Adds all wait and travel times to find the full path length in time.</summary>
        /// <param name="path">Path whose keyframes passed validation.</param>
        /// <returns>Seconds of game time to reach the final pose.</returns>
        internal static float Duration(SpawnFlowAnimation path)
        {
            if (path.Tween != null)
                return path.Tween.Duration;
            float duration = 0f;
            // Include the delay before each move as well as the move itself.
            foreach (SpawnFlowKeyframe frame in path.Keyframes)
                duration += frame.Delay + frame.Duration;
            return duration;
        }

        /// <summary>Finds how fast the visitor should keep moving when it passes this keyframe.</summary>
        /// <param name="path">Visitor's arrival or departure path.</param>
        /// <param name="index">Index of the keyframe at the end of the current move.</param>
        /// <param name="start">Position preceding this segment, in path coordinates.</param>
        /// <returns>Velocity in path units per second, or zero if the visitor must stop there.</returns>
        internal static Vector3 ExitVelocity(SpawnFlowAnimation path, int index, Vector3 start)
        {
            // Only Continuous mode can carry movement across a keyframe.
            if (path.Interpolation != SpawnFlowInterpolation.Continuous || index + 1 >= path.Keyframes.Length)
                return Vector3.zero;
            SpawnFlowKeyframe current = path.Keyframes[index];
            SpawnFlowKeyframe next = path.Keyframes[index + 1];
            Vector3 incoming = current.Pose.Position - start;
            Vector3 outgoing = next.Pose.Position - current.Pose.Position;
            if (current.Duration <= 0f || next.Duration <= 0f || next.Delay > 0f
                || incoming.sqrMagnitude < 0.000001f || outgoing.sqrMagnitude < 0.000001f
                || Vector3.Dot(incoming, outgoing) < 0f)
                return Vector3.zero;
            // Limit the speed at the join so a long move cannot pull a short move backward.
            return Vector3.ClampMagnitude((next.Pose.Position - start) / (current.Duration + next.Duration),
                2f * Mathf.Min(incoming.magnitude / current.Duration, outgoing.magnitude / next.Duration));
        }

        /// <summary>Finds the position inside one move using the chosen curve.</summary>
        /// <param name="mode">Position interpolation selected for the path.</param>
        /// <param name="start">Previous keyframe position.</param>
        /// <param name="end">Current destination.</param>
        /// <param name="entryVelocity">Shared velocity from the preceding segment.</param>
        /// <param name="exitVelocity">Shared velocity into the following segment.</param>
        /// <param name="duration">Travel time for this segment.</param>
        /// <param name="amount">Normalized segment progress.</param>
        /// <returns>Position along the move in path coordinates.</returns>
        internal static Vector3 Position(SpawnFlowInterpolation mode, Vector3 start, Vector3 end,
            Vector3 entryVelocity, Vector3 exitVelocity, float duration, float amount)
        {
            // Continuous mode gives neighbouring moves the same speed at their join.
            switch (mode)
            {
                case SpawnFlowInterpolation.Linear:
                    return Vector3.LerpUnclamped(start, end, amount);
                case SpawnFlowInterpolation.Continuous:
                    float squared = amount * amount;
                    float cubed = squared * amount;
                    return (2f * cubed - 3f * squared + 1f) * start + (cubed - 2f * squared + amount) * duration * entryVelocity
                        + (-2f * cubed + 3f * squared) * end + (cubed - squared) * duration * exitVelocity;
                default:
                    return Vector3.LerpUnclamped(start, end, Mathf.SmoothStep(0f, 1f, amount));
            }
        }

        #endregion
        #endregion
    }
}
