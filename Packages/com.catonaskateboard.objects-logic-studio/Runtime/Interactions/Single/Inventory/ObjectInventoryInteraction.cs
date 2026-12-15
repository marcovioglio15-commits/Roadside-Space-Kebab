using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Shares fill visuals between a container and dispenser on the same item.</summary>
    public abstract class ObjectInventoryInteraction : ObjectTargetedInteraction
    {
        #region State

        private InventoryFillRun fill;
        private bool fillChecked;
        /// <summary>Storage card on this object, even if its deposit action is disabled.</summary>
        protected ObjectContainer Container { get; private set; }
        /// <summary>Supply card on this object, even if its output action is disabled.</summary>
        protected ObjectDispenser Dispenser { get; private set; }

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Links storage and supply cards on enable and applies their starting fill.</summary>
        protected override void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // Scoop-only alternatives keep their own visuals. Ordinary storage can share a supply.
            if (this is ObjectContainer { Settings: { ScoopFromDispenser: true } } scoopContainer)
                Container = scoopContainer;
            else if (this is ObjectDispenser { Settings: { ScoopOnly: true } } scoopDispenser)
                Dispenser = scoopDispenser;
            else
            {
                Container = this as ObjectContainer;
                Dispenser = this as ObjectDispenser;
                if (Container == null)
                    foreach (ObjectContainer candidate in GetComponents<ObjectContainer>())
                        if (!candidate.Settings.ScoopFromDispenser && (Container == null || candidate.isActiveAndEnabled))
                            Container = candidate;
                if (Dispenser == null)
                    foreach (ObjectDispenser candidate in GetComponents<ObjectDispenser>())
                        if (!candidate.Settings.ScoopOnly && (Dispenser == null || candidate.isActiveAndEnabled))
                            Dispenser = candidate;
            }
            // Give both cards the same references so they can update the same fill state.
            if (Container != null)
            {
                Container.Container = Container;
                Container.Dispenser = Dispenser;
            }
            if (Dispenser != null)
            {
                Dispenser.Container = Container;
                Dispenser.Dispenser = Dispenser;
            }
            base.OnEnable();
            RefreshFill();
        }

        /// <summary>Clears the previous fill visuals when a new Play session starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAppearance()
        {
            // Include pooled objects. They keep inventory only within the same Play session.
            foreach (ObjectInventoryInteraction interaction in FindObjectsByType<ObjectInventoryInteraction>(FindObjectsInactive.Include))
            {
                interaction.fill?.Restore();
                interaction.fill = null;
                interaction.fillChecked = false;
            }
        }

        /// <summary>Applies fill again after scene load, including when scene or domain reload is off.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RefreshSession()
        {
            // The new session's stock counts are ready by this point.
            foreach (ObjectInventoryInteraction interaction in FindObjectsByType<ObjectInventoryInteraction>())
                interaction.RefreshFill();
        }

        #endregion

        #region Appearance

        /// <summary>Rebuilds fill changes after Apply in Play Mode and uses the existing counts.</summary>
        internal void RefreshRuntimeFill()
        {
            ObjectInventoryInteraction owner = Container != null ? Container : this;
            owner.fill?.Restore();
            owner.fill = null;
            owner.fillChecked = false;
            Container?.CheckItemFill();
            RefreshFill();
        }

        /// <summary>Updates visuals from the current counts. The dispenser step applies last.</summary>
        internal void RefreshFill()
        {
            // Skip inactive scoop alternatives so they cannot overwrite the active item's look.
            if (this is ObjectContainer { Settings: { ScoopFromDispenser: true } } && !isActiveAndEnabled
                || this is ObjectDispenser { Settings: { ScoopOnly: true } })
                return;
            // Keep the shared state on the container when there is one.
            ObjectInventoryInteraction owner = Container != null ? Container : this;
            if (!owner.fillChecked)
            {
                owner.fillChecked = true;
                if (!InventoryFillRun.TryCreate(Item, Container, Dispenser, out owner.fill, out string warning))
                    Debug.LogWarning(warning, this);
            }
            owner.fill?.Update(Container != null ? Container.Settings.RefillDispenser && Dispenser != null
                ? Dispenser.RemainingCount : Container.FillCount : -1, Dispenser != null ? Dispenser.StepCount : -1);
        }

        #endregion

        #endregion
    }
}
