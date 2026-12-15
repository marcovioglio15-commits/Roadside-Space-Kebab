using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Identifies the card type for each single interaction.</summary>
    public enum SingleInteractionKind { Grab, Drop, Throw, Dispenser, Container, TriggerAnimation, Eject }

    /// <summary>Registers cards such as Grab and Eject with the scene observer.</summary>
    public abstract class ObjectSingleInteraction : ObjectInteraction
    {
        #region Serialized Fields

        [Header("Input")]
        [Tooltip("Button from the player's Input Actions asset. Its map must be enabled in Player Input.")]
        [SerializeField]
        private InputActionReference action;

        #endregion

        #region Properties

        /// <summary>Asset reference the observer uses to find the player's button action.</summary>
        public InputActionReference Action => action;
        /// <summary>Card type used by the editor and input driver.</summary>
        public abstract SingleInteractionKind Kind { get; }
        /// <summary>True when the current mode needs a button binding.</summary>
        public virtual bool UsesInput => true;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Copies the input binding before activating a temporary carry interaction.</summary>
        /// <param name="binding">Button reference inherited from the item it replaces.</param>
        internal void BindAction(InputActionReference binding)
        {
            // The observer finds this ID in the player's own copy of the input asset.
            action = binding;
        }

        /// <summary>Adds this card to the observer's registry when it is enabled.</summary>
        protected virtual void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            // Bind once Player Input has created its action copy.
            SingleInteractionRegistry.Register(this);
        }

        /// <summary>Unregisters the card when it stops accepting input.</summary>
        protected virtual void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            SingleInteractionRegistry.Unregister(this);
        }

        #endregion

        #region Validation

        /// <summary>Checks the saved button, if required, and the card's own settings.</summary>
        /// <param name="warning">First missing reference or invalid setting.</param>
        /// <returns>True if the card is ready for its configured mode.</returns>
        public bool TryValidate(out string warning)
        {
            // Check the asset type here. The runtime binding uses the player's copy of the action.
            warning = "Assign an imported Button action from the player's Input Actions asset.";
            return (!UsesInput || action != null && action.action != null && action.action.type == InputActionType.Button)
                && TryValidateSettings(out warning);
        }

        /// <summary>Checks the settings and components required by the card.</summary>
        /// <param name="warning">First problem found by the card.</param>
        /// <returns>True if the card can use its settings.</returns>
        protected abstract bool TryValidateSettings(out string warning);

        #endregion

        #endregion
    }
}
