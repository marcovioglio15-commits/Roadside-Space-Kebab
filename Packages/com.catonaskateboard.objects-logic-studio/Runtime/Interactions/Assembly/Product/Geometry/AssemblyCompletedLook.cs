using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Applies the first matching finished look and restores the original look when assembly reopens.</summary>
    internal sealed class AssemblyCompletedLook
    {
        #region State

        private readonly HashSet<ObjectFlag> flags = new HashSet<ObjectFlag>();
        private ItemAppearanceChanges[] looks;
        private GameObject[] compositions;
        private int applied = -1;

        #endregion

        #region Methods

        /// <summary>Prepares the finished appearances against the product's original geometry.</summary>
        /// <param name="item">Product item receiving the appearance changes.</param>
        /// <param name="settings">Recipe with the list of finished products.</param>
        /// <param name="warning">Reason an appearance could not bind.</param>
        /// <returns>True when all appearances can be applied and restored.</returns>
        internal bool Bind(ObjectItem item, AssemblyProductSettings settings, out string warning)
        {
            Restore();
            if (compositions != null)
                foreach (GameObject composition in compositions)
                    if (composition != null)
                        Object.Destroy(composition);
            looks = new ItemAppearanceChanges[settings.FinishedProducts.Length];
            compositions = new GameObject[looks.Length];
            warning = string.Empty;
            for (int index = 0; index < settings.FinishedProducts.Length; index++)
                if (!ItemAppearanceChanges.TryPrepare(item, settings.FinishedProducts[index].Appearance, out looks[index], out warning))
                    return false;
            return true;
        }

        /// <summary>Selects and applies a completed appearance for the ingredient flags currently on the product.</summary>
        /// <param name="product">Product whose composition is being refreshed.</param>
        /// <param name="addedRenderers">True if a visual group was created and needs new renderer bindings.</param>
        /// <returns>True when the selected look takes the place of the ingredients' renderers.</returns>
        internal bool Refresh(ObjectAssemblyProduct product, out bool addedRenderers)
        {
            addedRenderers = false;
            if (!product.IsFinalized)
            {
                Restore();
                return false;
            }
            AssemblyProductSettings settings = product.Settings;
            if (looks.Length == 0)
                return false;
            flags.Clear();
            product.CollectIngredientFlags(flags);
            int selected = settings.FindFinishedProduct(flags);
            if (selected < 0)
            {
                Restore();
                return false;
            }
            AssemblyAppearanceVariant variant = settings.FinishedProducts[selected];
            if (applied != selected)
            {
                Restore();
                applied = selected;
                looks[selected].Commit();
                if (variant.MeshParts.Length > 0)
                {
                    if (compositions[selected] == null)
                    {
                        compositions[selected] = AssemblyFinishedVisual.Create(product.transform, variant.MeshParts);
                        addedRenderers = true;
                    }
                    compositions[selected].SetActive(true);
                }
            }
            return settings.HideIngredients && variant.HasMesh;
        }

        /// <summary>Hides the composition and restores the original mesh, materials and visibility.</summary>
        internal void Restore()
        {
            if (applied < 0)
                return;
            if (compositions[applied] != null)
                compositions[applied].SetActive(false);
            looks[applied].Restore();
            applied = -1;
        }

        #endregion
    }
}
