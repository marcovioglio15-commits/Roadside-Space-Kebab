using System.Collections.Generic;
using CatOnASkateboard.StudioIdentity;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Counts active flags and removes eligible offscreen objects above their cap.</summary>
    internal static class PresenceCapRegistry
    {
        #region State

        private static readonly List<ObjectPresenceCap> active = new List<ObjectPresenceCap>();
        private static readonly List<ObjectPresenceCap> snapshot = new List<ObjectPresenceCap>();
        private static readonly Dictionary<ObjectFlag, int> counts = new Dictionary<ObjectFlag, int>();
        private static readonly Plane[] planes = new Plane[6];
        private static float nextQuery;

        #endregion
        #region Methods
        #region Membership

        /// <summary>Clears the previous count and cleanup schedule at Play entry.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            active.Clear();
            snapshot.Clear();
            counts.Clear();
            nextQuery = 0f;
        }

        /// <summary>Registers valid caps already enabled in the scene when Play starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Rebuild()
        {
            foreach (ObjectPresenceCap feature in Object.FindObjectsByType<ObjectPresenceCap>())
                if (feature.isActiveAndEnabled && feature.TryValidate(out _))
                    Register(feature);
        }

        /// <summary>Adds a cap to the cleanup list in registration order.</summary>
        /// <param name="feature">Presence Cap on the active object.</param>
        internal static void Register(ObjectPresenceCap feature)
        {
            if (!active.Contains(feature))
                active.Add(feature);
        }

        /// <summary>Removes a cap from cleanup when its component is disabled.</summary>
        /// <param name="feature">Object leaving gameplay.</param>
        internal static void Unregister(ObjectPresenceCap feature) => active.Remove(feature);

        /// <summary>Checks whether an identity counts as a separate object in the world.</summary>
        /// <param name="identity">Active registered identity.</param>
        /// <returns>True when the identity is active and stands outside another item's hierarchy.</returns>
        internal static bool Independent(ObjectIdentity identity)
        {
            return identity != null && identity.isActiveAndEnabled
                && (identity.transform.parent == null || identity.transform.parent.GetComponentInParent<ObjectItem>() == null)
                && (!identity.TryGetComponent(out ObjectItem item) || item.isActiveAndEnabled && !item.IsConsumed);
        }

        #endregion
        #region Cleanup

        /// <summary>Counts flags and checks caps every quarter second while the gameplay camera is active.</summary>
        internal static void Tick()
        {
            Camera view = HoverObserver.ActiveView;
            if (Time.timeScale <= 0f || Time.time < nextQuery || view == null || !view.isActiveAndEnabled)
                return;
            nextQuery = Time.time + 0.25f;
            counts.Clear();
            // Count all independent identities. Only objects with this component can be removed here.
            foreach (ObjectIdentity identity in ObjectIdentityRegistry.Items)
                if (Independent(identity))
                    foreach (ObjectFlag flag in identity.ActiveFlags)
                    {
                        counts.TryGetValue(flag, out int count);
                        counts[flag] = count + 1;
                    }
            GeometryUtility.CalculateFrustumPlanes(view, planes);
            snapshot.Clear();
            snapshot.AddRange(active);
            // Use a copy because a despawn can remove entries from the active list.
            foreach (ObjectPresenceCap feature in snapshot)
            {
                if (feature == null || !feature.isActiveAndEnabled || !feature.Removable(view, planes))
                    continue;
                bool excess = false;
                foreach (ObjectFlag flag in feature.Flags)
                    excess |= flag != null && feature.Identity.Has(flag) && counts.TryGetValue(flag, out int count) && count > feature.Settings.Maximum;
                if (!excess)
                    continue;
                // Update every flag count before testing the next candidate.
                foreach (ObjectFlag flag in feature.Identity.ActiveFlags)
                    if (counts.TryGetValue(flag, out int count))
                        counts[flag] = count - 1;
                ObjectDespawn.Remove(feature.gameObject);
            }
        }

        #endregion
        #endregion
    }
}
