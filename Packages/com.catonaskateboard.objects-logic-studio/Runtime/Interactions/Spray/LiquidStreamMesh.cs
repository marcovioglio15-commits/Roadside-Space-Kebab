using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Renders all pooled sauce as connected round columns, with free droplets only after breakup.</summary>
    internal sealed class LiquidStreamMesh : IDisposable
    {
        #region State
        private const int sides = 8;
        private const int curveSections = 4;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly Vector3[] sphereVertices;
        private readonly int[] sphereTriangles;
        private readonly Vector2[] circle = new Vector2[sides];
        private readonly List<Vector3> vertices;
        private readonly List<Vector3> normals;
        private readonly List<Color> colors;
        private readonly List<Vector2> surfaces;
        private readonly List<int> triangles;
        #endregion
        #region Methods
        #region Lifetime
        /// <summary>Allocates one mesh and fixed-capacity buffers for the entire physical pool.</summary>
        /// <param name="root">World-space pool root, never parented to a moving source.</param>
        /// <param name="material">Shared glossy liquid material.</param>
        /// <param name="sphere">Shared unit sphere used for detached drops and leading tips.</param>
        /// <param name="capacity">Maximum physical samples represented by the mesh.</param>
        internal LiquidStreamMesh(Transform root, Material material, Mesh sphere, int capacity)
        {
            sphereVertices = sphere.vertices;
            sphereTriangles = sphere.triangles;
            int vertexCapacity = capacity * (sphereVertices.Length + 2 * sides * (curveSections + 1));
            vertices = new List<Vector3>(vertexCapacity);
            normals = new List<Vector3>(vertexCapacity);
            colors = new List<Color>(vertexCapacity);
            surfaces = new List<Vector2>(vertexCapacity);
            triangles = new List<int>(capacity * (sphereTriangles.Length + 2 * sides * 6 * curveSections));
            for (int side = 0; side < sides; side++)
            {
                float angle = side * Mathf.PI * 2f / sides;
                circle[side] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            GameObject appearance = new GameObject("Sauce Columns");
            appearance.layer = 2;
            appearance.transform.SetParent(root, false);
            mesh = new Mesh { name = "Sauce Columns" };
            mesh.MarkDynamic();
            appearance.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = appearance.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Releases only the owned dynamic mesh; the pool owns its child renderer and material.</summary>
        public void Dispose()
        {
            if (mesh != null)
                UnityEngine.Object.Destroy(mesh);
        }
        #endregion
        #region Geometry
        /// <summary>Follows interpolated physics once per rendered frame without per-sample renderers or buffer allocations.</summary>
        /// <param name="droplets">Bounded physical samples, including short-lived impact endpoints.</param>
        internal void Refresh(LiquidDroplet[] droplets)
        {
            vertices.Clear();
            normals.Clear();
            colors.Clear();
            surfaces.Clear();
            triangles.Clear();
            foreach (LiquidDroplet droplet in droplets)
            {
                if (droplet == null || !droplet.gameObject.activeSelf)
                    continue;
                LiquidDroplet previous = droplet.Previous;
                bool joinsOutlet = droplet.JoinsOutlet;
                Vector3 position = droplet.Position;
                Vector3 outlet = joinsOutlet ? droplet.Source.Outlet : position;
                Vector3 end = previous?.Position ?? position;
                Color tint = ColorFor(droplet);
                // A folded path breaks into droplets instead of drawing a narrow loop during a sharp reversal.
                if (previous != null && TryBend(droplet.Next?.Position ?? outlet, position, end, out Vector3 startDirection))
                {
                    // Both spans at a sample share the tangent between its neighbouring samples.
                    TryBend(position, end, previous.Previous?.Position ?? end, out Vector3 endDirection);
                    Column(position, end, startDirection, endDirection, droplet.Radius, previous.Radius,
                        tint, ColorFor(previous), droplet.Gloss);
                }
                else if (!droplet.Impacted)
                    Drop(droplet, position, tint);
                if (joinsOutlet)
                {
                    TryBend(outlet, position, end, out Vector3 endDirection);
                    Column(outlet, position, droplet.Source.OutletDirection, endDirection,
                        droplet.Radius, droplet.Radius, tint, tint, droplet.Gloss);
                }
            }
            // An idle pool keeps no visible geometry and performs no mesh uploads.
            renderer.enabled = vertices.Count > 0;
            if (vertices.Count == 0)
                return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, surfaces);
            mesh.SetTriangles(triangles, 0, true);
        }

        /// <summary>Connects two physical points with a rounded section that follows the neighbouring directions.</summary>
        /// <param name="start">Younger sample or nozzle.</param>
        /// <param name="end">Older sample or surface endpoint.</param>
        /// <param name="startDirection">Tangent where the section starts.</param>
        /// <param name="endDirection">Tangent where the section ends.</param>
        /// <param name="startRadius">Column width at the younger sample.</param>
        /// <param name="endRadius">Column width at the older sample.</param>
        /// <param name="startColor">Younger sample colour and lifetime opacity.</param>
        /// <param name="endColor">Older sample colour and lifetime opacity.</param>
        /// <param name="gloss">Wet-surface highlight strength.</param>
        private void Column(Vector3 start, Vector3 end, Vector3 startDirection, Vector3 endDirection, float startRadius, float endRadius,
            Color startColor, Color endColor, float gloss)
        {
            Vector3 chord = end - start;
            float length = chord.magnitude;
            if (length < 0.0001f)
                return;

            // Short tangents keep the interpolated tube from looping around a sharp turn.
            Vector3 axis = chord / length;
            Vector3 incoming = LimitTangent(startDirection, axis, length);
            Vector3 outgoing = LimitTangent(endDirection, axis, length);
            float bend = ((incoming - chord).sqrMagnitude + (outgoing - chord).sqrMagnitude) / (length * length);
            int sections = bend switch { > 0.06f => curveSections, > 0.001f => 2, _ => 1 };
            Vector3 quadratic = 3f * chord - 2f * incoming - outgoing;
            Vector3 cubic = incoming + outgoing - 2f * chord;
            int offset = vertices.Count;

            // Extend the same ring through each subdivision to keep the curve watertight.
            for (int ring = 0; ring <= sections; ring++)
            {
                float t = (float)ring / sections;
                Vector3 center = start + t * (incoming + t * (quadratic + t * cubic));
                Vector3 tangent = incoming + t * (2f * quadratic + t * 3f * cubic);
                Vector3 direction = tangent.sqrMagnitude > 0.00000001f ? tangent.normalized : axis;
                Vector3 right = Vector3.Cross(direction, Mathf.Abs(direction.y) < 0.95f ? Vector3.up : Vector3.right).normalized;
                Vector3 up = Vector3.Cross(right, direction);
                float radius = Mathf.Lerp(startRadius, endRadius, t);
                Color color = Color.Lerp(startColor, endColor, t);
                for (int side = 0; side < sides; side++)
                {
                    Vector3 normal = right * circle[side].x + up * circle[side].y;
                    Vertex(center + normal * radius, normal, color, gloss);
                }
            }
            for (int ring = 0; ring < sections; ring++, offset += sides)
                for (int side = 0; side < sides; side++)
                {
                    int next = (side + 1) % sides;
                    triangles.Add(offset + side);
                    triangles.Add(offset + sides + side);
                    triangles.Add(offset + next);
                    triangles.Add(offset + next);
                    triangles.Add(offset + sides + side);
                    triangles.Add(offset + sides + next);
                }
        }

        /// <summary>Finds a shared tangent for unequal spans and ends the tube smoothly at a reversal.</summary>
        /// <param name="before">Point preceding the ring.</param>
        /// <param name="center">Physical sample that owns the ring.</param>
        /// <param name="after">Point following the ring.</param>
        /// <param name="tangent">Bisector for a continuous bend, or the end tangent for a broken tube.</param>
        /// <returns>True when the outgoing section can join without folding back on itself.</returns>
        private static bool TryBend(Vector3 before, Vector3 center, Vector3 after, out Vector3 tangent)
        {
            Vector3 incoming = (center - before).normalized;
            Vector3 outgoing = (after - center).normalized;
            bool continuous = Vector3.Dot(incoming, outgoing) >= -0.5f;
            tangent = continuous ? incoming + outgoing : incoming;
            return continuous;
        }

        /// <summary>Limits the reach of a tangent without rotating a forward-facing bend.</summary>
        /// <param name="direction">Direction suggested by the neighbouring samples.</param>
        /// <param name="axis">Normalized chord from the section's start to its end.</param>
        /// <param name="length">World length of the chord.</param>
        /// <returns>Forward tangent scaled to the current spacing.</returns>
        private static Vector3 LimitTangent(Vector3 direction, Vector3 axis, float length)
        {
            Vector3 unit = direction.normalized;
            return unit * (length * Mathf.Clamp01(Vector3.Dot(unit, axis)));
        }

        /// <summary>Draws a compact free drop when age, impact or stretching breaks the column.</summary>
        /// <param name="droplet">Unconnected physical sample.</param>
        /// <param name="position">Current rendered position of the sample.</param>
        /// <param name="color">Current sample color and opacity.</param>
        private void Drop(LiquidDroplet droplet, Vector3 position, Color color)
        {
            int offset = vertices.Count;
            foreach (Vector3 point in sphereVertices)
                Vertex(position + point * droplet.Radius, point, color, droplet.Gloss);
            foreach (int index in sphereTriangles)
                triangles.Add(offset + index);
        }

        /// <summary>Stores one vertex in the reusable geometry streams.</summary>
        /// <param name="position">World coordinate inside the identity-transform pool.</param>
        /// <param name="normal">Outward unit surface normal.</param>
        /// <param name="color">Colour including opacity.</param>
        /// <param name="gloss">Wet highlight response.</param>
        private void Vertex(Vector3 position, Vector3 normal, Color color, float gloss)
        {
            vertices.Add(position);
            normals.Add(normal);
            colors.Add(color);
            surfaces.Add(new Vector2(gloss, 0f));
        }

        /// <summary>Combines authored opacity with airborne lifetime fading.</summary>
        /// <param name="droplet">Sample whose colour is retained after its source disappears.</param>
        /// <returns>Final vertex colour.</returns>
        private static Color ColorFor(LiquidDroplet droplet)
        {
            Color color = droplet.Tint;
            color.a *= droplet.Opacity;
            return color;
        }
        #endregion
        #endregion
    }
}
