using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps the render-space palette from emission through impact.</summary>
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

        /// <summary>Precomputes the jet colour and retains both colours for mottling on impact.</summary>
        /// <param name="primary">First palette colour in render space.</param>
        /// <param name="secondary">Composite secondary colour in render space.</param>
        /// <param name="amount">Secondary colour weight from zero to one.</param>
        internal SprayColorBlend(Color primary, Color secondary, float amount)
        {
            Primary = primary;
            Secondary = secondary;
            Amount = amount;
            Mixed = Color.Lerp(primary, secondary, amount);
        }

        /// <summary>Checks whether a new impact can rewet a patch without changing its colours.</summary>
        /// <param name="other">Palette retained by the new impact.</param>
        /// <returns>True when both render-space colours and their weight match.</returns>
        internal bool Matches(in SprayColorBlend other)
        {
            return Primary.Equals(other.Primary) && Secondary.Equals(other.Secondary) && Amount.Equals(other.Amount);
        }

        #endregion
        #endregion
    }
}
