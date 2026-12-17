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
        /// <param name="settings">Defaults and named presets for this entry.</param>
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
            DialogueGlyphStyle current = new DialogueGlyphStyle
            {
                Typewriter = settings.Typewriter, Speed = settings.LettersPerSecond, PunctuationPause = settings.PunctuationPause,
                Slam = settings.Slam ? settings : null, Shake = settings.Shake ? settings : null, Wave = settings.Wave ? settings : null,
                Jumpy = settings.Jumpy ? settings : null, Tremble = settings.Tremble ? settings : null,
                Glitch = settings.Glitch ? settings : null, Ghost = settings.Ghost ? settings : null,
                Highlight = settings.Highlight ? settings : null, Crawl = settings.Crawl ? settings : null,
                Rainbow = settings.Rainbow ? settings : null, Rotation = settings.Rotation ? settings.RotationDegrees : 0f,
                Colored = settings.Tint, Color = settings.DefaultColor
            };
            float pause = 0f;
            float typingPause = 0f;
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
                    if (!Apply(token, settings, scopes, ref current, ref pause, ref typingPause, ref rotationGroup, out warning))
                        return false;
                    index = end;
                    continue;
                }
                current.Pause = pause;
                current.TypingPause = typingPause;
                styles.Add(current);
                text.Append(character);
                pause = typingPause = 0f;
            }
            warning = scopes.Count > 0 ? "Close the " + scopes.Peek().Name + " text token before the page ends." : string.Empty;
            if (warning.Length > 0)
                return false;
            document = new DialogueTextDocument(text.ToString(), styles.ToArray());
            return true;
        }

        /// <summary>Applies an opening tag or restores the previous style when a tag closes.</summary>
        /// <param name="token">Contents between brackets.</param>
        /// <param name="settings">Default effects and names available to this entry.</param>
        /// <param name="scopes">Open tags and the styles they replaced.</param>
        /// <param name="current">Style used by the next character.</param>
        /// <param name="pause">Additional delay for the next character.</param>
        /// <param name="typingPause">Legacy numeric pause that requires typewriter playback.</param>
        /// <param name="rotationGroup">Counter used to group letters inside each rotate tag.</param>
        /// <param name="warning">Problem with the tag when the method returns false.</param>
        /// <returns>True if the tag can be applied or closed.</returns>
        private static bool Apply(string token, DialogueTextSettings settings, Stack<Scope> scopes, ref DialogueGlyphStyle current,
            ref float pause, ref float typingPause, ref int rotationGroup, out string warning)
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
                case "color":
                    if (separator >= 0 && !DialogueNamedColors.TryFind(settings.Colors, argument, out next.Color))
                    {
                        warning = "Choose a named color from Text Effect Presets: " + argument;
                        return false;
                    }
                    if (separator < 0)
                        next.Color = settings.DefaultColor;
                    next.Colored = true;
                    if (!next.RainbowTagged)
                        next.Rainbow = null;
                    break;
                case "speed":
                    if (!Number(argument, out float speed) || !InteractionValues.Positive(speed))
                    {
                        warning = "Speed needs a positive number. Use a decimal point.";
                        return false;
                    }
                    next.Speed = speed;
                    break;
                default:
                    if (!ApplyEffect(name, separator >= 0 ? argument : null, settings, ref next, ref pause, ref typingPause,
                        ref rotationGroup, out warning))
                        return false;
                    if (name == "pause")
                        return true;
                    break;
            }
            scopes.Push(new Scope(name, current));
            current = next;
            return true;
        }

        /// <summary>Applies an effect's default values, named preset or supported numeric argument.</summary>
        /// <param name="name">Effect token before the equals sign.</param>
        /// <param name="argument">Settings name or number, or null for a bare token.</param>
        /// <param name="settings">Entry defaults and presets.</param>
        /// <param name="style">Style to update for a scoped effect.</param>
        /// <param name="pause">Standalone delay for the next character.</param>
        /// <param name="typingPause">Numeric delay that applies only during typing.</param>
        /// <param name="rotationGroup">Counter for separate rotation spans.</param>
        /// <param name="warning">Problem with the token if it cannot be applied.</param>
        /// <returns>True when the token is valid.</returns>
        private static bool ApplyEffect(string name, string argument, DialogueTextSettings settings, ref DialogueGlyphStyle style,
            ref float pause, ref float typingPause, ref int rotationGroup, out string warning)
        {
            DialogueTextEffect? category = name switch
            {
                "typewriter" => DialogueTextEffect.Typewriter,
                "slam" => DialogueTextEffect.Slam,
                "shake" => DialogueTextEffect.Shake,
                "wave" => DialogueTextEffect.Wave,
                "jumpy" => DialogueTextEffect.Jumpy,
                "tremble" => DialogueTextEffect.Tremble,
                "glitch" => DialogueTextEffect.Glitch,
                "ghost" => DialogueTextEffect.Ghost,
                "highlight" => DialogueTextEffect.Highlight,
                "crawl" => DialogueTextEffect.Crawl,
                "rainbow" => DialogueTextEffect.Rainbow,
                "rotate" => DialogueTextEffect.Rotation,
                "pause" => DialogueTextEffect.Pause,
                _ => null
            };
            warning = string.Empty;
            if (category is not DialogueTextEffect effect)
            {
                warning = "Unknown text token [" + name + "].";
                return false;
            }

            // Numeric rotation and pause tokens already exist in saved dialogue pages.
            if (argument != null && (effect is DialogueTextEffect.Rotation or DialogueTextEffect.Pause)
                && Number(argument, out float amount))
            {
                if (effect == DialogueTextEffect.Rotation && float.IsFinite(amount) && amount >= -180f && amount <= 180f)
                {
                    Rotate(ref style, ref rotationGroup, amount);
                    return true;
                }
                if (effect == DialogueTextEffect.Pause && amount >= 0f && float.IsFinite(typingPause + amount))
                {
                    typingPause += amount;
                    return true;
                }
                warning = "Rotation needs degrees from -180 to 180 and pauses need finite, nonnegative seconds.";
                return false;
            }

            DialogueTextEffectValues values = argument == null ? settings : settings.Presets?.Find(effect, argument);
            if (values == null)
            {
                warning = "Choose a named " + effect + " preset from Text Effect Presets: " + argument;
                return false;
            }
            switch (effect)
            {
                case DialogueTextEffect.Typewriter:
                    style.Typewriter = true;
                    style.Speed = values.LettersPerSecond;
                    style.PunctuationPause = values.PunctuationPause;
                    break;
                case DialogueTextEffect.Slam:
                    style.Slam = values;
                    break;
                case DialogueTextEffect.Shake:
                    style.Shake = values;
                    break;
                case DialogueTextEffect.Wave:
                    style.Wave = values;
                    break;
                case DialogueTextEffect.Jumpy:
                    style.Jumpy = values;
                    break;
                case DialogueTextEffect.Tremble:
                    style.Tremble = values;
                    break;
                case DialogueTextEffect.Glitch:
                    style.Glitch = values;
                    break;
                case DialogueTextEffect.Ghost:
                    style.Ghost = values;
                    break;
                case DialogueTextEffect.Highlight:
                    style.Highlight = values;
                    break;
                case DialogueTextEffect.Crawl:
                    style.Crawl = values;
                    break;
                case DialogueTextEffect.Rainbow:
                    style.Rainbow = values;
                    style.RainbowTagged = true;
                    break;
                case DialogueTextEffect.Rotation:
                    Rotate(ref style, ref rotationGroup, values.RotationDegrees);
                    break;
                case DialogueTextEffect.Pause:
                    pause += values.PauseDuration;
                    break;
            }
            return true;
        }

        /// <summary>Starts a rotation span. A nested rotation adds its angle to the active span.</summary>
        /// <param name="style">Style that will be applied to the span.</param>
        /// <param name="rotationGroup">Counter that keeps each rotation span together.</param>
        /// <param name="degrees">Counterclockwise angle in degrees.</param>
        private static void Rotate(ref DialogueGlyphStyle style, ref int rotationGroup, float degrees)
        {
            style.Rotation = style.RotationGroup == 0 ? degrees : style.Rotation + degrees;
            style.RotationGroup = ++rotationGroup;
        }

        /// <summary>Reads an explicit token number using a decimal point.</summary>
        /// <param name="argument">Text after the equals sign.</param>
        /// <param name="value">Parsed number if the argument is numeric.</param>
        /// <returns>True when the argument is numeric.</returns>
        private static bool Number(string argument, out float value) =>
            float.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        #endregion

        #endregion
    }
}
