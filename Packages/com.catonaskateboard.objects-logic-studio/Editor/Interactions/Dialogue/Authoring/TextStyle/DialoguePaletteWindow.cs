using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits a text color palette in its own Apply and Discard window.</summary>
    internal sealed class DialoguePaletteWindow : StudioAssetWindow
    {
        #region Properties

        /// <summary>Asset type accepted by this window.</summary>
        protected override Type AssetType => typeof(DialoguePalettePreset);

        #endregion

        #region Methods

        #region Window

        /// <summary>Opens the selected palette for editing.</summary>
        /// <param name="preset">Palette asset to edit.</param>
        internal static void Open(DialoguePalettePreset preset)
        {
            DialoguePaletteWindow window = GetWindow<DialoguePaletteWindow>("Text Colors");
            window.Select(preset);
            window.minSize = new Vector2(380f, 300f);
        }

        /// <summary>Checks color names and values before Apply.</summary>
        /// <param name="proposal">Palette draft to check.</param>
        /// <param name="issue">First name or color to fix.</param>
        /// <returns>True when this palette can be saved.</returns>
        protected override bool Validate(ScriptableObject proposal, out string issue)
        {
            return DialogueNamedColors.TryValidate(((DialoguePalettePreset)proposal).Colors, out issue);
        }

        #endregion

        #endregion
    }

    /// <summary>Draws the editor for a text color palette.</summary>
    [CustomEditor(typeof(DialoguePalettePreset))]
    internal sealed class DialoguePaletteEditor : UnityEditor.Editor
    {
        #region Methods

        #region Drawing

        /// <summary>Opens the window from an asset and draws the color list on its draft.</summary>
        public override void OnInspectorGUI()
        {
            if (EditorUtility.IsPersistent(target))
            {
                if (StudioButton.Draw(new GUIContent("Open Palette", "Edit this palette in its own window.")))
                    DialoguePaletteWindow.Open((DialoguePalettePreset)target);
                return;
            }
            serializedObject.Update();
            DialoguePaletteControls.Rows(serializedObject.FindProperty("Colors"));
            serializedObject.ApplyModifiedProperties();
        }

        #endregion

        #endregion
    }
}
