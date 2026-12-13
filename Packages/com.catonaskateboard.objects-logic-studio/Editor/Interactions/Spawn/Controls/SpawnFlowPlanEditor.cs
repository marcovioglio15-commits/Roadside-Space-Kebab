using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the scenes, visits, completion rules and paths in a Day Flow Plan.</summary>
    [CustomEditor(typeof(SpawnFlowPlan))]
    public sealed class SpawnFlowPlanEditor : UnityEditor.Editor
    {
        #region Methods
        #region Plan

        /// <summary>Shows the plan and day settings, any validation warning and the scene registration button.</summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            PlanSettings();
            Days(serializedObject.FindProperty("Days"));
            serializedObject.ApplyModifiedProperties();
            if (!((SpawnFlowPlan)target).TryValidate(out string warning))
                EditorGUILayout.LabelField(warning, EditorStyles.wordWrappedMiniLabel);
            if (StudioButton.Draw(new GUIContent("Register Scenes", "Add or enable the scenes used by this plan in Build Settings.")))
                RegisterScenes((SpawnFlowPlan)target);
        }

        /// <summary>Shows the scene links, fade times and seed used by the whole plan.</summary>
        private void PlanSettings()
        {
            if (SpawnFlowKeyframeControls.Section(serializedObject.FindProperty("Loop"), "Flow and Scenes"))
                using (new StudioIndentScope())
                {
                    Field(serializedObject, "Loop");
                    Field(serializedObject, "PreserveScene");
                    if (!serializedObject.FindProperty("Loop").boolValue)
                        Scene(serializedObject.FindProperty("MainMenu"), "Main Menu");
                    Scene(serializedObject.FindProperty("PauseScene"), "Pause Scene");
                }
            if (SpawnFlowKeyframeControls.Section(serializedObject.FindProperty("FadeOut"), "Scene Transitions"))
                using (new StudioIndentScope())
                {
                    Field(serializedObject, "FadeOut");
                    Field(serializedObject, "BlackDelay");
                    Field(serializedObject, "FadeIn");
                }
            if (SpawnFlowKeyframeControls.Section(serializedObject.FindProperty("FixedSeed"), "Randomness"))
                using (new StudioIndentScope())
                {
                    Field(serializedObject, "FixedSeed");
                    if (serializedObject.FindProperty("FixedSeed").boolValue)
                        Integer(serializedObject.FindProperty("Seed"), -10000, 10000);
                }
        }

        /// <summary>Lets the spawn card pick, create or open a plan asset.</summary>
        /// <param name="property">Field that stores the plan asset.</param>
        internal static void Link(SerializedProperty property)
        {
            StudioGUI.PropertyField(property, new GUIContent("Day Plan", property.tooltip));
            using StudioButton.RowScope row = new StudioButton.RowScope();
            if (StudioButton.Draw(new GUIContent("New", "Create a shared day plan asset.")))
            {
                string path = EditorUtility.SaveFilePanelInProject("Create Day Plan", "DayFlowPlan", "asset", "Choose where to save the plan.");
                if (!string.IsNullOrEmpty(path))
                {
                    SpawnFlowPlan plan = CreateInstance<SpawnFlowPlan>();
                    AssetDatabase.CreateAsset(plan, path);
                    property.objectReferenceValue = plan;
                    SpawnFlowPlanWindow.Open(plan);
                }
            }
            using (new EditorGUI.DisabledScope(property.objectReferenceValue == null))
                if (StudioButton.Draw(new GUIContent("Edit", "Open the linked plan in its own window.")))
                    SpawnFlowPlanWindow.Open((SpawnFlowPlan)property.objectReferenceValue);
        }

        /// <summary>Shows each day in play order with its scene and visit list.</summary>
        /// <param name="days">Days in the plan.</param>
        private static void Days(SerializedProperty days)
        {
            // Stop drawing old rows after moving or removing a day.
            for (int index = 0; index < days.arraySize; index++)
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    SerializedProperty day = days.GetArrayElementAtIndex(index);
                    if (StudioArrayGUI.Header(days, index, new GUIContent("Day " + (index + 1) + " · " + day.FindPropertyRelative("Name").stringValue, days.tooltip)))
                        break;
                    if (!day.isExpanded)
                        continue;
                    using StudioIndentScope indent = new StudioIndentScope();
                    HoverControls.Field(day, "Name");
                    if (SpawnFlowKeyframeControls.Section(day.FindPropertyRelative("Scene"), "Scene and Events"))
                        using (new StudioIndentScope())
                        {
                            Scene(day.FindPropertyRelative("Scene"), "Scene");
                            SpawnFlowSceneControls.Draw(day);
                        }
                    DayLength(day);
                    Steps(day.FindPropertyRelative("Steps"), day.FindPropertyRelative("Selection").enumValueIndex == (int)SpawnSelection.WeightedRandom);
                }
            if (StudioButton.Draw(new GUIContent("+ Add Day", "Add a day at the end of the plan.")))
            {
                days.arraySize++;
                SerializedProperty added = days.GetArrayElementAtIndex(days.arraySize - 1);
                added.boxedValue = new SpawnFlowDay { Name = "Day " + days.arraySize };
                added.isExpanded = true;
            }
        }

        /// <summary>Shows a timer or visit count, depending on how the day ends.</summary>
        /// <param name="day">Day whose duration and visit order are being edited.</param>
        private static void DayLength(SerializedProperty day)
        {
            if (!SpawnFlowKeyframeControls.Section(day.FindPropertyRelative("LengthMode"), "Duration and Selection"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(day, "LengthMode");
            switch ((DayLengthMode)day.FindPropertyRelative("LengthMode").enumValueIndex)
            {
                case DayLengthMode.Timer:
                    HoverControls.Field(day, "DayDuration");
                    break;
                case DayLengthMode.SpawnCount:
                    HoverControls.Field(day, "RandomCount");
                    if (day.FindPropertyRelative("RandomCount").boolValue)
                    {
                        Integer(day.FindPropertyRelative("Minimum"), 1, 100);
                        Integer(day.FindPropertyRelative("Maximum"), 1, 100);
                    }
                    else
                        Integer(day.FindPropertyRelative("Count"), 1, 100);
                    break;
            }
            HoverControls.Field(day, "Selection");
        }

        /// <summary>Shows each visitor prefab, its arrival and departure settings and the conditions that finish its visit.</summary>
        /// <param name="steps">Visit steps for this day.</param>
        /// <param name="weighted">True if this day's visitor choice uses weights.</param>
        private static void Steps(SerializedProperty steps, bool weighted)
        {
            for (int index = 0; index < steps.arraySize; index++)
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    SerializedProperty step = steps.GetArrayElementAtIndex(index);
                    if (StudioArrayGUI.Header(steps, index, new GUIContent("Spawn " + (index + 1) + " · " + step.FindPropertyRelative("Name").stringValue, steps.tooltip)))
                        break;
                    if (!step.isExpanded)
                        continue;
                    using StudioIndentScope indent = new StudioIndentScope();
                    HoverControls.Field(step, "Name");
                    TransferInteractionControls.Prefab(step.FindPropertyRelative("Prefab"));
                    if (SpawnFlowKeyframeControls.Section(step.FindPropertyRelative("Completions"), "Completion Rules"))
                        using (new StudioIndentScope())
                            Completions(step);
                    if (SpawnFlowKeyframeControls.Section(step.FindPropertyRelative("ArrivalDialogueEnabled"), "Arrival Events"))
                        using (new StudioIndentScope())
                        {
                            HoverControls.Field(step, "ArrivalDialogueEnabled", "Walk-in Dialogue");
                            if (step.FindPropertyRelative("ArrivalDialogueEnabled").boolValue)
                                Completion(step, step.FindPropertyRelative("ArrivalDialogue"), "Dialogue", true);
                            HoverControls.Field(step, "NewCustomerSound", "Arrival Sound");
                        }
                    if (weighted)
                        HoverControls.Field(step, "Weight");
                    HoverControls.Field(step, "Delay");
                    if (SpawnFlowKeyframeControls.Section(step.FindPropertyRelative("Position"), "Spawn Placement"))
                        using (new StudioIndentScope())
                        {
                            StudioVectorControls.Draw(step.FindPropertyRelative("Position"), -20f, 20f);
                            StudioVectorControls.Draw(step.FindPropertyRelative("Rotation"), -360f, 360f);
                        }
                    SpawnFlowKeyframeControls.Path(step.FindPropertyRelative("WalkIn"), "Walk In · Travel Path");
                    SpawnFlowKeyframeControls.Path(step.FindPropertyRelative("WalkOut"), "Walk Out · Travel Path");
                    SpawnFlowAnimatorControls.Draw(step);
                }
            if (StudioButton.Draw(new GUIContent("+ Add Spawn", "Add a visitor step at the end of the list.")))
            {
                steps.arraySize++;
                SerializedProperty added = steps.GetArrayElementAtIndex(steps.arraySize - 1);
                added.boxedValue = new SpawnFlowStep
                {
                    Name = "Spawn " + steps.arraySize,
                    WalkIn = new SpawnFlowAnimation { Space = SpawnFlowSpace.World },
                    WalkOut = new SpawnFlowAnimation { Space = SpawnFlowSpace.World }
                };
                added.isExpanded = true;
            }
        }

        /// <summary>Shows which cards or dialogue steps can end this visit.</summary>
        /// <param name="step">Visit step that owns the completion rules.</param>
        private static void Completions(SerializedProperty step)
        {
            SerializedProperty sources = step.FindPropertyRelative("Completions");
            SerializedProperty checkpoints = step.FindPropertyRelative("CompletionSteps");
            if (sources.arraySize > 1)
                UnlockInteractionControls.ConditionLogic(step.FindPropertyRelative("RequireAll"));
            for (int index = 0; index < sources.arraySize; index++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    Completion(step, sources.GetArrayElementAtIndex(index), "Complete On " + (index + 1), index: index);
                    if (GUILayout.Button(new GUIContent("−", "Remove this completion requirement."), GUILayout.Width(24f)))
                    {
                        // Remove the checkpoint at the same index as its card.
                        sources.GetArrayElementAtIndex(index).objectReferenceValue = null;
                        sources.DeleteArrayElementAtIndex(index);
                        if (index < checkpoints.arraySize)
                            checkpoints.DeleteArrayElementAtIndex(index);
                        break;
                    }
                }
                DialogueStepControls.DrawArray(checkpoints, index, sources.GetArrayElementAtIndex(index).objectReferenceValue as ObjectInteraction);
            }
            if (StudioButton.Draw(new GUIContent("+ Completion", "Add another card that can finish this visit.")))
            {
                sources.arraySize++;
                sources.GetArrayElementAtIndex(sources.arraySize - 1).objectReferenceValue = null;
            }
        }

        /// <summary>Lets the visit pick a card from its prefab for completion or arrival dialogue.</summary>
        /// <param name="step">Visit step that supplies the prefab.</param>
        /// <param name="property">Card field to update.</param>
        /// <param name="title">Field label in the tool.</param>
        /// <param name="dialogueOnly">True to list only Dialogue cards.</param>
        /// <param name="index">Index of its checkpoint, or minus one for arrival dialogue.</param>
        private static void Completion(SerializedProperty step, SerializedProperty property, string title, bool dialogueOnly = false, int index = -1)
        {
            GameObject prefab = step.FindPropertyRelative("Prefab").objectReferenceValue as GameObject;
            ObjectInteraction current = property.objectReferenceValue as ObjectInteraction;
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent(title, property.tooltip));
            Rect rect = field.GetRect(EditorGUIUtility.singleLineHeight);
            rect = field.ValueRect(rect);
            if (!GUI.Button(rect, current != null ? current.InteractionName : "Select Interaction", EditorStyles.popup))
                return;
            string checkpoints = index >= 0 ? step.FindPropertyRelative("CompletionSteps").propertyPath : null;
            GenericMenu menu = new GenericMenu { allowDuplicateNames = true };
            // Find cards only when the picker opens.
            if (prefab != null)
                foreach (ObjectInteraction source in prefab.GetComponentsInChildren<ObjectInteraction>(true))
                    if (source is not ObjectSpawnManager && (!dialogueOnly || source is ObjectDialogue))
                    {
                        menu.AddItem(new GUIContent(source.InteractionName), current == source,
                            StudioFieldMenu.DelayedEdit(property, field =>
                            {
                                // A new completion card must not keep the old card's dialogue checkpoint.
                                if (checkpoints != null && field.objectReferenceValue != source)
                                {
                                    SerializedProperty selectedSteps = field.serializedObject.FindProperty(checkpoints);
                                    if (selectedSteps != null && index < selectedSteps.arraySize)
                                        selectedSteps.GetArrayElementAtIndex(index).boxedValue = new DialogueStepReference();
                                }
                                field.objectReferenceValue = source;
                            }));
                    }
            if (menu.GetItemCount() == 0)
                menu.AddDisabledItem(new GUIContent("No interactions on this prefab"));
            menu.DropDown(rect);
        }

        #endregion
        #region Shared Controls

        /// <summary>Shows the scene asset and saves its path for the runtime plan.</summary>
        /// <param name="property">Serialized scene path.</param>
        /// <param name="label">Field label in the tool.</param>
        private static void Scene(SerializedProperty property, string label)
        {
            SceneAsset current = AssetDatabase.LoadAssetAtPath<SceneAsset>(property.stringValue);
            EditorGUI.BeginChangeCheck();
            SceneAsset selected = (SceneAsset)StudioGUI.ObjectField(StudioFieldMenu.Value(property, new GUIContent(label, property.tooltip)), current, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck())
                property.stringValue = selected != null ? AssetDatabase.GetAssetPath(selected) : string.Empty;
        }

        /// <summary>Draws a plan field with its Inspector label and tooltip.</summary>
        /// <param name="data">Serialized plan draft.</param>
        /// <param name="name">Serialized field name.</param>
        private static void Field(SerializedObject data, string name)
        {
            StudioGUI.PropertyField(data.FindProperty(name));
        }

        /// <summary>Shows a number field and a slider for the usual range.</summary>
        /// <param name="property">Integer field to draw.</param>
        /// <param name="minimum">Low end of the slider.</param>
        /// <param name="maximum">High end of the slider.</param>
        private static void Integer(SerializedProperty property, int minimum, int maximum)
        {
            property.intValue = StudioGUI.IntField(StudioFieldMenu.Value(property, new GUIContent(property.displayName, property.tooltip)),
                property.intValue, minimum, maximum);
        }

        /// <summary>Enables scenes already in Build Settings and adds missing ones at the end.</summary>
        /// <param name="plan">Plan whose scene links to register.</param>
        private static void RegisterScenes(SpawnFlowPlan plan)
        {
            System.Collections.Generic.List<EditorBuildSettingsScene> scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string path in Paths(plan))
            {
                if (string.IsNullOrEmpty(path))
                    continue;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    Debug.LogWarning("Assign an existing scene: " + path, plan);
                    continue;
                }
                int index = scenes.FindIndex(scene => scene.path == path);
                if (index >= 0)
                    scenes[index].enabled = true;
                else
                    scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>Lists the scenes the plan can open with its current settings.</summary>
        /// <param name="plan">Configured day plan.</param>
        /// <returns>Day scenes, pause scene and Main Menu when looping is off.</returns>
        private static System.Collections.Generic.IEnumerable<string> Paths(SpawnFlowPlan plan)
        {
            if (plan.Days != null)
                foreach (SpawnFlowDay day in plan.Days)
                    if (day != null)
                        yield return day.Scene;
            yield return plan.PauseScene;
            if (!plan.Loop)
                yield return plan.MainMenu;
        }

        #endregion
        #endregion
    }
}
