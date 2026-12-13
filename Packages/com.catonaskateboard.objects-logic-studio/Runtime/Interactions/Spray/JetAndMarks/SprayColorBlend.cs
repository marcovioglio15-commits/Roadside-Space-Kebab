using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Stores the colors a drop uses in flight and on impact.</summary>
    internal readonly struct SprayColorBlend
    {
        #region Fields
        internal readonly Color Primary;
        internal readonly Color Secondary;
        internal readonly Color Mixed;
        internal readonly float Amount;
        #endregion
        #region Methods
        #region Composition

        /// <summary>Mixes the jet color and saves both colors for the mark.</summary>
        /// <param name="primary">Base color in render space.</param>
        /// <param name="secondary">Second color in render space.</param>
        /// <param name="amount">Share of the second color, from zero to one.</param>
        internal SprayColorBlend(Color primary, Color secondary, float amount)
        {
            Primary = primary;
            Secondary = secondary;
            Amount = amount;
            Mixed = Color.Lerp(primary, secondary, amount);
        }

        /// <summary>Compares palettes before a new hit can renew a mark.</summary>
        /// <param name="other">Palette from the incoming drop.</param>
        /// <returns>True if both colors and the blend amount match.</returns>
        internal bool Matches(in SprayColorBlend other)
        {
            return Primary.Equals(other.Primary) && Secondary.Equals(other.Secondary) && Amount.Equals(other.Amount);
        }

        #endregion
        #endregion
    }
}
