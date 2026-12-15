using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows the visual changes that all possible recipes share while ingredients wait on the table.</summary>
    internal sealed class AssemblyPreviewAppearance
    {
        #region State

        private readonly List<ObjectGrab> previousIngredients = new List<ObjectGrab>();
        private readonly List<ObjectAssemblyStation> previousChoices = new List<ObjectAssemblyStation>();
        private readonly List<ObjectAssemblyStation> choices = new List<ObjectAssemblyStation>();
        private readonly List<ItemAppearanceConsensus> common = new List<ItemAppearanceConsensus>();
        private readonly AssemblyIngredientSelection selection = new AssemblyIngredientSelection();
        private bool dirty = true;
        private bool subscribed;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Stops watching flag changes and drops cached ingredients when the preview ends.</summary>
        internal void Clear()
        {
            if (subscribed)
                ObjectIdentity.Changed -= IdentityChanged;
            subscribed = false;
            dirty = true;
            previousIngredients.Clear();
            previousChoices.Clear();
            choices.Clear();
            common.Clear();
        }

        /// <summary>Schedules a new preview check when a placed ingredient changes flags.</summary>
        /// <param name="identity">Item whose flags changed.</param>
        private void IdentityChanged(ObjectIdentity identity)
        {
            foreach (ObjectGrab ingredient in previousIngredients)
                if (ingredient != null && ingredient.Identity == identity)
                {
                    dirty = true;
                    return;
                }
        }

        #endregion

        #region Evaluation

        /// <summary>Rebuilds the shared visuals when flags, ingredients or recipe choices change.</summary>
        /// <param name="station">Station responsible for the waiting ingredients.</param>
        /// <param name="ingredients">Ingredients in the planned order, including pieces from other recipes on the table.</param>
        internal void Refresh(ObjectAssemblyStation station, IReadOnlyList<ObjectGrab> ingredients)
        {
            // Read the available recipes first. Rebuild only when the old result is out of date.
            AssemblyInteractionRegistry.CollectChoices(station, choices);
            if (!dirty && Same(previousIngredients, ingredients) && Same(previousChoices, choices))
                return;
            previousIngredients.Clear();
            previousIngredients.AddRange(ingredients);
            previousChoices.Clear();
            previousChoices.AddRange(choices);
            if (!subscribed)
            {
                ObjectIdentity.Changed += IdentityChanged;
                subscribed = true;
            }
            // Restore original meshes while looking up what each recipe would change.
            foreach (ObjectGrab ingredient in ingredients)
                ingredient.Dock?.SuspendAppearance();
            try
            {
                Rebuild(ingredients);
                dirty = false;
            }
            finally
            {
                foreach (ObjectGrab ingredient in ingredients)
                    ingredient.Dock?.ResumeAppearance();
            }
        }

        /// <summary>Finds mesh, material and visibility changes shared by the remaining recipes.</summary>
        /// <param name="ingredients">Placed ingredients with their original visuals restored.</param>
        private void Rebuild(IReadOnlyList<ObjectGrab> ingredients)
        {
            common.Clear();
            foreach (ObjectGrab ingredient in ingredients)
                common.Add(new ItemAppearanceConsensus(ingredient.Item));
            // A recipe can still be possible while waiting for an earlier numbered ingredient.
            foreach (ObjectAssemblyStation choice in choices)
            {
                if (!choice.Template.CanAcceptSequence(ingredients, out _, enforceOrder: false))
                    continue;
                AssemblyProductSettings settings = choice.Template.Settings;
                selection.Begin(settings);
                for (int index = 0; index < ingredients.Count; index++)
                    if (selection.Append(settings, ingredients[index], index + 1, out int magnet, out _, false))
                        common[index].Include(settings.Magnets[magnet].Appearance);
            }
            // Apply matching changes and leave the original in place where recipes disagree.
            for (int index = 0; index < ingredients.Count; index++)
                ingredients[index].Dock?.PrepareAppearance(common[index].Build());
        }

        /// <summary>Checks whether a recipe or ingredient list changed since the last preview.</summary>
        /// <param name="first">Previously checked list.</param>
        /// <param name="second">Current list in evaluation order.</param>
        /// <typeparam name="T">Unity object type in the two lists.</typeparam>
        /// <returns>True when both lists contain the same references in the same order.</returns>
        private static bool Same<T>(IReadOnlyList<T> first, IReadOnlyList<T> second) where T : Object
        {
            if (first.Count != second.Count)
                return false;
            for (int index = 0; index < first.Count; index++)
                if (first[index] != second[index])
                    return false;
            return true;
        }

        #endregion

        #endregion
    }
}
