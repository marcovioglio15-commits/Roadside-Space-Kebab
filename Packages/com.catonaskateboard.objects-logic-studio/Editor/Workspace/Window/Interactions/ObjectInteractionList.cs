using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Builds the filtered card list and groups it by type or name.</summary>
    internal sealed class ObjectInteractionList
    {
        #region Types

        /// <summary>Groups components under a type name or name initial.</summary>
        internal sealed class Bucket
        {
            internal readonly string Name;
            internal readonly List<ObjectInteraction> Entries = new List<ObjectInteraction>();

            #region Methods

            /// <summary>Creates a group under the given list heading.</summary>
            /// <param name="name">Dropdown label.</param>
            internal Bucket(string name)
            {
                Name = name;
            }

            #endregion
        }

        #endregion

        #region State

        private readonly List<Bucket> buckets = new List<Bucket>();
        private readonly List<ObjectInteraction> visible = new List<ObjectInteraction>();

        #endregion

        #region Properties

        /// <summary>Cards used to filter the preset library.</summary>
        internal IReadOnlyList<ObjectInteraction> Visible => visible;

        #endregion

        #region Methods

        #region Catalog

        /// <summary>Sorts the cards and groups the ones that pass the current filters.</summary>
        /// <param name="state">Workspace retaining filters and grouping.</param>
        /// <param name="interactions">Existing components in the browsing scope.</param>
        internal void Rebuild(ObjectWorkspace state, ObjectInteraction[] interactions)
        {
            buckets.Clear();
            visible.Clear();
            Array.Sort(interactions, (left, right) => ObjectSettingsSearch.Compare(left, right, state.Navigation.Sort));
            foreach (ObjectInteraction feature in interactions)
            {
                if (!ObjectSettingsSearch.Matches(state, feature))
                    continue;
                visible.Add(feature);
                string name = state.Navigation.Sort == ObjectStudioNavigation.Order.Name ? Initial(feature.InteractionName) : ObjectInteractionCatalog.Name(feature);
                Bucket bucket = buckets.Find(entry => entry.Name == name);
                if (bucket == null)
                {
                    bucket = new Bucket(name);
                    buckets.Add(bucket);
                }
                bucket.Entries.Add(feature);
            }
        }

        /// <summary>Draws each open list group and returns the card that was clicked.</summary>
        /// <param name="state">Workspace that remembers which groups are open.</param>
        /// <returns>Clicked card, or null if nothing was selected.</returns>
        internal ObjectInteraction Draw(ObjectWorkspace state)
        {
            foreach (Bucket bucket in buckets)
            {
                if (!ObjectWorkspaceGUI.Foldout(state, "List." + state.Navigation.Sort + "." + bucket.Name, bucket.Name, "Show interactions in this group."))
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                foreach (ObjectInteraction feature in bucket.Entries)
                {
                    if (feature == null)
                        continue;
                    string label = (feature.enabled ? "● " : "○ ") + feature.InteractionName
                        + (state.Navigation.Sort == ObjectStudioNavigation.Order.Name ? " · " + ObjectInteractionCatalog.Name(feature) : string.Empty);
                    if (ObjectWorkspaceGUI.Row(label, ObjectWorkspaceTarget.FileId(feature) == state.Navigation.SelectedId))
                        return feature;
                }
            }
            return null;
        }

        /// <summary>Gets the letter heading used when the list is sorted by name.</summary>
        /// <param name="name">Interaction name.</param>
        /// <returns>Uppercase first letter, or # when the name starts with something else.</returns>
        private static string Initial(string name)
        {
            string trimmed = name?.TrimStart();
            return !string.IsNullOrEmpty(trimmed) && char.IsLetter(trimmed[0]) ? char.ToUpperInvariant(trimmed[0]).ToString() : "#";
        }

        #endregion

        #endregion
    }
}
