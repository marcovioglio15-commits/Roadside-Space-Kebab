using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Stores an object's interaction and shared presets with their prefab locations.</summary>
    [CreateAssetMenu(fileName = "Object Master", menuName = "Objects Logic Studio/Object Master Preset")]
    internal sealed class ObjectMasterPreset : ScriptableObject
    {
        #region Types

        /// <summary>Links an interaction preset to the object and card that receive it.</summary>
        [Serializable]
        internal sealed class InteractionEntry
        {
            [Tooltip("Name shown in the import preview.")]
            public string Name;
            [Tooltip("Child path from the master preset's root to the object that owns this card.")]
            public string Path;
            [Tooltip("File ID of the source card, used to map local references during import.")]
            public long SourceId;
            [Tooltip("Position of this card among components of the same type.")]
            public int Index;
            [Tooltip("Complete card preset and its linked settings groups.")]
            public ObjectInteractionPreset Preset;
        }

        /// <summary>Links common item or identity settings to one object in the hierarchy.</summary>
        [Serializable]
        internal sealed class SharedEntry
        {
            [Tooltip("Child path from the master preset's root to the object receiving these settings.")]
            public string Path;
            [Tooltip("Shared identity or item settings.")]
            public ObjectSharedPreset Preset;
        }

        #endregion

        #region Fields

        [Header("Object")]
        [Tooltip("Note shown for this master preset in the library.")]
        public string Description = string.Empty;
        [Tooltip("Prefab this master was captured from. Export can include it with the presets.")]
        public GameObject SourcePrefab;
        [Tooltip("Identity and shared item presets for the root and its children.")]
        public SharedEntry[] Shared = Array.Empty<SharedEntry>();
        [Tooltip("Complete card presets for the root and any captured children.")]
        public InteractionEntry[] Interactions = Array.Empty<InteractionEntry>();
        [Tooltip("Unity version used when the configuration was captured.")]
        [HideInInspector]
        public string UnityVersion;
        [Tooltip("Configuration format used by this preset.")]
        [HideInInspector]
        public int Format = 1;

        #endregion
    }
}
