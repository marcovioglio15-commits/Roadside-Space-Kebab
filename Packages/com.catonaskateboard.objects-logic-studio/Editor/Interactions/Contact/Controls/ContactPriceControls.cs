using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows the options for immediate and deferred contact earnings.</summary>
    internal static class ContactPriceControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows payment settings and lets you pick local completions for deferred display.</summary>
        /// <param name="settings">Price collection settings being edited.</param>
        internal static void Draw(SerializedProperty settings)
        {
            HoverControls.Field(settings, "CollectPrice");
            if (!settings.FindPropertyRelative("CollectPrice").boolValue)
                return;
            HoverControls.Field(settings, "Sound", "Collection Sound");
            HoverControls.Field(settings, "DeferDisplay");
            if (!settings.FindPropertyRelative("DeferDisplay").boolValue)
                return;
            HoverControls.Field(settings, "OnDespawn", "Pending At Despawn");
            SerializedProperty sources = settings.FindPropertyRelative("CompletionSources");
            if (sources.arraySize > 1)
                HoverControls.Field(settings, "CompletionMode");
            // Save local interaction choices so the preset can also be used on prefab instances.
            for (int index = 0; index < sources.arraySize; index++)
            {
                if (StudioArrayGUI.Header(sources, index, new GUIContent("Wait For " + (index + 1), sources.tooltip)))
                    break;
                if (sources.GetArrayElementAtIndex(index).isExpanded)
                    using (new StudioIndentScope())
                        LocalInteractionMenu.Draw(sources.GetArrayElementAtIndex(index), true, true);
            }
            StudioArrayGUI.Add(sources, "Add Completion", () => new LocalInteractionReference());
        }

        #endregion

        #endregion
    }
}
