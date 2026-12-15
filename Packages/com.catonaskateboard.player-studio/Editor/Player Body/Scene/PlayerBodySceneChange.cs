using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Checks and updates the scene Character Controllers that use an edited Body.</summary>
    internal sealed class PlayerBodySceneChange
    {
        #region State

        private readonly List<(PlayerHost Host, PlayerBodySettings Settings)> operations = new List<(PlayerHost, PlayerBodySettings)>();

        #endregion

        #region Methods

        #region Preparation

        /// <summary>Checks the Body settings against every affected controller before Apply.</summary>
        /// <param name="serialized">Pending Body edits and master slot choices.</param>
        /// <param name="transformSession">Pose session used to check the Body at its proposed transform.</param>
        /// <param name="change">Receives the controller changes, which can be empty.</param>
        /// <param name="warning">Receives the first problem with a Body or scene player.</param>
        /// <returns>True when every matching controller can use the Body.</returns>
        public static bool TryPrepare(PlayerPresetBatch serialized, PlayerTransformEditSession transformSession,
            out PlayerBodySceneChange change, out string warning)
        {
            // Read pending values first, while the saved preset still has its original settings.
            change = new PlayerBodySceneChange();
            warning = string.Empty;
            foreach (PlayerHost host in UnityEngine.Object.FindObjectsByType<PlayerHost>(FindObjectsInactive.Include))
            {
                // A Body edit reaches every master using it. A slot change reaches its own master.
                if (!IsAffected(host, serialized))
                    continue;
                if (!TryReadCandidate(serialized, host.MasterPreset, out PlayerBodySettings settings, out warning)
                    || !transformSession.TryValidateBody(host, settings, out warning))
                {
                    warning = host.gameObject.scene.name + " / " + host.name + ": " + warning;
                    change = null;
                    return false;
                }

                change.operations.Add((host, settings));
            }

            return true;
        }

        /// <summary>Reads the dimensions from the Body slot and values that Apply will save.</summary>
        /// <param name="batch">Pending preset edits.</param>
        /// <param name="master">Master whose resulting Body is needed.</param>
        /// <param name="settings">Receives the checked capsule dimensions.</param>
        /// <param name="warning">Receives a missing or invalid body warning.</param>
        /// <returns>True when the resulting Body has usable dimensions.</returns>
        internal static bool TryReadCandidate(PlayerPresetBatch batch, PlayerMasterPreset master,
            out PlayerBodySettings settings, out string warning)
        {
            // Resolve the slot first. Apply may change both the slot and the Body it points to.
            PlayerBodyPreset body = batch.Slot(master, "bodyPreset", master.BodyPreset);
            settings = default;
            warning = "Assign a Body preset before applying this master.";
            if (body == null)
                return false;
            SerializedObject candidate = batch.Find(body);
            return candidate != null ? TryReadCandidate(candidate, out settings, out warning)
                : body.TryGetSettings(out settings, out warning);
        }

        /// <summary>Reads the capsule from pending Body fields or a master slot.</summary>
        /// <param name="serialized">Body or master properties staged for Apply.</param>
        /// <param name="settings">Receives the checked capsule dimensions.</param>
        /// <param name="warning">Receives the reason the Body is missing or invalid.</param>
        /// <returns>True when the selected preset supplies a usable capsule.</returns>
        internal static bool TryReadCandidate(SerializedObject serialized, out PlayerBodySettings settings, out string warning)
        {
            // Read draft dimensions from a Body, or follow the selected slot on a master.
            settings = default;
            switch (serialized.targetObject)
            {
                case PlayerBodyPreset:
                    return PlayerBodySettings.TryCreate(serialized.FindProperty("radius").floatValue,
                        serialized.FindProperty("height").floatValue, out settings, out warning);
                case PlayerMasterPreset:
                    if (serialized.FindProperty("bodyPreset").objectReferenceValue is PlayerBodyPreset body)
                        return body.TryGetSettings(out settings, out warning);

                    warning = "Assign a saved Body before applying this master.";
                    return false;
                default:
                    warning = "Choose a Body or Master preset before applying the settings to the scene.";
                    return false;
            }
        }

        /// <summary>Checks whether a scene or Prefab Mode controller uses the edited Body or slot.</summary>
        /// <param name="host">Player to check, which may be inactive.</param>
        /// <param name="asset">Pending Body or master edits.</param>
        /// <returns>True when the player's Character Controller needs to be updated.</returns>
        private static bool IsAffected(PlayerHost host, PlayerPresetBatch asset)
        {
            // Skip asset objects and preview scenes outside the open prefab.
            if (EditorUtility.IsPersistent(host) || !host.gameObject.scene.IsValid() || !host.gameObject.scene.isLoaded
                || host.BodyBinding != PlayerBodyBinding.CharacterController || host.MasterPreset == null)
                return false;

            if (EditorSceneManager.IsPreviewScene(host.gameObject.scene)
                && (PrefabStageUtility.GetCurrentPrefabStage() == null
                    || PrefabStageUtility.GetCurrentPrefabStage().scene != host.gameObject.scene))
                return false;

            return asset.Affects(host.MasterPreset, "bodyPreset", host.MasterPreset.BodyPreset);
        }

        #endregion

        #region Application

        /// <summary>Writes the checked capsule dimensions to the scene controllers after preset Apply.</summary>
        public void Apply()
        {
            // Record each controller so the caller can roll back all changes if a later write fails.
            foreach ((PlayerHost Host, PlayerBodySettings Settings) operation in operations)
            {
                PlayerHost host = operation.Host;
                Undo.RegisterCompleteObjectUndo(host.BodyController, "Apply Player Body");
                if (!PlayerCharacterControllerBody.TryConfigure(host.BodyController, host.transform, operation.Settings, out string warning))
                    throw new InvalidOperationException(warning);

                // Record prefab overrides after changing native controller fields.
                if (PrefabUtility.IsPartOfPrefabInstance(host.BodyController))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(host.BodyController);
            }

            SceneView.RepaintAll();
        }

        #endregion

        #endregion
    }
}
