using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Draws a mask of visible outline surfaces, then adds glow along their edges.</summary>
    internal sealed class OutlineRenderPass : ScriptableRenderPass
    {
        #region Pass Data

        /// <summary>Renderers the mask pass draws for this camera.</summary>
        private sealed class MaskData
        {
            internal RendererListHandle Renderers;
        }

        /// <summary>Mask and material used to add glow to this camera's image.</summary>
        private sealed class CompositeData
        {
            internal TextureHandle Mask;
            internal Material Material;
        }

        #endregion

        #region State

        private static readonly int depthId = Shader.PropertyToID("_ObjectGlowDepth");
        private static readonly List<ShaderTagId> shaderTags = new List<ShaderTagId>
        {
            new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly"),
            new ShaderTagId("SRPDefaultUnlit"), new ShaderTagId("UniversalGBuffer")
        };
        private readonly Material material;
        private readonly ProfilingSampler maskSampler = new ProfilingSampler("Object Glow Surfaces");
        private readonly ProfilingSampler compositeSampler = new ProfilingSampler("Object Edge Glow");

        #endregion

        #region Methods

        #region Setup

        /// <summary>Requests scene depth and places the glow pass after post-processing.</summary>
        /// <param name="sharedMaterial">Material with the mask and glow passes.</param>
        internal OutlineRenderPass(Material sharedMaterial)
        {
            // Draw after bloom so the outline stays inside the silhouette.
            material = sharedMaterial;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        #endregion

        #region Graph

        /// <summary>Adds the outline mask and glow passes to the camera's render graph.</summary>
        /// <param name="graph">URP render graph for this camera.</param>
        /// <param name="frameData">Camera settings, visible renderers and active targets.</param>
        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            UniversalCameraData camera = frameData.Get<UniversalCameraData>();
            UniversalRenderingData rendering = frameData.Get<UniversalRenderingData>();
            UniversalLightData lights = frameData.Get<UniversalLightData>();
            // Store mask colour, edge width and the rendered surface depth in temporary targets.
            RenderTextureDescriptor descriptor = camera.cameraTargetDescriptor;
            descriptor.depthBufferBits = 0;
            descriptor.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
            TextureHandle mask = UniversalRenderer.CreateRenderGraphTexture(graph, descriptor, "Object Glow Silhouette", true);
            descriptor.graphicsFormat = GraphicsFormat.R32_SFloat;
            TextureHandle depth = UniversalRenderer.CreateRenderGraphTexture(graph, descriptor, "Object Glow Depth", true);
            DrawingSettings drawing = RenderingUtils.CreateDrawingSettings(shaderTags, rendering, camera, lights, camera.defaultOpaqueSortFlags);
            drawing.overrideMaterial = material;
            drawing.overrideMaterialPassIndex = 0;
            // Draw only marked renderers still visible to this camera.
            FilteringSettings filter = new FilteringSettings(RenderQueueRange.all, camera.camera.cullingMask, OutlineRendererState.RenderingLayer);
            RendererListParams parameters = new RendererListParams(rendering.cullResults, drawing, filter);
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Object Glow Surfaces", out MaskData data, maskSampler))
            {
                data.Renderers = graph.CreateRendererList(parameters);
                builder.UseRendererList(data.Renderers);
                builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                builder.SetRenderAttachment(depth, 1, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.SetGlobalTextureAfterPass(depth, depthId);
                builder.SetRenderFunc(static (MaskData data, RasterGraphContext context) => DrawMask(data, context));
            }
            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Object Edge Glow", out CompositeData data, compositeSampler))
            {
                data.Mask = mask;
                data.Material = material;
                builder.UseTexture(mask, AccessFlags.Read);
                builder.UseTexture(depth, AccessFlags.Read);
                builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (CompositeData data, RasterGraphContext context) => DrawGlow(data, context));
            }
        }

        /// <summary>Draws the selected mesh surfaces into the outline mask.</summary>
        /// <param name="data">Visible marked renderers for this camera.</param>
        /// <param name="context">Commands for drawing the mask.</param>
        private static void DrawMask(MaskData data, RasterGraphContext context)
        {
            // Draw the same skinned meshes, submeshes and LODs as the scene.
            context.cmd.DrawRendererList(data.Renderers);
        }

        /// <summary>Adds edge light to the camera image and keeps its alpha.</summary>
        /// <param name="data">Surface mask and material that adds glow.</param>
        /// <param name="context">Commands for drawing into the camera image.</param>
        private static void DrawGlow(CompositeData data, RasterGraphContext context)
        {
            // Blend into camera colour while reading the mask as the source.
            Blitter.BlitTexture(context.cmd, data.Mask, new Vector4(1f, 1f, 0f, 0f), data.Material, 1);
        }

        #endregion

        #endregion
    }
}
