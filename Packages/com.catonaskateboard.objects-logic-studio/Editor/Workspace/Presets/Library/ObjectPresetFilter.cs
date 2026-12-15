using System;
using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Filters the preset library by the card types shown in the workspace.</summary>
    internal static class ObjectPresetFilter
    {
        #region Methods

        #region Matching

        /// <summary>Checks a preset or any card in a master against the visible cards.</summary>
        /// <param name="preset">Reusable project asset.</param>
        /// <param name="visible">Components remaining after all catalog filters.</param>
        /// <returns>True when the asset can configure a visible interaction type.</returns>
        internal static bool Matches(UnityEngine.ScriptableObject preset, IReadOnlyList<ObjectInteraction> visible)
        {
            if (preset is ObjectMasterPreset master)
            {
                if (master.Interactions != null)
                    foreach (ObjectMasterPreset.InteractionEntry entry in master.Interactions)
                        if (entry?.Preset != null && Matches(entry.Preset, visible))
                            return true;
                return false;
            }
            foreach (ObjectInteraction feature in visible)
                if (feature != null && Matches(preset, feature))
                    return true;
            return false;
        }

        /// <summary>Checks if this card can use the preset based on its saved type.</summary>
        /// <param name="preset">Main, group or specialized preset.</param>
        /// <param name="feature">Visible interaction.</param>
        /// <returns>True when the preset belongs to this type.</returns>
        private static bool Matches(UnityEngine.ScriptableObject preset, ObjectInteraction feature)
        {
            return preset switch
            {
                ObjectInteractionPreset main => main.Configuration != null && !string.IsNullOrEmpty(main.Configuration.TypeName)
                    && Type.GetType(main.Configuration.TypeName, false) == feature.GetType(),
                ObjectGroupPreset group => group.Group != null && group.Group.TypeName == feature.GetType().FullName,
                DialogueEntry or DialogueTree or DialogueTriggerPreset or DialoguePalettePreset => feature is ObjectDialogue,
                OrderCatalog => feature is ObjectAvailableOrders,
                _ => false
            };
        }

        #endregion

        #endregion
    }
}
