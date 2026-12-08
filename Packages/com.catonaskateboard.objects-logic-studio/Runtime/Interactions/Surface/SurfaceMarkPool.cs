using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Reuses bounded surface geometry, merging repeated wetting and fading temporary marks before saturation.</summary>
    [AddComponentMenu("")]
    internal sealed class SurfaceMarkPool : MonoBehaviour
    {
        #region State
        private const int capacity = 1024;
        private const int reserve = 256;
        private static SurfaceMarkPool instance;
        private readonly SurfaceMark[] marks = new SurfaceMark[capacity];
        private readonly SurfaceMarkGeometry geometry = new SurfaceMarkGeometry();
        private readonly SauceMarkGeometry sauceGeometry = new SauceMarkGeometry();
        private Material dirtMaterial;
        private Material sauceMaterial;
        private int cursor;
        private int active;
        private bool warned;
        private static readonly int colorId = Shader.PropertyToID("DepositColor");
        private static readonly int blendId = Shader.PropertyToID("DepositBlend");
        private static readonly int shapeId = Shader.PropertyToID("DepositShape");
        private static readonly int surfaceId = Shader.PropertyToID("DepositSurface");
        private static readonly int timingId = Shader.PropertyToID("DepositTiming");
        private static readonly int retirementId = Shader.PropertyToID("DepositRetirement");
        private static readonly int depthBiasId = Shader.PropertyToID("DepositDepthBias");
        #endregion
        #region Methods
        #region Emission
        /// <summary>Deposits a bounded group of patches using ordinary or independently overridden timing.</summary>
        /// <param name="receiver">Exact contacted surface.</param>
        /// <param name="point">World-space contact position.</param>
        /// <param name="normal">Outward surface normal.</param>
        /// <param name="direction">Motion projected onto the receiving surface.</param>
        /// <param name="settings">Validated shared mark configuration.</param>
        /// <param name="palette">Current material or manual colours.</param>
        /// <param name="timing">Optional receiver-specific lifetime.</param>
        /// <param name="sprayColors">Render-space mix retained by a spray impact. Omit for dirt.</param>
        /// <param name="renderer">Visible surface for sauce. Contact dirt uses collider geometry alone.</param>
        /// <param name="impact">Exact triangle used by the primary sauce patch.</param>
        /// <returns>True when a mark was emitted or an existing wet patch refreshed.</returns>
        internal static bool Deposit(Collider receiver, Vector3 point, Vector3 normal, Vector3 direction,
            SurfaceTrailSettings settings, SurfacePalette palette, SurfaceMarkTiming? timing = null,
            SprayColorBlend? sprayColors = null, Renderer renderer = null, RaycastHit? impact = null)
        {
            // Reject invalid receivers before creating the shared pool.
            if (receiver == null || !receiver.enabled || !receiver.gameObject.activeInHierarchy || receiver.isTrigger
                || sprayColors.HasValue && !SpraySurfaceReceiver.IsActive(renderer))
                return false;
            SurfaceMarkTiming duration = timing ?? new SurfaceMarkTiming(settings);
            if (sprayColors is SprayColorBlend ink && impact is RaycastHit contact
                && SpraySurfaceReceiver.Skin(renderer) is SpraySkin posed && posed.Paint(contact, settings, ink, duration))
                return true;

            if (instance == null)
            {
                GameObject root = new GameObject("Object Surface Marks");
                DontDestroyOnLoad(root);
                instance = root.AddComponent<SurfaceMarkPool>();
                instance.Initialize();
            }
            // Rewet or emit with the material suited to the incoming palette.
            Material material = sprayColors.HasValue ? instance.sauceMaterial : instance.dirtMaterial;
            if (material == null)
                return false;
            if (instance.Rewet(receiver, point, normal, settings, palette, duration, material, sprayColors, renderer))
                return true;
            bool emitted = false;
            for (int index = 0; index < settings.Patches; index++)
                emitted |= instance.Emit(receiver, point, normal.normalized, direction, settings, palette, duration, material, sprayColors, renderer, impact, index > 0);
            return emitted;
        }

        /// <summary>Prepares managed slots once; native meshes are created lazily and reused.</summary>
        private void Initialize()
        {
            // Both effects share one shader and use fixed material variants for their lighting response.
            Shader shader = Resources.Load<Shader>("SurfaceDeposit");
            if (shader == null)
            {
                Debug.LogWarning("Surface deposits require the Objects Logic Studio/Surface Deposit shader.", this);
                return;
            }
            dirtMaterial = new Material(shader) { name = "Surface Deposit Runtime" };
            sauceMaterial = new Material(shader) { name = "Sauce Deposit Runtime" };
            sauceMaterial.EnableKeyword("SAUCE_PALETTE");
            sauceMaterial.SetFloat(depthBiasId, -1f);
            // Prepare managed slots up front and allocate meshes on demand.
            for (int index = 0; index < marks.Length; index++)
                marks[index] = new SurfaceMark();
        }

        /// <summary>Refreshes compatible nearby residue instead of spending a slot on every stationary hit.</summary>
        /// <param name="receiver">Receiving surface.</param>
        /// <param name="point">New contact position.</param>
        /// <param name="normal">Outward contact normal.</param>
        /// <param name="settings">Shared appearance identity.</param>
        /// <param name="palette">Emitter palette identity.</param>
        /// <param name="timing">Required lifetime policy.</param>
        /// <param name="material">Shared material used by the new contact.</param>
        /// <param name="sprayColors">Incoming sauce palette when the mark is a spray deposit.</param>
        /// <param name="renderer">Visible mesh for a sauce mark, or null for contact dirt.</param>
        /// <returns>True when an existing patch covers the contact.</returns>
        private bool Rewet(Collider receiver, Vector3 point, Vector3 normal, SurfaceTrailSettings settings,
            SurfacePalette palette, SurfaceMarkTiming timing, Material material, SprayColorBlend? sprayColors, Renderer renderer)
        {
            // Reuse a nearby live patch with the same appearance, timing and orientation.
            float distance = settings.Radius.x * 0.5f;
            foreach (SurfaceMark mark in marks)
                if (mark.Receiver == receiver && mark.Renderer == renderer && !mark.Retiring && Alive(mark)
                    && mark.Settings == settings && mark.Palette == palette && mark.Material == material && mark.Timing.Matches(timing)
                    && (!sprayColors.HasValue || mark.SprayColors.Matches(sprayColors.Value))
                    && mark.Covers(point, normal, distance))
                {
                    Wet(mark, timing);
                    return true;
                }
            return false;
        }

        /// <summary>Projects one patch into a free slot while reserving capacity for incoming contacts.</summary>
        /// <param name="receiver">Contact collider retained until expiration.</param>
        /// <param name="point">Contact position.</param>
        /// <param name="normal">Receiver normal.</param>
        /// <param name="direction">Surface motion direction.</param>
        /// <param name="settings">Validated geometry configuration.</param>
        /// <param name="palette">Current colour composition.</param>
        /// <param name="timing">Resolved lifetime.</param>
        /// <param name="material">Shared material selected for this deposit.</param>
        /// <param name="sprayColors">Fixed swatches and weight retained by the impacting sauce.</param>
        /// <param name="renderer">Visible mesh for a sauce mark, or null for contact dirt.</param>
        /// <param name="impact">Surface contact from the liquid sweep.</param>
        /// <param name="scattered">Whether this is an extra patch around the primary mark.</param>
        /// <returns>True when projection found a visible surface.</returns>
        private bool Emit(Collider receiver, Vector3 point, Vector3 normal, Vector3 direction,
            SurfaceTrailSettings settings, SurfacePalette palette, SurfaceMarkTiming timing, Material material,
            SprayColorBlend? sprayColors, Renderer renderer, RaycastHit? impact, bool scattered)
        {
            // Find a reusable slot before projecting and uploading geometry.
            for (int attempt = 0; attempt < marks.Length; attempt++)
            {
                SurfaceMark mark = marks[cursor];
                cursor = (cursor + 1) % marks.Length;
                if (Alive(mark))
                    continue;
                Release(mark);
                mark.Prepare();

                // The sauce shader uses the same seed as the mesh outline.
                float seed = Random.Range(0f, 100f);
                MeshFilter filter = null;
                SpraySkin skin = null;
                if (sprayColors.HasValue)
                {
                    skin = SpraySurfaceReceiver.Skin(renderer);
                    if (skin == null)
                        renderer.TryGetComponent(out filter);
                    SauceSkinPatch bindings = skin != null ? mark.SkinPatch ??= new SauceSkinPatch() : null;
                    if (!sauceGeometry.Build(mark.Mesh, new SauceMarkProjection(receiver, renderer, point, normal, direction, settings,
                        scattered, skin, scattered ? null : impact),
                        settings, seed, bindings))
                        return false;
                }
                else if (!geometry.Build(mark.Mesh, receiver, point, normal, direction, settings))
                    return false;
                mark.Material = material;
                mark.Receiver = receiver;
                mark.Renderer = renderer;
                mark.Filter = filter;
                mark.Skin = skin;
                mark.VisualMesh = filter != null ? filter.sharedMesh : mark.Skin?.Source;
                mark.Settings = settings;
                mark.Palette = palette;
                mark.SprayColors = sprayColors.GetValueOrDefault();
                mark.LocalPoint = mark.Frame.InverseTransformPoint(point);
                mark.LocalNormal = mark.Frame.InverseTransformDirection(normal);
                mark.Retiring = false;
                mark.Properties.Clear();
                // Sauce already carries render-space colours. Dirt still samples the live sRGB palette.
                if (sprayColors is SprayColorBlend colors)
                {
                    mark.Properties.SetVector(colorId, colors.Primary);
                    mark.Properties.SetVector(blendId, colors.Secondary);
                }
                else
                {
                    mark.Properties.SetColor(colorId, palette.Sample());
                    mark.Properties.SetColor(blendId, palette.Sample());
                }
                mark.Properties.SetVector(shapeId, new Vector4((float)settings.Shape, settings.Irregularity, seed, 0f));
                mark.Properties.SetVector(surfaceId, new Vector4(settings.Liquidity, settings.Gloss,
                    sprayColors?.Amount ?? settings.ColorBlend, settings.Opacity));
                Wet(mark, timing);
                active++;
                if (active >= capacity - reserve)
                    RetireOldest();
                return true;
            }
            if (!warned && !RetireOldest())
            {
                warned = true;
                Debug.LogWarning("Surface deposits reached the permanent-mark budget. Existing permanent marks are preserved; nearby wetting still refreshes them.", this);
            }
            return false;
        }
        #endregion
        #region Lifetime
        /// <summary>Restarts a deposit's lifetime without rebuilding its surface geometry.</summary>
        /// <param name="mark">New or repeatedly wetted patch.</param>
        /// <param name="timing">Resolved lifetime policy.</param>
        private static void Wet(SurfaceMark mark, SurfaceMarkTiming timing)
        {
            mark.Timing = timing;
            mark.WetTime = Time.time;
            mark.Expires = timing.Permanent ? float.PositiveInfinity : Time.time + timing.Lifetime;
            mark.Properties.SetVector(timingId, timing.ShaderValue(Time.time));
        }

        /// <summary>Starts an additional short fade before temporary deposits exhaust the reserve.</summary>
        /// <returns>True when at least one temporary deposit can free capacity soon.</returns>
        private bool RetireOldest()
        {
            SurfaceMark oldest = null;
            bool retiring = false;
            foreach (SurfaceMark mark in marks)
                if (mark.Settings != null && !mark.Timing.Permanent)
                {
                    retiring |= mark.Retiring;
                    if (!mark.Retiring && (oldest == null || mark.WetTime < oldest.WetTime))
                        oldest = mark;
                }
            if (oldest == null)
                return retiring;
            oldest.Retiring = true;
            oldest.Expires = Mathf.Min(oldest.Expires, Time.time + 0.12f);
            oldest.Properties.SetVector(retirementId, new Vector4(Time.time, 0.12f, 0f, 0f));
            return true;
        }

        /// <summary>Releases references once while preserving reusable geometry.</summary>
        /// <param name="mark">Expired or inactive receiver slot.</param>
        private void Release(SurfaceMark mark)
        {
            if (mark.Settings == null)
                return;
            active--;
            mark.Material = null;
            mark.Receiver = null;
            mark.Renderer = null;
            mark.Filter = null;
            mark.Skin = null;
            mark.VisualMesh = null;
            mark.Settings = null;
            mark.Palette = null;
            mark.Retiring = false;
        }

        /// <summary>Checks that a mark can still draw against the same physical and visual surface.</summary>
        /// <param name="mark">Potentially occupied pool slot.</param>
        /// <returns>True while the surface and its lifetime are still valid.</returns>
        private bool Alive(SurfaceMark mark)
        {
            return mark.Receiver != null && mark.Expires > Time.time && mark.Receiver.enabled
                && mark.Receiver.gameObject.activeInHierarchy && (mark.Material != sauceMaterial
                    || mark.VisualMesh != null && SpraySurfaceReceiver.IsVisible(mark.Renderer) && (mark.Filter != null ? mark.Filter.sharedMesh : mark.Skin?.Source) == mark.VisualMesh);
        }

        /// <summary>Draws live marks in receiver-local space and returns inactive surfaces to the pool.</summary>
        private void LateUpdate()
        {
            // Draw each live mark with the material selected when it was projected.
            foreach (SurfaceMark mark in marks)
                if (mark != null && mark.Settings != null)
                {
                    if (!Alive(mark))
                        Release(mark);
                    else
                    {
                        if (mark.Skin != null)
                            mark.SkinPatch.Present(mark);
                        Matrix4x4 toWorld = mark.Renderer != null ? mark.Renderer.localToWorldMatrix : mark.Frame.localToWorldMatrix;
                        Graphics.DrawMesh(mark.Mesh, toWorld, mark.Material, mark.Frame.gameObject.layer,
                            null, 0, mark.Properties, ShadowCastingMode.Off, true);
                    }
                }
        }

        /// <summary>Releases native resources owned by this pool, including inactive slots.</summary>
        private void OnDestroy()
        {
            // The pool owns both shared materials and every initialized mesh.
            foreach (SurfaceMark mark in marks)
                mark?.Dispose();
            if (dirtMaterial != null)
                Destroy(dirtMaterial);
            if (sauceMaterial != null)
                Destroy(sauceMaterial);
            if (instance == this)
                instance = null;
        }

        /// <summary>Clears residue at Play entry when managed static state is retained.</summary>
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
