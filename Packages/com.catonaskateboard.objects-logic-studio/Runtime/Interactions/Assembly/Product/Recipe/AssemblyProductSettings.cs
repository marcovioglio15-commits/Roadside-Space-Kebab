using CatOnASkateboard.StudioIdentity;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>One recipe row. All its accepted flags contribute to the same quantity.</summary>
    [Serializable]
    public sealed class AssemblyIngredient : ItemFlagRequirement
    {
        #region Fields

        [Tooltip("Required and Optional ingredients use magnets. Accidental ingredients join at the point where they touch an ingredient already in the recipe.")]
        [FormerlySerializedAs("Optional")]
        public AssemblyIngredientKind Kind;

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
    public sealed class AssemblyProductSettings : ISerializationCallbackReceiver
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
        [Tooltip("Placement slots for Required and Optional ingredients. For Accidental ingredients, a magnet that lists their flag can supply appearance changes.")]
        public AssemblyMagnet[] Magnets = Array.Empty<AssemblyMagnet>();
        [Tooltip("Give selected interactions their own ingredient checks. Other interactions wait until finalization.")]
        public AssemblyInteractionRule[] InteractionRules = Array.Empty<AssemblyInteractionRule>();
        [Tooltip("The first entry whose flags all match wins. One entry with no flags can provide the default appearance.")]
        public AssemblyAppearanceVariant[] FinishedProducts = Array.Empty<AssemblyAppearanceVariant>();
        [Tooltip("Hide the attached ingredient renderers when the selected finished look adds or replaces meshes.")]
        public bool HideIngredients = true;
        // Keep the old serialized names so Unity can also read existing JSON drafts.
        [Tooltip("Default appearance read from older recipe data.")]
        [HideInInspector]
        [SerializeField]
        private ItemAppearanceSettings CompletedAppearance;
        [Tooltip("Conditional appearances read from older recipe data.")]
        [HideInInspector]
        [SerializeField]
        private AssemblyAppearanceVariant[] AppearanceVariants;

        #endregion

        #region Properties

        /// <summary>Whether the default finished geometry takes the place of attached ingredient renderers.</summary>
        public bool ReplacesIngredients => HideIngredients && DefaultFinishedProduct?.HasMesh == true;
        /// <summary>Looks up the finished product to use when no conditional entry matches.</summary>
        internal AssemblyAppearanceVariant DefaultFinishedProduct
        {
            get
            {
                int index = FindFinishedProduct(null);
                return index >= 0 ? FinishedProducts[index] : null;
            }
        }

        #endregion

        #region Methods

        /// <summary>Finds a flagged match, using the flagless entry only as a fallback.</summary>
        /// <param name="flags">Flags collected from the product's ingredients. Null searches for the default only.</param>
        /// <returns>Index in Finished Products or minus one to keep the prefab's appearance.</returns>
        internal int FindFinishedProduct(HashSet<ObjectFlag> flags)
        {
            int fallback = -1;
            if (FinishedProducts == null)
                return fallback;
            for (int index = 0; index < FinishedProducts.Length; index++)
            {
                ObjectFlag[] required = FinishedProducts[index]?.Flags;
                if (required == null)
                    continue;
                if (required.Length == 0)
                    fallback = fallback < 0 ? index : fallback;
                else if (flags != null && flags.IsSupersetOf(required))
                    return index;
            }
            return fallback;
        }

        /// <summary>Lets Unity save the current Finished Products list as-is.</summary>
        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        /// <summary>Imports older appearance lists and appends the previous default as a flagless entry.</summary>
        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            if (FinishedProducts is not { Length: > 0 } && AppearanceVariants is { Length: > 0 })
                FinishedProducts = AppearanceVariants;
            if (CompletedAppearance?.HasChanges == true && FindFinishedProduct(null) < 0)
            {
                int index = FinishedProducts?.Length ?? 0;
                Array.Resize(ref FinishedProducts, index + 1);
                FinishedProducts[index] = new AssemblyAppearanceVariant { Appearance = CompletedAppearance };
            }
            AppearanceVariants = null;
            CompletedAppearance = null;
        }

        #endregion
    }
}
