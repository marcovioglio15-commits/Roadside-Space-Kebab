using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves one complete interaction and the group presets used with it.</summary>
    internal sealed class ObjectInteractionPreset : ScriptableObject
    {
        #region Fields

        [Header("Interaction")]
        [Tooltip("Note shown for this preset in the library.")]
        public string Description = string.Empty;
        [Tooltip("Individual settings groups linked to this preset.")]
        public ObjectGroupPreset[] Groups = Array.Empty<ObjectGroupPreset>();
        [Tooltip("Full card settings captured during export.")]
        [HideInInspector]
        public ObjectComponentPreset Configuration = new ObjectComponentPreset();

        #endregion
    }
}
