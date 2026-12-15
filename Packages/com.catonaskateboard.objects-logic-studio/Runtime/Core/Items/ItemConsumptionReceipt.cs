using System;
using CatOnASkateboard.StudioIdentity;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the flags and units from one delivery or sauce application.</summary>
    internal readonly struct ItemConsumptionReceipt
    {
        #region Fields

        private readonly ObjectFlag[] flags;
        private readonly ObjectFlag[] sauces;
        internal readonly int Units;

        #endregion

        #region Methods

        #region Matching

        /// <summary>Records the flags available when the delivery or spray hit occurred.</summary>
        /// <param name="flags">Delivered item flags or new sauce flags.</param>
        /// <param name="units">Number of units to count when the receipt matches.</param>
        /// <param name="sauces">Sauces carried by a delivered item, if any.</param>
        internal ItemConsumptionReceipt(ObjectFlag[] flags, int units, ObjectFlag[] sauces = null)
        {
            this.flags = flags;
            this.sauces = sauces;
            Units = units;
        }

        /// <summary>Checks if the receipt can count toward a dialogue requirement.</summary>
        /// <param name="accepted">Any one of these flags can match.</param>
        /// <param name="group">Group name for requirements that match by group.</param>
        /// <param name="includeSauces">Whether the condition also checks sauce on the delivered item.</param>
        /// <returns>True when the receipt contributes its units to the condition.</returns>
        internal bool Matches(ObjectFlag[] accepted, string group, bool includeSauces)
        {
            // A delivered item with its own matching flag and a matching sauce still counts once.
            return Matches(flags, accepted, group) || includeSauces && Matches(sauces, accepted, group);
        }

        /// <summary>Looks for a matching flag in one receipt list.</summary>
        /// <param name="candidates">Flags recorded for the item or its sauce.</param>
        /// <param name="accepted">Flags used when there is no group filter.</param>
        /// <param name="group">Group to match. Names are case-sensitive.</param>
        /// <returns>True if any flag passes.</returns>
        private static bool Matches(ObjectFlag[] candidates, ObjectFlag[] accepted, string group)
        {
            if (candidates == null || accepted == null && group == null)
                return false;
            foreach (ObjectFlag candidate in candidates)
                if (candidate != null && (group != null ? candidate.Group == group : Array.IndexOf(accepted, candidate) >= 0))
                    return true;
            return false;
        }

        #endregion

        #endregion
    }
}
