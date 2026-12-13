using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Leaves dirt marks on surfaces the object hits, slides over or rolls against.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Objects Logic Studio/Dirt Trail")]
    public sealed class ObjectDirtTrail : ObjectExtendedInteraction
    {
        #region Fields

        [Header("Dirt Trail")]
        [Tooltip("Choose what can receive dirt and how the marks look and fade.")]
        [SerializeField]
        private DirtTrailSettings settings = new DirtTrailSettings();
        private SurfacePalette palette;
        private Collider previous;
        private Vector3 lastPoint;
        private float nextDeposit;
        private bool ready;

        #endregion
        #region Properties

        /// <summary>Trail settings used by this object.</summary>
        public DirtTrailSettings Settings => settings;
        /// <summary>Interaction type used to find this passive effect.</summary>
        public override ExtendedInteractionKind Kind => ExtendedInteractionKind.DirtTrail;

        #endregion
        #region Methods
        #region Lifecycle
        /// <summary>Resets the trail at Play Mode entry, including when scene reload is off.</summary>
        internal void BeginSession()
        {
            OnEnable();
        }


        /// <summary>Checks trail settings, refreshes the material sources and clears the previous contact.</summary>
        private void OnEnable()
        {
            // Skip temporary interaction setup and Edit Mode.
            if (InteractionRuntimeState.IsStaging)
                return;
            if (!Application.isPlaying)
                return;
            ready = TryValidate(out string warning);
            if (!ready)
                Debug.LogWarning(warning, this);
            palette ??= new SurfacePalette(Item);
            palette.RefreshGeometry();
            previous = null;
            nextDeposit = 0f;
        }

        /// <summary>Tries to leave a mark when the collision reaches Minimum Speed.</summary>
        /// <param name="collision">Collision with the receiving surface.</param>
        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.sqrMagnitude >= settings.MinimumSpeed * settings.MinimumSpeed)
                Deposit(collision, false);
        }

        /// <summary>Tries to extend the trail while Sliding is on.</summary>
        /// <param name="collision">Continuing contact with the receiving surface.</param>
        private void OnCollisionStay(Collision collision)
        {
            if (settings.Sliding)
                Deposit(collision, true);
        }

        #endregion
        #region Deposits

        /// <summary>Checks the receiver and spacing, then asks the mark pool to project dirt at the contact.</summary>
        /// <param name="collision">Collision callback with the contact point and speed.</param>
        /// <param name="sliding">Whether to require movement since the last mark on this collider.</param>
        private void Deposit(Collision collision, bool sliding)
        {
            // Check the cooldown, passive channel and receiver layer before looking up components.
            if (!ready || Time.timeScale <= 0f || Time.time < nextDeposit || collision.contactCount == 0
                || !Available(InteractionChannels.Passive) || (settings.Layers.value & 1 << collision.gameObject.layer) == 0)
                return;
            Collider receiver = collision.collider;
            if (receiver.transform.IsChildOf(transform) || receiver.GetComponentInParent<LiquidDroplet>() != null)
                return;
            ObjectIdentity identity = settings.FilterFlags ? receiver.GetComponentInParent<ObjectIdentity>() : null;
            if (settings.FilterFlags && (identity == null || !identity.Matches(settings.Flags)))
                return;
            // Compare with the last point in the receiver's current pose so receiver motion alone leaves no trail.
            ContactPoint contact = collision.GetContact(0);
            Vector3 local = receiver.transform.InverseTransformPoint(contact.point);
            if (sliding && previous == receiver && (receiver.transform.TransformPoint(lastPoint) - contact.point).sqrMagnitude < settings.Spacing * settings.Spacing)
                return;
            previous = receiver;
            lastPoint = local;
            nextDeposit = Time.time + settings.Interval;
            // Pick colours from this object's current visuals, then publish the accepted deposit.
            palette.Refresh(settings.Trail);
            SurfaceMarkPool.Deposit(receiver, contact.point, contact.normal, collision.relativeVelocity, settings.Trail, palette);
            Signal(InteractionMoment.Started);
            Signal(InteractionMoment.Completed);
        }

        /// <summary>Refreshes material sources after an assembly changes the visual hierarchy.</summary>
        internal void RefreshGeometry()
        {
            palette?.RefreshGeometry();
        }

        /// <summary>Checks the trail settings before contact callbacks can leave marks.</summary>
        /// <param name="warning">Receives the first setting to fix.</param>
        /// <returns>True when the contact and mark settings pass.</returns>
        public override bool TryValidate(out string warning)
        {
            warning = "Configure Dirt Trail settings.";
            return settings != null && settings.TryValidate(out warning);
        }

        #endregion
        #endregion
    }
}
