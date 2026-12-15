using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Builds compatible recipe combos and gives each a name and draw limits.</summary>
    internal static class OrderComboCandidates
    {
        #region Constants

        internal const int MaximumCombinations = 256;

        #endregion
        #region Methods
        #region Enumeration

        /// <summary>Checks the number of possible combos before building them.</summary>
        /// <param name="entry">Order with enabled combo settings.</param>
        /// <returns>True if the recipe has at most 256 possible combos before filtering.</returns>
        internal static bool IsBounded(OrderEntry entry)
        {
            long combinations = 1;
            long total = 0;
            int count = entry.Variants.Length;
            int limit = Mathf.Min(count, entry.Combos.MaximumVariants);
            // Count combinations by size. A single variant is already its own candidate.
            for (int size = 1; size <= limit; size++)
            {
                combinations = combinations * (count - size + 1) / size;
                if (size >= 2)
                    total += combinations;
                if (total > MaximumCombinations)
                    return false;
            }
            return true;
        }

        /// <summary>Lists combos whose recipe requirements can all match one product.</summary>
        /// <param name="entry">Order with the variants and maximum combo size.</param>
        /// <returns>Compatible combos ordered by size and catalog position.</returns>
        internal static IEnumerable<OrderRecipeVariant[]> Enumerate(OrderEntry entry)
        {
            if (!entry.UseRecipeModifiers || entry.Combos == null || !entry.Combos.Enabled || entry.Variants == null || !IsBounded(entry))
                yield break;
            // Visit each set once by keeping the variant indices in ascending order.
            int limit = Mathf.Min(entry.Combos.MaximumVariants, entry.Variants.Length);
            for (int size = 2; size <= limit; size++)
            {
                int[] indices = new int[size];
                for (int index = 0; index < size; index++)
                    indices[index] = index;
                while (true)
                {
                    OrderRecipeVariant[] combo = new OrderRecipeVariant[size];
                    for (int index = 0; index < size; index++)
                        combo[index] = entry.Variants[indices[index]];
                    if (Compatible(combo))
                        yield return combo;
                    int cursor = size - 1;
                    while (cursor >= 0 && indices[cursor] == entry.Variants.Length - size + cursor)
                        cursor--;
                    if (cursor < 0)
                        break;
                    indices[cursor]++;
                    for (int index = cursor + 1; index < size; index++)
                        indices[index] = indices[index - 1] + 1;
                }
            }
        }

        /// <summary>Checks that none of the combo's exclusions makes a requirement impossible.</summary>
        /// <param name="combo">Variants included in one proposed recipe.</param>
        /// <returns>True if one delivery can satisfy all members.</returns>
        private static bool Compatible(OrderRecipeVariant[] combo)
        {
            // Every member's exclusion applies to the whole combo.
            HashSet<ObjectFlag> excluded = new HashSet<ObjectFlag>();
            foreach (OrderRecipeVariant variant in combo)
            {
                if (variant == null || variant.Flags == null || variant.ExcludedFlags == null)
                    return false;
                excluded.UnionWith(variant.ExcludedFlags);
            }
            foreach (OrderRecipeVariant variant in combo)
            {
                bool possible = variant.Flags.Length == 0;
                foreach (ObjectFlag flag in variant.Flags)
                {
                    if (!excluded.Contains(flag))
                        possible = true;
                    else if (variant.RequireAllFlags)
                        return false;
                }
                if (!possible)
                    return false;
            }
            return true;
        }

        #endregion
        #region Policies

        /// <summary>Finds the number of tickets one combo draw adds.</summary>
        /// <param name="entry">Parent and combination settings.</param>
        /// <param name="combo">Members with optional independent quantities.</param>
        /// <param name="sample">True to pick a random member at spawn. False uses its highest possible quantity.</param>
        /// <returns>Number of board slots required by the combo.</returns>
        internal static int Quantity(OrderEntry entry, OrderRecipeVariant[] combo, bool sample)
        {
            if (entry.Combos.QuantityPolicy == OrderComboPolicy.Fixed)
                return entry.Combos.Quantity;
            if (entry.Combos.QuantityPolicy == OrderComboPolicy.RandomVariant && sample)
                return new OrderCandidate(entry, combo[UnityEngine.Random.Range(0, combo.Length)]).Quantity;
            int value = new OrderCandidate(entry, combo[0]).Quantity;
            for (int index = 1; index < combo.Length; index++)
            {
                int quantity = new OrderCandidate(entry, combo[index]).Quantity;
                value = entry.Combos.QuantityPolicy == OrderComboPolicy.Lowest
                    ? Mathf.Min(value, quantity) : Mathf.Max(value, quantity);
            }
            return value;
        }

        /// <summary>Finds the shared draw limits for the combo group.</summary>
        /// <param name="entry">Order with the default limits and combo choices.</param>
        /// <param name="combo">Members supplying effective limits.</param>
        /// <param name="sample">True to pick a random member at spawn. False checks the highest possible limits.</param>
        /// <returns>Minimum required draws, maximum required draws and total draw limit.</returns>
        internal static Vector3Int Limits(OrderEntry entry, OrderRecipeVariant[] combo, bool sample)
        {
            OrderComboSettings settings = entry.Combos;
            if (settings.DrawLimitsPolicy == OrderComboPolicy.Fixed)
                return new Vector3Int(settings.RandomRequiredDraws ? settings.RequiredDrawRange.x : settings.MinimumDraws,
                    settings.RandomRequiredDraws ? settings.RequiredDrawRange.y : settings.MinimumDraws, settings.MaximumDraws);
            if (settings.DrawLimitsPolicy == OrderComboPolicy.RandomVariant && sample)
                return Limits(entry, combo[UnityEngine.Random.Range(0, combo.Length)]);
            Vector3Int result = Limits(entry, combo[0]);
            for (int index = 1; index < combo.Length; index++)
            {
                Vector3Int limits = Limits(entry, combo[index]);
                result = settings.DrawLimitsPolicy == OrderComboPolicy.Lowest
                    ? Vector3Int.Min(result, limits) : Vector3Int.Max(result, limits);
            }
            return result;
        }

        /// <summary>Reads draw limits from the variant or its base order.</summary>
        /// <param name="entry">Base order supplying fallback limits.</param>
        /// <param name="variant">Combination member.</param>
        /// <returns>Required minimum, required maximum and total maximum.</returns>
        private static Vector3Int Limits(OrderEntry entry, OrderRecipeVariant variant)
        {
            if (variant.UseDrawLimits)
                return new Vector3Int(variant.RandomRequiredDraws ? variant.RequiredDrawRange.x : variant.MinimumDraws,
                    variant.RandomRequiredDraws ? variant.RequiredDrawRange.y : variant.MinimumDraws, variant.MaximumDraws);
            return new Vector3Int(entry.RandomRequiredDraws ? entry.RequiredDrawRange.x : entry.MinimumDraws,
                entry.RandomRequiredDraws ? entry.RequiredDrawRange.y : entry.MinimumDraws, entry.MaximumDraws);
        }

        #endregion
        #region Names and Text

        /// <summary>Builds the combo name used by pools and dialogue filters.</summary>
        /// <param name="entry">Base order name.</param>
        /// <param name="combo">Variants in catalog order.</param>
        /// <returns>Base name followed by the member names in brackets.</returns>
        internal static string Name(OrderEntry entry, OrderRecipeVariant[] combo)
        {
            string[] names = new string[combo.Length];
            for (int index = 0; index < combo.Length; index++)
                names[index] = combo[index].Name;
            return entry.Name + " [" + string.Join(" + ", names) + "]";
        }

        /// <summary>Converts escaped line breaks into board text line breaks.</summary>
        /// <param name="entry">Base order whose text is shown in the main board slot.</param>
        /// <returns>Base text, or the order name when no text is set up.</returns>
        internal static string BaseText(OrderEntry entry)
        {
            return (entry.Text ?? entry.Name).Replace("\\n", "\n");
        }

        #endregion
        #endregion
    }
}
