using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores all saved fields for one component in a reusable preset.</summary>
    [Serializable]
    internal sealed class ObjectComponentPreset
    {
        #region Fields

        [Header("Component")]
        [Tooltip("Component type that can receive these settings.")]
        public string TypeName;
        [Tooltip("Saved fields, including values from modes that are currently off.")]
        public ObjectPresetValue[] Fields = Array.Empty<ObjectPresetValue>();

        #endregion
    }
}
