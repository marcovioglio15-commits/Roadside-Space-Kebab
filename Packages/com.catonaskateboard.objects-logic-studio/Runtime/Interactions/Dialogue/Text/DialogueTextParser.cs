using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Reads dialogue effect tags before TextMeshPro lays out the page.</summary>
    internal static class DialogueTextParser
    {
        #region Types

        /// <summary>Saves the style to restore when a nested tag closes.</summary>
        private readonly struct Scope
        {
            internal readonly string Name;
            internal readonly DialogueGlyphStyle Style;

            #region Methods

            /// <summary>Saves an opening tag and the style active before it.</summary>
            /// <param name="name">Tag name to match when it closes.</param>
            /// <param name="style">Style to restore after that close.</param>
            internal Scope(string name, DialogueGlyphStyle style)
            {
                Name = name;
                Style = style;
            }

            #endregion
        }

        #endregion

        #region Methods

        #region Parsing

        /// <summary>Removes dialogue effect tags and saves the active style for each character.</summary>
        /// <param name="source">Page text with its optional effect tags.</param>
        /// <param name="settings">Defaults and named colors for this entry.</param>
        /// <param name="document">Parsed text and styles, or null on error.</param>
        /// <param name="warning">First tag to fix, or an empty string on success.</param>
        /// <returns>True if all effect tags and arguments are valid.</returns>
        internal static bool TryParse(string source, DialogueTextSettings settings, out DialogueTextDocument document, out string warning)
        {
            document = null;
            warning = string.Empty;
            StringBuilder text = new StringBuilder(source.Length);
            List<DialogueGlyphStyle> styles = new List<DialogueGlyphStyle>(source.Length);
            Stack<Scope> scopes = new Stack<Scope>();
            DialogueGlyphStyle current = new DialogueGlyphStyle { Speed = settings.LettersPerSecond, Slam = settings.Slam };
            float pause = 0f;
            int rotationGroup = 0;
            // Save plain characters for layout. Tags change the style of the text that follows.
            for (int index = 0; index < source.Length; index++)
            {
                char character = source[index];
                if (character == '[' && index + 1 < source.Length && source[index + 1] == '[')
                    index++;
                else if (character == '[')
                {
                    int end = source.IndexOf(']', index + 1);
                    if (end < 0)
                    {
                        warning = "Close text tokens with ]. Use [[ for a literal opening bracket.";
                        return false;
                    }
                    string token = source.Substring(index + 1, end - index - 1);
                    if (!Apply(token, settings, scopes, ref current, ref pause, ref rotationGroup, out warning))
                        return false;
                    index = end;
                    continue;
                }
                current.Pause = pause;
                styles.Add(current);
                text.Append(character);
                pause = 0f;
            }
            warning = scopes.Count > 0 ? "Close the " + scopes.Peek().Name + " text token before the page ends." : string.Empty;
            if (warning.Length > 0)
                return false;
            document = new DialogueTextDocument(text.ToString(), styles.ToArray());
            return true;
        }

        /// <summary>Applies an opening tag or restores the previous style when a tag closes.</summary>
        /// <param name="token">Contents between brackets.</param>
        /// <param name="settings">Palette and default rotation of this entry.</param>
        /// <param name="scopes">Open tags and the styles they replaced.</param>
        /// <param name="current">Style used by the next character.</param>
        /// <param name="pause">Additional delay for the next character.</param>
        /// <param name="rotationGroup">Counter used to group letters inside each rotate tag.</param>
        /// <param name="warning">Problem with the tag when the method returns false.</param>
        /// <returns>True if the tag can be applied or closed.</returns>
        private static bool Apply(string token, DialogueTextSettings settings, Stack<Scope> scopes, ref DialogueGlyphStyle current,
            ref float pause, ref int rotationGroup, out string warning)
        {
            warning = "Unknown text token [" + token + "].";
            if (token.StartsWith("/", StringComparison.Ordinal))
            {
                if (scopes.Count == 0 || scopes.Peek().Name != token.Substring(1))
                {
                    warning = "Close text tokens in reverse opening order.";
                    return false;
                }
                current = scopes.Pop().Style;
                return true;
            }
            int separator = token.IndexOf('=');
            string name = separator < 0 ? token : token.Substring(0, separator);
            string argument = separator < 0 ? string.Empty : token.Substring(separator + 1);
            // Change a copy so closing the tag can restore the full previous style.
            DialogueGlyphStyle next = current;
            switch (name)
            {
                case "shake":
                    next.Shake = true;
                    break;
                case "wave":
                    next.Wave = true;
                    break;
                case "slam":
                    next.Slam = true;
                    break;
                case "rainbow":
                    next.Rainbow = true;
                    break;
                case "color":
                    if (!DialogueNamedColors.TryFind(settings.Colors, argument, out next.Color))
                    {
                        warning = "Choose a named color from Text Colors: " + argument;
                        return false;
                    }
                    next.Colored = true;
                    break;
                case "rotate":
                    float degrees = settings.RotationDegrees;
                    if (separator >= 0 && (!float.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out degrees)
                        || !float.IsFinite(degrees) || degrees < -180f || degrees > 180f))
                    {
                        warning = "Rotation needs degrees between -180 and 180. Use a decimal point.";
                        return false;
                    }
                    next.Rotation += degrees;
                    next.RotationGroup = ++rotationGroup;
                    break;
                case "speed":
                case "pause":
                    if (!float.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                        || !float.IsFinite(number) || number < 0f || name == "speed" && number <= 0f)
                    {
                        warning = "Speed needs a positive number. Pause needs nonnegative seconds. Use a decimal point.";
                        return false;
                    }
                    // A pause affects the next character and has no closing tag.
                    if (name == "pause")
                    {
                        pause += number;
                        return true;
                    }
                    next.Speed = number;
                    break;
                default:
                    return false;
            }
            if (separator >= 0 && name is not ("color" or "speed" or "rotate"))
                return false;
            scopes.Push(new Scope(name, current));
            current = next;
            return true;
        }

        #endregion

        #endregion
    }
}
