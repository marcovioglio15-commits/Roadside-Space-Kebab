using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Swaps glitch letters on their font atlas while keeping their original quads.</summary>
    internal sealed class DialogueGlyphSubstitution
    {
        #region Types

        /// <summary>Stores an available glyph and its rectangle on the font atlas.</summary>
        internal readonly struct Choice
        {
            internal readonly uint GlyphIndex;
            internal readonly Vector4 Uvs;

            #region Methods

            /// <summary>Stores a replacement glyph with its normalized atlas coordinates.</summary>
            /// <param name="glyphIndex">Glyph index in the font.</param>
            /// <param name="uvs">Left, bottom, right and top in atlas coordinates.</param>
            internal Choice(uint glyphIndex, Vector4 uvs)
            {
                GlyphIndex = glyphIndex;
                Uvs = uvs;
            }

            #endregion
        }

        /// <summary>Keeps the atlas choices and original coordinates for one glitch letter.</summary>
        internal struct Slot
        {
            internal Choice[] Choices;
            internal Vector4 Original;
            internal Vector4 Padding;
            internal uint GlyphIndex;
            internal int Displayed;
        }

        #endregion

        #region State

        private const string Uppercase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string Lowercase = "abcdefghijklmnopqrstuvwxyz";
        private const int MinimumChoices = 3;

        private readonly HashSet<(TMP_FontAsset Font, bool Lowercase)> preparedFonts = new HashSet<(TMP_FontAsset Font, bool Lowercase)>();
        private readonly Dictionary<(TMP_FontAsset Font, int Atlas, bool Lowercase), Choice[]> choices =
            new Dictionary<(TMP_FontAsset Font, int Atlas, bool Lowercase), Choice[]>();

        #endregion

        #region Methods

        #region Layout

        /// <summary>Clears the font and atlas lookups before a new page starts.</summary>
        internal void Reset()
        {
            preparedFonts.Clear();
            choices.Clear();
        }

        /// <summary>Saves the glyph's atlas coordinates and finds replacements in the same font and atlas page.</summary>
        /// <param name="character">Character laid out by TextMeshPro.</param>
        /// <param name="mesh">Material mesh containing the original glyph quad.</param>
        /// <returns>Substitution slot, or an empty slot when the glyph has no replacement.</returns>
        internal Slot Capture(TMP_CharacterInfo character, TMP_MeshInfo mesh)
        {
            TMP_FontAsset font = character.fontAsset;
            if (character.elementType != TMP_TextElementType.Character || !char.IsLetter(character.character)
                || font == null || character.textElement?.glyph is not Glyph glyph)
                return default;
            Choice[] available = GetChoices(font, glyph.atlasIndex, char.IsLower(character.character));
            if (available.Length == 0 || available.Length == 1 && available[0].GlyphIndex == glyph.index)
                return default;

            Vector4 bottomLeft = mesh.uvs0[character.vertexIndex];
            Vector4 topRight = mesh.uvs0[character.vertexIndex + 2];
            Vector4 original = new Vector4(bottomLeft.x, bottomLeft.y, topRight.x, topRight.y);
            return new Slot { Choices = available, GlyphIndex = glyph.index, Original = original, Padding = original - AtlasUvs(font, glyph) };
        }

        /// <summary>Prepares case-matched glyphs once per font and shares the available choices across the page.</summary>
        /// <param name="font">Font used to render the original letter.</param>
        /// <param name="atlas">Atlas page used by the original letter's material.</param>
        /// <param name="lowercase">Whether to use lowercase replacements.</param>
        /// <returns>Available atlas glyphs in the requested case.</returns>
        private Choice[] GetChoices(TMP_FontAsset font, int atlas, bool lowercase)
        {
            if (choices.TryGetValue((font, atlas, lowercase), out Choice[] cached))
                return cached;
            List<Choice> available = new List<Choice>();
            HashSet<uint> indices = new HashSet<uint>();
            string alphabet = lowercase ? Lowercase : Uppercase;
            CollectChoices(font, atlas, alphabet, available, indices);
            if (available.Count < MinimumChoices && font.atlasPopulationMode != AtlasPopulationMode.Static && preparedFonts.Add((font, lowercase)))
            {
                // Fill sparse dynamic atlases with a small set for the requested case.
                string starter = lowercase ? "ekmrxz" : "EKMRXZ";
                font.TryAddCharacters(starter);
                CollectChoices(font, atlas, starter, available, indices);
            }
            cached = available.ToArray();
            choices.Add((font, atlas, lowercase), cached);
            return cached;
        }

        /// <summary>Adds distinct letters already available in a font atlas page.</summary>
        /// <param name="font">Font used for the replacements.</param>
        /// <param name="atlas">Atlas page used by the original letter's material.</param>
        /// <param name="letters">Characters to look up in the font.</param>
        /// <param name="available">List of replacement glyphs to fill.</param>
        /// <param name="indices">Glyph indices already in the list.</param>
        private static void CollectChoices(TMP_FontAsset font, int atlas, string letters, List<Choice> available, HashSet<uint> indices)
        {
            Dictionary<uint, TMP_Character> characters = font.characterLookupTable;
            foreach (char letter in letters)
            {
                if (characters.TryGetValue(letter, out TMP_Character character) && character.glyph is Glyph glyph
                    && glyph.atlasIndex == atlas && glyph.glyphRect.width > 0 && glyph.glyphRect.height > 0 && indices.Add(glyph.index))
                    available.Add(new Choice(glyph.index, AtlasUvs(font, glyph)));
            }
        }

        /// <summary>Converts a font glyph's pixel rectangle into normalized coordinates on its atlas page.</summary>
        /// <param name="font">Font that owns the atlas.</param>
        /// <param name="glyph">Glyph to sample.</param>
        /// <returns>Left, bottom, right and top in atlas coordinates.</returns>
        private static Vector4 AtlasUvs(TMP_FontAsset font, Glyph glyph)
        {
            GlyphRect rect = glyph.glyphRect;
            float width = font.atlasWidth;
            float height = font.atlasHeight;
            return new Vector4(rect.x / width, rect.y / height, (rect.x + rect.width) / width, (rect.y + rect.height) / height);
        }

        #endregion

        #region Playback

        /// <summary>Updates the atlas coordinates for this flash or restores the original letter between flashes.</summary>
        /// <param name="slot">Atlas choices and last displayed glyph for this letter.</param>
        /// <param name="mesh">Material mesh that receives the coordinates.</param>
        /// <param name="vertex">First vertex of the original glyph quad.</param>
        /// <param name="settings">Chance and rate of the glitch effect.</param>
        /// <param name="index">Letter position within the page.</param>
        /// <param name="elapsed">Game time elapsed on the page.</param>
        /// <returns>True when the font atlas coordinates changed.</returns>
        internal static bool Apply(ref Slot slot, TMP_MeshInfo mesh, int vertex, DialogueTextEffectValues settings, int index, float elapsed)
        {
            if (slot.Choices == null)
                return false;
            float time = elapsed * settings.GlitchRate;
            int step = Mathf.FloorToInt(time);
            int display = time - step < 0.5f ? Select(slot, settings.GlitchAmount, step, index) : 0;
            if (display == slot.Displayed)
                return false;
            slot.Displayed = display;
            Vector4 uvs = display == 0 ? slot.Original : slot.Choices[display - 1].Uvs + slot.Padding;

            // Preserve the atlas page and distance-field scale in the other UV channels.
            mesh.uvs0[vertex].x = mesh.uvs0[vertex + 1].x = uvs.x;
            mesh.uvs0[vertex].y = mesh.uvs0[vertex + 3].y = uvs.y;
            mesh.uvs0[vertex + 2].x = mesh.uvs0[vertex + 3].x = uvs.z;
            mesh.uvs0[vertex + 1].y = mesh.uvs0[vertex + 2].y = uvs.w;
            return true;
        }

        /// <summary>Chooses a different letter for this step without using gameplay randomness.</summary>
        /// <param name="slot">Available replacements and the original glyph index.</param>
        /// <param name="chance">Chance that the letter flashes this step.</param>
        /// <param name="step">Current glitch step.</param>
        /// <param name="index">Letter position within the page.</param>
        /// <returns>One-based replacement index, or zero to display the original.</returns>
        private static int Select(in Slot slot, float chance, int step, int index)
        {
            uint hash = unchecked((uint)step * 0x9E3779B9u + (uint)index * 0x85EBCA6Bu + 1u);
            hash ^= hash >> 16;
            hash = unchecked(hash * 0x7FEB352Du);
            hash ^= hash >> 15;
            if ((hash & 0xFFFFu) * (1f / 65536f) >= chance)
                return 0;
            int choice = (int)((hash >> 16) % (uint)slot.Choices.Length);
            if (slot.Choices[choice].GlyphIndex == slot.GlyphIndex)
                choice = (choice + 1) % slot.Choices.Length;
            return choice + 1;
        }

        #endregion

        #endregion
    }
}
