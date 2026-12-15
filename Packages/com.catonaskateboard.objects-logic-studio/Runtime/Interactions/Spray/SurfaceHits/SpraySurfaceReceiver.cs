using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Finds the nearest mesh triangle a drop can hit.</summary>
    internal static class SpraySurfaceReceiver
    {
        #region State
        private static readonly Dictionary<Renderer, SpraySurface> registered = new Dictionary<Renderer, SpraySurface>();
        private static readonly Dictionary<Mesh, SprayRigidMesh> rigidMeshes = new Dictionary<Mesh, SprayRigidMesh>();
        private static readonly List<SpraySurface> visible = new List<SpraySurface>();
        private static readonly List<Renderer> expired = new List<Renderer>();
        private static readonly List<Renderer> children = new List<Renderer>();
        private static double sampled = -1d;
        private static int frame = -1;
        private static bool initialized;
        private static bool stopping;

        #endregion
        #region Methods
        #region Lifecycle
        /// <summary>Clears the old surface cache and registers cleanup for this Play session.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void BindSession()
        {
            Stop();
            stopping = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
            UnityEditor.EditorApplication.quitting += Stop;
#else
            Application.quitting += Stop;
#endif
        }

#if UNITY_EDITOR
        /// <summary>Releases baked skin meshes before returning to Edit Mode.</summary>
        /// <param name="state">Current Play Mode change.</param>
        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
                Stop();
        }
#endif

        /// <summary>Stops queries and frees cached poses when Play ends or Unity closes.</summary>
        private static void Stop()
        {
            stopping = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.quitting -= Stop;
#else
            Application.quitting -= Stop;
#endif
            SceneManager.sceneLoaded -= Loaded;
            // Only baked poses belong to this cache.
            foreach (SpraySurface surface in registered.Values)
                surface.Skin?.Dispose();
            registered.Clear();
            rigidMeshes.Clear();
            visible.Clear();
            expired.Clear();
            children.Clear();
            initialized = false;
            sampled = -1d;
        }
        #endregion
        #region Discovery
        /// <summary>Registers scenery, including renderers without Object Item, when a burst starts.</summary>
        internal static void Discover()
        {
            if (stopping)
                return;
            if (!initialized)
            {
                initialized = true;
                SceneManager.sceneLoaded += Loaded;
            }
            foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                Register(renderer);
            sampled = -1d;
        }

        /// <summary>Adds mesh renderers when a scene loads.</summary>
        /// <param name="loaded">Scene that just finished loading.</param>
        /// <param name="mode">Unity scene loading mode.</param>
        private static void Loaded(Scene loaded, LoadSceneMode mode)
        {
            foreach (GameObject root in loaded.GetRootGameObjects())
                Include(root);
        }

        /// <summary>Refreshes the mesh renderers on a spawned or changed object.</summary>
        /// <param name="root">Object whose renderers may have changed.</param>
        internal static void Include(GameObject root)
        {
            if (stopping || !initialized || !root.scene.IsValid())
                return;
            root.GetComponentsInChildren(true, children);
            foreach (Renderer renderer in children)
                Register(renderer);
            children.Clear();
            sampled = -1d;
        }

        /// <summary>Keeps the renderer. The first nearby drop will request its mesh data.</summary>
        /// <param name="renderer">Scene renderer to track.</param>
        private static void Register(Renderer renderer)
        {
            if (renderer is not (MeshRenderer or SkinnedMeshRenderer))
                return;
            if (registered.TryGetValue(renderer, out SpraySurface existing))
            {
                existing.RefreshMaterials();
                return;
            }
            if (renderer.GetComponentInParent<LiquidPool>(true) != null)
                return;
            MeshFilter filter = null;
            if (renderer is MeshRenderer && !renderer.TryGetComponent(out filter))
                return;
            registered.Add(renderer, new SpraySurface(renderer, filter));
            sampled = -1d;
        }

        /// <summary>Refreshes the active renderer bounds once per frame or physics step.</summary>
        private static void Synchronize()
        {
            if (!initialized)
                Discover();
            if (sampled == Time.timeAsDouble && frame == Time.frameCount)
                return;
            sampled = Time.timeAsDouble;
            frame = Time.frameCount;
            visible.Clear();
            // Use world bounds to skip distant meshes before testing their faces.
            foreach (SpraySurface surface in registered.Values)
            {
                Renderer renderer = surface.Renderer;
                if (renderer == null)
                {
                    expired.Add(renderer);
                    continue;
                }
                Mesh mesh = surface.Mesh;
                if (surface.Rigid != null && surface.Rigid.Source != mesh)
                    Release(surface);
                if (!IsVisible(renderer) || mesh == null || mesh.vertexCount < 3)
                    continue;
                surface.Bounds = renderer.bounds;
                surface.Layer = 1 << renderer.gameObject.layer;
                visible.Add(surface);
            }
            foreach (Renderer renderer in expired)
            {
                SpraySurface surface = registered[renderer];
                Release(surface);
                surface.Skin?.Dispose();
                registered.Remove(renderer);
            }
            expired.Clear();
        }

        /// <summary>Releases rigid geometry after its last receiver changes mesh or is destroyed.</summary>
        /// <param name="surface">Receiver that used the mesh.</param>
        private static void Release(SpraySurface surface)
        {
            SprayRigidMesh shape = surface.Rigid;
            if (shape == null)
                return;
            surface.Rigid = null;
            if (--shape.Users == 0)
                rigidMeshes.Remove(shape.Source);
        }
        #endregion
        #region Queries
        /// <summary>Finds the nearest drawn triangle along a cursor ray or liquid segment.</summary>
        /// <param name="ray">World trajectory.</param>
        /// <param name="distance">Maximum travel in metres.</param>
        /// <param name="layers">Accepted renderer layers.</param>
        /// <param name="source">Bottle excluded from this query.</param>
        /// <param name="player">Optional owner whose carried tools are excluded.</param>
        /// <param name="hit">Triangle contact in world space.</param>
        /// <returns>True when a visible face intersects the segment.</returns>
        internal static bool Cast(Ray ray, float distance, int layers, Transform source, Transform player, out SpraySurfaceHit hit)
        {
            hit = default;
            if (stopping || distance <= 0f || layers == 0)
                return false;
            Synchronize();
            foreach (SpraySurface surface in visible)
            {
                // Skip distant renderers before checking who owns them or reading their triangles.
                if ((surface.Layer & layers) == 0 || !SprayTriangleTree.InRange(surface.Bounds, ray, distance))
                    continue;
                Renderer candidate = surface.Renderer;
                if (!IsVisible(candidate) || source != null && candidate.transform.IsChildOf(source)
                    || player != null && (candidate.transform.IsChildOf(player)
                        || candidate.GetComponentInParent<ObjectGrab>() is ObjectGrab grab && grab.Carrier == player))
                    continue;
                Mesh mesh = surface.Mesh;
                if (mesh == null)
                    continue;
                if (surface.Skin == null && (surface.Rigid == null || surface.Rigid.Source != mesh))
                {
                    Release(surface);
                    if (!rigidMeshes.TryGetValue(mesh, out SprayRigidMesh shape))
                        rigidMeshes.Add(mesh, shape = new SprayRigidMesh(mesh));
                    shape.Users++;
                    surface.Rigid = shape;
                }
                surface.Prepare(mesh);
                if (!surface.Raycast(ray, distance, out SpraySurfaceHit contact))
                    continue;
                distance = contact.Distance;
                hit = contact;
            }
            return hit.Surface != null;
        }

        /// <summary>Tests the renderer's draw flags before checking its mesh.</summary>
        /// <param name="renderer">Scene renderer to test.</param>
        /// <returns>True for an active renderer that can draw more than shadows.</returns>
        internal static bool IsVisible(Renderer renderer) => renderer != null && renderer.enabled
            && !renderer.forceRenderingOff && renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly && renderer.gameObject.activeInHierarchy;
        #endregion
        #endregion
    }
}
