using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Picks dirt and spray colors from the object's materials or its fallback palette.</summary>
    internal sealed class SurfacePalette
    {
        #region State

        private static readonly Dictionary<Texture, Color[]> textures = new Dictionary<Texture, Color[]>();
        private static readonly Color[] fallback = { Color.white };
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Color> colors = new List<Color>();
        private readonly ObjectItem owner;
        private Renderer[] renderers;
        private static readonly int baseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int tintColor = Shader.PropertyToID("_Color");
        private static readonly int baseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int mainTex = Shader.PropertyToID("_MainTex");

        #endregion
        #region Methods
        #region Sampling

        /// <summary>Starts tracking the renderers that can provide colors for this object.</summary>
        /// <param name="item">Object leaving dirt or spraying sauce.</param>
        internal SurfacePalette(ObjectItem item)
        {
            owner = item;
            RefreshGeometry();
        }

        /// <summary>Reloads the renderer list after the object gains or loses visual children.</summary>
        internal void RefreshGeometry()
        {
            renderers = owner != null ? owner.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>();
        }

        /// <summary>Samples visible, owned renderers or uses the configured colors when none are found.</summary>
        /// <param name="settings">Color sampling toggle and fallback palette.</param>
        internal void Refresh(SurfaceTrailSettings settings)
        {
            // Read shared materials so sampling never creates renderer material copies.
            colors.Clear();
            if (settings.DetectColors && owner != null)
                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || !owner.Owns(renderer.transform))
                        continue;
                    renderer.GetSharedMaterials(materials);
                    foreach (Material material in materials)
                    {
                        if (material == null)
                            continue;
                        // Support the common base color and texture properties.
                        Color tint = material.HasProperty(baseColor) ? material.GetColor(baseColor)
                            : material.HasProperty(tintColor) ? material.GetColor(tintColor) : Color.white;
                        Texture texture = material.HasProperty(baseMap) ? material.GetTexture(baseMap)
                            : material.HasProperty(mainTex) ? material.GetTexture(mainTex) : null;
                        if (texture == null)
                            colors.Add(tint);
                        else
                            foreach (Color sample in Read(texture))
                                if (sample.a > 0.05f)
                                    colors.Add(sample * tint);
                    }
                }
            if (colors.Count == 0)
                colors.AddRange(settings.Colors);
        }

        /// <summary>Picks a random palette color for a dirt mark.</summary>
        /// <returns>One color, or white when the palette is empty.</returns>
        internal Color Sample() => colors.Count > 0 ? colors[Random.Range(0, colors.Count)] : Color.white;

        /// <summary>Builds the color mix shared by the spray jet, droplets and marks.</summary>
        /// <param name="amount">Weight of the secondary color.</param>
        /// <returns>The first color and the average of the remaining colors in the project's render space.</returns>
        internal SprayColorBlend ResolveSprayBlend(float amount)
        {
            // Use one color for both ends of the blend when there are fewer than two samples.
            if (colors.Count == 0)
                return new SprayColorBlend(Color.white, Color.white, amount);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Color primary = linear ? colors[0].linear : colors[0];
            if (colors.Count == 1)
                return new SprayColorBlend(primary, primary, amount);

            // Average the other samples in the same space used to render the spray.
            Color secondary = Color.clear;
            for (int index = 1; index < colors.Count; index++)
                secondary += linear ? colors[index].linear : colors[index];
            return new SprayColorBlend(primary, secondary / (colors.Count - 1), amount);
        }

        /// <summary>Reads and caches an 8 by 8 copy of a shared texture, including textures marked non-readable.</summary>
        /// <param name="texture">Shared material texture.</param>
        /// <returns>Color samples, or white when texture readback is unavailable.</returns>
        private static Color[] Read(Texture texture)
        {
            if (textures.TryGetValue(texture, out Color[] cached))
                return cached;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || texture.dimension != TextureDimension.Tex2D)
                return fallback;
            // Blit to a small render target so the source import settings can stay as they are.
            RenderTexture previous = RenderTexture.active;
            RenderTexture temporary = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Texture2D sample = new Texture2D(8, 8, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(texture, temporary);
                RenderTexture.active = temporary;
                sample.ReadPixels(new Rect(0, 0, 8, 8), 0, 0, false);
                cached = sample.GetPixels();
                // Convert the linear pixels to the same color space as the material tints.
                for (int index = 0; index < cached.Length; index++)
                    cached[index] = cached[index].gamma;
                textures.Add(texture, cached);
                return cached;
            }
            finally
            {
                // Restore the caller's render target and free the temporary textures.
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
                Object.Destroy(sample);
            }
        }

        /// <summary>Clears cached texture samples for each Play Mode session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            textures.Clear();
        }

        #endregion
        #endregion
    }
}
