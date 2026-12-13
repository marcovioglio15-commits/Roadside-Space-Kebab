using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Draws the typing and effect settings that the entry's text uses.</summary>
    internal static class DialogueTextControls
    {
        #region Methods

        #region Drawing

        /// <summary>Shows typing controls and the amounts for effects used on any page.</summary>
        /// <param name="settings">Text effects in the entry draft.</param>
        /// <param name="pages">Pages checked for effect tags.</param>
        internal static void Draw(SerializedProperty settings, DialogueLine[] pages)
        {
            settings.isExpanded = EditorGUILayout.Foldout(settings.isExpanded, new GUIContent("Text Effects", settings.tooltip), true);
            if (!settings.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(settings, "Typewriter");
            if (settings.FindPropertyRelative("Typewriter").boolValue)
            {
                HoverControls.Field(settings, "LettersPerSecond");
                HoverControls.Field(settings, "PunctuationPause");
            }
            HoverControls.Field(settings, "Slam");
            if (settings.FindPropertyRelative("Slam").boolValue || Uses(pages, "slam"))
            {
                HoverControls.Field(settings, "SlamScale");
                HoverControls.Field(settings, "SlamHeight");
                HoverControls.Field(settings, "SlamDuration");
            }
            if (Uses(pages, "shake"))
            {
                HoverControls.Field(settings, "ShakeAmount");
                HoverControls.Field(settings, "ShakeRate");
            }
            if (Uses(pages, "wave"))
            {
                HoverControls.Field(settings, "WaveAmount");
                HoverControls.Field(settings, "WaveRate");
            }
            if (Uses(pages, "rainbow"))
                HoverControls.Field(settings, "RainbowRate");
            if (Uses(pages, "rotate", false))
                HoverControls.Field(settings, "RotationDegrees");
        }

        /// <summary>Opens the tag menu for the selected text or current cursor position.</summary>
        /// <param name="text">Page where the chosen tag will be inserted.</param>
        /// <param name="selection">Selection saved before the popup takes focus.</param>
        /// <param name="colors">Entry palette used by the Color submenu.</param>
        internal static void Tokens(SerializedProperty text, DialogueTextSelection selection, DialogueNamedColor[] colors)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            if (!GUI.Button(rect, new GUIContent("Insert Text Tag", "Add a tag around the selection or at the text cursor. Use [[ to show an opening bracket."), EditorStyles.popup))
                return;
            UnityEngine.Object owner = text.serializedObject.targetObject;
            string path = text.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(owner, path);
            DialogueTextSelection.Range range = selection.Capture(text);
            GenericMenu menu = new GenericMenu();
            // Each effect comes with a short example when no text is selected.
            foreach ((string label, string opening, string closing, string example) in new[]
                { ("Shake", "[shake]", "[/shake]", "word"), ("Wave", "[wave]", "[/wave]", "word"), ("Slam", "[slam]", "[/slam]", "word"),
                    ("Rotate", "[rotate]", "[/rotate]", "words"), ("Rainbow", "[rainbow]", "[/rainbow]", "word"),
                    ("Speed", "[speed=25]", "[/speed]", "words"), ("Pause", "[pause=0.3]", "", ""), ("Literal [", "[[", "", "") })
                AddToken(menu, label, owner, path, guard, selection, range, opening, closing, example);
            if (colors == null || colors.Length == 0)
                menu.AddDisabledItem(new GUIContent("Color/Add colors in Text Colors"));
            else
                foreach (DialogueNamedColor color in colors)
                    if (!string.IsNullOrWhiteSpace(color.Name))
                        AddToken(menu, "Color/" + color.Name, owner, path, guard, selection, range, "[color=" + color.Name + "]", "[/color]", "word");
            menu.DropDown(rect);
        }

        /// <summary>Adds a menu choice that inserts a tag if the draft is still open.</summary>
        /// <param name="menu">Popup menu for text tags.</param>
        /// <param name="label">Caption or submenu path.</param>
        /// <param name="owner">Entry draft that will receive the tag.</param>
        /// <param name="path">Property path for the page text.</param>
        /// <param name="guard">Check that the original draft and field are still open.</param>
        /// <param name="selection">Helper that inserts text at the saved selection.</param>
        /// <param name="range">Text selected before the menu opened.</param>
        /// <param name="opening">Opening or standalone tag.</param>
        /// <param name="closing">Closing tag, if one is needed.</param>
        /// <param name="example">Example text to wrap if nothing is selected.</param>
        private static void AddToken(GenericMenu menu, string label, UnityEngine.Object owner, string path, Func<bool> guard,
            DialogueTextSelection selection, DialogueTextSelection.Range range, string opening, string closing, string example)
        {
            menu.AddItem(new GUIContent(label), false, () =>
            {
                if (!guard())
                    return;
                using SerializedObject data = new SerializedObject(owner);
                selection.Insert(data.FindProperty(path), range, opening, closing, example);
                data.ApplyModifiedProperties();
                StudioFieldMenu.Notify(owner);
            });
        }

        /// <summary>Looks for a tag name in the entry to decide whether to show its settings.</summary>
        /// <param name="pages">Pages of the entry being edited.</param>
        /// <param name="token">Effect name.</param>
        /// <param name="includeArguments">Include explicit-argument tokens as well as the bare form.</param>
        /// <returns>True when a page enables this effect.</returns>
        private static bool Uses(DialogueLine[] pages, string token, bool includeArguments = true)
        {
            return pages != null && Array.Exists(pages, page => page?.Text != null
                && (page.Text.Contains("[" + token + "]", StringComparison.Ordinal)
                    || includeArguments && page.Text.Contains("[" + token + "=", StringComparison.Ordinal)));
        }

        #endregion

        #endregion
    }
}
