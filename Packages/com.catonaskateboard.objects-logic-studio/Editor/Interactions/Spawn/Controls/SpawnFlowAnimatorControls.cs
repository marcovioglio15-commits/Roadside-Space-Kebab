using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the Animator and transform track settings for a visitor.</summary>
    internal static class SpawnFlowAnimatorControls
    {
        #region Methods
        #region Controls

        /// <summary>Shows roles that the visitor's paths and cards can trigger.</summary>
        /// <param name="step">Visit step being edited.</param>
        internal static void Draw(SerializedProperty step)
        {
            GameObject prefab = step.FindPropertyRelative("Prefab").objectReferenceValue as GameObject;
            SerializedProperty settings = step.FindPropertyRelative("CharacterAnimation");
            if (!SpawnFlowKeyframeControls.Section(settings, "Character Animations"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            // Only show roles the visitor can enter during this step.
            bool walking = step.FindPropertyRelative("WalkIn.Enabled").boolValue || step.FindPropertyRelative("WalkOut.Enabled").boolValue;
            bool pay = SpawnFlowAnimatorSettings.SupportsPay(prefab);
            bool death = SpawnFlowAnimatorSettings.SupportsDeath(prefab);
            bool talk = SpawnFlowAnimatorSettings.SupportsTalk(prefab);
            if (AnimatorMode(settings.FindPropertyRelative("Idle")) || walking && AnimatorMode(settings.FindPropertyRelative("Walk"))
                || talk && AnimatorMode(settings.FindPropertyRelative("Talk"))
                || pay && AnimatorMode(settings.FindPropertyRelative("Pay")) || death && AnimatorMode(settings.FindPropertyRelative("Death")))
                Controller(settings, prefab);
            Animator animator = settings.FindPropertyRelative("Target").objectReferenceValue as Animator;
            Role(settings, prefab, animator, "Idle");
            if (walking)
                Role(settings, prefab, animator, "Walk");
            if (talk)
                Role(settings, prefab, animator, "Talk");
            if (pay)
                Role(settings, prefab, animator, "Pay");
            if (death)
                Role(settings, prefab, animator, "Death");
            ClearUnavailable(settings, pay, death, talk);
        }

        /// <summary>Checks if a role should show the shared Animator settings.</summary>
        /// <param name="role">Character role to inspect.</param>
        /// <returns>True if it uses Animator mode.</returns>
        private static bool AnimatorMode(SerializedProperty role)
        {
            return (SpawnFlowAnimationMode)role.FindPropertyRelative("Mode").enumValueIndex == SpawnFlowAnimationMode.Animator;
        }

        /// <summary>Draws the controller state or track list that this role uses.</summary>
        /// <param name="settings">Character animation draft.</param>
        /// <param name="prefab">Visitor prefab supplying transform targets.</param>
        /// <param name="animator">Selected Animator, if there is one.</param>
        /// <param name="label">Name of the role in the tool.</param>
        private static void Role(SerializedProperty settings, GameObject prefab, Animator animator, string label)
        {
            SerializedProperty role = settings.FindPropertyRelative(label);
            if (!SpawnFlowKeyframeControls.Section(role, label))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(role, "Mode");
            switch ((SpawnFlowAnimationMode)role.FindPropertyRelative("Mode").enumValueIndex)
            {
                case SpawnFlowAnimationMode.Animator:
                    if (animator != null && animator.runtimeAnimatorController != null)
                    {
                        State(role, animator, label);
                        if (label == "Walk" && role.FindPropertyRelative("Clip").objectReferenceValue != null)
                        {
                            // Keep the toggle available when it needs to be turned off after a state change.
                            bool hasMultiplier = !string.IsNullOrWhiteSpace(role.FindPropertyRelative("SpeedParameter").stringValue);
                            SerializedProperty matchSpeed = settings.FindPropertyRelative("SynchronizeWalk");
                            if (hasMultiplier || matchSpeed.boolValue)
                                HoverControls.Field(settings, "SynchronizeWalk", "Match Walk Speed");
                            if (hasMultiplier && matchSpeed.boolValue)
                                HoverControls.Field(settings, "WalkReferenceSpeed");
                        }
                    }
                    break;
                case SpawnFlowAnimationMode.TransformKeyframes:
                    SpawnFlowKeyframeControls.Tracks(role, prefab, label is "Idle" or "Walk" or "Talk");
                    break;
            }
        }

        /// <summary>Shows the Animator picker and blend time for roles using its controller.</summary>
        /// <param name="settings">Character animation draft.</param>
        /// <param name="prefab">Visitor prefab that supplies the Animator.</param>
        private static void Controller(SerializedProperty settings, GameObject prefab)
        {
            if (!SpawnFlowKeyframeControls.Section(settings.FindPropertyRelative("Target"), "Animator Settings"))
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            Target(settings.FindPropertyRelative("Target"), prefab);
            if (settings.FindPropertyRelative("Target").objectReferenceValue is not Animator animator)
                return;
            using (new EditorGUI.DisabledScope(true))
                StudioGUI.ObjectField(new GUIContent("Controller", "Controller assigned to the selected prefab Animator."),
                    animator.runtimeAnimatorController, typeof(RuntimeAnimatorController), false);
            if (animator.runtimeAnimatorController != null)
                HoverControls.Field(settings, "BlendDuration");
        }

        /// <summary>Offers to clear roles that lost the card needed to play them.</summary>
        /// <param name="settings">Character animation draft.</param>
        /// <param name="pay">True if this prefab can collect prices.</param>
        /// <param name="death">True if this prefab can launch itself with Eject.</param>
        /// <param name="talk">True if this prefab can start Dialogue.</param>
        private static void ClearUnavailable(SerializedProperty settings, bool pay, bool death, bool talk)
        {
            SerializedProperty payment = settings.FindPropertyRelative("Pay");
            SerializedProperty ejection = settings.FindPropertyRelative("Death");
            bool clearPay = !pay && Selected(payment);
            bool clearDeath = !death && Selected(ejection);
            bool clearTalk = !talk && Selected(settings.FindPropertyRelative("Talk"));
            if ((!clearPay && !clearDeath && !clearTalk) || !StudioButton.Draw(new GUIContent("Clear Unavailable Roles",
                "Clear Pay, Death or Talk settings that no longer have a matching card.")))
                return;
            if (clearPay)
                payment.boxedValue = new SpawnFlowAnimatorState();
            if (clearDeath)
                ejection.boxedValue = new SpawnFlowAnimatorState();
            if (clearTalk)
                settings.FindPropertyRelative("Talk").boxedValue = new SpawnFlowAnimatorState { Mode = SpawnFlowAnimationMode.None };
        }

        /// <summary>Checks whether the role still has a state or tracks to clear.</summary>
        /// <param name="property">Role to check.</param>
        /// <returns>True if tracks mode, a state path or a clip is still selected.</returns>
        private static bool Selected(SerializedProperty property)
        {
            return (SpawnFlowAnimationMode)property.FindPropertyRelative("Mode").enumValueIndex == SpawnFlowAnimationMode.TransformKeyframes
                || AnimatorMode(property) && (property.FindPropertyRelative("Clip").objectReferenceValue != null
                || !string.IsNullOrWhiteSpace(property.FindPropertyRelative("Path").stringValue));
        }

        /// <summary>Opens the picker for Animators on the visitor prefab.</summary>
        /// <param name="property">Field that stores the selected Animator.</param>
        /// <param name="prefab">Visitor prefab supplying menu entries.</param>
        private static void Target(SerializedProperty property, GameObject prefab)
        {
            Animator current = property.objectReferenceValue as Animator;
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Character Animator", property.tooltip));
            Rect rect = field.ValueRect(field.GetRect(EditorGUIUtility.singleLineHeight));
            if (!GUI.Button(rect, current != null ? current.name : "None", EditorStyles.popup))
                return;
            GenericMenu menu = new GenericMenu();
            menu.AddItem(new GUIContent("None"), current == null,
                StudioFieldMenu.DelayedEdit(property, field => field.objectReferenceValue = null));
            if (prefab != null)
                foreach (Animator candidate in prefab.GetComponentsInChildren<Animator>(true))
                {
                    Animator selected = candidate;
                    string label = AnimationUtility.CalculateTransformPath(candidate.transform, prefab.transform);
                    menu.AddItem(new GUIContent(string.IsNullOrEmpty(label) ? prefab.name : label), current == selected,
                        StudioFieldMenu.DelayedEdit(property, field => field.objectReferenceValue = selected));
                }
            menu.DropDown(rect);
        }

        /// <summary>Lists one-clip states from the selected Animator, including nested states and overrides.</summary>
        /// <param name="property">Role that receives the new state and clip.</param>
        /// <param name="animator">Prefab Animator supplying the controller.</param>
        /// <param name="label">Role name, used to decide whether clips must loop.</param>
        private static void State(SerializedProperty property, Animator animator, string label)
        {
            AnimationClip current = property.FindPropertyRelative("Clip").objectReferenceValue as AnimationClip;
            using StudioFieldLayout field = new StudioFieldLayout(new GUIContent("Controller State", property.tooltip));
            Rect rect = field.ValueRect(field.GetRect(EditorGUIUtility.singleLineHeight));
            if (!GUI.Button(rect, current != null ? current.name : "None", EditorStyles.popup))
                return;
            GenericMenu menu = new GenericMenu();
            menu.AddItem(new GUIContent("None"), current == null,
                StudioFieldMenu.DelayedEdit(property, field => Select(field, string.Empty, null, 0)));
            RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
            List<AnimatorOverrideController> overrides = new List<AnimatorOverrideController>();
            // Unwrap override controllers until the state machine can be read.
            while (runtime is AnimatorOverrideController replacement)
            {
                overrides.Add(replacement);
                runtime = replacement.runtimeAnimatorController;
            }
            if (runtime is AnimatorController controller)
            {
                AnimatorControllerLayer[] layers = controller.layers;
                for (int layer = 0; layer < layers.Length; layer++)
                    States(menu, property, layers[layer].stateMachine,
                        layers[layer].name, layer, overrides, label is "Walk" or "Idle" or "Talk");
            }
            menu.DropDown(rect);
        }

        #endregion
        #region Controller Catalog

        /// <summary>Adds eligible states from this machine and its children to the menu.</summary>
        /// <param name="menu">Menu receiving selectable clips.</param>
        /// <param name="property">Role that stores the selected state path.</param>
        /// <param name="machine">Current state machine.</param>
        /// <param name="prefix">Layer and parent machine names for the state paths.</param>
        /// <param name="layer">Owning controller layer.</param>
        /// <param name="overrides">Outer-to-inner override controllers.</param>
        /// <param name="looping">True if the role needs a looping clip.</param>
        private static void States(GenericMenu menu, SerializedProperty property,
            AnimatorStateMachine machine, string prefix, int layer, List<AnimatorOverrideController> overrides, bool looping)
        {
            // Pick only states with one clip so the role has a clear loop or end point.
            foreach (ChildAnimatorState child in machine.states)
                if (child.state.motion is AnimationClip clip)
                {
                    for (int index = overrides.Count - 1; index >= 0; index--)
                        clip = overrides[index][clip] ?? clip;
                    if (clip.isLooping != looping)
                        continue;
                    AnimationClip selected = clip;
                    string statePath = prefix + "." + child.state.name;
                    string speedParameter = child.state.speedParameterActive ? child.state.speedParameter : string.Empty;
                    menu.AddItem(new GUIContent(statePath.Replace('.', '/') + " (" + clip.name + ")"),
                        property.FindPropertyRelative("Path").stringValue == statePath,
                        StudioFieldMenu.DelayedEdit(property, field => Select(field, statePath, selected, layer, speedParameter)));
                }
            foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                States(menu, property, child.stateMachine, prefix + "." + child.stateMachine.name, layer, overrides, looping);
        }

        /// <summary>Saves the selected state and clears Match Walk Speed if Walk is removed.</summary>
        /// <param name="property">Role receiving the selection.</param>
        /// <param name="statePath">Full state path, or empty to clear the selection.</param>
        /// <param name="clip">Clip after overrides, or null to clear it.</param>
        /// <param name="layer">Index of its Animator layer.</param>
        /// <param name="speedParameter">Name of the state's speed multiplier, when present.</param>
        private static void Select(SerializedProperty property, string statePath, AnimationClip clip, int layer, string speedParameter = "")
        {
            // Write the path, clip and playback settings together so the menu cannot leave an old link.
            property.FindPropertyRelative("Path").stringValue = statePath;
            property.FindPropertyRelative("Clip").objectReferenceValue = clip;
            property.FindPropertyRelative("Layer").intValue = layer;
            property.FindPropertyRelative("SpeedParameter").stringValue = speedParameter;
            if (clip == null && property.name == "Walk")
            {
                string path = property.propertyPath;
                property.serializedObject.FindProperty(path.Substring(0, path.LastIndexOf('.')) + ".SynchronizeWalk").boolValue = false;
            }
        }

        #endregion
        #endregion
    }
}
