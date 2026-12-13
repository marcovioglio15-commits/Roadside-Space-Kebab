using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using CatOnASkateboard.StudioColors.Editor;
using System;
using CatOnASkateboard.StudioInput.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shares the controls for tool slots, arms, additional weapons and input.</summary>
    internal static class PlayerToolsControls
    {
        #region Methods

        #region Module

        /// <summary>Shows Tools settings in Player Studio and stores edits in the draft.</summary>
        /// <param name="state">Player Studio session with the Tools draft.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <returns>True when a Tools setting changes.</returns>
        internal static bool Draw(PlayerStudioState state, UnityEngine.Object owner)
        {
            SerializedObject data = state.Tools.GetEditor(owner);
            if (data == null)
                return false;
            EditorGUI.BeginChangeCheck();
            DrawSettings(data, state.PreviewHost != null ? state.PreviewHost.transform : null, owner, state.Tools.Capture);
            bool changed = EditorGUI.EndChangeCheck();
            if (changed)
            {
                Undo.RecordObject(owner, "Edit Player Tools");
                state.Tools.Capture();
            }
            return changed;
        }

        /// <summary>Shows the Tools fields used by the current layout and arm settings.</summary>
        /// <param name="data">Tools preset or draft being edited.</param>
        /// <param name="player">Scene or prefab hierarchy to use for picking targets.</param>
        /// <param name="owner">Window to record for Undo, when editing a draft.</param>
        /// <param name="capture">Optional callback that stores hierarchy choices in the draft.</param>
        internal static void DrawSettings(SerializedObject data, Transform player, UnityEngine.Object owner = null, Action capture = null)
        {
            // Resolve the Tools root before drawing the arm and tool target pickers.
            PlayerHierarchyMenu.DrawPath(data.FindProperty("RootPath"), player,
                new GUIContent("Hierarchy Root", data.FindProperty("RootPath").tooltip), true, owner, capture);
            Transform root = PlayerHierarchy.Resolve(player, data.FindProperty("RootPath").stringValue);
            DrawArm(data.FindProperty("Arm"), root, player, owner, capture);
            DrawAdditional(data, player, owner, capture);
            StudioGUI.PropertyField(data.FindProperty("SingleTool"));
            bool single = data.FindProperty("SingleTool").boolValue;
            if (!single)
                StudioGUI.PropertyField(data.FindProperty("InitialTool"));
            bool cyclic = data.FindProperty("Layout").enumValueIndex == (int)PlayerToolLayout.Cyclic;
            bool moving = false;
            SerializedProperty entries = data.FindProperty("Tools");
            // Single Tool allows one entry and skips visual slot settings.
            if (!single || entries.arraySize == 0)
                StudioArrayGUI.Add(entries, "Add Tool", () => new PlayerToolEntry());
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                moving |= !single && entry.FindPropertyRelative("MoveVisual").boolValue;
                PlayerTool tool = entry.FindPropertyRelative("Tool").objectReferenceValue as PlayerTool;
                if (StudioArrayGUI.Header(entries, index, new GUIContent(tool != null ? tool.DisplayName : "Tool " + (index + 1), "Choose the tool and the child it moves when switching.")))
                    break;
                if (!entry.isExpanded)
                    continue;
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                StudioGUI.PropertyField(entry.FindPropertyRelative("Tool"));
                if (tool == null && StudioButton.Draw(new GUIContent("Create Tool", "Save a new tool preset for this entry.")))
                    entry.FindPropertyRelative("Tool").objectReferenceValue = PlayerToolsAuthoring.Create<PlayerTool>("Player Tool");
                if (tool != null && StudioButton.Draw(new GUIContent("Edit Tool", "Open the draft for this tool.")))
                    PlayerToolEditor.Open(tool, root, !single);
                if (single)
                    continue;
                StudioGUI.PropertyField(entry.FindPropertyRelative("MoveVisual"), new GUIContent("Use Slots", entry.FindPropertyRelative("MoveVisual").tooltip));
                if (!entry.FindPropertyRelative("MoveVisual").boolValue)
                    continue;
                PlayerHierarchyMenu.DrawPath(entry.FindPropertyRelative("Path"), root,
                    new GUIContent("Target", entry.FindPropertyRelative("Path").tooltip), root != player, owner, capture);
                PlayerToolFields.Pose(entry.FindPropertyRelative("PassivePose"), "Parked Pose");
                Transform target = PlayerHierarchy.Resolve(root, entry.FindPropertyRelative("Path").stringValue);
                using (new EditorGUI.DisabledScope(target == null || target == player))
                    if (StudioButton.Draw(new GUIContent("Read Parked Pose", "Copy the target's current local pose into Parked Pose.")))
                        entry.FindPropertyRelative("PassivePose").boxedValue = PlayerToolPose.Read(target);
            }
            if (!moving)
                return;
            // Show layout and motion settings when a tool moves between poses.
            StudioGUI.PropertyField(data.FindProperty("Layout"));
            StudioGUI.PropertyField(data.FindProperty("SwitchDuration"));
            cyclic = data.FindProperty("Layout").enumValueIndex == (int)PlayerToolLayout.Cyclic;
            if (cyclic)
            {
                SerializedProperty slots = data.FindProperty("Slots");
                StudioArrayGUI.Add(slots, "Add Slot", () => PlayerToolPose.Identity);
                for (int index = 0; index < slots.arraySize; index++)
                {
                    if (StudioArrayGUI.Header(slots, index, new GUIContent(index == 0 ? "Slot 0 (Active)" : "Slot " + index, "Pose relative to the tool targets' shared parent.")))
                        break;
                    if (slots.GetArrayElementAtIndex(index).isExpanded)
                        PlayerToolFields.Pose(slots.GetArrayElementAtIndex(index));
                }
            }
            else
                PlayerToolFields.Pose(data.FindProperty("ActivePose"));
            if (!cyclic)
            {
                StudioGUI.PropertyField(data.FindProperty("SlotRotation"));
                return;
            }
            StudioGUI.PropertyField(data.FindProperty("SlotMotion"));
            if (data.FindProperty("SlotMotion").enumValueIndex == (int)PlayerToolSlotMotion.AroundPivot)
            {
                PlayerToolFields.Vector(data.FindProperty("Pivot"), -10f, 10f);
                PlayerToolFields.Vector(data.FindProperty("Axis"), -1f, 1f);
                StudioGUI.PropertyField(data.FindProperty("Clockwise"));
            }
            else
                StudioGUI.PropertyField(data.FindProperty("SlotRotation"));
        }

        #endregion

        #region Arm

        /// <summary>Shows the enabled arm's target, rotation and idle controls.</summary>
        /// <param name="settings">Serialized arm settings.</param>
        /// <param name="root">Tools hierarchy root.</param>
        /// <param name="player">Player root, which cannot be the arm target.</param>
        /// <param name="owner">Window to record for Undo, when editing a draft.</param>
        /// <param name="capture">Optional callback that stores hierarchy choices in the draft.</param>
        private static void DrawArm(SerializedProperty settings, Transform root, Transform player, UnityEngine.Object owner, Action capture)
        {
            StudioGUI.PropertyField(settings.FindPropertyRelative("Enabled"), new GUIContent("Player Arm", settings.FindPropertyRelative("Enabled").tooltip));
            if (!settings.FindPropertyRelative("Enabled").boolValue)
                return;
            PlayerHierarchyMenu.DrawPath(settings.FindPropertyRelative("Path"), root,
                new GUIContent("Arm Target", settings.FindPropertyRelative("Path").tooltip), root != player, owner, capture);
            StudioGUI.PropertyField(settings.FindPropertyRelative("SmoothRotation"));
            if (settings.FindPropertyRelative("SmoothRotation").boolValue)
                StudioFields.Draw(settings, "RotationResponse", "MaximumRotationLag");
            StudioGUI.PropertyField(settings.FindPropertyRelative("IdleEnabled"));
            if (!settings.FindPropertyRelative("IdleEnabled").boolValue)
                return;
            PlayerToolFields.Animation(settings.FindPropertyRelative("Idle"), PlayerHierarchy.Resolve(root, settings.FindPropertyRelative("Path").stringValue));
            if (settings.FindPropertyRelative("Idle").objectReferenceValue != null)
                return;
            // Offer a starter loop until an idle clip is assigned.
            using StudioButton.RowScope row = new StudioButton.RowScope();
            if (StudioButton.Draw(new GUIContent("Create Vertical Idle", "Save a clip that moves the arm up and down.")))
                settings.FindPropertyRelative("Idle").objectReferenceValue = PlayerToolAnimationAuthoring.CreateIdle(false);
            if (StudioButton.Draw(new GUIContent("Create Horizontal Idle", "Save a clip that moves the arm side to side.")))
                settings.FindPropertyRelative("Idle").objectReferenceValue = PlayerToolAnimationAuthoring.CreateIdle(true);
        }

        #endregion

        #region Additional Weapons

        /// <summary>Shows the arm, aiming and input settings for carried weapons.</summary>
        /// <param name="data">Tools preset or draft being edited.</param>
        /// <param name="player">Player hierarchy to use for picking arm targets.</param>
        /// <param name="owner">Window to record for Undo, when editing a draft.</param>
        /// <param name="capture">Optional callback that stores hierarchy choices in the draft.</param>
        private static void DrawAdditional(SerializedObject data, Transform player, UnityEngine.Object owner, Action capture)
        {
            // Leave the optional carried weapon list folded until it is opened.
            SerializedProperty entries = data.FindProperty("AdditionalTools");
            if (!PlayerToolFields.Foldout(entries, "Additional Weapons"))
                return;
            using StudioFieldLayout.SectionScope list = new StudioFieldLayout.SectionScope(1);
            StudioArrayGUI.Add(entries, "Add Additional Weapon", () => new PlayerAdditionalTool());
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                SerializedProperty identity = entry.FindPropertyRelative("Tool");
                PlayerTool tool = identity.objectReferenceValue as PlayerTool;
                if (StudioArrayGUI.Header(entries, index, new GUIContent(tool != null ? tool.DisplayName : "Additional Weapon " + (index + 1), entries.tooltip)))
                    break;
                if (!entry.isExpanded)
                    continue;
                using StudioFieldLayout.SectionScope indent = new StudioFieldLayout.SectionScope(1);
                StudioGUI.PropertyField(identity);
                if (tool == null && StudioButton.Draw(new GUIContent("Create Tool", "Save a preset for this carried weapon.")))
                    identity.objectReferenceValue = PlayerToolsAuthoring.Create<PlayerTool>("Additional Weapon");
                SerializedProperty path = entry.FindPropertyRelative("ArmPath");
                PlayerHierarchyMenu.DrawPath(path, player, new GUIContent("Arm Target", path.tooltip), false, owner, capture);
                PlayerToolFields.Vector(entry.FindPropertyRelative("Position"), -5f, 5f);
                PlayerToolFields.Vector(entry.FindPropertyRelative("Rotation"), -360f, 360f);
                StudioInputActionMenu.Draw(data, entry.FindPropertyRelative("Fire").propertyPath, "PlayerStudio.AdditionalFire", IsButton);
                StudioGUI.PropertyField(entry.FindPropertyRelative("AutoAim"));
                if (entry.FindPropertyRelative("AutoAim").boolValue)
                    StudioGUI.PropertyField(entry.FindPropertyRelative("AimDistance"));
                PlayerAdditionalWeaponControls.Draw(data, entry);
                if (tool != null && StudioButton.Draw(new GUIContent("Edit Tool", "Edit this carried weapon's use animation and impact interactions.")))
                    PlayerToolEditor.Open(tool, PlayerHierarchy.Resolve(player, path.stringValue), false, carried: true);
            }
        }

        #endregion

        #region Input

        /// <summary>Shows Activate and Reload, plus either a shared switch action or one action per tool.</summary>
        /// <param name="data">Input preset or draft being edited.</param>
        /// <param name="switching">Whether the player can switch tools.</param>
        internal static void DrawInput(SerializedObject data, bool switching = true)
        {
            // Activate and Reload also apply to Single Tool.
            SerializedProperty settings = data.FindProperty("tools");
            StudioInputActionMenu.Draw(data, "tools.Activate", "PlayerStudio.ToolButton", IsButton);
            StudioInputActionMenu.Draw(data, "tools.Reload", "PlayerStudio.ToolButton", IsButton);
            if (!switching)
                return;
            SerializedProperty mode = settings.FindPropertyRelative("Mode");
            mode.enumValueIndex = (int)(PlayerToolInputMode)StudioGUI.EnumPopup(StudioFieldMenu.Value(mode, new GUIContent("Tool Input Mode", mode.tooltip)),
                (PlayerToolInputMode)mode.enumValueIndex);
            if (settings.FindPropertyRelative("Mode").enumValueIndex == (int)PlayerToolInputMode.SharedCycle)
                StudioInputActionMenu.Draw(data, "tools.UseTool", "PlayerStudio.UseTool", IsButton);
            else
            {
                SerializedProperty bindings = settings.FindPropertyRelative("Bindings");
                StudioArrayGUI.Add(bindings, "Add Tool Action", () => new PlayerToolInputBinding());
                for (int index = 0; index < bindings.arraySize; index++)
                {
                    if (StudioArrayGUI.Header(bindings, index, new GUIContent("Tool Action " + (index + 1), bindings.tooltip)))
                        break;
                    SerializedProperty binding = bindings.GetArrayElementAtIndex(index);
                    if (!binding.isExpanded)
                        continue;
                    StudioGUI.PropertyField(binding.FindPropertyRelative("Tool"));
                    StudioInputActionMenu.Draw(data, binding.FindPropertyRelative("Action").propertyPath, "PlayerStudio.UseTool", IsButton);
                }
            }
        }

        /// <summary>Limits tool action menus to Button actions.</summary>
        /// <param name="action">Input action to check.</param>
        /// <returns>True for a Button action.</returns>
        private static bool IsButton(InputAction action)
        {
            return action.type == InputActionType.Button;
        }

        #endregion

        #endregion
    }
}
