using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Adds a draw option to an order with its own ingredients and optional limits.</summary>
    [Serializable]
    public sealed class OrderRecipeVariant
    {
        #region Fields

        [Header("Recipe Variant")]
        [Tooltip("Unique variant name used by Consumption dialogue filters.")]
        public string Name = "Variant";
        [Tooltip("Text to add to or use in place of the base order. A semicolon starts a new paragraph. Leave empty to keep the base text.")]
        [TextArea(2, 5)]
        public string Text = "Variant";
        [Tooltip("Optional text style for this variant, including when it appears in a combo.")]
        public OrderTextStyle TextStyle = new OrderTextStyle();
        [Tooltip("Show the base text followed by this variant. Turn off to show only the variant text.")]
        public bool AppendToBaseText = true;
        [Tooltip("Higher weights make this variant more likely in Weighted Random. Zero skips it.")]
        [Range(0f, 10f)]
        public float Weight = 1f;
        [Tooltip("Set a different ticket count when this variant has its own draw limits.")]
        public bool UseQuantity;
        [Tooltip("Board slots filled by one draw of this variant.")]
        public int Quantity = 1;
        [Header("Draw Limits")]
        [Tooltip("Give this variant its own draw limits and optional ticket count.")]
        public bool UseDrawLimits;
        [Tooltip("Pick the guaranteed draw count once per spawn from Required Draw Range.")]
        public bool RandomRequiredDraws;
        [Tooltip("Draws guaranteed before optional draws. Zero makes this variant optional.")]
        public int MinimumDraws;
        [Tooltip("Smallest and largest guaranteed draws, including both ends. Picked before the total number of tickets.")]
        public Vector2Int RequiredDrawRange = new Vector2Int(0, 1);
        [Tooltip("Draw limit for this variant, including guaranteed draws. Zero leaves it out.")]
        public int MaximumDraws = 1;
        [Header("Recipe Modifiers")]
        [Tooltip("Accepted ingredient and sauce flags, including those from bases inside the product.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Require every selected flag. Turn off to accept any one of them.")]
        public bool RequireAllFlags = true;
        [Tooltip("Ingredient or sauce flags that must be absent, including from bases inside the product.")]
        public ObjectFlag[] ExcludedFlags = Array.Empty<ObjectFlag>();

        #endregion
        #region Methods
        #region Matching

        /// <summary>Checks required and excluded flags in the delivery receipt.</summary>
        /// <param name="ingredients">Recipe and sauce flags captured at consumption, or null for a non-assembled item.</param>
        /// <returns>True if the delivered recipe matches this variant.</returns>
        internal bool Matches(ObjectFlag[] ingredients)
        {
            // Only a recipe receipt can match. An empty set can still meet exclusions.
            if (ingredients == null)
                return false;
            foreach (ObjectFlag flag in ExcludedFlags)
                if (flag != null && Array.IndexOf(ingredients, flag) >= 0)
                    return false;
            if (Flags.Length == 0)
                return ExcludedFlags.Length > 0;
            foreach (ObjectFlag flag in Flags)
                if ((flag != null && Array.IndexOf(ingredients, flag) >= 0) != RequireAllFlags)
                    return !RequireAllFlags;
            return RequireAllFlags;
        }

        #endregion
        #region Validation

        /// <summary>Checks the catalog name, board text and weights for orders and variants.</summary>
        /// <param name="name">Candidate name used by dialogue filters.</param>
        /// <param name="text">Board display text.</param>
        /// <param name="weight">Independent selection weight.</param>
        /// <param name="names">Names already reserved in the catalog.</param>
        /// <param name="warning">Message shown when a candidate's details are invalid.</param>
        /// <param name="allowEmptyText">Variants may omit text and inherit their base order's display.</param>
        /// <returns>True if the candidate is valid and its name is now reserved.</returns>
        internal static bool ValidateMetadata(string name, string text, float weight, HashSet<string> names, out string warning, bool allowEmptyText = false)
        {
            warning = "Use unique order or variant names and finite weights of 0 or more. Base orders also need board text.";
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name) || !allowEmptyText && string.IsNullOrWhiteSpace(text) || !float.IsFinite(weight) || weight < 0f)
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
