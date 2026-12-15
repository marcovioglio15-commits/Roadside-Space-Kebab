using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Sets up the player's body, input, movement and tools from the master preset.</summary>
    internal static class PlayerRootConfiguration
    {
        #region Methods

        /// <summary>Adds, reconnects or turns off root components in the caller's Undo group.</summary>
        /// <param name="host">Player whose saved master supplies the settings.</param>
        internal static void Apply(PlayerHost host)
        {
            // Check the saved master before changing the Character Controller or optional components.
            PlayerMasterPreset master = host.MasterPreset;
            if (!PlayerCreationUtility.TryValidate(master, out InputActionAsset actions, out string warning))
                throw new InvalidOperationException(warning);
            CharacterController controller = host.BodyController;
            if (controller == null)
                controller = GetOrAdd<CharacterController>(host.gameObject);
            SetReferences(host, ("bodyController", controller));
            using (SerializedObject configuration = new SerializedObject(host))
            {
                configuration.FindProperty("bodyBinding").intValue = (int)PlayerBodyBinding.CharacterController;
                configuration.ApplyModifiedProperties();
            }
            master.TryGetBodySettings(out PlayerBodySettings body, out _);
            Undo.RegisterCompleteObjectUndo(controller, "Configure Player Body");
            if (!PlayerCharacterControllerBody.TryConfigure(controller, host.transform, body, out warning))
                throw new InvalidOperationException(warning);

            // Apply the shared input asset and start it on the Movement action's map.
            PlayerInput input = host.GetComponent<PlayerInput>();
            PlayerInputBridge bridge = host.GetComponent<PlayerInputBridge>();
            if (actions != null)
            {
                input = GetOrAdd<PlayerInput>(host.gameObject);
                bridge = GetOrAdd<PlayerInputBridge>(host.gameObject);
                Undo.RecordObject(input, "Configure Player Input");
                using SerializedObject preset = new SerializedObject(master.InputPreset);
                InputActionReference movement = (InputActionReference)preset.FindProperty("movementAction").objectReferenceValue;
                input.actions = actions;
                input.defaultActionMap = movement.action.actionMap.id.ToString();
                input.notificationBehavior = PlayerNotifications.InvokeCSharpEvents;
                SetReferences(bridge, ("host", host), ("playerInput", input));
            }
            SetEnabled(input, actions != null);
            SetEnabled(bridge, actions != null);
            // Keep disabled optional components so they can be used again if the slot returns.
            PlayerCharacterControllerMotor motor = host.GetComponent<PlayerCharacterControllerMotor>();
            if (master.LocomotionPreset != null)
            {
                motor = GetOrAdd<PlayerCharacterControllerMotor>(host.gameObject);
                SetReferences(motor, ("host", host), ("input", bridge));
            }
            SetEnabled(motor, master.LocomotionPreset != null);
            PlayerTools tools = host.GetComponent<PlayerTools>();
            if (master.ToolsPreset != null)
                tools = GetOrAdd<PlayerTools>(host.gameObject);
            SetEnabled(tools, master.ToolsPreset != null);
        }

        /// <summary>Finds a root component or adds it with Undo support.</summary>
        /// <typeparam name="T">Component type to set up.</typeparam>
        /// <param name="root">Player object receiving the component.</param>
        /// <returns>The existing or newly added component.</returns>
        private static T GetOrAdd<T>(GameObject root) where T : Component
        {
            return root.TryGetComponent(out T component) ? component : Undo.AddComponent<T>(root);
        }

        /// <summary>Records the component for Undo before writing its serialized links.</summary>
        /// <param name="component">Player component to wire.</param>
        /// <param name="references">Serialized field names and objects to assign.</param>
        private static void SetReferences(Component component, params (string Name, UnityEngine.Object Value)[] references)
        {
            Undo.RecordObject(component, "Connect Player Modules");
            PlayerCreationUtility.SetReferences(component, references);
        }

        /// <summary>Toggles an existing module component and records the change for Undo.</summary>
        /// <param name="component">Module component, if present.</param>
        /// <param name="enabled">Whether its master slot is active.</param>
        private static void SetEnabled(Behaviour component, bool enabled)
        {
            if (component == null || component.enabled == enabled)
                return;
            Undo.RecordObject(component, "Configure Player Module Activation");
            component.enabled = enabled;
        }

        #endregion
    }
}
