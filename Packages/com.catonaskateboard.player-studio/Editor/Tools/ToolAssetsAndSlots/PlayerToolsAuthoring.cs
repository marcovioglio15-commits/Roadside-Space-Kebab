using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Checks tool input against the player setup and saves new tool presets.</summary>
    internal static class PlayerToolsAuthoring
    {
        #region Methods

        #region Validation

        /// <summary>Checks whether the Tools and Input tabs should use switching settings.</summary>
        /// <param name="state">Player Studio session with the current master and Tools drafts.</param>
        /// <returns>True when the preset allows switching or no Tools preset is assigned.</returns>
        internal static bool AllowsSwitching(PlayerStudioState state)
        {
            // Read the pending slot first. Use the Tools draft only when it edits that preset.
            PlayerToolsPreset tools = state.Selection.MasterSession.HasChanges ? state.Selection.MasterSession.ToolsPreset
                : state.Selection.Master?.ToolsPreset;
            if (tools != null && state.Tools.Source == tools && state.Tools.GetEditor()?.targetObject is PlayerToolsPreset draft)
                tools = draft;
            return tools == null || !tools.SingleTool;
        }

        /// <summary>Checks that tool actions use the Movement map and point to assigned tools.</summary>
        /// <param name="master">Master preset or temporary copy to check.</param>
        /// <param name="warning">Receives the first problem with a tool or action.</param>
        /// <returns>True when the actions fit the player's Tools setup.</returns>
        internal static bool ValidateInput(PlayerMasterPreset master, out string warning)
        {
            // Check the Input preset first. Match it to a Tools preset only when one is assigned.
            PlayerToolInputSettings settings = master.InputPreset.Tools;
            bool switching = master.ToolsPreset == null || !master.ToolsPreset.SingleTool;
            if (!settings.TryValidate(out warning, switching) || master.ToolsPreset == null)
                return warning.Length == 0;
            using SerializedObject data = new SerializedObject(master.InputPreset);
            InputActionReference movement = (InputActionReference)data.FindProperty("movementAction").objectReferenceValue;
            warning = "Use tool actions from the Movement map and choose tools assigned to this master.";
            if (movement == null || movement.action == null)
                return false;
            if (!SameMap(settings.Activate, movement) || !SameMap(settings.Reload, movement))
                return false;
            // Single Tool uses Activate and Reload without checking the switching bindings.
            if (!switching)
            {
                warning = string.Empty;
                return true;
            }
            // Check the shared action or each per-tool action, depending on the input mode.
            if (settings.Mode == PlayerToolInputMode.SharedCycle)
            {
                if (!SameMap(settings.UseTool, movement))
                    return false;
            }
            else
                foreach (PlayerToolInputBinding binding in settings.Bindings)
                    if (master.ToolsPreset.IndexOf(binding.Tool) < 0 || binding.Action.action.actionMap != movement.action.actionMap)
                        return false;
            warning = string.Empty;
            return true;
        }

        /// <summary>Checks whether an optional tool action belongs to the Movement map.</summary>
        /// <param name="reference">Tool action to check, if assigned.</param>
        /// <param name="movement">Movement action that sets the initial map.</param>
        /// <returns>True for an unassigned role or an action from the same asset and map.</returns>
        private static bool SameMap(InputActionReference reference, InputActionReference movement)
        {
            return reference == null || reference.action != null && reference.asset == movement.asset
                && reference.action.actionMap == movement.action.actionMap;
        }

        #endregion

        #region Assets

        /// <summary>Lets you choose where to save a new tool or animation preset.</summary>
        /// <typeparam name="T">Tool or animation preset type.</typeparam>
        /// <param name="name">Suggested asset name.</param>
        /// <returns>The saved asset, or null when cancelled.</returns>
        internal static T Create<T>(string name) where T : ScriptableObject
        {
            string path = EditorUtility.SaveFilePanelInProject("Create " + name, name, "asset", "Choose where to save this preset.");
            if (string.IsNullOrEmpty(path))
                return null;
            // Give the new preset a unique path and record creation for Undo.
            T asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(asset, "Create " + name);
            AssetDatabase.SaveAssetIfDirty(asset);
            return asset;
        }

        #endregion

        #endregion
    }
}
