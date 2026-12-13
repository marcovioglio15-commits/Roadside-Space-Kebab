using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioInput.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows which interactions a contact effect will add, remove, toggle or update.</summary>
    internal static class InteractionChangeControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows only the target, preset and bindings required by the chosen operation.</summary>
        /// <param name="changes">Participant's ordered interaction changes.</param>
        /// <param name="source">Object used to choose existing interactions.</param>
        internal static void Draw(SerializedProperty changes, GameObject source)
        {
            changes.isExpanded = StudioArrayGUI.Foldout(changes, new GUIContent("Interactions", changes.tooltip));
            if (!changes.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            // Draw only the fields used by each open operation.
            for (int index = 0; index < changes.arraySize; index++)
            {
                SerializedProperty change = changes.GetArrayElementAtIndex(index);
                InteractionChangeSettings value = (InteractionChangeSettings)change.boxedValue;
                string label = ObjectNames.NicifyVariableName(value.Operation.ToString()) + " / " + ObjectNames.NicifyVariableName(value.Kind.ToString());
                if (StudioArrayGUI.Header(changes, index, new GUIContent(label, changes.tooltip)))
                    break;
                if (!change.isExpanded)
                    continue;
                using StudioIndentScope row = new StudioIndentScope();
                HoverControls.Field(change, "Operation");
                InteractionChangeOperation operation = (InteractionChangeOperation)change.FindPropertyRelative("Operation").enumValueIndex;
                bool add = operation == InteractionChangeOperation.Add;
                if (add)
                {
                    HoverControls.Field(change, "AddKind", "Interaction Type");
                    HoverControls.Field(change, "Name");
                }
                else
                    Target(change.FindPropertyRelative("Target"), source, operation);
                InteractionRuntimeKind kind = add ? (InteractionRuntimeKind)change.FindPropertyRelative("AddKind").enumValueIndex
                    : (InteractionRuntimeKind)change.FindPropertyRelative("Target.Kind").enumValueIndex;
                if (operation is not (InteractionChangeOperation.Add or InteractionChangeOperation.ApplyPreset))
                    continue;
                InteractionGroupControls.Draw(change, kind);
                if (add)
                    Actions(change, kind);
            }
            StudioArrayGUI.Add(changes, "Add Interaction Change", () => new InteractionChangeSettings());
        }

        /// <summary>Shows the input actions needed by a new interaction.</summary>
        /// <param name="change">Add operation that will store the action references.</param>
        /// <param name="kind">Type of interaction being added.</param>
        private static void Actions(SerializedProperty change, InteractionRuntimeKind kind)
        {
            // The prepared settings determine whether the interaction needs a start action.
            if (change.FindPropertyRelative("RequiresAction").boolValue)
                StudioInputActionMenu.Draw(change.serializedObject, change.FindPropertyRelative("Action").propertyPath,
                    "ObjectsLogicStudio.Contact.Add", ExtendedInteractionControls.Button);
            if (kind == InteractionRuntimeKind.Dialogue)
                StudioInputActionMenu.Draw(change.serializedObject, change.FindPropertyRelative("AdvanceAction").propertyPath,
                    "ObjectsLogicStudio.Contact.Advance", ExtendedInteractionControls.Button);
        }

        /// <summary>Picks a specific interaction or an allowed type from the menu.</summary>
        /// <param name="property">Serialized choice of target.</param>
        /// <param name="source">Object used to list its existing interactions.</param>
        /// <param name="operation">Edit that determines which choices are allowed.</param>
        private static void Target(SerializedProperty property, GameObject source, InteractionChangeOperation operation)
        {
            bool allowTypes = operation != InteractionChangeOperation.ApplyPreset;
            bool remove = operation == InteractionChangeOperation.Remove;
            RuntimeInteractionReference selected = (RuntimeInteractionReference)property.boxedValue;
            string label = !selected.Assigned ? "Choose Interaction" : selected.AllOfType ? selected.Kind + (remove ? " (all)" : " (by type)") : selected.Kind + " / " + selected.Name;
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Interaction", property.tooltip));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            rect = field.ValueRect(rect);
            using EditorGUI.DisabledScope disabled = new EditorGUI.DisabledScope(source == null && !allowTypes);
            string tooltip = !allowTypes ? property.tooltip : remove
                ? "Choose one interaction or remove all of a type."
                : "Choose one interaction or change the first eligible one of a type.";
            if (!GUI.Button(rect, new GUIContent(label, tooltip), EditorStyles.popup))
                return;
            UnityEngine.Object owner = property.serializedObject.targetObject;
            string path = property.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(owner, path);
            Dictionary<(InteractionRuntimeKind, string), int> occurrences = new Dictionary<(InteractionRuntimeKind, string), int>();
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            if (allowTypes)
                foreach (InteractionRuntimeKind kind in Enum.GetValues(typeof(InteractionRuntimeKind)))
                    AddTarget(menu, (remove ? "All of Type/" : "By Type/") + ObjectNames.NicifyVariableName(kind.ToString()), selected,
                        new RuntimeInteractionReference { Assigned = true, AllOfType = true, Kind = kind }, owner, path, guard);
            // Count repeated names within each type so the selected component can be found again.
            foreach (ObjectInteraction feature in source != null ? source.GetComponents<ObjectInteraction>() : Array.Empty<ObjectInteraction>())
            {
                if (InteractionRuntimeCatalog.KindOf(feature) is not InteractionRuntimeKind kind)
                    continue;
                occurrences.TryGetValue((kind, feature.InteractionName), out int occurrence);
                occurrences[(kind, feature.InteractionName)] = occurrence + 1;
                RuntimeInteractionReference reference = new RuntimeInteractionReference
                    { Assigned = true, Kind = kind, Name = feature.InteractionName, Occurrence = occurrence };
                AddTarget(menu, kind + "/" + feature.InteractionName + " [" + (occurrence + 1) + "]", selected, reference, owner, path, guard);
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No interactions on this object"));
            menu.DropDown(rect);
        }

        /// <summary>Adds a menu choice that saves the target if the draft remains open.</summary>
        /// <param name="menu">Interaction selection menu.</param>
        /// <param name="label">Visible menu path.</param>
        /// <param name="selected">Current selection.</param>
        /// <param name="reference">Target saved when the menu item is selected.</param>
        /// <param name="owner">Preset or workspace holding the field.</param>
        /// <param name="path">Serialized selection path.</param>
        /// <param name="guard">Checks that the original field is still editable.</param>
        private static void AddTarget(GenericMenu menu, string label, RuntimeInteractionReference selected,
            RuntimeInteractionReference reference, UnityEngine.Object owner, string path, Func<bool> guard)
        {
            menu.AddItem(new GUIContent(label), selected.Assigned && selected.Kind == reference.Kind && selected.AllOfType == reference.AllOfType
                && (reference.AllOfType || selected.Name == reference.Name && selected.Occurrence == reference.Occurrence), () =>
            {
                // Recheck the field before writing from a delayed menu callback.
                if (!guard())
                    return;
                using SerializedObject data = new SerializedObject(owner);
                data.FindProperty(path).boxedValue = reference;
                data.ApplyModifiedProperties();
                StudioFieldMenu.Notify(owner);
            });
        }

        #endregion

        #endregion
    }
}
