using System.Collections.Generic;
using CatOnASkateboard.PlayerStudio;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets cleanup remove this object when a matching flag is over its limit.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Presence Cap")]
    public sealed class ObjectPresenceCap : ObjectExtendedInteraction
    {
        #region Fields

        [Header("Presence Cap")]
        [Tooltip("Flag limits and how long this object must stay offscreen before cleanup.")]
        [SerializeField]
        private PresenceCapSettings settings = new PresenceCapSettings();
        private Renderer[] renderers;
        private Collider[] colliders;
        private ObjectGrab grab;
        private bool player;
        private bool fixedObject;
        private float outsideSince = -1f;

        #endregion
        #region Properties

        /// <summary>Applied cap and offscreen settings for this object.</summary>
        public PresenceCapSettings Settings => settings;
        /// <summary>Interaction type used by presets and filters.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.PresenceCap;
        /// <summary>Flags checked against the shared population counts.</summary>
        internal IEnumerable<ObjectFlag> Flags => settings.UseOwnFlags ? Identity.ActiveFlags : settings.Flags;

        #endregion
        #region Methods
        #region Lifecycle

        /// <summary>Finds the components used for visibility and registers this cap.</summary>
        private void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            renderers = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            grab = GetComponent<ObjectGrab>();
            player = GetComponent<PlayerHost>() != null;
            fixedObject = gameObject.isStatic || GetComponent<Rigidbody>() == null && GetComponents<ObjectInteraction>().Length == 1;
            outsideSince = -1f;
            if (TryValidate(out string warning))
                PresenceCapRegistry.Register(this);
            else
                Debug.LogWarning(warning, this);
        }

        /// <summary>Stops considering this object for cleanup when it is disabled.</summary>
        private void OnDisable() => PresenceCapRegistry.Unregister(this);

        /// <summary>Lets the shared registry check whether the next cleanup is due.</summary>
        private void Update() => PresenceCapRegistry.Tick();

        #endregion
        #region Selection

        /// <summary>Checks whether the object is free to remove and has stayed offscreen long enough.</summary>
        /// <param name="view">Active observer camera.</param>
        /// <param name="planes">Planes that bound the camera's view.</param>
        /// <returns>True after this removable object's offscreen delay elapses.</returns>
        internal bool Removable(Camera view, Plane[] planes)
        {
            // Restart the timer if the object is visible or becomes protected.
            if (!Available(InteractionChannels.Passive) || player || transform == HoverObserver.ActivePlayer
                || !settings.IncludeFixedObjects && fixedObject
                || Item.IsReserved || grab != null && grab.IsHeld || !PresenceCapRegistry.Independent(Identity) || Visible(view, planes))
            {
                outsideSince = -1f;
                return false;
            }
            if (outsideSince < 0f)
                outsideSince = Time.time;
            return Time.time - outsideSince >= settings.OffscreenDelay;
        }

        /// <summary>Checks renderers, then uses colliders or the root if no renderer can be drawn.</summary>
        /// <param name="view">Gameplay camera used for cleanup.</param>
        /// <param name="planes">Current camera frustum.</param>
        /// <returns>True when the object overlaps the camera view.</returns>
        private bool Visible(Camera view, Plane[] planes)
        {
            bool geometry = false;
            foreach (Renderer renderer in renderers)
                if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy && (view.cullingMask & (1 << renderer.gameObject.layer)) != 0)
                {
                    geometry = true;
                    if (GeometryUtility.TestPlanesAABB(planes, renderer.bounds))
                        return true;
                }
            if (geometry)
                return false;
            // Objects with no drawable renderer still have a world position to protect.
            foreach (Collider shape in colliders)
                if (shape != null && shape.enabled && shape.gameObject.activeInHierarchy && GeometryUtility.TestPlanesAABB(planes, shape.bounds))
                    return true;
            Vector3 point = view.WorldToViewportPoint(transform.position);
            return point.z >= view.nearClipPlane && point.z <= view.farClipPlane && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f;
        }

        /// <summary>Checks the applied cap before registration.</summary>
        /// <param name="warning">Receives invalid limits.</param>
        /// <returns>True when the configured cap is usable.</returns>
        public override bool TryValidate(out string warning) => settings.TryValidate(out warning);

        #endregion
        #endregion
    }
}
