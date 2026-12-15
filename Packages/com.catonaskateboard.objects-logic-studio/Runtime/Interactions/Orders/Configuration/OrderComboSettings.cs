using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses how a combo gets its quantity or draw limits from its variants.</summary>
    public enum OrderComboPolicy { RandomVariant, Highest, Lowest, Fixed }

    /// <summary>Sets which combinations of recipe variants can be drawn together.</summary>
    [Serializable]
    public sealed class OrderComboSettings
    {
        #region Fields

        [Header("Variant Combinations")]
        [Tooltip("Allow one order to combine two or more compatible variants in catalog order.")]
        public bool Enabled;
        [Tooltip("Most distinct variants that can appear in the same combo.")]
        public int MaximumVariants = 2;
        [Tooltip("Starting weight for each combo. A pool can adjust it for a specific combo.")]
        [Range(0f, 10f)]
        public float Weight = 1f;
        [Tooltip("Choose how many slots a combo fills. Use a random variant's quantity, the highest, the lowest or a fixed number.")]
        public OrderComboPolicy QuantityPolicy;
        [Tooltip("Number of slots one combo fills in Fixed mode.")]
        public int Quantity = 1;
        [Tooltip("Use draw limits from a random variant, the highest, the lowest or fixed values. A variant can inherit its base order's limits.")]
        public OrderComboPolicy DrawLimitsPolicy = OrderComboPolicy.Fixed;
        [Tooltip("Guaranteed draws shared by all combos of this base order.")]
        public int MinimumDraws;
        [Tooltip("Pick the shared guaranteed draw count once per spawn.")]
        public bool RandomRequiredDraws;
        [Tooltip("Smallest and largest guaranteed draw counts the rule can pick, including both ends.")]
        public Vector2Int RequiredDrawRange = new Vector2Int(0, 1);
        [Tooltip("Draw limit shared by this order's combos. Each draw may pick a different combo.")]
        public int MaximumDraws = 1;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the active combo settings and any fixed limits they use.</summary>
        /// <param name="warning">Message listing the settings to check.</param>
        /// <returns>True if combos are off or can be drawn with these settings.</returns>
        internal bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            warning = "Allow at least two variants and use a finite weight of 0 or more. Check the quantity and draw limits for the selected modes.";
            if (MaximumVariants < 2 || !float.IsFinite(Weight) || Weight < 0f
                || !ValidPolicy(QuantityPolicy) || !ValidPolicy(DrawLimitsPolicy)
                || QuantityPolicy == OrderComboPolicy.Fixed && Quantity <= 0
                || DrawLimitsPolicy == OrderComboPolicy.Fixed && !OrderDrawGroup.ValidLimits(MinimumDraws, MaximumDraws, RandomRequiredDraws, RequiredDrawRange))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks whether the combo can use this quantity or draw limit mode.</summary>
        /// <param name="policy">Serialized quantity or draw-limit policy.</param>
        /// <returns>True if the combo supports this mode.</returns>
        private static bool ValidPolicy(OrderComboPolicy policy)
        {
            return policy is OrderComboPolicy.RandomVariant or OrderComboPolicy.Highest or OrderComboPolicy.Lowest or OrderComboPolicy.Fixed;
        }

        #endregion
        #endregion
    }
}
