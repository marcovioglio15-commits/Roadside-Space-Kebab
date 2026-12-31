using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws prefab meshes in the layout preview without spawning the prefabs.</summary>
    internal sealed class AssemblyPreviewGeometry
    {
        #region State

        /// <summary>Mesh, materials and transform of one preview surface.</summary>
        private readonly struct Entry
        {
            internal readonly Mesh Mesh;
            internal readonly Material[] Materials;
            internal readonly Matrix4x4 Matrix;
            internal readonly int Magnet;
            internal readonly AssemblyFinishedMesh Part;

            #region Methods
            #region Setup

            /// <summary>Saves one surface during a preview refresh.</summary>
            /// <param name="mesh">Mesh to draw.</param>
            /// <param name="materials">Materials to use for its submeshes.</param>
            /// <param name="matrix">Mesh transform relative to the product or guide root.</param>
            /// <param name="magnet">Magnet index, or minus one for the product itself.</param>
            /// <param name="part">Editable finished mesh whose transform can change while a handle is dragged.</param>
            internal Entry(Mesh mesh, Material[] materials, Matrix4x4 matrix, int magnet, AssemblyFinishedMesh part = null)
            {
                Mesh = mesh;
                Materials = materials;
                Matrix = matrix;
                Magnet = magnet;
                Part = part;
            }

            #endregion
            #endregion
        }

        private readonly List<Entry> entries = new List<Entry>();
        private Material previewMaterial;

        #endregion

        #region Methods

        #region Geometry

        /// <summary>Rebuilds the draw list for the product and its ingredient guides.</summary>
        /// <param name="product">Product, container or table shown in the preview.</param>
        /// <param name="settings">Magnets and guide prefabs in the current layout.</param>
        /// <param name="completed">True to show the finished product and any final appearance changes.</param>
        /// <param name="variant">Finished Products index to preview, or minus one for the default.</param>
        internal void Refresh(GameObject product, AssemblyProductSettings settings, bool completed, int variant = -1)
        {
            // Read meshes and materials directly so previewing a prefab cannot run its scripts.
            entries.Clear();
            AssemblyAppearanceVariant look = completed
                ? variant >= 0 && settings.FinishedProducts != null && variant < settings.FinishedProducts.Length
                    ? settings.FinishedProducts[variant] : settings.DefaultFinishedProduct
                : null;
            Add(product, -1, false, look?.Appearance);
            AddComposition(look, -1, Matrix4x4.identity);
            if (settings.HideIngredients && look?.HasMesh == true)
                return;
            for (int index = 0; index < settings.Magnets.Length; index++)
                if (settings.Magnets[index]?.PreviewPrefab != null)
                    Add(settings.Magnets[index].PreviewPrefab, index, true, settings.Magnets[index].Appearance,
                        completed ? settings.Magnets[index].CompletedAppearance : null);
        }

        /// <summary>Draws the cached surfaces at the current magnet poses.</summary>
        /// <param name="preview">Editor preview renderer.</param>
        /// <param name="settings">Working layout after the latest handle edits.</param>
        internal void Draw(PreviewRenderUtility preview, AssemblyProductSettings settings)
        {
            // Moving a magnet changes its draw matrix. Its cached mesh and materials can stay.
            foreach (Entry entry in entries)
            {
                if (entry.Mesh == null || entry.Part != null && !entry.Part.HasValidPose || entry.Materials.Length == 0
                    || entry.Magnet >= 0 && (entry.Magnet >= settings.Magnets.Length || !AssemblyValidation.ValidMagnet(settings.Magnets[entry.Magnet])))
                    continue;
                Matrix4x4 matrix = Placement(entry, settings);
                for (int submesh = 0; submesh < entry.Mesh.subMeshCount; submesh++)
                {
                    Material material = entry.Materials[Mathf.Min(submesh, entry.Materials.Length - 1)];
                    if (material == null && entry.Part != null)
                        material = previewMaterial;
                    if (material != null)
                        preview.DrawMesh(entry.Mesh, matrix, material, submesh);
                }
            }
        }

        /// <summary>Finds the bounds the preview camera should frame.</summary>
        /// <param name="settings">Current slot layout.</param>
        /// <param name="selected">Magnet index to frame, or minus one to frame the full layout.</param>
        /// <param name="selectedPart">Optional finished mesh part to frame on its own.</param>
        /// <returns>Bounds of the requested geometry and magnet positions in product space.</returns>
        internal Bounds Bounds(AssemblyProductSettings settings, int selected = -1, AssemblyFinishedMesh selectedPart = null)
        {
            // Include the empty magnet point, then fit all eight corners of each drawn mesh.
            Bounds result = new Bounds(selectedPart?.HasValidPose == true ? selectedPart.Position
                : selected >= 0 && selected < settings.Magnets.Length && AssemblyValidation.ValidMagnet(settings.Magnets[selected])
                ? settings.Magnets[selected].Position : Vector3.zero, Vector3.one * 0.1f);
            foreach (Entry entry in entries)
            {
                if (selectedPart != null && entry.Part != selectedPart || selected >= 0 && entry.Magnet != selected
                    || entry.Mesh == null || entry.Part != null && !entry.Part.HasValidPose
                    || entry.Magnet >= 0 && (entry.Magnet >= settings.Magnets.Length || !AssemblyValidation.ValidMagnet(settings.Magnets[entry.Magnet])))
                    continue;
                Matrix4x4 matrix = Placement(entry, settings);
                Bounds bounds = entry.Mesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                    result.Encapsulate(matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f))));
            }
            if (selected < 0 && selectedPart == null)
                foreach (AssemblyMagnet magnet in settings.Magnets)
                    if (AssemblyValidation.ValidMagnet(magnet))
                        result.Encapsulate(magnet.Position);
            return result;
        }

        /// <summary>Reads one prefab's surfaces and applies its preview appearance in order.</summary>
        /// <param name="source">Product or ingredient guide to draw.</param>
        /// <param name="magnet">Guide magnet index, or minus one for the product.</param>
        /// <param name="includeRootScale">True to keep the ingredient's root scale in its guide.</param>
        /// <param name="appearance">Appearance to use when the piece is placed.</param>
        /// <param name="completion">Changes to apply over placement when the recipe finishes, if any.</param>
        private void Add(GameObject source, int magnet, bool includeRootScale, ItemAppearanceSettings appearance, ItemAppearanceSettings completion = null)
        {
            Matrix4x4 basis = (includeRootScale ? Matrix4x4.Scale(source.transform.localScale) : Matrix4x4.identity)
                * source.transform.worldToLocalMatrix;
            // An assembled ingredient starts with its own completed look before this recipe places it.
            AssemblyAppearanceVariant guideLook = magnet >= 0 && source.TryGetComponent(out ObjectAssemblyProduct guide)
                ? guide.Settings.DefaultFinishedProduct : null;
            AddComposition(guideLook, magnet, Matrix4x4.Scale(source.transform.localScale));
            Transform primaryMesh = ItemAppearanceBindings.PrimaryMesh(source.GetComponent<ObjectItem>());
            foreach (Renderer renderer in source.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not (SkinnedMeshRenderer or MeshRenderer)
                    || !InteractionHierarchy.ActiveWithin(renderer.transform, source.transform))
                    continue;
                Mesh mesh = renderer switch
                {
                    SkinnedMeshRenderer skinned => skinned.sharedMesh,
                    MeshRenderer regular when regular.TryGetComponent(out MeshFilter filter) => filter.sharedMesh,
                    _ => null
                };
                Material[] materials = renderer.sharedMaterials;
                string path = AnimationUtility.CalculateTransformPath(renderer.transform, source.transform);
                bool visible = renderer.enabled;
                bool isPrimary = renderer.transform == primaryMesh;
                // Later layers can hide or show a surface the earlier layer used.
                ApplyAppearance(guideLook?.Appearance, path, isPrimary, ref mesh, ref materials, ref visible);
                ApplyAppearance(appearance, path, isPrimary, ref mesh, ref materials, ref visible);
                ApplyAppearance(completion, path, isPrimary, ref mesh, ref materials, ref visible);
                if (visible && mesh != null)
                    entries.Add(new Entry(mesh, materials, basis * renderer.transform.localToWorldMatrix, magnet));
            }
        }

        /// <summary>Adds the extra meshes from a selected finished look to the preview.</summary>
        /// <param name="look">Finished product whose parts should be displayed.</param>
        /// <param name="magnet">Guide magnet index, or minus one for the preview product.</param>
        /// <param name="basis">Transform inherited from the guide prefab.</param>
        private void AddComposition(AssemblyAppearanceVariant look, int magnet, Matrix4x4 basis)
        {
            if (look?.MeshParts == null)
                return;
            foreach (AssemblyFinishedMesh part in look.MeshParts)
                if (part?.Mesh != null)
                {
                    if (previewMaterial == null)
                        previewMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
                    entries.Add(new Entry(part.Mesh, part.Materials is { Length: > 0 } ? part.Materials : new[] { previewMaterial },
                        basis, magnet, part));
                }
        }

        /// <summary>Applies one appearance layer to the draw data while leaving the source prefab untouched.</summary>
        /// <param name="appearance">Appearance at one stage of assembly.</param>
        /// <param name="path">Path to the renderer relative to its prefab root.</param>
        /// <param name="isPrimary">True if this renderer is on the source's main mesh branch.</param>
        /// <param name="mesh">Current preview mesh to update if the layer replaces it.</param>
        /// <param name="materials">Current materials to update if the layer replaces them.</param>
        /// <param name="visible">Current visibility to update if the layer changes it.</param>
        private static void ApplyAppearance(ItemAppearanceSettings appearance, string path, bool isPrimary, ref Mesh mesh, ref Material[] materials, ref bool visible)
        {
            if (appearance == null)
                return;
            // Apply matching entries only. Drafts can still contain incomplete rows.
            if (appearance.Meshes != null)
                foreach (ContactMeshReplacement replacement in appearance.Meshes)
                    if (replacement != null && replacement.Mesh != null && (replacement.PrimaryMesh ? isPrimary : replacement.Path == path))
                        mesh = replacement.Mesh;
            if (appearance.Materials != null)
                foreach (ItemMaterialReplacement replacement in appearance.Materials)
                    if (replacement != null && replacement.Path == path && replacement.Materials != null)
                        materials = replacement.Materials;
            if (appearance.Visibility != null)
                foreach (ItemVisibilitySettings entry in appearance.Visibility)
                    if (entry != null && entry.Path == path)
                        visible = entry.Visible;
        }

        /// <summary>Places an ingredient guide at its magnet, including scale and rotation.</summary>
        /// <param name="entry">Cached preview surface.</param>
        /// <param name="settings">Current working layout.</param>
        /// <returns>Mesh draw matrix in product space.</returns>
        private static Matrix4x4 Placement(Entry entry, AssemblyProductSettings settings)
        {
            // The product stays at the preview origin. Only guides use the magnet transform.
            Matrix4x4 matrix = entry.Part == null ? entry.Matrix : entry.Matrix
                * Matrix4x4.TRS(entry.Part.Position, Quaternion.Euler(entry.Part.Rotation), entry.Part.Scale);
            if (entry.Magnet < 0 || entry.Magnet >= settings.Magnets.Length)
                return matrix;
            AssemblyMagnet magnet = settings.Magnets[entry.Magnet];
            return Matrix4x4.TRS(magnet.Position, Quaternion.Euler(magnet.Rotation), magnet.Scale) * matrix;
        }

        #endregion

        #endregion
    }
}
