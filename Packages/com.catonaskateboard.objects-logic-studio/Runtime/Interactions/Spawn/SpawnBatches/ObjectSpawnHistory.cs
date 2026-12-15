using System;
using System.Collections.Generic;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Gives the items, orders and dialogue in one spawn the same prefab occurrence number.</summary>
    internal static class ObjectSpawnHistory
    {
        #region State

        private static readonly Dictionary<GameObject, int> counts = new Dictionary<GameObject, int>();
        /// <summary>Prefab being spawned. The new object's OnEnable can read it.</summary>
        internal static GameObject Source { get; private set; }
        /// <summary>Spawn number shared by the features in the hierarchy being created.</summary>
        internal static int Occurrence { get; private set; }
        /// <summary>Version used to reset spawn state when a new Play session starts.</summary>
        internal static int Generation { get; private set; }

        #endregion
        #region Methods
        #region Lifetime

        /// <summary>Clears the prefab counts when a new Play session starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            counts.Clear();
            Source = null;
            Occurrence = 0;
            Generation++;
        }

        /// <summary>Reserves the next spawn number for a prefab or scene object.</summary>
        /// <param name="source">Prefab source, or scene object for a directly activated scene lifetime.</param>
        /// <returns>The next one-based occurrence.</returns>
        internal static int Next(GameObject source)
        {
            counts.TryGetValue(source, out int previous);
            int occurrence = checked(previous + 1);
            counts[source] = occurrence;
            return occurrence;
        }

        /// <summary>Spawns an object in world space and lets its OnEnable find the source prefab.</summary>
        /// <param name="prefab">Original prefab shared across spawners.</param>
        /// <param name="position">Initial world position.</param>
        /// <param name="rotation">Initial world rotation.</param>
        /// <returns>The created instance with spawn-dependent interactions prepared.</returns>
        internal static GameObject Create(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            return Create(prefab, () => UnityEngine.Object.Instantiate(prefab, position, rotation));
        }

        /// <summary>Creates a clone under the staging parent and prepares its spawn-dependent features.</summary>
        /// <param name="prefab">Original prefab shared across days and spawners.</param>
        /// <param name="parent">Existing inactive staging transform.</param>
        /// <param name="worldPositionStays">Whether to keep the clone's pose in world space when parenting.</param>
        /// <returns>The staged clone with its reserved occurrence.</returns>
        internal static GameObject Create(GameObject prefab, Transform parent, bool worldPositionStays)
        {
            return Create(prefab, () => UnityEngine.Object.Instantiate(prefab, parent, worldPositionStays));
        }

        /// <summary>Creates the clone with a reserved number, then prepares its items, orders and dialogue.</summary>
        /// <param name="prefab">Source prefab whose spawn count advances.</param>
        /// <param name="factory">Call that creates the actual clone.</param>
        /// <returns>Clone with its spawn settings selected for this lifetime.</returns>
        private static GameObject Create(GameObject prefab, Func<GameObject> factory)
        {
            // Keep the caller's context in case an activation callback creates another object.
            GameObject previousSource = Source;
            int previousOccurrence = Occurrence;
            Source = prefab;
            Occurrence = Next(prefab);
            try
            {
                GameObject instance = factory();
                foreach (ObjectItem item in instance.GetComponentsInChildren<ObjectItem>(true))
                    item.PrepareSpawn(prefab, Occurrence);
                foreach (ObjectAvailableOrders orders in instance.GetComponentsInChildren<ObjectAvailableOrders>(true))
                    orders.PrepareSpawn(prefab, Occurrence);
                foreach (ObjectDialogue dialogue in instance.GetComponentsInChildren<ObjectDialogue>(true))
                    dialogue.PrepareSpawn();
                return instance;
            }
            finally
            {
                Source = previousSource;
                Occurrence = previousOccurrence;
            }
        }

        #endregion
        #endregion
    }
}
