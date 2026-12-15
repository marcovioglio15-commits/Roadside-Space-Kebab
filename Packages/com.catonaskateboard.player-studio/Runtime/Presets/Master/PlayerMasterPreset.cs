using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Links the module presets that make up a Player Studio setup.</summary>
    [CreateAssetMenu(fileName = "PlayerMaster", menuName = "Player Studio/Master Preset")]
    public sealed class PlayerMasterPreset : ScriptableObject
    {
        #region Serialized Fields

        [Header("Active Presets")]
        [Tooltip("Required preset that sets the player's capsule size.")]
        [SerializeField]
        private PlayerBodyPreset bodyPreset;

        [Tooltip("Action mapping used by the Player Input Bridge. Leave empty for a player without local input.")]
        [SerializeField]
        private PlayerInputPreset inputPreset;

        [Tooltip("Movement preset read when the motor starts. Leave empty for a player without a movement motor.")]
        [SerializeField]
        private PlayerLocomotionPreset locomotionPreset;

        [Tooltip("Camera follow, aim, and view-relative movement settings, if used.")]
        [SerializeField]
        private PlayerCameraPreset cameraPreset;

        [Tooltip("Tool slots, switching animations, and layout, if used.")]
        [SerializeField]
        private PlayerToolsPreset toolsPreset;

        #endregion

        #region Properties

        /// <summary>Body preset read when the player loads its capsule size.</summary>
        public PlayerBodyPreset BodyPreset => bodyPreset;

        /// <summary>Action mapping read by the input bridge, if assigned.</summary>
        public PlayerInputPreset InputPreset => inputPreset;

        /// <summary>Movement preset read by the motor, if assigned.</summary>
        public PlayerLocomotionPreset LocomotionPreset => locomotionPreset;

        /// <summary>View preset read by the camera rig, if assigned.</summary>
        public PlayerCameraPreset CameraPreset => cameraPreset;

        /// <summary>Tool preset read by Player Tools, if assigned.</summary>
        public PlayerToolsPreset ToolsPreset => toolsPreset;

        #endregion

        #region Methods

        #region Configuration

        /// <summary>Reads and checks the Body slot before the player uses it.</summary>
        /// <param name="settings">Capsule dimensions, or the default on failure.</param>
        /// <param name="warning">Explains a missing preset or invalid capsule size.</param>
        /// <returns>True when an assigned Body preset provides valid dimensions.</returns>
        public bool TryGetBodySettings(out PlayerBodySettings settings, out string warning)
        {
            if (bodyPreset == null)
            {
                settings = default;
                warning = "Assign a Body preset to this Player Master preset.";
                return false;
            }

            return bodyPreset.TryGetSettings(out settings, out warning);
        }

        #endregion

        #region Unity Callbacks

        /// <summary>Reports a missing or invalid Body preset when the master changes in the Inspector.</summary>
        private void OnValidate()
        {
            if (!TryGetBodySettings(out _, out string warning))
                Debug.LogWarning(warning, this);
        }

        #endregion

        #endregion
    }
}
