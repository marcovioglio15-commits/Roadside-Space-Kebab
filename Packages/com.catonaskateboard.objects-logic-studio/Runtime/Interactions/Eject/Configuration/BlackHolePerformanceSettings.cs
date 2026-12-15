using System;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Limits how many objects the Black Hole takes and how much work it does per physics step.</summary>
    [Serializable]
    public sealed class BlackHolePerformanceSettings
    {
        #region Fields

        [Header("Population")]
        [Tooltip("Maximum bodies one pull can catch. The nearest eligible bodies go first.")]
        [Range(1, 2048)]
        public int MaximumParticipants = 128;
        [Tooltip("Maximum new bodies the pull can take over in one physics step.")]
        [Range(1, 128)]
        public int AdmissionsPerStep = 16;
        [Tooltip("Maximum queued bodies to check per physics step.")]
        [Range(16, 1024)]
        public int CandidatesPerStep = 64;
        [Header("Navigation")]
        [Tooltip("Maximum full route searches shared by all bodies per physics step.")]
        [Range(1, 8)]
        public int RouteSearchesPerStep = 2;
        [Tooltip("Seconds between full route checks for each body. Nearby obstacle sweeps still run every physics step.")]
        [Range(0.02f, 0.5f)]
        public float RouteRefreshInterval = 0.1f;

        #endregion
        #region Methods
        #region Validation

        /// <summary>Checks the body and search budgets used during the pull.</summary>
        /// <param name="warning">Receives the invalid capacity or scheduling setting.</param>
        /// <returns>True when each budget and the refresh interval are positive.</returns>
        public bool TryValidate(out string warning)
        {
            // Smaller budgets spread acquisition and route searches over more physics steps.
            warning = "Use positive limits for bodies, candidates and route searches. Set a positive Route Refresh Interval.";
            if (MaximumParticipants < 1 || AdmissionsPerStep < 1 || CandidatesPerStep < 1
                || RouteSearchesPerStep < 1 || !InteractionValues.Positive(RouteRefreshInterval))
                return false;
            warning = string.Empty;
            return true;
        }

        #endregion
        #endregion
    }
}
