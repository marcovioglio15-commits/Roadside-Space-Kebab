using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Reuses contact preparation poses to lower floating stock and return it once ready.</summary>
    internal sealed class ContactScoopMotion
    {
        #region State

        private readonly ContactPreparationRun poses = new ContactPreparationRun();
        private ScoopDisplay stock;
        private ContactScoopAnimationSettings settings;
        private bool returning;
        private bool checkStock;
        private int checkedCount;

        #endregion
        #region Methods
        #region Motion

        /// <summary>Starts the forward keyframes at the start of a fresh batch.</summary>
        /// <param name="owner">Dispenser frame and animation target.</param>
        /// <param name="display">Original portions attached to this dispenser.</param>
        /// <param name="configuration">Validated keyframes and completion flags.</param>
        internal void Begin(Transform owner, ScoopDisplay display, ContactScoopAnimationSettings configuration)
        {
            stock = display;
            settings = configuration;
            poses.Begin(owner, null, configuration.Motion);
            checkStock = true;
            ObjectIdentity.Changed += IdentityChanged;
        }

        /// <summary>Advances the shared keyframes and holds the lowered pose until stock is ready.</summary>
        /// <param name="delta">Scaled time this frame.</param>
        internal void Tick(float delta)
        {
            if (stock == null)
                return;
            if (returning || !poses.Ready)
                poses.Tick(delta);
            if (returning)
            {
                if (!poses.Returning)
                {
                    poses.Release(false);
                    Clear();
                }
            }
            else if (poses.Ready && (checkStock || checkedCount != stock.Count))
            {
                checkStock = false;
                checkedCount = stock.Count;
                if (stock.AllReady(settings.ReadyFlags))
                {
                    ObjectIdentity.Changed -= IdentityChanged;
                    returning = poses.Return();
                    if (returning)
                        stock.HoldLoweredFrame();
                }
            }
        }

        /// <summary>Rechecks stock after a contact rule applies one of the completion flags.</summary>
        /// <param name="identity">Changed identity that may belong to a portion.</param>
        private void IdentityChanged(ObjectIdentity identity)
        {
            if (settings != null && identity != null && identity.Matches(settings.ReadyFlags))
                checkStock = true;
        }

        /// <summary>Restores the pre-animation pose when the stock display is cancelled or rebuilt.</summary>
        internal void Stop()
        {
            ObjectIdentity.Changed -= IdentityChanged;
            poses.Release(true);
            Clear();
        }

        /// <summary>Forgets the completed batch so idle dispensers do no motion work.</summary>
        private void Clear()
        {
            stock = null;
            settings = null;
            returning = false;
        }

        #endregion
        #endregion
    }
}
