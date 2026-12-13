using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the loading object's contact slot and ingredient flags before it is consumed.</summary>
    internal readonly struct ScoopDisplayAnchor
    {
        #region Fields

        internal readonly ContactMagnetRun Source;
        internal readonly int Index;
        internal readonly Pose LocalPose;
        internal readonly ObjectFlag[] Ingredients;

        #endregion
        #region Methods
        #region Capture

        /// <summary>Records the slot, pose and flags passed to the dispenser's supply display.</summary>
        /// <param name="source">Contact magnet run that owns the slot.</param>
        /// <param name="index">Selected contact magnet.</param>
        /// <param name="localPose">Pose relative to the dispenser's owning item.</param>
        /// <param name="ingredients">Ingredient flags read before the loading item is consumed.</param>
        internal ScoopDisplayAnchor(ContactMagnetRun source, int index, Pose localPose, ObjectFlag[] ingredients)
        {
            Source = source;
            Index = index;
            LocalPose = localPose;
            Ingredients = ingredients;
        }

        /// <summary>Finds the contact slot to use before interaction edits remove or consume the loading object.</summary>
        /// <param name="owner">Item receiving the interaction change.</param>
        /// <param name="trigger">Object loading the supply.</param>
        /// <returns>The chosen anchor, or an empty value if no slot matches.</returns>
        internal static ScoopDisplayAnchor Capture(ObjectItem owner, ObjectItem trigger)
        {
            // Look for a slot already holding the object, then try another compatible slot.
            if (owner == null || trigger == null)
                return default;
            ObjectContactModifier[] modifiers = owner.GetComponents<ObjectContactModifier>();
            for (int pass = 0; pass < 2; pass++)
                foreach (ObjectContactModifier modifier in modifiers)
                    if (modifier.isActiveAndEnabled && modifier.Settings.MagnetLock.Enabled
                        && modifier.Magnets.TrySupplyAnchor(trigger, owner.transform, pass == 0, out ScoopDisplayAnchor anchor))
                        return anchor;
            return default;
        }

        /// <summary>Checks that the dispenser has a valid contact magnet setup.</summary>
        /// <param name="owner">Dispenser receiving a contact-driven supply.</param>
        /// <returns>True when an enabled local modifier defines valid contact magnets.</returns>
        internal static bool HasSetup(ObjectDispenser owner)
        {
            // Check the component's enabled setting so inactive prefab contents can still be validated.
            foreach (ObjectContactModifier modifier in owner.GetComponents<ObjectContactModifier>())
                if (modifier.enabled && modifier.Settings.MagnetLock is { Enabled: true } magnets && magnets.TryValidate(out _))
                    return true;
            return false;
        }

        #endregion
        #endregion
    }
}
