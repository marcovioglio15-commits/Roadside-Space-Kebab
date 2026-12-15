using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tracks the required and optional draws shared by a set of order entries.</summary>
    internal sealed class OrderDrawGroup
    {
        #region Fields

        internal readonly string Name;
        internal int Quantity { get; private set; }
        internal readonly int Required;
        internal readonly List<OrderCandidate> Candidates = new List<OrderCandidate>();
        internal int Pending;
        internal int Remaining;

        #endregion
        #region Methods
        #region Construction

        /// <summary>Sets the required draws and the draws left over for optional tickets.</summary>
        /// <param name="name">Group name used in warnings.</param>
        /// <param name="quantity">Slot count reserved for each required draw.</param>
        /// <param name="minimum">Fixed required draws.</param>
        /// <param name="maximum">Total draw allowance.</param>
        /// <param name="random">Whether required draws use a range.</param>
        /// <param name="range">Inclusive required-draw range.</param>
        /// <param name="sample">True to pick a required count at spawn. False checks the highest possible count.</param>
        private OrderDrawGroup(string name, int quantity, int minimum, int maximum, bool random, Vector2Int range, bool sample)
        {
            Name = name;
            Quantity = quantity;
            Required = random ? sample ? Random.Range(range.x, range.y + 1) : range.y : minimum;
            Pending = Required;
            Remaining = maximum - Required;
        }

        /// <summary>Builds draw groups from the orders exposed by the active pools.</summary>
        /// <param name="catalog">Catalog that supplies orders and variants.</param>
        /// <param name="pools">Pools prepared for the current draw.</param>
        /// <param name="sample">True to pick required counts for the current spawn.</param>
        /// <returns>Base, variant and combo groups with their own draw counts.</returns>
        internal static List<OrderDrawGroup> Create(OrderCatalog catalog, List<OrderDrawPool> pools, bool sample)
        {
            // Find selectable names once before checking each group.
            List<OrderDrawGroup> groups = new List<OrderDrawGroup>();
            HashSet<string> selectable = OrderCatalog.SelectableNames(pools);
            // Give variants with separate limits their own groups. The rest share the base limit.
            foreach (OrderEntry entry in catalog.Entries)
            {
                OrderDrawGroup shared = new OrderDrawGroup(entry.Name, entry.Quantity, entry.MinimumDraws,
                    entry.MaximumDraws, entry.RandomRequiredDraws, entry.RequiredDrawRange, sample);
                bool hasShared = false;
                if (!entry.UseRecipeModifiers || entry.IncludeBaseOrder)
                    hasShared = shared.Add(new OrderCandidate(entry), selectable);
                if (entry.UseRecipeModifiers)
                    foreach (OrderRecipeVariant variant in entry.Variants)
                    {
                        if (!variant.UseDrawLimits)
                        {
                            hasShared |= shared.Add(new OrderCandidate(entry, variant), selectable);
                            continue;
                        }
                        OrderCandidate candidate = new OrderCandidate(entry, variant);
                        OrderDrawGroup independent = new OrderDrawGroup(variant.Name, candidate.Quantity, variant.MinimumDraws,
                            variant.MaximumDraws, variant.RandomRequiredDraws, variant.RequiredDrawRange, sample);
                        if (independent.Add(candidate, selectable))
                            groups.Add(independent);
                    }
                // Reserve base draws only when at least one selectable entry shares that limit.
                if (hasShared)
                    groups.Add(shared);
                AddCombos(groups, entry, selectable, sample);
            }
            return groups;
        }

        /// <summary>Gives the selectable combos of one base order a shared draw limit.</summary>
        /// <param name="groups">Draw groups being built for this spawn.</param>
        /// <param name="entry">Base order that owns the combos.</param>
        /// <param name="selectable">Names available in the active pools.</param>
        /// <param name="sample">True to pick any random limits and quantities for the spawn.</param>
        private static void AddCombos(List<OrderDrawGroup> groups, OrderEntry entry, HashSet<string> selectable, bool sample)
        {
            // Use only variants in selectable combos to derive the group's limits.
            List<OrderCandidate> candidates = new List<OrderCandidate>();
            List<OrderRecipeVariant> members = new List<OrderRecipeVariant>();
            foreach (OrderRecipeVariant[] combo in OrderComboCandidates.Enumerate(entry))
            {
                OrderCandidate candidate = new OrderCandidate(entry, combo, OrderComboCandidates.Quantity(entry, combo, sample));
                if (!selectable.Contains(candidate.Name))
                    continue;
                candidates.Add(candidate);
                foreach (OrderRecipeVariant variant in combo)
                    if (!members.Contains(variant))
                        members.Add(variant);
            }
            if (candidates.Count == 0)
                return;
            Vector3Int limits = OrderComboCandidates.Limits(entry, members.ToArray(), sample);
            OrderDrawGroup combined = new OrderDrawGroup(entry.Name + " Combos", int.MaxValue, limits.x, limits.z,
                limits.x != limits.y, new Vector2Int(limits.x, limits.y), sample);
            foreach (OrderCandidate candidate in candidates)
            {
                combined.Candidates.Add(candidate);
                combined.Quantity = Mathf.Min(combined.Quantity, candidate.Quantity);
            }
            groups.Add(combined);
        }

        /// <summary>Adds the entry if an active pool can draw it.</summary>
        /// <param name="candidate">Base order or variant that can share this group's draws.</param>
        /// <param name="selectable">Names available in the active pools.</param>
        /// <returns>True if the candidate joined the group.</returns>
        private bool Add(OrderCandidate candidate, HashSet<string> selectable)
        {
            if (!selectable.Contains(candidate.Name))
                return false;
            Candidates.Add(candidate);
            return true;
        }

        #endregion
        #region Validation

        /// <summary>Checks that the total allowance covers every possible required count.</summary>
        /// <param name="minimum">Fixed required draws.</param>
        /// <param name="maximum">Total draw allowance.</param>
        /// <param name="random">Whether the required range is active.</param>
        /// <param name="range">Inclusive required range.</param>
        /// <returns>True if the count or range is ordered, starts at zero or more and fits the limit.</returns>
        internal static bool ValidLimits(int minimum, int maximum, bool random, Vector2Int range)
        {
            int lower = random ? range.x : minimum;
            int upper = random ? range.y : minimum;
            return lower >= 0 && upper >= lower && upper < int.MaxValue && maximum >= upper;
        }

        #endregion
        #endregion
    }
}
