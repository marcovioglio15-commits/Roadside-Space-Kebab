using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Draws linked sauce drops as a jet and detached drops as spheres in one mesh.</summary>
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
        /// <summary>Creates one mesh and reserves space for the whole drop pool.</summary>
        /// <param name="root">Pool root that stays in world space.</param>
        /// <param name="material">Shared sauce material.</param>
        /// <param name="sphere">Unit sphere used to draw detached drops and jet tips.</param>
        /// <param name="capacity">Maximum number of drops to draw.</param>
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

        /// <summary>Frees the mesh. The pool releases the renderer and material.</summary>
        public void Dispose()
        {
            if (mesh != null)
                UnityEngine.Object.Destroy(mesh);
        }
        #endregion
        #region Geometry
        /// <summary>Redraws the visible jet from the interpolated drop positions each frame.</summary>
        /// <param name="droplets">Pool slots, including drops held briefly at an impact.</param>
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
                // Draw a drop at a sharp reversal to avoid looping the jet back on itself.
                if (previous != null && TryBend(droplet.Next?.Position ?? outlet, position, end, out Vector3 startDirection))
                {
                    // Adjacent spans use the same bend direction at their shared drop.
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
            // Hide the renderer and skip the upload when the pool has no visible drops.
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

        /// <summary>Draws a tube between two drops, or between the nozzle and its first drop.</summary>
        /// <param name="start">Younger sample or nozzle.</param>
        /// <param name="end">Older sample or surface endpoint.</param>
        /// <param name="startDirection">Tangent where the section starts.</param>
        /// <param name="endDirection">Tangent where the section ends.</param>
        /// <param name="startRadius">Tube radius at the younger drop.</param>
        /// <param name="endRadius">Tube radius at the older drop.</param>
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

            // Place rings along the bend, then stitch each ring to the next.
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

        /// <summary>Finds the shared direction of two spans or breaks the tube at a sharp turn.</summary>
        /// <param name="before">Point preceding the ring.</param>
        /// <param name="center">Physical sample that owns the ring.</param>
        /// <param name="after">Point following the ring.</param>
        /// <param name="tangent">Shared direction for a bend, or incoming direction at a break.</param>
        /// <returns>True when the outgoing section can join without folding back on itself.</returns>
        private static bool TryBend(Vector3 before, Vector3 center, Vector3 after, out Vector3 tangent)
        {
            Vector3 incoming = (center - before).normalized;
            Vector3 outgoing = (after - center).normalized;
            bool continuous = Vector3.Dot(incoming, outgoing) >= -0.5f;
            tangent = continuous ? incoming + outgoing : incoming;
            return continuous;
        }

        /// <summary>Shortens the tangent so the curve stays close to the span.</summary>
        /// <param name="direction">Direction suggested by the neighbouring samples.</param>
        /// <param name="axis">Normalized chord from the section's start to its end.</param>
        /// <param name="length">World length of the chord.</param>
        /// <returns>Forward tangent scaled to the current spacing.</returns>
        private static Vector3 LimitTangent(Vector3 direction, Vector3 axis, float length)
        {
            Vector3 unit = direction.normalized;
            return unit * (length * Mathf.Clamp01(Vector3.Dot(unit, axis)));
        }

        /// <summary>Draws a drop after it detaches from the jet.</summary>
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

        /// <summary>Adds one vertex and the values read by the sauce shader.</summary>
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

        /// <summary>Fades the drop as it reaches the end of its lifetime.</summary>
        /// <param name="droplet">Drop carrying its own tint and current opacity.</param>
        /// <returns>Color and opacity used by the mesh.</returns>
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
