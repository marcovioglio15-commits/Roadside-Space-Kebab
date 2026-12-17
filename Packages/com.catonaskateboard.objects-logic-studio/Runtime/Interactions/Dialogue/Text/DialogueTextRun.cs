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
            internal DialogueGlyphSubstitution.Slot Substitution;
            internal int Material;
            internal int Vertex;
            internal int Layer;
            internal float Time;
            internal float Height;
            internal bool Visible;
            internal bool Character;
        }

        #endregion

        #region State

        private TMP_Text text;
        private readonly Func<double> clock;
        private readonly DialogueRotationLayout rotation = new DialogueRotationLayout();
        private readonly DialogueGlyphLayers layers = new DialogueGlyphLayers();
        private readonly DialogueGlyphSubstitution substitution = new DialogueGlyphSubstitution();
        private DialogueTextDocument document;
        private DialogueTextSettings settings;
        private Glyph[] glyphs = Array.Empty<Glyph>();
        private Vector3[][] vertices = Array.Empty<Vector3[]>();
        private Color32[][] colors = Array.Empty<Color32[]>();
        private int count;
        private int revealed;
        private double started;
        private float offset;
        private float frozen;
        private float revealEnd;
        private float arrivalEnd;
        private float sampledElapsed;
        private bool motion;
        private bool playing;

        #endregion

        #region Properties

        /// <summary>Elapsed game time for this page, including any saved time from before an interruption.</summary>
        internal float Elapsed => playing ? (float)(Now - started) + offset : frozen;
        private double Now => clock == null ? Time.timeAsDouble : clock();
        /// <summary>Whether the page still has effects that change over time.</summary>
        internal bool IsAnimating => playing && (motion || sampledElapsed < Mathf.Max(revealEnd, arrivalEnd));
        /// <summary>Number of visible letters and punctuation marks shown so far. The voice uses this count.</summary>
        internal int PrintedCharacters { get; private set; }
        /// <summary>True when the page types a span or waits before revealing text.</summary>
        internal bool HasTimedReveal { get; private set; }
        /// <summary>True while playback still has characters to show.</summary>
        internal bool IsRevealing => playing && revealed < count;

        #endregion

        #region Methods

        #region Ownership

        /// <summary>Creates a page player using game time or an editor preview clock.</summary>
        /// <param name="clock">Optional time source in seconds. Null uses scaled game time.</param>
        internal DialogueTextRun(Func<double> clock = null)
        {
            this.clock = clock;
        }

        /// <summary>Parses and lays out a page, then starts or resumes its reveal.</summary>
        /// <param name="target">TextMeshPro object that shows the page.</param>
        /// <param name="line">Page text with any effect tags.</param>
        /// <param name="configuration">Typing and effect settings from the entry.</param>
        /// <param name="elapsed">Saved game time for a resumed page, or zero for a fresh page.</param>
        /// <param name="warning">First invalid token, or an empty string on success.</param>
        /// <returns>True when the page is ready to display.</returns>
        internal bool TryBegin(TMP_Text target, DialogueLine line, DialogueTextSettings configuration, float elapsed, out string warning)
        {
            Stop();
            if (!DialogueTextParser.TryParse(line.Text, configuration, out document, out warning))
                return false;
            text = target;
            settings = configuration;
            started = Now;
            offset = elapsed;
            playing = true;
            text.text = document.Text;
            text.maxVisibleCharacters = int.MaxValue;
            // Lay out all the text once so words stay put as letters appear.
            text.ForceMeshUpdate(true, true);
            bool uploadLayers = Capture(text.textInfo);
            text.OnPreRenderText += Regenerated;
            Upload(Apply(Elapsed), uploadLayers);
            return true;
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
            {
                text.OnPreRenderText -= Regenerated;
                layers.Restore(text.textInfo);
            }
            text = null;
            playing = false;
            substitution.Reset();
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
            Upload(Apply(Elapsed));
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
        /// <returns>True when the page added atlas coordinates for echo or halo geometry.</returns>
        private bool Capture(TMP_TextInfo info)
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
                if (vertices[material] == null || vertices[material].Length < mesh.vertexCount)
                {
                    vertices[material] = new Vector3[mesh.vertexCount];
                    colors[material] = new Color32[mesh.vertexCount];
                }
                Array.Copy(mesh.vertices, vertices[material], mesh.vertexCount);
                Array.Copy(mesh.colors32, colors[material], mesh.vertexCount);
            }
            float time = settings.Pause ? settings.PauseDuration : 0f;
            rotation.Apply(info, document, vertices);
            layers.Begin(info);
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
                    Time = time, Height = Mathf.Max(0.001f, character.ascender - character.descender), Layer = -1 };
                if (glyph.Visible && glyph.Character)
                {
                    glyph.Layer = layers.Reserve(glyph.Material, HasEcho(style), HasHalo(style));
                    if (style.Glitch is { GlitchAmount: > 0f })
                        glyph.Substitution = substitution.Capture(character, info.meshInfo[glyph.Material]);
                }
                glyphs[index] = glyph;
                HasTimedReveal |= style.Typewriter || time > 0f;
                revealEnd = glyph.Time;
                if (glyph.Visible)
                {
                    motion |= style.Shake != null || style.Wave != null || style.Rainbow != null || style.Jumpy != null
                        || glyph.Substitution.Choices != null || style.Ghost != null || style.Crawl != null || glyph.Layer >= 0 && HasEcho(style);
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
            if (!layers.Prepare(info))
                return false;
            for (int index = 0; index < count; index++)
            {
                Glyph glyph = glyphs[index];
                if (glyph.Layer >= 0)
                    DialogueGlyphLayers.CopyUvs(info.meshInfo[glyph.Material], glyph.Vertex, glyph.Layer, HasEcho(glyph.Style), HasHalo(glyph.Style));
            }
            return true;
        }

        #endregion

        #region Animation

        /// <summary>Updates the mesh while typing, letter drops or moving effects are active.</summary>
        /// <param name="delta">Seconds since the previous frame on the selected clock.</param>
        internal void Tick(float delta)
        {
            if (!IsAnimating || text == null || delta <= 0f)
                return;
            Upload(Apply(Elapsed));
        }

        /// <summary>Applies this frame's visibility, motion, color and atlas substitutions to each visible glyph.</summary>
        /// <param name="elapsed">Current game time elapsed on the page.</param>
        /// <returns>True when a glitch flash changed atlas coordinates.</returns>
        private bool Apply(float elapsed)
        {
            sampledElapsed = elapsed;
            bool atlasChanged = false;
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
                ref Glyph glyph = ref glyphs[index];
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
                float shear = ApplyMotion(glyph, index, elapsed, ref displacement);
                DialogueTextEffectValues rainbow = glyph.Style.Rainbow;
                bool colored = glyph.Style.Colored || rainbow != null;
                Color32 tint = rainbow != null
                    ? Color.HSVToRGB(Mathf.Repeat(rainbow.RainbowHue + elapsed * rainbow.RainbowRate + index * rainbow.RainbowSpacing, 1f),
                        rainbow.RainbowSaturation, rainbow.RainbowBrightness)
                    : glyph.Style.Color;
                // Hide unrevealed letters and inherit the page color's opacity before the ghost fade.
                bool visible = elapsed >= glyph.Time;
                float opacity = visible ? GhostOpacity(glyph.Style.Ghost, index, elapsed) : 0f;
                if (visible && DialogueGlyphSubstitution.Apply(ref glyph.Substitution, mesh, glyph.Vertex, glyph.Style.Glitch, index, elapsed))
                {
                    atlasChanged = true;
                    if (glyph.Layer >= 0)
                        DialogueGlyphLayers.CopyUvs(mesh, glyph.Vertex, glyph.Layer, HasEcho(glyph.Style), HasHalo(glyph.Style));
                }
                for (int corner = 0; corner < 4; corner++)
                {
                    int vertex = glyph.Vertex + corner;
                    Vector3 position = center + (vertices[glyph.Material][vertex] - center) * scale + displacement;
                    position.x += corner is 1 or 2 ? shear : -shear;
                    mesh.vertices[vertex] = position;
                    Color32 original = colors[glyph.Material][vertex];
                    Color32 color = colored ? tint : original;
                    color.a = (byte)((colored ? original.a * color.a / 255 : original.a) * opacity);
                    mesh.colors32[vertex] = color;
                }
                if (glyph.Layer >= 0)
                    DrawLayers(mesh, glyph, elapsed);
            }
            return atlasChanged;
        }

        /// <summary>Adds jumps and the traveling crawl to the letter's motion.</summary>
        /// <param name="glyph">Letter and its active effect settings.</param>
        /// <param name="index">Letter position within the page.</param>
        /// <param name="elapsed">Game time elapsed on the page.</param>
        /// <param name="displacement">Current offset to extend.</param>
        /// <returns>Horizontal shear for the corners of the letter.</returns>
        private static float ApplyMotion(in Glyph glyph, int index, float elapsed, ref Vector3 displacement)
        {
            float shear = 0f;
            if (glyph.Style.Jumpy is DialogueTextEffectValues jump)
            {
                float hop = Mathf.Clamp01(Mathf.Repeat(elapsed * jump.JumpRate, 1f) * 1.8f);
                displacement.y += 4f * hop * (1f - hop) * glyph.Height * jump.JumpHeight;
            }
            if (glyph.Style.Crawl is DialogueTextEffectValues crawl)
            {
                float phase = (elapsed * crawl.CrawlRate - index * 0.19f) * Mathf.PI * 2f;
                float amount = glyph.Height * crawl.CrawlAmount;
                displacement.y -= Mathf.Max(0f, Mathf.Sin(phase)) * amount;
                displacement.x += Mathf.Cos(phase) * amount * 0.35f;
                shear += Mathf.Cos(phase) * amount * 0.55f;
            }
            return shear;
        }

        /// <summary>Computes the ghost fade for a revealed letter.</summary>
        /// <param name="ghost">Active ghost settings, or null for full opacity.</param>
        /// <param name="index">Letter position within the page.</param>
        /// <param name="elapsed">Game time elapsed on the page.</param>
        /// <returns>Fraction of the source opacity to render.</returns>
        private static float GhostOpacity(DialogueTextEffectValues ghost, int index, float elapsed) => ghost == null ? 1f
            : Mathf.Lerp(ghost.GhostOpacity, 1f, 0.5f + 0.5f * Mathf.Sin(elapsed * ghost.GhostRate * Mathf.PI * 2f - index * 0.8f));

        /// <summary>Checks whether a letter needs a tremble echo quad.</summary>
        /// <param name="style">Style resolved for the letter.</param>
        /// <returns>True when the echo can move away from the glyph.</returns>
        private static bool HasEcho(DialogueGlyphStyle style) => style.Tremble is { TrembleAmount: > 0f };

        /// <summary>Checks whether a letter needs quads for its highlight halo.</summary>
        /// <param name="style">Style resolved for the letter.</param>
        /// <returns>True when the halo extends outside the glyph and has visible strength.</returns>
        private static bool HasHalo(DialogueGlyphStyle style) => style.Highlight is { HighlightRadius: > 0f, HighlightIntensity: > 0f } highlight
            && (!highlight.HighlightUseCustomColor || highlight.HighlightColor.a > 0f);

        /// <summary>Positions the echo and halo around the letter's animated quad.</summary>
        /// <param name="mesh">TextMeshPro mesh for the original glyph and its layers.</param>
        /// <param name="glyph">Letter with reserved layers.</param>
        /// <param name="elapsed">Game time elapsed on the page.</param>
        private static void DrawLayers(TMP_MeshInfo mesh, in Glyph glyph, float elapsed)
        {
            DialogueTextEffectValues tremble = glyph.Style.Tremble;
            DialogueTextEffectValues highlight = HasHalo(glyph.Style) ? glyph.Style.Highlight : null;
            bool echo = HasEcho(glyph.Style);
            float echoOffset = echo ? Mathf.Sin(elapsed * tremble.TrembleRate * Mathf.PI * 2f) * glyph.Height * tremble.TrembleAmount : 0f;
            DialogueGlyphLayers.Draw(mesh, glyph.Vertex, glyph.Layer, echo, echoOffset, glyph.Height, highlight);
        }

        /// <summary>Produces a repeatable animation offset without using gameplay randomness.</summary>
        /// <param name="phase">Animation step for this letter.</param>
        /// <returns>Offset between minus one and one.</returns>
        private static float Noise(float phase)
        {
            return Mathf.Repeat(Mathf.Sin(phase * 12.9898f) * 43758.5453f, 1f) * 2f - 1f;
        }

        /// <summary>Sends the updated mesh data to TextMeshPro without rebuilding the layout.</summary>
        /// <param name="atlasChanged">Whether a Glitch flash changed which glyph the mesh samples.</param>
        /// <param name="includeLayers">Whether new echo or halo geometry needs both UV channels uploaded.</param>
        private void Upload(bool atlasChanged, bool includeLayers = false)
        {
            TMP_VertexDataUpdateFlags flags = TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32;
            if (atlasChanged || includeLayers)
                flags |= TMP_VertexDataUpdateFlags.Uv0;
            if (includeLayers)
                flags |= TMP_VertexDataUpdateFlags.Uv2;
            text.UpdateVertexData(flags);
        }

        #endregion

        #endregion
    }
}
