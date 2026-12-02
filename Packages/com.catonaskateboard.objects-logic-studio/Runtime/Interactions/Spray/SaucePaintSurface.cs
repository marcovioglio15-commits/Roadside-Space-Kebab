using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Composites permanent sauce and bounded fading strokes onto a receiver's existing UVs.</summary>
    internal sealed class SaucePaintSurface : IDisposable
    {
        #region State

        private const int timedCapacity = 128;
        private const float refreshInterval = 1f / 24f;
        private readonly MeshFilter filter;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly SaucePaintSlot[] slots;
        private readonly List<Material> materials = new List<Material>();
        private readonly List<SaucePaintStroke> timed = new List<SaucePaintStroke>(32);
        private readonly MaterialPropertyBlock brush = new MaterialPropertyBlock();
        private SaucePaintStroke lastPermanent;
        private float refreshAfter;
        private float validateAfter;
        private bool hasPermanent;
        private bool dirty;

        #endregion
        #region Properties

        /// <summary>Whether this surface can accept paint in at least one submesh.</summary>
        internal bool CanPaint { get; }

        /// <summary>Whether the surface must remain bound for existing paint.</summary>
        internal bool HasPaint => hasPermanent || timed.Count > 0;

        #endregion
        #region Methods
        #region Lifetime

        /// <summary>Binds the visible UV0 mesh and its compatible base-map slots.</summary>
        /// <param name="filter">Mesh supplying the receiving surface.</param>
        /// <param name="renderer">Renderer currently drawing the mesh.</param>
        internal SaucePaintSurface(MeshFilter filter, MeshRenderer renderer)
        {
            this.filter = filter;
            this.renderer = renderer;
            mesh = filter.sharedMesh;

            // Skip materials without a 2D base texture property and preserve each supported slot's original data.
            renderer.GetSharedMaterials(materials);
            slots = new SaucePaintSlot[Mathf.Min(mesh.subMeshCount, materials.Count)];
            for (int index = 0; index < slots.Length; index++)
            {
                Material material = materials[index];
                if (material == null)
                    continue;
                string map = material.HasProperty("_BaseMap") ? "_BaseMap" : material.HasProperty("_MainTex") ? "_MainTex" : null;
                if (map == null || material.GetTexture(map) is Texture texture && texture.dimension != TextureDimension.Tex2D)
                    continue;
                slots[index] = new SaucePaintSlot(renderer, material, index, map);
                CanPaint = true;
            }
        }

        /// <summary>Checks whether the renderer's slots still represent the original UV layout.</summary>
        /// <returns>True when the surface can retain its current paint.</returns>
        internal bool IsCurrent()
        {
            if (filter == null || renderer == null || filter.sharedMesh != mesh)
                return false;
            // A stable receiver needs only an occasional check for material and property-block changes.
            if (!dirty && Time.time < validateAfter)
                return true;
            validateAfter = Time.time + 0.25f;
            renderer.GetSharedMaterials(materials);
            for (int index = 0; index < slots.Length; index++)
                if (slots[index] is SaucePaintSlot slot)
                {
                    if (index >= materials.Count || !slot.Matches(materials[index]))
                        return false;
                    slot.Bind();
                }
            return true;
        }

        /// <summary>Returns all native textures when the receiver disappears or is replaced.</summary>
        public void Dispose()
        {
            if (renderer != null)
                renderer.GetSharedMaterials(materials);
            for (int index = 0; index < slots.Length; index++)
                slots[index]?.Release(index < materials.Count ? materials[index] : null);
            timed.Clear();
        }

        #endregion
        #region Painting

        /// <summary>Accepts one hit and adds its patches in the renderer's local space.</summary>
        /// <param name="point">World contact.</param>
        /// <param name="normal">Outward world normal.</param>
        /// <param name="velocity">Incoming flow direction.</param>
        /// <param name="settings">Brush appearance and projection settings.</param>
        /// <param name="timing">Resolved lifetime.</param>
        /// <param name="colors">Liquid palette at the time of emission.</param>
        /// <param name="commands">Reusable brush buffer.</param>
        /// <param name="shader">Material used to write the brush into UV space.</param>
        internal void Deposit(Vector3 point, Vector3 normal, Vector3 velocity, SurfaceTrailSettings settings,
            SurfaceMarkTiming timing, in SprayColorBlend colors, CommandBuffer commands, Material shader)
        {
            Transform surface = filter.transform;
            SaucePaintStroke stroke = new SaucePaintStroke(surface, point, normal, velocity, settings, timing, colors, false);
            float localDistance = surface.InverseTransformVector(normal * (settings.Radius.x * 0.4f)).sqrMagnitude;
            // Keep a stationary stream from spending a new stamp at every interval.
            if (timing.Permanent && hasPermanent && lastPermanent.Rewet(stroke, localDistance))
                return;
            if (!timing.Permanent)
                for (int index = timed.Count - 1; index >= 0; index--)
                {
                    SaucePaintStroke current = timed[index];
                    if (!current.Rewet(stroke, localDistance))
                        continue;
                    timed[index] = current;
                    dirty = true;
                    return;
                }
            for (int index = 0; index < settings.Patches; index++)
            {
                if (index > 0)
                    stroke = new SaucePaintStroke(surface, point, normal, velocity, settings, timing, colors, true);
                if (timing.Permanent)
                    Bake(stroke, commands, shader);
                else
                {
                    if (timed.Count == timedCapacity)
                        timed.RemoveAt(0);
                    timed.Add(stroke);
                }
            }
            dirty = true;
        }

        /// <summary>Commits permanent paint once, keeping only the most recent brush for repeated contact.</summary>
        /// <param name="stroke">Patch to bake.</param>
        /// <param name="commands">Reusable brush buffer.</param>
        /// <param name="shader">Material used to write brush colours.</param>
        private void Bake(in SaucePaintStroke stroke, CommandBuffer commands, Material shader)
        {
            stroke.SetProperties(brush, 1f);
            for (int index = 0; index < slots.Length; index++)
                if (slots[index] is SaucePaintSlot slot)
                {
                    slot.BeginPermanent(commands);
                    commands.DrawMesh(mesh, Matrix4x4.identity, shader, index, 0, brush);
                }
            hasPermanent = true;
            lastPermanent = stroke;
        }

        /// <summary>Redraws only dirty or fading textures and retires fully transparent strokes.</summary>
        /// <param name="now">Scaled gameplay time.</param>
        /// <param name="commands">Reusable brush buffer.</param>
        /// <param name="shader">Material used to write brush colours.</param>
        internal void Refresh(float now, CommandBuffer commands, Material shader)
        {
            if (!dirty && now < refreshAfter)
                return;
            bool fading = false;
            for (int index = timed.Count - 1; index >= 0; index--)
            {
                float opacity = timed[index].Opacity(now);
                if (opacity <= 0f)
                {
                    timed.RemoveAt(index);
                    dirty = true;
                }
                else if (opacity < 1f)
                    fading = true;
            }
            refreshAfter = now + refreshInterval;
            if (!dirty && !fading)
                return;
            for (int index = 0; index < slots.Length; index++)
                if (slots[index] is SaucePaintSlot slot)
                {
                    if (timed.Count > 0)
                    {
                        slot.BeginTimed(commands);
                        foreach (SaucePaintStroke stroke in timed)
                        {
                            stroke.SetProperties(brush, stroke.Opacity(now));
                            commands.DrawMesh(mesh, Matrix4x4.identity, shader, index, 0, brush);
                        }
                    }
                    slot.Present(commands, timed.Count > 0);
                }
            dirty = false;
        }

        #endregion
        #endregion
    }
}

