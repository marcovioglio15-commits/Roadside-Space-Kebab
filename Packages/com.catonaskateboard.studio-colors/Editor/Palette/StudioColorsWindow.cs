using StudioGUI = CatOnASkateboard.StudioColors.Editor.StudioFieldGUI;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.StudioColors.Editor
{
    /// <summary>Edits saved colors for folders and registered Studio controls.</summary>
    public sealed class StudioColorsWindow : EditorWindow
    {
        #region Fields
        private Color color = new Color(0.3f, 0.8f, 1f);
        private FolderColorMode mode = FolderColorMode.IconAndText;
        private bool inherit = true;
        private Vector2 scroll;
        private string elementKey = string.Empty;
        private ElementRule element = new ElementRule();
        #endregion

        #region Methods
        #region Opening
        /// <summary>Opens the Studio Colors window.</summary>
        public static void Open()
        {
            GetWindow<StudioColorsWindow>("Studio Colors").minSize = new Vector2(320f, 300f);
        }

        /// <summary>Opens the same workspace from a folder context menu.</summary>
        [MenuItem("Assets/Set Folder Color...", false, 2000)]
        private static void OpenFolders()
        {
            Open();
        }

        /// <summary>Restricts the context action to selected folders.</summary>
        /// <returns>Whether at least one selected object is a folder.</returns>
        [MenuItem("Assets/Set Folder Color...", true)]
        private static bool CanOpenFolders()
        {
            foreach (Object selected in Selection.objects)
                if (AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(selected)))
                    return true;
            return false;
        }

        /// <summary>Loads an element rule from its context menu.</summary>
        /// <param name="key">Stable key of the clicked control.</param>
        public static void EditElement(string key)
        {
            // Edit a copy so the saved rule only changes on Apply.
            Open();
            StudioColorsWindow window = GetWindow<StudioColorsWindow>();
            window.elementKey = key;
            ElementRule stored = ColorSettings.instance.FindElement(key);
            window.element = stored != null ? JsonUtility.FromJson<ElementRule>(JsonUtility.ToJson(stored)) : new ElementRule { Key = key };
        }
        #endregion

        #region Controls
        /// <summary>Draws folder controls, existing rules and text and background overrides for tools.</summary>
        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Selected folders", EditorStyles.boldLabel);
            color = StudioGUI.ColorField(new GUIContent("Color", "Folder icon and label tint."), color);
            mode = (FolderColorMode)StudioGUI.EnumPopup(new GUIContent("Apply to", "Color the icon, text, or both."), mode);
            inherit = StudioGUI.Toggle(new GUIContent("Inherit to children", "New and existing children inherit unless they have an override."), inherit);
            using (new EditorGUI.DisabledScope(!CanOpenFolders()))
                if (StudioButton.Draw(new GUIContent("No color", "Block inherited color for these folders.")))
                    ApplySelection(false);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Folder overrides", EditorStyles.boldLabel);
            foreach (FolderRule rule in ColorSettings.instance.Folders)
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(AssetDatabase.GUIDToAssetPath(rule.Guid), GUILayout.MinWidth(120f));
                    if (GUILayout.Button(new GUIContent("Reset", "Remove this override and resume parent inheritance."), GUILayout.Width(55f)))
                    {
                        ColorSettings.instance.RemoveFolder(rule.Guid);
                        GUIUtility.ExitGUI();
                    }
                }

            // Colors/Edit on a registered control opens its key in this section.
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Tool element", EditorStyles.boldLabel);
            elementKey = StudioGUI.TextField(new GUIContent("Key", "Control key from the tool's Colors/Edit menu."), elementKey);
            element.OverrideText = StudioGUI.Toggle(new GUIContent("Text override", "Use a custom text color."), element.OverrideText);
            if (element.OverrideText)
                element.Text = StudioGUI.ColorField(new GUIContent("Text", "Color for this element's text."), element.Text);
            element.OverrideBackground = StudioGUI.Toggle(new GUIContent("Background override", "Use a custom background color."), element.OverrideBackground);
            if (element.OverrideBackground)
                element.Background = StudioGUI.ColorField(new GUIContent("Background", "Color for the control's background."), element.Background);

            foreach (ElementRule rule in ColorSettings.instance.Elements)
                if (StudioButton.Draw(new GUIContent(rule.Key, "Edit this saved tool color.")))
                    EditElement(rule.Key);
            EditorGUILayout.EndScrollView();
            DrawFooter();
        }

        /// <summary>Saves folder colors for the current selection or the rule for the open tool control.</summary>
        private void DrawFooter()
        {
            using StudioButton.RowScope row = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(!CanOpenFolders()))
                if (StudioButton.Footer(new GUIContent("Apply Folder Colors", "Color all selected folders.")))
                    ApplySelection(true);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(elementKey)))
                if (StudioButton.Footer(new GUIContent("Apply Tool Colors", "Save and refresh this key in every registered tool.")))
                {
                    element.Key = elementKey;
                    ColorSettings.instance.SetElement(JsonUtility.FromJson<ElementRule>(JsonUtility.ToJson(element)));
                }
        }

        /// <summary>Saves the same rule for each selected folder.</summary>
        /// <param name="enabled">True to apply the selected tint. False to block inherited color.</param>
        private void ApplySelection(bool enabled)
        {
            // The selection can include files. SetFolder applies only to folders.
            foreach (Object selected in Selection.objects)
                ColorSettings.instance.SetFolder(AssetDatabase.GetAssetPath(selected), color, mode, inherit, enabled);
        }
        #endregion
        #endregion
    }
}
