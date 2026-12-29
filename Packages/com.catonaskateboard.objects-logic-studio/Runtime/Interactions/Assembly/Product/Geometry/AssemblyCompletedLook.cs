using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Applies the first matching finished look and restores the original look when assembly reopens.</summary>
    internal sealed class AssemblyCompletedLook
    {
        #region State

        private readonly HashSet<ObjectFlag> flags = new HashSet<ObjectFlag>();
        private ItemAppearanceChanges[] looks;
        private ItemAppearanceChanges applied;

        #endregion

        #region Methods

        /// <summary>Prepares the finished appearances against the product's original geometry.</summary>
        /// <param name="item">Product item receiving the appearance changes.</param>
        /// <param name="settings">Recipe with the list of finished products.</param>
        /// <param name="warning">Reason an appearance could not bind.</param>
        /// <returns>True when all appearances can be applied and restored.</returns>
        internal bool Bind(ObjectItem item, AssemblyProductSettings settings, out string warning)
        {
            looks = new ItemAppearanceChanges[settings.FinishedProducts.Length];
            warning = string.Empty;
            for (int index = 0; index < settings.FinishedProducts.Length; index++)
                if (!ItemAppearanceChanges.TryPrepare(item, settings.FinishedProducts[index].Appearance, out looks[index], out warning))
                    return false;
            return true;
        }

        /// <summary>Selects and applies a completed appearance for the ingredient flags currently on the product.</summary>
        /// <param name="product">Product whose composition is being refreshed.</param>
        /// <returns>True when the selected look takes the place of the ingredients' renderers.</returns>
        internal bool Refresh(ObjectAssemblyProduct product)
        {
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
            ItemAppearanceChanges next = selected >= 0 ? looks[selected] : null;
            if (applied != next)
            {
                Restore();
                applied = next;
                applied?.Commit();
            }
            return settings.HideIngredients && selected >= 0 && settings.FinishedProducts[selected].Appearance.Meshes.Length > 0;
        }

        /// <summary>Restores the product's original mesh, materials and visibility.</summary>
        internal void Restore()
        {
            applied?.Restore();
            applied = null;
        }

        #endregion
    }
}
