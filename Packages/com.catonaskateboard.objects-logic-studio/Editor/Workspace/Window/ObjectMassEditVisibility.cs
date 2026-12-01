using System;
using CatOnASkateboard.StudioIdentity;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Restricts bulk results to settings relevant to the component's saved modes.</summary>
    internal static class ObjectMassEditVisibility
    {
        #region Methods
        #region Dependencies

        /// <summary>Rechecks parent settings before saving an indexed property that may have become inactive.</summary>
        /// <param name="property">Property resolved again on the current prefab.</param>
        /// <returns>True when the entire property path is still applicable.</returns>
        internal static bool IsApplicable(SerializedProperty property)
        {
            if (!IsVisible(property))
                return false;
            string path = property.propertyPath;
            // Array markers have no settings of their own. Continue checking the remaining ancestors.
            for (int split = path.LastIndexOf('.'); split >= 0; split = path.LastIndexOf('.'))
            {
                path = path.Substring(0, split);
                using SerializedProperty parent = property.serializedObject.FindProperty(path);
                if (parent != null && !IsVisible(parent))
                    return false;
            }
            return true;
        }

        /// <summary>Filters mode-specific branches before descending into their children.</summary>
        /// <param name="property">Property read from a prefab or the proposed value buffer.</param>
        /// <returns>True when the property is used with the current settings.</returns>
        internal static bool IsVisible(SerializedProperty property)
        {
            string path = property.propertyPath;
            int split = path.LastIndexOf('.');
            if (split < 0)
                return path != "action" || property.serializedObject.targetObject is not ObjectAmbient
                    || property.serializedObject.FindProperty("settings.Mode").intValue == (int)AmbientMode.Radio;
            string parentPath = path.Substring(0, split);
            SerializedObject data = property.serializedObject;
            using SerializedProperty parent = data.FindProperty(parentPath);
            if (parent == null || parent.isArray)
                return true;
            string name = property.name;
            // Optional settings with an Enabled field expose their other controls only when active.
            if (name != "Enabled" && parent.FindPropertyRelative("Enabled") is SerializedProperty enabled
                && enabled.propertyType == SerializedPropertyType.Boolean && !enabled.boolValue)
                return false;
            // Match shared tool, flag and visual effect controls in the single-prefab editor.
            switch (parentPath)
            {
                case "toolRequirement":
                    return name switch
                    {
                        "Tool" => parent.FindPropertyRelative("Mode").intValue == (int)InteractionToolMode.Specific,
                        "Tools" => parent.FindPropertyRelative("Mode").intValue == (int)InteractionToolMode.Selection,
                        _ => true
                    };
                case "flagChange" when name == "Flag":
                    return parent.FindPropertyRelative("Operation").intValue != (int)ObjectFlagOperation.Clear;
                case "visualEffect":
                    return name switch
                    {
                        "Duration" => !parent.FindPropertyRelative("AutoTiming").boolValue,
                        "OnContactObject" => data.targetObject is ObjectContactModifier,
                        _ => true
                    };
                case "settings" when data.targetObject is ObjectAmbient:
                    return name switch
                    {
                        "Radio" => parent.FindPropertyRelative("Mode").intValue == (int)AmbientMode.Radio,
                        "Event" => parent.FindPropertyRelative("Mode").intValue == (int)AmbientMode.Ambient,
                        _ => true
                    };
                case "settings" when data.targetObject is ObjectEject:
                    return ObjectTreeFieldVisibility.Eject(parent, name);
                case "settings.SelfImpulse" when data.targetObject is ObjectEject:
                    return name is "Impulse" or "Space";
                case "configuration.settings" when data.targetObject is ObjectHover:
                    return name switch
                    {
                        "centerRadius" => parent.FindPropertyRelative("targetMode").intValue == (int)HoverTargetMode.ViewCenter,
                        "speedThreshold" => parent.FindPropertyRelative("suspendMoving").boolValue,
                        "worldOffset" or "followSmoothing" => !parent.FindPropertyRelative("fixedHud").boolValue,
                        "duration" or "startScale" => parent.FindPropertyRelative("appearance").intValue == (int)HoverAppearance.PopUp,
                        "exitDuration" => parent.FindPropertyRelative("popIn").boolValue,
                        _ => true
                    };
                case "configuration.style" when data.targetObject is ObjectHover:
                    return name switch
                    {
                        "backgroundColor" or "backgroundSprite" => parent.FindPropertyRelative("showBackground").boolValue,
                        "backgroundType" => parent.FindPropertyRelative("showBackground").boolValue
                            && parent.FindPropertyRelative("backgroundSprite").objectReferenceValue != null,
                        _ => true
                    };
                case "settings" when data.targetObject is ObjectSpawnManager:
                    return Spawn(parent, name);
                default:
                    return name != "Weight" || data.targetObject is not ObjectSpawnManager
                        || !parentPath.StartsWith("settings.Choices.Array.", StringComparison.Ordinal)
                        || data.FindProperty("settings.Selection").intValue == (int)SpawnSelection.WeightedRandom;
            }
        }

        /// <summary>Filters completion-rule fields and Day Flow settings according to the active spawn mode.</summary>
        /// <param name="settings">Serialized spawn settings.</param>
        /// <param name="name">Name of the property inside the settings.</param>
        /// <returns>True when the current spawn rule uses the property.</returns>
        private static bool Spawn(SerializedProperty settings, string name)
        {
            // Day Flow uses only its plan. Completion rules have independent placement and draw settings.
            if (settings.FindPropertyRelative("Mode").intValue == (int)SpawnManagementMode.DayFlow)
                return name is "Mode" or "Flow";
            return name switch
            {
                "Flow" => false,
                "RequireAll" => settings.FindPropertyRelative("Conditions").arraySize > 1,
                "CyclesPerInstance" => settings.FindPropertyRelative("Repeat").boolValue,
                "WithoutReplacement" => settings.FindPropertyRelative("Draws").intValue > 1,
                "Seed" => settings.FindPropertyRelative("FixedSeed").boolValue,
                "MaximumAlive" => settings.FindPropertyRelative("LimitAlive").boolValue,
                _ => true
            };
        }

        #endregion
        #endregion
    }
}
