using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves the mode choices that separate settings groups need for their previews.</summary>
    internal sealed class ObjectGroupContext : ScriptableObject
    {
        #region Fields

        [Header("Preview")]
        [Tooltip("Field values that decide which controls are shown in a group preview.")]
        [HideInInspector]
        public ObjectPresetValue[] Values = Array.Empty<ObjectPresetValue>();

        #endregion
    }
}
