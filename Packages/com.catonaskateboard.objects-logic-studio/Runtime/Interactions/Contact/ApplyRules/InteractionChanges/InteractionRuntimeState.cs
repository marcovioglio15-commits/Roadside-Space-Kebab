using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Queues contact edits to interactions and restores their saved setup for a new Play session.</summary>
    public static class InteractionRuntimeState
    {
        #region Types

        /// <summary>Holds back interaction startup while copies and settings are being prepared.</summary>
        internal readonly struct StageScope : IDisposable
        {
            #region Methods

            /// <summary>Ends one layer of staging so normal activation can resume when all scopes close.</summary>
            public void Dispose()
            {
                staging--;
            }

            #endregion
        }

        #endregion

        #region State

        private static readonly Dictionary<ObjectInteraction, InteractionRuntimeSnapshot> originals = new Dictionary<ObjectInteraction, InteractionRuntimeSnapshot>();
        private static readonly List<ObjectInteraction> added = new List<ObjectInteraction>();
        private static readonly HashSet<ObjectInteraction> removed = new HashSet<ObjectInteraction>();
        private static readonly Queue<InteractionChangeRun> pending = new Queue<InteractionChangeRun>();
        private static int staging;
        private static bool flushing;

        #endregion

        #region Properties

        /// <summary>Whether interaction changes are being prepared and should skip activation work.</summary>
        internal static bool IsStaging => staging > 0;

        #endregion

        #region Methods

        #region Transactions

        /// <summary>Checks whether a contact edit marked an interaction as removed.</summary>
        /// <param name="feature">Interaction to check.</param>
        /// <returns>True while the interaction is treated as removed.</returns>
        internal static bool IsRemoved(ObjectInteraction feature)
        {
            return removed.Contains(feature);
        }

        /// <summary>Marks or clears removal while keeping the component available for restoration.</summary>
        /// <param name="feature">Interaction to update.</param>
        /// <param name="value">True to treat the interaction as removed.</param>
        internal static void SetRemoved(ObjectInteraction feature, bool value)
        {
            if (value)
                removed.Add(feature);
            else
                removed.Remove(feature);
        }

        /// <summary>Finds a removed component to reuse when a rule adds that interaction type again.</summary>
        /// <param name="root">Affected object.</param>
        /// <param name="kind">Interaction type to find.</param>
        /// <returns>The removed component, or null when none match.</returns>
        internal static ObjectInteraction FindRemoved(GameObject root, InteractionRuntimeKind kind)
        {
            foreach (ObjectInteraction feature in removed)
                if (feature != null && feature.gameObject == root && InteractionRuntimeCatalog.KindOf(feature) == kind)
                    return feature;
            return null;
        }

        /// <summary>Starts a scope that holds back interaction startup during setup.</summary>
        /// <returns>A scope to dispose when setup finishes.</returns>
        internal static StageScope Stage()
        {
            staging++;
            return new StageScope();
        }

        /// <summary>Saves the first state of an existing interaction for Play Mode recovery.</summary>
        /// <param name="feature">Interaction about to change.</param>
        internal static void Remember(ObjectInteraction feature)
        {
            if (feature != null && !added.Contains(feature) && !originals.ContainsKey(feature))
                originals.Add(feature, new InteractionRuntimeSnapshot(feature));
        }

        /// <summary>Tracks an added component so session recovery can remove it.</summary>
        /// <param name="feature">New runtime interaction.</param>
        internal static void Include(ObjectInteraction feature)
        {
            added.Add(feature);
        }

        /// <summary>Queues an edit batch until the modifier has finished updating its rules.</summary>
        /// <param name="run">Prepared changes for a contact participant.</param>
        internal static void Enqueue(InteractionChangeRun run)
        {
            if (run != null)
                pending.Enqueue(run);
        }

        /// <summary>Applies queued edits after the current rule update, up to 128 per call.</summary>
        internal static void Flush()
        {
            // A callback can queue more edits, but only the outer flush processes them.
            if (flushing || pending.Count == 0)
                return;
            flushing = true;
            try
            {
                int budget = 128;
                while (pending.Count > 0 && budget-- > 0)
                    pending.Dequeue().Apply();
            }
            finally
            {
                flushing = false;
            }
        }

        #endregion

        #region Session

        /// <summary>Restores changed components and removes runtime additions at the Play session reset.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void RestoreSession()
        {
            pending.Clear();
            InteractionChangeRun.ResetClaims();
            // Restore the saved settings while holding back activation callbacks.
            using (Stage())
            {
                foreach (InteractionRuntimeSnapshot snapshot in originals.Values)
                {
                    snapshot.Restore(false);
                    if (snapshot.Feature != null)
                        snapshot.Feature.enabled = snapshot.Enabled;
                }
                for (int index = added.Count - 1; index >= 0; index--)
                    if (added[index] != null)
                        UnityEngine.Object.DestroyImmediate(added[index]);
            }
            originals.Clear();
            added.Clear();
            removed.Clear();
            flushing = false;
        }

        #endregion

        #endregion
    }
}
