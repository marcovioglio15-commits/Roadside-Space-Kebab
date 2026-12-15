using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Compares a scene player with its saved presets and queues setup when they differ.</summary>
    internal static class PlayerSceneSynchronization
    {
        #region Methods

        #region Proposal

        /// <summary>Lists the parts of the scene setup that differ from the saved setup.</summary>
        /// <param name="state">Player Studio session with a scene player selected.</param>
        /// <param name="differences">Receives the names of the parts that differ.</param>
        /// <param name="warning">Receives a preset or prefab problem, if found.</param>
        /// <returns>True when the scene differs from its saved presets.</returns>
        internal static bool TryCompare(PlayerStudioState state, out string differences, out string warning)
        {
            // Compare only in Edit Mode with the player's saved master and no pending edits.
            differences = warning = string.Empty;
            PlayerHost host = state.PreviewHost;
            if (EditorApplication.isPlayingOrWillChangePlaymode || state.HasChanges || host == null
                || host.MasterPreset == null || host.MasterPreset != state.Selection.Master)
                return false;
            if (!PlayerCreationUtility.TryValidate(host.MasterPreset, out InputActionAsset actions, out warning)
                || !PlayerPrefabUtility.TryGetPath(host, out string path, out warning))
                return false;

            // Compare the managed component settings and check for prefab changes.
            List<string> changed = new List<string>();
            if (!BodyMatches(host))
                changed.Add("Body");
            if (!InputMatches(host, actions))
                changed.Add("Input");
            if (!MovementMatches(host))
                changed.Add("Locomotion");
            if (!CameraMatches(host))
                changed.Add("Camera");
            if (path.Length == 0 || HasManagedOverrides(host))
                changed.Add("Player prefab");
            if (changed.Count == 0)
                return false;

            differences = string.Join(", ", changed);
            return true;
        }

        /// <summary>Queues the saved setup for the next Apply when the scene differs.</summary>
        /// <param name="state">Player Studio session with the selected scene player.</param>
        /// <param name="owner">Window to record for Undo.</param>
        /// <param name="warning">Receives a preset problem or a reminder to resolve pending edits.</param>
        /// <returns>True when the saved setup has been queued.</returns>
        internal static bool TryStage(PlayerStudioState state, Object owner, out string warning)
        {
            // Confirm the scene still differs before adding a draft change.
            if (!TryCompare(state, out _, out warning))
            {
                if (state.HasChanges)
                    warning = "Apply or discard the current edits before loading the saved presets into the scene.";
                return false;
            }
            Undo.RecordObject(owner, "Prepare Player Settings");
            state.Transform.Open(state.PreviewHost);
            state.CameraScene.Refresh(state.PreviewHost);
            state.CameraScene.RequestSynchronization();
            return true;
        }



        #endregion

        #region Comparison

        /// <summary>Checks the Body binding and the capsule dimensions it sets.</summary>
        /// <param name="host">Selected scene player.</param>
        /// <returns>True when the existing controller represents the saved Body.</returns>
        private static bool BodyMatches(PlayerHost host)
        {
            host.MasterPreset.TryGetBodySettings(out PlayerBodySettings settings, out _);
            CharacterController body = host.BodyController;
            return host.BodyBinding == PlayerBodyBinding.CharacterController && body != null && body.gameObject == host.gameObject
                && Mathf.Approximately(body.radius, settings.Radius) && Mathf.Approximately(body.height, settings.Height)
                && Near(body.center, settings.Center);
        }

        /// <summary>Checks the Player Input asset, initial map and bridge links.</summary>
        /// <param name="host">Selected scene player.</param>
        /// <param name="actions">Validated selected asset, or null for an unassigned Input slot.</param>
        /// <returns>True when Input components match the saved configuration.</returns>
        private static bool InputMatches(PlayerHost host, InputActionAsset actions)
        {
            PlayerInput input = host.GetComponent<PlayerInput>();
            PlayerInputBridge bridge = host.GetComponent<PlayerInputBridge>();
            if (actions == null)
                return (input == null || !input.enabled) && (bridge == null || !bridge.enabled);
            if (input == null || bridge == null || !input.enabled || !bridge.enabled || input.actions != actions
                || input.notificationBehavior != PlayerNotifications.InvokeCSharpEvents
                || !ReferencesMatch(bridge, ("host", host), ("playerInput", input)))
                return false;
            // Accept either the map name or ID when it resolves to Movement's map.
            using SerializedObject preset = new SerializedObject(host.MasterPreset.InputPreset);
            InputActionReference movement = (InputActionReference)preset.FindProperty("movementAction").objectReferenceValue;
            return actions.FindActionMap(input.defaultActionMap, false) == movement.action.actionMap;
        }

        /// <summary>Checks that the motor is enabled and connected when Locomotion is assigned.</summary>
        /// <param name="host">Selected scene player.</param>
        /// <returns>True when the optional motor is connected and enabled as configured.</returns>
        private static bool MovementMatches(PlayerHost host)
        {
            PlayerCharacterControllerMotor motor = host.GetComponent<PlayerCharacterControllerMotor>();
            if (host.MasterPreset.LocomotionPreset == null)
                return motor == null || !motor.enabled;
            return motor != null && motor.enabled && ReferencesMatch(motor, ("host", host), ("input", host.GetComponent<PlayerInputBridge>()));
        }
        /// <summary>Checks lens, pose, activation and the rig's references against the saved Camera preset.</summary>
        /// <param name="host">Selected scene player.</param>
        /// <returns>True when the existing camera already matches the settings.</returns>
        private static bool CameraMatches(PlayerHost host)
        {
            PlayerCameraRig rig = host.GetComponent<PlayerCameraRig>();
            if (host.MasterPreset.CameraPreset == null)
                return rig == null || !rig.enabled && (rig.View == null || !rig.View.enabled);
            if (rig == null || !rig.enabled || rig.View == null || !rig.View.enabled || rig.View.orthographic
                || !ReferencesMatch(rig, ("host", host), ("input", host.GetComponent<PlayerInput>()),
                    ("motor", host.GetComponent<PlayerCharacterControllerMotor>())))
                return false;
            // Calculate the expected initial pose from the focus anchor and preset angles.
            host.MasterPreset.CameraPreset.TryGetSettings(out PlayerCameraSettings settings, out _);
            Vector3 focus = (rig.Target != null ? rig.Target : host.transform).TransformPoint(settings.TargetOffset);
            PlayerCameraRig.CalculatePose(settings, focus, host.transform.eulerAngles.y, settings.InitialAngles,
                out Vector3 position, out Quaternion rotation);
            AudioListener listener = rig.View.GetComponent<AudioListener>();
            return Near(rig.View.transform.position, position) && Quaternion.Angle(rig.View.transform.rotation, rotation) < 0.01f
                && Mathf.Approximately(rig.View.fieldOfView, settings.FieldOfView)
                && Mathf.Approximately(rig.View.nearClipPlane, settings.NearClip)
                && Mathf.Approximately(rig.View.farClipPlane, settings.FarClip) && (listener == null || listener.enabled);
        }

        /// <summary>Checks whether the given component fields link to the expected player objects.</summary>
        /// <param name="component">Scene component to check.</param>
        /// <param name="expected">Serialized field names and expected objects.</param>
        /// <returns>True when every reference matches its expected object.</returns>
        private static bool ReferencesMatch(Component component, params (string Name, Object Value)[] expected)
        {
            using SerializedObject serialized = new SerializedObject(component);
            foreach ((string Name, Object Value) reference in expected)
                if (serialized.FindProperty(reference.Name).objectReferenceValue != reference.Value)
                    return false;
            return true;
        }

        /// <summary>Uses a small positional tolerance to avoid prompts caused only by serialization roundoff.</summary>
        /// <param name="left">Applied scene vector.</param>
        /// <param name="right">Preset-derived vector.</param>
        /// <returns>True when the vectors differ by less than a tenth of a millimetre.</returns>
        private static bool Near(Vector3 left, Vector3 right)
        {
            return (left - right).sqrMagnitude < 0.00000001f;
        }

        /// <summary>Checks for Player Studio overrides or added components still on the instance.</summary>
        /// <param name="host">Player with a source prefab.</param>
        /// <returns>True when at least one Player Studio addition or field override can be saved.</returns>
        private static bool HasManagedOverrides(PlayerHost host)
        {
            foreach (AddedComponent added in PrefabUtility.GetAddedComponents(host.gameObject))
                if (PlayerPrefabProperties.HasOverrides(added.instanceComponent, host))
                    return true;
            foreach (ObjectOverride changed in PrefabUtility.GetObjectOverrides(host.gameObject, false))
                if (changed.instanceObject is Component component && PlayerPrefabProperties.HasOverrides(component, host))
                    return true;
            return false;
        }

        #endregion

        #endregion
    }
}
