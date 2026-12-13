using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Shows Player Studio module tabs and remembers their open state.</summary>
    [Serializable]
    internal sealed class PlayerStudioModuleTabs
    {
        #region Serialized State

        [Header("Tabs")]
        [Tooltip("Saved flags for the open module tabs.")]
        [SerializeField]
        private int openMask = 31;

        [Tooltip("Index of the selected module tab.")]
        [SerializeField]
        private int active;

        [Tooltip("Closed sections to remember when tabs or the window reopen.")]
        [SerializeField]
        private PlayerStudioSections sections = new PlayerStudioSections();

        #endregion

        #region Labels

        private static readonly GUIContent menuLabel = new GUIContent("Modules", "Choose which module tabs to show.");
        private static readonly GUIContent closeLabel = new GUIContent("×", "Close this tab. Its pending edits remain in the session.");
        private static readonly GUIContent[] labels =
        {
            new GUIContent("Body", "Edit collision dimensions."),
            new GUIContent("Locomotion", "Set movement, gravity, jump, crouch and movement sounds."),
            new GUIContent("Input", "Choose the player's Input Actions."),
            new GUIContent("Camera", "Set the view and how it follows the player."),
            new GUIContent("Tools", "Set up tools, arms and switching.")
        };

        #endregion

        #region Methods

        #region Visibility

        /// <summary>Checks whether a module is open and selected.</summary>
        /// <param name="index">Module index in the fixed tab order.</param>
        /// <returns>True when this module is open and currently selected.</returns>
        internal bool IsActive(int index)
        {
            return active == index && IsOpen(index);
        }

        /// <summary>Checks whether a module tab is open.</summary>
        /// <param name="index">Module index in the fixed tab order.</param>
        /// <returns>True when that tab is visible.</returns>
        public bool IsOpen(int index)
        {
            return (openMask & (1 << index)) != 0;
        }

        /// <summary>Opens or closes a module and selects another visible module when necessary.</summary>
        /// <param name="index">Module whose visibility is changing.</param>
        /// <param name="open">Whether the tab should be available.</param>
        public void SetOpen(int index, bool open)
        {
            // Select the opened tab or find the first remaining tab after a close.
            openMask = open ? openMask | (1 << index) : openMask & ~(1 << index);
            if (open)
                active = index;
            else if (active == index)
                for (int candidate = 0; candidate < labels.Length; candidate++)
                    if (IsOpen(candidate))
                    {
                        active = candidate;
                        break;
                    }
        }

        /// <summary>Opens the menu for showing or hiding module tabs.</summary>
        private void ShowMenu()
        {
            GenericMenu menu = new GenericMenu();
            for (int index = 0; index < labels.Length; index++)
            {
                int selected = index;
                menu.AddItem(labels[index], IsOpen(index), () => SetOpen(selected, !IsOpen(selected)));
            }
            menu.ShowAsContext();
        }

        #endregion

        #region Drawing

        /// <summary>Shows the tab bar and fields for the selected module.</summary>
        /// <param name="state">Player Studio session with the module drafts.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <param name="locked">Whether Play suspends module editing.</param>
        /// <returns>True when the visible module changed a draft.</returns>
        public bool Draw(PlayerStudioState state, UnityEngine.Object owner, bool locked)
        {
            // Keep tab navigation available while editing is locked.
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button(menuLabel, EditorStyles.toolbarDropDown, GUILayout.Width(75f)))
                    ShowMenu();
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(openMask == 0))
                    if (GUILayout.Button(closeLabel, EditorStyles.toolbarButton, GUILayout.Width(22f)))
                        SetOpen(active, false);
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                for (int index = 0; index < labels.Length; index++)
                    if (IsOpen(index) && GUILayout.Toggle(active == index, labels[index], EditorStyles.toolbarButton))
                        active = index;

            if (!IsOpen(active))
                return false;

            // Show the preset the visible draft will update on Apply.
            ScriptableObject source = active switch
            {
                0 => state.Body.Source,
                1 => state.Locomotion.Source,
                2 => state.Input.Source,
                3 => state.Camera.Source,
                4 => state.Tools.Source,
                _ => null
            };
            if (source != null)
                EditorGUILayout.LabelField(new GUIContent("Preset", "Asset receiving the edits in this tab."),
                    new GUIContent(source.name, AssetDatabase.GetAssetPath(source)));

            // Draw only the selected module. Other tabs keep their drafts.
            using (new EditorGUI.DisabledScope(locked))
                switch (active)
                {
                    case 0 when state.Body.Source != null:
                        if (!sections.Draw("Body.Shape", "Collision Shape"))
                            return false;
                        using (new StudioFieldLayout.SectionScope(1))
                            return PlayerBodyDraftView.Draw(state.Body, owner);
                    case 1 when state.Locomotion.Source != null || state.Locomotion.HasChanges:
                        return PlayerLocomotionDraftView.Draw(state.Locomotion, owner, sections);
                    case 2 when state.Input.Source != null || state.Input.HasChanges:
                        return DrawModule(state.Input, owner, false, PlayerToolsAuthoring.AllowsSwitching(state));
                    case 4 when state.Tools.Source != null || state.Tools.HasChanges:
                        return PlayerToolsControls.Draw(state, owner);
                    case 3 when state.Camera.Source != null || state.Camera.HasChanges:
                        bool changed = DrawModule(state.Camera, owner, true);
                        if (sections.Draw("Camera.Binding", "Scene Binding"))
                            using (new StudioFieldLayout.SectionScope(1))
                                changed |= state.CameraScene.Draw(owner, PlayerCameraControls.UsesModel(state.Camera.GetEditor()));
                        return changed;
                    default:
                        EditorGUILayout.LabelField("Assign and apply this module's preset to edit it.", EditorStyles.wordWrappedLabel);
                        return false;
                }
        }

        /// <summary>Shows Camera or Input settings and records edits on the window draft.</summary>
        /// <param name="session">Module draft being edited.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <param name="camera">True to draw Camera. False to draw Input.</param>
        /// <param name="switching">Whether Input should show tool switching actions.</param>
        /// <returns>True when a module field changes.</returns>
        private bool DrawModule(PlayerModuleEditSession session, UnityEngine.Object owner, bool camera, bool switching = true)
        {
            // Edit the temporary preset and capture its values after the controls change.
            SerializedObject serialized = session.GetEditor(owner);
            if (serialized == null)
                return false;
            EditorGUI.BeginChangeCheck();
            if (camera)
                PlayerCameraControls.Draw(serialized, sections);
            else
            {
                if (sections.Draw("Input.Movement", "Movement"))
                    using (new StudioFieldLayout.SectionScope(1))
                        PlayerPresetField.DrawAction(serialized, "movementAction");
                if (sections.Draw("Input.Jump", "Jump and Crouch"))
                    using (new StudioFieldLayout.SectionScope(1))
                    {
                        PlayerPresetField.DrawAction(serialized, "jumpAction");
                        PlayerPresetField.DrawAction(serialized, "crouchAction");
                    }
                if (sections.Draw("Input.Tools", "Tool Commands"))
                    using (new StudioFieldLayout.SectionScope(1))
                        PlayerToolsControls.DrawInput(serialized, switching);
                if (sections.Draw("Input.Camera", "Camera"))
                    using (new StudioFieldLayout.SectionScope(1))
                    {
                        PlayerPresetField.DrawAction(serialized, "lookDeltaAction");
                        PlayerPresetField.DrawAction(serialized, "lookRateAction");
                        PlayerPresetField.DrawAction(serialized, "cursorToggleAction");
                    }
            }
            if (!EditorGUI.EndChangeCheck())
                return false;
            Undo.RecordObject(owner, "Edit Player Module");
            session.Capture();
            return true;
        }

        #endregion

        #endregion
    }
}
