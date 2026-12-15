using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Links a scene player to its master preset and sets up its body when Play starts.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Player Studio/Player Host")]
    public sealed class PlayerHost : MonoBehaviour
    {
        #region Serialized Fields

        [Header("Configuration")]
        [Tooltip("Preset that supplies this player's module and body settings.")]
        [SerializeField]
        private PlayerMasterPreset masterPreset;

        [Header("Integration")]
        [Tooltip("Configuration Only reads the body settings. Character Controller also applies them to the assigned capsule.")]
        [SerializeField]
        private PlayerBodyBinding bodyBinding;

        [Tooltip("CharacterController on this GameObject. Required for the Character Controller binding.")]
        [SerializeField]
        private CharacterController bodyController;

        [Header("Debug")]
        [Tooltip("Show the player's capsule when selected in the Scene view.")]
        [SerializeField]
        private bool drawBodyGizmo = true;

        #endregion

        #region Runtime State

        private PlayerBodySettings bodySettings;
        private bool isInitialized;
        private string initializationWarning = "The player has not initialized yet.";

        #endregion

        #region Properties

        /// <summary>Preset used by this player and by Player Studio when applying edits.</summary>
        public PlayerMasterPreset MasterPreset => masterPreset;

        /// <summary>Whether to show the selected player's capsule gizmo.</summary>
        public bool DrawBodyGizmo => drawBodyGizmo;

        /// <summary>How the player uses the preset's body dimensions.</summary>
        public PlayerBodyBinding BodyBinding => bodyBinding;

        /// <summary>CharacterController assigned to this player.</summary>
        public CharacterController BodyController => bodyController;

        #endregion

        #region Methods

        #region Unity Callbacks

        /// <summary>Reads the body settings once and applies them if this host binds a controller.</summary>
        private void Awake()
        {
            isInitialized = TryReadConfiguration(out bodySettings, out initializationWarning);

            if (isInitialized && bodyBinding == PlayerBodyBinding.CharacterController)
                PlayerCharacterControllerBody.ApplyValidated(bodyController, bodySettings);

            if (!isInitialized)
                Debug.LogWarning(initializationWarning, this);
        }

        #endregion

        #region Configuration Access

        /// <summary>Reads the preset in Edit Mode or the saved copy in Play Mode.</summary>
        /// <param name="settings">Body dimensions when the read succeeds.</param>
        /// <param name="warning">Reason the body settings are unavailable, if any.</param>
        /// <returns>True when valid settings are available in the current mode.</returns>
        public bool TryGetBodySettings(out PlayerBodySettings settings, out string warning)
        {
            if (!Application.isPlaying)
                return TryReadConfiguration(out settings, out warning);

            settings = bodySettings;
            warning = initializationWarning;
            return isInitialized;
        }

        /// <summary>Checks that this host can use the body from its preset.</summary>
        /// <param name="settings">Body settings when the checks pass.</param>
        /// <param name="warning">First preset or component issue.</param>
        /// <returns>True if the body and its binding are valid.</returns>
        private bool TryReadConfiguration(out PlayerBodySettings settings, out string warning)
        {
            settings = default;

            if (masterPreset == null)
            {
                warning = "Assign a Player Master preset to this Player Host.";
                return false;
            }

            if (!masterPreset.TryGetBodySettings(out settings, out warning))
                return false;

            switch (bodyBinding)
            {
                case PlayerBodyBinding.ConfigurationOnly:
                    if (transform.lossyScale == Vector3.one)
                        return true;

                    warning = "Player Host requires world scale (1, 1, 1). Scale the visual child instead of the player or its parents.";
                    return false;
                case PlayerBodyBinding.CharacterController:
                    return PlayerCharacterControllerBody.TryValidate(bodyController, transform, settings, out warning);
                default:
                    warning = "Select a supported Body Binding on the Player Host.";
                    return false;
            }
        }

        #endregion

        #endregion
    }
}
