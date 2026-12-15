using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Groups the orders that can be drawn together and sets how to pick within the group.</summary>
    [Serializable]
    public sealed class OrderPool
    {
        #region Fields

        [Header("Order Pool")]
        [Tooltip("Unique name for this pool in the catalog.")]
        public string Name = "Order Pool";
        [Tooltip("How likely this pool is to be picked while it has eligible orders.")]
        [Range(0f, 10f)]
        public float Weight = 1f;
        [Tooltip("Give entries equal chance or pick by weight inside this pool.")]
        public OrderSelection Selection;
        [Tooltip("Orders, variants and combos that can be drawn from this pool.")]
        public OrderPoolEntry[] Candidates = Array.Empty<OrderPoolEntry>();

        #endregion
    }

    /// <summary>Links a catalog entry and sets its weight multiplier inside one pool.</summary>
    [Serializable]
    public sealed class OrderPoolEntry
    {
        #region Fields

        [Tooltip("Catalog name of the order, variant or combo to include.")]
        public string Candidate;
        [Tooltip("Multiply the entry's usual weight by this value in Weighted mode.")]
        [Range(0f, 10f)]
        public float Weight = 1f;

        #endregion
    }

    /// <summary>Keeps the entries and weights ready for a draw from this pool.</summary>
    internal sealed class OrderDrawPool
    {
        #region State

        internal readonly string Name;
        internal readonly float Weight;
        internal readonly OrderSelection Selection;
        internal readonly Dictionary<string, float> Candidates = new Dictionary<string, float>(StringComparer.Ordinal);

        #endregion
        #region Methods

        #region Construction

        /// <summary>Creates a draw pool using the catalog's selection settings.</summary>
        /// <param name="name">Pool label from the catalog.</param>
        /// <param name="weight">Chance relative to other pools that still have eligible entries.</param>
        /// <param name="selection">Equal chance or weighted selection inside this pool.</param>
        internal OrderDrawPool(string name, float weight, OrderSelection selection)
        {
            Name = name;
            Weight = weight;
            Selection = selection;
        }

        /// <summary>Adds the entry with its catalog weight multiplied by this pool's setting.</summary>
        /// <param name="candidate">Order, variant or combo selected in the pool.</param>
        /// <param name="weight">Multiplier saved for that entry in this pool.</param>
        internal void Add(OrderCandidate candidate, float weight)
        {
            Candidates.TryAdd(candidate.Name, candidate.Weight * weight);
        }

        #endregion
        #endregion
    }

}
