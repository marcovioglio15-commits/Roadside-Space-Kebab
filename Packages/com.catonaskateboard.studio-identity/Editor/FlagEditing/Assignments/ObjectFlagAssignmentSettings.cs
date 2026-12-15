using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity.Editor
{
    /// <summary>Stores which flag assignments the editor shows and which folders are open.</summary>
    [Serializable]
    internal sealed class ObjectFlagAssignmentSettings
    {
        #region Fields

        [Header("Scope")]
        [Tooltip("Search asset, interaction, order and field names.")]
        public string Search = string.Empty;
        [Tooltip("Search assigned flag names, including edits waiting for Apply.")]
        public string FlagSearch = string.Empty;
        [Tooltip("Hide fields whose flag selection is empty.")]
        public bool HideUnassigned;
        [Tooltip("Show fields on this asset and its referenced settings. Leave empty to scan the project.")]
        public UnityEngine.Object TargetAsset;
        [Tooltip("Include flag selections stored in scene files.")]
        public bool IncludeScenes = true;
        [Tooltip("Include flag selections in package assets.")]
        public bool IncludePackages = true;
        [Tooltip("List shared settings under each prefab or preset that uses them.")]
        public bool FollowSharedAssets = true;
        [Header("Navigation")]
        [Tooltip("Assignment paths that were open when the window was last used.")]
        [HideInInspector]
        public List<string> Expanded = new List<string>();

        #endregion
    }
}
