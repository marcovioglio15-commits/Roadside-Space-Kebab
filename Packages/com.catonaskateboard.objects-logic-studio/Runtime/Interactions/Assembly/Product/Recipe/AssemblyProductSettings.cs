using CatOnASkateboard.StudioIdentity;
using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>One recipe row. All its accepted flags contribute to the same quantity.</summary>
    [Serializable]
    public sealed class AssemblyIngredient : ItemFlagRequirement
    {
        #region Fields

        [Tooltip("Allow the recipe to finish without this row. Its quantity still limits what can be added.")]
        public bool Optional;

        #endregion
    }

    /// <summary>Sets where an ingredient attaches to the product and which flags fit there.</summary>
    [Serializable]
    public sealed class AssemblyMagnet
    {
        #region Fields

        [Header("Magnet")]
        [Tooltip("Name used by the preview and the attached ingredient. Mesh effect paths can refer to this name.")]
        public string Name = "Magnet";
        [Tooltip("Accept any ingredient from this recipe. The product tries restricted magnets first when order allows.")]
        public bool AnyIngredient = true;
        [Tooltip("Recipe flags this magnet accepts. An ingredient needs only one of these flags.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Required insertion number, starting at one. Use zero for an unordered slot. Every numbered magnet must be filled.")]
        public int Order;
        [Tooltip("Ingredient root position relative to the product root.")]
        public Vector3 Position;
        [Tooltip("Ingredient root rotation in degrees relative to the product root.")]
        public Vector3 Rotation;
        [Tooltip("Scale multiplier for the attached ingredient on each axis.")]
        public Vector3 Scale = Vector3.one;
        [Tooltip("Mesh and material changes applied on insertion and restored on detachment.")]
        public ItemAppearanceSettings Appearance = new ItemAppearanceSettings();
        [Tooltip("Optional visual changes applied to this ingredient when the recipe is finalized.")]
        public ItemAppearanceSettings CompletedAppearance = new ItemAppearanceSettings();
#if UNITY_EDITOR
        [Tooltip("Ingredient prefab used as a placement guide in the editor preview.")]
        public GameObject PreviewPrefab;
#endif

        #endregion
    }

    /// <summary>Sets when an existing interaction on the product can become available.</summary>
    [Serializable]
    public sealed class AssemblyInteractionRule
    {
        #region Fields

        [Header("Product Interaction")]
        [Tooltip("Interaction to unlock on the product. A spawned copy uses its own matching component.")]
        public ObjectInteraction Target;
        [Tooltip("Make this interaction available after the required ingredients and finalization.")]
        public bool RequireComplete = true;
        [Tooltip("Minimum total units for early use. Each attached object's Grab supplies its units.")]
        public int MinimumIngredients = 1;
        [Tooltip("Extra ingredient conditions for this interaction. Every row must be met.")]
        public ItemFlagRequirement[] Ingredients = Array.Empty<ItemFlagRequirement>();

        #endregion
    }

    /// <summary>Sets the recipe, magnet layout and interactions for an assembled product.</summary>
    [Serializable]
    public sealed class AssemblyProductSettings
    {
        #region Fields

        [Header("Recipe")]
        [Tooltip("Give this product a base price when a contact rule consumes it and collects prices.")]
        public bool PriceEnabled;
        [Tooltip("Base price per consumed unit. A matching order can override it.")]
        [Range(0f, 10000f)]
        public float Price = 5f;
        [Tooltip("Assembly input, hold timing and progress indicator.")]
        public AssemblyChargeSettings Charge = new AssemblyChargeSettings();
        [Tooltip("Optional input, launch and camera feedback for dismantling a recipe on its station.")]
        public AssemblyDismantleSettings Dismantle = new AssemblyDismantleSettings();
        [Tooltip("Let the next station hold the finished product until Grab frees it or a matching ingredient starts the next recipe.")]
        public bool WaitForNextIngredient;
        [Tooltip("Ingredient rows and their unit counts. Each flag can belong to one row. All required rows must be filled.")]
        public AssemblyIngredient[] Ingredients = Array.Empty<AssemblyIngredient>();
        [Tooltip("Slots for attaching ingredients. Each object takes one slot, regardless of its units.")]
        public AssemblyMagnet[] Magnets = Array.Empty<AssemblyMagnet>();
        [Tooltip("Give selected interactions their own ingredient checks. Other interactions wait until finalization.")]
        public AssemblyInteractionRule[] InteractionRules = Array.Empty<AssemblyInteractionRule>();
        [Tooltip("Mesh and material changes used when the recipe completes. Removing a required part restores the original look.")]
        public ItemAppearanceSettings CompletedAppearance = new ItemAppearanceSettings();
        [Tooltip("Hide the ingredient renderers while a completed product uses its replacement mesh.")]
        public bool HideIngredients = true;

        #endregion

        #region Properties

        /// <summary>Whether the finished mesh takes the place of attached ingredient renderers.</summary>
        public bool ReplacesIngredients => HideIngredients && CompletedAppearance?.Meshes is { Length: > 0 };

        #endregion
    }
}
