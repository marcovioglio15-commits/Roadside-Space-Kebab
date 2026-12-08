using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Projects shape coordinates onto one receiver while keeping the result in its rendered mesh space.</summary>
    internal readonly struct SauceMarkProjection
    {
        #region Types

        /// <summary>A projected point and the physical face that supports it.</summary>
        internal readonly struct Sample
        {
            internal readonly Vector2 UV;
            internal readonly RaycastHit Hit;
            internal readonly bool Valid;

            #region Methods

            /// <summary>Records the lookup even when the footprint reaches an unsupported area.</summary>
            /// <param name="uv">Position inside the sauce silhouette.</param>
            /// <param name="hit">Surface contact returned by the receiver.</param>
            /// <param name="valid">Whether the contact can support a mark.</param>
            internal Sample(Vector2 uv, RaycastHit hit, bool valid)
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
        private readonly Collider receiver;
        internal readonly SpraySkin Skin;
        internal readonly RaycastHit? Impact;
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

        /// <summary>Captures the receiving frame and brush footprint before sampling.</summary>
        /// <param name="receiver">Exact solid collider struck by the sauce.</param>
        /// <param name="renderer">Its active mesh renderer.</param>
        /// <param name="point">Initial world contact.</param>
        /// <param name="normal">Outward contact normal.</param>
        /// <param name="direction">Incoming liquid direction.</param>
        /// <param name="settings">Patch size, depth and edge settings.</param>
        /// <param name="scattered">Whether this is an extra patch around the original hit.</param>
        /// <param name="skin">Optional posed geometry with per-material side rules.</param>
        /// <param name="impact">Exact triangle at the center of the primary patch.</param>
        internal SauceMarkProjection(Collider receiver, Renderer renderer, Vector3 point, Vector3 normal,
            Vector3 direction, SurfaceTrailSettings settings, bool scattered, SpraySkin skin, RaycastHit? impact)
        {
            this.receiver = receiver;
            Skin = skin;
            Impact = skin != null ? impact : null;
            this.normal = normal;

            // Align elongated stains with the incoming flow and keep the first patch centered on the hit.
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
            bounds = renderer.bounds;
            toLocal = renderer.worldToLocalMatrix;
            toWorld = renderer.localToWorldMatrix;
            normalToLocal = toWorld.transpose;
        }

        /// <summary>Looks up one support point without crossing to another collider.</summary>
        /// <param name="uv">Signed coordinates inside the sauce footprint.</param>
        /// <returns>Sample carrying the hit and its acceptance.</returns>
        internal Sample Project(Vector2 uv)
        {
            if (uv == Vector2.zero && Impact is RaycastHit exact)
                return new Sample(uv, exact, true);
            Vector3 origin = center + along * uv.x + across * uv.y;
            // Keep fabric samples on the impacted fold before searching further along the projection.
            float near = Mathf.Min(depth, 0.004f);
            if (Skin != null && near < depth && Project(origin, near, out RaycastHit close))
                return new Sample(uv, close, true);
            bool valid = Project(origin, depth, out RaycastHit hit);
            return new Sample(uv, hit, valid);
        }

        /// <summary>Maps a local point from the contacted triangle into brush coordinates.</summary>
        /// <param name="point">Point in the baked mesh frame.</param>
        /// <returns>Signed coordinates in the brush plane.</returns>
        internal Vector2 Coordinates(Vector3 point)
        {
            Vector3 delta = toWorld.MultiplyPoint3x4(point) - center;
            return new Vector2(Vector3.Dot(delta, along) / along.sqrMagnitude, Vector3.Dot(delta, across) / across.sqrMagnitude);
        }

        /// <summary>Checks one depth interval against the struck receiver's normal and bounds.</summary>
        /// <param name="origin">Unprojected brush point.</param>
        /// <param name="range">Projection distance on each side of the impact plane.</param>
        /// <param name="hit">World surface contact for this brush point.</param>
        /// <returns>True when the sample fits the surface angle and bounds.</returns>
        private bool Project(Vector3 origin, float range, out RaycastHit hit) =>
            SpraySurfaceReceiver.Raycast(receiver, toLocal, toWorld, new Ray(origin + normal * range, -normal),
                range * 2f, out hit, Skin) && Vector3.Dot(hit.normal, normal) >= minimumFacing
                && bounds.SqrDistance(hit.point) <= boundsMargin * boundsMargin;

        /// <summary>Identifies triangles that are already guaranteed to lie on one flat face.</summary>
        /// <param name="first">First projected corner.</param>
        /// <param name="second">Second projected corner.</param>
        /// <param name="third">Third projected corner.</param>
        /// <returns>True when the interior needs no additional surface checks.</returns>
        internal bool SameFace(in Sample first, in Sample second, in Sample third)
        {
            int face = first.Hit.triangleIndex;
            return face >= 0 && face == second.Hit.triangleIndex && face == third.Hit.triangleIndex
                && (Skin == null || !Skin.HasMask(face));
        }

        /// <summary>Converts a surface point into the renderer's local space with a small depth offset.</summary>
        /// <param name="sample">Projected surface sample.</param>
        /// <returns>Position for the reusable deposit mesh.</returns>
        internal Vector3 Position(in Sample sample)
        {
            return toLocal.MultiplyPoint3x4(sample.Hit.point + sample.Hit.normal * offset);
        }

        /// <summary>Converts a world face normal into the renderer's local space.</summary>
        /// <param name="sample">Projected surface sample.</param>
        /// <returns>Local unit normal used by the deposit shader.</returns>
        internal Vector3 Normal(in Sample sample)
        {
            return normalToLocal.MultiplyVector(sample.Hit.normal).normalized;
        }

        #endregion
        #endregion
    }
}

