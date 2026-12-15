using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Collects preset drafts and checks the resulting configuration before Apply.</summary>
    internal sealed class PlayerPresetBatch : IDisposable
    {
        #region State

        private readonly List<SerializedObject> items = new List<SerializedObject>();

        #endregion

        #region Properties

        /// <summary>Changes to write to the preset assets during Apply.</summary>
        internal IReadOnlyList<SerializedObject> Items => items;

        #endregion

        #region Methods

        #region Collection

        /// <summary>Adds a preset's pending write to the batch when there is one.</summary>
        /// <param name="preset">Properties to apply, or null for a clean draft.</param>
        private void Add(SerializedObject preset)
        {
            if (preset != null)
                items.Add(preset);
        }

        /// <summary>Checks and stages changes from every edited module tab.</summary>
        /// <param name="state">Player Studio session with the current drafts.</param>
        /// <param name="warning">Receives the first reason Apply must stop.</param>
        /// <returns>True when each draft can be staged for the same Apply.</returns>
        internal bool TryPrepare(PlayerStudioState state, out string warning)
        {
            // Stage each draft against the saved preset it was opened from.
            warning = string.Empty;
            if (state.Selection.MasterSession.HasChanges)
            {
                if (!state.Selection.MasterSession.TryPrepareApply(out SerializedObject master, out warning))
                    return false;
                Add(master);
            }
            if (state.Body.HasChanges)
            {
                if (!state.Selection.TryValidateTarget(state.Body, out warning)
                    || !state.Body.TryPrepareApply(out SerializedObject body, out warning))
                    return false;
                Add(body);
            }
            if (state.Locomotion.HasChanges)
            {
                if (!state.Locomotion.TryPrepareApply(state.Selection.Master, out SerializedObject locomotion, out warning))
                    return false;
                Add(locomotion);
            }
            if (!state.Input.TryPrepare(state.Selection.Master != null ? state.Selection.Master.InputPreset : null,
                    out SerializedObject input, out warning, PlayerToolsAuthoring.AllowsSwitching(state)))
                return false;
            Add(input);
            if (!state.Camera.TryPrepare(state.Selection.Master != null ? state.Selection.Master.CameraPreset : null,
                    out SerializedObject camera, out warning))
                return false;
            Add(camera);
            if (!state.Tools.TryPrepare(state.Selection.Master != null ? state.Selection.Master.ToolsPreset : null,
                    out SerializedObject tools, out warning))
                return false;
            Add(tools);
            return true;
        }

        /// <summary>Disposes the pending property views when Apply finishes or stops.</summary>
        public void Dispose()
        {
            foreach (SerializedObject item in items)
                item.Dispose();
            items.Clear();
        }

        #endregion

        #region Resolution

        /// <summary>Finds the staged edits for a saved preset.</summary>
        /// <param name="asset">Preset to look for.</param>
        /// <returns>Its pending properties, or null when it has none.</returns>
        internal SerializedObject Find(UnityEngine.Object asset)
        {
            foreach (SerializedObject item in items)
                if (item.targetObject == asset)
                    return item;
            return null;
        }

        /// <summary>Reads the preset that will occupy a master slot after Apply.</summary>
        /// <typeparam name="T">Preset type expected by the slot.</typeparam>
        /// <param name="master">Master whose slot may change.</param>
        /// <param name="slot">Serialized slot name.</param>
        /// <param name="applied">Currently assigned module.</param>
        /// <returns>The resulting preset, or null when the slot is empty.</returns>
        internal T Slot<T>(PlayerMasterPreset master, string slot, T applied) where T : ScriptableObject
        {
            // A draft can explicitly clear the slot. Use the saved value only when there is no master draft.
            SerializedObject candidate = Find(master);
            return candidate != null ? candidate.FindProperty(slot).objectReferenceValue as T : applied;
        }

        /// <summary>Checks whether Apply changes a slot or the preset it will use.</summary>
        /// <typeparam name="T">Preset type stored in this slot.</typeparam>
        /// <param name="master">Master whose slot may change.</param>
        /// <param name="slot">Serialized slot name.</param>
        /// <param name="applied">Currently assigned module.</param>
        /// <returns>True when the slot changes or its resulting preset has edits.</returns>
        internal bool Affects<T>(PlayerMasterPreset master, string slot, T applied) where T : ScriptableObject
        {
            T proposed = Slot(master, slot, applied);
            return proposed != applied || proposed != null && Find(proposed) != null;
        }

        /// <summary>Checks the master's resulting configuration using copies of the edited presets.</summary>
        /// <param name="master">Saved master to check.</param>
        /// <param name="warning">Receives the first incompatible setting or reference.</param>
        /// <returns>True when the resulting modules can be set up together.</returns>
        internal bool TryValidate(PlayerMasterPreset master, out string warning)
        {
            // Apply the master edits to a copy, then replace edited slots with temporary preset copies.
            PlayerMasterPreset candidate = UnityEngine.Object.Instantiate(master);
            List<ScriptableObject> copies = new List<ScriptableObject>();
            try
            {
                PlayerPresetDraftCopy.Apply(Find(master), candidate);
                using SerializedObject slots = new SerializedObject(candidate);
                foreach (string slot in new[] { "bodyPreset", "inputPreset", "locomotionPreset", "cameraPreset", "toolsPreset" })
                {
                    SerializedProperty property = slots.FindProperty(slot);
                    if (!(property.objectReferenceValue is ScriptableObject source) || Find(source) == null)
                        continue;
                    ScriptableObject copy = UnityEngine.Object.Instantiate(source);
                    copies.Add(copy);
                    PlayerPresetDraftCopy.Apply(Find(source), copy);
                    property.objectReferenceValue = copy;
                }
                slots.ApplyModifiedPropertiesWithoutUndo();
                return PlayerCreationUtility.TryValidate(candidate, out _, out warning, false);
            }
            finally
            {
                // Remove the temporary presets even when the check fails.
                foreach (ScriptableObject copy in copies)
                    UnityEngine.Object.DestroyImmediate(copy);
                UnityEngine.Object.DestroyImmediate(candidate);
            }
        }

        #endregion

        #endregion
    }
}
