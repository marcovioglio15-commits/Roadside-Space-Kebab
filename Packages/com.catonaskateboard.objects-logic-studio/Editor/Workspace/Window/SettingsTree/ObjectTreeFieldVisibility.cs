using System;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Uses the active Eject mode to decide which fields appear in the tree or batch editor.</summary>
    internal static class ObjectTreeFieldVisibility
    {
        #region Methods
        #region Dependencies

        /// <summary>Checks if the current mode uses the Eject field.</summary>
        /// <param name="field">Field about to become a tree node.</param>
        /// <returns>True when the tree should show the field.</returns>
        internal static bool IsVisible(SerializedProperty field)
        {
            const string root = "Single.Draft.Eject.";
            if (!field.propertyPath.StartsWith(root, StringComparison.Ordinal))
                return true;
            return Eject(field.serializedObject.FindProperty("Single.Draft.Eject"), field.propertyPath.Substring(root.Length));
        }

        /// <summary>Checks which impulse, Black Hole or animation settings apply.</summary>
        /// <param name="settings">Serialized Eject settings from a draft or prefab.</param>
        /// <param name="name">Path relative to those settings.</param>
        /// <returns>True when the current Eject modes use the field.</returns>
        internal static bool Eject(SerializedProperty settings, string name)
        {
            // Nested fields inherit the containing group's visibility. Self Impulse shows only force and space.
            if (name.Contains('.'))
                return !name.StartsWith("SelfImpulse.", StringComparison.Ordinal) || name is "SelfImpulse.Impulse" or "SelfImpulse.Space";
            bool impulse = settings.FindPropertyRelative("Behavior").enumValueIndex == (int)EjectBehavior.Impulse;
            bool self = impulse && settings.FindPropertyRelative("SelfEject").boolValue;
            bool animate = settings.FindPropertyRelative("AnimateBeforeEject").boolValue;
            bool returning = animate && !settings.FindPropertyRelative("WaitForAnimationReturn").boolValue
                && settings.FindPropertyRelative("ForceAutoReturn").boolValue;
            return name switch
            {
                "BlackHole" => !impulse,
                "SelfEject" => impulse,
                "TeamRocketSpin" or "TemporaryPhysics" or "UseBulletImpulse" => self,
                "SpinSpeed" => self && settings.FindPropertyRelative("TeamRocketSpin").boolValue,
                "Physics" => self && settings.FindPropertyRelative("TemporaryPhysics").boolValue,
                "SelfImpulse" => self && !settings.FindPropertyRelative("UseBulletImpulse").boolValue,
                "BulletImpulseMultiplier" => self && settings.FindPropertyRelative("UseBulletImpulse").boolValue,
                "IncludeTriggers" or "Tolerance" or "Rules" => impulse && !self,
                "ReleaseKinematic" => impulse && (!self || !settings.FindPropertyRelative("TemporaryPhysics").boolValue),
                "IgnoredLayers" or "IgnoreDuration" => settings.FindPropertyRelative("IgnoreCollisions").boolValue,
                "DespawnDelay" => settings.FindPropertyRelative("Despawn").boolValue,
                "ExternalAnimation" or "WaitForAnimationReturn" => animate,
                "AnimationIdentity" => animate && settings.FindPropertyRelative("ExternalAnimation").boolValue,
                "ForceAutoReturn" => animate && !settings.FindPropertyRelative("WaitForAnimationReturn").boolValue,
                "AnimationOverlap" => animate && !impulse,
                "ReturnOverlap" => returning && !impulse,
                _ => true
            };
        }

        #endregion
        #endregion
    }
}
