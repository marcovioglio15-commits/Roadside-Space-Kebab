using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves the common object settings that a master preset can reuse.</summary>
    internal sealed class ObjectSharedPreset : ScriptableObject
    {
        #region Fields

        [Header("Shared settings")]
        [Tooltip("Saved Object Item and Object Identity fields included in this preset.")]
        [HideInInspector]
        public ObjectComponentPreset[] Components = Array.Empty<ObjectComponentPreset>();

        #endregion
    }
}
