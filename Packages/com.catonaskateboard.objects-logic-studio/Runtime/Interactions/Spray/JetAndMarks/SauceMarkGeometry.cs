using System.Collections.Generic;
using UnityEngine;
using Sample = CatOnASkateboard.ObjectsLogicStudio.SauceMarkProjection.Sample;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Builds the mark mesh and trims it where the brush extends past the surface.</summary>
    internal sealed class SauceMarkGeometry
    {
        #region State

        private const int sectors = 32;
        private const int rings = 5;
        private const int edgePasses = 5;
        private const float tolerance = 0.00018f;
        private const float minimumArea = 0.00000001f;
        private static readonly Vector2[] rim = BuildRim();
        private readonly Sample[] samples = new Sample[sectors * rings];
        private readonly List<Vector3> vertices = new List<Vector3>(256);
        private readonly List<Vector3> normals = new List<Vector3>(256);
        private readonly List<Vector2> coordinates = new List<Vector2>(256);
        private readonly List<int> triangles = new List<int>(sectors * rings * 6);
        private SauceSkinPatch skinPatch;
        private readonly Dictionary<Vector2, int> indices = new Dictionary<Vector2, int>(256);

        #endregion
        #region Methods
        #region Footprint

        /// <summary>Projects the brush onto the hit surface and keeps the triangles that fit.</summary>
        /// <param name="mesh">Mark mesh from the shared pool.</param>
        /// <param name="projection">Brush and ray settings for the hit surface.</param>
        /// <param name="settings">Shape and edge variation.</param>
        /// <param name="seed">Seed shared with the shader so the mesh and shader edges match.</param>
        /// <param name="skin">Bindings for marks that need to follow a skin pose.</param>
        /// <returns>True if the mesh has at least one triangle to draw.</returns>
        internal bool Build(Mesh mesh, in SauceMarkProjection projection, SurfaceTrailSettings settings, float seed, SauceSkinPatch skin)
        {
            skinPatch = skin;
            skinPatch?.Clear();
            vertices.Clear();
            normals.Clear();
            coordinates.Clear();
            triangles.Clear();
            indices.Clear();

            // Sample the brush in rings so the last ring follows its shape.
            Sample center = projection.Project(Vector2.zero);
            float variation = settings.Irregularity * (settings.Shape == SurfaceMarkShape.Rounded ? 0.04f : 0.18f);
            for (int sector = 0; sector < sectors; sector++)
            {
                float angle = sector * (2f * Mathf.PI / sectors);
                float lobes = Mathf.Sin(angle * 5f + seed) * 0.6f + Mathf.Sin(angle * 9f - seed) * 0.4f;
                Vector2 edge = rim[sector] * (0.8f + lobes * variation);
                for (int ring = 0; ring < rings; ring++)
                    samples[ring * sectors + sector] = projection.Project(edge * ((ring + 1f) / rings));
            }
            for (int sector = 0; sector < sectors; sector++)
            {
                int next = (sector + 1) % sectors;
                Refine(projection, center, samples[sector], samples[next], true);
                for (int ring = 1; ring < rings; ring++)
                {
                    int inner = (ring - 1) * sectors;
                    int outer = ring * sectors;
                    Refine(projection, samples[inner + sector], samples[outer + sector], samples[outer + next], true);
                    Refine(projection, samples[inner + sector], samples[outer + next], samples[inner + next], true);
                }
            }
            // If rays miss around a fold or cut edge, keep a small mark on the triangle the drop hit.
            if (projection.Impact is SpraySurfaceHit hit && !indices.ContainsKey(Vector2.zero)
                && !projection.Surface.FaceMaterial(hit.Triangle).HasMask)
                AnchorContact(projection, hit);
            if (triangles.Count == 0)
                return false;

            // Upload the vertices that stayed on the surface.
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, coordinates);
            mesh.SetTriangles(triangles, 0, true);
            return true;
        }

        /// <summary>Keeps a small mark inside the triangle hit by the drop.</summary>
        /// <param name="projection">Brush plane and mesh hit by the drop.</param>
        /// <param name="hit">Hit triangle and its vertex weights.</param>
        private void AnchorContact(in SauceMarkProjection projection, in SpraySurfaceHit hit)
        {
            Sample contact = new Sample(Vector2.zero, hit, true);
            Vector3 normal = projection.Normal(contact);
            Vector3 center = hit.Barycentric;
            int origin = Index(projection, contact);
            int first = vertices.Count;
            for (int corner = 0; corner < 3; corner++)
            {
                Vector3 weights = Vector3.zero;
                weights[corner] = 1f;
                Vector3 vertex = projection.Surface.Point(hit.Triangle, weights, out _);
                float distance = projection.Coordinates(vertex).magnitude;
                if (distance > 0.7f)
                    weights = Vector3.LerpUnclamped(center, weights, 0.7f / distance);
                Vector3 point = projection.Surface.Point(hit.Triangle, weights, out _);
                Vector2 uv = projection.Coordinates(point);
                vertices.Add(projection.Position(point, hit));
                normals.Add(normal);
                coordinates.Add(uv * 0.5f + Vector2.one * 0.5f);
                skinPatch?.AddBinding(projection.Surface, hit.Triangle, weights, normal);
                triangles.Add(origin);
                triangles.Add(first + corner);
                triangles.Add(first + (corner + 1) % 3);
            }
        }

        /// <summary>Builds the ring of directions shared by all marks.</summary>
        /// <returns>Unit directions ordered around the brush.</returns>
        private static Vector2[] BuildRim()
        {
            Vector2[] points = new Vector2[sectors];
            for (int index = 0; index < points.Length; index++)
            {
                float angle = index * (2f * Mathf.PI / sectors);
                points[index] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return points;
        }

        #endregion
        #region Conforming Triangles

        /// <summary>Keeps triangles that fit the surface. Splits each original triangle at most once to check edges.</summary>
        /// <param name="projection">Mapping onto the receiving surface.</param>
        /// <param name="first">First sample corner.</param>
        /// <param name="second">Second sample corner.</param>
        /// <param name="third">Third sample corner.</param>
        /// <param name="subdivide">Whether another level of sampling is available.</param>
        private void Refine(in SauceMarkProjection projection, in Sample first, in Sample second, in Sample third, bool subdivide)
        {
            if (!first.Valid && !second.Valid && !third.Valid)
                return;
            bool complete = first.Valid && second.Valid && third.Valid;
            if (complete && projection.SameFace(first, second, third))
            {
                Add(projection, first, second, third);
                return;
            }

            // Test the edge midpoints for gaps or abrupt changes in depth.
            Sample ab = projection.Project((first.UV + second.UV) * 0.5f);
            Sample bc = projection.Project((second.UV + third.UV) * 0.5f);
            Sample ca = projection.Project((third.UV + first.UV) * 0.5f);
            if (complete && Matches(first, second, ab) && Matches(second, third, bc) && Matches(third, first, ca)
                && CenterMatches(projection, first, second, third))
            {
                Add(projection, first, second, third);
                return;
            }
            if (subdivide)
            {
                Refine(projection, first, ab, ca, false);
                Refine(projection, ab, second, bc, false);
                Refine(projection, ca, bc, third, false);
                Refine(projection, ab, bc, ca, false);
            }
            else if (!complete)
                Trim(projection, first, second, third);
        }

        /// <summary>Clips a triangle to the edge of the surface.</summary>
        /// <param name="projection">Mapping onto the receiving surface.</param>
        /// <param name="first">First sample corner.</param>
        /// <param name="second">Second sample corner.</param>
        /// <param name="third">Third sample corner.</param>
        private void Trim(in SauceMarkProjection projection, Sample first, Sample second, Sample third)
        {
            // Rotate the vertex order so the first edge crosses the boundary.
            if (first.Valid == second.Valid)
                (first, second, third) = (second, third, first);
            if (first.Valid)
            {
                Sample edge = Boundary(projection, first, second);
                if (third.Valid)
                {
                    Sample far = Boundary(projection, third, second);
                    AddIfSupported(projection, first, edge, far);
                    AddIfSupported(projection, first, far, third);
                }
                else
                    AddIfSupported(projection, first, edge, Boundary(projection, first, third));
            }
            else
            {
                Sample edge = Boundary(projection, second, first);
                if (third.Valid)
                {
                    Sample far = Boundary(projection, third, first);
                    AddIfSupported(projection, edge, second, third);
                    AddIfSupported(projection, edge, third, far);
                }
                else
                    AddIfSupported(projection, edge, second, Boundary(projection, second, third));
            }
        }

        /// <summary>Locates the edge by testing halfway between a hit and a miss.</summary>
        /// <param name="projection">Mapping onto the receiving surface.</param>
        /// <param name="inside">Known supported endpoint.</param>
        /// <param name="outside">Known unsupported endpoint.</param>
        /// <returns>Supported sample just inside the edge.</returns>
        private static Sample Boundary(in SauceMarkProjection projection, Sample inside, Sample outside)
        {
            for (int pass = 0; pass < edgePasses; pass++)
            {
                Sample middle = projection.Project((inside.UV + outside.UV) * 0.5f);
                if (middle.Valid)
                    inside = middle;
                else
                    outside = middle;
            }
            return inside;
        }

        /// <summary>Adds a clipped triangle if its center still fits the surface.</summary>
        /// <param name="projection">Mapping onto the receiving surface.</param>
        /// <param name="first">First accepted corner.</param>
        /// <param name="second">Second accepted corner.</param>
        /// <param name="third">Third accepted corner.</param>
        private void AddIfSupported(in SauceMarkProjection projection, in Sample first, in Sample second, in Sample third)
        {
            if (projection.SameFace(first, second, third) || CenterMatches(projection, first, second, third))
                Add(projection, first, second, third);
        }

        /// <summary>Tests midpoint coverage and depth along one edge.</summary>
        /// <param name="first">First projected endpoint.</param>
        /// <param name="second">Second projected endpoint.</param>
        /// <param name="middle">Projected sample halfway along the edge.</param>
        /// <returns>True when the straight edge remains within the surface tolerance.</returns>
        private static bool Matches(in Sample first, in Sample second, in Sample middle)
        {
            return middle.Valid && (middle.Hit.Point - (first.Hit.Point + second.Hit.Point) * 0.5f).sqrMagnitude <= tolerance * tolerance;
        }

        /// <summary>Checks that the center of the triangle sits on the surface.</summary>
        /// <param name="projection">Mapping onto the receiving surface.</param>
        /// <param name="first">First accepted corner.</param>
        /// <param name="second">Second accepted corner.</param>
        /// <param name="third">Third accepted corner.</param>
        /// <returns>True when the physical surface supports the triangle center.</returns>
        private static bool CenterMatches(in SauceMarkProjection projection, in Sample first, in Sample second, in Sample third)
        {
            Sample center = projection.Project((first.UV + second.UV + third.UV) / 3f);
            Vector3 expected = (first.Hit.Point + second.Hit.Point + third.Hit.Point) / 3f;
            return center.Valid && (center.Hit.Point - expected).sqrMagnitude <= tolerance * tolerance;
        }

        /// <summary>Adds a triangle if it has enough area to draw.</summary>
        /// <param name="projection">Mapping onto renderer-local geometry.</param>
        /// <param name="first">First accepted corner.</param>
        /// <param name="second">Second accepted corner.</param>
        /// <param name="third">Third accepted corner.</param>
        private void Add(in SauceMarkProjection projection, in Sample first, in Sample second, in Sample third)
        {
            Vector2 a = second.UV - first.UV;
            Vector2 b = third.UV - first.UV;
            if (Mathf.Abs(a.x * b.y - a.y * b.x) <= minimumArea)
                return;
            triangles.Add(Index(projection, first));
            triangles.Add(Index(projection, second));
            triangles.Add(Index(projection, third));
        }

        /// <summary>Reuses a vertex when two triangles share the same brush coordinate.</summary>
        /// <param name="projection">Converts surface samples to mesh space.</param>
        /// <param name="sample">Brush point that hit the surface.</param>
        /// <returns>Index in the mark mesh.</returns>
        private int Index(in SauceMarkProjection projection, in Sample sample)
        {
            if (indices.TryGetValue(sample.UV, out int index))
                return index;
            index = vertices.Count;
            indices.Add(sample.UV, index);
            Vector3 normal = projection.Normal(sample);
            skinPatch?.Add(sample.Hit, normal, sample.UV);
            vertices.Add(projection.Position(sample));
            normals.Add(normal);
            coordinates.Add(sample.UV * 0.5f + Vector2.one * 0.5f);
            return index;
        }

        #endregion
        #endregion
    }
}

