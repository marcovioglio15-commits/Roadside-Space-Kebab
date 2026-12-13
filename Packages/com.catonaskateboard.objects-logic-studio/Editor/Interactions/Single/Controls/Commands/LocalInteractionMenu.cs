using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Picks a source card and saves its name, type and position among matching cards.</summary>
    internal static class LocalInteractionMenu
    {
        #region Methods

        #region Drawing

        /// <summary>Shows valid sources on the card's object or on the sample prefab selected for the preset.</summary>
        /// <param name="property">Source reference in the draft.</param>
        /// <param name="includeAnimations">True when an animation can be the source.</param>
        /// <param name="includeSteps">True when a Dialogue source can use a checkpoint.</param>
        /// <param name="excludeHover">True when Hover cannot be the source.</param>
        internal static void Draw(SerializedProperty property, bool includeAnimations = false, bool includeSteps = false, bool excludeHover = false)
        {
            // Look on the same object as the component when editing it in the Inspector.
            GameObject owner = property.serializedObject.targetObject is Component component
                ? component.gameObject : HierarchyPathMenu.Source(property);
            LocalInteractionReference reference = (LocalInteractionReference)property.boxedValue;
            ObjectInteraction selected = reference.Resolve(owner);
            string label = !reference.Assigned ? "Select Interaction" : reference.Kind + " / " + reference.Name;
            if (reference.Assigned && owner != null && selected == null)
                label += " (missing)";
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Source Interaction", property.tooltip));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            StudioFieldMenu.Context(rect, property);
            using StudioFieldColors colors = new StudioFieldColors(rect, StudioFieldColors.Key(property));
            rect = field.ValueRect(rect);
            using (new EditorGUI.DisabledScope(owner == null))
                if (GUI.Button(rect, new GUIContent(label, property.tooltip), EditorStyles.popup))
                    Show(property, owner, selected, rect, includeAnimations, excludeHover);
            if (includeSteps)
                DialogueStepControls.Draw(property.FindPropertyRelative("Step"), selected);
        }

        /// <summary>Builds the source menu when opened and writes the choice if the draft is still open.</summary>
        /// <param name="property">Source reference to replace.</param>
        /// <param name="owner">Object that supplies the candidate cards.</param>
        /// <param name="selected">Currently resolved source, if present.</param>
        /// <param name="rect">Popup anchor in the current editor window.</param>
        /// <param name="includeAnimations">True when animation cards are valid sources.</param>
        /// <param name="excludeHover">True when Hover cannot be the source.</param>
        private static void Show(SerializedProperty property, GameObject owner, ObjectInteraction selected, Rect rect, bool includeAnimations, bool excludeHover)
        {
            UnityEngine.Object target = property.serializedObject.targetObject;
            string path = property.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(target, path);
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            // Store a reference the preset can resolve on another copy of this object.
            foreach (ObjectInteraction candidate in owner.GetComponents<ObjectInteraction>())
            {
                if (candidate is ObjectTriggerAnimation && !includeAnimations || excludeHover && candidate is ObjectHover
                    || InteractionTemplateKinds.Of(candidate) is not InteractionTemplateKind kind)
                    continue;
                LocalInteractionReference reference = LocalInteractionReference.Capture(candidate);
                string label = kind + "/" + candidate.InteractionName + " [" + (reference.Occurrence + 1) + "]";
                menu.AddItem(new GUIContent(label), candidate == selected, () =>
                {
                    if (!guard())
                        return;
                    using SerializedObject data = new SerializedObject(target);
                    data.FindProperty(path).boxedValue = reference;
                    data.ApplyModifiedProperties();
                    StudioFieldMenu.Notify(target);
                });
            }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No other local interaction"));
            menu.DropDown(rect);
        }

        #endregion

        #endregion
    }
}
