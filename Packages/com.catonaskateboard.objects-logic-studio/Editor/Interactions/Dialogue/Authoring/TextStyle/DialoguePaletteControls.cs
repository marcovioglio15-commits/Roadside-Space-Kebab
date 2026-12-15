using System;
using System.Collections.Generic;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Edits named text effects and copies them between an entry and reusable collections.</summary>
    internal static class DialoguePaletteControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows the entry's named presets with controls to import, open or save a collection.</summary>
        /// <param name="settings">Text effects on the entry draft.</param>
        /// <param name="preset">Collection currently picked in the window.</param>
        internal static void Draw(SerializedProperty settings, ref DialoguePalettePreset preset)
        {
            SerializedProperty colors = settings.FindPropertyRelative("Colors");
            SerializedProperty effects = settings.FindPropertyRelative("Presets");
            effects.isExpanded = StudioArrayGUI.Foldout(effects, new GUIContent("Text Effect Presets", effects.tooltip));
            if (!effects.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            Rows(colors, effects);
            preset = (DialoguePalettePreset)StudioFieldGUI.ObjectField(new GUIContent("Preset Collection", "Collection to open or copy into this entry."),
                preset, typeof(DialoguePalettePreset), false);
            using StudioButton.RowScope buttons = new StudioButton.RowScope();
            using (new EditorGUI.DisabledScope(preset == null))
            {
                if (StudioButton.Draw(new GUIContent("Import Presets", "Add named presets and replace matching names within each effect.")))
                    Import(colors, effects, preset);
                if (StudioButton.Draw(new GUIContent("Open Presets", "Edit the selected collection in its own window.")))
                    DialoguePaletteWindow.Open(preset);
            }
            if (StudioButton.Draw(new GUIContent("Save Presets", "Save these named effects and colors as a reusable collection.")))
                Save(colors, effects);
        }

        /// <summary>Draws the same category foldouts for entries and collection assets.</summary>
        /// <param name="colors">Named colors saved with the draft.</param>
        /// <param name="effects">Named non-color effects saved with the draft.</param>
        internal static void Rows(SerializedProperty colors, SerializedProperty effects)
        {
            colors.isExpanded = StudioArrayGUI.Foldout(colors, new GUIContent("Color", colors.tooltip));
            if (colors.isExpanded)
            {
                using StudioIndentScope indent = new StudioIndentScope();
                for (int index = 0; index < colors.arraySize; index++)
                {
                    if (DrawRow(colors, index, "New Color", new[] { "Color" }))
                        break;
                }
                StudioArrayGUI.Add(colors, "Add Color", () =>
                    new DialogueNamedColor { Name = NextName(colors, "Color"), Color = Color.white });
            }
            foreach ((DialogueTextEffect effect, string label, string _, string[] fields) in DialogueTextControls.Effects)
            {
                SerializedProperty group = effects.FindPropertyRelative(effect.ToString());
                group.isExpanded = StudioArrayGUI.Foldout(group, new GUIContent(label, group.tooltip));
                if (!group.isExpanded)
                    continue;
                using StudioIndentScope indent = new StudioIndentScope();
                for (int index = 0; index < group.arraySize; index++)
                {
                    if (DrawRow(group, index, "New " + label, fields))
                        break;
                }
                StudioArrayGUI.Add(group, "Add " + label + " Preset", () =>
                    new DialogueNamedTextEffect { Name = NextName(group, label) });
            }
        }

        /// <summary>Shows the name and effect values for one preset row.</summary>
        /// <param name="group">Array for the active effect.</param>
        /// <param name="index">Index of the preset in the array.</param>
        /// <param name="fallback">Caption for an unnamed preset.</param>
        /// <param name="fields">Settings read by this effect.</param>
        /// <returns>True when a structural edit changed the group's indices.</returns>
        private static bool DrawRow(SerializedProperty group, int index, string fallback, string[] fields)
        {
            SerializedProperty row = group.GetArrayElementAtIndex(index);
            string name = row.FindPropertyRelative("Name").stringValue;
            if (StudioArrayGUI.Header(group, index, new GUIContent(string.IsNullOrEmpty(name) ? fallback : name, group.tooltip)))
                return true;
            if (!row.isExpanded)
                return false;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(row, "Name");
            DialogueTextControls.DrawValues(row, fields);
            return false;
        }

        #endregion

        #region Copy

        /// <summary>Reads the current draft values from a category array.</summary>
        /// <typeparam name="T">Color or text effect stored in that category.</typeparam>
        /// <param name="array">Serialized presets.</param>
        /// <returns>Copy of the draft values, including edits in the current GUI event.</returns>
        internal static T[] Read<T>(SerializedProperty array)
        {
            T[] values = new T[array.arraySize];
            for (int index = 0; index < values.Length; index++)
                values[index] = (T)array.GetArrayElementAtIndex(index).boxedValue;
            return values;
        }

        /// <summary>Copies colors and each non-color category from a collection into the draft.</summary>
        /// <param name="colors">Entry's named colors.</param>
        /// <param name="effects">Entry's named effects.</param>
        /// <param name="preset">Collection selected for import.</param>
        internal static void Import(SerializedProperty colors, SerializedProperty effects, DialoguePalettePreset preset)
        {
            if (!preset.TryValidate(out string warning))
            {
                Debug.LogWarning(warning, preset);
                return;
            }
            Merge(colors, preset.Colors, value => value.Name);
            if (preset.Presets == null)
                return;
            foreach (DialogueTextEffect category in DialogueTextPresets.Categories)
                Merge(effects.FindPropertyRelative(category.ToString()), preset.Presets.For(category), value => value?.Name);
        }

        /// <summary>Updates same-name entries in the category and appends the remaining presets.</summary>
        /// <typeparam name="T">Color or text effect stored in the destination.</typeparam>
        /// <param name="array">Existing draft presets for the category.</param>
        /// <param name="source">Presets to copy into the draft.</param>
        /// <param name="nameOf">Returns the name used by the text token.</param>
        private static void Merge<T>(SerializedProperty array, T[] source, Func<T, string> nameOf)
        {
            if (source.Length == 0)
                return;
            List<T> values = new List<T>(Read<T>(array));
            foreach (T preset in source)
            {
                int index = values.FindIndex(value => string.Equals(nameOf(value), nameOf(preset), StringComparison.OrdinalIgnoreCase));
                if (index >= 0)
                    values[index] = preset;
                else
                    values.Add(preset);
            }
            array.arraySize = values.Count;
            for (int index = 0; index < values.Count; index++)
                array.GetArrayElementAtIndex(index).boxedValue = values[index];
        }

        /// <summary>Chooses a new numbered name in the current category.</summary>
        /// <param name="array">Current preset rows, including a newly appended row.</param>
        /// <param name="prefix">Category name used before the number.</param>
        /// <returns>First unused numbered name.</returns>
        private static string NextName(SerializedProperty array, string prefix)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < array.arraySize; index++)
                names.Add(array.GetArrayElementAtIndex(index).FindPropertyRelative("Name").stringValue);
            int suffix = 1;
            while (names.Contains(prefix + suffix))
                suffix++;
            return prefix + suffix;
        }

        /// <summary>Checks and saves a reusable copy of the current draft presets.</summary>
        /// <param name="colors">Named colors to save.</param>
        /// <param name="effects">Named non-color effects to save.</param>
        private static void Save(SerializedProperty colors, SerializedProperty effects)
        {
            DialogueNamedColor[] palette = Read<DialogueNamedColor>(colors);
            DialogueTextPresets values = (DialogueTextPresets)effects.boxedValue;
            if (!DialogueNamedColors.TryValidate(palette, out string warning) || !values.TryValidate(out warning))
            {
                Debug.LogWarning(warning, effects.serializedObject.targetObject);
                return;
            }
            string path = EditorUtility.SaveFilePanelInProject("Save Text Effect Presets", "SO_DialogueTextPresets", "asset",
                "Save these named colors and effect presets.");
            if (string.IsNullOrEmpty(path))
                return;
            DialoguePalettePreset preset = ScriptableObject.CreateInstance<DialoguePalettePreset>();
            preset.Colors = palette;
            preset.Presets = values;
            AssetDatabase.CreateAsset(preset, AssetDatabase.GenerateUniqueAssetPath(path));
            Undo.RegisterCreatedObjectUndo(preset, "Save dialogue text effect presets");
        }

        #endregion

        #endregion
    }
}
