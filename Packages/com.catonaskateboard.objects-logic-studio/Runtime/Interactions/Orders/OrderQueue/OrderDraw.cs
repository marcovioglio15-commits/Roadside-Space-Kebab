using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Draws required and optional tickets while filling as much of the board as the catalog allows.</summary>
    internal static class OrderDraw
    {
        #region Methods
        #region Selection

        /// <summary>Draws the ticket list for a new customer without splitting any order quantities.</summary>
        /// <param name="owner">Customer that owns the tickets until departure.</param>
        /// <param name="capacity">Board's configured slot count, including occupied slots.</param>
        /// <returns>Tickets drawn, or an empty list if required draws cannot fit.</returns>
        internal static OrderTicket[] Select(ObjectAvailableOrders owner, int capacity)
        {
            // Find selectable pools first so each group knows which entries can be drawn.
            OrderSettings settings = owner.Settings;
            List<OrderDrawPool> pools = owner.ActiveCatalog.CreateDrawPools(settings.Selection);
            List<OrderDrawGroup> groups = OrderDrawGroup.Create(owner.ActiveCatalog, pools, true);
            long reserved = 0;
            // Reserve enough slots to fit the required draws at their smallest available quantities.
            foreach (OrderDrawGroup group in groups)
                reserved += (long)group.Required * group.Quantity;
            int ceiling = Mathf.Min(capacity, settings.RandomDrawUnits ? settings.DrawUnitRange.y : settings.DrawCount);
            if (reserved > ceiling)
            {
                Debug.LogWarning($"Available Orders needs {reserved} slots for required draws, but only {ceiling} are available.", owner);
                return Array.Empty<OrderTicket>();
            }
            int budget = settings.RandomDrawUnits
                ? Random.Range(Mathf.Max(Mathf.Min(settings.DrawUnitRange.x, ceiling), (int)reserved), ceiling + 1) : ceiling;
            foreach (OrderDrawGroup group in groups)
                if (group.Required > 0 && group.Candidates.Count == 0)
                {
                    Debug.LogWarning("Available Orders: required order has no eligible candidate: " + group.Name, owner);
                    return Array.Empty<OrderTicket>();
                }
            List<OrderTicket> selected = new List<OrderTicket>(budget);
            int target = budget;
            bool[] reachable = Reachable(groups, budget, true);
            // Aim for the fullest count possible under the budget.
            while (target > 0 && !reachable[target])
                target--;
            foreach (OrderDrawGroup group in groups)
            {
                if (group.Required == 0)
                    continue;
                for (int draw = 0; draw < group.Required; draw++)
                {
                    // Draw a required entry only if the other required draws and final fill still fit.
                    group.Pending--;
                    List<OrderCandidate> mandatory = new List<OrderCandidate>();
                    bool[] remainder = Reachable(groups, target, true);
                    foreach (OrderCandidate candidate in group.Candidates)
                        if (candidate.Quantity <= target && remainder[target - candidate.Quantity])
                            mandatory.Add(candidate);
                    OrderCandidate chosen = Pick(mandatory, pools);
                    Add(selected, chosen, owner);
                    target -= chosen.Quantity;
                }
            }
            // Pick optional entries that leave a path to the target slot count.
            while (target > 0)
            {
                List<OrderCandidate> eligible = new List<OrderCandidate>();
                foreach (OrderDrawGroup group in groups)
                {
                    if (group.Remaining == 0 || group.Quantity > target || group.Candidates.Count == 0)
                        continue;
                    group.Remaining--;
                    bool[] remainder = Reachable(groups, target);
                    foreach (OrderCandidate candidate in group.Candidates)
                        if (candidate.Quantity <= target && remainder[target - candidate.Quantity])
                            eligible.Add(candidate);
                    group.Remaining++;
                }
                OrderCandidate chosen = Pick(eligible, pools);
                Add(selected, chosen, owner);
                foreach (OrderDrawGroup group in groups)
                    if (group.Candidates.Contains(chosen))
                    {
                        group.Remaining--;
                        break;
                    }
                target -= chosen.Quantity;
            }
            return selected.ToArray();
        }

        /// <summary>Finds which ticket counts can be reached with the draws still available.</summary>
        /// <param name="groups">Groups and their remaining draw limits.</param>
        /// <param name="budget">Largest ticket total to check.</param>
        /// <param name="includeRequired">True if outstanding required draws must fit as well.</param>
        /// <returns>Array marking every achievable total from zero to the budget.</returns>
        private static bool[] Reachable(List<OrderDrawGroup> groups, int budget, bool includeRequired = false)
        {
            bool[] reachable = new bool[budget + 1];
            bool[] scratch = new bool[budget + 1];
            bool[] combined = new bool[budget + 1];
            reachable[0] = true;
            foreach (OrderDrawGroup group in groups)
            {
                int minimum = includeRequired ? group.Pending : 0;
                if (group.Candidates.Count == 0 && minimum == 0)
                    continue;
                // Start with the totals from earlier groups, then add this group's draws one at a time.
                bool[] exact = reachable;
                bool[] next = scratch;
                Array.Clear(combined, 0, combined.Length);
                if (minimum == 0)
                    Array.Copy(reachable, combined, reachable.Length);
                int draws = (int)Math.Min((long)group.Remaining + minimum, budget / group.Quantity);
                for (int draw = 1; draw <= draws; draw++)
                {
                    // Reuse the two working arrays while recording totals that meet the minimum.
                    Array.Clear(next, 0, next.Length);
                    for (int total = group.Quantity; total <= budget; total++)
                        foreach (OrderCandidate candidate in group.Candidates)
                            if (candidate.Quantity <= total && exact[total - candidate.Quantity])
                            {
                                next[total] = true;
                                if (draw >= minimum)
                                    combined[total] = true;
                                break;
                            }
                    (exact, next) = (next, exact);
                }
                scratch = exact;
                reachable = combined;
                combined = next;
            }
            return reachable;
        }

        /// <summary>Picks a pool by weight and then draws an eligible order from it.</summary>
        /// <param name="candidates">Nonempty list of entries that still fit this draw.</param>
        /// <param name="pools">Draw pools prepared for the customer.</param>
        /// <returns>Entry that will be split into individual tickets.</returns>
        private static OrderCandidate Pick(List<OrderCandidate> candidates, List<OrderDrawPool> pools)
        {
            // Include only pools with at least one entry that fits this draw.
            double totalPoolWeight = 0d;
            foreach (OrderDrawPool pool in pools)
                if (pool.Weight > 0f && HasCandidate(pool, candidates))
                    totalPoolWeight += pool.Weight;
            double poolChoice = Random.value * totalPoolWeight;
            OrderDrawPool selectedPool = null;
            foreach (OrderDrawPool pool in pools)
                if (pool.Weight > 0f && HasCandidate(pool, candidates))
                {
                    selectedPool = pool;
                    poolChoice -= pool.Weight;
                    if (poolChoice < 0d)
                        break;
                }
            if (selectedPool == null)
                return candidates[0];
            // Apply the chosen pool's selection mode to the entries that fit.
            double totalCandidateWeight = 0d;
            foreach (OrderCandidate candidate in candidates)
                totalCandidateWeight += Weight(selectedPool, candidate);
            double candidateChoice = Random.value * totalCandidateWeight;
            OrderCandidate fallback = candidates[0];
            foreach (OrderCandidate candidate in candidates)
            {
                double weight = Weight(selectedPool, candidate);
                if (weight <= 0d)
                    continue;
                // A draw on the upper edge can fall through. Keep the last eligible entry.
                fallback = candidate;
                candidateChoice -= weight;
                if (candidateChoice < 0d)
                    return candidate;
            }
            return fallback;
        }

        /// <summary>Checks whether the pool can provide an entry that fits this draw.</summary>
        /// <param name="pool">Pool being considered.</param>
        /// <param name="candidates">Entries that fit the remaining slot count.</param>
        /// <returns>True if the pool can draw at least one of these entries.</returns>
        private static bool HasCandidate(OrderDrawPool pool, List<OrderCandidate> candidates)
        {
            foreach (OrderCandidate candidate in candidates)
                if (Weight(pool, candidate) > 0d)
                    return true;
            return false;
        }

        /// <summary>Gets the entry's effective weight for this pool's selection mode.</summary>
        /// <param name="pool">Pool whose entry and selection settings apply.</param>
        /// <param name="candidate">Order, variant or combo to check.</param>
        /// <returns>Saved weight for Weighted Random, one for an equal-chance member, or zero for a missing entry.</returns>
        private static double Weight(OrderDrawPool pool, OrderCandidate candidate)
        {
            return pool.Candidates.TryGetValue(candidate.Name, out float weight)
                ? pool.Selection == OrderSelection.WeightedRandom ? weight : 1d : 0d;
        }

        /// <summary>Creates one ticket per unit in the chosen draw.</summary>
        /// <param name="tickets">List of tickets drawn for this customer.</param>
        /// <param name="candidate">Entry whose quantity sets how many tickets to add.</param>
        /// <param name="owner">Customer owning each new ticket.</param>
        private static void Add(List<OrderTicket> tickets, OrderCandidate candidate, ObjectAvailableOrders owner)
        {
            for (int unit = 0; unit < candidate.Quantity; unit++)
                tickets.Add(new OrderTicket(owner, candidate, owner.Settings.Board));
        }

        #endregion
        #endregion
    }
}
