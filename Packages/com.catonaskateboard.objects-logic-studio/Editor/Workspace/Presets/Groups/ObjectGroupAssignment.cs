using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Tracks the source of a card's imported settings group.</summary>
    [Serializable]
    internal sealed class ObjectGroupAssignment
    {
        #region Fields

        [Header("Source")]
        [Tooltip("Saved ID for the prefab, card and group assigned to this preset.")]
        public string Key;
        [Tooltip("Group preset last imported into this card.")]
        public ObjectGroupPreset Preset;
        [Tooltip("Preset version at import, used to compare later edits.")]
        public string Baseline;

        #endregion
    }
}
