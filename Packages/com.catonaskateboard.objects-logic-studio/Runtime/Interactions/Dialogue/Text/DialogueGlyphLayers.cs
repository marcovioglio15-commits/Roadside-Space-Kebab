using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Reserves extra TextMeshPro quads for the tremble echo and highlight halo.</summary>
    internal sealed class DialogueGlyphLayers
    {
        #region State

        private const int MaxVertices = 16383 * 4;
        private static readonly Vector3[] HaloOffsets =
        {
            new Vector3(0.45f, 0f), new Vector3(-0.45f, 0f), new Vector3(0f, 0.45f), new Vector3(0f, -0.45f),
            new Vector3(1f, 0f), new Vector3(-1f, 0f), new Vector3(0f, 1f), new Vector3(0f, -1f),
            new Vector3(0.707f, 0.707f), new Vector3(-0.707f, 0.707f), new Vector3(0.707f, -0.707f), new Vector3(-0.707f, -0.707f)
        };

        private int[] end = Array.Empty<int>();
        private int[] drawOrder = Array.Empty<int>();
        private readonly HashSet<Mesh> reordered = new HashSet<Mesh>();

        #endregion

        #region Methods

        #region Layout

        /// <summary>Starts reserving layers after the quads used by the text layout.</summary>
        /// <param name="info">Base page mesh, including fallback font materials.</param>
        internal void Begin(TMP_TextInfo info)
        {
            if (end.Length < info.materialCount)
                Array.Resize(ref end, info.materialCount);
            for (int material = 0; material < info.materialCount; material++)
                end[material] = info.meshInfo[material].vertexCount;
        }

        /// <summary>Reserves space on the same material mesh as the original letter.</summary>
        /// <param name="material">Index of the glyph's material.</param>
        /// <param name="echo">Whether the letter has an echo.</param>
        /// <param name="halo">Whether the letter has a halo.</param>
        /// <returns>First extra vertex, or minus one when there is no space or no layer.</returns>
        internal int Reserve(int material, bool echo, bool halo)
        {
            int quads = (echo ? 1 : 0) + (halo ? HaloOffsets.Length : 0);
            int first = end[material];
            if (quads == 0 || first + quads * 4 > MaxVertices)
                return -1;
            end[material] += quads * 4;
            return first;
        }

        /// <summary>Expands each affected mesh and orders its layers before the letter faces.</summary>
        /// <param name="info">Page meshes that will receive the extra quads.</param>
        /// <returns>True when layer UVs need to be uploaded.</returns>
        internal bool Prepare(TMP_TextInfo info)
        {
            bool added = false;
            for (int material = 0; material < info.materialCount; material++)
            {
                ref TMP_MeshInfo mesh = ref info.meshInfo[material];
                if (end[material] == mesh.vertexCount)
                {
                    RestoreMesh(mesh);
                    continue;
                }
                if (end[material] > mesh.vertices.Length)
                    mesh.ResizeMeshInfo(end[material] / 4);
                OrderLayers(mesh, end[material]);
                // TMP clears unused vertices on fallback materials before rendering them.
                mesh.vertexCount = end[material];
                added = true;
            }
            return added;
        }

        /// <summary>Restores TextMeshPro's draw order when the page player releases the text object.</summary>
        /// <param name="info">Meshes last used by the page player.</param>
        internal void Restore(TMP_TextInfo info)
        {
            if (reordered.Count == 0)
                return;
            foreach (TMP_MeshInfo mesh in info.meshInfo)
                RestoreMesh(mesh);
            reordered.Clear();
        }

        /// <summary>Draws the layer quads behind the text without changing TextMeshPro's saved index array.</summary>
        /// <param name="mesh">Material mesh containing letter and layer quads.</param>
        /// <param name="lastVertex">Vertex count after adding the layer quads.</param>
        private void OrderLayers(TMP_MeshInfo mesh, int lastVertex)
        {
            int faceCount = mesh.vertexCount / 4 * 6;
            int usedCount = lastVertex / 4 * 6;
            int layerCount = usedCount - faceCount;
            int indexCount = mesh.triangles.Length;
            if (drawOrder.Length < indexCount)
                Array.Resize(ref drawOrder, indexCount);
            Array.Copy(mesh.triangles, faceCount, drawOrder, 0, layerCount);
            Array.Copy(mesh.triangles, 0, drawOrder, layerCount, faceCount);
            Array.Copy(mesh.triangles, usedCount, drawOrder, usedCount, indexCount - usedCount);
            mesh.mesh.SetTriangles(drawOrder, 0, indexCount, 0, false);
            reordered.Add(mesh.mesh);
        }

        /// <summary>Returns a mesh to the standard quad order if it still holds the layout buffers.</summary>
        /// <param name="mesh">Material mesh to restore.</param>
        private void RestoreMesh(TMP_MeshInfo mesh)
        {
            if (mesh.mesh != null && reordered.Remove(mesh.mesh) && mesh.mesh.vertexCount == mesh.vertices.Length)
                mesh.mesh.triangles = mesh.triangles;
        }

        /// <summary>Copies the glyph atlas coordinates to its layers and softens distance-field halo edges.</summary>
        /// <param name="mesh">Material mesh shared with the source glyph.</param>
        /// <param name="source">First vertex of the source glyph.</param>
        /// <param name="layer">First vertex reserved for the glyph's layers.</param>
        /// <param name="echo">Whether the glyph has an echo.</param>
        /// <param name="halo">Whether the glyph has a halo.</param>
        internal static void CopyUvs(TMP_MeshInfo mesh, int source, int layer, bool echo, bool halo)
        {
            int quads = (echo ? 1 : 0) + (halo ? HaloOffsets.Length : 0);
            for (int quad = 0; quad < quads; quad++)
            {
                float sharpness = echo && quad == 0 ? 1f : 0.2f;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector4 uv = mesh.uvs0[source + corner];
                    uv.w *= sharpness;
                    mesh.uvs0[layer] = uv;
                    mesh.uvs2[layer] = mesh.uvs2[source + corner];
                    layer++;
                }
            }
        }

        #endregion

        #region Drawing

        /// <summary>Draws the echo and halo using the animated glyph's position and opacity.</summary>
        /// <param name="mesh">Material mesh that contains the glyph and its layers.</param>
        /// <param name="source">First vertex of the animated letter.</param>
        /// <param name="layer">First vertex of the extra geometry.</param>
        /// <param name="echo">Whether a quad was reserved for the echo.</param>
        /// <param name="echoOffset">Vertical offset of the echo in local text units.</param>
        /// <param name="height">Letter height in local text units.</param>
        /// <param name="highlight">Halo settings, or null when no halo quads were reserved.</param>
        internal static void Draw(TMP_MeshInfo mesh, int source, int layer, bool echo, float echoOffset, float height, DialogueTextEffectValues highlight)
        {
            if (echo)
            {
                CopyQuad(mesh, source, layer, new Vector3(0f, echoOffset), 0.35f);
                layer += 4;
            }
            if (highlight == null)
                return;
            Color32? tint = highlight.HighlightUseCustomColor ? (Color32)highlight.HighlightColor : null;
            float radius = highlight.HighlightRadius * height;
            float strength = highlight.HighlightIntensity * (highlight.HighlightUseCustomColor ? highlight.HighlightColor.a : 1f);
            for (int index = 0; index < HaloOffsets.Length; index++)
            {
                float opacity = (index < 4 ? 0.22f : 0.12f) * strength;
                CopyQuad(mesh, source, layer + index * 4, HaloOffsets[index] * radius, opacity, tint);
            }
        }

        /// <summary>Draws one faded copy of the current glyph quad.</summary>
        /// <param name="mesh">Material mesh with both quads.</param>
        /// <param name="source">First vertex of the current glyph.</param>
        /// <param name="destination">First vertex of its copy.</param>
        /// <param name="offset">Local position relative to the glyph.</param>
        /// <param name="opacity">Fraction of the glyph's current opacity.</param>
        /// <param name="tint">RGB override for the halo, or null to use the glyph color.</param>
        private static void CopyQuad(TMP_MeshInfo mesh, int source, int destination, Vector3 offset, float opacity, Color32? tint = null)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                mesh.vertices[destination + corner] = mesh.vertices[source + corner] + offset;
                Color32 original = mesh.colors32[source + corner];
                Color32 color = tint ?? original;
                color.a = (byte)(original.a * opacity);
                mesh.colors32[destination + corner] = color;
            }
        }

        #endregion

        #endregion
    }
}
