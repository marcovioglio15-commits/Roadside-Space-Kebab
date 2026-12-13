using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using UnityEditor;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Checks whether the player can use a separate button for the dispenser's tool.</summary>
    [InitializeOnLoad]
    internal static class DispenserToolActions
    {
        #region State

        private static List<PlayerMasterPreset> presets;

        #endregion

        #region Methods

        #region Lookup

        /// <summary>Clears the cached player presets when project assets change.</summary>
        static DispenserToolActions()
        {
            EditorApplication.projectChanged += () => presets = null;
        }

        /// <summary>Checks player presets that can equip this tool for a separate Use Tool button.</summary>
        /// <param name="targeting">Action used to target the dispenser.</param>
        /// <param name="tool">Tool selected on the dispenser card.</param>
        /// <returns>True if a preset uses two different buttons from the same input asset.</returns>
        internal static bool HasDistinctAction(InputActionReference targeting, PlayerTool tool)
        {
            if (targeting == null || targeting.action == null)
                return false;
            // Cache preset assets and read their current tool and action fields on demand.
            if (presets == null)
            {
                presets = new List<PlayerMasterPreset>();
                foreach (string guid in AssetDatabase.FindAssets("t:PlayerMasterPreset"))
                    if (AssetDatabase.LoadAssetAtPath<PlayerMasterPreset>(AssetDatabase.GUIDToAssetPath(guid)) is PlayerMasterPreset preset)
                        presets.Add(preset);
            }
            // The player must have this tool and both actions for the separate output to work.
            foreach (PlayerMasterPreset preset in presets)
            {
                if (preset == null || preset.ToolsPreset == null || preset.ToolsPreset.IndexOf(tool) < 0)
                    continue;
                InputActionReference activate = preset.InputPreset != null ? preset.InputPreset.Tools?.Activate : null;
                if (activate != null && activate.asset == targeting.asset && activate.action is { type: InputActionType.Button } action
                    && action.id != targeting.action.id)
                    return true;
            }
            return false;
        }

        #endregion

        #endregion
    }
}
