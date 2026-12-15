using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets the player dismantle a product or ingredients still waiting on the station.</summary>
    internal readonly struct AssemblyDismantleTarget
    {
        #region Fields

        internal readonly ObjectInteraction Owner;
        private readonly AssemblyProductSettings recipe;

        #endregion

        #region Properties

        /// <summary>Recipe settings for dismantling.</summary>
        internal AssemblyDismantleSettings Settings => recipe.Dismantle;
        /// <summary>Point targeted by the camera strike.</summary>
        internal Vector3 Center => Owner is ObjectAssemblyStation station ? station.OutputPosition : Owner.transform.position;
        /// <summary>Changes when the committed or provisional composition changes.</summary>
        internal ulong Revision => Owner switch
        {
            ObjectAssemblyProduct product => product.IngredientRevision,
            ObjectAssemblyStation station => AssemblyInteractionRegistry.PendingRevision(station),
            _ => 0
        };
        /// <summary>Whether the product or waiting ingredients can still be dismantled.</summary>
        internal bool Available => Owner != null && Owner switch
        {
            ObjectAssemblyProduct product => product.CanDismantle,
            ObjectAssemblyStation station => station.Pending.HasIngredients && station.CurrentProduct == null
                && station.Available(InteractionChannels.Assembly) && station.Item != null && !station.Item.IsReserved,
            _ => false
        };

        #endregion

        #region Methods

        #region Selection

        /// <summary>Pairs a target with the recipe used to aim and scatter its parts.</summary>
        /// <param name="owner">Product or station holding the ingredients.</param>
        /// <param name="recipe">Recipe with the aim and dismantle settings.</param>
        internal AssemblyDismantleTarget(ObjectInteraction owner, AssemblyProductSettings recipe)
        {
            Owner = owner;
            this.recipe = recipe;
        }

        /// <summary>Uses the assembly aim settings to check if the player can reach the target.</summary>
        /// <param name="observer">Player aiming with an empty carry slot.</param>
        /// <param name="targeting">Checks reach and obstructions.</param>
        /// <param name="ingredients">List filled with ingredients waiting on the station.</param>
        /// <param name="surfaces">List filled with ingredient colliders for the aim test.</param>
        /// <param name="ownedSurfaces">Set of ingredient colliders to exclude as obstacles.</param>
        /// <param name="score">Squared distance used to rank targets.</param>
        /// <returns>True if the player can aim at this target.</returns>
        internal bool Aim(HoverObserver observer, InteractionTargeting targeting, List<ObjectGrab> ingredients,
            List<Collider> surfaces, HashSet<Collider> ownedSurfaces, out float score)
        {
            score = float.PositiveInfinity;
            if (!Available || observer.HeldObject != null)
                return false;
            TransferTargetSettings target = recipe.Charge.Target;
            Transform root = Owner.transform;
            if (Owner is ObjectAssemblyProduct product)
                return AssemblyPickup.Aim(observer, targeting, root, product.Pickup.Colliders,
                    root.TransformPoint(target.Offset), target, out score);

            // A provisional recipe has no product collider. Use the actual ingredient surfaces.
            ObjectAssemblyStation station = (ObjectAssemblyStation)Owner;
            ReadPending(station, ingredients, false);
            if (ingredients.Count == 0)
                return false;
            surfaces.Clear();
            ownedSurfaces.Clear();
            foreach (ObjectGrab ingredient in ingredients)
                foreach (Collider shape in ingredient.Colliders)
                    if (ownedSurfaces.Add(shape))
                        surfaces.Add(shape);
            Vector3 offset = Quaternion.Euler(station.Settings.OutputRotation) * Vector3.Scale(target.Offset, station.OutputScale);
            return AssemblyPickup.Aim(observer, targeting, root, surfaces, station.OutputPosition + root.rotation * offset,
                target, out score, ownedSurfaces);
        }

        #endregion

        #region Release

        /// <summary>Releases the original ingredients and scatters them from the station.</summary>
        /// <param name="ingredients">List filled with the released ingredients.</param>
        /// <param name="revision">Ingredient revision when the command began.</param>
        /// <param name="struck">Whether the camera reached the strike pose.</param>
        /// <returns>True when ingredients were released.</returns>
        internal bool Dismantle(List<ObjectGrab> ingredients, ulong revision, bool struck)
        {
            // Cancel if the ingredient list changed during the hold or camera move.
            if (!Available || Revision != revision)
                return false;
            Vector3 center = Center;
            ObjectAssemblyStation station;
            if (Owner is ObjectAssemblyProduct product)
            {
                station = product.Table;
                if (!product.Dismantle(ingredients))
                    return false;
            }
            else
            {
                station = (ObjectAssemblyStation)Owner;
                ReadPending(station, ingredients, true);
                if (ingredients.Count == 0 || Revision != revision)
                    return false;
                AssemblyDismantleMotion.BlockReinsertion(ingredients);
                AssemblyInteractionRegistry.ReleasePending(station);
            }
            AssemblyDismantleMotion.Launch(ingredients, center, Settings, station, struck);
            ingredients.Clear();
            return true;
        }

        /// <summary>Lists the ingredients waiting across the stations that share this recipe choice.</summary>
        /// <param name="station">One station in the group.</param>
        /// <param name="ingredients">List that receives the waiting ingredients.</param>
        /// <param name="refresh">Remove invalid dock entries before reading.</param>
        private static void ReadPending(ObjectAssemblyStation station, List<ObjectGrab> ingredients, bool refresh)
        {
            ingredients.Clear();
            AssemblyInteractionRegistry.CollectPending(station, ingredients, refresh);
        }

        #endregion

        #endregion
    }
}
