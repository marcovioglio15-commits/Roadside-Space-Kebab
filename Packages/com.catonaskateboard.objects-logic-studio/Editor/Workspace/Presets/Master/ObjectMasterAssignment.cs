using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Remembers the last master preset picked for a prefab object.</summary>
    [Serializable]
    internal sealed class ObjectMasterAssignment
    {
        #region Fields

        [Header("Selection")]
        [Tooltip("Prefab object that owns this master selection.")]
        public string Key = string.Empty;
        [Tooltip("Master preset currently selected for the object.")]
        public ObjectMasterPreset Preset;

        #endregion
    }
}
