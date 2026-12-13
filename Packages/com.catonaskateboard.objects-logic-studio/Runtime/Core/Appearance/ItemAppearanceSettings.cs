using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lists the materials to assign to one renderer.</summary>
    [Serializable]
    public sealed class ItemMaterialReplacement
    {
        #region Fields

        [Header("Material Replacement")]
        [Tooltip("Path to the renderer. Leave empty to use the item's root.")]
        public string Path = string.Empty;
        [Tooltip("Materials to assign in slot order.")]
        public Material[] Materials = Array.Empty<Material>();

        #endregion
    }

    /// <summary>Lists the mesh, material, and visibility changes for an item.</summary>
    [Serializable]
    public sealed class ItemAppearanceSettings
    {
        #region Fields

        [Header("Appearance Changes")]
        [Tooltip("Meshes to replace on this item.")]
        public ContactMeshReplacement[] Meshes = Array.Empty<ContactMeshReplacement>();
        [Tooltip("Materials to replace on this item's renderers.")]
        public ItemMaterialReplacement[] Materials = Array.Empty<ItemMaterialReplacement>();
        [Tooltip("Renderers to show or hide. Their colliders and interactions stay active.")]
        public ItemVisibilitySettings[] Visibility = Array.Empty<ItemVisibilitySettings>();

        #endregion

        #region Properties

        /// <summary>Whether the complete set of lists contains at least one change.</summary>
        public bool HasChanges => Meshes != null && Materials != null && Visibility != null
            && (Meshes.Length > 0 || Materials.Length > 0 || Visibility.Length > 0);

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the saved lists before looking up components on an item.</summary>
        /// <param name="warning">Explains missing data or duplicate paths.</param>
        /// <returns>True when all three lists pass validation.</returns>
        public bool TryValidate(out string warning)
        {
            // An empty list skips that kind of change.
            return TryValidate(Meshes, Materials, out warning) && ItemVisibilityChanges.TryValidate(Visibility, out warning);
        }

        /// <summary>Checks whether an item can receive these changes without saving its current look.</summary>
        /// <param name="item">Item tested for the recipe or interaction.</param>
        /// <returns>True when every change has a valid target on the item.</returns>
        public bool CanBind(ObjectItem item)
        {
            return TryValidateBindings(item, out _);
        }

        /// <summary>Checks for the components needed by the editor's Apply action or a recipe.</summary>
        /// <param name="item">Item that would receive the changes.</param>
        /// <param name="warning">Explains the failed check.</param>
        /// <returns>True when every change can use an existing component.</returns>
        public bool TryValidateBindings(ObjectItem item, out string warning)
        {
            warning = "Appearance replacements require an Object Item and complete replacement lists.";
            if (item == null || Meshes == null || Materials == null || Visibility == null)
                return false;
            // Check each list against the same item before accepting it.
            foreach (ContactMeshReplacement replacement in Meshes)
                if (!ItemAppearanceBindings.TryMesh(item, replacement, out _, out warning))
                    return false;
            foreach (ItemMaterialReplacement replacement in Materials)
                if (!ItemAppearanceBindings.TryRenderer(item, replacement, out _, out warning))
                    return false;
            foreach (ItemVisibilitySettings entry in Visibility)
                if (entry == null || !ItemAppearanceBindings.TryRenderer(item, entry.Path, out _, out warning))
                    return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks the mesh and material lists used by appearance and Slice steps.</summary>
        /// <param name="meshes">Mesh changes to check.</param>
        /// <param name="materials">Material changes to check.</param>
        /// <param name="warning">Explains why the lists could not be accepted.</param>
        /// <returns>True when the paths are unique within each list and every asset is assigned.</returns>
        internal static bool TryValidate(ContactMeshReplacement[] meshes, ItemMaterialReplacement[] materials, out string warning)
        {
            // Duplicate paths would make the last entry win.
            warning = "Assign complete replacement arrays with unique hierarchy selections and non-null assets.";
            if (meshes == null || materials == null)
                return false;
            HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (ContactMeshReplacement mesh in meshes)
                if (mesh == null || !mesh.PrimaryMesh && mesh.Path == null || mesh.Mesh == null || !paths.Add(mesh.PrimaryMesh ? "$primary" : mesh.Path))
                    return false;
            paths.Clear();
            foreach (ItemMaterialReplacement replacement in materials)
            {
                if (replacement == null || replacement.Path == null || !paths.Add(replacement.Path)
                    || replacement.Materials == null || replacement.Materials.Length == 0)
                    return false;
                foreach (Material material in replacement.Materials)
                    if (material == null)
                        return false;
            }
            warning = string.Empty;
            return true;
        }

        #endregion

        #endregion
    }
}
