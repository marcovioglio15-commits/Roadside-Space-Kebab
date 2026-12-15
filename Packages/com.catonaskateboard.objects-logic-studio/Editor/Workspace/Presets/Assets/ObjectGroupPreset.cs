using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Saves one group of settings that another card of the same type can import.</summary>
    internal sealed class ObjectGroupPreset : ScriptableObject
    {
        #region Fields

        [Header("Preset")]
        [Tooltip("Note shown in the preset library.")]
        public string Description = string.Empty;
        [Tooltip("Card type and field paths covered by this group.")]
        [HideInInspector]
        public ObjectGroupInfo Group;
        [Tooltip("Field values and asset or local links saved in this group.")]
        [HideInInspector]
        public ObjectPresetValue[] Values = System.Array.Empty<ObjectPresetValue>();
        [Tooltip("Mode settings needed to show the right fields in a standalone preview.")]
        [HideInInspector]
        public ObjectGroupContext Context;

        #endregion
    }
}
