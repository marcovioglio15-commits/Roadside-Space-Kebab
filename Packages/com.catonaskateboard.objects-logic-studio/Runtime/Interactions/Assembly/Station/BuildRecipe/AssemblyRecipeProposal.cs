using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Tests an ordered set of ingredients before the station creates a product.</summary>
    internal sealed class AssemblyRecipeProposal
    {
        #region State

        private readonly AssemblyIngredientSelection selection = new AssemblyIngredientSelection();
        private readonly List<ObjectGrab> ingredients = new List<ObjectGrab>();

        #endregion

        #region Properties

        /// <summary>Ingredient objects in the order they would be added.</summary>
        internal IReadOnlyList<ObjectGrab> Ingredients => ingredients;

        #endregion

        #region Methods

        #region Selection

        /// <summary>Finds ingredients that fit ordered magnets while keeping pieces already placed on the table.</summary>
        /// <param name="station">Empty station whose recipe is being tested.</param>
        /// <param name="candidates">Ingredients ordered by contact time or placement.</param>
        /// <param name="explicitInput">True if the request comes from a button press with a held item.</param>
        internal void Build(ObjectAssemblyStation station, IReadOnlyList<ObjectGrab> candidates, bool explicitInput = false)
        {
            // Retry the list after each accepted item. Filling a required slot can make earlier items fit.
            ingredients.Clear();
            ObjectAssemblyProduct template = station.Template;
            selection.Begin(template.Settings);
            for (int pass = 0; pass < candidates.Count; pass++)
            {
                bool appended = false;
                foreach (ObjectGrab candidate in candidates)
                    if (!ingredients.Contains(candidate) && template.CanConsider(candidate)
                        && selection.Append(template.Settings, candidate, ingredients.Count + 1, out _, out _))
                    {
                        ingredients.Add(candidate);
                        // Contact can stop as soon as the recipe can start. A button request checks the full list.
                        if (!explicitInput && station.CanStart(ingredients))
                            return;
                        appended = true;
                        break;
                    }
                if (!appended)
                    break;
            }
            // Drop this proposal if it leaves behind an ingredient already placed on the table.
            if (!AssemblyInteractionRegistry.IncludesPending(station, ingredients))
                ingredients.Clear();
        }

        #endregion

        #endregion
    }
}
