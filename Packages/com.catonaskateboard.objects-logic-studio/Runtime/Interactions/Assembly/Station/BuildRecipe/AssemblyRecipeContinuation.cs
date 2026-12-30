using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Moves an unfinished product to another recipe when a new ingredient fits that recipe.</summary>
    internal sealed class AssemblyRecipeContinuation
    {
        #region State

        private readonly List<ObjectGrab> originals = new List<ObjectGrab>();
        private readonly List<ObjectGrab> ingredients = new List<ObjectGrab>();
        private readonly HashSet<ObjectGrab> captured = new HashSet<ObjectGrab>();

        #endregion

        #region Methods
        #region Selection

        /// <summary>Checks which recipe can use the current ingredients plus the new one.</summary>
        /// <param name="station">Station that holds the current product.</param>
        /// <param name="ingredient">Loose or held item to add.</param>
        /// <param name="requireHeld">True for a button insertion from the player's hand.</param>
        /// <returns>Station that can use the complete sequence, or null if none can.</returns>
        internal ObjectAssemblyStation Find(ObjectAssemblyStation station, ObjectGrab ingredient, bool requireHeld)
        {
            ObjectAssemblyProduct previous = station.CurrentProduct;
            if (previous == null || !previous.CanRevise || previous.Table != station || ingredient == null
                || ingredient.transform.IsChildOf(previous.transform) || previous.transform.IsChildOf(ingredient.transform))
                return null;
            // Preserve the old order so the replacement can use the existing pieces first.
            previous.CollectIngredients(originals);
            ingredients.Clear();
            ingredients.AddRange(originals);
            ingredients.Add(ingredient);
            return AssemblyInteractionRegistry.FindContinuation(station, ingredients, requireHeld);
        }

        #endregion
        #region Commit

        /// <summary>Transfers the ingredients to the new recipe and tries to restore the old one if the transfer fails.</summary>
        /// <param name="station">Station that holds the original product.</param>
        /// <param name="ingredient">New ingredient that distinguishes the next recipe.</param>
        /// <param name="requireHeld">True for a button insertion from the player's hand.</param>
        /// <returns>True if the replacement accepted every ingredient.</returns>
        internal bool Execute(ObjectAssemblyStation station, ObjectGrab ingredient, bool requireHeld)
        {
            ObjectAssemblyStation next = Find(station, ingredient, requireHeld);
            if (next == null)
                return false;
            ObjectAssemblyProduct previous = station.CurrentProduct;
            ObjectAssemblyProduct replacement = next.PrepareProduct();
            // Check the replacement's slots and visuals before taking the old product apart.
            if (!replacement.CanAcceptSequence(ingredients, out _, previous))
            {
                Object.Destroy(replacement.gameObject);
                return false;
            }
            captured.Clear();
            foreach (ObjectGrab original in originals)
                if (previous.OwnsAccidental(original))
                    captured.Add(original);
            previous.ReleaseIngredientsForRevision();
            if (!replacement.AcceptSequence(ingredients, captured: captured))
            {
                Object.Destroy(replacement.gameObject);
                if (!previous.RestoreIngredientsAfterRevision(originals, captured))
                {
                    previous.ReleaseTable();
                    Object.Destroy(previous.gameObject);
                    Debug.LogWarning("Assembly could not restore the previous recipe after its ingredient bindings changed. The original ingredients remain in the scene.", station);
                }
                return false;
            }
            // The replacement now owns the ingredients. Remove the empty product.
            previous.ReleaseTable();
            Object.Destroy(previous.gameObject);
            next.ActivateProduct(replacement);
            return true;
        }

        #endregion
        #endregion
    }
}
