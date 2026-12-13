using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Checks player presets and builds the player hierarchy in the Editor.</summary>
    internal static class PlayerCreationUtility
    {
        #region Methods

        #region Validation

        /// <summary>Checks the Body, optional modules and their input actions before setup.</summary>
        /// <param name="master">Master preset to check.</param>
        /// <param name="actions">Receives the action asset to assign to Player Input, if any.</param>
        /// <param name="warning">Receives the first setting or reference to fix.</param>
        /// <param name="requirePersistent">Require a saved master. Pass false when checking a temporary Apply copy.</param>
        /// <returns>True when the selected modules can be set up together.</returns>
        public static bool TryValidate(PlayerMasterPreset master, out InputActionAsset actions, out string warning, bool requirePersistent = true)
        {
            // Start with the required Body, then check each assigned preset.
            actions = null;
            warning = "Assign a saved master with a valid Body.";
            if (master == null || requirePersistent && !EditorUtility.IsPersistent(master) || !master.TryGetBodySettings(out PlayerBodySettings bodySettings, out warning))
                return false;
            if (master.LocomotionPreset != null && !master.LocomotionPreset.TryGetSettings(out _, out warning)
                || master.CameraPreset != null && !master.CameraPreset.TryGetSettings(out _, out warning))
                return false;
            if (master.ToolsPreset != null && !master.ToolsPreset.TryValidate(out warning))
                return false;
            // Player Input starts one map, so its movement and optional action roles must share that map.
            if (master.InputPreset != null)
            {
                using SerializedObject input = new SerializedObject(master.InputPreset);
                if (!master.InputPreset.TryGetMovementId(out _, out warning)
                    || !master.InputPreset.TryGetJumpId(out _, out warning)
                    || !master.InputPreset.TryGetCrouchId(out _, out warning)
                    || !master.InputPreset.TryGetLookIds(out _, out _, out _, out warning)
                    || !PlayerToolsAuthoring.ValidateInput(master, out warning))
                    return false;
                InputActionReference movement = (InputActionReference)input.FindProperty("movementAction").objectReferenceValue;
                actions = movement.asset;
                foreach (string role in new[] { "jumpAction", "crouchAction", "lookDeltaAction", "lookRateAction", "cursorToggleAction" })
                {
                    InputActionReference reference = (InputActionReference)input.FindProperty(role).objectReferenceValue;
                    if (reference != null && (reference.asset != actions || reference.action.actionMap != movement.action.actionMap))
                    {
                        warning = "Choose input actions from the same map as Movement.";
                        return false;
                    }
                }
            }
            // Check settings that depend on another preset.
            if (master.LocomotionPreset != null && actions == null)
                warning = "Locomotion requires an Input preset with an assigned movement action.";
            else if (master.LocomotionPreset != null && master.LocomotionPreset.TryGetSettings(out PlayerLocomotionSettings locomotion, out _)
                && locomotion.Jump.Enabled && (!master.InputPreset.TryGetJumpId(out Guid jump, out _) || jump == Guid.Empty))
                warning = "Enabled jumping requires an assigned Jump action.";
            else if (master.LocomotionPreset != null && master.LocomotionPreset.Crouch.Enabled
                && (!master.InputPreset.TryGetCrouchId(out Guid crouch, out _) || crouch == Guid.Empty))
                warning = "Enabled crouching requires an assigned Crouch action.";
            else if (master.LocomotionPreset != null && master.LocomotionPreset.Crouch.Enabled
                && bodySettings.Height * master.LocomotionPreset.Crouch.HeightRatio < bodySettings.Radius * 2f)
                warning = "Crouched height must be at least twice the Body radius. Increase Crouch Height Ratio or reduce the radius.";
            else if (master.CameraPreset != null && master.CameraPreset.TryGetSettings(out PlayerCameraSettings camera, out _)
                && camera.Mode != PlayerCameraMode.Fixed && camera.LookEnabled
                && (master.InputPreset == null || !master.InputPreset.TryGetLookIds(out Guid delta, out Guid rate, out _, out _)
                    || delta == Guid.Empty && rate == Guid.Empty))
                warning = "Camera look requires at least one assigned Look action.";
            else
                warning = string.Empty;
            return warning.Length == 0;
        }

        #endregion

        #region Construction

        /// <summary>Builds a player in the chosen scene from a saved master preset.</summary>
        /// <param name="master">Saved master preset to use.</param>
        /// <param name="scene">Scene that will contain the player. It can be a prefab preview scene.</param>
        /// <param name="name">Name of the player root.</param>
        /// <returns>The configured player root, ready for the caller to save or record for Undo.</returns>
        public static GameObject Create(PlayerMasterPreset master, Scene scene, string name)
        {
            // Check the presets before allocating the root.
            if (!TryValidate(master, out InputActionAsset actions, out string warning))
                throw new InvalidOperationException(warning);
            GameObject root = new GameObject(name, typeof(CharacterController), typeof(PlayerHost));
            SceneManager.MoveGameObjectToScene(root, scene);
            root.SetActive(false);
            try
            {
                PlayerHost host = root.GetComponent<PlayerHost>();
                CharacterController controller = root.GetComponent<CharacterController>();
                // Allow small moves so ground contact updates even on short frames.
                controller.minMoveDistance = 0f;
                SetReferences(host, ("masterPreset", master), ("bodyController", controller));
                using (SerializedObject serialized = new SerializedObject(host))
                {
                    serialized.FindProperty("bodyBinding").intValue = (int)PlayerBodyBinding.CharacterController;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                master.TryGetBodySettings(out PlayerBodySettings body, out _);
                if (!PlayerCharacterControllerBody.TryConfigure(controller, root.transform, body, out warning))
                    throw new InvalidOperationException(warning);
                // Add input and movement only for the modules assigned in the master.
                PlayerInput input = null;
                PlayerCharacterControllerMotor motor = null;
                if (actions != null)
                {
                    input = root.AddComponent<PlayerInput>();
                    input.actions = actions;
                    input.notificationBehavior = PlayerNotifications.InvokeCSharpEvents;
                    using SerializedObject preset = new SerializedObject(master.InputPreset);
                    InputActionReference movement = (InputActionReference)preset.FindProperty("movementAction").objectReferenceValue;
                    input.defaultActionMap = movement.action.actionMap.id.ToString();
                    PlayerInputBridge bridge = root.AddComponent<PlayerInputBridge>();
                    SetReferences(bridge, ("host", host), ("playerInput", input));
                    if (master.LocomotionPreset != null)
                    {
                        motor = root.AddComponent<PlayerCharacterControllerMotor>();
                        SetReferences(motor, ("host", host), ("input", bridge));
                    }
                }
                if (master.ToolsPreset != null)
                    root.AddComponent<PlayerTools>();
                // Add the camera and listener as a child of the player.
                if (master.CameraPreset != null)
                {
                    GameObject cameraObject = new GameObject("Player Camera", typeof(Camera), typeof(AudioListener));
                    cameraObject.transform.SetParent(root.transform, false);
                    Camera view = cameraObject.GetComponent<Camera>();
                    PlayerCameraRig rig = root.AddComponent<PlayerCameraRig>();
                    SetReferences(rig, ("host", host), ("view", view), ("input", input), ("motor", motor));
                    master.CameraPreset.TryGetSettings(out PlayerCameraSettings camera, out _);
                    rig.ApplyConfiguration(camera);
                }
                root.SetActive(true);
                return root;
            }
            catch
            {
                // Remove the unfinished root before passing the error to the caller.
                UnityEngine.Object.DestroyImmediate(root);
                throw;
            }
        }
        /// <summary>Sets serialized links without starting a separate Undo operation.</summary>
        /// <param name="target">Component or preset to configure.</param>
        /// <param name="references">Serialized field names and the objects to assign to them.</param>
        internal static void SetReferences(UnityEngine.Object target, params (string Name, UnityEngine.Object Value)[] references)
        {
            // The caller records creation or saves the object's previous state for Undo.
            using SerializedObject serialized = new SerializedObject(target);
            foreach ((string Name, UnityEngine.Object Value) reference in references)
                serialized.FindProperty(reference.Name).objectReferenceValue = reference.Value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #endregion
    }
}
