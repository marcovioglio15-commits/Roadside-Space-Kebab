using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the board text, draw rules, price and accepted products for an order.</summary>
    [Serializable]
    public sealed class OrderEntry
    {
        #region Fields

        [Header("Order")]
        [Tooltip("Unique order name used by Consumption dialogue filters.")]
        public string Name = "Order";
        [Tooltip("Order text for the board. A semicolon starts another Order Paragraph. A line break stays in the same paragraph.")]
        [TextArea(2, 5)]
        public string Text = "Order";
        [Tooltip("Optional text style and paragraph spacing for the base order.")]
        public OrderTextStyle TextStyle = new OrderTextStyle();
        [Tooltip("Set a price for a delivery that fills this order, including its variants and combos.")]
        public bool OverridePrice;
        [Tooltip("Price per filled ticket when the delivery collects prices.")]
        [Range(0f, 10000f)]
        public float Price = 5f;
        [Tooltip("Tickets created by one draw. Each takes a board slot.")]
        public int Quantity = 1;
        [Tooltip("Higher weights make this order more likely in Weighted Random. Zero skips it.")]
        [Range(0f, 10f)]
        public float Weight = 1f;
        [Header("Draw Limits")]
        [Tooltip("Pick the required draw count once per spawn. The base order shares it with variants that have no own limits.")]
        public bool RandomRequiredDraws;
        [Tooltip("Draws guaranteed before optional draws. Zero makes this order optional.")]
        public int MinimumDraws;
        [Tooltip("Smallest and largest guaranteed draw counts, including both ends. Picked before the total number of tickets.")]
        public Vector2Int RequiredDrawRange = new Vector2Int(0, 1);
        [Tooltip("Most draws allowed, including guaranteed draws. Variants can inherit this limit.")]
        public int MaximumDraws = 1;
        [Header("Identity")]
        [Tooltip("Flags that a delivered item needs when it is consumed.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Require all selected flags on one item. Turn off to accept any one of them.")]
        public bool RequireAllFlags;
        [Header("Recipe Modifiers")]
        [Tooltip("Add variants that require or exclude ingredients and sauces.")]
        public bool UseRecipeModifiers;
        [Tooltip("Let the base order be drawn alongside its variants. Deliveries fill matching variants first.")]
        public bool IncludeBaseOrder = true;
        [Tooltip("Variant text, ingredients, draw weight and any separate draw limits.")]
        public OrderRecipeVariant[] Variants = Array.Empty<OrderRecipeVariant>();
        [Tooltip("Optional rules for drawing compatible variants together.")]
        public OrderComboSettings Combos = new OrderComboSettings();

        #endregion
    }
}
