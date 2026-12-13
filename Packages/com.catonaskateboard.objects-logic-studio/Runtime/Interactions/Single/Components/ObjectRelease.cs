using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Applies the shared body and surface settings for Drop and Throw.</summary>
    public abstract class ObjectRelease : ObjectSingleInteraction
    {
        #region Serialized Fields

        [Header("Release")]
        [Tooltip("Mass, motion, friction and bounce to use when the object leaves the hand.")]
        [SerializeField]
        private ReleaseSettings physics = new ReleaseSettings();

        #endregion

        #region State

        private PhysicsMaterial surface;
        private ObjectGrab grab;

        #endregion

        #region Properties

        /// <summary>Physics settings applied after this release.</summary>
        public ReleaseSettings PhysicsSettings => physics;
        /// <summary>Grab on the same object, which owns the held body.</summary>
        internal ObjectGrab Grab => grab;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Finds the local Grab before registering this release action.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            grab = GetComponent<ObjectGrab>();
            base.OnEnable();
        }

        /// <summary>Restores the original collider materials before freeing the release material.</summary>
        protected override void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (surface != null)
            {
                if (grab != null)
                    grab.RestoreSurface(surface);
                Destroy(surface);
                surface = null;
            }
            base.OnDisable();
        }

        #endregion

        #region Configuration

        /// <summary>Checks that Grab is enabled and this card's physics can be applied.</summary>
        /// <param name="warning">First missing dependency or invalid physics setting.</param>
        /// <returns>True if the object can use the card's release settings.</returns>
        protected override bool TryValidateSettings(out string warning)
        {
            warning = "Drop and Throw require an enabled Grab on the same object.";
            if (GetComponent<ObjectGrab>() is not ObjectGrab owner || !owner.enabled)
                return false;
            warning = "Release physics settings are missing.";
            return physics != null && physics.TryValidate(out warning);
        }

        #endregion

        #region Release

        /// <summary>Asks Grab to release using this card's physics and surface.</summary>
        /// <param name="view">Camera used by Throw to aim the launch.</param>
        internal virtual void Execute(Transform view)
        {
            // Create the temporary material on the first release that uses it.
            if (physics.OverrideSurface)
            {
                if (surface == null)
                    surface = new PhysicsMaterial("Objects Logic Studio " + Kind) { hideFlags = HideFlags.HideAndDontSave };
                physics.Apply(surface);
            }
            grab.Release(physics, physics.OverrideSurface ? surface : null);
        }

        #endregion

        #endregion
    }
}
