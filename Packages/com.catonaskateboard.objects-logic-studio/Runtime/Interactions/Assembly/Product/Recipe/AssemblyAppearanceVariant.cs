using System;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets the look of a finished product for an ingredient flag combination or as the default.</summary>
    [Serializable]
    public sealed class AssemblyAppearanceVariant
    {
        #region Fields

        [Tooltip("Each flag must be present on an attached ingredient. Leave all flags empty to make this the default look.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Mesh, material and visibility changes applied when this finished product is selected.")]
        public ItemAppearanceSettings Appearance = new ItemAppearanceSettings();

        #endregion
    }
}
