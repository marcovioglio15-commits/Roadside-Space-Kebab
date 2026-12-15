using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using CatOnASkateboard.StudioInput.Editor;
using CatOnASkateboard.StudioIdentity.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows availability rules and lets you pick their targets from the prefab.</summary>
    internal static class UnlockInteractionControls
    {
        #region State

        private static readonly InteractionChoiceCatalog choices = new InteractionChoiceCatalog();

        #endregion

        #region Methods

        /// <summary>Shows the condition logic as AND or OR.</summary>
        /// <param name="property">Boolean field that stores whether all conditions are required.</param>
        internal static void ConditionLogic(SerializedProperty property)
        {
            property.boolValue = StudioGUI.Popup(StudioFieldMenu.Value(property, new GUIContent("Logic", property.tooltip)), property.boolValue ? 0 : 1,
                new[] { "AND - all conditions", "OR - any condition" }) == 0;
        }


        #region Catalog

        /// <summary>Refreshes interaction choices from the current prefab.</summary>
        /// <param name="target">Current prefab branch, or null when its stage is closed.</param>
        internal static void Refresh(GameObject target)
        {
            choices.Refresh(target != null ? target.transform.root.gameObject : null, false);
        }

        #endregion

        #region Drawing

        /// <summary>Shows the operation, target and conditions used by the current rule.</summary>
        /// <param name="draft">Serialized unlock draft with saved prefab file IDs.</param>
        /// <param name="sections">Saved foldout states.</param>
        internal static void Draw(SerializedProperty draft, ObjectStudioSections sections)
        {
            SerializedProperty settings = draft.FindPropertyRelative("Settings");
            InteractionAvailabilityChange operation = (InteractionAvailabilityChange)settings.FindPropertyRelative("Operation").enumValueIndex;
            if (sections.Draw("Availability change", "Choose the interaction to lock, unlock or replace.", draft, "Settings.Operation", "Settings.InitiallyLocked", "Settings.Repeat", "Settings.ReleaseOnEmptyScoop", "TargetId", "ReplacementId"))
            {
                using StudioIndentScope sectionContent1 = new StudioIndentScope();
                HoverControls.Field(settings, "Operation");
                if (operation == InteractionAvailabilityChange.Unlock)
                    HoverControls.Field(settings, "InitiallyLocked");
                HoverControls.Field(settings, "Repeat");
                if (operation == InteractionAvailabilityChange.Lock)
                    HoverControls.Field(settings, "ReleaseOnEmptyScoop");
                choices.Draw(draft.FindPropertyRelative("TargetId"), operation switch
                {
                    InteractionAvailabilityChange.Unlock => "Interaction To Unlock",
                    InteractionAvailabilityChange.Lock => "Interaction To Lock",
                    _ => "Outgoing Interaction"
                });
                long target = draft.FindPropertyRelative("TargetId").longValue;
                long replacement = draft.FindPropertyRelative("ReplacementId").longValue;
                if (operation == InteractionAvailabilityChange.Replace)
                    choices.Draw(draft.FindPropertyRelative("ReplacementId"), "Incoming Interaction", target, target != 0 ? target : -1);
            }
            long selectedTarget = draft.FindPropertyRelative("TargetId").longValue;
            long selectedReplacement = draft.FindPropertyRelative("ReplacementId").longValue;
            if (!sections.Draw("Conditions", "Choose which interaction signals or button presses apply the rule.", draft, "Settings.RequireAll", "Settings.Conditions", "SourceIds"))
                return;
            using StudioIndentScope sectionIndent = new StudioIndentScope();
            SerializedProperty conditions = settings.FindPropertyRelative("Conditions");
            SerializedProperty sources = draft.FindPropertyRelative("SourceIds");
            if (conditions.arraySize > 1)
                ConditionLogic(settings.FindPropertyRelative("RequireAll"));
            // Show either an interaction source or a button for each condition.
            for (int index = 0; index < conditions.arraySize; index++)
            {
                SerializedProperty condition = conditions.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField("Condition " + (index + 1), EditorStyles.boldLabel);
                        if (GUILayout.Button(new GUIContent("Remove", "Remove this condition."), GUILayout.Width(60f)))
                        {
                            conditions.DeleteArrayElementAtIndex(index);
                            sources.DeleteArrayElementAtIndex(index);
                            break;
                        }
                    }
                    HoverControls.Field(condition, "Trigger");
                    HoverControls.Field(condition, "Count");
                    switch ((UnlockTrigger)condition.FindPropertyRelative("Trigger").enumValueIndex)
                    {
                        case UnlockTrigger.Interaction:
                            choices.Draw(sources.GetArrayElementAtIndex(index), "Source Interaction", operation switch
                            {
                                InteractionAvailabilityChange.Unlock when settings.FindPropertyRelative("InitiallyLocked").boolValue => selectedTarget,
                                InteractionAvailabilityChange.Replace => selectedReplacement,
                                _ => 0
                            });
                            HoverControls.Field(condition, "Moment");
                            ObjectInteraction source = choices.Resolve(sources.GetArrayElementAtIndex(index).longValue);
                            if (condition.FindPropertyRelative("Moment").enumValueIndex == (int)InteractionMoment.Completed)
                                DialogueStepControls.Draw(condition.FindPropertyRelative("Step"), source);
                            if (source is ObjectContactModifier contact && contact.Settings.ConsumesAny)
                                Consumption(condition);
                            else if (condition.FindPropertyRelative("FilterConsumed").boolValue)
                                HoverControls.Field(condition, "FilterConsumed", "Consumed Filter");
                            break;
                        case UnlockTrigger.InputAction:
                            StudioInputActionMenu.Draw(draft.serializedObject, condition.FindPropertyRelative("Action").propertyPath,
                                "ObjectsLogicStudio.Unlock." + index, ExtendedInteractionControls.Button);
                            HoverControls.Field(condition, "Distance");
                            if (condition.FindPropertyRelative("FilterConsumed").boolValue)
                                HoverControls.Field(condition, "FilterConsumed", "Consumed Filter");
                            break;
                    }
                }
            }
            if (StudioButton.Draw(new GUIContent("+ Add Condition", "Add another signal or button the rule can count.")))
            {
                conditions.arraySize++;
                sources.arraySize = conditions.arraySize;
                SerializedProperty added = conditions.GetArrayElementAtIndex(conditions.arraySize - 1);
                added.FindPropertyRelative("Trigger").enumValueIndex = 0;
                added.FindPropertyRelative("Source").objectReferenceValue = null;
                added.FindPropertyRelative("Moment").enumValueIndex = (int)InteractionMoment.Completed;
                added.FindPropertyRelative("Action").objectReferenceValue = null;
                added.FindPropertyRelative("Distance").floatValue = 3f;
                added.FindPropertyRelative("Count").intValue = 1;
                added.FindPropertyRelative("FilterConsumed").boolValue = false;
                added.FindPropertyRelative("ConsumedFlags").arraySize = 0;
                sources.GetArrayElementAtIndex(sources.arraySize - 1).longValue = 0;
            }
        }

        /// <summary>Shows the optional flag filter for a consuming completion.</summary>
        /// <param name="condition">Serialized event condition.</param>
        internal static void Consumption(SerializedProperty condition)
        {
            // Keep an invalid filter visible so it can be turned off.
            if (condition.FindPropertyRelative("Moment").enumValueIndex != (int)InteractionMoment.Completed
                && !condition.FindPropertyRelative("FilterConsumed").boolValue)
                return;
            HoverControls.Field(condition, "FilterConsumed", "Consumed Filter");
            if (condition.FindPropertyRelative("FilterConsumed").boolValue)
                ObjectFlagSelector.Draw(condition.FindPropertyRelative("ConsumedFlags"), new GUIContent("Consumed Flags", "Count this event if the consumed item has any of these flags."));
        }

        #endregion

        #endregion
    }
}
