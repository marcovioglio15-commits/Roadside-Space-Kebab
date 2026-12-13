using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lowers a new dispenser batch and returns the dispenser when the stock is ready.</summary>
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

        /// <summary>Starts the batch movement and listens for changes to readiness flags.</summary>
        /// <param name="owner">Dispenser frame and animation target.</param>
        /// <param name="display">Floating stock on the dispenser.</param>
        /// <param name="configuration">Validated keyframes and completion flags.</param>
        internal void Begin(Transform owner, ScoopDisplay display, ContactScoopAnimationSettings configuration)
        {
            stock = display;
            settings = configuration;
            poses.Begin(owner, null, configuration.Motion);
            checkStock = true;
            ObjectIdentity.Changed += IdentityChanged;
        }

        /// <summary>Moves the dispenser, waits for ready stock and advances the return.</summary>
        /// <param name="delta">Game time elapsed this frame.</param>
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
            // Check the portions again only when a ready flag or the stock count changes.
            else if (poses.Ready && (checkStock || checkedCount != stock.Count))
            {
                checkStock = false;
                checkedCount = stock.Count;
                if (stock.AllReady(settings.ReadyFlags))
                {
                    ObjectIdentity.Changed -= IdentityChanged;
                    returning = poses.Return();
                    // The stock stays at the lowered pose while the dispenser moves back.
                    if (returning)
                        stock.HoldLoweredFrame();
                }
            }
        }

        /// <summary>Queues a stock check when a changed identity matches a ready flag.</summary>
        /// <param name="identity">Changed identity that may belong to a portion.</param>
        private void IdentityChanged(ObjectIdentity identity)
        {
            if (settings != null && identity != null && identity.Matches(settings.ReadyFlags))
                checkStock = true;
        }

        /// <summary>Stops the movement and restores the original pose when the display is cleared.</summary>
        internal void Stop()
        {
            ObjectIdentity.Changed -= IdentityChanged;
            poses.Release(true);
            Clear();
        }

        /// <summary>Clears the batch so an idle dispenser skips movement updates.</summary>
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
