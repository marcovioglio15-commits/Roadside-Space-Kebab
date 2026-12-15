using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the setup and preview buttons available for the selected card.</summary>
    internal static class ObjectInteractionActions
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the card's staging, assembly, dialogue HUD or outline actions.</summary>
        /// <param name="state">Selected interaction draft.</param>
        /// <param name="feature">Existing interaction component.</param>
        internal static void Draw(ObjectWorkspace state, ObjectInteraction feature)
        {
            switch (feature)
            {
                case ObjectAssemblyStation station:
                    using (new EditorGUI.DisabledScope(state.PrefabChanged))
                        if (StudioButton.Draw(new GUIContent("Prepare staging", "Create or reconnect the staging area for products.")))
                        {
                            // Reload this card after saving its staging child.
                            AssemblyAuthoring.Prepare(station);
                            ObjectAuthoringSave.Save(feature.gameObject);
                            state.Extended.Read(feature.gameObject);
                            ObjectsLogicStudioWindow.RefreshOpen();
                        }
                    break;
                case ObjectAssemblyProduct product:
                    if (StudioButton.Draw(new GUIContent("Assembly preview", "Preview where ingredients go on the product.")))
                        AssemblyPreviewWindow.Open(state, product);
                    break;
                case ObjectDialogue:
                    if (StudioButton.Draw(new GUIContent("Dialogue HUD", "Open the dialogue panel settings in Scene Setup.")))
                        ObjectsLogicStudioWindow.ShowSceneSetup();
                    break;
                case ObjectOutline outline:
                    using (new EditorGUI.DisabledScope(state.PrefabChanged))
                        if (StudioButton.Draw(new GUIContent("Collect renderers", "Refresh the meshes used by this outline.")))
                        {
                            OutlineAuthoring.Rebuild(outline);
                            ObjectAuthoringSave.Save(feature.gameObject);
                            state.Extended.Read(feature.gameObject);
                        }
                    break;
            }
        }

        #endregion

        #endregion
    }
}
