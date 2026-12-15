using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioIdentity;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the order, flag or group settings used by a consumption trigger.</summary>
    internal static class DialogueConsumptionControls
    {
        #region Methods
        #region Controls

        /// <summary>Draws the fields that apply to the selected consumption result.</summary>
        /// <param name="filter">Filter settings on the current draft.</param>
        /// <param name="label">Label for turning on the filter.</param>
        /// <param name="catalog">Catalog for the order picker, if supplied.</param>
        /// <param name="context">Available Orders settings that can supply several catalogs.</param>
        /// <param name="destination">Object the trigger is being set up for, if known.</param>
        internal static void Draw(SerializedProperty filter, string label, OrderCatalog catalog = null, OrderSettings context = null,
            GameObject destination = null)
        {
            HoverControls.Field(filter, "Enabled", label, string.IsNullOrWhiteSpace(filter.tooltip) ? null : filter.tooltip);
            if (!filter.FindPropertyRelative("Enabled").boolValue)
                return;
            UnityEngine.Object owner = filter.serializedObject.targetObject;
            GameObject root = destination != null ? destination : owner switch
            {
                ObjectWorkspace workspace => workspace.Target.Resolve(),
                Component component => component.gameObject,
                _ => null
            };
            ObjectAvailableOrders orders = root != null ? root.GetComponent<ObjectAvailableOrders>() : null;
            if (orders != null)
                context = orders.Settings;
            using StudioIndentScope indent = new StudioIndentScope();
            SerializedProperty result = filter.FindPropertyRelative("Result");
            result.enumValueIndex = StudioFieldGUI.Popup(StudioFieldMenu.Value(result,
                new GUIContent("Result", ResultTooltip((DialogueOrderResult)result.enumValueIndex))), result.enumValueIndex, result.enumDisplayNames);
            // These results use the latest delivery or contact without an order list.
            if (result.enumValueIndex is (int)DialogueOrderResult.NotPendingOrder or (int)DialogueOrderResult.PendingOrder or (int)DialogueOrderResult.AwaitingOrders)
                return;
            if (result.enumValueIndex == (int)DialogueOrderResult.Completed)
            {
                // Without Available Orders, Completed can use flag and group quantities.
                if (context == null && catalog == null)
                    Flags(filter);
                return;
            }
            if (context != null || catalog != null)
            {
                Names(filter.FindPropertyRelative("Orders"), context != null ? context.OrderNames() : catalog.OrderNames());
                if (filter.FindPropertyRelative("Orders").arraySize > 1)
                    HoverControls.Field(filter, "RequireAll");
            }
            else if (root == null && filter.FindPropertyRelative("Orders").arraySize > 0)
            {
                // Keep names editable when the preset has no destination or catalog yet.
                SerializedProperty names = filter.FindPropertyRelative("Orders");
                StudioFieldGUI.PropertyField(names, true);
                if (names.arraySize > 1)
                    HoverControls.Field(filter, "RequireAll");
            }
            else
                Flags(filter);
        }

        /// <summary>Draws the flag and group quantities used when there is no order list.</summary>
        /// <param name="filter">Filter containing the required flags and groups.</param>
        private static void Flags(SerializedProperty filter)
        {
            SerializedProperty flags = filter.FindPropertyRelative("RequiredFlags");
            SerializedProperty groups = filter.FindPropertyRelative("RequiredGroups");
            if (flags.arraySize + groups.arraySize > 1)
                HoverControls.Field(filter, "RequireAll");
            FlagRequirementControls.Draw(flags, "+ Add Consumed Flag", false);
            FlagRequirementControls.DrawGroups(groups, Group);
        }

        /// <summary>Shows groups from Studio Identity and marks a saved group that no longer exists.</summary>
        /// <param name="property">Saved group name for this requirement.</param>
        private static void Group(SerializedProperty property)
        {
            // Use the same group names as the other Studio Identity pickers.
            SortedSet<string> names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (ObjectFlag flag in ObjectFlagCatalog.Flags)
                if (flag != null && !string.IsNullOrWhiteSpace(flag.Group))
                    names.Add(flag.Group);
            bool missing = !string.IsNullOrEmpty(property.stringValue) && names.Add(property.stringValue);
            List<string> values = new List<string>(names);
            values.Insert(0, string.Empty);
            string[] labels = values.ToArray();
            labels[0] = "Choose Group";
            int current = values.IndexOf(property.stringValue);
            if (missing)
                labels[current] += " (Missing)";
            // Keep a missing name until the user picks a replacement.
            int selected = StudioFieldGUI.Popup(StudioFieldMenu.Value(property, new GUIContent("Group", property.tooltip)), current, labels);
            if (selected >= 0 && selected != current)
                property.stringValue = values[selected];
        }

        /// <summary>Gets the tooltip for the currently selected consumption result.</summary>
        /// <param name="result">Current consumption result.</param>
        /// <returns>Hint explaining how the trigger checks this result.</returns>
        private static string ResultTooltip(DialogueOrderResult result)
        {
            return result switch
            {
                DialogueOrderResult.Completed => "Checks if all drawn tickets were served. Without Available Orders, checks delivered items and sauces against the required quantities.",
                DialogueOrderResult.UnexpectedDelivery => "Checks for unmatched units against the selected drawn orders. Without Available Orders, checks delivered items and sauces against the required quantities.",
                DialogueOrderResult.PendingOrder => "The latest delivery filled at least one open ticket. Requires Available Orders.",
                DialogueOrderResult.NotPendingOrder => "The latest delivery filled no open tickets. Requires Available Orders.",
                DialogueOrderResult.AwaitingOrders => "An accepted item touched the object while Modify By Contact was waiting for dialogue. The item is still available.",
                _ => string.Empty
            };
        }

        /// <summary>Lets the user select orders and remove names missing from the catalog.</summary>
        /// <param name="property">Selected order names.</param>
        /// <param name="entries">Order and recipe names available from the catalogs.</param>
        private static void Names(SerializedProperty property, IEnumerable<string> entries)
        {
            List<string> selected = new List<string>();
            for (int index = 0; index < property.arraySize; index++)
                selected.Add(property.GetArrayElementAtIndex(index).stringValue);
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Orders", property.tooltip));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(rect, property);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(property));
            rect = field.ValueRect(rect);
            if (!GUI.Button(rect, selected.Count == 0 ? "Select Orders" : string.Join(", ", selected), EditorStyles.popup))
                return;
            GenericMenu menu = new GenericMenu();
            HashSet<string> names = new HashSet<string>(selected);
            foreach (string entry in entries)
                if (!string.IsNullOrWhiteSpace(entry))
                    names.Add(entry);
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(owner, path);
            foreach (string name in names)
                menu.AddItem(new GUIContent(name), selected.Contains(name), () =>
                {
                    // The draft must still be open when a popup choice is made.
                    if (!guard())
                        return;
                    using SerializedObject data = new SerializedObject(owner);
                    SerializedProperty array = data.FindProperty(path);
                    List<string> values = new List<string>();
                    for (int index = 0; index < array.arraySize; index++)
                        values.Add(array.GetArrayElementAtIndex(index).stringValue);
                    if (!values.Remove(name))
                        values.Add(name);
                    array.arraySize = values.Count;
                    for (int index = 0; index < values.Count; index++)
                        array.GetArrayElementAtIndex(index).stringValue = values[index];
                    data.ApplyModifiedProperties();
                    StudioFieldMenu.Notify(owner);
                });
            menu.DropDown(rect);
        }

        #endregion
        #endregion
    }
}
