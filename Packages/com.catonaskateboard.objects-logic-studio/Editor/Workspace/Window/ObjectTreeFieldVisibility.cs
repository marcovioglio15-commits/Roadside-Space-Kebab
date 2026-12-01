using System;
using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Keeps inactive ejection options out of the detailed tree as well as its conditional editors.</summary>
    internal static class ObjectTreeFieldVisibility
    {
        #region Methods
        #region Dependencies

        /// <summary>Checks the same mode dependencies used by the ejection controls.</summary>
        /// <param name="field">Field about to become a tree node.</param>
        /// <returns>True when the setting is relevant to the current proposal.</returns>
        internal static bool IsVisible(SerializedProperty field)
        {
            // Other interactions retain the field paths supplied by their own control sections.
            const string root = "Single.Draft.Eject.";
            if (!field.propertyPath.StartsWith(root, StringComparison.Ordinal))
                return true;
            return Eject(field.serializedObject.FindProperty("Single.Draft.Eject"), field.propertyPath.Substring(root.Length));
        }

        /// <summary>Shares the Eject dependencies with the prefab property index.</summary>
        /// <param name="settings">Serialized Eject settings from a draft or prefab.</param>
        /// <param name="name">Path relative to those settings.</param>
        /// <returns>True when the current Eject modes use the field.</returns>
        internal static bool Eject(SerializedProperty settings, string name)
        {
            // Descendants inherit their parent node's visibility.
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
