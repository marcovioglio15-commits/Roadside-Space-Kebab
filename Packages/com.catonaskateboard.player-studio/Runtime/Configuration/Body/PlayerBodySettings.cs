using UnityEngine;

namespace CatOnASkateboard.PlayerStudio
{
    /// <summary>Holds the capsule size a player uses after its preset or draft is checked.</summary>
    public readonly struct PlayerBodySettings
    {
        #region Properties

        /// <summary>Capsule radius in metres.</summary>
        public float Radius { get; }

        /// <summary>Total capsule height in metres, including both rounded ends.</summary>
        public float Height { get; }

        /// <summary>Local capsule center measured from the player's feet.</summary>
        public Vector3 Center => Vector3.up * (Height * 0.5f);

        #endregion

        #region Methods

        #region Construction

        /// <summary>Stores the radius and total height for this player's capsule.</summary>
        /// <param name="radius">Checked capsule radius in metres.</param>
        /// <param name="height">Checked total height in metres.</param>
        private PlayerBodySettings(float radius, float height)
        {
            Radius = radius;
            Height = height;
        }

        #endregion

        #region Validation

        /// <summary>Checks capsule dimensions from a preset or editor draft.</summary>
        /// <param name="radius">Requested capsule radius in metres.</param>
        /// <param name="height">Requested total capsule height in metres.</param>
        /// <param name="settings">Checked capsule size, or the default on failure.</param>
        /// <param name="warning">Explains an invalid radius or height.</param>
        /// <returns>True when both dimensions describe a valid capsule.</returns>
        public static bool TryCreate(float radius, float height, out PlayerBodySettings settings, out string warning)
        {
            settings = default;
            warning = string.Empty;

            // The two rounded ends need at least one diameter of total height.
            if (!float.IsFinite(radius) || !float.IsFinite(height) || radius <= 0f || height < radius * 2f)
            {
                warning = "Body dimensions must be finite, with radius greater than zero and height at least twice the radius.";
                return false;
            }

            settings = new PlayerBodySettings(radius, height);
            return true;
        }

        #endregion

        #endregion
    }
}
