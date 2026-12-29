using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the Slice sequence for object drafts and presets.</summary>
    internal static class SliceControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows targeting, audio and the ordered cuts for this Slice card.</summary>
        /// <param name="settings">Slice draft or preset.</param>
        /// <param name="sections">Saved foldout state.</param>
        internal static void Draw(SerializedProperty settings, ObjectStudioSections sections)
        {
            if (sections.Draw("Slice Targeting", "Choose reach, aiming and priority for the next cut.", settings, "Target", "Priority", "WeaponHitOnly", "Contact"))
                using (new StudioIndentScope())
                {
                    SerializedProperty target = settings.FindPropertyRelative("Target");
                    HoverControls.Field(target, "Distance");
                    HoverControls.Field(target, "Mode", "Targeting Mode");
                    TransferInteractionControls.Aim(target, "Mode", "Offset");
                    HoverControls.Field(target, "ObstacleMask");
                    HoverControls.Field(settings, "Priority");
                    HoverControls.Field(settings, "WeaponHitOnly");
                    FlagContactControls.Draw(settings.FindPropertyRelative("Contact"));
                }
            if (sections.Draw("Slice Audio", "Choose the sound to play after a cut.", settings, "Sound", "SoundEvent", "Ingredient"))
                using (new StudioIndentScope())
                {
                    HoverControls.Field(settings, "Sound");
                    if (settings.FindPropertyRelative("Sound").boolValue)
                    {
                        HoverControls.Field(settings, "SoundEvent");
                        if (settings.FindPropertyRelative("SoundEvent").enumValueIndex == (int)SliceSound.IngredientSlice)
                            HoverControls.Field(settings, "Ingredient");
                    }
                }
            if (!sections.Draw("Slice Sequence", "Set the order of the cuts. Each press runs one step.", settings, "Interval", "Steps"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(settings, "Interval");
            GameObject source = HierarchyPathMenu.Source(settings);
            SerializedProperty steps = settings.FindPropertyRelative("Steps");
            for (int index = 0; index < steps.arraySize; index++)
            {
                SerializedProperty step = steps.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    if (Header(steps, step, index))
                        break;
                    if (!step.isExpanded)
                        continue;
                    using (new StudioIndentScope())
                    {
                        HoverControls.Field(step, "Name");
                        if (index == steps.arraySize - 1 || step.FindPropertyRelative("Consume").boolValue)
                            HoverControls.Field(step, "Consume");
                        if (!step.FindPropertyRelative("Consume").boolValue)
                        {
                            ItemAppearanceControls.DrawList(step.FindPropertyRelative("Meshes"), source, true);
                            ItemAppearanceControls.DrawList(step.FindPropertyRelative("Materials"), source, false);
                        }
                        SerializedProperty spawns = step.FindPropertyRelative("Spawns");
                        DrawSpawns(spawns);
                        if (spawns.arraySize > 0)
                        {
                            HoverControls.Field(step, "OutputLaunch");
                            if (step.FindPropertyRelative("OutputLaunch").enumValueIndex == (int)SliceOutputLaunch.DirectionalBurst)
                            {
                                HoverControls.Field(step, "LaunchSpeed");
                                HoverControls.Field(step, "LaunchSpread");
                            }
                        }
                        // Show individual throws only when the last cut can leave several pieces in hand.
                        if (step.FindPropertyRelative("Consume").boolValue && spawns.arraySize > 0)
                        {
                            HoverControls.Field(step, "KeepOutputsHeld");
                            if (spawns.arraySize > 1 && step.FindPropertyRelative("KeepOutputsHeld").boolValue)
                                using (new StudioIndentScope())
                                    HoverControls.Field(step, "ThrowAsShuriken");
                        }
                    }
                }
            }
            if (StudioButton.Draw(new GUIContent("+ Add Slice Step", "Add a cut at the end of the sequence.")))
            {
                steps.arraySize++;
                SerializedProperty added = steps.GetArrayElementAtIndex(steps.arraySize - 1);
                added.FindPropertyRelative("Name").stringValue = "Slice " + steps.arraySize;
                added.FindPropertyRelative("Consume").boolValue = false;
                added.FindPropertyRelative("KeepOutputsHeld").boolValue = false;
                added.FindPropertyRelative("ThrowAsShuriken").boolValue = true;
                added.FindPropertyRelative("Meshes").arraySize = 0;
                added.FindPropertyRelative("Materials").arraySize = 0;
                added.FindPropertyRelative("Spawns").arraySize = 0;
                added.FindPropertyRelative("OutputLaunch").enumValueIndex = (int)SliceOutputLaunch.FromWeapon;
                added.FindPropertyRelative("LaunchSpeed").floatValue = 3f;
                added.FindPropertyRelative("LaunchSpread").floatValue = 35f;
                added.isExpanded = true;
            }
        }

        /// <summary>Draws the cut's foldout and its move and remove buttons.</summary>
        /// <param name="steps">List to reorder or remove from.</param>
        /// <param name="step">Cut shown on this row.</param>
        /// <param name="index">Row position in the sequence.</param>
        /// <returns>True if the list changed and the caller should stop drawing old rows.</returns>
        private static bool Header(SerializedProperty steps, SerializedProperty step, int index)
        {
            using EditorGUILayout.HorizontalScope row = new EditorGUILayout.HorizontalScope();
            step.isExpanded = StudioArrayGUI.Foldout(step,
                new GUIContent((index + 1) + ". " + step.FindPropertyRelative("Name").stringValue, "Edit this cut's appearance and outputs."));
            using (new EditorGUI.DisabledScope(index == 0))
                if (GUILayout.Button(new GUIContent("↑", "Move this step earlier."), GUILayout.Width(26f)))
                    return steps.MoveArrayElement(index, index - 1);
            using (new EditorGUI.DisabledScope(index == steps.arraySize - 1))
                if (GUILayout.Button(new GUIContent("↓", "Move this step later."), GUILayout.Width(26f)))
                    return steps.MoveArrayElement(index, index + 1);
            if (!GUILayout.Button(new GUIContent("−", "Remove this step."), GUILayout.Width(26f)))
                return false;
            steps.DeleteArrayElementAtIndex(index);
            return true;
        }

        /// <summary>Draws the prefab and relative pose of each cut output.</summary>
        /// <param name="spawns">Output list for the current cut.</param>
        private static void DrawSpawns(SerializedProperty spawns)
        {
            spawns.isExpanded = StudioArrayGUI.Foldout(spawns, new GUIContent("Prefab Outputs", spawns.tooltip));
            if (!spawns.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            for (int index = 0; index < spawns.arraySize; index++)
            {
                SerializedProperty spawn = spawns.GetArrayElementAtIndex(index);
                using (new EditorGUILayout.HorizontalScope())
                {
                    TransferInteractionControls.Prefab(spawn.FindPropertyRelative("Prefab"));
                    if (GUILayout.Button(new GUIContent("−", "Remove this prefab output."), GUILayout.Width(26f)))
                    {
                        spawns.DeleteArrayElementAtIndex(index);
                        break;
                    }
                }
                HoverControls.Field(spawn, "Position");
                HoverControls.Field(spawn, "Rotation");
            }
            if (!StudioButton.Draw(new GUIContent("+ Add Prefab Output", "Add another piece to spawn at this cut.")))
                return;
            spawns.arraySize++;
            SerializedProperty added = spawns.GetArrayElementAtIndex(spawns.arraySize - 1);
            added.FindPropertyRelative("Prefab").objectReferenceValue = null;
            added.FindPropertyRelative("Position").vector3Value = Vector3.zero;
            added.FindPropertyRelative("Rotation").vector3Value = Vector3.zero;
        }

        #endregion

        #endregion
    }
}
