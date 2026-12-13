using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Connects Excel Exchange to the active Player Studio preset draft.</summary>
    internal static class PlayerExcelContext
    {
        #region Methods
        #region Context

        /// <summary>Finds the preset the draft was opened from.</summary>
        /// <param name="state">Current Player Studio session.</param>
        /// <param name="module">Tab index, or -1 for the master.</param>
        /// <returns>The draft's source preset, if one is open.</returns>
        internal static ScriptableObject Source(PlayerStudioState state, int module)
        {
            return module switch
            {
                -1 => state.Selection.MasterSession.Source,
                0 => state.Body.Source,
                1 => state.Locomotion.Source,
                _ => Module(state, module).Source
            };
        }

        /// <summary>Lets Excel commands read and update the window draft.</summary>
        /// <param name="state">Current Player Studio session.</param>
        /// <param name="owner">Window that holds the draft and its Undo records.</param>
        /// <param name="module">Tab index, or -1 for the master.</param>
        /// <returns>The preset context that reads and writes this draft.</returns>
        internal static StudioPresetContext Create(PlayerStudioState state, PlayerStudioWindow owner, int module)
        {
            // Keep the command tied to this source if the window selection changes.
            ScriptableObject source = Source(state, module);
            return new StudioPresetContext(source, owner, () => Capture(state, owner, module), proposal =>
            {
                // Route the imported values to the same draft used by the tab controls.
                using SerializedObject incoming = new SerializedObject(proposal);
                switch (module)
                {
                    case -1:
                        PlayerMasterPreset master = (PlayerMasterPreset)proposal;
                        state.Selection.MasterSession.SetDraft(master.BodyPreset, master.InputPreset, master.LocomotionPreset, master.CameraPreset, master.ToolsPreset);
                        break;
                    case 0:
                        state.Body.SetDraft(incoming.FindProperty("radius").floatValue, incoming.FindProperty("height").floatValue);
                        break;
                    case 1:
                        state.Locomotion.ReadDraft(incoming);
                        break;
                    default:
                        PlayerModuleEditSession session = Module(state, module);
                        SerializedObject working = session.GetEditor(owner);
                        PlayerPresetDraftCopy.Apply(incoming, (ScriptableObject)working.targetObject);
                        working.Update();
                        session.Capture();
                        break;
                }
                owner.HandleDraftChanged();
            }, () => owner != null && source != null && Source(state, module) == source);
        }

        /// <summary>Copies the draft into a temporary preset for Excel export or comparison.</summary>
        /// <param name="state">Current Player Studio session.</param>
        /// <param name="owner">Window that owns the module editor.</param>
        /// <param name="module">Tab index, or -1 for the master.</param>
        /// <returns>A separate copy of the preset with the pending values.</returns>
        private static Object Capture(PlayerStudioState state, PlayerStudioWindow owner, int module)
        {
            // Write the current draft over the cloned preset values.
            ScriptableObject copy = (ScriptableObject)StudioPresetContext.Clone(Source(state, module));
            using SerializedObject values = new SerializedObject(copy);
            switch (module)
            {
                case -1:
                    state.Selection.MasterSession.WriteDraft(values);
                    break;
                case 0:
                    state.Body.WriteDraft(values);
                    break;
                case 1:
                    state.Locomotion.WriteDraft(values);
                    break;
                default:
                    PlayerPresetDraftCopy.Apply(Module(state, module).GetEditor(owner), copy);
                    return copy;
            }
            values.ApplyModifiedPropertiesWithoutUndo();
            return copy;
        }

        /// <summary>Gets the serialized draft session for Input, Camera or Tools.</summary>
        /// <param name="state">Current Player Studio session.</param>
        /// <param name="module">Input, Camera or Tools tab index.</param>
        /// <returns>The selected module session.</returns>
        private static PlayerModuleEditSession Module(PlayerStudioState state, int module)
        {
            return module switch { 2 => state.Input, 3 => state.Camera, _ => state.Tools };
        }

        #endregion
        #endregion
    }
}
