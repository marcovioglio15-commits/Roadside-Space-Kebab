using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Sets what a deathbox removes and whether it returns the player to spawn.</summary>
    [Serializable]
    public sealed class DeathboxSettings
    {
        #region Fields

        [Header("Contact")]
        [Tooltip("Collider layers affected by the deathbox. Include the player layer for respawn.")]
        public LayerMask Layers = ~0;
        [Tooltip("Return the player to their starting pose when they touch the deathbox.")]
        public bool AffectPlayer = true;
        [Tooltip("Allow removal of objects marked Static, including scenery.")]
        public bool AffectStatic;
        [Tooltip("Seconds between overlap checks. These also catch contacts without collision callbacks.")]
        [Range(0.02f, 1f)]
        public float QueryInterval = 0.05f;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks that the deathbox has layers to query and a valid scan interval.</summary>
        /// <param name="warning">Explains an empty layer mask or invalid interval.</param>
        /// <returns>True when periodic contact checks can run.</returns>
        public bool TryValidate(out string warning)
        {
            warning = Layers.value == 0 || !InteractionValues.Positive(QueryInterval)
                ? "Deathbox needs affected layers and a positive finite query interval." : string.Empty;
            return warning.Length == 0;
        }

        #endregion
        #endregion
    }
}
