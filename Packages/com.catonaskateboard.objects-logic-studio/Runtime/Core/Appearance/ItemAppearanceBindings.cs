using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds the item's mesh and renderer targets for editor and gameplay checks.</summary>
    internal static class ItemAppearanceBindings
    {
        #region Methods

        #region Targets

        /// <summary>Finds the mesh branch and checks for the required mesh and collider components.</summary>
        /// <param name="item">Item receiving the mesh.</param>
        /// <param name="replacement">New mesh and whether to update the collider.</param>
        /// <param name="target">Transform with the required components.</param>
        /// <param name="warning">Explains why the mesh cannot be assigned.</param>
        /// <returns>True when the selected branch can use the new mesh.</returns>
        internal static bool TryMesh(ObjectItem item, ContactMeshReplacement replacement, out Transform target, out string warning)
        {
            target = null;
            warning = "Assign a mesh replacement and its mesh asset.";
            if (replacement == null || replacement.Mesh == null)
                return false;
            // Choose between the item's main mesh and a path saved in the settings.
            if (replacement.PrimaryMesh)
            {
                target = PrimaryMesh(item);
                warning = target != null ? string.Empty : "Select an explicit mesh path. The item needs one directly owned visible mesh for Primary Mesh.";
            }
            else if (!TryTarget(item, replacement.Path, out target, out warning))
                return false;
            if (target == null)
                return false;
            // A collider is required only when the change includes collision geometry.
            if (target.GetComponent<MeshFilter>() == null && target.GetComponent<SkinnedMeshRenderer>() == null)
                warning = Describe(item, replacement.Path) + " needs a MeshFilter or SkinnedMeshRenderer. Select an existing mesh target or add its components in the prefab.";
            else if (replacement.UpdateCollider && target.GetComponent<MeshCollider>() == null)
                warning = Describe(item, replacement.Path) + " needs a MeshCollider while Update Collider is enabled.";
            return warning.Length == 0;
        }

        /// <summary>Finds the mesh used for automatic ingredient appearance changes.</summary>
        /// <param name="item">Item that owns the mesh.</param>
        /// <returns>Saved dock mesh or the sole eligible mesh. Null when there is no clear choice.</returns>
        internal static Transform PrimaryMesh(ObjectItem item)
        {
            if (item == null)
                return null;
            // While docked, keep using the mesh saved before the preview hid it.
            if (item.TryGetComponent(out ObjectGrab grab) && grab.Dock != null)
                return grab.Dock.PrimaryMesh;
            // Look for one active mesh on the item itself. Skip nested items and fill visuals.
            Transform selected = null;
            foreach (Renderer renderer in item.AppearanceRenderers)
            {
                if (!renderer.enabled || renderer is not (MeshRenderer or SkinnedMeshRenderer)
                    || renderer.GetComponentInParent<ObjectItem>(true) != item || !item.Owns(renderer.transform)
                    || renderer.GetComponentInParent<InventoryVisualInstance>(true) != null
                    || renderer.GetComponentInParent<AssemblyFinishedVisual>(true) != null
                    || !InteractionHierarchy.ActiveWithin(renderer.transform, item.transform)
                    || renderer is MeshRenderer && renderer.GetComponent<MeshFilter>() == null)
                    continue;
                if (selected != null)
                    return null;
                selected = renderer.transform;
            }
            return selected;
        }

        /// <summary>Finds the renderer for a material replacement before saving its slots.</summary>
        /// <param name="item">Item receiving the materials.</param>
        /// <param name="replacement">Material settings with the target path.</param>
        /// <param name="renderer">Renderer found on the item.</param>
        /// <param name="warning">Explains why the renderer could not be found.</param>
        /// <returns>True when the selected renderer belongs to this item.</returns>
        internal static bool TryRenderer(ObjectItem item, ItemMaterialReplacement replacement, out Renderer renderer, out string warning)
        {
            renderer = null;
            warning = "Assign a material replacement.";
            return replacement != null && TryRenderer(item, replacement.Path, out renderer, out warning);
        }

        /// <summary>Finds an existing renderer for a material or visibility change.</summary>
        /// <param name="item">Item that owns the renderer.</param>
        /// <param name="path">Path from the item root.</param>
        /// <param name="renderer">Renderer found at the path.</param>
        /// <param name="warning">Explains an invalid path or missing renderer.</param>
        /// <returns>True when the path points to a renderer on this item.</returns>
        internal static bool TryRenderer(ObjectItem item, string path, out Renderer renderer, out string warning)
        {
            renderer = null;
            if (!TryTarget(item, path, out Transform target, out warning))
                return false;
            if (!target.TryGetComponent(out renderer))
                warning = Describe(item, path) + " needs a Renderer.";
            return warning.Length == 0;
        }

        /// <summary>Checks that a saved path leads to one branch on the same item.</summary>
        /// <param name="item">Item that should own the branch.</param>
        /// <param name="path">Path from the item root. Empty selects the root.</param>
        /// <param name="target">Branch found at the path.</param>
        /// <param name="warning">Explains a missing, ambiguous, or separately owned branch.</param>
        /// <returns>True when the path identifies one branch on the item.</returns>
        private static bool TryTarget(ObjectItem item, string path, out Transform target, out string warning)
        {
            target = null;
            warning = "Appearance replacements require an Object Item and a selected hierarchy target.";
            if (item == null || path == null)
                return false;
            target = ItemMeshChanges.Resolve(item.transform, path);
            warning = target == null ? Describe(item, path) + " is missing or ambiguous. Select its target again."
                : !item.Owns(target) ? Describe(item, path) + " belongs to a different Object Item." : string.Empty;
            return warning.Length == 0;
        }

        /// <summary>Names the item and branch in an appearance warning.</summary>
        /// <param name="item">Item checked for the change.</param>
        /// <param name="path">Path from the item root.</param>
        /// <returns>Item name and path, or the item name and Root.</returns>
        private static string Describe(ObjectItem item, string path)
        {
            return $"'{item.name}' / {(path.Length == 0 || path == "." ? "Root" : path)}";
        }

        #endregion

        #endregion
    }
}
