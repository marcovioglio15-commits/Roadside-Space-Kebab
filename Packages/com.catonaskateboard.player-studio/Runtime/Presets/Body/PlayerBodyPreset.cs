using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Sets the capsule size for players that use this Body preset.</summary>
    [CreateAssetMenu(fileName = "PlayerBody", menuName = "Player Studio/Body Preset")]
    public sealed class PlayerBodyPreset : ScriptableObject
    {
        #region Serialized Fields

        [Header("Capsule Dimensions")]
        [Tooltip("Capsule radius in metres. Use a value greater than zero.")]
        [SerializeField]
        [Range(0.05f, 2f)]
        private float radius = 0.35f;

        [Tooltip("Total capsule height in metres, including both ends. Use at least twice the radius.")]
        [SerializeField]
        [Range(0.1f, 5f)]
        private float height = 1.8f;

        #endregion

        #region Methods

        #region Configuration

        /// <summary>Checks the saved capsule size for the player or preview.</summary>
        /// <param name="settings">Checked dimensions, or the default on failure.</param>
        /// <param name="warning">Explains an invalid radius or height.</param>
        /// <returns>True when both dimensions describe a valid capsule.</returns>
        public bool TryGetSettings(out PlayerBodySettings settings, out string warning)
        {
            return PlayerBodySettings.TryCreate(radius, height, out settings, out warning);
        }

        #endregion

        #region Unity Callbacks

        /// <summary>Reports an invalid capsule size after an Inspector edit.</summary>
        private void OnValidate()
        {
            if (!TryGetSettings(out _, out string warning))
                Debug.LogWarning(warning, this);
        }

        #endregion

        #endregion
    }
}
