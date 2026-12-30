using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps ingredients on the table while more than one recipe still fits.</summary>
    internal sealed class AssemblyPendingIngredients
    {
        #region State

        private readonly List<AssemblyIngredientDock> docks = new List<AssemblyIngredientDock>();
        private readonly Dictionary<ObjectItem, uint> withdrawn = new Dictionary<ObjectItem, uint>();
        private readonly List<ObjectItem> removed = new List<ObjectItem>();
        private readonly AssemblyIngredientSelection selection = new AssemblyIngredientSelection();
        private readonly AssemblyPreviewAppearance appearance = new AssemblyPreviewAppearance();

        #endregion

        #region Properties

        /// <summary>Changes when a waiting ingredient joins or leaves the table.</summary>
        internal uint Revision { get; private set; }
        /// <summary>True while this station has ingredients waiting on magnets.</summary>
        internal bool HasIngredients => docks.Count > 0;

        #endregion

        #region Methods

        #region Contacts

        /// <summary>Lets withdrawn ingredients return after they separate or the player releases them again.</summary>
        /// <param name="contacts">Current physical contacts, before adding waiting ingredients.</param>
        internal void Refresh(HashSet<ObjectItem> contacts)
        {
            // End the block if the object left the contact area or has a new release number.
            removed.Clear();
            foreach (KeyValuePair<ObjectItem, uint> entry in withdrawn)
            {
                ObjectItem item = entry.Key;
                if (item == null || !contacts.Contains(item) || !item.IsCarried && item.ReleaseRevision != entry.Value)
                    removed.Add(item);
            }
            foreach (ObjectItem item in removed)
                withdrawn.Remove(item);
        }

        /// <summary>Checks whether automatic placement is waiting for this ingredient to leave or be released again.</summary>
        /// <param name="item">Ingredient being considered for placement.</param>
        /// <returns>True while its previous withdrawal still blocks placement.</returns>
        internal bool IsWithdrawn(ObjectItem item) => withdrawn.ContainsKey(item);

        /// <summary>Checks that a recipe uses every ingredient already waiting on this table.</summary>
        /// <param name="ingredients">Items in the proposed recipe.</param>
        /// <returns>True if the recipe includes every waiting piece.</returns>
        internal bool IsIncluded(IReadOnlyList<ObjectGrab> ingredients)
        {
            foreach (AssemblyIngredientDock dock in docks)
            {
                if (dock.Ingredient == null)
                    continue;
                bool included = false;
                for (int index = 0; index < ingredients.Count && !included; index++)
                    included = ingredients[index] == dock.Ingredient;
                if (!included)
                    return false;
            }
            return true;
        }

        /// <summary>Adds waiting ingredients so other recipes on the table can test them.</summary>
        /// <param name="ingredients">List that receives each available ingredient once.</param>
        /// <param name="refresh">True to check the magnets again before a transfer.</param>
        internal void Collect(List<ObjectGrab> ingredients, bool refresh)
        {
            // Aim can use the cached placements. Transfers check that they still hold.
            if (refresh)
                RefreshDocks();
            foreach (AssemblyIngredientDock dock in docks)
                if (dock.Ingredient != null && dock.Ingredient.Dock == dock && !ingredients.Contains(dock.Ingredient))
                    ingredients.Add(dock.Ingredient);
        }

        /// <summary>Removes magnets whose ingredient moved away or is no longer available.</summary>
        private void RefreshDocks()
        {
            // Walk backward so removing a magnet leaves earlier indices in place.
            for (int index = docks.Count - 1; index >= 0; index--)
            {
                AssemblyIngredientDock dock = docks[index];
                ObjectItem released = dock.Refresh(dock.Station);
                if (released != null)
                    withdrawn[released] = released.ReleaseRevision;
                if (dock.Ingredient == null)
                {
                    docks.RemoveAt(index);
                    Revision++;
                }
            }
            if (docks.Count == 0)
                appearance.Clear();
        }

        #endregion

        #region Placement

        /// <summary>Places waiting ingredients and shows the visuals shared by the remaining recipes.</summary>
        /// <param name="station">Station that supplies the magnet positions.</param>
        /// <param name="ingredients">Proposed insertion order that still fits another recipe.</param>
        internal void Show(ObjectAssemblyStation station, IReadOnlyList<ObjectGrab> ingredients)
        {
            // Keep earlier placements where they are while the same table considers other recipes.
            selection.Begin(station.Template.Settings);
            for (int index = 0; index < ingredients.Count; index++)
            {
                ObjectGrab ingredient = ingredients[index];
                if (!selection.Append(station.Template.Settings, ingredient, index + 1, out int magnet, out ObjectFlag flag))
                    return;
                if (ingredient.Dock != null || ingredient.IsHeld)
                    continue;
                AssemblyIngredientDock dock = new AssemblyIngredientDock();
                dock.Snap(station, ingredient, magnet, AssemblyIngredientSelection.FindRow(station.Template.Settings, flag)
                    is { Kind: AssemblyIngredientKind.Optional });
                if (dock.Ingredient != null)
                {
                    docks.Add(dock);
                    Revision++;
                }
            }
            if (docks.Count > 0)
                appearance.Refresh(station, ingredients);
        }

        /// <summary>Clears the waiting stack and restores visuals and physics when the station stops.</summary>
        internal void Release()
        {
            // Release any magnets that the product did not take over.
            foreach (AssemblyIngredientDock dock in docks)
                dock.Release();
            if (docks.Count > 0)
                Revision++;
            docks.Clear();
            withdrawn.Clear();
            appearance.Clear();
        }

        #endregion

        #endregion
    }
}
