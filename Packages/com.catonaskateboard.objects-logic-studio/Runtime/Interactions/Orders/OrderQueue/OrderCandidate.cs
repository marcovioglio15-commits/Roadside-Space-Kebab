using System;
using CatOnASkateboard.StudioIdentity;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Represents a drawable base order, variant or combo and its delivery requirements.</summary>
    internal readonly struct OrderCandidate
    {
        #region Fields

        internal readonly OrderEntry Entry;
        internal readonly OrderRecipeVariant Variant;
        internal readonly OrderRecipeVariant[] Combo;
        /// <summary>Catalog name used for draw progress and dialogue.</summary>
        internal readonly string Name;
        private readonly int comboQuantity;

        #endregion
        #region Properties

        /// <summary>Base text that can appear above the variant text on the board.</summary>
        internal string MainText => Variant == null || Variant.AppendToBaseText || string.IsNullOrWhiteSpace(Variant.Text)
            ? OrderComboCandidates.BaseText(Entry) : string.Empty;
        /// <summary>True when this ticket displays variant text.</summary>
        internal bool HasVariants => Variant != null || Combo != null;
        /// <summary>Starting weight before a pool applies its multiplier.</summary>
        internal float Weight => Combo != null ? Entry.Combos.Weight : Variant != null ? Variant.Weight : Entry.Weight;
        /// <summary>Number of tickets that one draw adds to the board.</summary>
        internal int Quantity => Combo != null ? comboQuantity : Variant is { UseDrawLimits: true, UseQuantity: true } ? Variant.Quantity : Entry.Quantity;
        /// <summary>Number of recipe variants to match. Higher values get first choice of a delivery.</summary>
        internal int Specificity => Combo != null ? Combo.Length : Variant != null ? 1 : 0;

        #endregion
        #region Methods
        #region Construction

        /// <summary>Creates a draw option for a base order or one recipe variant.</summary>
        /// <param name="entry">Order supplying identity and default quantity.</param>
        /// <param name="variant">Recipe requirements, or null for a base ticket.</param>
        internal OrderCandidate(OrderEntry entry, OrderRecipeVariant variant = null)
        {
            Entry = entry;
            Variant = variant;
            Combo = null;
            Name = variant != null ? variant.Name : entry.Name;
            comboQuantity = 0;
        }

        /// <summary>Creates a combo draw option with its chosen ticket count.</summary>
        /// <param name="entry">Order supplying identity and combo settings.</param>
        /// <param name="combo">Compatible variants in catalog order.</param>
        /// <param name="quantity">Number of tickets one draw adds.</param>
        internal OrderCandidate(OrderEntry entry, OrderRecipeVariant[] combo, int quantity)
        {
            Entry = entry;
            Variant = null;
            Combo = combo;
            Name = OrderComboCandidates.Name(entry, combo);
            comboQuantity = quantity;
        }

        /// <summary>Checks whether a delivery meets the recipe conditions on this ticket.</summary>
        /// <param name="ingredients">Ingredient and sauce flags saved in the delivery receipt.</param>
        /// <returns>True for a base ticket or when every selected variant matches.</returns>
        internal bool MatchesRecipe(ObjectFlag[] ingredients)
        {
            if (Combo == null)
                return Variant == null || Variant.Matches(ingredients);
            // A combo needs all its members to match the same product.
            foreach (OrderRecipeVariant variant in Combo)
                if (!variant.Matches(ingredients))
                    return false;
            return true;
        }


        #endregion

        #region Delivery feedback

        /// <summary>Counts delivered flags the ticket asks for, to rank wrong deliveries.</summary>
        /// <param name="ingredients">Distinct recipe flags from the delivered product.</param>
        /// <returns>Number of requested flags it contains.</returns>
        internal int IngredientOverlap(ObjectFlag[] ingredients)
        {
            if (ingredients == null)
                return 0;
            int shared = 0;
            foreach (ObjectFlag flag in ingredients)
                if (flag != null && Requests(flag))
                    shared++;
            return shared;
        }

        /// <summary>Checks whether the order or one of its variants asks for the flag.</summary>
        /// <param name="flag">Ingredient flag from the delivered product.</param>
        /// <returns>True if a requirement includes the flag.</returns>
        private bool Requests(ObjectFlag flag)
        {
            // A shared flag contributes once even if two combo members ask for it.
            if (Array.IndexOf(Entry.Flags, flag) >= 0 || Variant != null && Array.IndexOf(Variant.Flags, flag) >= 0)
                return true;
            if (Combo != null)
                foreach (OrderRecipeVariant variant in Combo)
                    if (Array.IndexOf(variant.Flags, flag) >= 0)
                        return true;
            return false;
        }

        #endregion
        #endregion
    }
}
