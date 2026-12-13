using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.PlayerStudio.Editor
{
    /// <summary>Lists the prefab fields Player Studio checks and saves during Apply.</summary>
    internal static class PlayerPrefabProperties
    {
        #region State

        private static readonly string[] hostFields = { "bodyBinding", "bodyController" };
        private static readonly string[] bodyFields = { "m_Radius", "m_Height", "m_Center" };
        private static readonly string[] inputFields = { "m_Enabled", "m_Actions", "m_NotificationBehavior", "m_DefaultActionMap" };
        private static readonly string[] bridgeFields = { "m_Enabled", "host", "playerInput" };
        private static readonly string[] motorFields = { "m_Enabled", "host", "input" };
        private static readonly string[] rigFields = { "m_Enabled", "host", "view", "input", "target", "model", "motor" };
        private static readonly string[] enabledFields = { "m_Enabled" };
        private static readonly string[] poseFields = { "m_LocalPosition", "m_LocalRotation" };
        private static readonly string[] cameraFields = { "m_Enabled", "field of view", "near clip plane", "far clip plane", "orthographic" };

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Lists Player Studio fields for a root module or the linked camera.</summary>
        /// <param name="component">Component being compared or saved.</param>
        /// <param name="host">Player whose module and camera fields are being checked.</param>
        /// <returns>Serialized field paths, or an empty array for components outside the setup.</returns>
        private static string[] Fields(Component component, PlayerHost host)
        {
            // Root placement is separate from the module settings listed here.
            if (component == null)
                return Array.Empty<string>();
            if (component.gameObject == host.gameObject)
                return component switch
                {
                    PlayerHost => hostFields,
                    CharacterController => bodyFields,
                    PlayerInput => inputFields,
                    PlayerInputBridge => bridgeFields,
                    PlayerCharacterControllerMotor => motorFields,
                    PlayerCameraRig => rigFields,
                    PlayerTools => enabledFields,
                    _ => Array.Empty<string>()
                };
            // Camera fields belong to the exact view linked on this player.
            PlayerCameraRig rig = host.GetComponent<PlayerCameraRig>();
            if (rig == null || rig.View == null || component.gameObject != rig.View.gameObject)
                return Array.Empty<string>();
            return component switch
            {
                Transform => poseFields,
                Camera => cameraFields,
                AudioListener => enabledFields,
                _ => Array.Empty<string>()
            };
        }

        /// <summary>Checks for a Player Studio component or field waiting to be saved to the prefab.</summary>
        /// <param name="component">Scene component to check.</param>
        /// <param name="host">Player that owns the setup.</param>
        /// <returns>True when a supported component is new or has a supported field override.</returns>
        internal static bool HasOverrides(Component component, PlayerHost host)
        {
            // A supported component with no prefab source counts as an addition.
            string[] fields = Fields(component, host);
            if (fields.Length == 0)
                return false;
            if (PrefabUtility.GetCorrespondingObjectFromSource(component) == null)
                return true;
            using SerializedObject serialized = new SerializedObject(component);
            foreach (string field in fields)
                if (IsOverride(serialized.FindProperty(field)))
                    return true;
            return false;
        }

        #endregion

        #region Application

        /// <summary>Records instance values before applying any changes to the prefab.</summary>
        /// <param name="component">Configured component on the player root or its camera.</param>
        /// <param name="host">Player that owns the setup.</param>
        internal static void Record(Component component, PlayerHost host)
        {
            // Record script and native fields, including direct Character Controller edits.
            if (Fields(component, host).Length > 0)
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        /// <summary>Saves a new component or applies the listed field overrides one at a time.</summary>
        /// <param name="component">Scene component to save, if the module is present.</param>
        /// <param name="host">Player that owns the setup.</param>
        /// <param name="path">Destination player prefab.</param>
        internal static void Apply(Component component, PlayerHost host, string path)
        {
            // An added component must exist in the prefab before its fields can be applied.
            string[] fields = Fields(component, host);
            if (fields.Length == 0)
                return;
            if (PrefabUtility.GetCorrespondingObjectFromSourceAtPath(component, path) == null)
            {
                PrefabUtility.ApplyAddedComponent(component, path, InteractionMode.UserAction);
                return;
            }
            using SerializedObject serialized = new SerializedObject(component);
            foreach (string field in fields)
            {
                // Read the latest value after Unity updates the instance from the prefab.
                serialized.Update();
                SerializedProperty property = serialized.FindProperty(field);
                if (IsOverride(property))
                    PrefabUtility.ApplyPropertyOverride(property, path, InteractionMode.UserAction);
            }
        }

        /// <summary>Checks whether a listed field has an override that can be saved to the prefab.</summary>
        /// <param name="property">Serialized field to check.</param>
        /// <returns>True for an override outside Unity's instance defaults.</returns>
        private static bool IsOverride(SerializedProperty property)
        {
            // Stop Apply if a listed field could no longer be found.
            if (property == null)
                throw new InvalidOperationException("A managed Player Studio prefab field could not be resolved.");
            return property.prefabOverride && !property.isDefaultOverride;
        }

        #endregion

        #endregion
    }
}
