using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Spreads overlapping slice pieces before the hand carries them as one body.</summary>
    internal static class SliceCarryLayout
    {
        #region Methods
        #region Placement

        /// <summary>Places each piece without moving the earlier ones.</summary>
        /// <param name="parts">Slices with active copies of their colliders.</param>
        /// <param name="count">Number of pieces ready to place.</param>
        internal static void Arrange(SliceCarryPart[] parts, int count)
        {
            // Leave the first piece in place. Move later pieces only if they overlap.
            for (int index = 1; index < count; index++)
            {
                bool clear = false;
                // Fix the deepest overlap first and stop after 64 moves.
                for (int pass = 0; pass < 64; pass++)
                {
                    Vector3 correction = Vector3.zero;
                    for (int previous = 0; previous < index; previous++)
                        if (parts[index].TrySeparation(parts[previous], out Vector3 candidate) && candidate.sqrMagnitude > correction.sqrMagnitude)
                            correction = candidate;
                    if (correction.sqrMagnitude <= 0f)
                    {
                        clear = true;
                        break;
                    }
                    parts[index].Move(correction);
                }
                if (!clear)
                    Debug.LogWarning("Slice pieces still overlap. Check the output colliders and spawn poses.", parts[index].Body);
            }
        }

        /// <summary>Finds the centre of the pieces so the carry pose can stay centred on them.</summary>
        /// <param name="parts">Slices still attached to the carrier.</param>
        /// <param name="count">Number of attached pieces. Must be at least one.</param>
        /// <returns>Average world position of the piece pivots.</returns>
        internal static Vector3 Center(SliceCarryPart[] parts, int count)
        {
            // Read the visible pose so the centre follows the hand this frame.
            Vector3 center = Vector3.zero;
            for (int index = 0; index < count; index++)
                center += parts[index].Body.transform.position;
            return center / count;
        }

        #endregion
        #endregion
    }
}
