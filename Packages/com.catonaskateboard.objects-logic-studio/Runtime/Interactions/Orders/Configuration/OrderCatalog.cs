using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares orders, recipe variants and named draw pools between customers.</summary>
    [CreateAssetMenu(menuName = "Objects Logic Studio/Order Catalog")]
    public sealed class OrderCatalog : ScriptableObject
    {
        #region Fields

        [Header("Board Text")]
        [Tooltip("Default text style for this catalog. Orders and variants can use their own style.")]
        public OrderTextStyle TextStyle = new OrderTextStyle();

        [Header("Available Orders")]
        [Tooltip("Orders and recipe variants available to customers using this catalog.")]
        [InspectorName("Orders")]
        public OrderEntry[] Entries = Array.Empty<OrderEntry>();
        [Tooltip("Groups to pick from before choosing an order. Leave empty to draw from the whole catalog.")]
        [InspectorName("Extraction Pools")]
        public OrderPool[] Pools = Array.Empty<OrderPool>();

        #endregion

        #region Methods
        #region Validation

        /// <summary>Checks board text, order definitions and any pools before a draw.</summary>
        /// <param name="warning">First invalid order, style or pool.</param>
        /// <returns>True if the catalog settings can be used.</returns>
        public bool TryValidate(out string warning)
        {
            if (TextStyle != null && !TextStyle.TryValidate(out warning))
                return false;
            // Reserve names across orders, variants and combos because dialogue uses them as keys.
            warning = "Add at least one available order.";
            if (Entries == null || Entries.Length == 0)
                return false;
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < Entries.Length; index++)
            {
                OrderEntry entry = Entries[index];
                warning = $"Order {index + 1} needs a positive quantity and complete settings.";
                if (entry == null || entry.Quantity <= 0
                    || !OrderRecipeVariant.ValidateMetadata(entry.Name, entry.Text, entry.Weight, names, out warning))
                    return false;
                warning = $"Order '{entry.Name}' needs draw limits of 0 or more. Maximum Draws must cover the required range.";
                if (!OrderDrawGroup.ValidLimits(entry.MinimumDraws, entry.MaximumDraws, entry.RandomRequiredDraws, entry.RequiredDrawRange))
                    return false;
                if (entry.TextStyle != null && !entry.TextStyle.TryValidate(out warning))
                    return false;
                warning = $"Order '{entry.Name}' Price must be finite and between zero and ten thousand.";
                if (entry.OverridePrice && !CollectedPrice.Valid(entry.Price))
                    return false;
                if (!ObjectFlagRules.TryValidate(entry.Flags, false, out warning))
                {
                    warning = $"Order {index + 1}, Identity Flags: {warning}";
                    return false;
                }
                if (!entry.UseRecipeModifiers)
                    continue;
                warning = $"Add a variant to '{entry.Name}' or turn off Recipe Modifiers.";
                if (entry.Variants == null || entry.Variants.Length == 0)
                    return false;
                foreach (OrderRecipeVariant variant in entry.Variants)
                {
                    warning = $"Order '{entry.Name}' contains an empty recipe variant.";
                    if (variant == null || !OrderRecipeVariant.ValidateMetadata(variant.Name, variant.Text, variant.Weight, names, out warning, true)
                        || !ObjectFlagRules.TryValidate(variant.Flags, true, out warning)
                        || !ObjectFlagRules.TryValidate(variant.ExcludedFlags, true, out warning))
                        return false;
                    if (variant.TextStyle != null && !variant.TextStyle.TryValidate(out warning))
                        return false;
                    warning = $"Variant '{variant.Name}' needs a quantity of at least one.";
                    if (variant.UseDrawLimits && variant.UseQuantity && variant.Quantity <= 0)
                        return false;
                    warning = $"Variant '{variant.Name}' needs draw limits of 0 or more and a required range within Maximum Draws.";
                    if (variant.UseDrawLimits && !OrderDrawGroup.ValidLimits(variant.MinimumDraws, variant.MaximumDraws,
                        variant.RandomRequiredDraws, variant.RequiredDrawRange))
                        return false;
                    warning = $"Add a required or excluded flag to '{variant.Name}'. Use each flag in one list only.";
                    if (variant.Flags.Length + variant.ExcludedFlags.Length == 0)
                        return false;
                    foreach (ObjectFlag flag in variant.Flags)
                        if (Array.IndexOf(variant.ExcludedFlags, flag) >= 0)
                            return false;
                }
                warning = $"Configure combos for '{entry.Name}'.";
                if (entry.Combos == null || !entry.Combos.TryValidate(out warning))
                    return false;
                warning = $"Order '{entry.Name}' exceeds {OrderComboCandidates.MaximumCombinations} possible combos. Reduce the maximum combo size or number of variants.";
                if (entry.Combos.Enabled && !OrderComboCandidates.IsBounded(entry))
                    return false;
                foreach (OrderRecipeVariant[] combo in OrderComboCandidates.Enumerate(entry))
                {
                    string comboName = OrderComboCandidates.Name(entry, combo);
                    warning = "This combo shares a name with another catalog entry: " + comboName;
                    if (!names.Add(comboName))
                        return false;
                }
            }
            if (!ValidatePools(out warning))
                return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Builds draw pools with their entry weights, using one pool for the whole catalog if needed.</summary>
        /// <param name="defaultSelection">How to pick from the whole catalog when no pools are configured.</param>
        /// <returns>Draw pools in catalog order.</returns>
        internal List<OrderDrawPool> CreateDrawPools(OrderSelection defaultSelection)
        {
            // Look up each candidate by name before adding it to the requested pools.
            Dictionary<string, OrderCandidate> candidates = new Dictionary<string, OrderCandidate>(StringComparer.Ordinal);
            foreach (OrderCandidate candidate in Candidates())
                if (!string.IsNullOrWhiteSpace(candidate.Name))
                    candidates.TryAdd(candidate.Name, candidate);
            List<OrderDrawPool> pools = new List<OrderDrawPool>();
            if (Pools == null || Pools.Length == 0)
            {
                OrderDrawPool pool = new OrderDrawPool("All Orders", 1f, defaultSelection);
                foreach (OrderCandidate candidate in candidates.Values)
                    pool.Add(candidate, 1f);
                pools.Add(pool);
                return pools;
            }
            // Keep pool list order for consistent draws with the same seed.
            foreach (OrderPool definition in Pools)
            {
                if (definition == null || definition.Candidates == null)
                    continue;
                OrderDrawPool pool = new OrderDrawPool(definition.Name, definition.Weight, definition.Selection);
                foreach (OrderPoolEntry member in definition.Candidates)
                    if (member != null && !string.IsNullOrWhiteSpace(member.Candidate)
                        && candidates.TryGetValue(member.Candidate, out OrderCandidate candidate))
                        pool.Add(candidate, member.Weight);
                pools.Add(pool);
            }
            return pools;
        }

        /// <summary>Builds each enabled base order, variant and compatible combo as a draw option.</summary>
        /// <returns>Candidates with their order identity, weight and quantity.</returns>
        internal IEnumerable<OrderCandidate> Candidates()
        {
            if (Entries == null)
                yield break;
            foreach (OrderEntry entry in Entries)
            {
                if (entry == null)
                    continue;
                if (!entry.UseRecipeModifiers || entry.IncludeBaseOrder)
                    yield return new OrderCandidate(entry);
                if (entry.UseRecipeModifiers && entry.Variants != null)
                    foreach (OrderRecipeVariant variant in entry.Variants)
                        if (variant != null)
                            yield return new OrderCandidate(entry, variant);
                foreach (OrderRecipeVariant[] combo in OrderComboCandidates.Enumerate(entry))
                    yield return new OrderCandidate(entry, combo, OrderComboCandidates.Quantity(entry, combo, false));
            }
        }

        /// <summary>Checks whether an active draw pool can supply the saved dialogue name.</summary>
        /// <param name="name">Exact name saved by a dialogue filter.</param>
        /// <returns>True if the name is available to the default catalog draw.</returns>
        public bool ContainsOrder(string name)
        {
            HashSet<string> selectable = SelectableNames(OrderSelection.UniformRandom);
            return selectable.Contains(name);
        }

        /// <summary>Lists draw options reachable from active pools for the dialogue picker.</summary>
        /// <returns>Names in catalog order.</returns>
        public IEnumerable<string> OrderNames()
        {
            HashSet<string> selectable = SelectableNames(OrderSelection.UniformRandom);
            foreach (OrderCandidate candidate in Candidates())
                if (selectable.Contains(candidate.Name))
                    yield return candidate.Name;
        }

        /// <summary>Lists catalog names that a pool can include.</summary>
        /// <returns>Base orders, enabled variants and generated compatible combos.</returns>
        public IEnumerable<string> CandidateNames()
        {
            foreach (OrderCandidate candidate in Candidates())
                if (!string.IsNullOrWhiteSpace(candidate.Name))
                    yield return candidate.Name;
        }

        /// <summary>Checks each pool's name, weights and links to the catalog.</summary>
        /// <param name="warning">First invalid pool or entry.</param>
        /// <returns>True if no pools are configured or an active pool can supply an entry.</returns>
        private bool ValidatePools(out string warning)
        {
            warning = string.Empty;
            if (Pools == null || Pools.Length == 0)
                return true;
            HashSet<string> poolNames = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, OrderCandidate> candidates = new Dictionary<string, OrderCandidate>(StringComparer.Ordinal);
            // Use each entry's base weight when checking the pool multiplier.
            foreach (OrderCandidate candidate in Candidates())
                candidates.TryAdd(candidate.Name, candidate);
            bool selectablePool = false;
            foreach (OrderPool pool in Pools)
            {
                warning = "Give each pool a unique name, a finite weight of 0 or more and a valid selection mode.";
                if (pool == null || string.IsNullOrWhiteSpace(pool.Name) || !poolNames.Add(pool.Name)
                    || !float.IsFinite(pool.Weight) || pool.Weight < 0f
                    || pool.Selection is not (OrderSelection.UniformRandom or OrderSelection.WeightedRandom))
                    return false;
                HashSet<string> members = new HashSet<string>(StringComparer.Ordinal);
                // A pool can be empty if another active pool has entries.
                if (pool.Candidates == null)
                {
                    warning = "Order pool '" + pool.Name + "' needs a candidate list.";
                    return false;
                }
                foreach (OrderPoolEntry member in pool.Candidates)
                {
                    warning = "Order pool '" + pool.Name + "' contains a missing or duplicated catalog candidate.";
                    if (member == null || string.IsNullOrWhiteSpace(member.Candidate))
                        return false;
                    if (!candidates.TryGetValue(member.Candidate, out OrderCandidate candidate) || !members.Add(member.Candidate))
                        return false;
                    warning = "Order pool '" + pool.Name + "' contains a non-finite or negative candidate weight.";
                    if (!float.IsFinite(member.Weight) || member.Weight < 0f)
                        return false;
                    // This product is the weight the draw will use inside the pool.
                    float effectiveWeight = member.Weight * candidate.Weight;
                    warning = "Order pool '" + pool.Name + "' produces a non-finite effective candidate weight.";
                    if (!float.IsFinite(effectiveWeight))
                        return false;
                    if (pool.Weight > 0f && (pool.Selection != OrderSelection.WeightedRandom
                        || effectiveWeight > 0f))
                        selectablePool = true;
                }
            }
            warning = "Add a candidate to at least one positive-weight pool, or leave Pools empty to use all catalog candidates.";
            return selectablePool;
        }

        /// <summary>Builds pools and returns the entry names that can be drawn.</summary>
        /// <param name="defaultSelection">Fallback policy for catalogs without custom pools.</param>
        /// <returns>Each selectable name once.</returns>
        private HashSet<string> SelectableNames(OrderSelection defaultSelection)
        {
            return SelectableNames(CreateDrawPools(defaultSelection));
        }

        /// <summary>Collects names used to check draw limits and fill the board.</summary>
        /// <param name="pools">Pools prepared for this catalog draw.</param>
        /// <returns>Distinct names of entries that can be picked.</returns>
        internal static HashSet<string> SelectableNames(List<OrderDrawPool> pools)
        {
            HashSet<string> selectable = new HashSet<string>(StringComparer.Ordinal);
            // A zero-weight entry can still be drawn in a pool with equal chances.
            foreach (OrderDrawPool pool in pools)
            {
                if (pool.Weight <= 0f)
                    continue;
                foreach (KeyValuePair<string, float> member in pool.Candidates)
                    if (pool.Selection != OrderSelection.WeightedRandom || member.Value > 0f)
                        selectable.Add(member.Key);
            }
            return selectable;
        }

        #endregion
        #endregion
    }
}
