using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Hides ingredient meshes while the product shows its completed mesh.</summary>
    internal sealed class AssemblyPartVisibility
    {
        #region State

        private readonly Renderer[] renderers;
        private readonly bool[] suppressed;
        private bool hidden;

        #endregion

        #region Methods

        #region Visibility

        /// <summary>Finds the ingredient renderers when a completed product first hides them.</summary>
        /// <param name="root">Inserted ingredient root.</param>
        internal AssemblyPartVisibility(Transform root)
        {
            // Leave effects visible so they can finish normally.
            List<Renderer> geometry = new List<Renderer>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer is MeshRenderer or SkinnedMeshRenderer
                    && renderer.GetComponentInParent<InteractionVfxInstance>(true) == null)
                    geometry.Add(renderer);
            renderers = geometry.ToArray();
            suppressed = new bool[renderers.Length];
        }

        /// <summary>Hides or restores the ingredient renderers when completion changes or the part detaches.</summary>
        /// <param name="value">Whether the final product mesh currently replaces ingredient geometry.</param>
        internal void SetHidden(bool value)
        {
            // Save the previous visibility only when entering the hidden state.
            if (hidden == value)
                return;
            hidden = value;
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null)
                {
                    if (hidden)
                        suppressed[index] = renderers[index].forceRenderingOff;
                    renderers[index].forceRenderingOff = hidden || suppressed[index];
                }
        }

        #endregion

        #endregion
    }
}
