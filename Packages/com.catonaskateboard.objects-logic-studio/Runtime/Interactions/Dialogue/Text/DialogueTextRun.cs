using System;
using TMPro;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Types and animates a dialogue page on its TextMeshPro mesh.</summary>
    internal sealed class DialogueTextRun
    {
        #region Types

        /// <summary>Stores timing, style and mesh position for one character.</summary>
        private struct Glyph
        {
            internal DialogueGlyphStyle Style;
            internal int Material;
            internal int Vertex;
            internal float Time;
            internal float Height;
            internal bool Visible;
            internal bool Character;
        }

        #endregion

        #region State

        private TMP_Text text;
        private readonly DialogueRotationLayout rotation = new DialogueRotationLayout();
        private DialogueTextDocument document;
        private DialogueTextSettings settings;
        private Glyph[] glyphs = Array.Empty<Glyph>();
        private Vector3[][] vertices = Array.Empty<Vector3[]>();
        private Color32[][] colors = Array.Empty<Color32[]>();
        private int count;
        private int revealed;
        private float started;
        private float offset;
        private float frozen;
        private float revealEnd;
        private float arrivalEnd;
        private bool motion;
        private bool playing;

        #endregion

        #region Properties

        /// <summary>Elapsed game time for this page, including any saved time from before an interruption.</summary>
        internal float Elapsed => playing ? Time.time - started + offset : frozen;
        /// <summary>Number of visible letters and punctuation marks shown so far. The voice uses this count.</summary>
        internal int PrintedCharacters { get; private set; }
        /// <summary>True when the page types a span or waits before revealing text.</summary>
        internal bool HasTimedReveal { get; private set; }
        /// <summary>True while playback still has characters to show.</summary>
        internal bool IsRevealing => playing && revealed < count;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Parses and lays out a page, then starts or resumes its reveal.</summary>
        /// <param name="target">TextMeshPro object that shows the page.</param>
        /// <param name="line">Page text with any effect tags.</param>
        /// <param name="configuration">Typing and effect settings from the entry.</param>
        /// <param name="elapsed">Saved game time for a resumed page, or zero for a fresh page.</param>
        internal void Begin(TMP_Text target, DialogueLine line, DialogueTextSettings configuration, float elapsed)
        {
            Stop();
            if (!DialogueTextParser.TryParse(line.Text, configuration, out document, out string warning))
            {
                Debug.LogWarning(warning, target);
                return;
            }
            text = target;
            settings = configuration;
            started = Time.time;
            offset = elapsed;
            playing = true;
            text.text = document.Text;
            text.maxVisibleCharacters = int.MaxValue;
            // Lay out all the text once so words stay put as letters appear.
            text.ForceMeshUpdate(true, true);
            Capture(text.textInfo);
            text.OnPreRenderText += Regenerated;
            Apply(Elapsed);
            Upload();
        }

        /// <summary>Freezes typing and effects so the page can resume from the same time.</summary>
        internal void Pause()
        {
            frozen = Elapsed;
            playing = false;
        }

        /// <summary>Detaches the mesh callback before the HUD uses the text object again.</summary>
        internal void Stop()
        {
            if (text != null)
                text.OnPreRenderText -= Regenerated;
            text = null;
            playing = false;
            PrintedCharacters = revealed = count = 0;
            HasTimedReveal = false;
        }

        /// <summary>Shows all remaining letters and finishes their drop animation.</summary>
        /// <returns>True when an advance press finished this page's reveal.</returns>
        internal bool RevealAll()
        {
            float elapsed = Elapsed;
            float end = Mathf.Max(revealEnd, arrivalEnd);
            if (text == null || elapsed >= end)
                return false;
            offset += end - elapsed;
            Apply(Elapsed);
            Upload();
            return true;
        }

        #endregion

        #region Layout

        /// <summary>Reapplies the current reveal after TextMeshPro rebuilds the layout.</summary>
        /// <param name="info">Updated full-page layout.</param>
        private void Regenerated(TMP_TextInfo info)
        {
            Capture(info);
            Apply(Elapsed);
        }

        /// <summary>Saves the base mesh and works out when each character should appear.</summary>
        /// <param name="info">Full TextMeshPro layout before letter effects.</param>
        private void Capture(TMP_TextInfo info)
        {
            count = info.characterCount;
            PrintedCharacters = revealed = 0;
            if (glyphs.Length < count)
                glyphs = new Glyph[count];
            if (vertices.Length < info.materialCount)
            {
                Array.Resize(ref vertices, info.materialCount);
                Array.Resize(ref colors, info.materialCount);
            }
            // Reuse the saved mesh arrays until a page needs more space.
            for (int material = 0; material < info.materialCount; material++)
            {
                TMP_MeshInfo mesh = info.meshInfo[material];
                if (vertices[material] == null || vertices[material].Length < mesh.vertices.Length)
                {
                    vertices[material] = new Vector3[mesh.vertices.Length];
                    colors[material] = new Color32[mesh.colors32.Length];
                }
                Array.Copy(mesh.vertices, vertices[material], mesh.vertices.Length);
                Array.Copy(mesh.colors32, colors[material], mesh.colors32.Length);
            }
            float time = settings.Pause ? settings.PauseDuration : 0f;
            rotation.Apply(info, document, vertices);
            int previousSource = 0;
            motion = false;
            HasTimedReveal = false;
            revealEnd = arrivalEnd = 0f;
            // Use each TextMeshPro character's source index to find its tags.
            for (int index = 0; index < count; index++)
            {
                TMP_CharacterInfo character = info.characterInfo[index];
                int source = character.index;
                DialogueGlyphStyle style = document.Styles[source];
                // Include pause tokens that fell inside rich-text markup before this letter.
                for (int marker = previousSource; marker <= source; marker++)
                {
                    DialogueGlyphStyle markerStyle = document.Styles[marker];
                    time += markerStyle.Pause + (style.Typewriter ? markerStyle.TypingPause : 0f);
                }
                previousSource = source + 1;
                Glyph glyph = new Glyph { Style = style, Material = character.materialReferenceIndex, Vertex = character.vertexIndex,
                    Visible = character.isVisible, Character = character.elementType == TMP_TextElementType.Character,
                    Time = time, Height = Mathf.Max(0.001f, character.ascender - character.descender) };
                glyphs[index] = glyph;
                HasTimedReveal |= style.Typewriter || time > 0f;
                revealEnd = glyph.Time;
                if (glyph.Visible)
                {
                    motion |= style.Shake != null || style.Wave != null || style.Rainbow != null;
                    if (style.Slam != null)
                        arrivalEnd = Mathf.Max(arrivalEnd, glyph.Time + style.Slam.SlamDuration);
                }
                if (style.Typewriter)
                {
                    time += 1f / style.Speed;
                    if (character.character is '.' or ',' or '!' or '?' or ':' or ';')
                        time += style.PunctuationPause;
                }
            }
        }

        #endregion

        #region Animation

        /// <summary>Updates the mesh while typing, letter drops or moving effects are active.</summary>
        internal void Tick()
        {
            if (!playing || text == null || Time.deltaTime <= 0f)
                return;
            float elapsed = Elapsed;
            if (!motion && elapsed > Mathf.Max(revealEnd, arrivalEnd) + Time.deltaTime)
                return;
            Apply(elapsed);
            Upload();
        }

        /// <summary>Applies this frame's visibility, motion and color to each visible glyph.</summary>
        /// <param name="elapsed">Current game time elapsed on the page.</param>
        private void Apply(float elapsed)
        {
            // Count each newly revealed character once for the voice.
            while (revealed < count && elapsed >= glyphs[revealed].Time)
            {
                if (glyphs[revealed].Visible && glyphs[revealed].Character)
                    PrintedCharacters++;
                revealed++;
            }
            // Start each glyph from its saved mesh to avoid accumulating changes.
            for (int index = 0; index < count; index++)
            {
                Glyph glyph = glyphs[index];
                if (!glyph.Visible)
                    continue;
                TMP_MeshInfo mesh = text.textInfo.meshInfo[glyph.Material];
                Vector3 center = (vertices[glyph.Material][glyph.Vertex] + vertices[glyph.Material][glyph.Vertex + 2]) * 0.5f;
                Vector3 displacement = Vector3.zero;
                float scale = 1f;
                if (glyph.Style.Slam is DialogueTextEffectValues slam)
                {
                    float progress = Mathf.Clamp01((elapsed - glyph.Time) / slam.SlamDuration);
                    float remaining = (1f - progress) * (1f - progress) * (1f - progress);
                    scale += (slam.SlamScale - 1f) * remaining - Mathf.Sin(progress * Mathf.PI) * slam.SlamOvershoot;
                    displacement.y += glyph.Height * slam.SlamHeight * remaining;
                }
                if (glyph.Style.Shake is DialogueTextEffectValues shake)
                {
                    float phase = Mathf.Floor(elapsed * shake.ShakeRate) + index * 31f;
                    displacement += new Vector3(Noise(phase), Noise(phase + 37f)) * (glyph.Height * shake.ShakeAmount);
                }
                if (glyph.Style.Wave is DialogueTextEffectValues wave)
                    displacement.y += Mathf.Sin(elapsed * wave.WaveRate * Mathf.PI * 2f + index * wave.WaveSpacing) * glyph.Height * wave.WaveAmount;
                DialogueTextEffectValues rainbow = glyph.Style.Rainbow;
                bool colored = glyph.Style.Colored || rainbow != null;
                Color32 tint = rainbow != null
                    ? Color.HSVToRGB(Mathf.Repeat(rainbow.RainbowHue + elapsed * rainbow.RainbowRate + index * rainbow.RainbowSpacing, 1f),
                        rainbow.RainbowSaturation, rainbow.RainbowBrightness)
                    : glyph.Style.Color;
                // Hide unrevealed letters by setting their opacity to zero.
                for (int corner = 0; corner < 4; corner++)
                {
                    int vertex = glyph.Vertex + corner;
                    mesh.vertices[vertex] = center + (vertices[glyph.Material][vertex] - center) * scale + displacement;
                    Color32 original = colors[glyph.Material][vertex];
                    Color32 color = colored ? tint : original;
                    color.a = elapsed < glyph.Time ? (byte)0 : colored
                        ? (byte)(original.a * color.a / 255) : original.a;
                    mesh.colors32[vertex] = color;
                }
            }
        }

        /// <summary>Produces a repeatable shake offset without using gameplay randomness.</summary>
        /// <param name="phase">Shake step for this letter.</param>
        /// <returns>Offset between minus one and one.</returns>
        private static float Noise(float phase)
        {
            return Mathf.Repeat(Mathf.Sin(phase * 12.9898f) * 43758.5453f, 1f) * 2f - 1f;
        }

        /// <summary>Sends the updated vertices and colors to TextMeshPro without rebuilding the layout.</summary>
        private void Upload()
        {
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        #endregion

        #endregion
    }
}
