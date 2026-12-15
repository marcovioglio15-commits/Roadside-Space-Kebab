using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Applies and restores mesh changes for contact, Slice, and assembly steps.</summary>
    internal sealed class ItemMeshChanges
    {
        #region Bindings

        /// <summary>Stores the components and mesh references needed to apply or undo one change.</summary>
        private readonly struct MeshBinding
        {
            internal readonly MeshFilter Filter;
            internal readonly SkinnedMeshRenderer Skin;
            internal readonly MeshCollider Collider;
            internal readonly MeshCollider Proxy;
            internal readonly Mesh Mesh;
            internal readonly Mesh OriginalFilter;
            internal readonly Mesh OriginalSkin;
            internal readonly Mesh OriginalCollider;
            internal readonly Mesh OriginalProxy;

            /// <summary>Saves the current meshes before the step replaces them.</summary>
            /// <param name="target">Branch that will receive the mesh.</param>
            /// <param name="replacement">New mesh and whether to update the collider.</param>
            internal MeshBinding(Transform target, ContactMeshReplacement replacement)
            {
                // Find the parts once, including any collider proxy on the assembly.
                Filter = target.GetComponent<MeshFilter>();
                Skin = target.GetComponent<SkinnedMeshRenderer>();
                Collider = replacement.UpdateCollider ? target.GetComponent<MeshCollider>() : null;
                ObjectAssemblyPart part = Collider != null ? target.GetComponentInParent<ObjectAssemblyPart>() : null;
                Proxy = part != null ? part.Proxy(Collider) as MeshCollider : null;
                Mesh = replacement.Mesh;
                OriginalFilter = Filter != null ? Filter.sharedMesh : null;
                OriginalSkin = Skin != null ? Skin.sharedMesh : null;
                OriginalCollider = Collider != null ? Collider.sharedMesh : null;
                OriginalProxy = Proxy != null ? Proxy.sharedMesh : null;
            }
        }

        #endregion

        #region State

        private readonly MeshBinding[] meshes;
        private readonly ObjectGrab grab;

        #endregion

        #region Methods

        #region Preparation

        /// <summary>Keeps the prepared changes and the grab component that uses the mesh for carrying.</summary>
        /// <param name="item">Item whose meshes will change.</param>
        /// <param name="bindings">Components and saved mesh references.</param>
        private ItemMeshChanges(ObjectItem item, MeshBinding[] bindings)
        {
            grab = item.GetComponent<ObjectGrab>();
            meshes = bindings;
        }

        /// <summary>Finds all mesh targets and saves their original geometry before the step.</summary>
        /// <param name="item">Item whose meshes will change.</param>
        /// <param name="replacements">New meshes and their collider settings.</param>
        /// <param name="changes">Prepared change, ready to commit.</param>
        /// <param name="warning">Explains invalid data or a missing component.</param>
        /// <returns>True when every requested mesh can be assigned.</returns>
        internal static bool TryPrepare(ObjectItem item, ContactMeshReplacement[] replacements, out ItemMeshChanges changes, out string warning)
        {
            changes = null;
            warning = "Mesh replacements require an Object Item and a complete list.";
            if (item == null || replacements == null)
                return false;
            // End elastic deformation before saving the meshes so restore uses their resting shape.
            if (replacements.Length > 0 && item.TryGetComponent(out ObjectElasticDeformation elastic))
                elastic.RestoreGeometry();
            MeshBinding[] bindings = new MeshBinding[replacements.Length];
            for (int index = 0; index < replacements.Length; index++)
            {
                ContactMeshReplacement replacement = replacements[index];
                if (!ItemAppearanceBindings.TryMesh(item, replacement, out Transform branch, out warning))
                    return false;
                bindings[index] = new MeshBinding(branch, replacement);
            }
            changes = new ItemMeshChanges(item, bindings);
            warning = string.Empty;
            return true;
        }

        /// <summary>Follows a saved path from the item to an appearance target.</summary>
        /// <param name="root">Item root.</param>
        /// <param name="path">Child names separated by slashes. Empty or a dot selects the root.</param>
        /// <returns>The matching branch, or null if a name is missing or repeated at the same level.</returns>
        internal static Transform Resolve(Transform root, string path)
        {
            if (string.IsNullOrEmpty(path) || path == ".")
                return root;
            foreach (string segment in path.Split('/'))
            {
                // Reject duplicate sibling names instead of picking one by hierarchy order.
                Transform found = null;
                foreach (Transform child in root)
                    if (child.name == segment)
                    {
                        if (found != null)
                            return null;
                        found = child;
                    }
                if (found == null)
                    return null;
                root = found;
            }
            return root;
        }

        #endregion

        #region Commit

        /// <summary>Installs the new meshes when the step commits.</summary>
        internal void Commit()
        {
            Apply(false);
        }

        /// <summary>Puts back the meshes saved before the step.</summary>
        internal void Restore()
        {
            Apply(true);
        }

        /// <summary>Changes the mesh references and updates the shape used for carrying.</summary>
        /// <param name="restore">Restore the old meshes when true. Assign the new ones otherwise.</param>
        private void Apply(bool restore)
        {
            // Update the visible mesh and any collider included in the change.
            foreach (MeshBinding mesh in meshes)
            {
                if (mesh.Filter != null)
                    mesh.Filter.sharedMesh = restore ? mesh.OriginalFilter : mesh.Mesh;
                if (mesh.Skin != null)
                    mesh.Skin.sharedMesh = restore ? mesh.OriginalSkin : mesh.Mesh;
                if (mesh.Collider != null)
                    mesh.Collider.sharedMesh = restore ? mesh.OriginalCollider : mesh.Mesh;
                if (mesh.Proxy != null)
                    mesh.Proxy.sharedMesh = restore ? mesh.OriginalProxy : mesh.Mesh;
            }
            // Rebuild carry geometry once, after all mesh references are set.
            if (meshes.Length > 0 && grab != null)
                grab.RefreshCarryGeometry();
        }

        #endregion

        #endregion
    }
}
