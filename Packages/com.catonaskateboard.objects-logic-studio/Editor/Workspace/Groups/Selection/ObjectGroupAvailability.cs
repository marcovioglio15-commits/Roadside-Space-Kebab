using UnityEditor;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Explains which setting makes a group available in the tool.</summary>
    internal static class ObjectGroupAvailability
    {
        #region Methods

        #region Dependencies

        /// <summary>Finds the setting that needs to change before the group applies.</summary>
        /// <param name="data">Complete interaction draft.</param>
        /// <param name="group">Group to display or open.</param>
        /// <param name="setting">Path of the setting that enables the group.</param>
        /// <returns>Hint for enabling the group, or an empty string when it is available.</returns>
        internal static string Requirement(SerializedObject data, ObjectGroupInfo group, out string setting)
        {
            if (group.Segments is { Length: > 0 })
            {
                string first = string.Empty;
                setting = string.Empty;
                // A combined group can open as soon as one section is available.
                foreach (ObjectGroupInfo segment in group.Segments)
                {
                    string requirement = Requirement(data, segment, out string dependency);
                    if (string.IsNullOrEmpty(requirement))
                    {
                        setting = string.Empty;
                        return string.Empty;
                    }
                    if (string.IsNullOrEmpty(first))
                    {
                        first = requirement;
                        setting = dependency;
                    }
                }
                return first;
            }
            if (group.Parent.StartsWith("Single.Draft.Eject.BlackHole", System.StringComparison.Ordinal) || group.Title == "Black Hole Arrival Impulse")
            {
                setting = "Single.Draft.Eject.Behavior";
                if (data.FindProperty(setting).enumValueIndex != (int)EjectBehavior.BlackHole)
                    return "Set Eject mode to Black Hole.";
            }
            if (group.Title == "Radio channels" || group.Parent.StartsWith("Extended.Draft.Ambient.Radio", System.StringComparison.Ordinal))
            {
                setting = "Extended.Draft.Ambient.Mode";
                if (data.FindProperty(setting).enumValueIndex != (int)AmbientMode.Radio)
                    return "Set Audio mode to Radio.";
            }
            if (group.Title == "Day flow")
            {
                setting = "Extended.Draft.SpawnManagement.Mode";
                if (data.FindProperty(setting).enumValueIndex != (int)SpawnManagementMode.DayFlow)
                    return "Set Spawn mode to Day Flow.";
            }
            if (group.Parent.StartsWith("Extended.Draft.SpawnManagement", System.StringComparison.Ordinal) && group.Title is not ("Spawn mode" or "Day flow"))
            {
                setting = "Extended.Draft.SpawnManagement.Mode";
                if (data.FindProperty(setting).enumValueIndex == (int)SpawnManagementMode.DayFlow)
                    return "Set Spawn mode to Completion Rules.";
            }
            if (group.Title == "Ambient sound" && data.FindProperty("Extended.Draft.Ambient.Mode").enumValueIndex == (int)AmbientMode.Radio)
            {
                setting = "Extended.Draft.Ambient.Mode";
                return "Set Audio mode to Ambient.";
            }
            if (group.Title == "Player Suspension" && !data.FindProperty("Extended.Draft.GravityGenerator.AffectPlayer").boolValue)
            {
                setting = "Extended.Draft.GravityGenerator.AffectPlayer";
                return "Turn on Affect Player in General settings.";
            }
            setting = group.Title switch
            {
                "Physical pickup" => group.Parent + ".Instant",
                "Contact rotation" => group.Parent + ".WorldCollisions",
                "Release physics" => group.Parent + ".OverrideBody",
                "Effect lifetime" or "Effect attachment" => group.Parent + ".Enabled",
                "Deformation recovery" => group.Parent + ".Collisions",
                "Ingredient contacts" => group.Parent + ".Trigger",
                _ => string.Empty
            };
            SerializedProperty control = string.IsNullOrEmpty(setting) ? null : data.FindProperty(setting);
            if (control == null)
                return string.Empty;
            return group.Title switch
            {
                "Physical pickup" when control.boolValue => "Turn off Instant in Pickup transition.",
                "Contact rotation" when !control.boolValue => "Turn on World Collisions in Carry collisions.",
                "Release physics" when !control.boolValue => "Turn on Override Body in Release weight and drag.",
                "Effect lifetime" or "Effect attachment" when !control.boolValue => "Turn on the effect in Start effect.",
                "Deformation recovery" when !control.boolValue => "Turn on Collisions in Deformation contacts.",
                "Ingredient contacts" when control.enumValueIndex == (int)AssemblyStationTrigger.InputAction => "Choose a contact trigger in Assembly activation.",
                _ => string.Empty
            };
        }

        #endregion

        #endregion
    }
}
