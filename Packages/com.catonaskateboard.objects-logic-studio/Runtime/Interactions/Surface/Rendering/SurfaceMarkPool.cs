using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Draws dirt and sauce marks, refreshes nearby marks and frees expired slots for reuse.</summary>
    [AddComponentMenu("")]
    internal sealed class SurfaceMarkPool : MonoBehaviour
    {
        #region State
        private const int capacity = 1024;
        private const int reserve = 256;
        private const int maximumRenderQueue = 5000;
        private static SurfaceMarkPool instance;
        private readonly SurfaceMark[] marks = new SurfaceMark[capacity];
        private readonly SurfaceMarkGeometry geometry = new SurfaceMarkGeometry();
        private readonly SauceMarkGeometry sauceGeometry = new SauceMarkGeometry();
        private readonly Dictionary<int, Material> transparentSauce = new Dictionary<int, Material>();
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
        /// <summary>Tries to place dirt on the collider that supplied the contact point.</summary>
        /// <param name="receiver">Collider providing the contact geometry.</param>
        /// <param name="point">World-space contact position.</param>
        /// <param name="normal">Outward surface normal.</param>
        /// <param name="direction">Incoming motion used to orient the mark.</param>
        /// <param name="settings">Checked appearance and lifetime settings.</param>
        /// <param name="palette">Colors sampled from the emitter or set in its fallback palette.</param>
        /// <returns>True when the contact adds or refreshes a mark.</returns>
        internal static bool Deposit(Collider receiver, Vector3 point, Vector3 normal, Vector3 direction,
            SurfaceTrailSettings settings, SurfacePalette palette)
        {
            if (receiver == null || !receiver.enabled || !receiver.gameObject.activeInHierarchy || receiver.isTrigger)
                return false;
            return Pool().Deposit(receiver, point, normal, direction, settings, palette, new SurfaceMarkTiming(settings), null, null);
        }

        /// <summary>Places sauce on the hit mesh, using skin paint first when available.</summary>
        /// <param name="contact">Hit point and triangle on the receiving renderer.</param>
        /// <param name="direction">Incoming liquid velocity.</param>
        /// <param name="settings">Mark size, shape and appearance.</param>
        /// <param name="timing">Lifetime and fade for this hit.</param>
        /// <param name="colors">Spray palette saved for this hit.</param>
        /// <returns>True when the hit paints the skin or adds or refreshes a mesh mark.</returns>
        internal static bool DepositSpray(in SpraySurfaceHit contact, Vector3 direction, SurfaceTrailSettings settings,
            SurfaceMarkTiming timing, in SprayColorBlend colors)
        {
            // Check that the sampled mesh is still current before using its triangle.
            SpraySurface surface = contact.Surface;
            if (!surface.IsActive || surface.Mesh != surface.SampledMesh)
                return false;
            if (surface.Skin != null && surface.Skin.Paint(contact, settings, colors, timing))
                return true;
            return Pool().Deposit(null, contact.Point, contact.Normal, direction, settings, null, timing, colors, contact);
        }

        /// <summary>Creates the shared pool only when a mesh deposit is needed.</summary>
        /// <returns>Pool used by dirt and sauce marks.</returns>
        private static SurfaceMarkPool Pool()
        {
            if (instance == null)
            {
                GameObject root = new GameObject("Object Surface Marks");
                DontDestroyOnLoad(root);
                instance = root.AddComponent<SurfaceMarkPool>();
                instance.Initialize();
            }
            return instance;
        }

        /// <summary>Refreshes a matching mark or projects new patches across the contact.</summary>
        /// <param name="receiver">Collider that receives dirt, or null for a spray mark.</param>
        /// <param name="point">World contact position.</param>
        /// <param name="normal">Outward contact normal.</param>
        /// <param name="direction">Incoming movement.</param>
        /// <param name="settings">Mark appearance and size.</param>
        /// <param name="palette">Current palette for dirt.</param>
        /// <param name="timing">Lifetime and fade for the mark.</param>
        /// <param name="sprayColors">Colors carried by the droplet, if present.</param>
        /// <param name="impact">Mesh hit for a spray mark, if present.</param>
        /// <returns>True when a mark was refreshed or at least one patch was added.</returns>
        private bool Deposit(Collider receiver, Vector3 point, Vector3 normal, Vector3 direction, SurfaceTrailSettings settings,
            SurfacePalette palette, SurfaceMarkTiming timing, SprayColorBlend? sprayColors, SpraySurfaceHit? impact)
        {
            Material material = impact is SpraySurfaceHit contact ? SauceMaterial(contact) : dirtMaterial;
            if (material == null)
                return false;
            if (Rewet(receiver, point, normal, settings, palette, timing, material, sprayColors, impact?.Surface))
                return true;
            bool emitted = false;
            for (int index = 0; index < settings.Patches; index++)
                emitted |= Emit(receiver, point, normal.normalized, direction, settings, palette, timing, material, sprayColors, impact, index > 0);
            return emitted;
        }

        /// <summary>Picks a sauce material that draws after a transparent surface.</summary>
        /// <param name="contact">Hit triangle used to find the receiver's material slot.</param>
        /// <returns>Shared sauce material with the right render queue, if available.</returns>
        private Material SauceMaterial(in SpraySurfaceHit contact)
        {
            int queue = contact.Surface.FaceMaterial(contact.Triangle).Queue;
            if (sauceMaterial == null || queue < (int)RenderQueue.Transparent)
                return sauceMaterial;
            queue = Mathf.Min(queue + 1, maximumRenderQueue);
            if (!transparentSauce.TryGetValue(queue, out Material material))
            {
                material = new Material(sauceMaterial) { name = "Sauce on Transparent Surface", renderQueue = queue };
                transparentSauce.Add(queue, material);
            }
            return material;
        }

        /// <summary>Loads the deposit shader and prepares slots for dirt and sauce marks.</summary>
        private void Initialize()
        {
            // Both marks use the same shader. Sauce uses a different palette mode and depth bias.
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
            // Give each slot a mesh only when it first receives a mark.
            for (int index = 0; index < marks.Length; index++)
                marks[index] = new SurfaceMark();
        }

        /// <summary>Restarts the lifetime of a nearby mark that matches this hit.</summary>
        /// <param name="receiver">Receiving collider for a dirt mark.</param>
        /// <param name="point">New contact position.</param>
        /// <param name="normal">Outward contact normal.</param>
        /// <param name="settings">Mark settings used by the emitter.</param>
        /// <param name="palette">Palette used by the dirt emitter.</param>
        /// <param name="timing">Lifetime and fade that must match.</param>
        /// <param name="material">Shared material used by the new contact.</param>
        /// <param name="sprayColors">Incoming sauce palette when the mark is a spray deposit.</param>
        /// <param name="surface">Drawn mesh for a sauce mark.</param>
        /// <returns>True when a compatible mark covers the hit and was refreshed.</returns>
        private bool Rewet(Collider receiver, Vector3 point, Vector3 normal, SurfaceTrailSettings settings,
            SurfacePalette palette, SurfaceMarkTiming timing, Material material, SprayColorBlend? sprayColors, SpraySurface surface)
        {
            // Look within half the minimum radius for a matching mark that is still active.
            float distance = settings.Radius.x * 0.5f;
            foreach (SurfaceMark mark in marks)
                if (mark.Receiver == receiver && mark.Surface == surface && !mark.Retiring && Alive(mark)
                    && mark.Settings == settings && mark.Palette == palette && mark.Material == material && mark.Timing.Matches(timing)
                    && (!sprayColors.HasValue || mark.SprayColors.Matches(sprayColors.Value))
                    && mark.Covers(point, normal, distance))
                {
                    Wet(mark, timing);
                    return true;
                }
            return false;
        }

        /// <summary>Fits one dirt or sauce patch to the receiver and stores it in a free slot.</summary>
        /// <param name="receiver">Receiving collider for dirt.</param>
        /// <param name="point">Contact position.</param>
        /// <param name="normal">Receiver normal.</param>
        /// <param name="direction">Surface motion direction.</param>
        /// <param name="settings">Validated geometry configuration.</param>
        /// <param name="palette">Current colour composition.</param>
        /// <param name="timing">Resolved lifetime.</param>
        /// <param name="material">Shared material selected for this deposit.</param>
        /// <param name="sprayColors">Colors and blend weight carried by the sauce.</param>
        /// <param name="impact">Surface contact from the liquid sweep.</param>
        /// <param name="scattered">Whether this is an extra patch around the primary mark.</param>
        /// <returns>True when the patch was projected and added to the pool.</returns>
        private bool Emit(Collider receiver, Vector3 point, Vector3 normal, Vector3 direction,
            SurfaceTrailSettings settings, SurfacePalette palette, SurfaceMarkTiming timing, Material material,
            SprayColorBlend? sprayColors, SpraySurfaceHit? impact, bool scattered)
        {
            // Start the search after the last slot used and skip marks still alive.
            for (int attempt = 0; attempt < marks.Length; attempt++)
            {
                SurfaceMark mark = marks[cursor];
                cursor = (cursor + 1) % marks.Length;
                if (Alive(mark))
                    continue;
                Release(mark);
                mark.Prepare();

                // Share the random seed between the sauce mesh outline and its shader.
                float seed = Random.Range(0f, 100f);
                SpraySurface surface = impact?.Surface;
                if (surface != null)
                {
                    SauceSkinPatch bindings = surface.Skin != null ? mark.SkinPatch ??= new SauceSkinPatch() : null;
                    SauceMarkProjection projection = new SauceMarkProjection(surface, point, normal, direction, settings, scattered, impact);
                    if (!sauceGeometry.Build(mark.Mesh, projection, settings, seed, bindings))
                        return false;
                }
                else if (!geometry.Build(mark.Mesh, receiver, point, normal, direction, settings))
                    return false;
                mark.Material = material;
                mark.Receiver = receiver;
                mark.Surface = surface;
                mark.VisualMesh = surface?.Mesh;
                mark.Settings = settings;
                mark.Palette = palette;
                mark.SprayColors = sprayColors.GetValueOrDefault();
                mark.LocalPoint = mark.ToLocal.MultiplyPoint3x4(point);
                mark.LocalNormal = mark.ToWorld.transpose.MultiplyVector(normal).normalized;
                mark.Retiring = false;
                mark.Properties.Clear();
                // Sauce carries render-space colors. Dirt picks two samples from its palette here.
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
                Debug.LogWarning("The surface mark pool is full of permanent marks. Nearby hits can still refresh them.", this);
            }
            return false;
        }
        #endregion
        #region Lifetime
        /// <summary>Starts or restarts a mark's lifetime and updates its shader timing.</summary>
        /// <param name="mark">New or refreshed mark.</param>
        /// <param name="timing">Lifetime, fade and permanent state to use.</param>
        private static void Wet(SurfaceMark mark, SurfaceMarkTiming timing)
        {
            mark.Timing = timing;
            mark.WetTime = Time.time;
            mark.Expires = timing.Permanent ? float.PositiveInfinity : Time.time + timing.Lifetime;
            mark.Properties.SetVector(timingId, timing.ShaderValue(Time.time));
        }

        /// <summary>Starts a short fade on the temporary mark with the oldest wetting time.</summary>
        /// <returns>True when a temporary mark is already fading out or has just started to retire.</returns>
        private bool RetireOldest()
        {
            SurfaceMark oldest = null;
            bool retiring = false;
            // Keep permanent marks and skip ones already retiring when choosing the oldest slot.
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

        /// <summary>Clears an expired slot and keeps its mesh for reuse.</summary>
        /// <param name="mark">Mark to release.</param>
        private void Release(SurfaceMark mark)
        {
            if (mark.Settings == null)
                return;
            active--;
            mark.Material = null;
            mark.Receiver = null;
            mark.Surface = null;
            mark.VisualMesh = null;
            mark.Settings = null;
            mark.Palette = null;
            mark.Retiring = false;
        }

        /// <summary>Checks that a mark still has time left and its receiving surface is active.</summary>
        /// <param name="mark">Potentially occupied pool slot.</param>
        /// <returns>True while the surface and its lifetime are still valid.</returns>
        private bool Alive(SurfaceMark mark)
        {
            return mark.Settings != null && mark.Expires > Time.time && (mark.Surface != null
                ? mark.Surface.IsActive && mark.Surface.Mesh == mark.VisualMesh
                : mark.Receiver != null && mark.Receiver.enabled && mark.Receiver.gameObject.activeInHierarchy);
        }

        /// <summary>Draws active marks at their receivers and frees expired slots.</summary>
        private void LateUpdate()
        {
            // Skip the draw pass when the pool has no marks.
            if (active == 0)
                return;
            // Update skinned vertices before drawing the mark in the receiver's current pose.
            foreach (SurfaceMark mark in marks)
                if (mark != null && mark.Settings != null)
                {
                    if (!Alive(mark))
                        Release(mark);
                    else
                    {
                        if (mark.Surface?.Skin != null)
                            mark.SkinPatch.Present(mark);
                        Graphics.DrawMesh(mark.Mesh, mark.ToWorld, mark.Material, mark.Layer,
                            null, 0, mark.Properties, ShadowCastingMode.Off, true);
                    }
                }
        }

        /// <summary>Frees the pool's meshes and materials when Unity destroys it.</summary>
        private void OnDestroy()
        {
            foreach (SurfaceMark mark in marks)
                mark?.Dispose();
            if (dirtMaterial != null)
                Destroy(dirtMaterial);
            if (sauceMaterial != null)
                Destroy(sauceMaterial);
            foreach (Material material in transparentSauce.Values)
                Destroy(material);
            if (instance == this)
                instance = null;
        }

        /// <summary>Clears the previous pool at Play Mode entry, including when domain reload is off.</summary>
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
