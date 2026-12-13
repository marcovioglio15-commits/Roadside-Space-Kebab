using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Adds the outline passes to URP when an object needs an edge glow.</summary>
    public sealed class OutlineRendererFeature : ScriptableRendererFeature
    {
        #region Serialized Fields

        [Header("Edge Glow")]
        [Tooltip("Package material that draws the outline. Each Outline card sets its own colour and width.")]
        [SerializeField]
        private Material material;

        #endregion

        #region State

        private OutlineRenderPass pass;

        #endregion

        #region Methods

        #region Rendering

        /// <summary>Prepares one pass that reuses the saved material across cameras.</summary>
        public override void Create()
        {
            pass = material != null ? new OutlineRenderPass(material) : null;
        }

        /// <summary>Queues the glow only on non-preview cameras while an outline is active.</summary>
        /// <param name="renderer">URP renderer for this camera.</param>
        /// <param name="renderingData">Current camera and rendering state.</param>
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (pass != null && OutlineRendererState.ActiveCount > 0 && renderingData.cameraData.cameraType != CameraType.Preview)
                renderer.EnqueuePass(pass);
        }

        #endregion

        #endregion
    }
}
