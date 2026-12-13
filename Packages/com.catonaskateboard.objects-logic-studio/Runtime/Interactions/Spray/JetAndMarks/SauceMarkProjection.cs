using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Projects the sauce brush onto the renderer the drop hit.</summary>
    internal readonly struct SauceMarkProjection
    {
        #region Types

        /// <summary>Stores a brush point and the result of its ray test.</summary>
        internal readonly struct Sample
        {
            internal readonly Vector2 UV;
            internal readonly SpraySurfaceHit Hit;
            internal readonly bool Valid;

            #region Methods

            /// <summary>Keeps both hits and misses so the mark can be trimmed along the edge.</summary>
            /// <param name="uv">Point inside the brush shape.</param>
            /// <param name="hit">Hit returned by the surface ray.</param>
            /// <param name="valid">True if the brush can draw at this point.</param>
            internal Sample(Vector2 uv, SpraySurfaceHit hit, bool valid)
            {
                UV = uv;
                Hit = hit;
                Valid = valid;
            }

            #endregion
        }

        #endregion
        #region State

        private const float boundsMargin = 0.003f;
        internal readonly SpraySurface Surface;
        internal readonly SpraySurfaceHit? Impact;
        private readonly Vector3 center;
        private readonly Vector3 normal;
        private readonly Vector3 along;
        private readonly Vector3 across;
        private readonly float depth;
        private readonly float minimumFacing;
        private readonly float offset;
        private readonly Bounds bounds;
        private readonly Matrix4x4 toLocal;
        private readonly Matrix4x4 normalToLocal;
        private readonly Matrix4x4 toWorld;

        #endregion
        #region Methods
        #region Surface Mapping

        /// <summary>Places and rotates the brush before casting rays onto the surface.</summary>
        /// <param name="surface">Renderer surface hit by the drop.</param>
        /// <param name="point">Initial world contact.</param>
        /// <param name="normal">Outward contact normal.</param>
        /// <param name="direction">Incoming liquid direction.</param>
        /// <param name="settings">Patch size, depth and edge settings.</param>
        /// <param name="scattered">Whether this is an extra patch around the original hit.</param>
        /// <param name="impact">Exact triangle at the center of the primary patch.</param>
        internal SauceMarkProjection(SpraySurface surface, Vector3 point, Vector3 normal,
            Vector3 direction, SurfaceTrailSettings settings, bool scattered, SpraySurfaceHit? impact)
        {
            Surface = surface;
            Impact = scattered ? null : impact;
            this.normal = normal;

            // Stretch the brush along the incoming flow. Scatter only the extra marks.
            Vector3 tangent = Vector3.ProjectOnPlane(direction, normal).normalized;
            if (tangent.sqrMagnitude < 0.0001f)
                tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 side = Vector3.Cross(normal, tangent);
            Vector2 scatter = scattered ? Random.insideUnitCircle * settings.Scatter : Vector2.zero;
            center = point + tangent * scatter.x + side * scatter.y;
            float radius = Random.Range(settings.Radius.x, settings.Radius.y);
            along = tangent * (radius * Random.Range(settings.Stretch.x, settings.Stretch.y));
            across = side * (radius * (settings.Shape == SurfaceMarkShape.Streak ? 0.62f : 1f));
            depth = settings.ProjectionDepth;
            minimumFacing = Mathf.Cos(settings.MaximumAngle * Mathf.Deg2Rad);
            offset = settings.SurfaceOffset;
            bounds = surface.Bounds;
            toLocal = surface.ToLocal;
            toWorld = surface.ToWorld;
            normalToLocal = toWorld.transpose;
        }

        /// <summary>Casts a ray for one point of the brush. The center can reuse the drop hit.</summary>
        /// <param name="uv">Point in the brush, measured from its center.</param>
        /// <returns>The brush point and whether it can be drawn.</returns>
        internal Sample Project(Vector2 uv)
        {
            if (uv == Vector2.zero && Impact is SpraySurfaceHit exact)
                return new Sample(uv, exact, true);
            Vector3 origin = center + along * uv.x + across * uv.y;
            // Search near the hit first on skin so a mark stays on the same fold when possible.
            float near = Mathf.Min(depth, 0.004f);
            if (Surface.Skin != null && near < depth && Project(origin, near, out SpraySurfaceHit close))
                return new Sample(uv, close, true);
            bool valid = Project(origin, depth, out SpraySurfaceHit hit);
            return new Sample(uv, hit, valid);
        }

        /// <summary>Finds where a point on the hit triangle lies in the brush.</summary>
        /// <param name="point">Point in mesh space.</param>
        /// <returns>Signed coordinates in the brush plane.</returns>
        internal Vector2 Coordinates(Vector3 point)
        {
            Vector3 delta = toWorld.MultiplyPoint3x4(point) - center;
            return new Vector2(Vector3.Dot(delta, along) / along.sqrMagnitude, Vector3.Dot(delta, across) / across.sqrMagnitude);
        }

        /// <summary>Tests a ray across the brush plane and checks the angle and bounds of the hit.</summary>
        /// <param name="origin">Unprojected brush point.</param>
        /// <param name="range">Projection distance on each side of the impact plane.</param>
        /// <param name="hit">World surface contact for this brush point.</param>
        /// <returns>True when the sample fits the surface angle and bounds.</returns>
        private bool Project(Vector3 origin, float range, out SpraySurfaceHit hit) =>
            Surface.Raycast(new Ray(origin + normal * range, -normal), range * 2f, out hit)
                && Vector3.Dot(hit.Normal, normal) >= minimumFacing && bounds.SqrDistance(hit.Point) <= boundsMargin * boundsMargin;

        /// <summary>Checks whether all three points share one face with no cutout mask.</summary>
        /// <param name="first">First projected corner.</param>
        /// <param name="second">Second projected corner.</param>
        /// <param name="third">Third projected corner.</param>
        /// <returns>True when the interior needs no additional surface checks.</returns>
        internal bool SameFace(in Sample first, in Sample second, in Sample third)
        {
            int face = first.Hit.Triangle;
            return face == second.Hit.Triangle && face == third.Hit.Triangle && !Surface.FaceMaterial(face).HasMask;
        }

        /// <summary>Converts a surface point into the renderer's local space with a small depth offset.</summary>
        /// <param name="sample">Projected surface sample.</param>
        /// <returns>Offset position in the mark mesh.</returns>
        internal Vector3 Position(in Sample sample)
        {
            return toLocal.MultiplyPoint3x4(sample.Hit.Point + sample.Hit.Normal * offset);
        }

        /// <summary>Moves a mesh point slightly above the hit face.</summary>
        /// <param name="point">Point in the receiver's mesh space.</param>
        /// <param name="hit">Original impact with its world-space normal.</param>
        /// <returns>Offset position in the mark's mesh space.</returns>
        internal Vector3 Position(Vector3 point, in SpraySurfaceHit hit) => point + toLocal.MultiplyVector(hit.Normal) * offset;

        /// <summary>Converts a world face normal into the renderer's local space.</summary>
        /// <param name="sample">Projected surface sample.</param>
        /// <returns>Local unit normal used by the mark shader.</returns>
        internal Vector3 Normal(in Sample sample)
        {
            return normalToLocal.MultiplyVector(sample.Hit.Normal).normalized;
        }

        #endregion
        #endregion
    }
}

