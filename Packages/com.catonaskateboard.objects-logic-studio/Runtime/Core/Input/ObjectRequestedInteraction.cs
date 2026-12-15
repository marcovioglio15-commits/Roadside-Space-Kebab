using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Lets extended interactions such as gravity and spawn request a button through the observer.</summary>
    public abstract class ObjectRequestedInteraction : ObjectExtendedInteraction
    {
        #region Fields

        [Header("Input")]
        [Tooltip("Button this process requests. The observer finds it in the active player's actions.")]
        [SerializeField]
        private InputActionReference action;
        private static readonly List<ObjectRequestedInteraction> registered = new List<ObjectRequestedInteraction>();

        #endregion
        #region Properties

        /// <summary>Button reference the observer resolves in PlayerInput.</summary>
        public InputActionReference Action => action;
        /// <summary>Whether this feature configuration includes an input request.</summary>
        public abstract bool UsesInput { get; }
        /// <summary>Range and aim rules checked for this request.</summary>
        public abstract TransferTargetSettings Target { get; }
        /// <summary>Configured geometry cached at activation.</summary>
        internal Collider[] Colliders { get; private set; }
        /// <summary>Requests registered for the observer to consider.</summary>
        internal static IReadOnlyList<ObjectRequestedInteraction> Registered => registered;
        /// <summary>Changes only when the observer must rebuild its bindings.</summary>
        internal static int Revision { get; private set; }

        #endregion
        #region Methods

        /// <summary>Sets the requested Button while preparing an interaction for activation.</summary>
        /// <param name="binding">Action resolved later against the player's private input asset.</param>
        internal void BindAction(InputActionReference binding)
        {
            action = binding;
        }
        #region Lifecycle

        /// <summary>Finds the aim colliders and registers when this interaction uses input.</summary>
        protected virtual void OnEnable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (!UsesInput)
                return;
            Colliders = GetComponentsInChildren<Collider>(true);
            if (!registered.Contains(this))
            {
                registered.Add(this);
                Revision++;
            }
        }

        /// <summary>Withdraws disabled processes from button arbitration.</summary>
        protected virtual void OnDisable()
        {
            if (InteractionRuntimeState.IsStaging)
                return;
            if (registered.Remove(this))
                Revision++;
        }

        /// <summary>Rebuilds the registered requests when Play starts, including objects already in the scene.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            registered.Clear();
            Revision++;
            foreach (ObjectRequestedInteraction interaction in FindObjectsByType<ObjectRequestedInteraction>())
                if (interaction.isActiveAndEnabled && interaction.UsesInput)
                {
                    interaction.Colliders = interaction.GetComponentsInChildren<Collider>(true);
                    registered.Add(interaction);
                }
        }

        #endregion
        #region Requests

        /// <summary>Checks if this process is currently waiting for a player request.</summary>
        /// <returns>True when its bound button may compete with other commands.</returns>
        internal abstract bool CanRequest();

        /// <summary>Runs a request after the observer checks reach and visibility.</summary>
        /// <returns>True when the input changes the running process.</returns>
        internal abstract bool Request();

        /// <summary>Checks that an enabled input request points to a Button action.</summary>
        /// <param name="required">Whether the proposed configuration needs input.</param>
        /// <param name="reference">Proposed Button action.</param>
        /// <param name="warning">Receives a missing or incompatible input binding.</param>
        /// <returns>True when input is unused or its reference is a Button.</returns>
        public static bool ValidateInput(bool required, InputActionReference reference, out string warning)
        {
            warning = required && (reference == null || reference.action == null || reference.action.type != InputActionType.Button)
                ? "Assign a Button action for the enabled interaction request." : string.Empty;
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}
