using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sends UV marks to a skin material that draws the sauce itself.</summary>
    internal sealed class SauceClothMarks
    {
        #region State

        private const int capacity = 64;
        private static readonly int countId = Shader.PropertyToID("_SauceClothCount");
        private static readonly int centersId = Shader.PropertyToID("_SauceClothCenters");
        private static readonly int metricsId = Shader.PropertyToID("_SauceClothMetrics");
        private static readonly int colorsId = Shader.PropertyToID("_SauceClothColors");
        private readonly SkinnedMeshRenderer renderer;
        private readonly int slot;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Vector4[] centers = new Vector4[capacity];
        private readonly Vector4[] metrics = new Vector4[capacity];
        private readonly Vector4[] colors = new Vector4[capacity];
        private readonly SurfaceMarkTiming[] timings = new SurfaceMarkTiming[capacity];
        private int count;

        #endregion
        #region Methods
        #region Deposits

        /// <summary>Keeps marks for one material slot so different surfaces can use different paint.</summary>
        /// <param name="renderer">Skinned mesh receiving the patch.</param>
        /// <param name="slot">Material slot with UV paint enabled.</param>
        internal SauceClothMarks(SkinnedMeshRenderer renderer, int slot)
        {
            this.renderer = renderer;
            this.slot = slot;
        }

        /// <summary>Adds a UV mark or refreshes a nearby mark of the same color and timing.</summary>
        /// <param name="center">UV of the liquid impact.</param>
        /// <param name="metric">Coefficients that keep the brush size consistent across stretched UVs.</param>
        /// <param name="color">Sauce color and opacity.</param>
        /// <param name="timing">Lifetime and fade of the patch.</param>
        /// <returns>True if a mark was added or refreshed.</returns>
        internal bool Deposit(Vector2 center, Vector3 metric, Color color, SurfaceMarkTiming timing)
        {
            float now = Time.time;
            int destination = -1;
            float earliest = float.PositiveInfinity;
            bool rewetted = false;
            // Try to refresh a nearby match. Otherwise, track the first mark due to expire.
            for (int index = 0; index < count; index++)
            {
                Vector4 entry = centers[index];
                Vector4 brush = metrics[index];
                SurfaceMarkTiming existing = timings[index];
                float expires = existing.Permanent ? float.PositiveInfinity : entry.z;
                if (expires > now && colors[index] == (Vector4)color && existing.Matches(timing))
                {
                    Vector2 delta = center - new Vector2(entry.x, entry.y);
                    if (brush.x * delta.x * delta.x + brush.y * delta.x * delta.y + brush.z * delta.y * delta.y < 0.16f)
                    {
                        destination = index;
                        rewetted = true;
                        break;
                    }
                }
                if (expires < earliest)
                {
                    earliest = expires;
                    destination = index;
                }
            }
            if (!rewetted && count < capacity && (destination < 0 || earliest > now))
                destination = count++;
            if (destination < 0)
                return false;

            // Keep the old center when refreshing a mark so the trail stays in place.
            if (!rewetted)
            {
                centers[destination] = new Vector4(center.x, center.y, 0f, timing.Fade);
                metrics[destination] = new Vector4(metric.x, metric.y, metric.z, timing.Permanent ? 1f : 0f);
                colors[destination] = color;
                timings[destination] = timing;
            }
            centers[destination].z = now + timing.Lifetime;
            renderer.GetPropertyBlock(block, slot);
            if (block.isEmpty)
                renderer.GetPropertyBlock(block);
            block.SetFloat(countId, count);
            block.SetVectorArray(centersId, centers);
            block.SetVectorArray(metricsId, metrics);
            block.SetVectorArray(colorsId, colors);
            renderer.SetPropertyBlock(block, slot);
            return true;
        }

        /// <summary>Stops the material drawing these marks when the mesh is replaced or released.</summary>
        internal void Clear()
        {
            if (renderer == null)
                return;
            renderer.GetPropertyBlock(block, slot);
            block.SetFloat(countId, 0f);
            renderer.SetPropertyBlock(block, slot);
        }

        #endregion
        #endregion
    }
}
