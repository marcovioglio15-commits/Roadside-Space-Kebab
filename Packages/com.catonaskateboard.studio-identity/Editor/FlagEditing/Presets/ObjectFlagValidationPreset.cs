using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Saves where the Validation tab looks for missing flags and what it offers to clean up.</summary>
    [CreateAssetMenu(menuName = "Studio Identity/Validation Preset", fileName = "Identity Flag Validation")]
    public sealed class ObjectFlagValidationPreset : ScriptableObject
    {
        #region Fields

        [Header("Scope")]
        [Tooltip("Search result paths and property names.")]
        public string Search = string.Empty;
        [Tooltip("Inspect scene files as well as prefabs and other assets.")]
        public bool IncludeScenes = true;
        [Tooltip("Scan package assets too. Read-only matches appear for inspection.")]
        public bool IncludePackages = true;
        [Header("Cleanup")]
        [Tooltip("Include empty entries in flag arrays. An unused single-flag field is valid.")]
        public bool EmptyFlagSlots = true;
        [Tooltip("Validation result paths that were open when the window was last used.")]
        [HideInInspector]
        public System.Collections.Generic.List<string> Expanded = new System.Collections.Generic.List<string>();

        #endregion
    }
}
