using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds the ingredient appearance changes that all matching recipes share.</summary>
    internal sealed class ItemAppearanceConsensus
    {
        #region State

        private readonly ObjectItem item;
        private readonly List<ContactMeshReplacement> meshes = new List<ContactMeshReplacement>();
        private readonly List<ItemMaterialReplacement> materials = new List<ItemMaterialReplacement>();
        private readonly List<ItemVisibilitySettings> visibility = new List<ItemVisibilitySettings>();
        private bool initialized;

        #endregion

        #region Methods

        #region Intersection

        /// <summary>Keeps the ingredient used to compare recipe targets before its preview changes.</summary>
        /// <param name="item">Ingredient being inserted.</param>
        internal ItemAppearanceConsensus(ObjectItem item)
        {
            this.item = item;
        }

        /// <summary>Limits the preview to changes also requested by this recipe.</summary>
        /// <param name="settings">Recipe appearance for the chosen magnet.</param>
        internal void Include(ItemAppearanceSettings settings)
        {
            // Copy mesh entries because later recipes can turn off collider changes.
            if (!initialized)
            {
                foreach (ContactMeshReplacement mesh in settings.Meshes)
                    meshes.Add(new ContactMeshReplacement
                        { Path = mesh.Path, PrimaryMesh = mesh.PrimaryMesh, Mesh = mesh.Mesh, UpdateCollider = mesh.UpdateCollider });
                materials.AddRange(settings.Materials);
                visibility.AddRange(settings.Visibility);
                initialized = true;
                return;
            }
            // Compare each kind of change separately. Recipes may agree on the mesh alone.
            for (int index = meshes.Count - 1; index >= 0; index--)
                if (!Matches(meshes[index], settings.Meshes))
                    meshes.RemoveAt(index);
            for (int index = materials.Count - 1; index >= 0; index--)
                if (!Matches(materials[index], settings.Materials))
                    materials.RemoveAt(index);
            for (int index = visibility.Count - 1; index >= 0; index--)
                if (!Matches(visibility[index], settings.Visibility))
                    visibility.RemoveAt(index);
        }

        /// <summary>Builds the preview for an ingredient while several recipes still match.</summary>
        /// <returns>Appearance settings containing only the shared changes.</returns>
        internal ItemAppearanceSettings Build()
        {
            return new ItemAppearanceSettings { Meshes = meshes.ToArray(), Materials = materials.ToArray(), Visibility = visibility.ToArray() };
        }

        #endregion

        #region Matching

        /// <summary>Compares mesh targets and drops the collider change if this recipe skips it.</summary>
        /// <param name="mesh">Mesh change kept by the preview so far.</param>
        /// <param name="alternatives">Mesh changes from the next matching recipe.</param>
        /// <returns>True when the recipe uses the same mesh on the same branch.</returns>
        private bool Matches(ContactMeshReplacement mesh, ContactMeshReplacement[] alternatives)
        {
            if (!ItemAppearanceBindings.TryMesh(item, mesh, out Transform target, out _))
                return false;
            foreach (ContactMeshReplacement other in alternatives)
                if (mesh.Mesh == other.Mesh && ItemAppearanceBindings.TryMesh(item, other, out Transform candidate, out _) && target == candidate)
                {
                    mesh.UpdateCollider &= other.UpdateCollider;
                    return true;
                }
            return false;
        }

        /// <summary>Compares the renderer and its material slots across recipes.</summary>
        /// <param name="replacement">Material change kept by the preview so far.</param>
        /// <param name="alternatives">Material changes from the next matching recipe.</param>
        /// <returns>True when the recipe uses the same materials in the same order on the same renderer.</returns>
        private bool Matches(ItemMaterialReplacement replacement, ItemMaterialReplacement[] alternatives)
        {
            if (!ItemAppearanceBindings.TryRenderer(item, replacement, out Renderer target, out _))
                return false;
            foreach (ItemMaterialReplacement other in alternatives)
                if (ItemAppearanceBindings.TryRenderer(item, other, out Renderer candidate, out _) && target == candidate
                    && SameMaterials(replacement.Materials, other.Materials))
                    return true;
            return false;
        }

        /// <summary>Checks whether the next recipe shows or hides the same renderer.</summary>
        /// <param name="entry">Visibility change kept by the preview so far.</param>
        /// <param name="alternatives">Visibility changes from the next matching recipe.</param>
        /// <returns>True when the recipe requests the same state on the same renderer.</returns>
        private bool Matches(ItemVisibilitySettings entry, ItemVisibilitySettings[] alternatives)
        {
            if (!ItemAppearanceBindings.TryRenderer(item, entry.Path, out Renderer target, out _))
                return false;
            foreach (ItemVisibilitySettings other in alternatives)
                if (entry.Visible == other.Visible && ItemAppearanceBindings.TryRenderer(item, other.Path, out Renderer candidate, out _)
                    && target == candidate)
                    return true;
            return false;
        }

        /// <summary>Compares material assets in slot order.</summary>
        /// <param name="first">Material slots kept by the preview so far.</param>
        /// <param name="second">Material slots from another recipe.</param>
        /// <returns>True when both lists use the same material in every slot.</returns>
        private static bool SameMaterials(Material[] first, Material[] second)
        {
            if (first.Length != second.Length)
                return false;
            for (int index = 0; index < first.Length; index++)
                if (first[index] != second[index])
                    return false;
            return true;
        }

        #endregion

        #endregion
    }
}
