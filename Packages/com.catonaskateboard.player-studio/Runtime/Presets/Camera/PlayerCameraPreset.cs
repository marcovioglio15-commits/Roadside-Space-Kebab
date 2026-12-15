using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Saves camera settings that can be shared by multiple rigs.</summary>
    [CreateAssetMenu(fileName = "PlayerCamera", menuName = "Player Studio/Camera Preset")]
    public sealed class PlayerCameraPreset : ScriptableObject
    {
        #region Serialized Fields

        [Header("Camera")]
        [Tooltip("View mode, follow, lens and player appearance settings. Assign scene objects on the Camera Rig.")]
        [SerializeField]
        private PlayerCameraSettings settings = PlayerCameraSettings.Default;

        #endregion

        #region Methods

        #region Configuration

        /// <summary>Copies and checks the camera settings before the rig or editor uses them.</summary>
        /// <param name="value">Receives the saved configuration.</param>
        /// <param name="warning">First invalid setting used by the selected camera mode.</param>
        /// <returns>True when the configured behavior is usable.</returns>
        public bool TryGetSettings(out PlayerCameraSettings value, out string warning)
        {
            value = settings;
            return settings.TryValidate(out warning);
        }

        #endregion

        #endregion
    }
}
