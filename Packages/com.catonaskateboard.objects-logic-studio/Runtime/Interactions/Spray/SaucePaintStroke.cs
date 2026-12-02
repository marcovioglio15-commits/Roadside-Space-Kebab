using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores one sauce brush in receiving-mesh space so it can fade on moving surfaces.</summary>
    internal struct SaucePaintStroke
    {
        #region State

        private static readonly int projectionId = Shader.PropertyToID("_BrushProjection");
        private static readonly int facingId = Shader.PropertyToID("_BrushFacing");
        private static readonly int primaryId = Shader.PropertyToID("_BrushPrimary");
        private static readonly int secondaryId = Shader.PropertyToID("_BrushSecondary");
        private static readonly int shapeId = Shader.PropertyToID("_BrushShape");
        private static readonly int appearanceId = Shader.PropertyToID("_BrushAppearance");

        private readonly Matrix4x4 projection;
        private readonly Vector4 facing;
        private readonly SprayColorBlend colors;
        private readonly Vector4 shape;
        private readonly Vector4 appearance;
        private readonly SurfaceMarkTiming timing;
        private float wetTime;

        #endregion
        #region Properties

        /// <summary>Whether this stroke has been baked into the permanent layer.</summary>
        internal readonly bool Permanent => timing.Permanent;

        /// <summary>Local point used to detect repeated wetting at the same spot.</summary>
        internal readonly Vector3 LocalPoint;

        #endregion
        #region Methods
        #region Projection And Timing

        /// <summary>Projects a patch around a real hit without creating a renderable mesh.</summary>
        /// <param name="surface">Receiving mesh coordinate frame.</param>
        /// <param name="point">World contact.</param>
        /// <param name="normal">Outward world normal.</param>
        /// <param name="velocity">Incoming flow direction.</param>
        /// <param name="settings">Brush size and visual settings.</param>
        /// <param name="timing">Resolved ordinary or receiver-specific lifetime.</param>
        /// <param name="colors">Palette captured by the liquid sample.</param>
        /// <param name="scatter">Whether this patch is an additional splatter.</param>
        internal SaucePaintStroke(Transform surface, Vector3 point, Vector3 normal, Vector3 velocity,
            SurfaceTrailSettings settings, SurfaceMarkTiming timing, in SprayColorBlend colors, bool scatter)
        {
            // Derive a stable brush orientation even for nearly perpendicular impacts.
            Vector3 tangent = Vector3.ProjectOnPlane(velocity, normal);
            if (tangent.sqrMagnitude < 0.000001f)
                tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right);
            Quaternion rotation = Quaternion.LookRotation(normal, tangent);
            float radius = Random.Range(settings.Radius.x, settings.Radius.y);
            float stretch = Random.Range(settings.Stretch.x, settings.Stretch.y);
            if (scatter)
            {
                Vector2 offset = Random.insideUnitCircle * settings.Scatter;
                point += rotation * new Vector3(offset.x, offset.y, 0f);
            }

            // Rasterize the receiver's UV triangles using positions transformed into the brush volume.
            Matrix4x4 localToWorld = surface.localToWorldMatrix;
            LocalPoint = surface.InverseTransformPoint(point);
            projection = Matrix4x4.TRS(point, rotation, new Vector3(radius, radius * stretch, settings.ProjectionDepth)).inverse * localToWorld;
            Vector3 localNormal = localToWorld.transpose.MultiplyVector(normal).normalized;
            facing = new Vector4(localNormal.x, localNormal.y, localNormal.z, Mathf.Cos(settings.MaximumAngle * Mathf.Deg2Rad));
            this.colors = colors;
            shape = new Vector4((int)settings.Shape, settings.Irregularity, Random.Range(0f, 256f), settings.Liquidity);
            appearance = new Vector4(colors.Amount, settings.Gloss, settings.Opacity, 0f);
            this.timing = timing;
            wetTime = Time.time;
        }

        /// <summary>Restarts fade timing when a new hit is close enough to refresh this stroke.</summary>
        /// <param name="candidate">New stroke at the incoming hit.</param>
        /// <param name="distanceSquared">Local distance limit squared.</param>
        /// <returns>True when the stroke was refreshed.</returns>
        internal bool Rewet(in SaucePaintStroke candidate, float distanceSquared)
        {
            if (!timing.Matches(candidate.timing) || !colors.Matches(candidate.colors)
                || facing.x * candidate.facing.x + facing.y * candidate.facing.y + facing.z * candidate.facing.z < 0.95f
                || (LocalPoint - candidate.LocalPoint).sqrMagnitude > distanceSquared)
                return false;
            wetTime = candidate.wetTime;
            return true;
        }

        /// <summary>Evaluates the final, smoothly fading part of a timed stroke.</summary>
        /// <param name="now">Scaled gameplay time.</param>
        /// <returns>Remaining opacity multiplier.</returns>
        internal readonly float Opacity(float now)
        {
            return Permanent ? 1f : Mathf.SmoothStep(0f, 1f, (wetTime + timing.Lifetime - now) / timing.Fade);
        }

        /// <summary>Copies brush parameters into a draw command's property block.</summary>
        /// <param name="properties">Reusable shader properties.</param>
        /// <param name="opacity">Current lifetime multiplier.</param>
        internal readonly void SetProperties(MaterialPropertyBlock properties, float opacity)
        {
            properties.SetMatrix(projectionId, projection);
            properties.SetVector(facingId, facing);
            properties.SetVector(primaryId, colors.Primary);
            properties.SetVector(secondaryId, colors.Secondary);
            properties.SetVector(shapeId, shape);
            properties.SetVector(appearanceId, new Vector4(appearance.x, appearance.y, appearance.z * opacity, 0f));
        }

        #endregion
        #endregion
    }
}

