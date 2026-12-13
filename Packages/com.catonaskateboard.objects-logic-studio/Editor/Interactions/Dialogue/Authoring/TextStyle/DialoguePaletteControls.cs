using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits text colors and copies them between an entry and palette presets.</summary>
    internal static class DialoguePaletteControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the entry's colors and buttons to import or save a palette.</summary>
        /// <param name="colors">Named colors saved with the entry draft.</param>
        /// <param name="preset">Palette currently picked in the window.</param>
        internal static void Draw(SerializedProperty colors, ref DialoguePalettePreset preset)
        {
            colors.isExpanded = EditorGUILayout.Foldout(colors.isExpanded, new GUIContent("Text Colors", colors.tooltip), true);
            if (!colors.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            Rows(colors);
            preset = (DialoguePalettePreset)StudioFieldGUI.ObjectField(new GUIContent("Palette Preset", "Palette to open or copy into this entry."),
                preset, typeof(DialoguePalettePreset), false);
            using StudioButton.RowScope buttons = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(preset == null))
            {
                if (StudioButton.Draw(new GUIContent("Import Palette", "Replace this entry's colors with a copy of the palette.")))
                    Write(colors, preset.Colors);
                if (StudioButton.Draw(new GUIContent("Open Palette", "Edit the selected palette in its own window.")))
                    DialoguePaletteWindow.Open(preset);
            }
            if (StudioButton.Draw(new GUIContent("Save Palette", "Save this color list as a palette asset.")))
                Save(colors);
        }

        /// <summary>Draws the editable name and color in each palette row.</summary>
        /// <param name="colors">Named colors in the entry or palette draft.</param>
        internal static void Rows(SerializedProperty colors)
        {
            for (int index = 0; index < colors.arraySize; index++)
            {
                SerializedProperty color = colors.GetArrayElementAtIndex(index);
                string name = color.FindPropertyRelative("Name").stringValue;
                if (StudioArrayGUI.Header(colors, index, new GUIContent(string.IsNullOrEmpty(name) ? "New Color" : name, colors.tooltip)))
                    break;
                if (!color.isExpanded)
                    continue;
                using StudioIndentScope row = new StudioIndentScope();
                HoverControls.Field(color, "Name");
                HoverControls.Field(color, "Color");
            }
            StudioArrayGUI.Add(colors, "Add Color", () => new DialogueNamedColor { Name = NextName(colors), Color = Color.white });
        }

        #endregion

        #region Copy

        /// <summary>Replaces the draft's colors with the values from an imported palette.</summary>
        /// <param name="colors">Destination draft palette.</param>
        /// <param name="values">Palette colors to copy.</param>
        internal static void Write(SerializedProperty colors, DialogueNamedColor[] values)
        {
            colors.arraySize = values.Length;
            for (int index = 0; index < values.Length; index++)
            {
                SerializedProperty color = colors.GetArrayElementAtIndex(index);
                color.FindPropertyRelative("Name").stringValue = values[index].Name;
                color.FindPropertyRelative("Color").colorValue = values[index].Color;
            }
        }

        /// <summary>Reads the current draft colors for export or a new row name.</summary>
        /// <param name="colors">Current serialized palette.</param>
        /// <returns>Copy of the draft's named colors.</returns>
        internal static DialogueNamedColor[] Read(SerializedProperty colors)
        {
            DialogueNamedColor[] values = new DialogueNamedColor[colors.arraySize];
            for (int index = 0; index < values.Length; index++)
            {
                SerializedProperty color = colors.GetArrayElementAtIndex(index);
                values[index] = new DialogueNamedColor { Name = color.FindPropertyRelative("Name").stringValue,
                    Color = color.FindPropertyRelative("Color").colorValue };
            }
            return values;
        }

        /// <summary>Finds an unused name for the next color row.</summary>
        /// <param name="colors">Existing palette rows.</param>
        /// <returns>First unused numbered Color name.</returns>
        private static string NextName(SerializedProperty colors)
        {
            DialogueNamedColor[] values = Read(colors);
            int index = 1;
            while (Array.Exists(values, value => string.Equals(value.Name, "Color" + index, StringComparison.OrdinalIgnoreCase)))
                index++;
            return "Color" + index;
        }

        /// <summary>Checks the current colors and saves them as a palette asset.</summary>
        /// <param name="colors">Current palette.</param>
        private static void Save(SerializedProperty colors)
        {
            DialogueNamedColor[] values = Read(colors);
            if (!DialogueNamedColors.TryValidate(values, out string warning))
            {
                Debug.LogWarning(warning, colors.serializedObject.targetObject);
                return;
            }
            string path = EditorUtility.SaveFilePanelInProject("Save Color Palette", "SO_DialogueColors", "asset", "Save these named text colors.");
            if (string.IsNullOrEmpty(path))
                return;
            DialoguePalettePreset preset = ScriptableObject.CreateInstance<DialoguePalettePreset>();
            preset.Colors = values;
            AssetDatabase.CreateAsset(preset, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(preset, "Save dialogue color palette");
        }

        #endregion

        #endregion
    }
}
