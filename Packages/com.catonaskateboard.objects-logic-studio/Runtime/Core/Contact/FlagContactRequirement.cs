using CatOnASkateboard.StudioIdentity;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Makes an interaction wait for contact with a surface that has the required flags.</summary>
    [Serializable]
    public sealed class FlagContactRequirement
    {
        #region Fields

        [Header("Required Contact")]
        [Tooltip("Require a touching surface that passes the flag match below.")]
        public bool Enabled;
        [Tooltip("Accepted project flags on the contacted collider or one of its parents.")]
        public ObjectFlag[] Flags = Array.Empty<ObjectFlag>();
        [Tooltip("Match any selected flag or require them all along the contacted object's parent chain.")]
        public ObjectFlagMatch Match;
        [Tooltip("Maximum surface separation accepted as direct contact, in metres.")]
        [Range(0f, 0.1f)]
        public float Tolerance = 0.005f;
        [Tooltip("Allow trigger colliders to satisfy the required contact.")]
        public bool IncludeTriggers;

        #endregion

        #region Methods

        #region Validation

        /// <summary>Checks the active contact's flags, match mode and surface tolerance.</summary>
        /// <param name="warning">Receives an incomplete flag selection or invalid tolerance.</param>
        /// <returns>True if the requirement is off or all of its settings are valid.</returns>
        public bool TryValidate(out string warning)
        {
            warning = string.Empty;
            if (!Enabled)
                return true;
            warning = "Select at least one distinct contact flag and a finite non-negative tolerance.";
            if (Flags == null || Flags.Length == 0 || !float.IsFinite(Tolerance) || Tolerance < 0f)
                return false;
            if (Match is not (ObjectFlagMatch.Any or ObjectFlagMatch.All))
                return false;
            return ObjectFlagRules.TryValidate(Flags, false, out warning);
        }

        #endregion

        #endregion
    }

    /// <summary>Finds surfaces that touch an item for flag checks and contact-based commands.</summary>
    internal sealed class FlagContactQuery
    {
        #region State

        private readonly Collider[] buffer = new Collider[128];

        #endregion

        #region Methods

        #region Contact

        /// <summary>Checks for one touching surface whose collider or parents have the required flags.</summary>
        /// <param name="item">Interaction owner excluded from counterpart results.</param>
        /// <param name="owned">Colliders captured when the owner was activated.</param>
        /// <param name="settings">Validated flag and distance requirement.</param>
        /// <returns>True when disabled or touching an eligible flagged surface.</returns>
        internal bool Allows(ObjectItem item, Collider[] owned, FlagContactRequirement settings)
        {
            if (!settings.Enabled)
                return true;
            return Query(item, owned, settings.Tolerance, settings.IncludeTriggers, null, settings);
        }

        /// <summary>Collects touching colliders for commands such as Eject that need the whole set.</summary>
        /// <param name="item">Owner excluded from contacts.</param>
        /// <param name="owned">Cached owner colliders.</param>
        /// <param name="tolerance">Maximum allowed surface separation.</param>
        /// <param name="includeTriggers">Whether trigger geometry participates.</param>
        /// <param name="contacts">Reusable destination receiving distinct colliders.</param>
        /// <returns>True if the buffer held the entire query. False clears the result.</returns>
        internal bool Collect(ObjectItem item, Collider[] owned, float tolerance, bool includeTriggers, HashSet<Collider> contacts)
        {
            contacts.Clear();
            return Query(item, owned, tolerance, includeTriggers, contacts, null);
        }

        /// <summary>Checks nearby shapes for actual contact and returns the first match or the complete set.</summary>
        /// <param name="item">Excluded interaction owner.</param>
        /// <param name="owned">Cached collider hierarchy.</param>
        /// <param name="tolerance">Permitted surface gap.</param>
        /// <param name="includeTriggers">Trigger participation policy.</param>
        /// <param name="contacts">Collection destination, or null for a first-match query.</param>
        /// <param name="filter">Optional flag filter for first-match queries.</param>
        /// <returns>Whether collection succeeded, or a requested first match was found.</returns>
        private bool Query(ObjectItem item, Collider[] owned, float tolerance, bool includeTriggers,
            HashSet<Collider> contacts, FlagContactRequirement filter)
        {
            // Use current poses even when the request arrived between physics steps.
            Physics.SyncTransforms();
            foreach (Collider collider in owned)
            {
                if (!ContactDetection.Usable(collider, includeTriggers) || !item.Owns(collider.transform))
                    continue;
                Bounds bounds = collider.bounds;
                int count = item.gameObject.scene.GetPhysicsScene().OverlapSphere(bounds.center,
                    bounds.extents.magnitude + tolerance, buffer, ~0,
                    includeTriggers ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore);
                // A full result can miss contacts, so discard it rather than act on a partial set.
                if (count == buffer.Length)
                {
                    contacts?.Clear();
                    return false;
                }
                for (int index = 0; index < count; index++)
                {
                    Collider other = buffer[index];
                    if (!ContactDetection.Usable(other, includeTriggers) || item.Owns(other.transform)
                        || Physics.GetIgnoreLayerCollision(collider.gameObject.layer, other.gameObject.layer)
                        || Physics.GetIgnoreCollision(collider, other)
                        || filter != null && !Matches(other.transform, filter.Flags, filter.Match))
                        continue;
                    if (!ContactDetection.Touches(collider, other, tolerance))
                        continue;
                    if (contacts == null)
                        return true;
                    contacts.Add(other);
                }
            }
            return contacts != null;
        }

        /// <summary>Checks the collider and its parents for the requested flags.</summary>
        /// <param name="branch">Contacted collider transform.</param>
        /// <param name="flags">Accepted project flags.</param>
        /// <param name="match">Any or all selected flags.</param>
        /// <returns>True when ancestors satisfy the selected flags.</returns>
        internal static bool Matches(Transform branch, ObjectFlag[] flags, ObjectFlagMatch match)
        {
            // All mode can find different flags on different ancestors of the same collider.
            foreach (ObjectFlag flag in flags)
            {
                bool found = ObjectIdentity.FindInParents(branch, flag) != null;
                if (match == ObjectFlagMatch.Any && found)
                    return true;
                if (match == ObjectFlagMatch.All && !found)
                    return false;
            }
            return flags.Length > 0 && match == ObjectFlagMatch.All;
        }

        #endregion

        #endregion
    }
}
