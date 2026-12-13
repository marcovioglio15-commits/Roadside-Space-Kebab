using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Chooses a catalog for one spawn number or from that number onward.</summary>
    public enum OrderSpawnMatch { Exact, From }

    /// <summary>Changes the catalog used when this prefab reaches a spawn count.</summary>
    [Serializable]
    public sealed class OrderSpawnCatalog
    {
        #region Fields

        [Header("Spawn Catalog")]
        [Tooltip("Exact applies to one spawn. From applies until a later threshold. Exact wins if both match.")]
        public OrderSpawnMatch Match;
        [Tooltip("Spawn number for this prefab since Play Mode started. Starts at one and continues across days.")]
        public int Spawn = 1;
        [Tooltip("Catalog to draw when this spawn matches the rule.")]
        public OrderCatalog Catalog;

        #endregion
    }
}
