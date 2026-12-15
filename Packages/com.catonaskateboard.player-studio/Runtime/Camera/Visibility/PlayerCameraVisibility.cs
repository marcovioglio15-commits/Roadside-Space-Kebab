using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Hides the player model just while the assigned first-person camera renders.</summary>
    internal sealed class PlayerCameraVisibility : IDisposable
    {
        #region State

        private Camera camera;
        private Renderer[] renderers;
        private bool[] previous;
        private bool applied;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Finds the model renderers and listens for the assigned camera's render.</summary>
        /// <param name="view">Only camera for which these renderers are hidden.</param>
        /// <param name="model">Configured model subtree to hide, or null for no model.</param>
        public void Connect(Camera view, Transform model)
        {
            Dispose();
            if (view == null || model == null)
                return;
            camera = view;
            renderers = model.GetComponentsInChildren<Renderer>(true);
            previous = new bool[renderers.Length];
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        /// <summary>Restores the model and stops listening when the rig releases the view.</summary>
        public void Dispose()
        {
            Restore();
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            camera = null;
            renderers = null;
            previous = null;
        }

        #endregion

        #region Rendering

        /// <summary>Hides the cached model only for the configured view.</summary>
        /// <param name="context">URP rendering context.</param>
        /// <param name="view">Camera about to render.</param>
        private void Begin(ScriptableRenderContext context, Camera view)
        {
            // Restore first so a different camera can draw the model during a nested render.
            Restore();
            if (view != camera || renderers == null)
                return;
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null)
                {
                    previous[index] = renderers[index].forceRenderingOff;
                    renderers[index].forceRenderingOff = true;
                }
            applied = true;
        }

        /// <summary>Restores the original rendering flags after the first-person view finishes.</summary>
        /// <param name="context">URP rendering context.</param>
        /// <param name="view">Camera that finished rendering.</param>
        private void End(ScriptableRenderContext context, Camera view)
        {
            if (view == camera)
                Restore();
        }

        /// <summary>Restores the rendering flags saved before hiding the model.</summary>
        private void Restore()
        {
            if (!applied)
                return;
            for (int index = 0; index < renderers.Length; index++)
                if (renderers[index] != null)
                    renderers[index].forceRenderingOff = previous[index];
            applied = false;
        }

        #endregion

        #endregion
    }
}
