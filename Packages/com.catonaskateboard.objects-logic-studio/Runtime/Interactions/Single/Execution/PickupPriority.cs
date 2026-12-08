using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Resolves competing input targets by hover, distance and stable identity.</summary>
    internal static class PickupPriority
    {
        #region Methods
        #region Selection

        /// <summary>Uses distance between grabs and dispensers, retaining hover priority among other pickups.</summary>
        /// <param name="candidate">Eligible grab or dispenser.</param>
        /// <param name="selected">Current best eligible pickup.</param>
        /// <param name="score">Candidate distance score.</param>
        /// <param name="distance">Current best distance score.</param>
        /// <returns>True when this pickup should replace the current selection.</returns>
        internal static bool PreferPickup(ObjectInteraction candidate, ObjectInteraction selected, float score, float distance)
        {
            // Hover affects priority only after the candidate passed its own Grab targeting and locks.
            if (selected == null)
                return true;
            if (candidate is ObjectGrab && selected is ObjectDispenser || candidate is ObjectDispenser && selected is ObjectGrab)
                return Nearer(candidate, selected, score, distance);
            bool hovered = HoverRegistry.IsHovered(candidate);
            return hovered != HoverRegistry.IsHovered(selected) ? hovered : Nearer(candidate, selected, score, distance);
        }

        /// <summary>Breaks equal-distance ties consistently without depending on registry enumeration order.</summary>
        /// <param name="candidate">Feature being considered.</param>
        /// <param name="selected">Previously selected feature, if any.</param>
        /// <param name="score">Candidate squared distance.</param>
        /// <param name="distance">Current best squared distance.</param>
        /// <returns>True when the candidate should replace the current selection.</returns>
        internal static bool Nearer(ObjectInteraction candidate, ObjectInteraction selected, float score, float distance)
        {
            // Stable entity identity resolves overlapping eligible objects deterministically.
            return score < distance || score == distance && selected != null
                && EntityId.ToULong(candidate.GetEntityId()) < EntityId.ToULong(selected.GetEntityId());
        }

        #endregion
        #endregion
    }
}
