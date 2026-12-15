using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses a button press, timed contact or immediate contact to insert an ingredient.</summary>
    public enum AssemblyStationTrigger { InputAction, IngredientContact, ImmediateContact }

    /// <summary>Sets which recipe this table builds and how ingredients enter it.</summary>
    [Serializable]
    public sealed class AssemblyStationSettings
    {
        #region Fields

        [Header("Assembly Table")]
        [Tooltip("Prefab with the Assembly Product card and the recipe this table builds.")]
        public GameObject ProductPrefab;
        [Tooltip("Choose when to insert. Recipes with the same starting ingredients may wait for a later item to tell them apart.")]
        public AssemblyStationTrigger Trigger;
        [Tooltip("Seconds the ingredient must stay in contact before it goes in.")]
        [Range(0.01f, 5f)]
        public float ContactDuration = 0.5f;
        [Tooltip("Seconds between contact checks. Shorter intervals can catch brief gaps.")]
        [Range(0.01f, 0.5f)]
        public float ContactQueryInterval = 0.02f;
        [Tooltip("Largest gap in metres that still counts as contact.")]
        [Range(0f, 0.1f)]
        public float ContactTolerance = 0.005f;
        [Tooltip("Let trigger overlaps count as ingredient contact.")]
        public bool IncludeTriggers;
        [Tooltip("Skip held ingredients during contact checks. The player can still insert them with a button.")]
        public bool IgnoreCarriedIngredients = true;
        [Tooltip("Maximum reach in metres for inserting a held ingredient.")]
        [Range(0.1f, 20f)]
        public float Distance = 3f;
        [Tooltip("Require the camera to see the table's output point for button insertion.")]
        public bool RequireSight = true;
        [Tooltip("Layers that can block the camera's view of the output point.")]
        public LayerMask Obstacles = ~0;
        [Tooltip("Local position where a new or returned product sits on the table.")]
        public Vector3 OutputPosition = new Vector3(0f, 0.5f, 0f);
        [Tooltip("Product angles in degrees relative to the table.")]
        public Vector3 OutputRotation;
        [Tooltip("Move ingredients into place over time, including ingredients waiting for a recipe.")]
        public bool AnimatePlacement = true;
        [Tooltip("How many game seconds it takes an ingredient to reach its magnet.")]
        [Range(0.01f, 3f)]
        public float PlacementDuration = 0.25f;
        [Tooltip("Let the player bring a product from this recipe back to an empty table.")]
        public bool AcceptReturnedProduct = true;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the product prefab, selected trigger and table pose before Apply or activation.</summary>
        /// <param name="warning">First missing reference or invalid setting.</param>
        /// <returns>True if the recipe and table settings can run.</returns>
        public bool TryValidate(out string warning)
        {
            warning = "Choose an Assembly Product prefab.";
            if (ProductPrefab == null)
                return false;
            warning = $"Select the prefab asset for '{ProductPrefab.name}'.";
            if (ProductPrefab.scene.IsValid())
                return false;
            warning = $"'{ProductPrefab.name}' needs an enabled Assembly Product component on its root. Configure its recipe in Object Assemble.";
            if (!ProductPrefab.TryGetComponent(out ObjectAssemblyProduct product) || !product.enabled)
                return false;
            if (!product.TryValidate(out warning))
                return false;
            // Check only the timing used by the selected trigger or placement mode.
            warning = "Check trigger range or timing, contact tolerance, output pose and placement duration.";
            if (Trigger is not (AssemblyStationTrigger.InputAction or AssemblyStationTrigger.IngredientContact or AssemblyStationTrigger.ImmediateContact)
                || Trigger == AssemblyStationTrigger.InputAction && !InteractionValues.Positive(Distance)
                || Trigger == AssemblyStationTrigger.IngredientContact && !InteractionValues.Positive(ContactDuration)
                || Trigger != AssemblyStationTrigger.InputAction && (!InteractionValues.Positive(ContactQueryInterval)
                    || !float.IsFinite(ContactTolerance) || ContactTolerance < 0f)
                || !InteractionValues.Finite(OutputPosition)
                || AnimatePlacement && !InteractionValues.Positive(PlacementDuration)
                || !InteractionValues.Finite(OutputRotation))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
