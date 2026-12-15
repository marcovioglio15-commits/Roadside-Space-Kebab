using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps a fixed number of drops and reuses their physics bodies.</summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(1200)]
    internal sealed class LiquidPool : MonoBehaviour
    {
        #region State
        private const int capacity = 192;
        private static LiquidPool instance;
        private readonly LiquidDroplet[] droplets = new LiquidDroplet[capacity];
        private Mesh mesh;
        private Material material;
        private LiquidStreamMesh stream;
        private int cursor;
        #endregion
        #region Methods
        #region Emission
        /// <summary>Launches a drop in the next free slot.</summary>
        /// <param name="source">Bottle that fired the drop.</param>
        /// <param name="position">Nozzle position in world space.</param>
        /// <param name="velocity">Launch velocity in world space.</param>
        /// <param name="colors">Colors for the drop and its mark.</param>
        /// <param name="radius">Drop radius in metres.</param>
        /// <param name="age">Time already due for the drop in this physics step.</param>
        /// <param name="aimed">Whether the drop is aimed at the cursor point.</param>
        /// <param name="previous">Previous drop in this jet, if any.</param>
        /// <returns>The launched drop, or null if the pool is full or the shader is missing.</returns>
        internal static LiquidDroplet Emit(ObjectSpraySauce source, Vector3 position, Vector3 velocity, in SprayColorBlend colors,
            float radius, float age, bool aimed, LiquidDroplet previous)
        {
            if (instance == null)
            {
                GameObject root = new GameObject("Object Liquid Pool");
                DontDestroyOnLoad(root);
                instance = root.AddComponent<LiquidPool>();
                instance.Initialize();
            }
            if (instance.material == null)
                return null;
            for (int attempt = 0; attempt < capacity; attempt++)
            {
                LiquidDroplet droplet = instance.GetDroplet(instance.cursor);
                instance.cursor = (instance.cursor + 1) % capacity;
                if (droplet.gameObject.activeSelf)
                    continue;
                instance.enabled = true;
                droplet.Launch(source, position, velocity, in colors, radius, age, aimed, previous);
                return droplet;
            }
            return null;
        }
        /// <summary>Checks drops again when their bottle changes which gravity fields can catch them.</summary>
        /// <param name="root">Root of the changed bottle or its parent object.</param>
        internal static void IncludeSource(Transform root)
        {
            if (instance == null)
                return;
            foreach (LiquidDroplet droplet in instance.droplets)
                if (droplet != null && droplet.gameObject.activeSelf && droplet.Source != null && droplet.Source.transform.IsChildOf(root))
                    ObjectGravityGenerator.IncludeSpawn(droplet.gameObject);
        }
        #endregion
        #region Resources
        /// <summary>Creates the drop bodies and the mesh that draws the jet.</summary>
        private void Initialize()
        {
            Shader shader = Resources.Load<Shader>("SauceStream");
            if (shader == null)
            {
                Debug.LogWarning("Spray Sauce requires the SauceStream shader resource.", this);
                return;
            }
            material = new Material(shader) { name = "Liquid Runtime" };
            mesh = BuildSphere();
            stream = new LiquidStreamMesh(transform, material, mesh, capacity);
            for (int index = 0; index < droplets.Length; index++)
                GetDroplet(index);
        }

        /// <summary>Gets a drop and replaces its object if it was destroyed.</summary>
        /// <param name="index">Slot to read.</param>
        /// <returns>The drop for this slot.</returns>
        private LiquidDroplet GetDroplet(int index)
        {
            if (droplets[index] != null)
                return droplets[index];
            GameObject root = new GameObject("Sauce Droplet");
            root.SetActive(false);
            root.transform.SetParent(transform, false);
            droplets[index] = root.AddComponent<LiquidDroplet>();
            droplets[index].Initialize();
            return droplets[index];
        }


        /// <summary>Builds the sphere used to draw drops outside the jet.</summary>
        /// <returns>Unit-radius geometry with outward normals and UV coordinates.</returns>
        private static Mesh BuildSphere()
        {
            const int rings = 8;
            const int sectors = 12;
            Vector3[] vertices = new Vector3[(rings + 1) * (sectors + 1)];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[rings * sectors * 6];
            int write = 0;
            for (int ring = 0; ring <= rings; ring++)
                for (int sector = 0; sector <= sectors; sector++)
                {
                    int index = ring * (sectors + 1) + sector;
                    float latitude = Mathf.PI * ring / rings;
                    float longitude = Mathf.PI * 2f * sector / sectors;
                    vertices[index] = new Vector3(Mathf.Sin(latitude) * Mathf.Cos(longitude), Mathf.Cos(latitude),
                        Mathf.Sin(latitude) * Mathf.Sin(longitude));
                    uv[index] = new Vector2((float)sector / sectors, (float)ring / rings);
                    if (ring == rings || sector == sectors)
                        continue;
                    triangles[write++] = index;
                    triangles[write++] = index + 1;
                    triangles[write++] = index + sectors + 1;
                    triangles[write++] = index + 1;
                    triangles[write++] = index + sectors + 2;
                    triangles[write++] = index + sectors + 1;
                }
            Mesh result = new Mesh { name = "Sauce Sphere", vertices = vertices, normals = vertices, uv = uv, triangles = triangles };
            result.RecalculateBounds();
            return result;
        }
        /// <summary>Returns expired drops and draws the jet after the bottle moves.</summary>
        private void LateUpdate()
        {
            // Stop updating once the last drop is gone. Launch wakes the pool again.
            bool hasLiveDrops = false;
            foreach (LiquidDroplet droplet in droplets)
            {
                if (droplet == null || !droplet.gameObject.activeSelf)
                    continue;
                if (Time.time >= droplet.Expires)
                    droplet.Recycle();
                else
                    hasLiveDrops = true;
            }
            stream?.Refresh(droplets);
            enabled = hasLiveDrops;
        }
        /// <summary>Returns the drops and destroys the pool's meshes and material.</summary>
        private void OnDestroy()
        {
            // Unity clears collision pairs as it removes the colliders.
            foreach (LiquidDroplet droplet in droplets)
                if (droplet != null)
                    droplet.Recycle(clearCollisionExclusions: false);
            if (mesh != null)
                Destroy(mesh);
            stream?.Dispose();
            if (material != null)
                Destroy(material);
            if (instance == this)
                instance = null;
        }
        /// <summary>Clears the previous pool when Play starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            if (instance != null)
                Destroy(instance.gameObject);
            instance = null;
        }
        #endregion
        #endregion
    }
}
