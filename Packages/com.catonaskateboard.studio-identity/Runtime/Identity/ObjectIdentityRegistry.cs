using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.StudioIdentity
{
    /// <summary>Keeps the active identities available for observer and object lookups.</summary>
    public static class ObjectIdentityRegistry
    {
        #region State

        private static readonly HashSet<ObjectIdentity> active = new HashSet<ObjectIdentity>();

        #endregion

        #region Properties

        /// <summary>Registered identities on active objects.</summary>
        public static IReadOnlyCollection<ObjectIdentity> Items => active;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Rebuilds the active list after entering Play, even if the scene was kept loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            active.Clear();
            foreach (ObjectIdentity identity in Object.FindObjectsByType<ObjectIdentity>(FindObjectsInactive.Include))
                if (identity.isActiveAndEnabled)
                    active.Add(identity);
        }

        /// <summary>Adds an enabled identity to active lookup.</summary>
        /// <param name="identity">Component becoming available.</param>
        internal static void Register(ObjectIdentity identity)
        {
            active.Add(identity);
        }

        /// <summary>Removes a disabled or destroyed identity from active lookup.</summary>
        /// <param name="identity">Component leaving the active scene set.</param>
        internal static void Unregister(ObjectIdentity identity)
        {
            active.Remove(identity);
        }

        #endregion

        #region Queries

        /// <summary>Finds the observer's player when its camera has no matching parent.</summary>
        /// <param name="flag">Required player or object flag.</param>
        /// <returns>The sole active matching identity, or null for zero or multiple matches.</returns>
        public static ObjectIdentity FindUnique(ObjectFlag flag)
        {
            // A second match leaves the player ambiguous, so let the observer wait for a unique match.
            ObjectIdentity selected = null;
            foreach (ObjectIdentity identity in active)
                if (identity != null && identity.isActiveAndEnabled && identity.Has(flag))
                {
                    if (selected != null)
                        return null;
                    selected = identity;
                }
            return selected;
        }

        #endregion

        #endregion
    }
}
