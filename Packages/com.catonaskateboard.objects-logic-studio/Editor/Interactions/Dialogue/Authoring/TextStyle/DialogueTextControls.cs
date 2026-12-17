using System;
using CatOnASkateboard.StudioColors.Editor;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Shows entry defaults and inserts text tokens at the page selection.</summary>
    internal static class DialogueTextControls
    {
        #region State

        internal static readonly (DialogueTextEffect Effect, string Label, string Token, string[] Fields)[] Effects =
        {
            (DialogueTextEffect.Typewriter, "Typewriter", "typewriter", new[] { "LettersPerSecond", "PunctuationPause" }),
            (DialogueTextEffect.Pause, "Pause", "pause", new[] { "PauseDuration" }),
            (DialogueTextEffect.Slam, "Slam", "slam", new[] { "SlamScale", "SlamHeight", "SlamDuration", "SlamOvershoot" }),
            (DialogueTextEffect.Shake, "Shake", "shake", new[] { "ShakeAmount", "ShakeRate" }),
            (DialogueTextEffect.Wave, "Wave", "wave", new[] { "WaveAmount", "WaveRate", "WaveSpacing" }),
            (DialogueTextEffect.Jumpy, "Jumpy", "jumpy", new[] { "JumpHeight", "JumpRate" }),
            (DialogueTextEffect.Tremble, "Tremble", "tremble", new[] { "TrembleAmount", "TrembleRate" }),
            (DialogueTextEffect.Glitch, "Glitch", "glitch", new[] { "GlitchAmount", "GlitchRate" }),
            (DialogueTextEffect.Ghost, "Ghost", "ghost", new[] { "GhostOpacity", "GhostRate" }),
            (DialogueTextEffect.Highlight, "Highlight", "highlight",
                new[] { "HighlightRadius", "HighlightIntensity", "HighlightUseCustomColor", "HighlightColor" }),
            (DialogueTextEffect.Crawl, "Crawl", "crawl", new[] { "CrawlAmount", "CrawlRate" }),
            (DialogueTextEffect.Rotation, "Rotation", "rotate", new[] { "RotationDegrees" }),
            (DialogueTextEffect.Rainbow, "Rainbow", "rainbow",
                new[] { "RainbowRate", "RainbowHue", "RainbowSpacing", "RainbowSaturation", "RainbowBrightness" })
        };

        #endregion

        #region Methods

        #region Drawing

        /// <summary>Shows a foldout for each effect and its entry defaults.</summary>
        /// <param name="settings">Text effects in the entry draft.</param>
        internal static void Draw(SerializedProperty settings)
        {
            settings.isExpanded = StudioArrayGUI.Foldout(settings, new GUIContent("Text Effects", settings.tooltip));
            if (!settings.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            foreach ((DialogueTextEffect effect, string label, string _, string[] fields) in Effects)
                DefaultGroup(settings, effect.ToString(), label, fields);
            DefaultGroup(settings, "Tint", "Color", new[] { "DefaultColor" });
        }

        /// <summary>Draws the toggle and settings shared by the default and bare token.</summary>
        /// <param name="settings">Text effects in the entry draft.</param>
        /// <param name="toggleName">Field that enables the effect for the entire entry.</param>
        /// <param name="label">Effect group caption.</param>
        /// <param name="fields">Values used by this effect.</param>
        private static void DefaultGroup(SerializedProperty settings, string toggleName, string label, string[] fields)
        {
            SerializedProperty toggle = settings.FindPropertyRelative(toggleName);
            toggle.isExpanded = EditorGUILayout.Foldout(toggle.isExpanded, new GUIContent(label, toggle.tooltip), true);
            if (!toggle.isExpanded)
                return;
            using StudioIndentScope indent = new StudioIndentScope();
            HoverControls.Field(settings, toggleName, "Apply by Default");
            DrawValues(settings, fields);
        }

        /// <summary>Draws only the settings used by the current effect.</summary>
        /// <param name="values">Entry defaults or named preset being edited.</param>
        /// <param name="fields">Fields used by this effect.</param>
        internal static void DrawValues(SerializedProperty values, string[] fields)
        {
            foreach (string field in fields)
            {
                if (field == nameof(DialogueTextEffectValues.HighlightColor)
                    && !values.FindPropertyRelative(nameof(DialogueTextEffectValues.HighlightUseCustomColor)).boolValue)
                    continue;
                HoverControls.Field(values, field, field == nameof(DialogueTextEffectValues.HighlightUseCustomColor) ? "Use Custom Color" : null);
            }
        }

        #endregion

        #region Tokens

        /// <summary>Opens the token menu for the selected text or cursor position.</summary>
        /// <param name="text">Page where the chosen token will be inserted.</param>
        /// <param name="selection">Selection saved before the popup takes focus.</param>
        /// <param name="settings">Current draft with named colors and effect presets.</param>
        internal static void Tokens(SerializedProperty text, DialogueTextSelection selection, SerializedProperty settings)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            if (!GUI.Button(rect, new GUIContent("Insert Text Token", "Add an effect around the selection or at the text cursor. Use [[ to show an opening bracket."), EditorStyles.popup))
                return;
            UnityEngine.Object owner = text.serializedObject.targetObject;
            string path = text.propertyPath;
            Func<bool> guard = StudioFieldMenu.Guard(owner, path);
            DialogueTextSelection.Range range = selection.Capture(text);
            GenericMenu menu = new GenericMenu();

            SerializedProperty presets = settings.FindPropertyRelative("Presets");
            foreach ((DialogueTextEffect effect, string label, string token, string[] _) in Effects)
            {
                bool pause = effect == DialogueTextEffect.Pause;
                Add(label + "/Entry Settings", token, pause);
                foreach (DialogueNamedTextEffect preset in DialoguePaletteControls.Read<DialogueNamedTextEffect>(presets.FindPropertyRelative(effect.ToString())))
                    if (preset != null && DialogueNamedColors.ValidName(preset.Name))
                        Add(label + "/Presets/" + preset.Name, token + "=" + preset.Name, pause);
            }
            Add("Typewriter/Set Speed", "speed=25");
            Add("Rotation/Set Degrees", "rotate=15");
            Add("Pause/Set Seconds (Typewriter)", "pause=0.3", true);
            Add("Color/Entry Settings", "color");
            foreach (DialogueNamedColor color in DialoguePaletteControls.Read<DialogueNamedColor>(settings.FindPropertyRelative("Colors")))
                if (DialogueNamedColors.ValidName(color.Name))
                    Add("Color/Presets/" + color.Name, "color=" + color.Name);
            menu.AddItem(new GUIContent("Literal ["), false, () => Insert("[[", "", ""));
            menu.DropDown(rect);

            // Standalone tokens act at the cursor. Scoped tokens need a matching closing token.
            void Add(string label, string token, bool standalone = false)
            {
                int separator = token.IndexOf('=');
                string name = separator < 0 ? token : token.Substring(0, separator);
                menu.AddItem(new GUIContent(label), false, () => Insert("[" + token + "]",
                    standalone ? "" : "[/" + name + "]", standalone ? "" : "word"));
            }

            // Menus run after this GUI event, so check that the original draft and field are still open.
            void Insert(string opening, string closing, string example)
            {
                if (!guard())
                    return;
                using SerializedObject data = new SerializedObject(owner);
                selection.Insert(data.FindProperty(path), range, opening, closing, example);
                data.ApplyModifiedProperties();
                StudioFieldMenu.Notify(owner);
            }
        }

        #endregion

        #endregion
    }
}
