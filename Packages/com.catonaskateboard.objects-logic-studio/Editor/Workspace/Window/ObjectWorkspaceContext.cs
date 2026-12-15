using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Finds the prefab object and cards shown by the catalog, presets and settings search.</summary>
    internal static class ObjectWorkspaceContext
    {
        #region Methods

        #region Scope

        /// <summary>Finds the prefab object the workspace is browsing.</summary>
        /// <param name="state">Workspace holding the prefab and card selections.</param>
        /// <returns>Browse object or selected card's object. Null if no prefab is selected.</returns>
        internal static GameObject Target(ObjectWorkspace state)
        {
            return state.Prefab != null ? state.BrowseTarget.Resolve() ?? state.Target.Resolve() : null;
        }

        /// <summary>Lists the cards available from the current browse object.</summary>
        /// <param name="state">Workspace with the current browse and child settings.</param>
        /// <returns>Cards within the workspace's current scope.</returns>
        internal static ObjectInteraction[] Interactions(ObjectWorkspace state)
        {
            return Interactions(state, Target(state), out _);
        }

        /// <summary>Finds cards on the selected object, its included children or the nearest parent with cards.</summary>
        /// <param name="state">Workspace retaining the current hierarchy filter.</param>
        /// <param name="target">Explicitly selected prefab branch.</param>
        /// <param name="owner">Branch whose cards appear in the catalog.</param>
        /// <returns>Cards to show, including disabled ones.</returns>
        internal static ObjectInteraction[] Interactions(ObjectWorkspace state, GameObject target, out GameObject owner)
        {
            owner = target;
            if (target == null)
                return Array.Empty<ObjectInteraction>();

            // The catalog can show a parent's cards while the prefab selection stays on the child.
            ObjectInteraction[] features = state.Navigation.IncludeChildren
                ? target.GetComponentsInChildren<ObjectInteraction>(true) : target.GetComponents<ObjectInteraction>();
            for (Transform branch = target.transform.parent; features.Length == 0 && branch != null; branch = branch.parent)
            {
                features = branch.GetComponents<ObjectInteraction>();
                if (features.Length > 0)
                    owner = branch.gameObject;
            }
            return features;
        }

        #endregion

        #endregion
    }
}
