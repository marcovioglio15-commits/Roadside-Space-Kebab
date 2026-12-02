using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Owns the painted base texture for one receiver material slot.</summary>
    internal sealed class SaucePaintSlot
    {
        #region State

        private readonly Renderer renderer;
        private readonly Material source;
        private readonly int index;
        private readonly int mapId;
        private readonly int transformId;
        private readonly Vector4 originalTransform;
        private readonly Texture originalMap;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly RenderTexture permanent;
        private RenderTexture timed;
        private RenderTexture displayed;

        #endregion
        #region Methods
        #region Texture Ownership

        /// <summary>Copies the source texture into mesh UV space once per receiving slot.</summary>
        /// <param name="renderer">Receiver on which painting is visible.</param>
        /// <param name="material">Current material of that receiver.</param>
        /// <param name="index">Rendered submesh index.</param>
        /// <param name="map">Base texture property on the original shader.</param>
        internal SaucePaintSlot(Renderer renderer, Material material, int index, string map)
        {
            this.renderer = renderer;
            this.index = index;
            source = material;
            mapId = Shader.PropertyToID(map);
            transformId = Shader.PropertyToID(map + "_ST");

            // Preserve a pre-existing per-slot override and bake tiling into the new base.
            ReadBlock();
            originalMap = block.GetTexture(mapId);
            Texture texture = originalMap != null ? originalMap : material.GetTexture(mapId);
            Vector2 scale = material.GetTextureScale(map);
            Vector2 offset = material.GetTextureOffset(map);
            originalTransform = block.HasVector(transformId) ? block.GetVector(transformId) : new Vector4(scale.x, scale.y, offset.x, offset.y);
            permanent = CreateTexture(texture);
            Graphics.Blit(texture != null ? texture : Texture2D.whiteTexture, permanent,
                new Vector2(originalTransform.x, originalTransform.y), new Vector2(originalTransform.z, originalTransform.w));
            permanent.GenerateMips();
        }

        /// <summary>Checks whether this slot still uses the material whose base was copied.</summary>
        /// <param name="material">Material currently assigned to the renderer.</param>
        /// <returns>True while the original texture mapping remains valid.</returns>
        internal bool Matches(Material material) => material == source;

        /// <summary>Allocates a bounded texture with mipmaps for the existing material's colour pass.</summary>
        /// <param name="source">Texture supplying the resolution, or null for a flat material.</param>
        /// <returns>Writable colour texture.</returns>
        private static RenderTexture CreateTexture(Texture source)
        {
            // Floor the resolution for untextured receivers and cap large source maps.
            int width = source != null ? Mathf.Clamp(Mathf.NextPowerOfTwo(source.width), 256, 1024) : 512;
            int height = source != null ? Mathf.Clamp(Mathf.NextPowerOfTwo(source.height), 256, 1024) : 512;
            return new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Sauce Base Texture",
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        /// <summary>Reads existing overrides before updating the colour texture.</summary>
        private void ReadBlock()
        {
            renderer.GetPropertyBlock(block, index);
            if (block.isEmpty)
                renderer.GetPropertyBlock(block);
        }

        #endregion
        #region Rendering

        /// <summary>Targets the permanent layer for a new non-fading patch.</summary>
        /// <param name="commands">Reusable brush command buffer.</param>
        internal void BeginPermanent(CommandBuffer commands)
        {
            commands.SetRenderTarget(permanent);
        }

        /// <summary>Copies the permanent base before drawing the current timed strokes.</summary>
        /// <param name="commands">Reusable brush command buffer.</param>
        internal void BeginTimed(CommandBuffer commands)
        {
            timed ??= CreateTexture(permanent);
            commands.Blit(permanent, timed);
            commands.SetRenderTarget(timed);
        }

        /// <summary>Updates mipmaps and publishes the selected layer on the existing renderer.</summary>
        /// <param name="commands">Buffer containing this texture's brush work.</param>
        /// <param name="useTimed">Whether timed strokes are still visible.</param>
        internal void Present(CommandBuffer commands, bool useTimed)
        {
            RenderTexture texture = useTimed ? timed : permanent;
            commands.GenerateMips(texture);
            displayed = texture;
            Bind();
        }

        /// <summary>Keeps paint visible if another effect replaces the slot's property block.</summary>
        internal void Bind()
        {
            if (displayed == null)
                return;
            ReadBlock();
            if (block.GetTexture(mapId) == displayed)
                return;
            block.SetTexture(mapId, displayed);
            block.SetVector(transformId, new Vector4(1f, 1f, 0f, 0f));
            renderer.SetPropertyBlock(block, index);
        }

        /// <summary>Restores the current material mapping and releases both paint textures.</summary>
        /// <param name="current">Material that now owns this slot, or null when removed.</param>
        internal void Release(Material current)
        {
            // Preserve newer overrides and use the replacement material's mapping if the slot changed.
            if (renderer != null && displayed != null && current != null)
            {
                renderer.GetPropertyBlock(block, index);
                if (block.GetTexture(mapId) == displayed)
                {
                    bool original = current == source;
                    Texture texture = original && originalMap != null ? originalMap
                        : current.HasProperty(mapId) ? current.GetTexture(mapId) : null;
                    Vector2 scale = original || !current.HasProperty(mapId) ? Vector2.one : current.GetTextureScale(mapId);
                    Vector2 offset = original || !current.HasProperty(mapId) ? Vector2.zero : current.GetTextureOffset(mapId);
                    block.SetTexture(mapId, texture != null ? texture : Texture2D.whiteTexture);
                    block.SetVector(transformId, original ? originalTransform : new Vector4(scale.x, scale.y, offset.x, offset.y));
                    renderer.SetPropertyBlock(block, index);
                }
            }
            permanent.Release();
            Object.Destroy(permanent);
            if (timed != null)
            {
                timed.Release();
                Object.Destroy(timed);
            }
        }

        #endregion
        #endregion
    }
}

