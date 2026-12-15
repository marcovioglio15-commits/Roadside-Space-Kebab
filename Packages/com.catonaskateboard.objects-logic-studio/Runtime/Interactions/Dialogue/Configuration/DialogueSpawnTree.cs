using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Uses another dialogue tree at a given spawn number.</summary>
    [Serializable]
    public sealed class DialogueSpawnTree
    {
        #region Fields
        [Header("Spawn Tree")]
        [Tooltip("Exact matches this spawn only. From matches this spawn and later ones. Exact wins over any From rule.")]
        public OrderSpawnMatch Match;
        [Tooltip("Prefab spawn number, starting at one. Uses the same count as Available Orders.")]
        [Range(1, 10000)]
        public int Spawn = 1;
        [Tooltip("Dialogue tree used when this rule matches.")]
        public DialogueTree Tree;
        #endregion
    }
}
