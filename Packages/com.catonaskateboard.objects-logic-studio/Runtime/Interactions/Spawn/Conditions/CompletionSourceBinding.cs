using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Links a saved source card ID to the local prefab instance that can report it.</summary>
    [Serializable]
    internal sealed class CompletionSourceBinding
    {
        #region Fields

        [Tooltip("Asset GUID and card file ID saved when the spawn rule is applied.")]
        public string Identity = string.Empty;
        [Tooltip("Root of the source prefab. Each clone uses its own root for completion counts.")]
        public Transform Root;

        #endregion
    }
}
