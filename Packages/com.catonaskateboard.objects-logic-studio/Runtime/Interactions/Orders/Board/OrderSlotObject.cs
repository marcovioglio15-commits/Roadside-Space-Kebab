using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shows and tints the scene object linked to an occupied slot.</summary>
    internal sealed class OrderSlotObject
    {
        #region State

        private static readonly int baseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int color = Shader.PropertyToID("_Color");
        private readonly GameObject target;
        private readonly bool wasActive;
        private readonly List<Surface> surfaces = new List<Surface>();
        private readonly MaterialPropertyBlock work = new MaterialPropertyBlock();
        private Color? appliedTint;

        /// <summary>Saves a renderer's original color and overrides for one material slot.</summary>
        private readonly struct Surface
        {
            internal readonly Renderer Renderer;
            internal readonly int Index;
            internal readonly int ColorId;
            internal readonly Color Original;
            internal readonly MaterialPropertyBlock Baseline;

            #region Methods

            /// <summary>Reads the starting color before the board applies its tint.</summary>
            /// <param name="renderer">Renderer on the assigned scene object.</param>
            /// <param name="index">Index in the renderer's material list.</param>
            /// <param name="material">Shared material providing the default color.</param>
            /// <param name="colorId">Supported color property on that material.</param>
            internal Surface(Renderer renderer, int index, Material material, int colorId)
            {
                Renderer = renderer;
                Index = index;
                ColorId = colorId;
                Baseline = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(Baseline, index);
                // Use the renderer-wide block if this material has no block of its own.
                MaterialPropertyBlock effective = Baseline;
                if (Baseline.isEmpty)
                {
                    effective = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(effective);
                }
                Original = effective.HasColor(colorId) ? effective.GetColor(colorId) : material.GetColor(colorId);
            }

            #endregion
        }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Reads tintable materials once and hides the object until a ticket uses its slot.</summary>
        /// <param name="target">Scene object assigned to this slot.</param>
        /// <param name="tint">Whether delivery states change the object's material colors.</param>
        internal OrderSlotObject(GameObject target, bool tint)
        {
            this.target = target;
            wasActive = target.activeSelf;
            // Common shaders expose either Base Color or Color.
            if (tint)
                foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] materials = renderer.sharedMaterials;
                    for (int index = 0; index < materials.Length; index++)
                    {
                        Material material = materials[index];
                        if (material == null)
                            continue;
                        if (material.HasColor(baseColor))
                            surfaces.Add(new Surface(renderer, index, material, baseColor));
                        else if (material.HasColor(color))
                            surfaces.Add(new Surface(renderer, index, material, color));
                    }
                }
            Hide();
        }

        /// <summary>Restores the scene object's visibility and colors when the board stops.</summary>
        internal void Restore()
        {
            foreach (Surface surface in surfaces)
                if (surface.Renderer != null)
                    surface.Renderer.SetPropertyBlock(surface.Baseline.isEmpty ? null : surface.Baseline, surface.Index);
            if (target != null && target.activeSelf != wasActive)
                target.SetActive(wasActive);
        }

        #endregion

        #region Display

        /// <summary>Shows the assigned object and applies the current delivery color.</summary>
        /// <param name="tint">Color multiplied by the original material color.</param>
        /// <returns>True if the object just became visible for the arrival sound.</returns>
        internal bool Show(Color tint)
        {
            if (target == null)
                return false;
            ApplyTint(tint);
            if (target.activeSelf)
                return false;
            target.SetActive(true);
            return target.activeInHierarchy;
        }

        /// <summary>Updates the material color when the ticket changes state.</summary>
        /// <param name="tint">Current delivery color multiplier.</param>
        internal void ApplyTint(Color tint)
        {
            if (target == null || appliedTint == tint)
                return;
            appliedTint = tint;
            // Keep other overrides that were set on the renderer.
            foreach (Surface surface in surfaces)
                if (surface.Renderer != null)
                {
                    surface.Renderer.GetPropertyBlock(work, surface.Index);
                    if (work.isEmpty)
                        surface.Renderer.GetPropertyBlock(work);
                    work.SetColor(surface.ColorId, surface.Original * tint);
                    surface.Renderer.SetPropertyBlock(work, surface.Index);
                }
        }

        /// <summary>Hides the assigned object when its text slot becomes vacant.</summary>
        internal void Hide()
        {
            appliedTint = null;
            if (target != null && target.activeSelf)
                target.SetActive(false);
        }

        #endregion

        #endregion
    }
}
