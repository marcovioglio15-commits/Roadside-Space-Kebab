using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Picks among eligible pickups using hover, distance and an entity ID tie-break.</summary>
    internal static class PickupPriority
    {
        #region Methods
        #region Selection

        /// <summary>Prefers the hovered pickup. Grab and Dispenser compete by distance when both qualify.</summary>
        /// <param name="candidate">Eligible grab or dispenser.</param>
        /// <param name="selected">Current best eligible pickup.</param>
        /// <param name="score">Candidate's squared distance.</param>
        /// <param name="distance">Current selection's squared distance.</param>
        /// <returns>True if the candidate should take the button press.</returns>
        internal static bool PreferPickup(ObjectInteraction candidate, ObjectInteraction selected, float score, float distance)
        {
            if (selected == null)
                return true;
            if (candidate is ObjectGrab && selected is ObjectDispenser || candidate is ObjectDispenser && selected is ObjectGrab)
                return Nearer(candidate, selected, score, distance);
            bool hovered = HoverRegistry.IsHovered(candidate);
            return hovered != HoverRegistry.IsHovered(selected) ? hovered : Nearer(candidate, selected, score, distance);
        }

        /// <summary>Picks the closer interaction and uses entity ID to break a tie.</summary>
        /// <param name="candidate">Feature being considered.</param>
        /// <param name="selected">Previously selected feature, if any.</param>
        /// <param name="score">Candidate squared distance.</param>
        /// <param name="distance">Squared distance of the current selection.</param>
        /// <returns>True if the candidate is closer or has the lower ID at the same distance.</returns>
        internal static bool Nearer(ObjectInteraction candidate, ObjectInteraction selected, float score, float distance)
        {
            return score < distance || score == distance && selected != null
                && EntityId.ToULong(candidate.GetEntityId()) < EntityId.ToULong(selected.GetEntityId());
        }

        #endregion
        #endregion
    }
}
