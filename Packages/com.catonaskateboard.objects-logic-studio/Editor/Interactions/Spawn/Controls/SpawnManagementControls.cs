using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the Day Flow link or the completion rules for spawning prefabs.</summary>
    internal static class SpawnManagementControls
    {
        #region State

        private static GameObject cachedPrefab;
        private static ObjectInteraction[] sources = Array.Empty<ObjectInteraction>();
        private static GUIContent[] names = Array.Empty<GUIContent>();
        private static bool dirty = true;

        #endregion

        #region Methods

        #region Catalog

        /// <summary>Listens for project edits that can change the list of source cards.</summary>
        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorApplication.projectChanged += Invalidate;
        }

        /// <summary>Marks source labels for a refresh next time their picker draws.</summary>
        private static void Invalidate()
        {
            dirty = true;
        }

        /// <summary>Rebuilds labels and references for cards on the current source prefab.</summary>
        /// <param name="prefab">Source prefab whose cards can trigger spawning.</param>
        private static void Refresh(GameObject prefab)
        {
            // Reuse the picker list until the prefab or an asset changes.
            if (!dirty && cachedPrefab == prefab)
                return;
            dirty = false;
            cachedPrefab = prefab;
            List<ObjectInteraction> found = new List<ObjectInteraction>();
            if (prefab != null)
                foreach (ObjectInteraction source in prefab.GetComponentsInChildren<ObjectInteraction>(true))
                    if (source is not ObjectSpawnManager)
                        found.Add(source);
            sources = found.ToArray();
            names = new GUIContent[sources.Length + 1];
            names[0] = new GUIContent("Select an existing interaction", "Choose a card on the source prefab.");
            for (int index = 0; index < sources.Length; index++)
                names[index + 1] = new GUIContent(sources[index].InteractionName + " (" + sources[index].GetType().Name.Replace("Object", string.Empty)
                    + ", " + AnimationUtility.CalculateTransformPath(sources[index].transform, prefab.transform) + ", " + (index + 1) + ")",
                    "Count completions from this card.");
        }

        #endregion

        #region Drawing

        /// <summary>Shows the settings used by the selected spawn mode.</summary>
        /// <param name="settings">Spawn Management draft or preset.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (sections.Draw("Spawn mode", "Choose completion rules or a day flow.", settings, "Mode"))
                using (new StudioIndentScope())
                    HoverControls.Field(settings, "Mode", "Spawn Mode");
            if (settings.FindPropertyRelative("Mode").enumValueIndex == (int)SpawnManagementMode.DayFlow)
            {
                if (sections.Draw("Day flow", "Choose the sequence to run.", settings, "Flow"))
                    using (new StudioIndentScope())
                        SpawnFlowPlanEditor.Link(settings.FindPropertyRelative("Flow"));
                return;
            }
            if (sections.Draw("Spawn Conditions", "Choose which cards each source instance must complete.", settings, "SourcePrefab", "Conditions", "RequireAll", "Repeat", "CyclesPerInstance"))
                using (new StudioIndentScope())
                {
                    TransferInteractionControls.Prefab(settings.FindPropertyRelative("SourcePrefab"));
                    Refresh((GameObject)settings.FindPropertyRelative("SourcePrefab").objectReferenceValue);
                    Conditions(settings.FindPropertyRelative("Conditions"));
                    if (settings.FindPropertyRelative("Conditions").arraySize > 1)
                        HoverControls.Field(settings, "RequireAll");
                    HoverControls.Field(settings, "Repeat");
                    if (settings.FindPropertyRelative("Repeat").boolValue)
                        HoverControls.Field(settings, "CyclesPerInstance");
                }
            if (sections.Draw("Spawn Draw", "Choose which prefabs can spawn and how to pick them.", settings, "Selection", "Choices", "Draws", "WithoutReplacement", "Chance", "FixedSeed", "Seed"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "Selection");
                    Choices(settings.FindPropertyRelative("Choices"), settings.FindPropertyRelative("Selection").enumValueIndex == (int)SpawnSelection.WeightedRandom);
                    HoverControls.Field(settings, "Draws");
                    if (settings.FindPropertyRelative("Draws").intValue > 1)
                        HoverControls.Field(settings, "WithoutReplacement");
                    HoverControls.Field(settings, "Chance");
                    HoverControls.Field(settings, "FixedSeed");
                    if (settings.FindPropertyRelative("FixedSeed").boolValue)
                        HoverControls.Field(settings, "Seed");
                }
            Animation(settings.FindPropertyRelative("Animation"), sections);
            if (sections.Draw("Spawn Placement", "Set where and when objects appear, and how many can exist at once.", settings, "MinimumDelay", "MaximumDelay", "Position", "Rotation", "Radius", "RandomYaw", "LimitAlive", "MaximumAlive"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "MinimumDelay");
                    HoverControls.Field(settings, "MaximumDelay");
                    HoverControls.Field(settings, "Position");
                    HoverControls.Field(settings, "Rotation");
                    HoverControls.Field(settings, "Radius");
                    HoverControls.Field(settings, "RandomYaw");
                    HoverControls.Field(settings, "LimitAlive");
                    if (settings.FindPropertyRelative("LimitAlive").boolValue)
                        HoverControls.Field(settings, "MaximumAlive");
                }
        }

        /// <summary>Shows the arrival pose, duration and curve when animation is on.</summary>
        /// <param name="animation">Arrival settings in the draft or preset.</param>
        /// <param name="sections">Saved foldout state.</param>
        private static void Animation(SerializedProperty animation, ObjectStudioSections sections)
        {
            if (!sections.Draw("Spawn Animation", "Move the object into place before restoring its collisions and interactions.", animation))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(animation, "Enabled");
            if (!animation.FindPropertyRelative("Enabled").boolValue)
                return;
            HoverControls.Field(animation, "Duration");
            HoverControls.Field(animation, "Offset");
            HoverControls.Field(animation, "Rotation");
            HoverControls.Field(animation, "Scale");
            HoverControls.Field(animation, "Progress");
        }

        /// <summary>Shows each source card, required count and optional dialogue step.</summary>
        /// <param name="conditions">List of completion conditions.</param>
        private static void Conditions(SerializedProperty conditions)
        {
            if (!ObjectGroupScope.Allows(conditions))
                return;
            // Keep a warning on any link that is no longer in the chosen prefab.
            for (int index = 0; index < conditions.arraySize; index++)
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    SerializedProperty row = conditions.GetArrayElementAtIndex(index);
                    SerializedProperty source = row.FindPropertyRelative("Source");
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        int current = Array.IndexOf(sources, source.objectReferenceValue as ObjectInteraction) + 1;
                        EditorGUI.BeginChangeCheck();
                        int selected = StudioGUI.Popup(StudioFieldMenu.Value(source, new GUIContent("Interaction", source.tooltip)), current, names);
                        if (EditorGUI.EndChangeCheck())
                        {
                            // A new card needs a new binding and its own dialogue step.
                            source.objectReferenceValue = selected > 0 ? sources[selected - 1] : null;
                            row.FindPropertyRelative("SourceId").stringValue = string.Empty;
                            row.FindPropertyRelative("Step").boxedValue = new DialogueStepReference();
                        }
                        if (GUILayout.Button(new GUIContent("−", "Remove this completion condition."), GUILayout.Width(28f)))
                        {
                            conditions.DeleteArrayElementAtIndex(index);
                            break;
                        }
                    }
                    HoverControls.Field(row, "Count");
                    DialogueStepControls.Draw(row.FindPropertyRelative("Step"), source.objectReferenceValue as ObjectInteraction);
                    if (source.objectReferenceValue != null && Array.IndexOf(sources, source.objectReferenceValue as ObjectInteraction) < 0)
                        EditorGUILayout.LabelField("Choose an interaction from the current source prefab.", EditorStyles.miniLabel);
                }
            if (StudioButton.Draw(new GUIContent("+ Add Completion Condition", "Add a card that must complete on the source instance.")))
            {
                conditions.arraySize++;
                conditions.GetArrayElementAtIndex(conditions.arraySize - 1).boxedValue = new SpawnCondition();
            }
        }

        /// <summary>Shows output prefabs and their weights when Weighted Random is on.</summary>
        /// <param name="choices">List of possible output prefabs.</param>
        /// <param name="weighted">True if the draw uses weights.</param>
        private static void Choices(SerializedProperty choices, bool weighted)
        {
            if (!ObjectGroupScope.Allows(choices))
                return;
            for (int index = 0; index < choices.arraySize; index++)
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    SerializedProperty row = choices.GetArrayElementAtIndex(index);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        TransferInteractionControls.Prefab(row.FindPropertyRelative("Prefab"));
                        if (GUILayout.Button(new GUIContent("−", "Remove this output choice."), GUILayout.Width(28f)))
                        {
                            choices.DeleteArrayElementAtIndex(index);
                            break;
                        }
                    }
                    if (weighted)
                        HoverControls.Field(row, "Weight");
                }
            if (StudioButton.Draw(new GUIContent("+ Add Output Prefab", "Add another prefab choice.")))
            {
                choices.arraySize++;
                SerializedProperty added = choices.GetArrayElementAtIndex(choices.arraySize - 1);
                added.FindPropertyRelative("Prefab").objectReferenceValue = null;
                added.FindPropertyRelative("Weight").floatValue = 1f;
            }
        }

        #endregion

        #endregion
    }
}
