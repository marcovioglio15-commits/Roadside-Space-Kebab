using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Keeps the session's full earnings and the total currently shown on the HUD.</summary>
    public static class CollectedPrice
    {
        #region Properties

        /// <summary>All collected earnings, including any amounts still pending.</summary>
        public static decimal Total { get; private set; }
        /// <summary>Earnings released to the HUD.</summary>
        public static decimal DisplayedTotal { get; private set; }
        /// <summary>Raised when the displayed total changes.</summary>
        public static event Action Changed;
        /// <summary>Play session number that keeps old collectors out of the new total.</summary>
        internal static int Generation { get; private set; }

        #endregion

        #region Methods

        #region Accounting

        /// <summary>Checks that a price is finite and within the supported range.</summary>
        /// <param name="price">Recipe or order unit price.</param>
        /// <returns>True for a price from zero to ten thousand.</returns>
        internal static bool Valid(float price)
        {
            return float.IsFinite(price) && price >= 0f && price <= 10000f;
        }

        /// <summary>Converts a configured unit price to currency before it is added to a receipt.</summary>
        /// <param name="price">Validated recipe or order price.</param>
        /// <returns>The decimal price rounded to two places, with ties rounded away from zero.</returns>
        internal static decimal Amount(float price)
        {
            return decimal.Round((decimal)price, 2, MidpointRounding.AwayFromZero);
        }

        /// <summary>Adds one successful receipt to the full balance.</summary>
        /// <param name="amount">Earnings from the confirmed consumption.</param>
        internal static void Collect(decimal amount)
        {
            Total += amount;
        }

        /// <summary>Subtracts earnings that a collector discarded before payout.</summary>
        /// <param name="amount">Previously recorded pending amount belonging to the ending lifetime.</param>
        internal static void Discard(decimal amount)
        {
            Total -= amount;
        }

        /// <summary>Adds a payout to the displayed total and notifies the counters.</summary>
        /// <param name="amount">Previously collected amount becoming visible.</param>
        internal static void Publish(decimal amount)
        {
            // A zero-value receipt leaves the visible total unchanged.
            if (amount <= 0m)
                return;
            DisplayedTotal += amount;
            Changed?.Invoke();
        }

        #endregion

        #region Play Entry

        /// <summary>Starts each Play session from zero, including when domain reload is disabled.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            // Existing collectors and labels use the new session when they reconnect.
            Total = DisplayedTotal = 0m;
            Changed = null;
            Generation++;
        }

        #endregion

        #endregion
    }
}
