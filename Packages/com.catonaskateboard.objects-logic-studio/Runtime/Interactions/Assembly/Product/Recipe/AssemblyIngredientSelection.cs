using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Picks magnets and recipe flags for live insertions and station recipe previews.</summary>
    internal sealed class AssemblyIngredientSelection
    {
        #region State

        private readonly AssemblyCapacity capacity = new AssemblyCapacity();
        private readonly Dictionary<ObjectFlag, int> proposedCounts = new Dictionary<ObjectFlag, int>();
        private bool[] proposedSlots;

        #endregion

        #region Methods

        #region Eligibility

        /// <summary>Checks whether an ingredient could belong to the recipe, even if its slot is not due yet.</summary>
        /// <param name="settings">Validated destination recipe.</param>
        /// <param name="grab">Ingredient whose identity and units may satisfy a recipe row.</param>
        /// <returns>True when at least one row accepts the ingredient's units and flags.</returns>
        internal static bool Matches(AssemblyProductSettings settings, ObjectGrab grab)
        {
            // Save the order check for slot selection so later ingredients can wait nearby.
            foreach (AssemblyIngredient ingredient in settings.Ingredients)
                if (grab.Units > 0 && grab.Units <= ingredient.Count)
                    foreach (ObjectFlag flag in ingredient.Flags)
                        if (grab.Identity.Has(flag))
                            return true;
            return false;
        }

        /// <summary>Resolves the recipe row selected for an inserted ingredient.</summary>
        /// <param name="settings">Recipe accepting the ingredient.</param>
        /// <param name="flag">Exact category chosen for its magnet.</param>
        /// <returns>The row that owns this flag, or null if the category is absent.</returns>
        internal static AssemblyIngredient FindRow(AssemblyProductSettings settings, ObjectFlag flag)
        {
            foreach (AssemblyIngredient ingredient in settings.Ingredients)
                if (Array.IndexOf(ingredient.Flags, flag) >= 0)
                    return ingredient;
            return null;
        }

        #endregion

        #region Selection

        /// <summary>Picks a magnet and the single flag that will count for this ingredient.</summary>
        /// <param name="settings">Validated recipe and magnets.</param>
        /// <param name="counts">Units already inserted, or a proposed first ingredient.</param>
        /// <param name="occupied">Occupied magnets, or null for an empty product.</param>
        /// <param name="insertion">One-based physical insertion number.</param>
        /// <param name="grab">Eligible incoming ingredient.</param>
        /// <param name="magnet">Receives the selected magnet index.</param>
        /// <param name="flag">Receives the single recipe flag counted for this ingredient.</param>
        /// <param name="enforceOrder">True for actual insertions. False to test a waiting recipe alternative.</param>
        /// <returns>True if the ingredient fits in a slot and leaves enough room to finish the recipe.</returns>
        internal bool TrySelect(AssemblyProductSettings settings, IReadOnlyDictionary<ObjectFlag, int> counts,
            bool[] occupied, int insertion, ObjectGrab grab, out int magnet, out ObjectFlag flag, bool enforceOrder = true)
        {
            // Try restricted magnets before generic ones. Within a pass, use the saved layout order.
            magnet = -1;
            flag = null;
            for (int pass = 0; pass < 2; pass++)
                for (int index = 0; index < settings.Magnets.Length; index++)
                {
                    AssemblyMagnet slot = settings.Magnets[index];
                    if (occupied != null && occupied[index] || slot.AnyIngredient != (pass == 1)
                        || enforceOrder && !AssemblySlotOrder.Allows(settings.Magnets, occupied, index, insertion))
                        continue;
                    foreach (AssemblyIngredient ingredient in settings.Ingredients)
                        if (grab.Units > 0 && grab.Units <= ingredient.Count - AssemblyCapacity.Count(counts, ingredient.Flags))
                            foreach (ObjectFlag alternative in ingredient.Flags)
                                if ((slot.AnyIngredient || Array.IndexOf(slot.Flags, alternative) >= 0)
                                    && grab.Identity.Has(alternative)
                                    && capacity.CanFit(settings, counts, occupied, index, alternative, grab.Units)
                                    && (!slot.Appearance.HasChanges || slot.Appearance.CanBind(grab.Item))
                                    && (!slot.CompletedAppearance.HasChanges || slot.CompletedAppearance.CanBind(grab.Item)))
                                {
                                    magnet = index;
                                    flag = alternative;
                                    return true;
                                }
                }
            return false;
        }

        /// <summary>Clears the temporary counts and slots before testing a possible recipe.</summary>
        /// <param name="settings">Validated recipe whose slots will be simulated.</param>
        internal void Begin(AssemblyProductSettings settings)
        {
            proposedCounts.Clear();
            if (proposedSlots == null || proposedSlots.Length != settings.Magnets.Length)
                proposedSlots = new bool[settings.Magnets.Length];
            else
                Array.Clear(proposedSlots, 0, proposedSlots.Length);
        }

        /// <summary>Adds an ingredient to the possible recipe if it fits after the previous ones.</summary>
        /// <param name="settings">Recipe being simulated.</param>
        /// <param name="grab">Next independent ingredient.</param>
        /// <param name="insertion">One-based proposed insertion number.</param>
        /// <param name="magnet">Receives the chosen magnet.</param>
        /// <param name="flag">Receives the counted recipe flag.</param>
        /// <param name="enforceOrder">Whether the proposed insertion must use the next numbered slot.</param>
        /// <returns>True when the ingredient fits after every previously proposed insertion.</returns>
        internal bool Append(AssemblyProductSettings settings, ObjectGrab grab, int insertion, out int magnet, out ObjectFlag flag,
            bool enforceOrder = true)
        {
            // Record the slot and quantity only after selection succeeds.
            if (!TrySelect(settings, proposedCounts, proposedSlots, insertion, grab, out magnet, out flag, enforceOrder))
                return false;
            proposedSlots[magnet] = true;
            proposedCounts.TryGetValue(flag, out int count);
            proposedCounts[flag] = count + grab.Units;
            return true;
        }

        /// <summary>Checks whether the proposed ingredients are enough to finish the recipe.</summary>
        /// <param name="settings">Recipe whose required quantities and ordered slots are checked.</param>
        /// <returns>True when every mandatory requirement is satisfied.</returns>
        internal bool Completes(AssemblyProductSettings settings)
        {
            return Completes(settings, proposedCounts, proposedSlots, proposedCounts.Count > 0);
        }

        /// <summary>Checks completion from the counts and occupied slots in a preview or a live product.</summary>
        /// <param name="settings">Validated recipe.</param>
        /// <param name="counts">Logical units per recipe flag.</param>
        /// <param name="occupied">Occupied physical magnet slots.</param>
        /// <param name="hasIngredients">Whether at least one physical ingredient has been supplied.</param>
        /// <returns>True when every mandatory requirement is satisfied by a nonempty composition.</returns>
        internal static bool Completes(AssemblyProductSettings settings, IReadOnlyDictionary<ObjectFlag, int> counts,
            bool[] occupied, bool hasIngredients)
        {
            // A recipe needs at least one ingredient, all required quantities and all numbered slots.
            if (!hasIngredients)
                return false;
            foreach (AssemblyIngredient ingredient in settings.Ingredients)
                if (!ingredient.Optional && AssemblyCapacity.Count(counts, ingredient.Flags) < ingredient.Count)
                    return false;
            for (int index = 0; index < settings.Magnets.Length; index++)
                if (settings.Magnets[index].Order > 0 && !occupied[index])
                    return false;
            return true;
        }

        #endregion

        #endregion
    }
}
