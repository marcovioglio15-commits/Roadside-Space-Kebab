using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Queries visible mesh triangles in a separate physics scene. Gameplay colliders keep their original shape.</summary>
    internal static class SpraySurfaceReceiver
    {
        #region State

        /// <summary>Shares a cooked collider while at least one receiver still uses its source mesh.</summary>
        private sealed class Shape
        {
            internal Mesh Mesh;
            internal MeshCollider Collider;
            internal int Users;
        }

        /// <summary>Pairs a renderer with its lightweight search bounds.</summary>
        private sealed class Surface
        {
            internal Renderer Renderer;
            internal MeshFilter Filter;
            internal BoxCollider Bounds;
            internal SpraySkin Skin;
            internal Shape RigidShape;
            internal Mesh Mesh => Filter != null ? Filter.sharedMesh : Skin?.Source;
        }

        private static readonly Dictionary<Collider, Surface> surfaces = new Dictionary<Collider, Surface>();
        private static readonly Dictionary<Renderer, Surface> registered = new Dictionary<Renderer, Surface>();
        private static readonly List<Collider> expired = new List<Collider>();
        private static readonly List<Renderer> children = new List<Renderer>();
        private static Collider[] candidates = new Collider[16];
        private static readonly Dictionary<Mesh, Shape> shapes = new Dictionary<Mesh, Shape>();
        private static GameObject triangles;
        private static Scene scene;
        private static PhysicsScene physics;
        private static double sampled = -1d;
        private static int frame = -1;
        private static bool stopping;

        #endregion
        #region Methods
        #region Discovery

        /// <summary>Rearms the spray queries for a fresh play session, including sessions without domain reload.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void BindSession()
        {
            Reset();
            stopping = false;
            Application.quitting -= Stop;
            Application.quitting += Stop;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        }

#if UNITY_EDITOR
        /// <summary>Releases native query shapes before Unity leaves Play Mode.</summary>
        /// <param name="state">Current editor play mode transition.</param>
        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
                Stop();
        }
#endif

        /// <summary>Releases temporary physics shapes while their owning physics scene is still alive.</summary>
        private static void Stop()
        {
            stopping = true;
            Application.quitting -= Stop;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
#endif
            if (scene.IsValid() && scene.isLoaded)
            {
                // All query boxes share this root, so no standalone shapes reach the scene's final teardown.
                if (triangles != null)
                {
#if UNITY_EDITOR
                    UnityEngine.Object.DestroyImmediate(triangles);
#else
                    triangles.SetActive(false);
                    UnityEngine.Object.Destroy(triangles);
#endif
                }
                SceneManager.UnloadSceneAsync(scene);
            }
            Reset();
        }

        /// <summary>Discards native scene references when a query scene goes away.</summary>
        private static void Reset()
        {
            SceneManager.sceneLoaded -= Loaded;
            foreach (Surface surface in registered.Values)
                surface.Skin?.Dispose();
            registered.Clear();
            surfaces.Clear();
            shapes.Clear();
            triangles = null;
            scene = default;
            sampled = -1d;
        }

        /// <summary>Includes static scenery and inactive meshes when an additive scene opens.</summary>
        /// <param name="loaded">Scene that just finished loading.</param>
        /// <param name="mode">Unity scene loading mode.</param>
        private static void Loaded(Scene loaded, LoadSceneMode mode)
        {
            if (loaded != scene)
                foreach (GameObject root in loaded.GetRootGameObjects())
                    Include(root);
        }

        /// <summary>Discovers scenery added between bursts, including objects without item components.</summary>
        internal static void Discover()
        {
            if (!stopping && scene.IsValid())
                foreach (Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                    Register(renderer);
        }

        /// <summary>Registers mesh filters below a newly spawned or reassembled item.</summary>
        /// <param name="root">Scene branch containing possible receivers.</param>
        internal static void Include(GameObject root)
        {
            if (stopping || !scene.IsValid() || !root.scene.IsValid())
                return;
            root.GetComponentsInChildren(true, children);
            foreach (Renderer renderer in children)
                Register(renderer);
            children.Clear();
        }

        /// <summary>Adds a search volume without cooking the underlying mesh.</summary>
        /// <param name="renderer">Live visual supplying the mesh, layer and pose.</param>
        private static void Register(Renderer renderer)
        {
            if (renderer is not (MeshRenderer or SkinnedMeshRenderer) || registered.ContainsKey(renderer)
                || renderer.GetComponentInParent<LiquidPool>(true) != null)
                return;
            MeshFilter filter = null;
            if (renderer is MeshRenderer && !renderer.TryGetComponent(out filter))
                return;
            GameObject root = new GameObject("Spray Surface") { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.SetParent(triangles.transform, false);
            BoxCollider shape = root.AddComponent<BoxCollider>();
            shape.enabled = false;
            Surface surface = new Surface { Renderer = renderer, Filter = filter, Bounds = shape,
                Skin = renderer is SkinnedMeshRenderer skinned ? new SpraySkin(skinned) : null };
            registered.Add(renderer, surface);
            surfaces.Add(shape, surface);
            sampled = -1d;
        }

        /// <summary>Refreshes surface pose and visibility once for all queries in the same simulation step.</summary>
        private static void Synchronize()
        {
            if (!scene.IsValid())
            {
                Reset();
                scene = SceneManager.CreateScene("Spray Surface Queries", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                physics = scene.GetPhysicsScene();
                triangles = new GameObject("Spray Triangle Queries") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(triangles, scene);
                Discover();
                SceneManager.sceneLoaded += Loaded;
            }
            if (sampled == Time.timeAsDouble && frame == Time.frameCount)
                return;
            sampled = Time.timeAsDouble;
            frame = Time.frameCount;
            bool moved = false;
            foreach (Surface surface in surfaces.Values)
            {
                Renderer renderer = surface.Renderer;
                BoxCollider shape = surface.Bounds;
                if (renderer == null || surface.Filter == null && surface.Skin == null)
                {
                    expired.Add(shape);
                    continue;
                }
                Mesh mesh = surface.Mesh;
                if (surface.RigidShape != null && surface.RigidShape.Mesh != mesh)
                    Release(surface);
                Bounds bounds = renderer.bounds;
                bool visible = IsVisible(renderer) && mesh != null && mesh.vertexCount >= 3 && bounds.size.sqrMagnitude > 0f;
                if (shape.enabled != visible)
                    shape.enabled = visible;
                if (!visible)
                    continue;
                if (shape.gameObject.layer != renderer.gameObject.layer)
                    shape.gameObject.layer = renderer.gameObject.layer;
                // World bounds include parent scale, shear and the renderer's custom bounds.
                if (shape.center != bounds.center || shape.size != bounds.size)
                {
                    shape.center = bounds.center;
                    shape.size = bounds.size;
                    moved = true;
                }
            }
            // Remove unloaded receivers before running the native broad phase.
            foreach (Collider shape in expired)
            {
                Release(surfaces[shape]);
                surfaces[shape].Skin?.Dispose();
                registered.Remove(surfaces[shape].Renderer);
                surfaces.Remove(shape);
                shape.enabled = false;
                UnityEngine.Object.Destroy(shape.gameObject);
            }
            expired.Clear();
            if (moved)
                Physics.SyncTransforms();
        }

        #endregion
        #region Queries

        /// <summary>Finds the first rendered face along a cursor ray or droplet segment.</summary>
        /// <param name="ray">World trajectory.</param>
        /// <param name="distance">Maximum travel in metres.</param>
        /// <param name="layers">Accepted renderer layers.</param>
        /// <param name="source">Bottle excluded from this query.</param>
        /// <param name="player">Optional carried-weapon owner to skip.</param>
        /// <param name="hit">Triangle contact in world space.</param>
        /// <param name="renderer">Actual scene mesh under that contact.</param>
        /// <returns>True when a visible face intersects the segment.</returns>
        internal static bool Cast(Ray ray, float distance, int layers, Transform source, Transform player,
            out RaycastHit hit, out Renderer renderer)
        {
            if (stopping)
            {
                hit = default;
                renderer = null;
                return false;
            }
            Synchronize();
            // A thin oriented volume also finds surfaces whose bounds enclose the ray origin.
            Vector3 center = ray.GetPoint(distance * 0.5f);
            Vector3 half = new Vector3(0.0001f, 0.0001f, distance * 0.5f);
            Quaternion rotation = Quaternion.FromToRotation(Vector3.forward, ray.direction);
            int count;
            while ((count = physics.OverlapBox(center, half, candidates, rotation, layers, QueryTriggerInteraction.Ignore)) == candidates.Length)
                Array.Resize(ref candidates, candidates.Length * 2);
            hit = default;
            renderer = null;
            for (int index = 0; index < count; index++)
            {
                if (!surfaces.TryGetValue(candidates[index], out Surface surface))
                    continue;
                Renderer candidate = surface.Renderer;
                if (!IsVisible(candidate) || source != null && candidate.transform.IsChildOf(source)
                    || player != null && (candidate.transform.IsChildOf(player)
                        || candidate.GetComponentInParent<ObjectGrab>() is ObjectGrab grab && grab.Carrier == player))
                    continue;
                Mesh mesh = surface.Mesh;
                if (mesh == null)
                    continue;
                // Cache native triangle acceleration only for meshes actually encountered by a jet or cursor.
                MeshCollider shape = surface.Skin != null ? surface.Skin.Collider(triangles) : RigidCollider(surface, mesh);
                Matrix4x4 toLocal = candidate.worldToLocalMatrix;
                if (!Raycast(shape, toLocal, candidate.localToWorldMatrix, ray, distance, out RaycastHit contact, surface.Skin))
                    continue;
                distance = contact.distance;
                hit = contact;
                renderer = candidate;
            }
            return renderer != null;
        }

        /// <summary>Acquires the shared triangle shape the first time a shot crosses this renderer.</summary>
        /// <param name="surface">Receiver that retains the shape.</param>
        /// <param name="mesh">Current visual mesh.</param>
        /// <returns>Native collider in mesh-local coordinates.</returns>
        private static MeshCollider RigidCollider(Surface surface, Mesh mesh)
        {
            if (surface.RigidShape != null)
                return surface.RigidShape.Collider;
            if (!shapes.TryGetValue(mesh, out Shape shape))
            {
                shape = new Shape { Mesh = mesh, Collider = triangles.AddComponent<MeshCollider>() };
                shape.Collider.sharedMesh = mesh;
                shapes.Add(mesh, shape);
            }
            shape.Users++;
            surface.RigidShape = shape;
            return shape.Collider;
        }

        /// <summary>Releases native triangle data after the last receiver is replaced or unloaded.</summary>
        /// <param name="surface">Receiver that lost the mesh.</param>
        private static void Release(Surface surface)
        {
            Shape shape = surface.RigidShape;
            if (shape == null)
                return;
            surface.RigidShape = null;
            if (--shape.Users > 0)
                return;
            shapes.Remove(shape.Mesh);
            UnityEngine.Object.Destroy(shape.Collider);
        }

        /// <summary>Intersects an unscaled mesh and maps the contact back through its full renderer transform.</summary>
        /// <param name="shape">Identity-space triangle collider shared by instances of this mesh.</param>
        /// <param name="toLocal">World to receiver matrix.</param>
        /// <param name="toWorld">Receiver to world matrix.</param>
        /// <param name="ray">Unit world ray.</param>
        /// <param name="distance">World travel limit.</param>
        /// <param name="hit">World point, face normal and distance.</param>
        /// <param name="skin">Optional posed mesh with per-material face culling.</param>
        /// <returns>True when the ray reaches a triangle within range.</returns>
        internal static bool Raycast(Collider shape, in Matrix4x4 toLocal, in Matrix4x4 toWorld, Ray ray, float distance,
            out RaycastHit hit, SpraySkin skin = null)
        {
            Vector3 localDirection = toLocal.MultiplyVector(ray.direction);
            float scale = localDirection.magnitude;
            hit = default;
            if (scale <= 0f)
                return false;
            Ray localRay = new Ray(toLocal.MultiplyPoint3x4(ray.origin), localDirection / scale);
            if (!(skin != null ? skin.Raycast(localRay, distance * scale, out hit) : shape.Raycast(localRay, out hit, distance * scale)))
                return false;
            hit.point = toWorld.MultiplyPoint3x4(hit.point);
            hit.normal = toLocal.transpose.MultiplyVector(hit.normal).normalized;
            hit.distance /= scale;
            return true;
        }

        /// <summary>Checks that a receiver still supplies drawable triangles.</summary>
        /// <param name="renderer">Original scene renderer.</param>
        /// <returns>True while the mesh can receive a new mark.</returns>
        internal static bool IsActive(Renderer renderer) => IsVisible(renderer)
            && registered.TryGetValue(renderer, out Surface surface) && surface.Mesh != null;

        /// <summary>Finds the pose shared by marks on one deforming receiver.</summary>
        /// <param name="renderer">Original visible geometry.</param>
        /// <returns>Skin pose cache, or null for a rigid mesh.</returns>
        internal static SpraySkin Skin(Renderer renderer) => registered.TryGetValue(renderer, out Surface surface) ? surface.Skin : null;

        /// <summary>Checks render suppression independently of the current camera.</summary>
        /// <param name="renderer">Original scene renderer.</param>
        /// <returns>True when its geometry contributes visible colour.</returns>
        internal static bool IsVisible(Renderer renderer) => renderer != null && renderer.enabled
            && !renderer.forceRenderingOff && renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly && renderer.gameObject.activeInHierarchy;

        #endregion
        #endregion
    }
}
