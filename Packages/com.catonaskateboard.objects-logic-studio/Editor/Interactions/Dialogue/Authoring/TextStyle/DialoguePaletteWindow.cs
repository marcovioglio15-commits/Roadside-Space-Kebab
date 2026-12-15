using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits a text effect preset collection in its own Apply and Discard window.</summary>
    internal sealed class DialoguePaletteWindow : StudioAssetWindow
    {
        #region Properties

        /// <summary>Asset type accepted by this window.</summary>
        protected override Type AssetType => typeof(DialoguePalettePreset);

        #endregion

        #region Methods

        #region Window

        /// <summary>Opens the selected preset collection for editing.</summary>
        /// <param name="preset">Collection asset to edit.</param>
        internal static void Open(DialoguePalettePreset preset)
        {
            DialoguePaletteWindow window = GetWindow<DialoguePaletteWindow>("Text Effect Presets");
            window.Select(preset);
            window.minSize = new Vector2(380f, 300f);
        }

        /// <summary>Checks effect names and values before Apply.</summary>
        /// <param name="proposal">Collection draft to check.</param>
        /// <param name="issue">First preset or color to fix.</param>
        /// <returns>True when the collection can be saved.</returns>
        protected override bool Validate(ScriptableObject proposal, out string issue)
        {
            return ((DialoguePalettePreset)proposal).TryValidate(out issue);
        }

        #endregion

        #endregion
    }

    /// <summary>Draws the editor for a text effect preset collection.</summary>
    [CustomEditor(typeof(DialoguePalettePreset))]
    internal sealed class DialoguePaletteEditor : UnityEditor.Editor
    {
        #region Methods

        #region Drawing

        /// <summary>Opens the window from an asset and draws its effect categories on the draft.</summary>
        public override void OnInspectorGUI()
        {
            if (EditorUtility.IsPersistent(target))
            {
                if (StudioButton.Draw(new GUIContent("Open Presets", "Edit this collection in its own window.")))
                    DialoguePaletteWindow.Open((DialoguePalettePreset)target);
                return;
            }
            serializedObject.Update();
            DialoguePaletteControls.Rows(serializedObject.FindProperty("Colors"), serializedObject.FindProperty("Presets"));
            serializedObject.ApplyModifiedProperties();
        }

        #endregion

        #endregion
    }
}
