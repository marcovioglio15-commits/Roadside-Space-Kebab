using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Checks that an insertion leaves compatible magnets for the rest of the recipe.</summary>
    internal sealed class AssemblyCapacity
    {
        #region State

        private int[,] capacity;
        private int[] demand;
        private int[] parents;
        private int[] queue;

        #endregion

        #region Methods

        #region Membership

        /// <summary>Adds the units assigned to any flag in one recipe row.</summary>
        /// <param name="counts">Units already assigned to exactly one flag per inserted object.</param>
        /// <param name="flags">Distinct flags belonging to the group.</param>
        /// <returns>Total assigned units without counting an ingredient twice.</returns>
        internal static long Count(IReadOnlyDictionary<ObjectFlag, int> counts, ObjectFlag[] flags)
        {
            long total = 0;
            if (counts != null)
                foreach (ObjectFlag flag in flags)
                    if (counts.TryGetValue(flag, out int count))
                        total += count;
            return total;
        }

        /// <summary>Checks whether the magnet can accept at least one flag in a recipe row.</summary>
        /// <param name="magnet">Generic or restricted physical slot.</param>
        /// <param name="flags">Recipe alternatives.</param>
        /// <returns>True when at least one alternative can occupy this slot.</returns>
        internal static bool Matches(AssemblyMagnet magnet, ObjectFlag[] flags)
        {
            if (magnet.AnyIngredient)
                return true;
            foreach (ObjectFlag flag in flags)
                if (Array.IndexOf(magnet.Flags, flag) >= 0)
                    return true;
            return false;
        }

        #endregion

        #region Capacity

        /// <summary>Checks whether the required rows and numbered magnets can still be matched after an insertion.</summary>
        /// <param name="settings">Validated recipe and layout.</param>
        /// <param name="counts">Existing progress, or null for an empty product.</param>
        /// <param name="occupied">Magnets already filled, or null for an empty product.</param>
        /// <param name="selected">Slot this ingredient would fill, or -1 to check the empty layout.</param>
        /// <param name="flag">Recipe flag assigned to the incoming ingredient.</param>
        /// <param name="units">Units supplied by the proposed insertion.</param>
        /// <returns>True if the remaining requirements fit in the available magnets.</returns>
        internal bool CanFit(AssemblyProductSettings settings, IReadOnlyDictionary<ObjectFlag, int> counts,
            bool[] occupied = null, int selected = -1, ObjectFlag flag = null, int units = 0)
        {
            // Model each unfinished required row and empty numbered magnet as a required assignment.
            int rows = settings.Ingredients.Length;
            int slots = settings.Magnets.Length;
            int sink = rows + slots + 1;
            int source = sink + 1;
            int destination = source + 1;
            Prepare(destination + 1);
            int inserted = selected >= 0 ? 1 : 0;
            int lastOrder = 0;
            long remainingUnits = 0;
            for (int row = 0; row < rows; row++)
            {
                AssemblyIngredient ingredient = settings.Ingredients[row];
                if (ingredient.Kind == AssemblyIngredientKind.Accidental)
                    continue;
                long remaining = ingredient.Count - Count(counts, ingredient.Flags)
                    - (flag != null && Array.IndexOf(ingredient.Flags, flag) >= 0 ? units : 0);
                if (remaining < 0)
                    return false;
                remainingUnits += remaining;
                Bound(capacity, demand, 0, row + 1, ingredient.Kind == AssemblyIngredientKind.Required && remaining > 0 ? 1 : 0, (int)Math.Min(remaining, slots));
                for (int slot = 0; slot < slots; slot++)
                    if (slot != selected && (occupied == null || !occupied[slot]) && Matches(settings.Magnets[slot], ingredient.Flags))
                        capacity[row + 1, rows + slot + 1] = 1;
            }
            // Every empty numbered slot needs an ingredient, including one emptied by detachment.
            for (int slot = 0; slot < slots; slot++)
            {
                AssemblyMagnet magnet = settings.Magnets[slot];
                lastOrder = Math.Max(lastOrder, magnet.Order);
                if (occupied != null && occupied[slot])
                    inserted++;
                if (slot != selected && (occupied == null || !occupied[slot]))
                    Bound(capacity, demand, rows + slot + 1, sink, magnet.Order > 0 ? 1 : 0, 1);
            }
            if (remainingUnits < lastOrder - inserted)
                return false;
            // Connect the required assignments to the flow solver and check that all can be filled.
            capacity[sink, 0] = slots;
            int needed = 0;
            for (int node = 0; node <= sink; node++)
                if (demand[node] > 0)
                {
                    capacity[source, node] = demand[node];
                    needed += demand[node];
                }
                else if (demand[node] < 0)
                    capacity[node, destination] = -demand[node];
            return Flow(capacity, source, destination) == needed;
        }

        /// <summary>Records the required part of an assignment and leaves any optional capacity to the solver.</summary>
        /// <param name="capacity">Capacity left for each edge.</param>
        /// <param name="demand">Required flow to balance at each node.</param>
        /// <param name="from">Origin node.</param>
        /// <param name="to">Destination node.</param>
        /// <param name="minimum">Required flow.</param>
        /// <param name="maximum">Available flow.</param>
        private static void Bound(int[,] capacity, int[] demand, int from, int to, int minimum, int maximum)
        {
            capacity[from, to] = maximum - minimum;
            demand[from] -= minimum;
            demand[to] += minimum;
        }

        /// <summary>Finds how many required assignments can be filled using compatible slots.</summary>
        /// <param name="capacity">Edge capacities updated as assignments change.</param>
        /// <param name="source">Demand source.</param>
        /// <param name="sink">Demand destination.</param>
        /// <returns>Units of demand satisfied by compatible slot assignments.</returns>
        private int Flow(int[,] capacity, int source, int sink)
        {
            int count = capacity.GetLength(0);
            int total = 0;
            while (true)
            {
                // Find a short route that can fill another assignment or move an earlier one.
                Array.Fill(parents, -1);
                parents[source] = source;
                queue[0] = source;
                int tail = 1;
                for (int head = 0; head < tail && parents[sink] < 0; head++)
                    for (int next = 0; next < count; next++)
                        if (parents[next] < 0 && capacity[queue[head], next] > 0)
                        {
                            parents[next] = queue[head];
                            queue[tail++] = next;
                        }
                if (parents[sink] < 0)
                    return total;
                int amount = int.MaxValue;
                for (int node = sink; node != source; node = parents[node])
                    amount = Math.Min(amount, capacity[parents[node], node]);
                for (int node = sink; node != source; node = parents[node])
                {
                    capacity[parents[node], node] -= amount;
                    capacity[node, parents[node]] += amount;
                }
                total += amount;
            }
        }

        #endregion

        #region Buffers

        /// <summary>Clears the solver buffers or resizes them for a recipe with a different layout size.</summary>
        /// <param name="size">Number of flow nodes needed by this recipe.</param>
        private void Prepare(int size)
        {
            if (demand == null || demand.Length != size)
            {
                capacity = new int[size, size];
                demand = new int[size];
                parents = new int[size];
                queue = new int[size];
            }
            else
            {
                Array.Clear(capacity, 0, capacity.Length);
                Array.Clear(demand, 0, demand.Length);
            }
        }

        #endregion

        #endregion
    }
}
