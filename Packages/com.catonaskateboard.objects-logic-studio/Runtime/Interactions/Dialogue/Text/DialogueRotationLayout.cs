using System;
using TMPro;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Turns tagged text and makes room for it on each line.</summary>
    internal sealed class DialogueRotationLayout
    {
        #region State

        private float[] tops = Array.Empty<float>();
        private float[] bottoms = Array.Empty<float>();
        private float[] shifts = Array.Empty<float>();

        #endregion

        #region Methods

        #region Layout

        /// <summary>Applies rotation to the base mesh before typing or animated effects change it.</summary>
        /// <param name="info">TextMeshPro character and line layout.</param>
        /// <param name="document">Parsed page with styles for tagged text.</param>
        /// <param name="vertices">Saved mesh vertices that receive the adjusted layout.</param>
        internal void Apply(TMP_TextInfo info, DialogueTextDocument document, Vector3[][] vertices)
        {
            if (info.characterCount == 0 || info.lineCount == 0
                || !Array.Exists(document.Styles, style => style.Rotation != 0f))
                return;
            if (tops.Length < info.lineCount)
            {
                tops = new float[info.lineCount];
                bottoms = new float[info.lineCount];
                shifts = new float[info.lineCount];
            }
            // Use the original line bounds as the starting height.
            for (int line = 0; line < info.lineCount; line++)
            {
                tops[line] = info.lineInfo[line].ascender;
                bottoms[line] = info.lineInfo[line].descender;
            }
            for (int index = 0; index < info.characterCount;)
            {
                TMP_CharacterInfo character = info.characterInfo[index];
                DialogueGlyphStyle style = document.Styles[character.index];
                if (style.Rotation == 0f)
                {
                    index++;
                    continue;
                }
                int end = index + 1;
                // Rotate each part separately when a tag wraps across lines.
                while (end < info.characterCount && info.characterInfo[end].lineNumber == character.lineNumber
                    && document.Styles[info.characterInfo[end].index].RotationGroup == style.RotationGroup)
                    end++;
                Rotate(info, vertices, index, end, style.Rotation);
                index = end;
            }
            // Measure every visible glyph, including padding on unrotated text.
            for (int index = 0; index < info.characterCount; index++)
            {
                TMP_CharacterInfo character = info.characterInfo[index];
                if (!character.isVisible)
                    continue;
                Vector3[] mesh = vertices[character.materialReferenceIndex];
                for (int corner = 0; corner < 4; corner++)
                {
                    tops[character.lineNumber] = Mathf.Max(tops[character.lineNumber], mesh[character.vertexIndex + corner].y);
                    bottoms[character.lineNumber] = Mathf.Min(bottoms[character.lineNumber], mesh[character.vertexIndex + corner].y);
                }
            }
            shifts[0] = Mathf.Min(0f, info.lineInfo[0].ascender - tops[0]);
            // Move later lines down when rotated text would overlap them.
            for (int line = 1; line < info.lineCount; line++)
            {
                float gap = Mathf.Max(0f, info.lineInfo[line - 1].descender - info.lineInfo[line].ascender);
                shifts[line] = Mathf.Min(shifts[line - 1], bottoms[line - 1] + shifts[line - 1] - gap - tops[line]);
            }
            // Apply one vertical shift to every glyph on the same line.
            for (int index = 0; index < info.characterCount; index++)
            {
                TMP_CharacterInfo character = info.characterInfo[index];
                if (!character.isVisible)
                    continue;
                Vector3[] mesh = vertices[character.materialReferenceIndex];
                for (int corner = 0; corner < 4; corner++)
                    mesh[character.vertexIndex + corner].y += shifts[character.lineNumber];
            }
        }

        /// <summary>Rotates the whole tagged part of a line around the center of its visible glyphs.</summary>
        /// <param name="info">TextMeshPro character layout.</param>
        /// <param name="vertices">Saved mesh vertices to rotate.</param>
        /// <param name="start">First character in the tagged fragment.</param>
        /// <param name="end">First character after the fragment.</param>
        /// <param name="degrees">Counterclockwise angle in degrees.</param>
        private static void Rotate(TMP_TextInfo info, Vector3[][] vertices, int start, int end, float degrees)
        {
            Vector3 minimum = new Vector3(float.PositiveInfinity, float.PositiveInfinity);
            Vector3 maximum = new Vector3(float.NegativeInfinity, float.NegativeInfinity);
            bool visible = false;
            // Measure the shared center using visible glyphs only.
            for (int index = start; index < end; index++)
            {
                TMP_CharacterInfo character = info.characterInfo[index];
                if (!character.isVisible)
                    continue;
                visible = true;
                Vector3[] mesh = vertices[character.materialReferenceIndex];
                for (int corner = 0; corner < 4; corner++)
                {
                    minimum = Vector3.Min(minimum, mesh[character.vertexIndex + corner]);
                    maximum = Vector3.Max(maximum, mesh[character.vertexIndex + corner]);
                }
            }
            if (!visible)
                return;
            Vector3 center = (minimum + maximum) * 0.5f;
            Quaternion rotation = Quaternion.Euler(0f, 0f, degrees);
            // Rotate all glyphs around the same point.
            for (int index = start; index < end; index++)
            {
                TMP_CharacterInfo character = info.characterInfo[index];
                if (!character.isVisible)
                    continue;
                Vector3[] mesh = vertices[character.materialReferenceIndex];
                for (int corner = 0; corner < 4; corner++)
                {
                    int vertex = character.vertexIndex + corner;
                    mesh[vertex] = center + rotation * (mesh[vertex] - center);
                }
            }
        }

        #endregion

        #endregion
    }
}
