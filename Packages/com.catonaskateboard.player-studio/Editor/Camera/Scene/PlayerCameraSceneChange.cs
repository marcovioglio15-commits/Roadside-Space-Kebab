using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Checks scene camera changes before Player Studio applies them with preset edits.</summary>
    internal sealed class PlayerCameraSceneChange
    {
        #region State

        private readonly List<Operation> operations = new List<Operation>();

        #endregion

        #region Types

        /// <summary>Stores one checked camera change for Apply.</summary>
        private readonly struct Operation
        {
            public readonly PlayerHost Host;
            public readonly Camera View;
            public readonly Transform Target;
            public readonly Transform Model;
            public readonly PlayerCameraSettings Settings;
            public readonly bool Enabled;

            #region Methods

            /// <summary>Saves the references and settings to use during Apply.</summary>
            /// <param name="host">Player receiving the setup.</param>
            /// <param name="view">Existing camera or null for a new child.</param>
            /// <param name="target">Optional focus anchor.</param>
            /// <param name="model">Optional child the rig can turn or hide.</param>
            /// <param name="settings">Checked camera settings.</param>
            /// <param name="enabled">Whether the master preset still has a Camera preset.</param>
            public Operation(PlayerHost host, Camera view, Transform target, Transform model, PlayerCameraSettings settings, bool enabled)
            {
                Host = host;
                View = view;
                Target = target;
                Model = model;
                Settings = settings;
                Enabled = enabled;
            }

            #endregion
        }

        #endregion

        #region Methods

        #region Preparation

        /// <summary>Checks the selected scene camera and any other players affected by preset edits.</summary>
        /// <param name="preset">Batch that supplies preset edits and slot choices.</param>
        /// <param name="session">Scene camera draft, if one is open.</param>
        /// <param name="change">Receives the camera changes to apply.</param>
        /// <param name="warning">Receives the first problem found.</param>
        /// <returns>True when every affected camera passes the checks.</returns>
        public static bool TryPrepare(PlayerPresetBatch preset, PlayerCameraSceneSession session,
            out PlayerCameraSceneChange change, out string warning)
        {
            // Check the selected draft first so it takes priority over preset-only changes.
            change = new PlayerCameraSceneChange();
            warning = string.Empty;
            bool sceneDraft = session != null && session.HasChanges;
            if (sceneDraft && (!session.TryValidate(out warning)
                || !change.TryAdd(session.Host, session.View, session.Target, session.Model, preset, out warning)))
                return false;
            // Include inactive scene players. Skip asset objects and preview scenes.
            foreach (PlayerHost host in Object.FindObjectsByType<PlayerHost>(FindObjectsInactive.Include))
            {
                if (host.MasterPreset == null || EditorUtility.IsPersistent(host) || !host.gameObject.scene.IsValid()
                    || EditorSceneManager.IsPreviewScene(host.gameObject.scene) || (sceneDraft && host == session.Host))
                    continue;
                PlayerCameraRig rig = host.GetComponent<PlayerCameraRig>();
                bool affected = preset.Affects(host.MasterPreset, "cameraPreset", host.MasterPreset.CameraPreset);
                if (!affected)
                    continue;
                if (!change.TryAdd(host, rig != null ? rig.View : null, rig != null ? rig.Target : null, rig != null ? rig.Model : null, preset, out warning))
                    return false;
            }
            return true;
        }

        /// <summary>Checks a player's references and queues setup or disablement for Apply.</summary>
        /// <param name="host">Player whose camera will be configured.</param>
        /// <param name="view">Optional existing camera.</param>
        /// <param name="target">Optional focus anchor.</param>
        /// <param name="model">Optional child the rig can turn or hide.</param>
        /// <param name="preset">Batch that supplies the settings and slot to apply.</param>
        /// <param name="warning">Receives the first problem with a reference or setting.</param>
        /// <returns>True when the change was queued or the prefab source was already handled.</returns>
        private bool TryAdd(PlayerHost host, Camera view, Transform target, Transform model, PlayerPresetBatch preset, out string warning)
        {
            // Reject asset cameras and cameras whose movement would also move the player or focus anchor.
            warning = string.Empty;
            if (host == null || host.MasterPreset == null || (view != null && (EditorUtility.IsPersistent(view)
                || host.transform.IsChildOf(view.transform) || (target != null && target.IsChildOf(view.transform))))
                || (target != null && EditorUtility.IsPersistent(target)))
            {
                warning = "Use a loaded camera that does not contain the player or its focus anchor.";
                return false;
            }
            // Queue one camera setup per player prefab source. The selected draft takes priority.
            PlayerHost sourceHost = PrefabUtility.GetCorrespondingObjectFromSource(host);
            foreach (Operation operation in operations)
                if (operation.Host == host || sourceHost != null
                    && PrefabUtility.GetCorrespondingObjectFromSource(operation.Host) == sourceHost)
                    return true;
            // Use the Camera slot that will be active after Apply.
            PlayerCameraPreset source = preset.Slot(host.MasterPreset, "cameraPreset", host.MasterPreset.CameraPreset);
            if (source == null)
            {
                operations.Add(new Operation(host, view, target, model, default, false));
                return true;
            }
            PlayerCameraSettings settings;
            SerializedObject proposed = preset.Find(source);
            if (proposed != null)
                settings = (PlayerCameraSettings)proposed.FindProperty("settings").boxedValue;
            else if (!source.TryGetSettings(out settings, out warning))
                return false;
            if (!settings.TryValidate(out warning))
                return false;
            // A model that can turn or hide must sit below the player and keep the camera outside it.
            if ((settings.ModelFacing != PlayerModelFacing.Authored
                || settings.Mode == PlayerCameraMode.FirstPerson && settings.HideVisualInFirstPerson) && model != null && (model == host.transform || !model.IsChildOf(host.transform)
                || view != null && view.transform.IsChildOf(model)))
            {
                warning = "Choose a player child with the camera outside it.";
                return false;
            }
            operations.Add(new Operation(host, view, target, model, settings, true));
            return true;
        }

        #endregion

        #region Application

        /// <summary>Sets up or disables scene cameras in the same Undo group as the preset edits.</summary>
        public void Apply()
        {
            // Handle removed Camera slots before setting up active rigs.
            foreach (Operation operation in operations)
            {
                PlayerCameraRig existingRig = operation.Host.GetComponent<PlayerCameraRig>();
                if (!operation.Enabled)
                {
                    SetEnabled(existingRig, false);
                    SetEnabled(operation.View, false);
                    if (operation.View != null)
                        SetEnabled(operation.View.GetComponent<AudioListener>(), false);
                    continue;
                }
                // Add a child camera and listener when the scene has no view assigned.
                Camera view = operation.View;
                if (view == null)
                {
                    GameObject cameraObject = new GameObject("Player Camera", typeof(Camera), typeof(AudioListener));
                    SceneManager.MoveGameObjectToScene(cameraObject, operation.Host.gameObject.scene);
                    Undo.RegisterCreatedObjectUndo(cameraObject, "Create Player Camera");
                    Undo.SetTransformParent(cameraObject.transform, operation.Host.transform, "Parent Player Camera");
                    view = cameraObject.GetComponent<Camera>();
                }
                // Wire the rig before applying its lens and pose settings.
                PlayerCameraRig rig = operation.Host.GetComponent<PlayerCameraRig>();
                if (rig == null)
                    rig = Undo.AddComponent<PlayerCameraRig>(operation.Host.gameObject);
                using (SerializedObject serialized = new SerializedObject(rig))
                {
                    serialized.FindProperty("host").objectReferenceValue = operation.Host;
                    serialized.FindProperty("view").objectReferenceValue = view;
                    serialized.FindProperty("target").objectReferenceValue = operation.Target;
                    serialized.FindProperty("input").objectReferenceValue = operation.Host.GetComponent<PlayerInput>();
                    serialized.FindProperty("model").objectReferenceValue = operation.Model;
                    serialized.FindProperty("motor").objectReferenceValue = operation.Host.GetComponent<PlayerCharacterControllerMotor>();
                    serialized.ApplyModifiedProperties();
                }
                Undo.RegisterCompleteObjectUndo(new Object[] { view, view.transform }, "Apply Player Camera");
                SetEnabled(rig, true);
                SetEnabled(view, true);
                SetEnabled(view.GetComponent<AudioListener>(), true);
                rig.ApplyConfiguration(operation.Settings);
                if (PrefabUtility.IsPartOfPrefabInstance(view))
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(view);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(view.transform);
                }
            }
        }

        /// <summary>Toggles the rig, camera or listener and records the change for Undo.</summary>
        /// <param name="component">Camera component to toggle, if present.</param>
        /// <param name="enabled">True to enable the component.</param>
        private static void SetEnabled(Behaviour component, bool enabled)
        {
            // Keep the scene object so assigning a Camera preset later can reuse it.
            if (component == null || component.enabled == enabled)
                return;
            Undo.RecordObject(component, "Change Player Camera Activation");
            component.enabled = enabled;
            if (PrefabUtility.IsPartOfPrefabInstance(component))
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        #endregion

        #endregion
    }
}
