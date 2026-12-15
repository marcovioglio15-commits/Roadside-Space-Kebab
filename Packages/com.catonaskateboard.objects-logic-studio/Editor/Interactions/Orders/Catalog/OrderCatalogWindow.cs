using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Opens an order catalog in its own Apply and Discard window.</summary>
    public sealed class OrderCatalogWindow : StudioAssetWindow
    {
        #region Properties

        /// <summary>Asset type accepted by this window.</summary>
        protected override System.Type AssetType => typeof(OrderCatalog);

        #endregion

        #region Methods
        #region Window

        /// <summary>Opens the selected catalog for editing.</summary>
        /// <param name="asset">Saved catalog to load into the window.</param>
        public static void Open(OrderCatalog asset)
        {
            GetWindow<OrderCatalogWindow>("Order Catalog").Select(asset);
        }

        /// <summary>Checks the draft's orders and pools before Apply saves the catalog.</summary>
        /// <param name="proposal">Catalog draft to check.</param>
        /// <param name="issue">First setting to fix, or an empty string when valid.</param>
        /// <returns>True if the catalog can be saved.</returns>
        protected override bool Validate(ScriptableObject proposal, out string issue)
        {
            return ((OrderCatalog)proposal).TryValidate(out issue);
        }

        #endregion
        #endregion
    }
}
