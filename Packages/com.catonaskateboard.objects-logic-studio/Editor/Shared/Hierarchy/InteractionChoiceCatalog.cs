using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Lists the prefab's interactions by name and saves selections by file ID.</summary>
    internal sealed class InteractionChoiceCatalog
    {
        #region State

        private readonly Dictionary<(long Excluded, long SameKindAs), (long[] Identities, GUIContent[] Labels)> filtered =
            new Dictionary<(long Excluded, long SameKindAs), (long[] Identities, GUIContent[] Labels)>();
        private ObjectInteraction[] features = Array.Empty<ObjectInteraction>();
        private long[] identities = Array.Empty<long>();
        private GUIContent[] labels = Array.Empty<GUIContent>();

        #endregion

        #region Methods

        #region Catalog

        /// <summary>Looks up a card by file ID in the current list.</summary>
        /// <param name="identity">File ID saved in the draft.</param>
        /// <returns>Matching card, or null when it is unavailable.</returns>
        internal ObjectInteraction Resolve(long identity)
        {
            int index = Array.IndexOf(identities, identity);
            return index >= 0 ? features[index] : null;
        }

        /// <summary>Rebuilds the list of cards when the source hierarchy changes.</summary>
        /// <param name="root">Prefab branch containing selectable interactions.</param>
        /// <param name="product">True when Assembly Product itself should be left out of the list.</param>
        internal void Refresh(GameObject root, bool product)
        {
            // File IDs distinguish cards that use the same label.
            List<ObjectInteraction> found = new List<ObjectInteraction>();
            if (root != null)
                foreach (ObjectInteraction interaction in root.GetComponentsInChildren<ObjectInteraction>(true))
                    if (interaction is not ObjectInteractionUnlock && (!product || interaction is not ObjectAssemblyProduct))
                        found.Add(interaction);
            filtered.Clear();
            features = found.ToArray();
            identities = new long[found.Count];
            labels = new GUIContent[found.Count + 1];
            labels[0] = new GUIContent("Select an existing interaction", "Configure the interaction in its own category first.");
            for (int index = 0; index < found.Count; index++)
            {
                identities[index] = ObjectWorkspaceTarget.FileId(found[index]);
                labels[index + 1] = new GUIContent(found[index].InteractionName,
                    AnimationUtility.CalculateTransformPath(found[index].transform, root.transform));
            }
        }

        /// <summary>Adds cards to the picker and disables targets already used by a rule.</summary>
        /// <param name="menu">Menu that receives the card choices.</param>
        /// <param name="excluded">File IDs already used as targets.</param>
        /// <param name="selected">Callback that receives the chosen file ID.</param>
        internal void AddChoices(GenericMenu menu, long[] excluded, Action<long> selected)
        {
            menu.allowDuplicateNames = true;
            if (identities.Length == 0)
                menu.AddDisabledItem(new GUIContent("Add product interactions in the other categories first"));
            for (int index = 0; index < identities.Length; index++)
            {
                long identity = identities[index];
                if (identity == 0 || Array.IndexOf(excluded, identity) >= 0)
                    menu.AddDisabledItem(labels[index + 1]);
                else
                    menu.AddItem(labels[index + 1], false, () => selected(identity));
            }
        }

        /// <summary>Gets saved picker options after filtering out an ID or requiring a card type.</summary>
        /// <param name="excluded">File ID to omit, or zero to keep all candidates.</param>
        /// <param name="sameKindAs">File ID of the card to match by type, or zero for any type.</param>
        /// <returns>File IDs and labels in popup order, starting with an empty choice.</returns>
        internal (long[] Identities, GUIContent[] Labels) Options(long excluded, long sameKindAs)
        {
            if (filtered.TryGetValue((excluded, sameKindAs), out (long[] Identities, GUIContent[] Labels) cached))
                return cached;
            List<long> values = new List<long> { 0 };
            List<GUIContent> names = new List<GUIContent> { labels.Length > 0 ? labels[0] : new GUIContent("Select an existing interaction") };
            int matching = Array.IndexOf(identities, sameKindAs);
            for (int index = 0; index < identities.Length; index++)
                if (identities[index] != 0 && identities[index] != excluded
                    && (sameKindAs == 0 || matching >= 0 && InteractionUnlockSettings.IsSameKind(features[matching], features[index])))
                {
                    values.Add(identities[index]);
                    names.Add(labels[index + 1]);
                }
            cached = (values.ToArray(), names.ToArray());
            filtered.Add((excluded, sameKindAs), cached);
            return cached;
        }

        /// <summary>Draws the filtered card picker and records the chosen file ID.</summary>
        /// <param name="property">Field that stores the selected file ID.</param>
        /// <param name="label">Role of the selected feature.</param>
        /// <param name="excluded">Identity forbidden in this selector, or zero.</param>
        /// <param name="sameKindAs">Identity whose type must match, or zero for any type.</param>
        internal void Draw(SerializedProperty property, string label, long excluded = 0, long sameKindAs = 0)
        {
            // Keep a missing ID until the user picks a replacement.
            (long[] Identities, GUIContent[] Labels) options = Options(excluded, sameKindAs);
            int current = Array.IndexOf(options.Identities, property.longValue);
            EditorGUI.BeginChangeCheck();
            int selected = StudioGUI.Popup(StudioFieldMenu.Value(property, new GUIContent(label, property.tooltip)), current >= 0 ? current : 0, options.Labels);
            if (EditorGUI.EndChangeCheck() && selected >= 0)
                property.longValue = options.Identities[selected];
            if (current < 0)
                EditorGUILayout.LabelField("This card is unavailable. Choose a compatible interaction.", EditorStyles.miniLabel);
        }

        #endregion

        #endregion
    }
}
