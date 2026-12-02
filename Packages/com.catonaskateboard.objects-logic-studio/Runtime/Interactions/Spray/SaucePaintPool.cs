using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Paints spray impacts onto receiving material textures and manages their runtime lifetime.</summary>
    [AddComponentMenu("")]
    internal sealed class SaucePaintPool : MonoBehaviour
    {
        #region State

        private const int surfaceCapacity = 48;
        private static SaucePaintPool instance;
        private static bool unavailable;
        private readonly Dictionary<MeshRenderer, SaucePaintSurface> surfaces = new Dictionary<MeshRenderer, SaucePaintSurface>();
        private readonly List<MeshRenderer> expired = new List<MeshRenderer>();
        private readonly List<MeshFilter> candidates = new List<MeshFilter>();
        private CommandBuffer commands;
        private Material brush;

        #endregion
        #region Methods
        #region Receivers

        /// <summary>Paints one eligible mesh receiver without changing any shared asset.</summary>
        /// <param name="receiver">Exact solid collider struck by the sauce.</param>
        /// <param name="point">World contact.</param>
        /// <param name="normal">Outward contact normal.</param>
        /// <param name="velocity">Incoming flow direction.</param>
        /// <param name="settings">Brush appearance.</param>
        /// <param name="timing">Resolved temporary or permanent lifetime.</param>
        /// <param name="colors">Liquid palette captured at emission.</param>
        /// <returns>True when an eligible painted receiver accepted this contact.</returns>
        internal static bool Deposit(Collider receiver, Vector3 point, Vector3 normal, Vector3 velocity,
            SurfaceTrailSettings settings, SurfaceMarkTiming timing, in SprayColorBlend colors)
        {
            if (receiver == null || receiver.isTrigger || normal.sqrMagnitude < 0.000001f || unavailable)
                return false;
            if (instance == null)
            {
                Shader shader = Resources.Load<Shader>("SauceTexturePaint");
                if (shader == null || !shader.isSupported || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                {
                    unavailable = true;
                    return false;
                }
                GameObject root = new GameObject("Sauce Texture Paint");
                DontDestroyOnLoad(root);
                instance = root.AddComponent<SaucePaintPool>();
                instance.Initialize(shader);
            }
            SaucePaintSurface surface = instance.Resolve(receiver, point);
            if (surface == null)
                return false;
            surface.Deposit(point, normal.normalized, velocity, settings, timing, colors, instance.commands, instance.brush);
            return true;
        }

        /// <summary>Creates native drawing resources after Unity has constructed the pool component.</summary>
        /// <param name="shader">Loaded shader that writes the brush into UV space.</param>
        private void Initialize(Shader shader)
        {
            commands = new CommandBuffer { name = "Sauce Texture Paint" };
            brush = new Material(shader);
        }

        /// <summary>Finds the visible mesh associated with a collider or its Rigidbody.</summary>
        /// <param name="receiver">Collider that produced the hit.</param>
        /// <param name="point">Contact used to choose a nearby child mesh.</param>
        /// <returns>A cached painting target, or null for unsupported receivers.</returns>
        private SaucePaintSurface Resolve(Collider receiver, Vector3 point)
        {
            MeshFilter filter = receiver.GetComponentInParent<MeshFilter>();
            if (!Usable(filter, out MeshRenderer renderer) || renderer.bounds.SqrDistance(point) > 0.0004f)
            {
                // A primitive collider can be on a sibling of the visible mesh below the same body.
                Rigidbody body = receiver.attachedRigidbody;
                Transform root = body != null ? body.transform : receiver.transform;
                root.GetComponentsInChildren(false, candidates);
                float bestDistance = 0.04f;
                filter = null;
                renderer = null;
                foreach (MeshFilter candidate in candidates)
                    if (Usable(candidate, out MeshRenderer visible))
                    {
                        float distance = visible.bounds.SqrDistance(point);
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            filter = candidate;
                            renderer = visible;
                        }
                    }
                candidates.Clear();
            }
            if (renderer == null)
                return null;
            if (surfaces.TryGetValue(renderer, out SaucePaintSurface current))
                return current;
            if (surfaces.Count >= surfaceCapacity)
                return null;
            current = new SaucePaintSurface(filter, renderer);
            if (!current.CanPaint)
            {
                current.Dispose();
                return null;
            }
            surfaces.Add(renderer, current);
            return current;
        }

        /// <summary>Tests mesh and renderer properties needed for the UV brush pass.</summary>
        /// <param name="filter">Candidate visible mesh.</param>
        /// <param name="renderer">Receives the renderer on the same transform.</param>
        /// <returns>True when the mesh exposes position, normals and UV0 to the GPU.</returns>
        private static bool Usable(MeshFilter filter, out MeshRenderer renderer)
        {
            renderer = null;
            return filter != null && filter.sharedMesh is Mesh mesh && mesh != null
                && mesh.HasVertexAttribute(VertexAttribute.TexCoord0) && mesh.HasVertexAttribute(VertexAttribute.Normal)
                && filter.TryGetComponent(out renderer) && renderer.enabled && renderer.gameObject.activeInHierarchy;
        }

        #endregion
        #region Lifetime

        /// <summary>Applies pending GPU work, advances fades and releases unused receiver textures.</summary>
        private void LateUpdate()
        {
            float now = Time.time;
            foreach (KeyValuePair<MeshRenderer, SaucePaintSurface> entry in surfaces)
            {
                SaucePaintSurface surface = entry.Value;
                if (surface.IsCurrent())
                    surface.Refresh(now, commands, brush);
                else
                {
                    expired.Add(entry.Key);
                    continue;
                }
                if (!surface.HasPaint)
                    expired.Add(entry.Key);
            }
            if (commands.sizeInBytes > 0)
            {
                Graphics.ExecuteCommandBuffer(commands);
                commands.Clear();
            }
            foreach (MeshRenderer renderer in expired)
            {
                surfaces[renderer].Dispose();
                surfaces.Remove(renderer);
            }
            expired.Clear();
        }

        /// <summary>Releases native shader, commands and textures when the play session ends.</summary>
        private void OnDestroy()
        {
            commands?.Release();
            foreach (SaucePaintSurface surface in surfaces.Values)
                surface.Dispose();
            if (brush != null)
                Destroy(brush);
            if (instance == this)
                instance = null;
        }

        /// <summary>Clears paint when Unity enters Play with managed state retained.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            if (instance != null)
                Destroy(instance.gameObject);
            instance = null;
            unavailable = false;
        }

        #endregion
        #endregion
    }
}

